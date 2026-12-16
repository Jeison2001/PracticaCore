namespace Application.Shared.DTOs.InscriptionWithStudents
{
    public record DeleteInscriptionModalityResponseDto
    {
        public int InscriptionModalityId { get; set; }
        public bool DeactivatedInitialExtension { get; set; }
        public int DeactivatedExtensionsCount { get; set; }
        public int DeactivatedDocumentsCount { get; set; }
        public int DeactivatedTeachingAssignmentsCount { get; set; }
        public int DeactivatedEvaluationsCount { get; set; }
        public int DeactivatedStudentLinksCount { get; set; }
        public int RevokedModalityPermissionsCount { get; set; }
        public string Reason { get; set; } = string.Empty;
    }
}
