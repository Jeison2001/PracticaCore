namespace Application.Shared.DTOs.Entrepreneurships
{
    public record EntrepreneurshipDto : BaseDto<int>
    {
        public int IdStateStage { get; set; }
        public string? InitiativeTitle { get; set; }
        public string? EconomicSector { get; set; }
        public string? MethodologicalAdvisorName { get; set; }
        public int? IdMethodologicalAdvisor { get; set; }
        public string? ThematicAdvisorName { get; set; }
        public DateTimeOffset? PitchApprovalDate { get; set; }
        public string? Observations { get; set; }
    }
}

