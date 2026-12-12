namespace Application.Shared.DTOs.Evaluations
{
    /// <summary>
    /// Payload para registrar una observación de acompañamiento docente
    /// (DIRECTOR, CO_DIRECTOR o ASESOR) sobre una entidad de una inscripción.
    /// No modifica el estado de la fase: es seguimiento, no dictamen.
    /// </summary>
    public record CreateEvaluationObservationDto
    {
        public string EntityType { get; set; } = string.Empty;
        public int EntityId { get; set; }
        public string Observations { get; set; } = string.Empty;
    }
}
