using Domain.Constants;
using Domain.Entities;
using Domain.Interfaces.Repositories;

namespace Application.Common.Services
{
    /// <summary>
    /// Sincroniza el respaldo textual Entrepreneurship.ThematicAdvisorName con la asignación
    /// docente activa y confirmada de cargo ASESOR de la modalidad EMPRENDIMIENTO.
    /// Recalcula el valor completo: lo fija al designar/confirmar y lo limpia al revocar,
    /// de modo que puede invocarse idempotentemente desde cualquier handler de asignaciones.
    /// </summary>
    internal static class EntrepreneurshipThematicAdvisorSync
    {
        public const string AsesorCode = "ASESOR";

        public static async Task SyncAsync(
            IUnitOfWork unitOfWork,
            int inscriptionModalityId,
            int? actorUserId,
            CancellationToken cancellationToken = default)
        {
            var entrepreneurshipRepo = unitOfWork.GetRepository<Entrepreneurship, int>();
            var entrepreneurship = await entrepreneurshipRepo.GetByIdAsync(inscriptionModalityId);
            if (entrepreneurship == null || !entrepreneurship.StatusRegister)
                return;

            var inscription = await unitOfWork.GetRepository<InscriptionModality, int>()
                .GetByIdAsync(inscriptionModalityId);
            if (inscription == null || !inscription.StatusRegister)
                return;

            var modality = await unitOfWork.GetRepository<Modality, int>()
                .GetByIdAsync(inscription.IdModality);
            if (modality == null ||
                !string.Equals(modality.Code, ModalityCodes.Emprendimiento, StringComparison.OrdinalIgnoreCase))
                return;

            var asesorTypes = await unitOfWork.GetRepository<TypeTeachingAssignment, int>()
                .GetAllAsync(x => x.Code == AsesorCode && x.StatusRegister);
            var asesorTypeIds = (asesorTypes ?? Enumerable.Empty<TypeTeachingAssignment>())
                .Select(t => t.Id)
                .ToList();
            if (asesorTypeIds.Count == 0)
                return;

            var asesorAssignment = await unitOfWork.GetRepository<TeachingAssignment, int>()
                .GetFirstOrDefaultAsync(
                    x => x.IdInscriptionModality == inscriptionModalityId &&
                         asesorTypeIds.Contains(x.IdTypeTeachingAssignment) &&
                         x.IsConfirmed &&
                         x.StatusRegister &&
                         !x.EsMetodologico,
                    cancellationToken);

            string? advisorName = null;
            if (asesorAssignment != null)
            {
                var teacher = await unitOfWork.GetRepository<User, int>()
                    .GetByIdAsync(asesorAssignment.IdTeacher);
                if (teacher != null)
                    advisorName = string.Join(" ", teacher.FirstName, teacher.LastName).Trim();
            }

            if (string.Equals(entrepreneurship.ThematicAdvisorName, advisorName, StringComparison.Ordinal))
                return;

            entrepreneurship.ThematicAdvisorName = advisorName;
            entrepreneurship.IdUserUpdatedAt = actorUserId;
            entrepreneurship.UpdatedAt = DateTimeOffset.UtcNow;

            await entrepreneurshipRepo.UpdatePartialAsync(
                entrepreneurship,
                new System.Linq.Expressions.Expression<Func<Entrepreneurship, object?>>[]
                {
                    x => x.ThematicAdvisorName,
                    x => x.IdUserUpdatedAt,
                    x => x.UpdatedAt
                });
            await unitOfWork.CommitAsync(cancellationToken);
        }
    }
}
