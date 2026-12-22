using System.Globalization;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Domain.Units;
using CnEndurance.Web.Features.Feedback;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using CnEndurance.Web.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Pages.Feedback;

/// <summary>/registrar/{id} — formulário de execução + fotos. Só o atleta dono (outros: 404).</summary>
[Authorize(Policy = Policies.Athlete)]
[EnableRateLimiting(RateLimitPolicies.Upload)] // POSTs desta página (fotos e registro); GET não é limitado
[RequestSizeLimit(UploadLimiteBytes)]
[RequestFormLimits(MultipartBodyLengthLimit = UploadLimiteBytes)]
public class WorkoutModel(AppDbContext db, ICoachingAccess access, ExecutionService execucoes, PhotoService fotos, ICurrentUser me) : PageModel
{
    /// <summary>5 fotos × 10 MB + folga para o restante do formulário.</summary>
    public const long UploadLimiteBytes = WorkoutPhoto.MaxPorTreino * WorkoutPhoto.MaxBytesUpload + 1024 * 1024;

    public ScheduledWorkout Workout { get; private set; } = null!;
    public string TreinadorNome { get; private set; } = "";
    public IReadOnlyList<PhotoView> Fotos { get; private set; } = [];
    public IReadOnlyList<MetricaDef> Metricas => MetricasModalidade.Para(Workout.Modalidade);
    public UnidadeDistancia Unidade => me.Unidade;
    public string? PaceCalculado { get; private set; }

    [BindProperty] public FormInput Input { get; set; } = new();
    [TempData] public string? StatusMessage { get; set; }
    public IReadOnlyList<string> ErrosFotos { get; private set; } = [];

    public sealed class FormInput
    {
        public ResultadoTreino Resultado { get; set; } = ResultadoTreino.Concluido;
        public string? Distancia { get; set; }
        public string? Tempo { get; set; }
        public int? FcMedia { get; set; }
        public int? Rpe { get; set; }
        public int? Sensacao { get; set; }
        public bool TeveDor { get; set; }
        public string? DorLocal { get; set; }
        public int? DorIntensidade { get; set; }
        public string? Comentario { get; set; }
        public string? Link { get; set; }
        public Dictionary<string, string?> Metricas { get; set; } = [];
    }

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken ct)
    {
        if (!await CarregarAsync(id, ct)) return NotFound();
        if (Workout.Execution is { } e)
        {
            Input = new FormInput
            {
                Resultado = Workout.Status == WorkoutStatus.Partial ? ResultadoTreino.Parcial : ResultadoTreino.Concluido,
                Distancia = e.DistanciaRealM is int m ? UnitFormatter.MetrosParaUnidade(m, Unidade).ToString("0.##", UnitFormatter.Cultura) : null,
                Tempo = e.DuracaoRealSeg is int s ? UnitFormatter.FormatarDuracao(s) : null,
                FcMedia = e.FcMedia, Rpe = e.Rpe, Sensacao = e.Sensacao, TeveDor = e.TeveDor,
                DorLocal = e.DorLocal, DorIntensidade = e.DorIntensidade, Comentario = e.Comentario, Link = e.LinkAtividadeExterna,
                Metricas = e.MetricasEspecificas.ToDictionary(k => k.Key, k => (string?)(k.Key == MetricasModalidade.ElevacaoGanhoM
                    ? UnitFormatter.ElevacaoParaUnidade((int)k.Value, Unidade).ToString(CultureInfo.InvariantCulture)
                    : k.Value.ToString(CultureInfo.InvariantCulture))),
            };
        }
        else if (Workout.Status == WorkoutStatus.Skipped)
        {
            Input.Resultado = ResultadoTreino.NaoFiz;
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(Guid id, CancellationToken ct)
    {
        var input = new ExecutionInput
        {
            Resultado = Input.Resultado, FcMedia = Input.FcMedia, Rpe = Input.Rpe, Sensacao = Input.Sensacao,
            TeveDor = Input.TeveDor, DorLocal = Input.DorLocal, DorIntensidade = Input.DorIntensidade,
            Comentario = Input.Comentario, LinkAtividadeExterna = Input.Link,
        };
        if (!string.IsNullOrWhiteSpace(Input.Distancia))
        {
            if (UnitFormatter.TryParseDistancia(Input.Distancia, Unidade, out var metros)) input.DistanciaM = metros;
            else ModelState.AddModelError("Input.Distancia", $"Distância inválida. Ex.: 8,5 (em {UnitFormatter.Sufixo(Unidade)}).");
        }
        if (!string.IsNullOrWhiteSpace(Input.Tempo))
        {
            if (UnitFormatter.TryParseDuracao(Input.Tempo, out var seg)) input.DuracaoSeg = seg;
            else ModelState.AddModelError("Input.Tempo", "Tempo inválido. Ex.: 45:00 ou 1:05:30.");
        }
        foreach (var (chave, texto) in Input.Metricas)
        {
            if (string.IsNullOrWhiteSpace(texto)) continue;
            if (chave == MetricasModalidade.ElevacaoGanhoM)
            {
                // Campo em m ou ft (unidade do usuário); grava sempre em metros.
                if (UnitFormatter.TryParseElevacao(texto, Unidade, out var elevacaoM)) input.Metricas[chave] = elevacaoM;
                else ModelState.AddModelError($"Input.Metricas[{chave}]", $"Elevação inválida. Ex.: {UnitFormatter.ElevacaoParaUnidade(850, Unidade)} (em {UnitFormatter.SufixoElevacao(Unidade)}).");
                continue;
            }
            if (decimal.TryParse(texto.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var v)) input.Metricas[chave] = v;
            else ModelState.AddModelError($"Input.Metricas[{chave}]", "Número inválido.");
        }

        if (ModelState.IsValid)
        {
            var r = await execucoes.RegisterAsync(me.Id, id, input, ct);
            if (r.NotFound) return NotFound();
            if (r.Ok)
            {
                StatusMessage = input.Resultado == ResultadoTreino.NaoFiz
                    ? "Anotado. Seu treinador vai ver que esse não rolou."
                    : "Treino registrado! Seu treinador vai ver em breve.";
                return Redirect(FeedbackRoutes.Detalhe(id));
            }
            foreach (var (campo, erro) in r.Erros)
                ModelState.AddModelError(campo == "" ? "" : CampoDoForm(campo), TextoDoErro(campo, erro));
        }
        if (!await CarregarAsync(id, ct)) return NotFound();
        return Page();
    }

    /// <summary>Limite de métrica sai na unidade do usuário (ex.: elevação em ft); os demais erros vêm prontos do serviço.</summary>
    private string TextoDoErro(string campo, string erro) =>
        campo == "Metricas." + MetricasModalidade.ElevacaoGanhoM
        && MetricasModalidade.Para(Modalidade.Ciclismo).FirstOrDefault(m => m.EhElevacao) is { } def
            ? FeedbackUi.ErroLimite(def, Unidade)
            : erro;

    /// <summary>Desfaz o registro (ex.: concluiu o treino errado): volta a "planejado".</summary>
    public async Task<IActionResult> OnPostDesfazerAsync(Guid id, CancellationToken ct)
    {
        var r = await execucoes.UndoAsync(me.Id, id, ct);
        if (r.NotFound) return NotFound();
        StatusMessage = "Registro desfeito. O treino voltou para pendente.";
        return Redirect(FeedbackRoutes.RegistrarTreino(id));
    }

    public async Task<IActionResult> OnPostFotosAsync(Guid id, List<IFormFile> fotosEnviadas, CancellationToken ct)
    {
        var uploads = fotosEnviadas.Select(f => new PhotoUpload(f.FileName, f.Length, f.OpenReadStream)).ToList();
        if (uploads.Count == 0) { StatusMessage = "Erro: escolha ao menos uma foto."; return Redirect(FeedbackRoutes.RegistrarTreino(id)); }
        var r = await fotos.AddAsync(me.Id, id, uploads, ct);
        if (r.NotFound) return NotFound();
        StatusMessage = r.Erros.Count == 0
            ? (r.Salvas == 1 ? "Foto enviada!" : $"{r.Salvas} fotos enviadas!")
            : "Erro: " + string.Join(" ", r.Erros) + (r.Salvas > 0 ? $" ({r.Salvas} enviada(s).)" : "");
        // Envio via fetch (feedback-register.js): 204 e o script recarrega a página, que mostra a mensagem.
        if (Request.Headers.ContainsKey("X-CN-Fetch")) return new NoContentResult();
        return Redirect(FeedbackRoutes.RegistrarTreino(id) + "#fotos");
    }

    public async Task<IActionResult> OnPostExcluirFotoAsync(Guid id, Guid fotoId, CancellationToken ct)
    {
        if (!await fotos.DeleteAsync(me.Id, fotoId, ct)) return NotFound();
        StatusMessage = "Foto excluída.";
        return Redirect(FeedbackRoutes.RegistrarTreino(id) + "#fotos");
    }

    private static string CampoDoForm(string campo) => campo switch
    {
        nameof(ExecutionInput.DistanciaM) => "Input.Distancia",
        nameof(ExecutionInput.DuracaoSeg) => "Input.Tempo",
        nameof(ExecutionInput.LinkAtividadeExterna) => "Input.Link",
        _ when campo.StartsWith("Metricas.") => $"Input.Metricas[{campo["Metricas.".Length..]}]",
        _ => "Input." + campo,
    };

    private async Task<bool> CarregarAsync(Guid id, CancellationToken ct)
    {
        var w = await db.ScheduledWorkouts.AsNoTracking()
            .Include(x => x.Execution).Include(x => x.Coach)
            .SingleOrDefaultAsync(x => x.Id == id, ct);
        if (w is null || !access.CanRegisterExecution(me.Id, w)) return false;
        Workout = w;
        TreinadorNome = w.CriadoPeloAtleta ? FeedbackUi.TreinoProprio : w.Coach.Nome;
        Fotos = await fotos.ListAsync(me.Id, w, ct) ?? [];
        if (w.Execution?.PaceMedioSegKm is int pace) PaceCalculado = UnitFormatter.FormatarRitmo(w.Modalidade, pace, Unidade);
        return true;
    }
}
