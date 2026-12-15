using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CnEndurance.Web.Data.Configurations;

public class LoadAlertConfiguration : IEntityTypeConfiguration<LoadAlert>
{
    public void Configure(EntityTypeBuilder<LoadAlert> b)
    {
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.AthleteId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CoachId).OnDelete(DeleteBehavior.Cascade);
        b.Property(x => x.Detalhe).HasMaxLength(1000);
        b.HasIndex(x => new { x.CoachId, x.ResolvidoEm });
        b.HasIndex(x => x.AthleteId);
    }
}
