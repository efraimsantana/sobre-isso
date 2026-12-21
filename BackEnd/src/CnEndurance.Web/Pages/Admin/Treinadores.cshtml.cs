using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Account;
using CnEndurance.Web.Infrastructure;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Admin;

/// <summary>Modelo da parcial _SolicitacaoItem: o card do pedido (pendente ou já decidido) ou só a mensagem de erro.</summary>
public sealed record SolicitacaoCardModel(Guid Id, SolicitacaoItem? Item, string? FotoUrl, DateTime AgoraUtc, string? Erro = null);

/// <summary>
/// /admin/treinadores — fila de aprovação de treinadores, histórico e lista de treinadores
/// (docs/PLANO-APROVACAO-TREINADOR.md §6.3). Só Admin: os demais recebem 404 em todos os handlers.
/// Não usa [Authorize(Policy = Policies.Admin)] porque a policy redirecionaria para AccessDenied.
/// </summary>
public class TreinadoresModel(SolicitacaoTreinadorService solicitacoes, FotoPerfilService fotos, ICurrentUser currentUser, TimeProvider clock) : PageModel
{
    public const string AbaPendentes = "pendentes";
    public const string AbaHistorico = "historico";
    public const string AbaTreinadores = "treinadores";

    [TempData] public string? StatusMessage { get; set; }
    [BindProperty(SupportsGet = true, Name = "aba")] public string? Aba { get; set; }
    [BindProperty(SupportsGet = true, Name = "busca")] public string? Busca { get; set; }
    [BindProperty(SupportsGet = true, Name = "pagina")] public int PaginaAtual { get; set; } = 1;

    public IReadOnlyList<SolicitacaoItem> Pendentes { get; private set; } = [];
    public Pagina<SolicitacaoItem>? Historico { get; private set; }
    public Pagina<TreinadorItem>? Treinadores { get; private set; }
    public IReadOnlyDictionary<string, string> Fotos { get; private set; } = new Dictionary<string, string>();
    public DateTime AgoraUtc { get; private set; }

    public string AbaAtual => Aba?.Trim().ToLowerInvariant() switch
    {
        AbaHistorico => AbaHistorico,
        AbaTreinadores => AbaTreinadores,
        _ => AbaPendentes,
    };

    public string? Foto(string? key) => key is not null && Fotos.TryGetValue(key, out var u) ? u : null;

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (!currentUser.IsAdmin) return NotFound();
        AgoraUtc = clock.GetUtcNow().UtcDateTime;
        Pendentes = await solicitacoes.PendentesAsync(ct); // contador da aba aparece em todas as abas
        IEnumerable<string?> chaves = AbaAtual switch
        {
            AbaHistorico => (Historico = await solicitacoes.HistoricoAsync(Busca, PaginaAtual, ct)).Itens.Select(i => i.FotoPerfilKey),
            AbaTreinadores => (Treinadores = await solicitacoes.TreinadoresAsync(Busca, PaginaAtual, ct)).Itens.Select(i => i.FotoPerfilKey),
            _ => Pendentes.Select(p => p.FotoPerfilKey),
        };
        Fotos = await fotos.UrlsAsync(chaves, ct);
        return Page();
    }

    public Task<IActionResult> OnPostAprovarAsync(Guid id, CancellationToken ct) =>
        DecidirAsync(id, recusar: false, null, adminId => solicitacoes.AprovarAsync(id, adminId, ct), ct);

    public Task<IActionResult> OnPostRecusarAsync(Guid id, string? motivo, CancellationToken ct) =>
        DecidirAsync(id, recusar: true, motivo, adminId => solicitacoes.RecusarAsync(id, adminId, motivo ?? "", ct), ct);

    private async Task<IActionResult> DecidirAsync(Guid id, bool recusar, string? motivo, Func<Guid, Task<ResultadoDecisao>> decidir, CancellationToken ct)
    {
        if (!currentUser.IsAdmin) return NotFound();
        // Retrato do pedido antes da decisão, para devolver o card atualizado sem consultar de novo.
        var antes = (await solicitacoes.PendentesAsync(ct)).FirstOrDefault(p => p.Id == id);
        var adminId = currentUser.Id; // nunca do formulário
        var r = await decidir(adminId);
        if (r == ResultadoDecisao.NaoEncontrada) return NotFound();

        var agora = clock.GetUtcNow().UtcDateTime;
        SolicitacaoItem? item = antes;
        string? erro = null;
        if (r == ResultadoDecisao.Ok && antes is not null)
        {
            var recusa = recusar ? motivo!.Trim() : null; // Ok na recusa garante motivo não vazio
            if (recusa?.Length > SolicitacaoTreinadorService.MotivoMax) recusa = recusa[..SolicitacaoTreinadorService.MotivoMax];
            item = antes with
            {
                Status = recusar ? StatusSolicitacaoTreinador.Recusada : StatusSolicitacaoTreinador.Aprovada,
                DecididoEm = agora,
                DecididoPorNome = currentUser.Nome,
                MotivoRecusa = recusa,
            };
        }
        else if (r != ResultadoDecisao.Ok)
        {
            erro = MensagemErro(r);
            if (r == ResultadoDecisao.JaDecidida) item = null; // não está mais pendente: só a mensagem
        }

        if (Request.Headers.ContainsKey("HX-Request"))
        {
            var foto = item is null ? null : await fotos.UrlAsync(item.FotoPerfilKey, ct);
            if (erro is null) Response.Toast(recusar ? "Solicitação recusada." : "Solicitação aprovada. O usuário agora é treinador.");
            return Partial("_SolicitacaoItem", new SolicitacaoCardModel(id, item, foto, agora, erro));
        }
        StatusMessage = erro is null
            ? (recusar ? "Solicitação recusada." : "Solicitação aprovada. O usuário agora é treinador.")
            : "Erro: " + erro;
        return RedirectToPage();
    }

    public static string MensagemErro(ResultadoDecisao r) => r switch
    {
        ResultadoDecisao.JaDecidida => "Esta solicitação já foi decidida.",
        ResultadoDecisao.Autoaprovacao => "Você não pode aprovar a própria solicitação.",
        ResultadoDecisao.MotivoObrigatorio => "Informe o motivo da recusa.",
        _ => "Solicitação não encontrada.",
    };

    public static string NomeModalidade(Modalidade m) => m switch
    {
        Modalidade.Corrida => "Corrida",
        Modalidade.Natacao => "Natação",
        Modalidade.Ciclismo => "Ciclismo",
        _ => m.ToString(),
    };

    /// <summary>"hoje", "há 1 dia", "há N dias".</summary>
    public static string HaDias(DateTime utc, DateTime agoraUtc)
    {
        var dias = (int)Math.Floor((agoraUtc - utc).TotalDays);
        return dias switch { <= 0 => "hoje", 1 => "há 1 dia", _ => $"há {dias} dias" };
    }

    /// <summary>Link para a aba/busca/página informadas.</summary>
    public string Link(string aba, string? busca = null, int pagina = 1)
    {
        var url = $"{AppRoutes.AdminTreinadores}?aba={aba}";
        if (!string.IsNullOrWhiteSpace(busca)) url += "&busca=" + Uri.EscapeDataString(busca.Trim());
        if (pagina > 1) url += $"&pagina={pagina}";
        return url;
    }
}
