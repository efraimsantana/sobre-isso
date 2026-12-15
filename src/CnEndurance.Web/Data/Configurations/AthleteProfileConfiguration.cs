using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CnEndurance.Web.Data.Configurations;

public class AthleteProfileConfiguration : IEntityTypeConfiguration<AthleteProfile>
{
    public void Configure(EntityTypeBuilder<AthleteProfile> b)
    {
        b.HasKey(x => x.UserId);
        b.Property(x => x.Objetivo).HasMaxLength(500);
        b.Property(x => x.PesoKg).HasPrecision(5, 2);
        b.Property(x => x.ObservacoesSaude).HasMaxLength(2000);
    }
}
