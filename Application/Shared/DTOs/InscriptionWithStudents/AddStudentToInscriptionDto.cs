namespace Application.Shared.DTOs.InscriptionWithStudents
{
    public record AddStudentToInscriptionDto
    {
        public int? UserId { get; set; }
        public int? IdIdentificationType { get; set; }
        public string? Identification { get; set; }
    }
}
