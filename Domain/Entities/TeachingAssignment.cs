namespace Domain.Entities
{
    public class TeachingAssignment : BaseEntity<int>
    {
        public int IdInscriptionModality { get; set; }
        public int IdTeacher { get; set; }  // FK to user
        public int IdTypeTeachingAssignment { get; set; }
        public DateTimeOffset? RevocationDate { get; set; }
        public int? IdTeacherResearchProfile { get; set; }
        public bool IsConfirmed { get; set; } = true;
        /// <summary>Emprendimiento: true cuando la asignación ASESOR corresponde al
        /// Asesor Metodológico UE; false (default) para el Asesor Temático.</summary>
        public bool EsMetodologico { get; set; } = false;

        // Navigation properties
        public virtual InscriptionModality InscriptionModality { get; set; } = null!;
        public virtual User Teacher { get; set; } = null!;
        public virtual TypeTeachingAssignment TypeTeachingAssignment { get; set; } = null!;
        public virtual TeacherResearchProfile? TeacherResearchProfile { get; set; }
    }
}