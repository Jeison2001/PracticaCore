namespace Application.Shared.DTOs.InscriptionWithStudents
{
    public record DeleteInscriptionModalityResponseDto
    {
        public int InscriptionModalityId { get; set; }
        public bool DeactivatedInitialExtension { get; set; }
        public int DeactivatedStudentLinksCount { get; set; }
        public int RevokedModalityPermissionsCount { get; set; }
        public string Reason { get; set; } = string.Empty;
    }
}
