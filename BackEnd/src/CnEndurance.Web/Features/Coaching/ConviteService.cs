using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;
using QRCoder;

namespace CnEndurance.Web.Features.Coaching;

/// <summary>Link de convite do treinador (/convite/{codigo}) e QR code.</summary>
public sealed class ConviteService(AppDbContext db)
{
    public Task<string?> CodigoAsync(Guid coachId, CancellationToken ct = default) =>
        db.CoachProfiles.Where(c => c.UserId == coachId).Select(c => (string?)c.CodigoConvite).SingleOrDefaultAsync(ct);

    /// <summary>Gera um código novo (o antigo deixa de funcionar). Null se o usuário não tem perfil de treinador.</summary>
    public async Task<string?> RegenerarAsync(Guid coachId, CancellationToken ct = default)
    {
        var perfil = await db.CoachProfiles.SingleOrDefaultAsync(c => c.UserId == coachId, ct);
        if (perfil is null) return null;
        for (var tentativa = 0; ; tentativa++)
        {
            var novo = CodigoConvite.Gerar();
            if (novo == perfil.CodigoConvite || await db.CoachProfiles.AnyAsync(c => c.CodigoConvite == novo, ct)) continue;
            perfil.CodigoConvite = novo;
            try
            {
                await db.SaveChangesAsync(ct);
                return novo;
            }
            catch (DbUpdateException) when (tentativa < 3)
            {
                // colisão rara com outro treinador ao mesmo tempo: tenta outro código
            }
        }
    }

    /// <summary>QR code em SVG (escala com a tela, sem depender de imagem).</summary>
    public static string QrSvg(string url)
    {
        using var gen = new QRCodeGenerator();
        using var data = gen.CreateQrCode(url, QRCodeGenerator.ECCLevel.M);
        var svg = new SvgQRCode(data);
        return svg.GetGraphic(new System.Drawing.Size(256, 256), "#0A0A0A", "#FFFFFF", drawQuietZones: true,
            sizingMode: SvgQRCode.SizingMode.ViewBoxAttribute);
    }
}
