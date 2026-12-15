using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CnEndurance.Web.Data.Configurations;

public class SolicitacaoTreinadorConfiguration : IEntityTypeConfiguration<SolicitacaoTreinador>
{
    public void Configure(EntityTypeBuilder<SolicitacaoTreinador> b)
    {
        b.ToTable("solicitacoes_treinador");
        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.DecididoPor).WithMany().HasForeignKey(x => x.DecididoPorId).OnDelete(DeleteBehavior.SetNull);

        b.Property(x => x.Bio).HasMaxLength(2000);
        b.Property(x => x.Cref).HasMaxLength(30);
        b.Property(x => x.Especialidades).HasMaxLength(500);
        b.Property(x => x.Mensagem).HasMaxLength(1000);
        b.Property(x => x.MotivoRecusa).HasMaxLength(500);
        b.PrimitiveCollection(x => x.Modalidades).ElementType(e => e.HasConversion<string>());

        // Uma solicitação Pendente por usuário.
        b.HasIndex(x => x.UserId)
            .IsUnique()
            .HasFilter("status = 'Pendente'")
            .HasDatabaseName("ux_solicitacoes_treinador_pendente");
        // Fila e histórico do admin.
        b.HasIndex(x => new { x.Status, x.CriadoEm });
    }
}
