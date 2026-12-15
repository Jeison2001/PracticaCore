using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configurations
{
    public class EntrepreneurshipConfiguration : BaseEntityConfiguration<Entrepreneurship, int>
    {
        public override void Configure(EntityTypeBuilder<Entrepreneurship> builder)
        {
            base.Configure(builder);

            builder.ToTable("Entrepreneurship");

            builder.Property(e => e.IdStateStage).HasColumnName("IdStateStage").IsRequired();
            builder.Property(e => e.InitiativeTitle).HasColumnName("InitiativeTitle").HasMaxLength(500).IsRequired(false);
            builder.Property(e => e.EconomicSector).HasColumnName("EconomicSector").HasMaxLength(255).IsRequired(false);
            builder.Property(e => e.MethodologicalAdvisorName).HasColumnName("MethodologicalAdvisorName").HasMaxLength(50).IsRequired(false);
            builder.Property(e => e.IdMethodologicalAdvisor).HasColumnName("IdMethodologicalAdvisor").IsRequired(false);
            builder.Property(e => e.ThematicAdvisorName).HasColumnName("ThematicAdvisorName").HasMaxLength(50).IsRequired(false);
            builder.Property(e => e.PitchApprovalDate).HasColumnName("PitchApprovalDate").IsRequired(false);
            builder.Property(e => e.Observations).HasColumnName("Observations").HasColumnType("text").IsRequired(false);

            // Relationships
            builder.HasOne(e => e.InscriptionModality)
                .WithOne(im => im.Entrepreneurship)
                .HasForeignKey<Entrepreneurship>(e => e.Id);

            builder.HasOne(e => e.StateStage)
                .WithMany()
                .HasForeignKey(e => e.IdStateStage);

            builder.HasOne<User>()
                .WithMany()
                .HasForeignKey(e => e.IdMethodologicalAdvisor);
        }
    }
}
