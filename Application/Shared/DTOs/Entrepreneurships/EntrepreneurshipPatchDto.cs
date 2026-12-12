namespace Application.Shared.DTOs.Entrepreneurships
{
    public record EntrepreneurshipPatchDto
    {
        public int? IdStateStage { get; set; }
        public string? Observations { get; set; }
    }
}
