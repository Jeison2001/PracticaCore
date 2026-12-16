using Application.Shared.DTOs.Users;
using Domain.Entities;
using Domain.Interfaces.Repositories;

namespace Application.Features.Shared.Services
{
    /// <summary>
    /// Resultado interno de evaluación de elegibilidad para eliminación física de un usuario.
    /// </summary>
    public sealed record UserDeletionEvaluation(
        UserDeletionEligibilityDto Eligibility,
        User User);

    /// <summary>
    /// Evalúa si un usuario puede ser eliminado físicamente de la base de datos:
    /// únicamente se permite cuando no es el usuario autenticado actual y no posee
    /// ningún historial (activo o inactivo) ni referencias de auditoría en tablas con FK a User.
    /// </summary>
    public static class UserDeletionGuardService
    {
        public static async Task<UserDeletionEvaluation> EvaluateAsync(
            IUnitOfWork unitOfWork,
            int userId,
            int? currentUserId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var user = await unitOfWork.GetRepository<User, int>().GetByIdAsync(userId);
            if (user == null)
            {
                throw new KeyNotFoundException($"No se encontró el usuario con ID {userId}.");
            }

            var blockingReasons = new List<string>();

            if (currentUserId.HasValue && currentUserId.Value == userId)
            {
                blockingReasons.Add("No puede eliminar su propio usuario.");
            }

            if (await unitOfWork.GetRepository<UserInscriptionModality, int>()
                .AnyAsync(x => x.IdUser == userId || x.IdUserCreatedAt == userId || x.IdUserUpdatedAt == userId, cancellationToken))
            {
                blockingReasons.Add("El usuario tiene historial de inscripciones de modalidad de grado.");
            }

            if (await unitOfWork.GetRepository<Document, int>()
                .AnyAsync(d => d.IdUserCreatedAt == userId || d.IdUserUpdatedAt == userId, cancellationToken))
            {
                blockingReasons.Add("El usuario registra historial de carga o modificación de documentos.");
            }

            if (await unitOfWork.GetRepository<Evaluation, int>()
                .AnyAsync(e => e.IdEvaluator == userId || e.IdUserCreatedAt == userId || e.IdUserUpdatedAt == userId, cancellationToken))
            {
                blockingReasons.Add("El usuario registra historial de evaluaciones u observaciones.");
            }

            if (await unitOfWork.GetRepository<TeachingAssignment, int>()
                .AnyAsync(ta => ta.IdTeacher == userId || ta.IdUserCreatedAt == userId || ta.IdUserUpdatedAt == userId, cancellationToken))
            {
                blockingReasons.Add("El usuario tiene historial de asignaciones docentes.");
            }

            if (await unitOfWork.GetRepository<TeacherEnabledCargo, int>()
                .AnyAsync(tec => tec.IdUser == userId || tec.IdUserCreatedAt == userId || tec.IdUserUpdatedAt == userId, cancellationToken))
            {
                blockingReasons.Add("El usuario tiene cargos docentes habilitados registrados.");
            }

            if (await unitOfWork.GetRepository<TeacherResearchProfile, int>()
                .AnyAsync(trp => trp.IdUser == userId || trp.IdUserCreatedAt == userId || trp.IdUserUpdatedAt == userId, cancellationToken))
            {
                blockingReasons.Add("El usuario tiene perfil de investigación docente registrado.");
            }

            if (await HasAuditReferencesInSystemAsync(unitOfWork, userId, cancellationToken))
            {
                blockingReasons.Add("El usuario figura como autor o editor de registros académicos o de configuración en el sistema.");
            }

            var eligibility = new UserDeletionEligibilityDto
            {
                UserId = userId,
                CanDelete = blockingReasons.Count == 0,
                BlockingReasons = blockingReasons
            };

            return new UserDeletionEvaluation(eligibility, user);
        }

        private static async Task<bool> HasAuditReferencesInSystemAsync(
            IUnitOfWork unitOfWork,
            int userId,
            CancellationToken cancellationToken)
        {
            if (await HasAuditReferenceAsync<InscriptionModality>(unitOfWork, userId, cancellationToken)) return true;
            if (await HasAuditReferenceAsync<Proposal>(unitOfWork, userId, cancellationToken)) return true;
            if (await HasAuditReferenceAsync<PreliminaryProject>(unitOfWork, userId, cancellationToken)) return true;
            if (await HasAuditReferenceAsync<ProjectFinal>(unitOfWork, userId, cancellationToken)) return true;
            if (await HasAuditReferenceAsync<ProjectPresentation>(unitOfWork, userId, cancellationToken)) return true;
            if (await HasAuditReferenceAsync<AcademicPractice>(unitOfWork, userId, cancellationToken)) return true;
            if (await HasAuditReferenceAsync<AcademicAverage>(unitOfWork, userId, cancellationToken)) return true;
            if (await HasAuditReferenceAsync<CoTerminal>(unitOfWork, userId, cancellationToken)) return true;
            if (await HasAuditReferenceAsync<Entrepreneurship>(unitOfWork, userId, cancellationToken)) return true;
            if (await HasAuditReferenceAsync<SaberPro>(unitOfWork, userId, cancellationToken)) return true;
            if (await HasAuditReferenceAsync<ScientificArticle>(unitOfWork, userId, cancellationToken)) return true;
            if (await HasAuditReferenceAsync<Seminar>(unitOfWork, userId, cancellationToken)) return true;
            if (await HasAuditReferenceAsync<DocumentClass>(unitOfWork, userId, cancellationToken)) return true;
            if (await HasAuditReferenceAsync<TypeTeachingAssignment>(unitOfWork, userId, cancellationToken)) return true;
            if (await HasAuditReferenceAsync<SlaAlertConfiguration>(unitOfWork, userId, cancellationToken)) return true;
            if (await HasAuditReferenceAsync<EmailAlertDispatchLog>(unitOfWork, userId, cancellationToken)) return true;

            // Referencia de auditoría sobre otros usuarios creados o editados por este usuario
            if (await unitOfWork.GetRepository<User, int>()
                .AnyAsync(u => u.Id != userId && (u.IdUserCreatedAt == userId || u.IdUserUpdatedAt == userId), cancellationToken))
            {
                return true;
            }

            return false;
        }

        private static Task<bool> HasAuditReferenceAsync<TEntity>(
            IUnitOfWork unitOfWork,
            int userId,
            CancellationToken cancellationToken) where TEntity : BaseEntity<int>
        {
            return unitOfWork.GetRepository<TEntity, int>()
                .AnyAsync(e => e.IdUserCreatedAt == userId || e.IdUserUpdatedAt == userId, cancellationToken);
        }
    }
}
