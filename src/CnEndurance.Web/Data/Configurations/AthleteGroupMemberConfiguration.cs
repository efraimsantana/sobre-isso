using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CnEndurance.Web.Data.Configurations;

public class AthleteGroupMemberConfiguration : IEntityTypeConfiguration<AthleteGroupMember>
{
    public void Configure(EntityTypeBuilder<AthleteGroupMember> b)
    {
        b.HasKey(x => new { x.GroupId, x.AthleteId });
        b.HasOne(x => x.Group).WithMany(x => x.Membros).HasForeignKey(x => x.GroupId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Athlete).WithMany().HasForeignKey(x => x.AthleteId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => x.AthleteId);
    }
}
