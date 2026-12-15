using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CnEndurance.Web.Data.Configurations;

public class AthleteGroupConfiguration : IEntityTypeConfiguration<AthleteGroup>
{
    public void Configure(EntityTypeBuilder<AthleteGroup> b)
    {
        b.HasOne(x => x.Coach).WithMany().HasForeignKey(x => x.CoachId).OnDelete(DeleteBehavior.Cascade);
        b.Property(x => x.Nome).HasMaxLength(80).IsRequired();
        b.Property(x => x.Cor).HasMaxLength(9);
        b.Property(x => x.Descricao).HasMaxLength(500);
        b.HasIndex(x => x.CoachId);
    }
}
