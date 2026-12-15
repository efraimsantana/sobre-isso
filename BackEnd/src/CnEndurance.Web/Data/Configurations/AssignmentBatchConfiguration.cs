using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CnEndurance.Web.Data.Configurations;

public class AssignmentBatchConfiguration : IEntityTypeConfiguration<AssignmentBatch>
{
    public void Configure(EntityTypeBuilder<AssignmentBatch> b)
    {
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CoachId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<WorkoutTemplate>().WithMany().HasForeignKey(x => x.TemplateId).OnDelete(DeleteBehavior.SetNull);
        b.Property(x => x.Destinatarios).HasJsonb();
        b.HasIndex(x => new { x.CoachId, x.CriadoEm });
    }
}
