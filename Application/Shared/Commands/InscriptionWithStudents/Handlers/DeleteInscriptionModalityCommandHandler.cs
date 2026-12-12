using System.Linq.Expressions;
using Application.Common.Services;
using Application.Features.Shared.Services;
using Application.Shared.DTOs.InscriptionWithStudents;
using Domain.Constants;
using Domain.Entities;
using Domain.Exceptions;
using Domain.Interfaces.Repositories;
using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.Shared.Commands.InscriptionWithStudents.Handlers
{
    /// <summary>
    /// Ejecuta el borrado lógico controlado (anulación atómica) de una inscripción de modalidad
    /// cuando no registra avance en fases posteriores ni documentos/docentes/evaluaciones dependientes.
    /// Desactiva también el registro esqueleto inicial de modalidad (si existe sin avance),
    /// los vínculos de estudiantes y revoca de forma segura los permisos progresivos otorgados por esa modalidad.
    /// </summary>
    public class DeleteInscriptionModalityCommandHandler
        : IRequestHandler<DeleteInscriptionModalityCommand, DeleteInscriptionModalityResponseDto>
    {
        public const string CancelledByInscriptionOperation = "ANULADO_POR_INSCRIPCION";
        private const string AdminCancelledPrefix = "ANULADO_ADMIN: ";
        private const int MaxOperationRegisterLength = 250;

        private readonly IUnitOfWork _unitOfWork;
        private readonly IInscriptionWithStudentsRepository _inscriptionWithStudentsRepository;
        private readonly ILogger<DeleteInscriptionModalityCommandHandler> _logger;

        public DeleteInscriptionModalityCommandHandler(
            IUnitOfWork unitOfWork,
            IInscriptionWithStudentsRepository inscriptionWithStudentsRepository,
            ILogger<DeleteInscriptionModalityCommandHandler> logger)
        {
            _unitOfWork = unitOfWork;
            _inscriptionWithStudentsRepository = inscriptionWithStudentsRepository;
            _logger = logger;
        }

        public async Task<DeleteInscriptionModalityResponseDto> Handle(
            DeleteInscriptionModalityCommand request,
            CancellationToken cancellationToken)
        {
            if (request.CurrentUser?.UserId is not int adminUserId || adminUserId <= 0)
            {
                throw new ForbiddenAccessException("Usuario administrador autenticado requerido para eliminar una inscripción.");
            }

            var trimmedReason = (request.Reason ?? string.Empty).Trim();
            if (trimmedReason.Length < 5)
            {
                throw new ValidationException(new[]
                {
                    new ValidationFailure(nameof(request.Reason), "Debe proporcionar un motivo de eliminación de al menos 5 caracteres.")
                });
            }
            if (trimmedReason.Length > 500)
            {
                throw new ValidationException(new[]
                {
                    new ValidationFailure(nameof(request.Reason), "El motivo de eliminación no puede superar los 500 caracteres.")
                });
            }

            await using var tx = await _unitOfWork.BeginTransactionAsync(cancellationToken);
            await _inscriptionWithStudentsRepository.GetByIdForUpdateAsync(
                request.InscriptionModalityId,
                cancellationToken);

            var evaluation = await InscriptionDeletionGuardService.EvaluateAsync(
                _unitOfWork,
                request.InscriptionModalityId,
                cancellationToken);

            if (!evaluation.Eligibility.CanDelete)
            {
                throw new InvalidOperationException(string.Join(" ", evaluation.Eligibility.BlockingReasons));
            }

            var now = DateTimeOffset.UtcNow;
            int? auditUserId = adminUserId;
            var inscription = evaluation.Inscription;

            // 1. Obtener vínculos activos de estudiantes ANTES de desactivarlos (para revocar permisos progresivos)
            var uimRepo = _unitOfWork.GetRepository<UserInscriptionModality, int>();
            var activeStudentLinks = (await uimRepo.GetAllAsync(
                uim => uim.IdInscriptionModality == inscription.Id && uim.StatusRegister)).ToList();

            var confirmedUserIds = activeStudentLinks
                .Where(x => x.IsConfirmed)
                .Select(x => x.IdUser)
                .Distinct()
                .ToList();

            // 2. Desactivar registro esqueleto inicial de la modalidad (si se creó automáticamente sin avance)
            var deactivatedInitialExtension = false;
            if (evaluation.InitialExtensionEntity != null)
            {
                await DeactivateInitialExtensionAsync(
                    evaluation.InitialExtensionEntity,
                    now,
                    auditUserId,
                    cancellationToken);
                deactivatedInitialExtension = true;
            }

            // 3. Desactivar vínculos estudiante-inscripción con marca auditable diferenciada de REJECTED_BY_COSTUDENT
            foreach (var link in activeStudentLinks)
            {
                link.StatusRegister = false;
                link.UpdatedAt = now;
                link.IdUserUpdatedAt = auditUserId;
                link.OperationRegister = CancelledByInscriptionOperation;

                await uimRepo.UpdatePartialAsync(link, new Expression<Func<UserInscriptionModality, object?>>[]
                {
                    x => x.StatusRegister,
                    x => x.UpdatedAt,
                    x => x.IdUserUpdatedAt,
                    x => x.OperationRegister
                });
            }

            // 4. Desactivar la InscriptionModality
            var fullOperation = $"{AdminCancelledPrefix}{trimmedReason}";
            inscription.StatusRegister = false;
            inscription.UpdatedAt = now;
            inscription.IdUserUpdatedAt = auditUserId;
            inscription.OperationRegister = fullOperation.Length <= MaxOperationRegisterLength
                ? fullOperation
                : fullOperation[..MaxOperationRegisterLength];

            await _unitOfWork.GetRepository<InscriptionModality, int>().UpdatePartialAsync(
                inscription,
                new Expression<Func<InscriptionModality, object?>>[]
                {
                    x => x.StatusRegister,
                    x => x.UpdatedAt,
                    x => x.IdUserUpdatedAt,
                    x => x.OperationRegister
                });

            // 5. Revocar permisos progresivos de la modalidad (solo si aplican y no vienen de un rol ni de otra inscripción activa)
            var revokedPermissionsCount = 0;
            if (evaluation.Eligibility.WillRevokeModalityPermissions &&
                evaluation.Modality != null &&
                confirmedUserIds.Count > 0)
            {
                revokedPermissionsCount = await PermissionAssignmentService.RevokeModalityPermissionsIfUnusedAsync(
                    _unitOfWork,
                    inscription.Id,
                    evaluation.Modality.Id,
                    evaluation.Modality.Code,
                    confirmedUserIds,
                    auditUserId,
                    cancellationToken);
            }

            // 6. Registrar trazabilidad completa en historial de observaciones (Evaluation)
            await ObservationHistoryHelper.CreateAsync(
                _unitOfWork,
                entityType: nameof(InscriptionModality),
                entityId: inscription.Id,
                evaluatorId: adminUserId,
                evaluationTypeCode: EvaluationTypeCodes.InscriptionModality,
                observations: $"Inscripción eliminada (borrado lógico) por administrador. Motivo: {trimmedReason}",
                cancellationToken: cancellationToken,
                result: "ANULADO",
                requireAuditPersistence: true);

            await _unitOfWork.CommitAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);

            _logger.LogInformation(
                "InscriptionModality Id={Id} soft-deleted by UserId={UserId}. DeactivatedExtension={Ext}, DeactivatedStudents={Students}, RevokedPermissions={Perms}",
                inscription.Id,
                auditUserId,
                deactivatedInitialExtension,
                activeStudentLinks.Count,
                revokedPermissionsCount);

            return new DeleteInscriptionModalityResponseDto
            {
                InscriptionModalityId = inscription.Id,
                DeactivatedInitialExtension = deactivatedInitialExtension,
                DeactivatedStudentLinksCount = activeStudentLinks.Count,
                RevokedModalityPermissionsCount = revokedPermissionsCount,
                Reason = trimmedReason
            };
        }

        private async Task DeactivateInitialExtensionAsync(
            BaseEntity<int> extensionEntity,
            DateTimeOffset now,
            int? auditUserId,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            switch (extensionEntity)
            {
                case AcademicPractice ap:
                    await SoftDeleteEntityAsync(ap, now, auditUserId);
                    break;
                case CoTerminal ct:
                    await SoftDeleteEntityAsync(ct, now, auditUserId);
                    break;
                case Seminar s:
                    await SoftDeleteEntityAsync(s, now, auditUserId);
                    break;
                case ScientificArticle sa:
                    await SoftDeleteEntityAsync(sa, now, auditUserId);
                    break;
                case AcademicAverage aa:
                    await SoftDeleteEntityAsync(aa, now, auditUserId);
                    break;
                case SaberPro sp:
                    await SoftDeleteEntityAsync(sp, now, auditUserId);
                    break;
                case Entrepreneurship en:
                    await SoftDeleteEntityAsync(en, now, auditUserId);
                    break;
            }
        }

        private async Task SoftDeleteEntityAsync<TEntity>(
            TEntity entity,
            DateTimeOffset now,
            int? auditUserId) where TEntity : BaseEntity<int>
        {
            entity.StatusRegister = false;
            entity.UpdatedAt = now;
            entity.IdUserUpdatedAt = auditUserId;
            entity.OperationRegister = CancelledByInscriptionOperation;

            await _unitOfWork.GetRepository<TEntity, int>().UpdatePartialAsync(
                entity,
                new Expression<Func<TEntity, object?>>[]
                {
                    x => x.StatusRegister,
                    x => x.UpdatedAt,
                    x => x.IdUserUpdatedAt,
                    x => x.OperationRegister
                });
        }
    }
}
