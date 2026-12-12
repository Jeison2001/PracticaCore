namespace Application.Shared.DTOs.Evaluations
{
    /// <summary>
    /// Ítem del historial de observaciones/retroalimentaciones (tabla transversal Evaluation).
    /// </summary>
    public record ObservationHistoryItemDto
    {
        public int Id { get; set; }
        public int EntityId { get; set; }
        public int IdEvaluator { get; set; }
        public string? EvaluatorName { get; set; }
        public int IdEvaluationType { get; set; }
        public string? EvaluationTypeCode { get; set; }
        public string? EvaluationTypeName { get; set; }
        public string? Result { get; set; }
        public string? Observations { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
        public DateTimeOffset? UpdatedAt { get; set; }
        public bool IsEdited => UpdatedAt.HasValue && UpdatedAt.Value > CreatedAt;

        /// <summary>Cargo docente del evaluador (DIRECTOR/CO_DIRECTOR/ASESOR) para observaciones de acompañamiento.</summary>
        public string? EvaluatorCargoCode { get; set; }

        /// <summary>Nombre del cargo docente resuelto del catálogo TypeTeachingAssignment.</summary>
        public string? EvaluatorCargoName { get; set; }

        /// <summary>Indica si es una observación de acompañamiento (no muta estado) frente a un dictamen oficial.</summary>
        public bool IsAccompanimentObservation { get; set; }
    }
}
