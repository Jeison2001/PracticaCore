using Application.Shared.DTOs.InscriptionModalities;
using Application.Shared.DTOs.UserInscriptionModalities;

namespace Application.Shared.DTOs.InscriptionWithStudents
{
    public record InscriptionWithStudentsResponseDto
    {
        public InscriptionModalityDto InscriptionModality { get; set; } = null!;
        public string AcademicPeriodCode { get; set; } = string.Empty;
        public string ModalityName { get; set; } = string.Empty;
        public string StateInscriptionName { get; set; } = string.Empty;
        public string? StageModalityName { get; set; }
        public int? StageOrder { get; set; }
        public List<UserInscriptionModalityDto> Students { get; set; } = new();
        public string? StateInscriptionCode { get; set; } // Código del estado de la inscripción
        public int? MaxSpecificObjectives { get; set; }
        public int MaxStudents { get; set; } = 1;
        public bool HasUsedCompanionEdit { get; set; }
        public bool CanAddCompanions { get; set; }
        public string? CancellationReason { get; set; }
    }
}
