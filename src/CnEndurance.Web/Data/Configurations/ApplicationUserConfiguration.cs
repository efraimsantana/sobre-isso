using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CnEndurance.Web.Data.Configurations;

public class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> b)
    {
        b.Property(x => x.Nome).HasMaxLength(120).IsRequired();
        b.Property(x => x.Telefone).HasMaxLength(30);
        b.Property(x => x.FotoPerfilKey).HasMaxLength(300);
        b.Property(x => x.TermosAceitosVersao).HasMaxLength(20);

        b.HasOne(x => x.AthleteProfile).WithOne(x => x.User)
            .HasForeignKey<AthleteProfile>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.CoachProfile).WithOne(x => x.User)
            .HasForeignKey<CoachProfile>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
