using System.Net;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Load;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

namespace CnEndurance.Tests.Infrastructure;

/// <summary>Helpers das features Feedback/Load: treinos direto no banco, imagens de teste e upload multipart.</summary>
public static partial class TestData
{
    /// <summary>"Hoje" no fuso da aplicação (o mesmo usado pelas regras de carga).</summary>
    public static Task<DateOnly> HojeAsync(this AppFixture app) =>
        app.WithScopeAsync(sp => Task.FromResult(sp.GetRequiredService<LoadClock>().Hoje()));

    /// <summary>Cria um treino prescrito direto no banco (a prescrição de verdade é da Fase 2).</summary>
    public static Task<ScheduledWorkout> CriarTreinoAsync(this AppFixture app, Guid athleteId, Guid coachId, DateOnly data,
        WorkoutStatus status = WorkoutStatus.Planned, string nome = "Rodagem 8 km", TipoTreino tipo = TipoTreino.Rodagem, int? distanciaPlanejadaM = 8000) =>
        app.WithScopeAsync(async sp =>
        {
            var db = sp.GetRequiredService<AppDbContext>();
            var w = new ScheduledWorkout
            {
                AthleteId = athleteId, CoachId = coachId, Data = data, Nome = nome, Tipo = tipo, Status = status,
                Estrutura = distanciaPlanejadaM is int m
                    ? new EstruturaTreino { Passos = [new() { Tipo = TipoPasso.Corrida, Duracao = new() { Tipo = TipoDuracao.Distancia, Valor = m }, Alvo = new() { Tipo = TipoAlvo.Zona, Valor = "Z2" } }] }
                    : new EstruturaTreino(),
            };
            db.ScheduledWorkouts.Add(w);
            await db.SaveChangesAsync();
            return w;
        });

    /// <summary>Grava uma execução direto no banco (para montar histórico de carga).</summary>
    public static Task ExecutarDiretoAsync(this AppFixture app, Guid workoutId, int distanciaM, int duracaoSeg, int rpe = 5, bool dor = false) =>
        app.WithDbAsync(async db =>
        {
            var w = await db.ScheduledWorkouts.FindAsync(workoutId) ?? throw new InvalidOperationException("treino não existe");
            w.Status = WorkoutStatus.Completed;
            db.WorkoutExecutions.Add(new WorkoutExecution
            {
                ScheduledWorkoutId = workoutId, DistanciaRealM = distanciaM, DuracaoRealSeg = duracaoSeg, Rpe = rpe, Sensacao = 4,
                TeveDor = dor, DorLocal = dor ? "Joelho" : null, DorIntensidade = dor ? 4 : null,
                CargaSrpe = WorkoutExecution.CalcularCargaSrpe(rpe, duracaoSeg),
            });
            await db.SaveChangesAsync();
        });

    /// <summary>Token antiforgery do formulário da página (GET).</summary>
    public static async Task<string> AntiforgeryTokenAsync(this HttpClient client, string url)
    {
        var html = await (await client.GetAsync(url)).Content.ReadAsStringAsync();
        var m = AntiforgeryRegex().Match(html);
        if (!m.Success) throw new InvalidOperationException($"Token antiforgery não encontrado em {url}.");
        return WebUtility.HtmlDecode(m.Groups[1].Value);
    }

    /// <summary>POST num handler nomeado (?handler=X) com o token antiforgery obtido no GET da página.</summary>
    public static async Task<HttpResponseMessage> PostHandlerAsync(this HttpClient client, string pageUrl, string handler, Dictionary<string, string> campos)
    {
        campos["__RequestVerificationToken"] = await client.AntiforgeryTokenAsync(pageUrl);
        return await client.PostAsync($"{pageUrl}?handler={handler}", new FormUrlEncodedContent(campos));
    }

    /// <summary>JPEG sólido gerado com SkiaSharp.</summary>
    public static byte[] Jpeg(int largura = 800, int altura = 600)
    {
        using var bmp = new SKBitmap(largura, altura);
        using (var canvas = new SKCanvas(bmp))
        {
            canvas.Clear(new SKColor(0xFD, 0x56, 0x02));
            using var paint = new SKPaint { Color = SKColors.Black };
            canvas.DrawRect(0, 0, largura / 2f, altura / 4f, paint); // marca o canto superior esquerdo
        }
        using var img = SKImage.FromBitmap(bmp);
        return img.Encode(SKEncodedImageFormat.Jpeg, 90).ToArray();
    }

    /// <summary>
    /// Insere um segmento APP1/EXIF (logo após o SOI) com Orientation e um bloco GPS (GPSLatitudeRef = "S").
    /// </summary>
    public static byte[] ComExif(byte[] jpeg, ushort orientacao = 1)
    {
        var tiff = new List<byte>();
        void U16(int v) { tiff.Add((byte)(v >> 8)); tiff.Add((byte)v); }
        void U32(int v) { U16(v >> 16); U16(v & 0xFFFF); }
        tiff.AddRange("MM"u8.ToArray()); U16(0x2A); U32(8);
        // IFD0 (offset 8): 2 entradas → 2 + 2*12 + 4 = 30 bytes → GPS IFD no offset 38.
        U16(2);
        U16(0x0112); U16(3); U32(1); U16(orientacao); U16(0);  // Orientation
        U16(0x8825); U16(4); U32(1); U32(38);                  // GPSInfo IFD pointer
        U32(0);
        // GPS IFD: GPSLatitudeRef = "S\0"
        U16(1);
        U16(0x0001); U16(2); U32(2); tiff.Add((byte)'S'); tiff.Add(0); U16(0);
        U32(0);

        var payload = "Exif\0\0"u8.ToArray().Concat(tiff).ToArray();
        var len = payload.Length + 2;
        var app1 = new byte[] { 0xFF, 0xE1, (byte)(len >> 8), (byte)len }.Concat(payload);
        return jpeg.Take(2).Concat(app1).Concat(jpeg.Skip(2)).ToArray();
    }

    public static bool ContemExif(byte[] jpeg) =>
        jpeg.AsSpan().IndexOf("Exif\0\0"u8) >= 0 || TemSegmento(jpeg, 0xE1);

    /// <summary>Percorre os segmentos JPEG até o SOS procurando um marcador.</summary>
    public static bool TemSegmento(byte[] jpeg, byte marcador)
    {
        var i = 2;
        while (i + 4 <= jpeg.Length && jpeg[i] == 0xFF)
        {
            var m = jpeg[i + 1];
            if (m == marcador) return true;
            if (m == 0xDA) return false; // início dos dados da imagem
            i += 2 + (jpeg[i + 2] << 8 | jpeg[i + 3]);
        }
        return false;
    }
}
