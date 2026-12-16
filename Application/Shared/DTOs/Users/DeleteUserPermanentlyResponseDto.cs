namespace Application.Shared.DTOs.Users
{
    public record DeleteUserPermanentlyResponseDto
    {
        public int DeletedUserId { get; set; }
        public string Email { get; set; } = string.Empty;
        public string Identification { get; set; } = string.Empty;
    }
}
