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
    /// Ejecuta el borrado lógico controlado (anulación atómica en cascada sin restricción de etapa)
    /// de una inscripción de modalidad: desactiva todas las extensiones activas, documentos,
    /// asignaciones docentes (liberando cupos MaxAssignments), evaluaciones, vínculos de estudiantes,
    /// revoca todos los permisos progresivos multifase de la modalidad y registra trazabilidad en Evaluation.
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

            var studentUserIds = activeStudentLinks
                .Select(x => x.IdUser)
                .Distinct()
                .ToList();

            // 2. Desactivar TODAS las extensiones activas vinculadas a inscription.Id
            var deactivatedExtensionsCount = 0;
            foreach (var extension in evaluation.ActiveExtensions)
            {
                await DeactivateExtensionAsync(extension, now, auditUserId, cancellationToken);
                deactivatedExtensionsCount++;
            }
            var deactivatedInitialExtension = deactivatedExtensionsCount > 0;

            // 3. Desactivar TODOS los Document activos de la inscripción
            var docRepo = _unitOfWork.GetRepository<Document, int>();
            var activeDocs = (await docRepo.GetAllAsync(
                d => d.IdInscriptionModality == inscription.Id && d.StatusRegister)).ToList();
            foreach (var doc in activeDocs)
            {
                await SoftDeleteEntityAsync(doc, now, auditUserId);
            }

            // 4. Desactivar TODAS las TeachingAssignment activas de la inscripción (liberando cupos MaxAssignments sin sobrescribir RevocationDate previa)
            var taRepo = _unitOfWork.GetRepository<TeachingAssignment, int>();
            var activeAssignments = (await taRepo.GetAllAsync(
                ta => ta.IdInscriptionModality == inscription.Id && ta.StatusRegister)).ToList();
            var deactivatedTeachingAssignmentsCount = 0;
            foreach (var assignment in activeAssignments)
            {
                var wasUnrevoked = assignment.RevocationDate == null;
                assignment.StatusRegister = false;
                assignment.RevocationDate ??= now;
                assignment.UpdatedAt = now;
                assignment.IdUserUpdatedAt = auditUserId;
                assignment.OperationRegister = CancelledByInscriptionOperation;

                await taRepo.UpdatePartialAsync(assignment, new Expression<Func<TeachingAssignment, object?>>[]
                {
                    x => x.StatusRegister,
                    x => x.RevocationDate,
                    x => x.UpdatedAt,
                    x => x.IdUserUpdatedAt,
                    x => x.OperationRegister
                });

                if (wasUnrevoked)
                    deactivatedTeachingAssignmentsCount++;
            }

            // 5. Desactivar TODAS las Evaluation activas de la inscripción y sus modalidades
            var evalRepo = _unitOfWork.GetRepository<Evaluation, int>();
            var activeEvaluations = (await evalRepo.GetAllAsync(
                e => e.EntityId == inscription.Id && e.StatusRegister))
                .Where(e => InscriptionDeletionGuardService.ModalityEvaluationEntityTypes.Contains(e.EntityType))
                .ToList();
            foreach (var eval in activeEvaluations)
            {
                await SoftDeleteEntityAsync(eval, now, auditUserId);
            }

            // 6. Desactivar vínculos estudiante-inscripción con marca auditable diferenciada de REJECTED_BY_COSTUDENT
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

            // 7. Desactivar la InscriptionModality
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

            // 8. Revocar TODOS los permisos progresivos multifase de la modalidad (si no vienen de rol ni otra inscripción activa)
            var revokedPermissionsCount = 0;
            if (evaluation.Modality != null && studentUserIds.Count > 0)
            {
                revokedPermissionsCount = await PermissionAssignmentService.RevokeModalityPermissionsIfUnusedAsync(
                    _unitOfWork,
                    inscription.Id,
                    evaluation.Modality.Id,
                    evaluation.Modality.Code,
                    studentUserIds,
                    auditUserId,
                    cancellationToken);
            }

            // 9. Registrar trazabilidad completa en historial de observaciones (Evaluation)
            await ObservationHistoryHelper.CreateAsync(
                _unitOfWork,
                entityType: nameof(InscriptionModality),
                entityId: inscription.Id,
                evaluatorId: adminUserId,
                evaluationTypeCode: EvaluationTypeCodes.InscriptionModality,
                observations: $"Inscripción eliminada (borrado lógico en cascada) por administrador. Motivo: {trimmedReason}",
                cancellationToken: cancellationToken,
                result: "ANULADO",
                requireAuditPersistence: true);

            await _unitOfWork.CommitAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);

            _logger.LogInformation(
                "InscriptionModality Id={Id} cascade soft-deleted by UserId={UserId}. Extensions={Ext}, Docs={Docs}, Teachers={Teachers}, Evals={Evals}, Students={Students}, RevokedPermissions={Perms}",
                inscription.Id,
                auditUserId,
                deactivatedExtensionsCount,
                activeDocs.Count,
                activeAssignments.Count,
                activeEvaluations.Count,
                activeStudentLinks.Count,
                revokedPermissionsCount);

            return new DeleteInscriptionModalityResponseDto
            {
                InscriptionModalityId = inscription.Id,
                DeactivatedInitialExtension = deactivatedInitialExtension,
                DeactivatedExtensionsCount = deactivatedExtensionsCount,
                DeactivatedDocumentsCount = activeDocs.Count,
                DeactivatedTeachingAssignmentsCount = deactivatedTeachingAssignmentsCount,
                DeactivatedEvaluationsCount = activeEvaluations.Count,
                DeactivatedStudentLinksCount = activeStudentLinks.Count,
                RevokedModalityPermissionsCount = revokedPermissionsCount,
                Reason = trimmedReason
            };
        }

        private async Task DeactivateExtensionAsync(
            BaseEntity<int> extensionEntity,
            DateTimeOffset now,
            int? auditUserId,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            switch (extensionEntity)
            {
                case Proposal p:
                    await SoftDeleteEntityAsync(p, now, auditUserId);
                    break;
                case PreliminaryProject pp:
                    await SoftDeleteEntityAsync(pp, now, auditUserId);
                    break;
                case ProjectFinal pf:
                    await SoftDeleteEntityAsync(pf, now, auditUserId);
                    break;
                case ProjectPresentation pres:
                    await SoftDeleteEntityAsync(pres, now, auditUserId);
                    break;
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
