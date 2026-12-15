using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CnEndurance.Web.Data.Configurations;

public class CoachProfileConfiguration : IEntityTypeConfiguration<CoachProfile>
{
    public void Configure(EntityTypeBuilder<CoachProfile> b)
    {
        b.HasKey(x => x.UserId);
        b.Property(x => x.Bio).HasMaxLength(2000);
        b.Property(x => x.Cref).HasMaxLength(30);
        b.Property(x => x.Especialidades).HasMaxLength(500);
        b.Property(x => x.CodigoConvite).HasMaxLength(32).IsRequired();
        b.HasIndex(x => x.CodigoConvite).IsUnique();
        b.Property(x => x.CorNoCalendario).HasMaxLength(9);
        b.PrimitiveCollection(x => x.Modalidades).ElementType(e => e.HasConversion<string>());
        b.Property(x => x.ModeloZonasPadrao).HasJsonb();
    }
}
