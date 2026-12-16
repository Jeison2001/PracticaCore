namespace Application.Shared.DTOs.Users
{
    public record UserDeletionEligibilityDto
    {
        public int UserId { get; set; }
        public bool CanDelete { get; set; }
        public List<string> BlockingReasons { get; set; } = new();
    }
}
