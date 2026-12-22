using System.Text.Json;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Features.Catalog;

/// <summary>Conteúdo editável de um modelo do catálogo.</summary>
public sealed record TemplateInput(
    string Nome,
    TipoTreino Tipo,
    string? Descricao,
    EstruturaTreino Estrutura,
    IReadOnlyList<string> Tags,
    Modalidade Modalidade = Modalidade.Corrida);

/// <summary>Filtro da lista do catálogo.</summary>
public sealed record FiltroCatalogo(string? Busca = null, string? Tag = null, TipoTreino? Tipo = null, bool Arquivados = false, Modalidade? Modalidade = null);

/// <summary>Catálogo de treinos do treinador (§4.2 WorkoutTemplate). Somente o treinador dono enxerga e gerencia (§5).</summary>
public interface ICatalogService
{
    Task<IReadOnlyList<WorkoutTemplate>> ListarAsync(Guid coachId, FiltroCatalogo filtro, CancellationToken ct = default);
    /// <summary>Modelo do treinador; null se não existe ou é de outro treinador (→ 404).</summary>
    Task<WorkoutTemplate?> ObterAsync(Guid coachId, Guid templateId, CancellationToken ct = default);
    Task<IReadOnlyList<string>> TagsAsync(Guid coachId, CancellationToken ct = default);
    Task<Resultado<WorkoutTemplate>> CriarAsync(Guid coachId, TemplateInput input, CancellationToken ct = default);
    Task<Resultado<WorkoutTemplate>> AtualizarAsync(Guid coachId, Guid templateId, TemplateInput input, CancellationToken ct = default);
    Task<Resultado<WorkoutTemplate>> DuplicarAsync(Guid coachId, Guid templateId, CancellationToken ct = default);
    Task<Resultado<WorkoutTemplate>> ArquivarAsync(Guid coachId, Guid templateId, bool arquivar, CancellationToken ct = default);
}

public sealed class CatalogService(AppDbContext db, IModalidades modalidades) : ICatalogService
{
    public async Task<IReadOnlyList<WorkoutTemplate>> ListarAsync(Guid coachId, FiltroCatalogo filtro, CancellationToken ct = default)
    {
        var q = db.WorkoutTemplates.AsNoTracking().Where(t => t.CoachId == coachId && t.Arquivado == filtro.Arquivados);
        if (filtro.Modalidade is Modalidade modalidade) q = q.Where(t => t.Modalidade == modalidade);
        if (filtro.Tipo is TipoTreino tipo) q = q.Where(t => t.Tipo == tipo);
        if (!string.IsNullOrWhiteSpace(filtro.Tag)) q = q.Where(t => t.Tags.Contains(filtro.Tag.Trim().ToLower()));
        if (!string.IsNullOrWhiteSpace(filtro.Busca))
        {
            var like = "%" + filtro.Busca.Trim().Replace("%", "").Replace("_", "") + "%";
            q = q.Where(t => EF.Functions.ILike(t.Nome, like) || (t.Descricao != null && EF.Functions.ILike(t.Descricao, like)));
        }
        return await q.OrderBy(t => t.Nome).ToListAsync(ct);
    }

    public Task<WorkoutTemplate?> ObterAsync(Guid coachId, Guid templateId, CancellationToken ct = default) =>
        db.WorkoutTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Id == templateId && t.CoachId == coachId, ct);

    public async Task<IReadOnlyList<string>> TagsAsync(Guid coachId, CancellationToken ct = default)
    {
        var listas = await db.WorkoutTemplates.AsNoTracking().Where(t => t.CoachId == coachId && !t.Arquivado).Select(t => t.Tags).ToListAsync(ct);
        return listas.SelectMany(t => t).Distinct().Order().ToList();
    }

    public async Task<Resultado<WorkoutTemplate>> CriarAsync(Guid coachId, TemplateInput input, CancellationToken ct = default)
    {
        var erros = Validar(input);
        if (erros.Count > 0) return Resultado<WorkoutTemplate>.Invalido(erros);
        var t = new WorkoutTemplate { CoachId = coachId };
        Aplicar(t, input);
        db.WorkoutTemplates.Add(t);
        await db.SaveChangesAsync(ct);
        return Resultado<WorkoutTemplate>.Sucesso(t);
    }

    public async Task<Resultado<WorkoutTemplate>> AtualizarAsync(Guid coachId, Guid templateId, TemplateInput input, CancellationToken ct = default)
    {
        var t = await db.WorkoutTemplates.FirstOrDefaultAsync(x => x.Id == templateId && x.CoachId == coachId, ct);
        if (t is null) return Resultado<WorkoutTemplate>.NaoEncontrado();
        var erros = Validar(input);
        if (erros.Count > 0) return Resultado<WorkoutTemplate>.Invalido(erros);
        // Snapshot (§4.7 a): treinos já prescritos guardam a própria cópia e não mudam.
        Aplicar(t, input);
        t.AtualizadoEm = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return Resultado<WorkoutTemplate>.Sucesso(t);
    }

    public async Task<Resultado<WorkoutTemplate>> DuplicarAsync(Guid coachId, Guid templateId, CancellationToken ct = default)
    {
        var t = await ObterAsync(coachId, templateId, ct);
        if (t is null) return Resultado<WorkoutTemplate>.NaoEncontrado();
        var nome = t.Nome.Length > 110 ? t.Nome[..110] : t.Nome;
        return await CriarAsync(coachId, new TemplateInput(nome + " (cópia)", t.Tipo, t.Descricao, Clonar(t.Estrutura), t.Tags, t.Modalidade), ct);
    }

    public async Task<Resultado<WorkoutTemplate>> ArquivarAsync(Guid coachId, Guid templateId, bool arquivar, CancellationToken ct = default)
    {
        var t = await db.WorkoutTemplates.FirstOrDefaultAsync(x => x.Id == templateId && x.CoachId == coachId, ct);
        if (t is null) return Resultado<WorkoutTemplate>.NaoEncontrado();
        t.Arquivado = arquivar;
        t.AtualizadoEm = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return Resultado<WorkoutTemplate>.Sucesso(t);
    }

    private List<string> Validar(TemplateInput input)
    {
        var erros = new List<string>();
        if (string.IsNullOrWhiteSpace(input.Nome)) erros.Add("Dê um nome ao treino.");
        else if (input.Nome.Trim().Length > 120) erros.Add("Nome muito longo (máximo 120 caracteres).");
        if (input.Descricao?.Length > 4000) erros.Add("Descrição muito longa.");
        if (!modalidades.TipoValido(input.Modalidade, input.Tipo)) erros.Add("Tipo de treino não disponível para esta modalidade.");
        if (input.Tags.Count > 20) erros.Add("Use no máximo 20 tags.");
        erros.AddRange(EstruturaValidator.Validar(input.Estrutura, input.Modalidade));
        return erros;
    }

    private static void Aplicar(WorkoutTemplate t, TemplateInput input)
    {
        t.Nome = input.Nome.Trim();
        t.Tipo = input.Tipo;
        t.Modalidade = input.Modalidade;
        t.Descricao = string.IsNullOrWhiteSpace(input.Descricao) ? null : input.Descricao.Trim();
        t.Estrutura = Clonar(input.Estrutura);
        t.Tags = NormalizarTags(input.Tags);
        var est = WorkoutEstimator.Estimar(t.Estrutura, modalidade: t.Modalidade);
        t.DistanciaEstimadaM = est.DistanciaM;
        t.DuracaoEstimadaSeg = est.DuracaoSeg;
    }

    /// <summary>Tags em minúsculas, sem "#", sem repetição, até 30 caracteres.</summary>
    public static List<string> NormalizarTags(IEnumerable<string> tags) =>
        tags.Select(t => t.Trim().TrimStart('#').ToLowerInvariant())
            .Where(t => t.Length > 0)
            .Select(t => t.Length > 30 ? t[..30] : t)
            .Distinct()
            .ToList();

    /// <summary>"pista, tiros #vo2" → ["pista","tiros","vo2"].</summary>
    public static List<string> LerTags(string? texto) =>
        NormalizarTags((texto ?? "").Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Cópia profunda da estrutura (snapshot independente).</summary>
    public static EstruturaTreino Clonar(EstruturaTreino e) =>
        JsonSerializer.Deserialize<EstruturaTreino>(JsonSerializer.Serialize(e, DomainJson.Options), DomainJson.Options)!;
}
