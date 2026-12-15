namespace Application.Shared.DTOs.Entrepreneurships
{
    public record EntrepreneurshipPatchDto
    {
        public int? IdStateStage { get; set; }
        public string? Observations { get; set; }
        public string? InitiativeTitle { get; set; }
        public string? EconomicSector { get; set; }
        public string? MethodologicalAdvisorName { get; set; }
        /// <summary>ID del docente habilitado con cargo ASESOR designado por la UE.
        /// 0 = limpiar (sin asesor). El nombre se deriva del usuario en el backend.</summary>
        public int? IdMethodologicalAdvisor { get; set; }
    }
}
