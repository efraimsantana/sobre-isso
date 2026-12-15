using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CnEndurance.Web.Data.Configurations;

public class AthleteGoalConfiguration : IEntityTypeConfiguration<AthleteGoal>
{
    public void Configure(EntityTypeBuilder<AthleteGoal> b)
    {
        b.HasOne(x => x.Athlete).WithMany().HasForeignKey(x => x.AthleteId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CriadoPorId).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.Nome).HasMaxLength(150).IsRequired();
        b.Property(x => x.Local).HasMaxLength(150);
        b.OwnsOne(x => x.Resultado, r =>
        {
            r.Property(p => p.TempoSeg).HasColumnName("resultado_tempo_seg");
            r.Property(p => p.Comentario).HasColumnName("resultado_comentario").HasMaxLength(2000);
        });
        // Dependente obrigatório: sem isso o EF avisa que não consegue distinguir "sem resultado" de "resultado vazio".
        b.Navigation(x => x.Resultado).IsRequired();
        b.HasIndex(x => new { x.AthleteId, x.Data });
    }
}
