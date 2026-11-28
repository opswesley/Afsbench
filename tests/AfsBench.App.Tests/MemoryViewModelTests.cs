using AfsBench.App.ViewModels;
using AfsBench.Core.Hardware;
using AfsBench.Core.Sensors;
using AfsBench.Core.Testing;
using Microsoft.Extensions.Time.Testing;

namespace AfsBench.App.Tests;

public class MemoryViewModelTests
{
    // O PC do Lucas: X99 com 4 slots (um por canal), A1 vazio; Team 3200 em B1 e Rise Mode 2667 em C1 e D1, todos a 2400.
    internal static HardwareInventory Inv() => Samples.Inventory() with
    {
        Memory =
        [
            new("DIMM_B1", 8L << 30, "DDR4", 3200, 2400, null, "TEAMGROUP-UD4-3200", "1"),
            new("DIMM_C1", 8L << 30, "DDR4", 2667, 2400, null, "RM-D4-8G-3200Z", "2"),
            new("DIMM_D1", 8L << 30, "DDR4", 2667, 2400, null, "RM-D4-8G-3200Z", "3"),
        ],
    };

    internal static readonly MachineLayout Layout4 = new() { MemorySlots = 4 };

    /// <summary>18,6 GB livres para o teste (20,6 GB livres no Windows, menos os 2 GB que ficam para ele).</summary>
    internal const long Livre = 20_000_000_000L + (2L << 30);

    private static MemoryViewModel Vm(Func<CancellationToken, Task<MemorySpeedResult>>? speed = null,
        Func<int, IProgress<MemoryCheckProgress>, CancellationToken, Task<MemoryCheckResult>>? check = null,
        Func<MemoryCheckRecord?>? loadLast = null, Action<MemoryCheckRecord>? saveLast = null, TimeProvider? time = null) =>
        new(Inv, speed ?? (_ => Task.FromResult(new MemorySpeedResult(78.4, 41.2, 30.5, 35.1))),
            check ?? ((p, _, _) => Task.FromResult(new MemoryCheckResult(20L << 30, p, p, 0, [], false, TimeSpan.FromMinutes(12)))), a => a())
        {
            Layout = () => Layout4,
            AvailableBytes = () => Livre,
            LoadLast = loadLast,
            SaveLast = saveLast,
            Time = time ?? TimeProvider.System,
        };

    /// <summary>Um aviso do teste: passada e padrão, quanto do padrão, erros e o tempo desde o começo.</summary>
    internal static MemoryCheckProgress Andamento(int pass, int passes, int pattern, double patternFraction, long errors, TimeSpan elapsed,
        long tested = 20_000_000_000L) => new(pass, passes, MemoryCheck.PatternNames[pattern - 1],
        ((pass - 1) * 5 + pattern - 1 + patternFraction) / (passes * 5.0), errors, tested)
    {
        Pattern = pattern,
        PatternFraction = patternFraction,
        CheckedBytes = (long)(((pass - 1) * 5 + pattern - 1 + patternFraction) * tested),
        Elapsed = elapsed,
    };

    [Fact]
    public void Summary_FromInventory()
    {
        var vm = Vm();
        vm.RefreshSummary();
        Assert.Equal("24 GB", vm.TotalText);
        Assert.Equal("3 × 8 GB DDR4", vm.ModulesText);
        Assert.Equal("2400 MT/s", vm.ConfiguredSpeedText);
        Assert.Equal("Team Group, Rise Mode", vm.BrandsText);
        Assert.Equal("18,6 GB", vm.FreeText);
    }

    // Slot por slot, na ordem da placa: A1 vazio, e os três pentes rodando abaixo do que aceitam (laranja).
    [Fact]
    public void Slots_SlotPorSlot_ComVazioEVelocidadeAbaixo()
    {
        var vm = Vm();
        vm.RefreshSummary();
        Assert.Equal(["A1", "B1", "C1", "D1"], vm.Slots.Select(s => s.Label));
        var a1 = vm.Slots[0];
        Assert.False(a1.Used);
        Assert.Null(a1.Title);
        Assert.False(a1.Slow);
        var b1 = vm.Slots[1];
        Assert.Equal((true, "Team Group, 8 GB DDR4", "aceita 3200, ", "rodando a 2400", true, "canal B"),
            (b1.Used, b1.Title, b1.Accepts, b1.Running, b1.Slow, b1.Channel));
        Assert.Equal(("Rise Mode, 8 GB DDR4", "aceita 2667, ", "canal C"), (vm.Slots[2].Title, vm.Slots[2].Accepts, vm.Slots[2].Channel));
        Assert.All(vm.Slots.Skip(1), s => Assert.True(s.Slow));
        Assert.True(vm.HasSlowSticks);
        // O desenho tem só os pentes que existem.
        Assert.Equal(["TEAM GROUP 8 GB DDR4", "RISE MODE 8 GB DDR4", "RISE MODE 8 GB DDR4"], vm.RamSpec.Labels);
    }

    [Fact]
    public void Slots_NaVelocidadeCerta_SemAviso()
    {
        var inv = Inv() with { Memory = [new("DIMM_A1", 8L << 30, "DDR4", 2400, 2400, null, "TEAMGROUP-UD4-3200", "1")] };
        var vm = new MemoryViewModel(() => inv, _ => Task.FromResult(new MemorySpeedResult(0, 0, 0, 0)),
            (_, _, _) => Task.FromException<MemoryCheckResult>(new InvalidOperationException()), a => a()) { Layout = () => new() { MemorySlots = 2 } };
        vm.RefreshSummary();
        Assert.Equal(["A1", "B1"], vm.Slots.Select(s => s.Label));
        Assert.False(vm.Slots[0].Slow);
        Assert.False(vm.Slots[1].Used);
        Assert.False(vm.HasSlowSticks);
    }

    // A lista só é refeita quando algo muda (o layout avisa a cada 30 s).
    [Fact]
    public void Slots_MesmoInventario_NaoRefazALista()
    {
        var vm = Vm();
        vm.RefreshSummary();
        var antes = vm.Slots;
        vm.RefreshSummary();
        Assert.Same(antes, vm.Slots);
    }

    // A velocidade da RAM saiu desta tela, mas a medição continua no ViewModel (a tela Benchmarks usa).
    [Fact]
    public async Task VelocidadeDaRam_ContinuaNoViewModel()
    {
        var vm = Vm();
        Assert.True(vm.MeasureCommand.CanExecute(null));
        await vm.MeasureCommand.ExecuteAsync(null);
        Assert.Equal(("78,4 ns", "41,2 GB/s", "30,5 GB/s", "35,1 GB/s"), (vm.LatencyText, vm.ReadText, vm.WriteText, vm.CopyText));
        Assert.False(vm.IsMeasuring);
    }

    [Fact]
    public async Task VelocidadeDaRam_NaoMedeDuranteOTeste()
    {
        var gate = new TaskCompletionSource<MemoryCheckResult>();
        var vm = Vm(check: (_, _, _) => gate.Task);
        var run = vm.StartCheckCommand.ExecuteAsync(null);
        Assert.False(vm.MeasureCommand.CanExecute(null));
        gate.SetResult(new MemoryCheckResult(1, 3, 3, 0, [], false, TimeSpan.Zero));
        await run;
        Assert.True(vm.MeasureCommand.CanExecute(null));
    }

    [Fact]
    public async Task Measure_Fails_ShowsFalhou()
    {
        var vm = Vm(speed: _ => Task.FromException<MemorySpeedResult>(new InvalidOperationException()));
        await vm.MeasureCommand.ExecuteAsync(null);
        Assert.Equal("falhou", vm.LatencyText);
    }

    [Fact]
    public async Task Check_NoErrors_IsApproved()
    {
        var vm = Vm();
        vm.SelectedPasses = 3;
        await vm.StartCheckCommand.ExecuteAsync(null);
        Assert.Equal("Aprovada", vm.CheckVerdict);
        Assert.Equal("Nenhum erro em 3 passadas sobre 20 GB.", vm.CheckResultText);
        Assert.Equal(Zone.Ok, vm.CheckZone);
        Assert.Equal("Aprovada: memória boa para usar", vm.ErrorsBadge);
        Assert.Equal(("0", "100% do teste completo"), (vm.RemainingValue, vm.RemainingSub));
        Assert.True(vm.BadgeOk);
    }

    [Fact]
    public async Task Check_WithErrors_IsRejected()
    {
        var vm = Vm(check: (p, _, _) => Task.FromResult(new MemoryCheckResult(20L << 30, 1, p, 7,
            [new MemoryErrorInfo(1, "Xadrez", 4096, 1, 3)], false, TimeSpan.FromMinutes(3))));
        await vm.StartCheckCommand.ExecuteAsync(null);
        Assert.Equal("Com erros", vm.CheckVerdict);
        Assert.Equal(Zone.Perigo, vm.CheckZone);
        Assert.Contains("7 erros", vm.CheckResultText);
        Assert.Equal("7", vm.CheckErrorsText);
        Assert.True(vm.HasErrors);
        Assert.True(vm.BadgeBad);
    }

    [Fact]
    public async Task Check_Throws_ShowsErro()
    {
        var vm = Vm(check: (_, _, _) => Task.FromException<MemoryCheckResult>(new OutOfMemoryException()));
        await vm.StartCheckCommand.ExecuteAsync(null);
        Assert.Equal("Erro", vm.CheckVerdict);
        Assert.False(vm.IsChecking);
    }

    [Fact]
    public async Task Stop_StopsAndSaysInterrompido()
    {
        var vm = Vm(check: (p, _, ct) =>
        {
            var tcs = new TaskCompletionSource<MemoryCheckResult>();
            ct.Register(() => tcs.TrySetResult(new MemoryCheckResult(1, 0, p, 0, [], true, TimeSpan.Zero)));
            return tcs.Task;
        });
        var run = vm.StartCheckCommand.ExecuteAsync(null);
        Assert.True(vm.StopCheckCommand.CanExecute(null));
        Assert.False(vm.StartCheckCommand.CanExecute(null));
        vm.StopCheckCommand.Execute(null);
        await run;
        Assert.Equal(("Interrompido", "Teste de memória parado pelo usuário."), (vm.CheckVerdict, vm.CheckResultText));
        Assert.True(vm.BadgeWarn);
        // Parado no meio: o quadro "Falta" não fica com o tempo velho.
        Assert.Null(vm.RemainingValue);
        Assert.Equal("parou em 0% do teste", vm.RemainingSub);
    }

    // As passadas: 1, 3 ou 5; travadas durante o teste.
    [Fact]
    public void Passes_SelectAndLock()
    {
        var gate = new TaskCompletionSource<MemoryCheckResult>();
        var vm = Vm(check: (_, _, _) => gate.Task);
        Assert.Equal([1, 3, 5], vm.PassOptions.Select(o => o.Value));
        vm.SelectPassesCommand.Execute(vm.PassOptions[2]);
        Assert.Equal(5, vm.SelectedPasses);
        Assert.Equal(("de 5", 5), (vm.PassUnit, vm.PassSteps.Count));
        _ = vm.StartCheckCommand.ExecuteAsync(null);
        vm.SelectPassesCommand.Execute(vm.PassOptions[0]);
        Assert.Equal(5, vm.SelectedPasses);
        gate.SetResult(new MemoryCheckResult(1, 5, 5, 0, [], false, TimeSpan.Zero));
    }

    // Os 6 quadros com o teste rodando: passada 1 de 3, padrão 3 (Bits andando) com 40%, nenhum erro, 5 min 43 s rodando.
    [Fact]
    public void Quadros_DuranteOTeste()
    {
        IProgress<MemoryCheckProgress>? aviso = null;
        var gate = new TaskCompletionSource<MemoryCheckResult>();
        var vm = Vm(check: (_, p, _) => { aviso = p; return gate.Task; });
        vm.RefreshSummary();
        _ = vm.StartCheckCommand.ExecuteAsync(null);
        Assert.Equal("Reservando memória…", vm.CheckStatusText);
        aviso!.Report(Andamento(1, 3, 3, 0.4, 0, TimeSpan.FromSeconds(343)));

        Assert.Equal("passada 1 de 3, padrão 3 de 5: Bits andando", vm.CheckStatusText);
        Assert.Equal(0.16, vm.CheckProgress, 6);
        Assert.Equal(("16% do teste", "faltam cerca de 31 min"), (vm.ProgressPercentText, vm.RemainingText));
        // 1. Erros
        Assert.Equal(("0", false, "Tudo certo até aqui", true), (vm.CheckErrorsText, vm.HasErrors, vm.ErrorsBadge, vm.BadgeOk));
        Assert.Equal("nenhum valor voltou diferente do que foi gravado", vm.ErrorsSub);
        // 2. Conferido neste padrão: 40% de 18,6 GB
        Assert.Equal(("7,5", "de 18,6 GB livres", 0.4), (vm.CheckedValue, vm.CheckedSub, vm.PatternProgress));
        // 3. Falta
        Assert.Equal(("31", "min", "16% do teste completo"), (vm.RemainingValue, vm.RemainingUnit, vm.RemainingSub));
        // 4. Passada
        Assert.Equal(("1", "de 3"), (vm.PassValue, vm.PassUnit));
        Assert.Equal([(false, true), (false, false), (false, false)], vm.PassSteps.Select(s => (s.IsDone, s.IsCurrent)));
        // 5. Padrão
        Assert.Equal(("3", "de 5", "Bits andando: um 1 que passa por cada posição"), (vm.PatternValue, vm.PatternUnit, vm.PatternSub));
        Assert.Equal([(true, false), (true, false), (false, true), (false, false), (false, false)], vm.PatternSteps.Select(s => (s.IsDone, s.IsCurrent)));
        // 6. Velocidade da conferência: 44,7 GB em 343 s
        Assert.Equal("0,13", vm.RateValue);

        // A lista de tracinhos é a mesma a cada aviso (nada novo por leitura).
        var passos = vm.PassSteps;
        aviso.Report(Andamento(2, 3, 1, 0.1, 0, TimeSpan.FromSeconds(900)));
        Assert.Same(passos, vm.PassSteps);
        Assert.Equal([(true, false), (false, true), (false, false)], vm.PassSteps.Select(s => (s.IsDone, s.IsCurrent)));
        gate.SetResult(new MemoryCheckResult(1, 3, 3, 0, [], false, TimeSpan.Zero));
    }

    [Fact]
    public void Quadros_ComErro_FicamVermelhos()
    {
        IProgress<MemoryCheckProgress>? aviso = null;
        var gate = new TaskCompletionSource<MemoryCheckResult>();
        var vm = Vm(check: (_, p, _) => { aviso = p; return gate.Task; });
        _ = vm.StartCheckCommand.ExecuteAsync(null);
        aviso!.Report(Andamento(1, 3, 2, 0.5, 3, TimeSpan.FromSeconds(200)));
        Assert.Equal(("3", true, true), (vm.CheckErrorsText, vm.HasErrors, vm.BadgeBad));
        Assert.Equal("valores que voltaram diferentes do que foi gravado", vm.ErrorsSub);
        gate.SetResult(new MemoryCheckResult(1, 3, 3, 3, [], false, TimeSpan.Zero));
    }

    // Mais de uma hora: "1:05 h" e "faltam cerca de 1 h 05 min". Logo no começo ainda não dá para saber.
    [Fact]
    public void Falta_HorasECalculando()
    {
        IProgress<MemoryCheckProgress>? aviso = null;
        var gate = new TaskCompletionSource<MemoryCheckResult>();
        var vm = Vm(check: (_, p, _) => { aviso = p; return gate.Task; });
        _ = vm.StartCheckCommand.ExecuteAsync(null);
        aviso!.Report(Andamento(1, 3, 1, 0, 0, TimeSpan.Zero));
        Assert.Null(vm.RemainingValue);
        Assert.Null(vm.RateValue);
        Assert.Equal("calculando quanto falta", vm.RemainingText);
        // 10% em 7 min 13 s: faltam 65 min.
        aviso.Report(Andamento(1, 3, 2, 0.5, 0, TimeSpan.FromSeconds(433)));
        Assert.Equal(("1:05", "h", "faltam cerca de 1 h 05 min"), (vm.RemainingValue, vm.RemainingUnit, vm.RemainingText));
        gate.SetResult(new MemoryCheckResult(1, 3, 3, 0, [], false, TimeSpan.Zero));
    }

    // A grade padrões x passadas: 5 linhas, uma coluna por passada; feito, conferindo (com a barra) e falta.
    [Fact]
    public void Grade_PadroesPorPassadas()
    {
        IProgress<MemoryCheckProgress>? aviso = null;
        var gate = new TaskCompletionSource<MemoryCheckResult>();
        var vm = Vm(check: (_, p, _) => { aviso = p; return gate.Task; });
        vm.RefreshSummary();
        // Parado, antes de tudo: 5 x 3, tudo esperando.
        Assert.Equal(["Padrão", "Passada 1", "Passada 2", "Passada 3"], vm.MatrixColumns);
        Assert.Equal(5, vm.Matrix.Count);
        Assert.Equal("1. Zeros e uns", vm.Matrix[0].Header.Name);
        Assert.Equal("grava tudo 0 e depois tudo 1", vm.Matrix[0].Header.Description);
        Assert.All(vm.Matrix, r => Assert.Equal(3, r.Cells.Count));
        Assert.All(vm.Matrix.SelectMany(r => r.Cells), c => Assert.True(c.IsWait));
        var grade = vm.Matrix;

        _ = vm.StartCheckCommand.ExecuteAsync(null);
        aviso!.Report(Andamento(1, 3, 1, 1, 0, TimeSpan.FromSeconds(100)));
        aviso.Report(Andamento(1, 3, 2, 1, 2, TimeSpan.FromSeconds(200)));
        aviso.Report(Andamento(1, 3, 3, 0.4, 2, TimeSpan.FromSeconds(243)));
        Assert.Same(grade, vm.Matrix);
        var c1 = vm.Matrix[0].Cells[0];
        Assert.Equal((true, false, "sem erro", "18,6 GB"), (c1.IsDone, c1.HasErrors, c1.Text, c1.Detail));
        var c2 = vm.Matrix[1].Cells[0];
        Assert.Equal((true, true, "2 erros"), (c2.IsDone, c2.HasErrors, c2.Text));
        var c3 = vm.Matrix[2].Cells[0];
        Assert.Equal((true, 0.4, "conferindo", "40%"), (c3.IsRunning, c3.Fraction, c3.Text, c3.Detail));
        Assert.True(vm.Matrix[3].Cells[0].IsWait);
        Assert.True(vm.Matrix[0].Cells[1].IsWait);

        // Parou: a célula de agora diz onde parou, e nenhum tracinho fica como "agora".
        gate.SetResult(new MemoryCheckResult(20_000_000_000L, 0, 3, 2, [], true, TimeSpan.FromMinutes(4)));
        Assert.Equal((false, true, "parou em 40%"), (c3.IsRunning, c3.IsStopped, c3.Text));
        Assert.All(vm.PassSteps.Concat(vm.PatternSteps), s => Assert.False(s.IsCurrent));
        Assert.Equal(2, vm.PatternSteps.Count(s => s.IsDone));
    }

    // Erros na passada 2: cada célula fica com os erros dela; ao parar com erros, a célula que rodava recebe os que
    // apareceram depois do último aviso.
    [Fact]
    public void Grade_ErrosNaPassada2_EAoParar()
    {
        IProgress<MemoryCheckProgress>? aviso = null;
        var gate = new TaskCompletionSource<MemoryCheckResult>();
        var vm = Vm(check: (_, p, _) => { aviso = p; return gate.Task; });
        _ = vm.StartCheckCommand.ExecuteAsync(null);
        for (var pat = 1; pat <= 5; pat++)
            aviso!.Report(Andamento(1, 3, pat, 1, 0, TimeSpan.FromSeconds(100 * pat)));
        aviso!.Report(Andamento(2, 3, 1, 1, 2, TimeSpan.FromSeconds(600)));
        aviso.Report(Andamento(2, 3, 2, 0.5, 2, TimeSpan.FromSeconds(650)));
        Assert.All(vm.Matrix, r => Assert.Equal((true, false), (r.Cells[0].IsDone, r.Cells[0].HasErrors)));
        Assert.Equal(("2 erros", "2 erros", true), (vm.Matrix[0].Cells[1].Text, vm.Matrix[0].Cells[1].Short, vm.Matrix[0].Cells[1].IsDone));
        var agora = vm.Matrix[1].Cells[1];
        Assert.Equal(("conferindo", "50%"), (agora.Text, agora.Short));

        // Parou com 5 erros no total: 3 apareceram no padrão 2 depois do último aviso.
        gate.SetResult(new MemoryCheckResult(20_000_000_000L, 1, 3, 5, [], true, TimeSpan.FromMinutes(11)));
        Assert.Equal((true, true, "3 erros, parou", "3 erros"), (agora.IsStopped, agora.HasErrors, agora.Text, agora.Short));
        Assert.Equal("·", vm.Matrix[2].Cells[1].Short);
    }

    [Fact]
    public void Grade_ParouSemErro_FormaCurta()
    {
        IProgress<MemoryCheckProgress>? aviso = null;
        var gate = new TaskCompletionSource<MemoryCheckResult>();
        var vm = Vm(check: (_, p, _) => { aviso = p; return gate.Task; });
        _ = vm.StartCheckCommand.ExecuteAsync(null);
        aviso!.Report(Andamento(1, 3, 1, 0.4, 0, TimeSpan.FromSeconds(40)));
        gate.SetResult(new MemoryCheckResult(20_000_000_000L, 0, 3, 0, [], true, TimeSpan.FromMinutes(1)));
        Assert.Equal(("parou em 40%", "parou 40%"), (vm.Matrix[0].Cells[0].Text, vm.Matrix[0].Cells[0].Short));
    }

    // Trocar as passadas depois de um resultado limpa tudo junto: quadros, grade, veredito, selo e erros.
    [Fact]
    public async Task TrocarPassadas_DepoisDoResultado_LimpaTudo()
    {
        var vm = Vm(check: (p, _, _) => Task.FromResult(new MemoryCheckResult(20L << 30, 1, p, 7,
            [new MemoryErrorInfo(1, "Xadrez", 4096, 1, 3)], false, TimeSpan.FromMinutes(3))));
        await vm.StartCheckCommand.ExecuteAsync(null);
        Assert.Equal("Com erros", vm.CheckVerdict);
        vm.SelectPassesCommand.Execute(vm.PassOptions[0]);
        Assert.Null(vm.CheckVerdict);
        Assert.Null(vm.CheckResultText);
        Assert.Equal(("0", false), (vm.CheckErrorsText, vm.HasErrors));
        Assert.Equal(("Aperte Iniciar para começar", false, false, false), (vm.ErrorsBadge, vm.BadgeOk, vm.BadgeWarn, vm.BadgeBad));
        Assert.Equal("nenhum valor voltou diferente do que foi gravado", vm.ErrorsSub);
        Assert.Equal(["Padrão", "Passada 1"], vm.MatrixColumns);
        Assert.All(vm.Matrix, r => Assert.True(Assert.Single(r.Cells).IsWait));
        Assert.Equal(0, vm.CheckProgress);
    }

    // O último teste completo fica salvo; interrompido não conta.
    [Fact]
    public async Task UltimoTeste_MostraESalva()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 11, 20, 23, 0, 0, TimeSpan.Zero));
        time.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("BRT", TimeSpan.FromHours(-3), "BRT", "BRT"));
        var salvos = new List<MemoryCheckRecord>();
        var vm = Vm(loadLast: () => new MemoryCheckRecord(new DateTimeOffset(2026, 11, 15, 21, 30, 0, TimeSpan.FromHours(-3)), 3, 0, 18L << 30, TimeSpan.FromMinutes(41)),
            saveLast: salvos.Add, time: time);
        vm.RefreshSummary();
        Assert.True(vm.HasLast);
        Assert.Equal(("3 passadas, 0 erros", "15/11/2026, levou 41 min"), (vm.LastTitle, vm.LastSub));

        await vm.StartCheckCommand.ExecuteAsync(null);
        var salvo = Assert.Single(salvos);
        Assert.Equal((3, 0L), (salvo.Passes, salvo.Errors));
        Assert.Equal(("3 passadas, 0 erros", "20/11/2026, levou 12 min"), (vm.LastTitle, vm.LastSub));
    }

    [Fact]
    public async Task UltimoTeste_Interrompido_NaoSalva()
    {
        var salvos = new List<MemoryCheckRecord>();
        var vm = Vm(check: (p, _, _) => Task.FromResult(new MemoryCheckResult(1, 0, p, 0, [], true, TimeSpan.Zero)), saveLast: salvos.Add);
        vm.RefreshSummary();
        Assert.False(vm.HasLast);
        Assert.Equal("Nenhum ainda", vm.LastTitle);
        await vm.StartCheckCommand.ExecuteAsync(null);
        Assert.Empty(salvos);
        Assert.False(vm.HasLast);
    }

    // O teste de RAM também esquenta a CPU; no limite, para.
    [Fact]
    public async Task Check_StopsWhenCpuTooHot()
    {
        CancellationToken seen = default;
        var gate = new TaskCompletionSource<MemoryCheckResult>();
        var vm = Vm(check: (p, _, ct) => { seen = ct; ct.Register(() => gate.TrySetResult(new MemoryCheckResult(1, 0, p, 0, [], true, TimeSpan.Zero))); return gate.Task; });
        var run = vm.StartCheckCommand.ExecuteAsync(null);
        vm.Preview(new SensorSnapshot(DateTimeOffset.Now, [new SensorReading("c", "/cpu", "Xeon", "CPU", SensorKind.Temperature, "CPU Package", 99, "°C")]));
        await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.True(seen.IsCancellationRequested);
        Assert.Equal("CPU chegou a 99 °C (limite 85 °C). Teste de memória parado.", vm.CheckResultText);
    }

    [Fact]
    public void BeforeStarting_FaltaAndSpeedShowDashInsteadOfNoReading()
    {
        var vm = Vm();
        Assert.Equal("-", vm.RemainingShown);
        Assert.Equal("", vm.RemainingUnitShown);
        Assert.Equal("ainda não começou", vm.RemainingSub);
        Assert.Equal("-", vm.RateShown);
        Assert.Equal("", vm.RateUnitShown);
    }

    [Fact]
    public void WaitingCells_ShowOnlyADot()
    {
        var vm = Vm();
        Assert.All(vm.Matrix.SelectMany(r => r.Cells), c => Assert.Equal(("·", true), (c.Short, c.IsWait)));
    }
}
