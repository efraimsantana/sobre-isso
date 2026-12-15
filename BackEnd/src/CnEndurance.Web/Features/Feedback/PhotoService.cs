using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Infrastructure.Auth;
using CnEndurance.Web.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Features.Feedback;

/// <summary>Arquivo recebido (independente de IFormFile para facilitar testes).</summary>
public sealed record PhotoUpload(string NomeArquivo, long Tamanho, Func<Stream> Abrir);

public sealed record PhotoUploadResult(bool NotFound, int Salvas, IReadOnlyList<string> Erros);

public sealed record PhotoView(Guid Id, string Url, string MiniaturaUrl, int Largura, int Altura, bool PodeExcluir);

/// <summary>
/// Fotos do treino (§4.3): só o atleta dono envia/exclui; máx. 5 por treino e 10 MB por arquivo; EXIF/GPS
/// removidos; miniatura; bucket privado. URLs pré-assinadas SÓ depois de <c>CanViewWorkoutDetailsAsync</c>.
/// Chaves: fotos/{atleta}/{treino}/{foto}.jpg — o prefixo fotos/{atleta}/ permite apagar tudo na exclusão de conta.
/// </summary>
public sealed class PhotoService(AppDbContext db, ICoachingAccess access, IFileStorage storage, ILogger<PhotoService> logger)
{
    public static string Prefixo(Guid athleteId) => $"fotos/{athleteId:N}/";

    public async Task<PhotoUploadResult> AddAsync(Guid userId, Guid workoutId, IReadOnlyList<PhotoUpload> arquivos, CancellationToken ct = default)
    {
        var workout = await db.ScheduledWorkouts.AsNoTracking().SingleOrDefaultAsync(w => w.Id == workoutId, ct);
        if (workout is null || !access.CanRegisterExecution(userId, workout)) return new(true, 0, []);

        var erros = new List<string>();
        var existentes = await db.WorkoutPhotos.CountAsync(p => p.ScheduledWorkoutId == workoutId, ct);
        var salvas = 0;
        foreach (var arq in arquivos)
        {
            var nome = string.IsNullOrWhiteSpace(arq.NomeArquivo) ? "foto" : Path.GetFileName(arq.NomeArquivo);
            if (existentes + salvas >= WorkoutPhoto.MaxPorTreino)
            {
                erros.Add($"Limite de {WorkoutPhoto.MaxPorTreino} fotos por treino: \"{nome}\" não foi enviada.");
                continue;
            }
            if (arq.Tamanho > WorkoutPhoto.MaxBytesUpload)
            {
                erros.Add($"\"{nome}\" passa de 10 MB.");
                continue;
            }
            if (arq.Tamanho <= 0)
            {
                erros.Add($"\"{nome}\" está vazia.");
                continue;
            }

            byte[] dados;
            await using (var s = arq.Abrir())
            using (var ms = new MemoryStream())
            {
                await CopiarComLimiteAsync(s, ms, WorkoutPhoto.MaxBytesUpload + 1, ct);
                dados = ms.ToArray();
            }
            if (dados.LongLength > WorkoutPhoto.MaxBytesUpload)
            {
                erros.Add($"\"{nome}\" passa de 10 MB.");
                continue;
            }

            var formato = PhotoProcessor.DetectarFormato(dados);
            if (formato is null)
            {
                erros.Add($"\"{nome}\": formato não aceito. Use JPEG, PNG, WebP ou HEIC.");
                continue;
            }
            var processada = PhotoProcessor.Processar(dados);
            if (processada is null)
            {
                erros.Add(formato == PhotoFormat.Heic ? $"\"{nome}\": {PhotoProcessor.MensagemHeic}" : $"\"{nome}\": não conseguimos ler essa imagem.");
                continue;
            }

            var photo = new WorkoutPhoto { ScheduledWorkoutId = workoutId, UploadedById = userId };
            photo.ChaveArquivo = $"{Prefixo(workout.AthleteId)}{workoutId:N}/{photo.Id:N}.jpg";
            photo.ChaveMiniatura = $"{Prefixo(workout.AthleteId)}{workoutId:N}/{photo.Id:N}_mini.jpg";
            photo.Largura = processada.Largura;
            photo.Altura = processada.Altura;
            photo.TamanhoBytes = processada.Jpeg.LongLength;

            await storage.UploadAsync(photo.ChaveArquivo, new MemoryStream(processada.Jpeg), "image/jpeg", ct);
            await storage.UploadAsync(photo.ChaveMiniatura, new MemoryStream(processada.Miniatura), "image/jpeg", ct);
            db.WorkoutPhotos.Add(photo);
            await db.SaveChangesAsync(ct);
            salvas++;
        }
        return new(false, salvas, erros);
    }

    /// <summary>Fotos com URLs pré-assinadas, ou nulo (sem gerar URL nenhuma) se o usuário não pode ver os detalhes.</summary>
    public async Task<IReadOnlyList<PhotoView>?> ListAsync(Guid userId, ScheduledWorkout workout, CancellationToken ct = default)
    {
        if (!await access.CanViewWorkoutDetailsAsync(userId, workout, ct)) return null;
        var fotos = await db.WorkoutPhotos.AsNoTracking()
            .Where(p => p.ScheduledWorkoutId == workout.Id).OrderBy(p => p.CriadoEm).ToListAsync(ct);
        var podeExcluir = access.CanRegisterExecution(userId, workout);
        var result = new List<PhotoView>(fotos.Count);
        foreach (var f in fotos)
            result.Add(new PhotoView(f.Id,
                await storage.GetPresignedUrlAsync(f.ChaveArquivo, ct: ct),
                await storage.GetPresignedUrlAsync(f.ChaveMiniatura, ct: ct),
                f.Largura, f.Altura, podeExcluir));
        return result;
    }

    /// <summary>Exclui a foto (só o atleta dono). Falso se não existir ou sem permissão.</summary>
    public async Task<bool> DeleteAsync(Guid userId, Guid photoId, CancellationToken ct = default)
    {
        var photo = await db.WorkoutPhotos.Include(p => p.ScheduledWorkout).SingleOrDefaultAsync(p => p.Id == photoId, ct);
        if (photo is null || !access.CanRegisterExecution(userId, photo.ScheduledWorkout)) return false;
        db.WorkoutPhotos.Remove(photo);
        await db.SaveChangesAsync(ct);
        foreach (var key in new[] { photo.ChaveArquivo, photo.ChaveMiniatura })
        {
            try { await storage.DeleteAsync(key, ct); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Não foi possível apagar o objeto {Key} do storage", key);
            }
        }
        return true;
    }

    private static async Task CopiarComLimiteAsync(Stream origem, Stream destino, long limite, CancellationToken ct)
    {
        var buffer = new byte[81920];
        long total = 0;
        int lidos;
        while ((lidos = await origem.ReadAsync(buffer, ct)) > 0)
        {
            total += lidos;
            if (total > limite) { await destino.WriteAsync(buffer.AsMemory(0, lidos - (int)(total - limite)), ct); return; }
            await destino.WriteAsync(buffer.AsMemory(0, lidos), ct);
        }
    }
}
