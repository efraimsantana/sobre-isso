using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Calendar;
using CnEndurance.Web.Features.Goals;
using CnEndurance.Web.Features.Plans;
using CnEndurance.Web.Pages.Calendar;

namespace CnEndurance.Tests.Unit;

/// <summary>Regras de datas da Fase 3: copiar semana e aplicar plano (semanas parciais).</summary>
public class PlansDatesTests
{
    // 2027-03-01 é segunda-feira.
    private static readonly DateOnly Seg = new(2027, 3, 1);

    [Theory]
    [InlineData("2027-03-01", "2027-03-01")] // segunda
    [InlineData("2027-03-03", "2027-03-01")] // quarta
    [InlineData("2027-03-07", "2027-03-01")] // domingo ainda é da mesma semana
    [InlineData("2027-03-08", "2027-03-08")] // segunda seguinte
    public void InicioDaSemana_SegundaFeira(string data, string esperado) =>
        Assert.Equal(DateOnly.Parse(esperado), PlanDates.InicioDaSemana(DateOnly.Parse(data)));

    [Fact]
    public void CopiarSemana_MantemODiaDaSemana()
    {
        var quarta = Seg.AddDays(2);
        var domingo = Seg.AddDays(6);
        // Destino informado por qualquer dia da semana (sexta 2027-03-19) → semana de 15/03.
        var destino = new DateOnly(2027, 3, 19);
        Assert.Equal(new DateOnly(2027, 3, 17), PlanDates.DataNaSemanaDestino(quarta, Seg, destino));
        Assert.Equal(new DateOnly(2027, 3, 21), PlanDates.DataNaSemanaDestino(domingo, Seg, destino));
        // Origem também pode vir por qualquer dia (quinta da semana de origem).
        Assert.Equal(new DateOnly(2027, 3, 15), PlanDates.DataNaSemanaDestino(Seg, Seg.AddDays(3), destino));
    }

    [Fact]
    public void CopiarSemana_ParaSemanaAnterior_E_ViradaDeAno()
    {
        var sexta = new DateOnly(2027, 12, 31); // sexta; semana começa em 27/12
        Assert.Equal(new DateOnly(2028, 1, 7), PlanDates.DataNaSemanaDestino(sexta, sexta, new DateOnly(2028, 1, 3)));
        Assert.Equal(new DateOnly(2027, 12, 24), PlanDates.DataNaSemanaDestino(sexta, sexta, new DateOnly(2027, 12, 20)));
    }

    [Fact]
    public void CopiarSemana_Validacao()
    {
        Assert.Contains(CopyWeekService.Validar(0, Seg, Seg.AddDays(7), true), e => e.Contains("não tem treinos"));
        // Mesmo atleta, mesma semana (dias diferentes da mesma semana) → erro.
        Assert.Contains(CopyWeekService.Validar(3, Seg, Seg.AddDays(4), true), e => e.Contains("outra semana"));
        // Outro atleta na mesma semana → ok.
        Assert.Empty(CopyWeekService.Validar(3, Seg, Seg, false));
        Assert.Empty(CopyWeekService.Validar(3, Seg, Seg.AddDays(7), true));
    }

    private sealed record Item(int Semana, DayOfWeek Dia, int Ordem = 0, string Nome = "");

    [Fact]
    public void Plano_ComecandoNaSegunda_AplicaTudo()
    {
        Item[] itens = [new(1, DayOfWeek.Monday), new(1, DayOfWeek.Sunday), new(2, DayOfWeek.Wednesday), new(3, DayOfWeek.Saturday)];
        var r = PlanDates.Expandir(Seg, 3, itens, i => i.Semana, i => i.Dia, i => i.Ordem);
        Assert.Equal(
            [Seg, Seg.AddDays(6), Seg.AddDays(9), Seg.AddDays(19)],
            r.Select(x => x.Data).ToArray());
    }

    [Fact]
    public void Plano_ComecandoNaQuarta_PulaOsDiasAnterioresDaPrimeiraSemana()
    {
        var quarta = Seg.AddDays(2);
        Item[] itens =
        [
            new(1, DayOfWeek.Monday, Nome: "pulado"),
            new(1, DayOfWeek.Tuesday, Nome: "pulado"),
            new(1, DayOfWeek.Wednesday, Nome: "primeiro"),
            new(1, DayOfWeek.Sunday, Nome: "dom"),
            new(2, DayOfWeek.Monday, Nome: "seg2"),
        ];
        var r = PlanDates.Expandir(quarta, 2, itens, i => i.Semana, i => i.Dia, i => i.Ordem);
        Assert.Equal(["primeiro", "dom", "seg2"], r.Select(x => x.Item.Nome).ToArray());
        Assert.Equal(quarta, r[0].Data);
        Assert.Equal(Seg.AddDays(6), r[1].Data);
        Assert.Equal(Seg.AddDays(7), r[2].Data);
        // A última semana termina no domingo da semana N contada a partir da semana do início.
        Assert.Equal(Seg.AddDays(13), PlanDates.Fim(quarta, 2));
    }

    [Fact]
    public void Plano_ComecandoNoDomingo_SoODomingoDaSemana1()
    {
        var domingo = Seg.AddDays(6);
        Item[] itens = [new(1, DayOfWeek.Saturday), new(1, DayOfWeek.Sunday), new(2, DayOfWeek.Monday)];
        var r = PlanDates.Expandir(domingo, 2, itens, i => i.Semana, i => i.Dia, i => i.Ordem);
        Assert.Equal([domingo, domingo.AddDays(1)], r.Select(x => x.Data).ToArray());
    }

    [Fact]
    public void Plano_IgnoraSemanasForaDoPlano_E_OrdenaPorDataEOrdem()
    {
        Item[] itens = [new(5, DayOfWeek.Monday), new(0, DayOfWeek.Monday), new(1, DayOfWeek.Friday, 1, "b"), new(1, DayOfWeek.Friday, 0, "a")];
        var r = PlanDates.Expandir(Seg, 4, itens, i => i.Semana, i => i.Dia, i => i.Ordem);
        Assert.Equal(["a", "b"], r.Select(x => x.Item.Nome).ToArray());
    }

    [Fact]
    public void ItemAvulso_MontaPassoComDuracaoEZona()
    {
        var erros = new List<string>();
        var c = PlansService.ConteudoAvulso(new ItemAvulsoForm { Nome = " Rodagem ", Tipo = TipoTreino.Rodagem, Duracao = "8", DuracaoTipo = TipoDuracao.Distancia, Zona = "z2" },
            UnidadeDistancia.Km, erros);
        Assert.Empty(erros);
        Assert.Equal("Rodagem", c.Nome);
        var passo = Assert.Single(c.Estrutura.Passos);
        Assert.Equal(8000, passo.Duracao!.Valor);
        Assert.Equal("Z2", passo.Alvo!.Valor);

        PlansService.ConteudoAvulso(new ItemAvulsoForm { Duracao = "abc", Zona = "Z9" }, UnidadeDistancia.Km, erros);
        Assert.Equal(2, erros.Count);
    }

    [Fact]
    public void Prova_ValidaDataEConverteUnidades()
    {
        var g = new AthleteGoal();
        var erros = GoalsService.Aplicar(g, new GoalForm { Nome = "Meia", Tipo = GoalTipo.Prova }, UnidadeDistancia.Km);
        Assert.Contains(erros, e => e.Contains("data"));

        erros = GoalsService.Aplicar(g, new GoalForm { Nome = "Meia", Data = "2027-06-06", Distancia = "13,1", TempoAlvo = "1:55:00", Prioridade = GoalPrioridade.A }, UnidadeDistancia.Milha);
        Assert.Empty(erros);
        Assert.InRange(g.DistanciaM!.Value, 21000, 21200);
        Assert.Equal(6900, g.TempoAlvoSeg);
        Assert.Null(g.Resultado.TempoSeg);
        Assert.Null(g.Resultado.Comentario);

        // Objetivo pode não ter data.
        Assert.Empty(GoalsService.Aplicar(new AthleteGoal(), new GoalForm { Nome = "Correr 1000 km no ano", Tipo = GoalTipo.Objetivo }, UnidadeDistancia.Km));
    }

    [Theory]
    [InlineData("2026-11-30T00:00:00-03:00", "2026-11-30")]
    [InlineData("2026-11-30", "2026-11-30")]
    public void Calendario_LeDataDoFullCalendar(string texto, string esperado)
    {
        Assert.True(IndexModel.TryDia(texto, out var d));
        Assert.Equal(DateOnly.Parse(esperado), d);
        Assert.False(IndexModel.TryDia("ontem", out _));
    }

    [Theory]
    [InlineData("#FD5602", "#0A0A0A")] // laranja → texto preto (§11.3)
    [InlineData("#525252", "#FFFFFF")] // descanso (cinza escuro) → branco
    [InlineData("#94A3B8", "#0A0A0A")]
    public void Calendario_CorDoTextoPorContraste(string fundo, string texto) =>
        Assert.Equal(texto, CalendarService.CorTexto(fundo));
}
