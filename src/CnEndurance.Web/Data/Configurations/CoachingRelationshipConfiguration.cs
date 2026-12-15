using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CnEndurance.Web.Data.Configurations;

public class CoachingRelationshipConfiguration : IEntityTypeConfiguration<CoachingRelationship>
{
    public void Configure(EntityTypeBuilder<CoachingRelationship> b)
    {
        b.HasOne(x => x.Athlete).WithMany().HasForeignKey(x => x.AthleteId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Coach).WithMany().HasForeignKey(x => x.CoachId).OnDelete(DeleteBehavior.Cascade);
        b.PrimitiveCollection(x => x.Modalidades).ElementType(e => e.HasConversion<string>());
        b.Property(x => x.Foco).HasMaxLength(100);
        b.Property(x => x.MensagemSolicitacao).HasMaxLength(1000);

        // Um vínculo Pending/Active por par atleta–treinador (§4.1).
        b.HasIndex(x => new { x.AthleteId, x.CoachId })
            .IsUnique()
            .HasFilter("status IN ('Pending', 'Active')")
            .HasDatabaseName("ux_coaching_relationships_par_aberto");
        b.HasIndex(x => new { x.CoachId, x.Status });

        // Treinador não pode se vincular a si mesmo.
        b.ToTable(t => t.HasCheckConstraint("ck_coaching_relationships_nao_si_mesmo", "athlete_id <> coach_id"));
    }
}
