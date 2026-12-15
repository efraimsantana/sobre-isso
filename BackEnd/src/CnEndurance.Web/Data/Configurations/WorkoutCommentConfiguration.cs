using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CnEndurance.Web.Data.Configurations;

public class WorkoutCommentConfiguration : IEntityTypeConfiguration<WorkoutComment>
{
    public void Configure(EntityTypeBuilder<WorkoutComment> b)
    {
        b.HasOne(x => x.ScheduledWorkout).WithMany(x => x.Comments).HasForeignKey(x => x.ScheduledWorkoutId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Autor).WithMany().HasForeignKey(x => x.AutorId).OnDelete(DeleteBehavior.Cascade);
        b.Property(x => x.Texto).HasMaxLength(4000).IsRequired();
        b.HasIndex(x => new { x.ScheduledWorkoutId, x.CriadoEm });
    }
}
