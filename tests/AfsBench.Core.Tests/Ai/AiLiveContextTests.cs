using AfsBench.Core.Ai;
using AfsBench.Core.Sensors;
using Xunit;

namespace AfsBench.Core.Tests.Ai;

public class AiLiveContextTests
{
    private static SensorReading R(string type, SensorKind kind, string name, double? v, string unit) =>
        new($"{type}/{name}", type, type, type, kind, name, v, unit);

    [Fact]
    public void Live_ResumeTemperaturaEUsoDeCpuGpuEMemoria()
    {
        var snap = new SensorSnapshot(DateTimeOffset.Now,
        [
            R("CPU", SensorKind.Temperature, "CPU Package", 61, "°C"),
            R("CPU", SensorKind.Load, "CPU Total", 23, "%"),
            R("GPU", SensorKind.Temperature, "GPU Core", 55, "°C"),
            R("GPU", SensorKind.Load, "GPU Core", 8, "%"),
            R("Memória", SensorKind.Load, "Memory", 47, "%"),
        ]);
        var t = AiContext.Live(snap);
        Assert.Contains("CPU temperatura 61", t);
        Assert.Contains("CPU uso 23%", t);
        Assert.Contains("Placa de vídeo temperatura 55", t);
        Assert.Contains("Memória em uso 47%", t);
    }

    [Fact]
    public void Live_SemLeituras_FicaVazio()
    {
        Assert.Equal("", AiContext.Live(null));
        Assert.Equal("", AiContext.Live(new SensorSnapshot(DateTimeOffset.Now, [])));
    }

    [Fact]
    public void Acoes_QueMudamAlgo_TemTextoDeConfirmacao_EAsDeLeituraNao()
    {
        foreach (var id in new[] { "ligar_modo_leve", "desligar_modo_leve", "ligar_overlay", "desligar_overlay", "iniciar_teste", "limpar_ram", "desligar_modo_jogo" })
            Assert.True(AiActions.Find(id)!.NeedsConfirm, id);
        foreach (var id in new[] { "abrir_hardware", "abrir_sensores", "parar_teste", "diagnostico" })
            Assert.False(AiActions.Find(id)!.NeedsConfirm, id);
        Assert.Equal(AiActions.All.Count, AiActions.All.Select(a => a.Id).Distinct().Count());
    }

    [Fact]
    public void Persona_TemPersonalidade_EPermiteRespostaMaiorQueAntes()
    {
        Assert.Contains("amigo", AiPersona.Voice);
        Assert.Contains("12 linhas", AiPersona.Chat);
        Assert.DoesNotContain("8 linhas", AiPersona.Chat);
    }

    [Fact]
    public void ListaDeProgramas_TemIdsValidosSemRepeticao_ECadaUmVirouAcaoComConfirmacaoDupla()
    {
        var all = AfsBench.Core.Programs.Installables.All;
        Assert.Equal(all.Count, all.Select(p => p.Key).Distinct().Count());
        Assert.Equal(all.Count, all.Select(p => p.WingetId).Distinct().Count());
        foreach (var p in all)
        {
            Assert.Matches(@"^[A-Za-z0-9+.\-]+\.[A-Za-z0-9+.\-]+$", p.WingetId);
            var a = AiActions.Find("instalar_" + p.Key)!;
            Assert.True(a.NeedsConfirm && a.ChangesPc);
            Assert.Contains(p.Name, a.Confirm);
            Assert.Contains(p.Publisher, a.Confirm);
        }

        Assert.Null(AfsBench.Core.Programs.Installables.FromActionId("instalar_sensores"));
        Assert.Null(AfsBench.Core.Programs.Installables.FromActionId("instalar_virus"));
        Assert.Equal("Google.Chrome", AfsBench.Core.Programs.Installables.FromActionId("instalar_chrome")!.WingetId);
    }

    [Fact]
    public void Persona_PerguntaQuandoOPedidoEAmbiguo_ENomeiaAPecaQueNaoRoda()
    {
        Assert.Contains("mais de um sentido", AiPersona.Chat);
        Assert.Contains("tema_escuro", AiPersona.Chat + AiActions.Catalog);
        Assert.Contains("nome da peça", AiPersona.Chat);
        foreach (var id in new[] { "tema_escuro", "tema_claro", "tema_windows", "overlay_canto_se", "overlay_cor_roxo", "gravar", "parar_gravacao" })
            Assert.False(AiActions.Find(id)!.NeedsConfirm, id); // são escolhas do programa: o clique já é a decisão
    }
}
