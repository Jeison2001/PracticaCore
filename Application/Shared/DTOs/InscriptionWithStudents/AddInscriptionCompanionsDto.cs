namespace Application.Shared.DTOs.InscriptionWithStudents
{
    public record AddInscriptionCompanionsDto
    {
        public List<UserInscriptionModalityCreateDto> Students { get; set; } = new();
    }
}
