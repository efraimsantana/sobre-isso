using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CnEndurance.Web.Data.Configurations;

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> b)
    {
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.Property(x => x.Tipo).HasMaxLength(60).IsRequired();
        b.Property(x => x.Titulo).HasMaxLength(150).IsRequired();
        b.Property(x => x.Mensagem).HasMaxLength(1000);
        b.Property(x => x.Url).HasMaxLength(500);
        b.HasIndex(x => new { x.UserId, x.LidaEm, x.CriadoEm });
    }
}
