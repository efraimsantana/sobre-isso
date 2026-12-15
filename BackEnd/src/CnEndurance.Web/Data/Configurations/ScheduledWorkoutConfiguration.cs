using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CnEndurance.Web.Data.Configurations;

public class ScheduledWorkoutConfiguration : IEntityTypeConfiguration<ScheduledWorkout>
{
    public void Configure(EntityTypeBuilder<ScheduledWorkout> b)
    {
        b.HasOne(x => x.Athlete).WithMany().HasForeignKey(x => x.AthleteId).OnDelete(DeleteBehavior.Cascade);
        // Restrict: excluir um treinador não apaga silenciosamente o histórico do atleta (decisão da feature Privacy).
        b.HasOne(x => x.Coach).WithMany().HasForeignKey(x => x.CoachId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<WorkoutTemplate>().WithMany().HasForeignKey(x => x.TemplateId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne<PlanAssignment>().WithMany().HasForeignKey(x => x.PlanAssignmentId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne<AssignmentBatch>().WithMany().HasForeignKey(x => x.AssignmentBatchId).OnDelete(DeleteBehavior.SetNull);

        b.Property(x => x.Nome).HasMaxLength(120).IsRequired();
        b.Property(x => x.Descricao).HasMaxLength(4000);
        b.Property(x => x.NotaDoTreinador).HasMaxLength(2000);
        b.Property(x => x.Estrutura).HasJsonb();

        b.HasIndex(x => new { x.AthleteId, x.Data });
        b.HasIndex(x => new { x.CoachId, x.Data });
        b.HasIndex(x => x.AssignmentBatchId);
        b.HasIndex(x => x.PlanAssignmentId);
    }
}
