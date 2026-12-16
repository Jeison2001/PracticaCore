using Application.Features.Shared.Services;
using Application.Shared.DTOs.Users;
using Domain.Entities;
using Domain.Exceptions;
using Domain.Interfaces.Repositories;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Application.Shared.Commands.Users.Handlers
{
    /// <summary>
    /// Ejecuta la eliminación física condicionada de un usuario sin historial de negocio,
    /// eliminando en orden seguro RefreshTokens, UserPermission, UserRole y finalmente User.
    /// </summary>
    public class DeleteUserPermanentlyCommandHandler
        : IRequestHandler<DeleteUserPermanentlyCommand, DeleteUserPermanentlyResponseDto>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ILogger<DeleteUserPermanentlyCommandHandler> _logger;

        public DeleteUserPermanentlyCommandHandler(
            IUnitOfWork unitOfWork,
            ILogger<DeleteUserPermanentlyCommandHandler> logger)
        {
            _unitOfWork = unitOfWork;
            _logger = logger;
        }

        public async Task<DeleteUserPermanentlyResponseDto> Handle(
            DeleteUserPermanentlyCommand request,
            CancellationToken cancellationToken)
        {
            if (request.CurrentUser?.UserId is not int adminUserId || adminUserId <= 0)
            {
                throw new ForbiddenAccessException("Usuario administrador autenticado requerido para eliminar un usuario.");
            }

            await using var tx = await _unitOfWork.BeginTransactionAsync(cancellationToken);

            var evaluation = await UserDeletionGuardService.EvaluateAsync(
                _unitOfWork,
                request.UserId,
                adminUserId,
                cancellationToken);

            if (!evaluation.Eligibility.CanDelete)
            {
                throw new InvalidOperationException(string.Join(" ", evaluation.Eligibility.BlockingReasons));
            }

            var user = evaluation.User;
            var deletedEmail = user.Email;
            var deletedIdentification = user.Identification;

            // 1. Eliminar RefreshTokens
            var refreshTokenRepo = _unitOfWork.GetRepository<RefreshToken, long>();
            var tokens = (await refreshTokenRepo.GetAllAsync(rt => rt.IdUser == user.Id)).ToList();
            foreach (var token in tokens)
            {
                await refreshTokenRepo.DeleteAsync(token);
            }

            // 2. Eliminar UserPermission
            var userPermissionRepo = _unitOfWork.GetRepository<UserPermission, int>();
            var permissions = (await userPermissionRepo.GetAllAsync(up => up.IdUser == user.Id)).ToList();
            foreach (var perm in permissions)
            {
                await userPermissionRepo.DeleteAsync(perm);
            }

            // 3. Eliminar UserRole
            var userRoleRepo = _unitOfWork.GetRepository<UserRole, int>();
            var roles = (await userRoleRepo.GetAllAsync(ur => ur.IdUser == user.Id)).ToList();
            foreach (var role in roles)
            {
                await userRoleRepo.DeleteAsync(role);
            }

            // 4. Eliminar User
            var userRepo = _unitOfWork.GetRepository<User, int>();
            await userRepo.DeleteAsync(user);

            try
            {
                await _unitOfWork.CommitAsync(cancellationToken);
                await tx.CommitAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (IsForeignKeyViolation(ex))
            {
                await tx.RollbackAsync(cancellationToken);
                _logger.LogWarning(
                    ex,
                    "TOCTOU FK violation (23503) prevented permanent deletion of User Id={UserId}.",
                    user.Id);
                throw new InvalidOperationException(
                    "No se puede eliminar permanentemente el usuario porque existen registros relacionados en la base de datos.");
            }

            _logger.LogInformation(
                "User Id={UserId} ({Email}) permanently deleted by Admin UserId={AdminId}. Removed Tokens={Tokens}, Permissions={Perms}, Roles={Roles}.",
                user.Id,
                deletedEmail,
                adminUserId,
                tokens.Count,
                permissions.Count,
                roles.Count);

            return new DeleteUserPermanentlyResponseDto
            {
                DeletedUserId = user.Id,
                Email = deletedEmail,
                Identification = deletedIdentification
            };
        }

        private static bool IsForeignKeyViolation(DbUpdateException ex)
        {
            var innerExceptionType = ex.InnerException?.GetType().Name;
            var sqlStateProperty = ex.InnerException?.GetType().GetProperty("SqlState");
            var sqlState = sqlStateProperty?.GetValue(ex.InnerException) as string;
            return innerExceptionType == "PostgresException" && sqlState == "23503";
        }
    }
}
