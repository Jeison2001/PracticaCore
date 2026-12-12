using Domain.Common;

namespace Domain.Events
{
    /// <summary>
    /// Se dispara cuando el estado de un Emprendimiento cambia.
    /// Escucha sobre la tabla Entrepreneurship.
    /// </summary>
    public record EntrepreneurshipStateChangedEvent(
        int InscriptionModalityId,
        int NewStateStageId,
        int OldStateStageId,
        int TriggeredByUserId) : BaseEvent;
}
