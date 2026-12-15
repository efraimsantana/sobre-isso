using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CnEndurance.Web.Data.Configurations;

public class AthleteZonesConfiguration : IEntityTypeConfiguration<AthleteZones>
{
    public void Configure(EntityTypeBuilder<AthleteZones> b)
    {
        // Uma linha por atleta por modalidade.
        b.HasKey(x => new { x.AthleteId, x.Modalidade });
        b.HasOne(x => x.Athlete).WithMany().HasForeignKey(x => x.AthleteId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.AtualizadoPorId).OnDelete(DeleteBehavior.SetNull);
        b.Property(x => x.Zonas).HasJsonb();
    }
}
