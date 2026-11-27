using AfsBench.App.ViewModels;
using AfsBench.Core.Benchmarks;
using AfsBench.Core.Games;
using AfsBench.Core.Hardware;
using AfsBench.Core.Sharing;
using AfsBench.Core.Storage;

namespace AfsBench.App.Tests;

/// <summary>
/// Antes e depois de subir a memória do PC do Lucas de 2400 para 2667 (Xeon E5-2667 v4, RTX 5060 8 GB, 24 GB DDR4,
/// SSD Gigabyte em C:), com os 9 benchmarks e 3 jogos.
/// </summary>
internal static class ResultSamples
{
    internal static readonly DateTimeOffset Antes = new(2026, 11, 21, 20, 0, 0, TimeSpan.FromHours(-3));
    internal static readonly DateTimeOffset Depois = new(2026, 11, 22, 21, 0, 0, TimeSpan.FromHours(-3));

    internal static HardwareInventory Pc(int ramMts) => BenchSamples.Inventory() with
    {
        Memory = [.. BenchSamples.Inventory().Memory.Select(m => m with { ConfiguredSpeedMts = ramMts })],
    };

    private static BenchmarkResult Bench(BenchmarkDefinition def, double score, DateTimeOffset t, string config = "x") =>
        new($"{def.Id}-{t:yyyyMMdd}", def.Id, def.Name, config, t, t.AddMinutes(1), "Concluido", null, [], score, 1, null, null, null, null, null);

    private static GameSessionRecord Partida(string game, double avg, double low, DateTimeOffset t) => new($"{game}-{t:yyyyMMdd}",
        new GameInfo(game.ToLowerInvariant() + ".exe", game, 1920, 1080, 75), "RTX 5060", "Xeon", t, t.AddMinutes(25),
        new FpsSummary(low * 0.8, avg, avg * 1.3, low, low * 0.7, TimeSpan.FromMinutes(25), TimeSpan.Zero), []);

    /// <summary>Notas (antes, depois) na ordem do catálogo e FPS (médio, 1% baixo) antes e depois.</summary>
    internal static ResultBundle Bundle(string name, DateTimeOffset t, bool depois) => ResultBundle.Create(name, t, Pc(depois ? 2667 : 2400),
    [
        Bench(BenchmarkCatalog.CpuMulti, depois ? 12240 : 11920, t),
        Bench(BenchmarkCatalog.CpuSingle, depois ? 1440 : 1425, t),
        Bench(BenchmarkCatalog.CpuGame, depois ? 149 : 141, t),
        Bench(BenchmarkCatalog.RamBandwidth, depois ? 42.9 : 38.4, t),
        Bench(BenchmarkCatalog.RamLatency, depois ? 84 : 91, t),
        Bench(BenchmarkCatalog.GpuScene, depois ? 13620 : 13510, t),
        Bench(BenchmarkCatalog.GpuRt, depois ? 5260 : 5230, t),
        Bench(BenchmarkCatalog.Disk, depois ? 2482 : 2490, t, "Arquivo de 1 GB · unidade C:"),
        Bench(BenchmarkCatalog.MapLoad, depois ? 12.5 : 12.8, t, "Mapa · unidade C:"),
    ], [],
    [
        Partida("CS2", depois ? 302 : 291, depois ? 171 : 163, t),
        Partida("Fortnite", depois ? 181 : 176, depois ? 118 : 112, t),
        Partida("GTA V", depois ? 101 : 98, depois ? 70 : 74, t),
    ], []);

    internal static CompareViewModel Vm(BundleStore store, string outDir, Func<string?>? pick = null, Action<string>? reveal = null) =>
        new(n => Bundle(n, Depois, depois: true), store, () => outDir, () => Task.FromResult(pick?.Invoke()), reveal ?? (_ => { }));
}

public sealed class CompareViewModelTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 21, 20, 0, 0, TimeSpan.Zero);
    private readonly string root = Path.Combine(Path.GetTempPath(), "afsbench-compare", Guid.NewGuid().ToString("N"));

    public void Dispose() { if (Directory.Exists(root)) Directory.Delete(root, true); }

    private BundleStore Store() => new(new AppPaths(Path.Combine(root, "app")));

    private static ResultBundle Bundle(string name, double score) => ResultBundle.Create(name, T0, null,
        [new BenchmarkResult(name, "cpu-jogo-v1", "n", "x", T0, T0, "Concluido", null, [], score, 1, null, null, null, null, null)], [], [], []);

    [Fact]
    public async Task Guardar_DepoisImportar_ComparaLadoALado()
    {
        var store = Store();
        var outDir = Path.Combine(root, "docs");
        string? revealed = null;
        var score = 100.0;
        var vm = new CompareViewModel(n => Bundle(n, score), store, () => outDir, () => Task.FromResult<string?>(revealed), f => revealed = f)
        {
            ExportName = "com HD",
        };
        vm.Refresh();
        Assert.Single(vm.Choices);

        // Guardar: entra na lista (A) e a cópia para levar vai para a pasta de exportar.
        vm.ExportCommand.Execute(null);
        Assert.NotNull(revealed);
        Assert.Equal(outDir, Path.GetDirectoryName(revealed));
        Assert.StartsWith("Guardado: com HD.", vm.Message);
        Assert.Equal(2, vm.Choices.Count);
        Assert.Equal("com HD", vm.Left!.Name);
        Assert.Equal("este PC, 21/11/2026", vm.Left.Tag);

        score = 120; // depois da troca de peça
        // Importar a cópia levada de volta não duplica.
        await vm.ImportCommand.ExecuteAsync(null);
        Assert.Equal(2, vm.Choices.Count);
        Assert.StartsWith("com HD", vm.Left!.Label);
        Assert.Equal("Este PC (agora)", vm.Right!.Label);
        Assert.True(vm.CanDelete);
        var line = vm.Groups.Single().Lines.Single();
        Assert.Equal("+20%", line.Diff); // agora (120) é melhor que o guardado (100)
        Assert.Equal("Melhor", line.Change);
        Assert.Equal("melhorou +20%", line.ChangeText);

        vm.DeleteCommand.Execute(null);
        Assert.Single(vm.Choices);
        Assert.Equal("Removido da lista: com HD.", vm.Message);
    }

    [Fact]
    public async Task ImportarOutraCoisa_Avisa()
    {
        Directory.CreateDirectory(root);
        var junk = Path.Combine(root, "x.afsbench");
        File.WriteAllText(junk, "lixo");
        var vm = new CompareViewModel(n => Bundle(n, 1), Store(), () => root, () => Task.FromResult<string?>(junk), _ => { });
        vm.Refresh();
        await vm.ImportCommand.ExecuteAsync(null);
        Assert.Equal("Esse arquivo não é um resultado do AfsBench.", vm.Message);
        Assert.Single(vm.Choices);

        // Grande demais, de outra versão ou com caminho estranho: o mesmo aviso, sem quebrar.
        var grande = Path.Combine(root, "grande.afsbench");
        using (var f = File.Create(grande))
            f.SetLength(BundleStore.MaxBytes + 1);
        foreach (var arquivo in new[] { grande, Path.Combine(root, "sumiu.afsbench"), "nome\0ruim" })
        {
            vm.ImportFile(arquivo);
            Assert.Equal("Esse arquivo não é um resultado do AfsBench.", vm.Message);
        }
        File.WriteAllText(junk, """{"Format":7,"Name":"x","ExportedAt":"2026-11-10T20:00:00Z"}""");
        vm.ImportFile(junk);
        Assert.Equal("Esse arquivo não é um resultado do AfsBench.", vm.Message);
        Assert.Single(vm.Choices);
    }

    [Fact]
    public void ImportarDeOutroPc_ViraAEOAgoraFicaEmB()
    {
        var outro = BundleStore.Write(ResultSamples.Bundle("PC do João", new DateTimeOffset(2026, 11, 5, 20, 0, 0, TimeSpan.FromHours(-3)), false),
            Path.Combine(root, "pendrive"));
        var vm = ResultSamples.Vm(Store(), root);
        vm.Refresh();
        vm.ImportFile(outro);
        Assert.Equal("Importado: PC do João.", vm.Message);
        Assert.Equal("PC do João", vm.Left!.Name);
        Assert.Equal("importado, 05/11/2026", vm.Left.Tag);
        Assert.True(vm.Right!.IsNow);
        Assert.Equal("este PC, agora", vm.RightSide!.Tag);
    }

    private CompareViewModel AntesEDepois()
    {
        var store = Store();
        store.Save(ResultSamples.Bundle("Memória a 2400", ResultSamples.Antes, false));
        var vm = ResultSamples.Vm(store, root);
        vm.Refresh();
        return vm;
    }

    [Fact]
    public void PadraoAEAGuardadaEBEAgora_EAPecaQueMudouFicaMarcada()
    {
        var vm = AntesEDepois();
        Assert.Equal("Memória a 2400", vm.LeftName);
        Assert.Equal("Este PC agora", vm.RightName);
        Assert.Equal(["Processador", "Memória, mudou", "Placa de vídeo", "Disco"], vm.LeftSide!.Parts.Select(p => p.Label));
        Assert.Equal([false, true, false, false], vm.RightSide!.Parts.Select(p => p.Changed));
        Assert.Equal("24 GB DDR4 2400", vm.LeftSide.Parts[1].Value);
        Assert.Equal("24 GB DDR4 2667", vm.RightSide.Parts[1].Value);
        Assert.Equal("Xeon E5-2667 v4", vm.RightSide.Parts[0].Value);
        Assert.Equal("RTX 5060 8 GB", vm.RightSide.Parts[2].Value);
        Assert.Equal("SSD Gigabyte 480 GB +2", vm.RightSide.Parts[3].Value);
    }

    [Fact]
    public void DuasColunas_PorPeca_EJogosComMedioE1PorCentoBaixo()
    {
        var vm = AntesEDepois();
        Assert.Equal(["cpu", "ram", "gpu"], vm.LeftGroups.Select(g => g.Part));
        Assert.Equal(["disk", "game"], vm.RightGroups.Select(g => g.Part));
        Assert.Equal(["Processador", "Memória RAM", "Placa de vídeo", "Disco", "Jogos"], vm.Groups.Select(g => g.Title));
        Assert.Equal(["CS2, FPS médio", "CS2, 1% mais baixo", "Fortnite, FPS médio", "Fortnite, 1% mais baixo", "GTA V, FPS médio", "GTA V, 1% mais baixo"],
            vm.RightGroups[1].Lines.Select(l => l.Label));
        Assert.Equal("memory", vm.Groups[1].Icon);
    }

    [Fact]
    public void Cores_PelaDirecao_LatenciaETempoMenorEMelhor_E3PorCentoEIgual()
    {
        var vm = AntesEDepois();
        CompareLine L(string label) => vm.Groups.SelectMany(g => g.Lines).Single(l => l.Label == label);

        var banda = L("Banda");
        Assert.True(banda.IsBetter);
        Assert.Equal("melhorou +12%", banda.ChangeText);
        Assert.Equal("38,4", banda.LeftNumber);
        Assert.Equal(" GB/s", banda.Unit);

        // Latência caiu de 91 para 84 ns: verde.
        var lat = L("Latência");
        Assert.True(lat.IsBetter);
        Assert.Equal("melhorou +8%", lat.ChangeText);
        Assert.Equal("menor é melhor", lat.Sub);
        Assert.True(lat.LeftBar > lat.RightBar); // a barra mostra o número de verdade

        // Carregamento de 12,8 s para 12,5 s: 2%, fica igual (apagada), com a unidade do disco embaixo.
        var carga = L("Carregamento de jogo");
        Assert.True(carga.IsSame);
        Assert.Equal("igual", carga.ChangeText);
        Assert.Equal("menor é melhor, unidade C:", carga.Sub);

        // Vários núcleos: +2,7% é igual; o 1% baixo do GTA V caiu 5%: vermelho.
        Assert.True(L("Vários núcleos").IsSame);
        var gta = L("GTA V, 1% mais baixo");
        Assert.True(gta.IsWorse);
        Assert.True(gta.IsChanged);
        Assert.Equal("piorou 5%", gta.ChangeText);
        Assert.Equal("Pior", gta.Change);
        Assert.Equal(1, gta.LeftBar);
    }

    [Fact]
    public void Inverter_TrocaAEB_EADiferencaVira()
    {
        var vm = AntesEDepois();
        var antes = vm.Left;
        var agora = vm.Right;
        Assert.True(vm.SwapCommand.CanExecute(null));
        vm.SwapCommand.Execute(null);
        Assert.Same(agora, vm.Left);
        Assert.Same(antes, vm.Right);
        Assert.Equal("Este PC agora", vm.LeftSide!.Name);
        var lat = vm.Groups.SelectMany(g => g.Lines).Single(l => l.Label == "Latência");
        Assert.True(lat.IsWorse);
        Assert.Equal("piorou 8%", lat.ChangeText);
        // A peça que mudou continua marcada dos dois lados.
        Assert.True(vm.LeftSide.Parts[1].Changed);

        vm.SwapCommand.Execute(null);
        Assert.Same(antes, vm.Left);
    }

    [Fact]
    public void Refresh_GuardaAsEscolhas_ETirarDaListaDeUmLado()
    {
        var store = Store();
        store.Save(ResultSamples.Bundle("Xeon com HD", ResultSamples.Antes.AddDays(-10), false));
        store.Save(ResultSamples.Bundle("Memória a 2400", ResultSamples.Antes, false));
        var vm = ResultSamples.Vm(store, root);
        vm.Refresh();
        Assert.Equal(["Este PC agora", "Memória a 2400", "Xeon com HD"], vm.Choices.Select(c => c.Name));
        Assert.Equal("Memória a 2400", vm.Left!.Name); // a mais nova
        vm.Right = vm.Choices[2];
        vm.Refresh();
        Assert.Equal("Memória a 2400", vm.Left!.Name);
        Assert.Equal("Xeon com HD", vm.Right!.Name);

        vm.DeleteCommand.Execute(vm.Right);
        Assert.Equal(2, vm.Choices.Count);
        Assert.Equal("Memória a 2400", vm.Left!.Name);
        Assert.True(vm.Right!.IsNow);
        Assert.Single(store.Saved());

        // A de agora não sai da lista.
        vm.DeleteCommand.Execute(vm.Right);
        Assert.Equal(2, vm.Choices.Count);
    }

    [Fact]
    public void Diff_AteTresPorCento_MostraZero_ComoAEtiquetaIgual()
    {
        var line = new CompareLine(new CompareRow("g", "i", "100", "102", 2.0, false));
        Assert.Equal("0%", line.Diff);
        Assert.Equal("igual", line.ChangeText);
        Assert.Equal("+5%", new CompareLine(new CompareRow("g", "i", "100", "105", 5.0, false)).Diff);
    }
}
