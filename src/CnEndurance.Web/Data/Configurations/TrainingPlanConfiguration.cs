using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CnEndurance.Web.Data.Configurations;

public class TrainingPlanConfiguration : IEntityTypeConfiguration<TrainingPlan>
{
    public void Configure(EntityTypeBuilder<TrainingPlan> b)
    {
        b.HasOne(x => x.Coach).WithMany().HasForeignKey(x => x.CoachId).OnDelete(DeleteBehavior.Cascade);
        b.Property(x => x.Nome).HasMaxLength(120).IsRequired();
        b.Property(x => x.Descricao).HasMaxLength(4000);
        b.Property(x => x.Objetivo).HasMaxLength(200);
        b.HasIndex(x => new { x.CoachId, x.Arquivado });
        b.ToTable(t => t.HasCheckConstraint("ck_training_plans_semanas", "numero_semanas BETWEEN 1 AND 104"));
    }
}
