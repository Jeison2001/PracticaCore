using Domain.Events;

namespace Domain.Entities
{
    public class Entrepreneurship : BaseEntity<int>
    {
        private int _idStateStage;
        public int IdStateStage
        {
            get => _idStateStage;
            set
            {
                if (_idStateStage != value && _idStateStage != 0)
                {
                    AddDomainEvent(new EntrepreneurshipStateChangedEvent(Id, value, _idStateStage, IdUserUpdatedAt ?? IdUserCreatedAt ?? 1));
                }
                _idStateStage = value;
            }
        }
        public string? InitiativeTitle { get; set; }
        public string? EconomicSector { get; set; }
        public string? MethodologicalAdvisorName { get; set; }
        public int? IdMethodologicalAdvisor { get; set; }
        public string? ThematicAdvisorName { get; set; }
        public DateTimeOffset? PitchApprovalDate { get; set; }
        public string? Observations { get; set; }

        // Navigation properties
        public virtual InscriptionModality InscriptionModality { get; set; } = null!;
        public virtual StateStage StateStage { get; set; } = null!;
    }
}
