using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CnEndurance.Web.Data.Configurations;

public class WorkoutExecutionConfiguration : IEntityTypeConfiguration<WorkoutExecution>
{
    public void Configure(EntityTypeBuilder<WorkoutExecution> b)
    {
        b.HasKey(x => x.ScheduledWorkoutId);
        b.HasOne(x => x.ScheduledWorkout).WithOne(x => x.Execution)
            .HasForeignKey<WorkoutExecution>(x => x.ScheduledWorkoutId).OnDelete(DeleteBehavior.Cascade);
        b.Property(x => x.DorLocal).HasMaxLength(120);
        b.Property(x => x.Comentario).HasMaxLength(4000);
        b.Property(x => x.LinkAtividadeExterna).HasMaxLength(500);
        b.Property(x => x.MetricasEspecificas).HasJsonb();
        b.ToTable(t =>
        {
            t.HasCheckConstraint("ck_workout_executions_rpe", "rpe BETWEEN 0 AND 10");
            t.HasCheckConstraint("ck_workout_executions_sensacao", "sensacao BETWEEN 1 AND 5");
            t.HasCheckConstraint("ck_workout_executions_dor", "dor_intensidade IS NULL OR dor_intensidade BETWEEN 0 AND 10");
        });
    }
}
