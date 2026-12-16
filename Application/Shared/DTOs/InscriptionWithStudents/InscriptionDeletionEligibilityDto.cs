namespace Application.Shared.DTOs.InscriptionWithStudents
{
    public record InscriptionDeletionEligibilityDto
    {
        public int InscriptionModalityId { get; set; }
        public bool CanDelete { get; set; }
        public bool WillRevokeModalityPermissions { get; set; }
        public bool WillDeactivateInitialExtension { get; set; }
        public string? CurrentStageName { get; set; }
        public bool HasDownstreamProgress { get; set; }
        public int ActiveDocumentsCount { get; set; }
        public int ActiveTeachersCount { get; set; }
        public int ActiveEvaluationsCount { get; set; }
        public int ActiveStudentsCount { get; set; }
        public List<string> BlockingReasons { get; set; } = new();
    }
}
