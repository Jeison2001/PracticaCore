using Domain.Entities;
using Domain.Enums;
using Domain.Interfaces.Services.Notifications.Handlers;
using Domain.Interfaces.Services.Notifications;
using Domain.Interfaces.Services.Notifications.Builders;
using Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Application.Common.Services.Notifications.Handlers
{
    public class EntrepreneurshipChangeHandler : IEntityChangeHandler<Entrepreneurship, int>
    {
        private readonly IEmailNotificationQueueService _queueService;
        private readonly IEntrepreneurshipEventDataBuilder _eventDataBuilder;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ILogger<EntrepreneurshipChangeHandler> _logger;

        public EntrepreneurshipChangeHandler(IEmailNotificationQueueService queueService, IEntrepreneurshipEventDataBuilder eventDataBuilder, IUnitOfWork unitOfWork, ILogger<EntrepreneurshipChangeHandler> logger)
        { _queueService = queueService; _eventDataBuilder = eventDataBuilder; _unitOfWork = unitOfWork; _logger = logger; }

        public async Task HandleChangeAsync(Entrepreneurship oldEntity, Entrepreneurship newEntity, CancellationToken ct = default)
        {
            if (oldEntity.IdStateStage == newEntity.IdStateStage) return;
            var eventName = await GetEventNameAsync(newEntity.IdStateStage, oldEntity.IdStateStage);
            if (string.IsNullOrEmpty(eventName)) return;
            var data = await _eventDataBuilder.BuildEventDataAsync(newEntity.Id, eventName);
            if (data.Count > 0) _queueService.EnqueueEventNotification(eventName, data);
        }

        public Task HandleCreationAsync(Entrepreneurship entity, CancellationToken ct = default) => Task.CompletedTask;

        private async Task<string> GetEventNameAsync(int newStateStageId, int oldStateStageId)
        {
            var repo = _unitOfWork.GetRepository<StateStage, int>();
            var newState = await repo.GetByIdAsync(newStateStageId);
            var newCode = (newState?.Code ?? string.Empty).Trim().ToUpperInvariant();

            if (newCode == nameof(StateStageCodeEnum.EMP_PLAN_PENDIENTE))
            {
                var oldState = oldStateStageId > 0 ? await repo.GetByIdAsync(oldStateStageId) : null;
                var oldCode = (oldState?.Code ?? string.Empty).Trim();
                if (oldCode.StartsWith("EMP_PROP_", StringComparison.OrdinalIgnoreCase))
                {
                    return "EMP_FASE1_APPROVED";
                }

                return string.Empty;
            }

            if (newCode.Contains(nameof(StateStageCodeEnum.EMP_PROP_RADICADO), StringComparison.Ordinal)) return "EMP_FASE1_SUBMITTED";
            if (newCode.Contains(nameof(StateStageCodeEnum.EMP_PROP_APROBADO), StringComparison.Ordinal)) return "EMP_FASE1_APPROVED";
            if (newCode.Contains(nameof(StateStageCodeEnum.EMP_PROP_OBSERVACIONES), StringComparison.Ordinal)) return "EMP_FASE1_OBSERVATIONS";
            if (newCode.Contains(nameof(StateStageCodeEnum.EMP_PROP_RECHAZADO), StringComparison.Ordinal)) return "EMP_FASE1_REJECTED";
            if (newCode.Contains(nameof(StateStageCodeEnum.EMP_PLAN_RADICADO), StringComparison.Ordinal)) return "EMP_FASE2_SUBMITTED";
            if (newCode.Contains(nameof(StateStageCodeEnum.EMP_PLAN_APROBADO), StringComparison.Ordinal)) return "EMP_FASE2_APPROVED";
            if (newCode.Contains(nameof(StateStageCodeEnum.EMP_PLAN_OBSERVACIONES), StringComparison.Ordinal)) return "EMP_FASE2_OBSERVATIONS";
            if (newCode.Contains(nameof(StateStageCodeEnum.EMP_PLAN_RECHAZADO), StringComparison.Ordinal)) return "EMP_FASE2_REJECTED";
            return string.Empty;
        }
    }
}
