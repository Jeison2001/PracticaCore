namespace Application.Shared.DTOs.InscriptionWithStudents
{
    public record InscriptionDeletionEligibilityDto
    {
        public int InscriptionModalityId { get; set; }
        public bool CanDelete { get; set; }
        public bool WillRevokeModalityPermissions { get; set; }
        public bool WillDeactivateInitialExtension { get; set; }
        public List<string> BlockingReasons { get; set; } = new();
    }
}
