namespace CnEndurance.Web.Features.Coaching;

/// <summary>Modelo do partial Pages/Coaching/_Avatar.cshtml (foto ou iniciais).</summary>
public sealed record AvatarModel(string Nome, string? Url, int Tamanho = 44, string? Cor = null)
{
    public string Iniciais
    {
        get
        {
            var partes = (Nome ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return partes.Length switch
            {
                0 => "?",
                1 => partes[0][..1].ToUpperInvariant(),
                _ => (partes[0][..1] + partes[^1][..1]).ToUpperInvariant(),
            };
        }
    }
}
