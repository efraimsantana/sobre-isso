using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CnEndurance.Web.Data.Configurations;

public class CoachReviewConfiguration : IEntityTypeConfiguration<CoachReview>
{
    public void Configure(EntityTypeBuilder<CoachReview> b)
    {
        b.HasKey(x => x.ScheduledWorkoutId);
        b.HasOne(x => x.ScheduledWorkout).WithOne(x => x.Review)
            .HasForeignKey<CoachReview>(x => x.ScheduledWorkoutId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CoachId).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.ComentarioAvaliacao).HasMaxLength(4000);
        b.ToTable(t => t.HasCheckConstraint("ck_coach_reviews_nota", "nota BETWEEN 1 AND 5"));
    }
}
