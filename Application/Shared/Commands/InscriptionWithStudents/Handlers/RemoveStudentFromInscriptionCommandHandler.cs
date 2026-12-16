using System.Linq.Expressions;
using Application.Common.Services;
using Application.Features.Shared.Services;
using Application.Shared.DTOs.InscriptionWithStudents;
using Application.Shared.Queries.InscriptionWithStudents;
using Domain.Constants;
using Domain.Entities;
using Domain.Exceptions;
using Domain.Interfaces.Repositories;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.Shared.Commands.InscriptionWithStudents.Handlers
{
    /// <summary>
    /// Retira administrativamente (N3MGPI) a un estudiante de una inscripción activa manteniendo
    /// al menos 1 integrante y revocando de forma segura los permisos progresivos de esa modalidad.
    /// </summary>
    public class RemoveStudentFromInscriptionCommandHandler
        : IRequestHandler<RemoveStudentFromInscriptionCommand, InscriptionWithStudentsResponseDto>
    {
        public const string RemovedByAdminOperation = "REVOCADO_ADMIN_INTEGRANTE";

        private readonly IUnitOfWork _unitOfWork;
        private readonly IInscriptionWithStudentsRepository _inscriptionWithStudentsRepository;
        private readonly IMediator _mediator;
        private readonly ILogger<RemoveStudentFromInscriptionCommandHandler> _logger;

        public RemoveStudentFromInscriptionCommandHandler(
            IUnitOfWork unitOfWork,
            IInscriptionWithStudentsRepository inscriptionWithStudentsRepository,
            IMediator mediator,
            ILogger<RemoveStudentFromInscriptionCommandHandler> logger)
        {
            _unitOfWork = unitOfWork;
            _inscriptionWithStudentsRepository = inscriptionWithStudentsRepository;
            _mediator = mediator;
            _logger = logger;
        }

        public async Task<InscriptionWithStudentsResponseDto> Handle(
            RemoveStudentFromInscriptionCommand request,
            CancellationToken cancellationToken)
        {
            if (request.CurrentUser?.UserId is not int adminUserId || adminUserId <= 0)
            {
                throw new ForbiddenAccessException("Usuario administrador autenticado requerido para gestionar integrantes.");
            }

            await using (var tx = await _unitOfWork.BeginTransactionAsync(cancellationToken))
            {
                var inscription = await _inscriptionWithStudentsRepository.GetByIdForUpdateAsync(
                    request.InscriptionModalityId,
                    cancellationToken);

                if (inscription == null || !inscription.StatusRegister)
                {
                    throw new KeyNotFoundException($"No se encontró la inscripción activa con ID {request.InscriptionModalityId}.");
                }

                var stateInscription = await _unitOfWork.GetRepository<StateInscription, int>()
                    .GetByIdAsync(inscription.IdStateInscription);

                if (inscription.IsFinalRejection ||
                    stateInscription == null ||
                    stateInscription.IsRejectionState ||
                    string.Equals(stateInscription.Code, StateInscriptionCodes.Rechazado, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        "No se pueden retirar integrantes de una inscripción rechazada definitivamente.");
                }

                if (await AddStudentToInscriptionCommandHandler.HasFinalOverallModalityStateAsync(_unitOfWork, inscription.Id, cancellationToken))
                {
                    throw new InvalidOperationException(
                        "No se pueden retirar integrantes porque la modalidad ya alcanzó un estado final global.");
                }

                var uimRepo = _unitOfWork.GetRepository<UserInscriptionModality, int>();
                var activeLinks = (await uimRepo.GetAllAsync(
                    x => x.IdInscriptionModality == inscription.Id && x.StatusRegister)).ToList();

                var targetLink = activeLinks.FirstOrDefault(x => x.IdUser == request.UserId);
                if (targetLink == null)
                {
                    throw new KeyNotFoundException(
                        $"No se encontró un vínculo activo del estudiante con ID {request.UserId} en la inscripción {request.InscriptionModalityId}.");
                }

                if (activeLinks.Count <= 1)
                {
                    throw new InvalidOperationException(
                        "La inscripción debe mantener al menos un estudiante vinculado. Para retirar al único estudiante utilice la eliminación de la inscripción.");
                }

                var now = DateTimeOffset.UtcNow;
                targetLink.StatusRegister = false;
                targetLink.UpdatedAt = now;
                targetLink.IdUserUpdatedAt = adminUserId;
                targetLink.OperationRegister = RemovedByAdminOperation;

                await uimRepo.UpdatePartialAsync(targetLink, new Expression<Func<UserInscriptionModality, object?>>[]
                {
                    x => x.StatusRegister,
                    x => x.UpdatedAt,
                    x => x.IdUserUpdatedAt,
                    x => x.OperationRegister
                });

                // Revocar de forma segura todos los permisos progresivos de la modalidad al estudiante retirado
                var modality = await _unitOfWork.GetRepository<Modality, int>().GetByIdAsync(inscription.IdModality);
                var revokedPermsCount = 0;
                if (modality != null)
                {
                    revokedPermsCount = await PermissionAssignmentService.RevokeModalityPermissionsIfUnusedAsync(
                        _unitOfWork,
                        inscription.Id,
                        modality.Id,
                        modality.Code,
                        new[] { request.UserId },
                        adminUserId,
                        cancellationToken);
                }

                var targetUser = await _unitOfWork.GetRepository<User, int>().GetByIdAsync(request.UserId);
                var studentDesc = targetUser != null
                    ? $"{targetUser.FirstName} {targetUser.LastName} ({targetUser.Identification})"
                    : $"UserId={request.UserId}";

                await ObservationHistoryHelper.CreateAsync(
                    _unitOfWork,
                    entityType: nameof(InscriptionModality),
                    entityId: inscription.Id,
                    evaluatorId: adminUserId,
                    evaluationTypeCode: EvaluationTypeCodes.InscriptionModality,
                    observations: $"Integrante retirado por administrador: {studentDesc}.",
                    cancellationToken: cancellationToken,
                    result: RemovedByAdminOperation,
                    requireAuditPersistence: true);

                await _unitOfWork.CommitAsync(cancellationToken);
                await tx.CommitAsync(cancellationToken);

                _logger.LogInformation(
                    "InscriptionModality Id={Id}: Admin UserId={AdminId} removed student UserId={StudentId}. RevokedPermissions={Perms}",
                    inscription.Id,
                    adminUserId,
                    request.UserId,
                    revokedPermsCount);
            }

            return await _mediator.Send(
                new GetInscriptionWithStudentsQuery(request.InscriptionModalityId, request.CurrentUser),
                cancellationToken);
        }
    }
}
