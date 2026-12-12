using Application.Common.Helpers;
using Domain.Entities;
using Domain.Enums;
using Domain.Interfaces.Repositories;
using Domain.Interfaces.Services.Notifications;
using Domain.Interfaces.Services.Notifications.Builders;
using Microsoft.Extensions.Logging;

namespace Application.Common.Services.Notifications.Builders
{
    public class EntrepreneurshipEventDataBuilder : MinorModalityEventDataBuilderBase, IEntrepreneurshipEventDataBuilder
    {
        public EntrepreneurshipEventDataBuilder(IUnitOfWork unitOfWork, IStudentDataService studentDataService, ILogger<EntrepreneurshipEventDataBuilder> logger)
            : base(unitOfWork, studentDataService, logger) { }

        public async Task<Dictionary<string, object>> BuildEventDataAsync(int entityId, string eventType)
        {
            try
            {
                var inscription = await GetInscriptionAsync(entityId);
                if (inscription == null) return [];

                var entityRepo = _unitOfWork.GetRepository<Entrepreneurship, int>();
                var entity = await entityRepo.GetByIdAsync(entityId);
                if (entity == null) return [];

                var stateStageRepo = _unitOfWork.GetRepository<StateStage, int>();
                var stateStage = await stateStageRepo.GetByIdAsync(entity.IdStateStage);

                var effectiveStateStageId = entity.IdStateStage;
                var effectiveStateCode = stateStage?.Code ?? string.Empty;

                // Cuando AdvanceEntrepreneurshipPhaseHandler auto-promueve a EMP_PLAN_PENDIENTE dentro del mismo
                // CommitAsync, la notificación EMP_FASE1_APPROVED debe reflejar el estado aprobado de Fase 1.
                if (string.Equals(eventType, "EMP_FASE1_APPROVED", StringComparison.OrdinalIgnoreCase) &&
                    effectiveStateCode.StartsWith("EMP_PLAN_", StringComparison.OrdinalIgnoreCase))
                {
                    var approvedPhase1State = await stateStageRepo.GetFirstOrDefaultAsync(
                        s => s.Code == nameof(StateStageCodeEnum.EMP_PROP_APROBADO) && s.StatusRegister,
                        CancellationToken.None);

                    if (approvedPhase1State != null)
                    {
                        effectiveStateStageId = approvedPhase1State.Id;
                        effectiveStateCode = approvedPhase1State.Code;
                    }
                    else
                    {
                        effectiveStateCode = nameof(StateStageCodeEnum.EMP_PROP_APROBADO);
                    }
                }

                var phaseLabel = GetPhaseLabel(effectiveStateCode);
                var data = await BuildBaseDataAsync(
                    inscription,
                    effectiveStateStageId,
                    eventType,
                    phaseLabel,
                    entity.UpdatedAt ?? entity.CreatedAt,
                    entity.Observations);
                data["InitiativeTitle"] = entity.InitiativeTitle ?? "-";
                data["EconomicSector"] = entity.EconomicSector ?? "-";
                data["MethodologicalAdvisorName"] = entity.MethodologicalAdvisorName ?? "-";
                data["ThematicAdvisorName"] = entity.ThematicAdvisorName ?? "-";
                data["PitchApprovalDate"] = NotificationFormattingHelper.ToColombiaCalendarDate(entity.PitchApprovalDate, "-");
                return data;
            }
            catch (Exception ex) { _logger.LogError(ex, "Error building Entrepreneurship event data"); return []; }
        }

        private static string GetPhaseLabel(string stateStageCode)
        {
            if (stateStageCode.StartsWith("EMP_PROP_", StringComparison.OrdinalIgnoreCase)) return "Emprendimiento - Fase 1: Propuesta / Modelo de Negocio";
            if (stateStageCode.StartsWith("EMP_PLAN_", StringComparison.OrdinalIgnoreCase)) return "Emprendimiento - Fase 2: Plan de Negocios";
            return "Emprendimiento";
        }
    }
}
