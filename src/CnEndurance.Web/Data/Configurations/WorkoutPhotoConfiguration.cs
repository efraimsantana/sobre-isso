using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CnEndurance.Web.Data.Configurations;

public class WorkoutPhotoConfiguration : IEntityTypeConfiguration<WorkoutPhoto>
{
    public void Configure(EntityTypeBuilder<WorkoutPhoto> b)
    {
        b.HasOne(x => x.ScheduledWorkout).WithMany(x => x.Photos).HasForeignKey(x => x.ScheduledWorkoutId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UploadedById).OnDelete(DeleteBehavior.Cascade);
        b.Property(x => x.ChaveArquivo).HasMaxLength(300).IsRequired();
        b.Property(x => x.ChaveMiniatura).HasMaxLength(300).IsRequired();
        b.HasIndex(x => x.ScheduledWorkoutId);
    }
}
