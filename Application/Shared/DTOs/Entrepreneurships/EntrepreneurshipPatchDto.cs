namespace Application.Shared.DTOs.Entrepreneurships
{
    public record EntrepreneurshipPatchDto
    {
        public int? IdStateStage { get; set; }
        public string? Observations { get; set; }
        public string? InitiativeTitle { get; set; }
        public string? EconomicSector { get; set; }
        public string? MethodologicalAdvisorName { get; set; }
    }
}
