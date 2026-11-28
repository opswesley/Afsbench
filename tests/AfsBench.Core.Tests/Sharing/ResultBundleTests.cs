using AfsBench.Core.Benchmarks;
using AfsBench.Core.Games;
using AfsBench.Core.Hardware;
using AfsBench.Core.Sharing;
using AfsBench.Core.Storage;

namespace AfsBench.Core.Tests.Sharing;

public sealed class ResultBundleTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 21, 20, 0, 0, TimeSpan.Zero);
    private readonly string root = Path.Combine(Path.GetTempPath(), "afsbench-bundle", Guid.NewGuid().ToString("N"));

    public void Dispose() { if (Directory.Exists(root)) Directory.Delete(root, true); }

    private static HardwareInventory Inv() => new(T0, new OsInfo("Windows 11", "10", "26200", "x64"), new MotherboardInfo(null, null, null, null, null), [],
        [new MemoryModule("A", 8L << 30, "DDR4", 2400, 2400, "T", "P", "SERIAL-RAM")],
        [new DiskInfo("HD", "SERIAL-DISCO", 1L << 40, "HDD", "SATA", "Saudável", 30, null, null)],
        [new GpuInfo("RTX 5060", @"PCI\VEN_10DE&SUBSYS_SEGREDO", 8L << 30, "1", null)],
        [new MonitorInfo("AOC", "24", "SERIAL-MON", 1920, 1080, 60, 75, null)]);

    private static BenchmarkResult Bench(string test, double score, string config = "x") =>
        new($"{test}-{score}", test, "n", config, T0, T0, "Concluido", null, [], score, 1, null, null, null, null, null);

    private static GameSessionRecord Session(string game, double avg) => new(Guid.NewGuid().ToString("N"), new GameInfo("g", game, 1920, 1080, 60),
        null, null, T0, T0.AddMinutes(10), new FpsSummary(40, avg, 70, 30, 20, TimeSpan.FromMinutes(10), TimeSpan.Zero), []);

    [Fact]
    public void Export_LeavesSerialsOut_AndImportReadsItBack()
    {
        var bundle = ResultBundle.Create("Xeon com HD", T0, Inv(), [Bench("cpu-jogo-v1", 140)], [], [Session("Dragon's Dogma 2", 60)], []);
        var file = BundleStore.Write(bundle, root);
        var text = File.ReadAllText(file);
        Assert.DoesNotContain("SERIAL", text);
        Assert.DoesNotContain("SEGREDO", text);
        Assert.EndsWith(".afsbench", file);

        var store = new BundleStore(new AppPaths(Path.Combine(root, "app")));
        var imported = store.Import(file)!;
        Assert.Equal("Xeon com HD", imported.Name);
        Assert.Single(store.Imported());
    }

    // Pacote feito por outro programa (ou à mão) com números de série: eles não entram no AfsBench nem na cópia importada.
    [Fact]
    public void Import_HandMadeBundleWithSerials_DropsThem()
    {
        var raw = new ResultBundle(1, "De fora", T0, Inv(), [], [], [], []);
        Directory.CreateDirectory(root);
        var file = Path.Combine(root, "fora.afsbench");
        File.WriteAllText(file, System.Text.Json.JsonSerializer.Serialize(raw));
        Assert.Contains("SERIAL", File.ReadAllText(file));

        var store = new BundleStore(new AppPaths(Path.Combine(root, "app")));
        var b = store.Import(file)!;
        Assert.All(b.Inventory!.Memory, m => Assert.Null(m.SerialNumber));
        Assert.All(b.Inventory.Disks, d => Assert.Null(d.SerialNumber));
        Assert.All(b.Inventory.Monitors, m => Assert.Null(m.SerialNumber));
        Assert.All(b.Inventory.Gpus, g => Assert.Null(g.PnpDeviceId));
        var (copy, _) = Assert.Single(store.Imported());
        Assert.DoesNotContain("SERIAL", File.ReadAllText(copy));
        Assert.DoesNotContain("SEGREDO", File.ReadAllText(copy));
    }

    // Textos que faltam no arquivo (null) viram vazio, em vez de travar a tela que mostra o teste.
    [Fact]
    public void MissingTexts_BecomeEmpty()
    {
        var texto = """
            {"Format":1,"Name":"PC","ExportedAt":"2026-11-05T20:00:00Z",
             "Inventory":{"Os":null,"Board":null,"Cpus":[{"Name":"Ryzen 5","InstructionSets":[null,"AVX2"]}],"Memory":[],"Disks":[],"Gpus":[],
                          "Monitors":[{"Model":"  24\u0007 "}],"FailedSections":[null]},
             "Benchmarks":[{"TestId":"cpu-jogo-v1","Score":10,"Id":null,"Name":null,"Outcome":null,"Passes":null,"Details":{"a":1}}],
             "Tests":[{"ProfileId":null,"Profile":null,"Outcome":null,"Metrics":[null,{"Metric":null},{"Metric":"cpu-temp","Max":80}]}],
             "Sessions":[{"Id":null,"Game":{"Name":"CS2","ExeName":null},"Fps":{"Average":100},"Metrics":null,"Bottlenecks":[null,"CPU"]}],
             "Captures":[{"Id":null,"Game":{"Name":"CS2"},"Fps":{"Average":90}}]}
            """;
        var b = BundleStore.Read(Arquivo("nulos.afsbench", texto))!;
        Assert.NotNull(b);
        Assert.Equal("", b.Inventory!.Os.Name);
        Assert.Equal(["AVX2"], b.Inventory.Cpus[0].InstructionSets);
        Assert.Equal("24", b.Inventory.Monitors[0].Model);
        Assert.Empty(b.Inventory.FailedSections);
        var bench = Assert.Single(b.Benchmarks);
        Assert.Equal("", bench.Id);
        Assert.Equal("", bench.Name);
        Assert.Empty(bench.Passes);
        var test = Assert.Single(b.Tests);
        Assert.Equal("", test.Profile);
        Assert.Equal("", test.Outcome);
        Assert.Equal("cpu-temp", Assert.Single(test.Metrics).Metric);
        Assert.Equal("", b.Sessions[0].Game.ExeName);
        Assert.Equal(["CPU"], b.Sessions[0].Bottlenecks);
        Assert.Equal("", b.Captures[0].Id);
    }

    [Fact]
    public void NotABundle_IsRefused()
    {
        Directory.CreateDirectory(root);
        var file = Path.Combine(root, "qualquer.afsbench");
        File.WriteAllText(file, "{\"isso\":\"não é pacote\"}");
        Assert.Null(BundleStore.Read(file));
        File.WriteAllText(file, "lixo");
        Assert.Null(BundleStore.Read(file));
    }

    [Fact]
    public void Compare_BenchmarksAndGames_WithDiffPct_LowerIsBetterFlipped()
    {
        var hd = ResultBundle.Create("HD", T0, null,
            [Bench("cpu-jogo-v1", 140), Bench("carregamento-v1", 20, "Mapa · unidade D:")], [], [Session("Dragon's Dogma 2", 60)], []);
        var ssd = ResultBundle.Create("SSD", T0, null,
            [Bench("cpu-jogo-v1", 140), Bench("carregamento-v1", 5, "Mapa · unidade C:")], [], [Session("Dragon's Dogma 2", 63)], []);
        var rows = BundleComparison.Compare(hd, ssd);
        var load = rows.Single(r => r.Item == "Carregamento de jogo");
        Assert.Equal(75, load.DiffPct!.Value, 1); // 20 s para 5 s: 75% melhor
        Assert.Equal("5,0 s (C:)", load.Right);
        Assert.Equal(0, rows.Single(r => r.Item == "Processador em jogo").DiffPct);
        Assert.Equal(5, rows.Single(r => r.Item == "Dragon's Dogma 2, FPS médio").DiffPct!.Value, 1);
    }

    private static GameSessionRecord Partida(string game, double avg, double low, int minutes) => new(Guid.NewGuid().ToString("N"),
        new GameInfo("g", game, 1920, 1080, 75), null, null, T0, T0.AddMinutes(minutes),
        new FpsSummary(low * 0.8, avg, avg * 1.3, low, low * 0.7, TimeSpan.FromMinutes(minutes), TimeSpan.Zero), []);

    [Fact]
    public void Compare_Jogo_TemLinhaDe1PorCentoBaixo()
    {
        var antes = ResultBundle.Create("Memória a 2400", T0, null, [], [], [Partida("CS2", 288, 141, 10), Partida("CS2", 300, 150, 30)], []);
        var depois = ResultBundle.Create("Memória a 2667", T0, null, [], [], [Partida("CS2", 302, 171, 20)], []);
        var rows = BundleComparison.Compare(antes, depois);

        Assert.Equal(["CS2, FPS médio", "CS2, 1% mais baixo"], rows.Select(r => r.Item));
        Assert.All(rows, r => Assert.Equal("game", r.Part));
        Assert.All(rows, r => Assert.Equal("Jogos", r.Group));
        var media = rows[0];
        var baixo = rows[1];
        // Média pelo tempo de cada partida: (288*10 + 300*30) / 40 = 297; 1% baixo: (141*10 + 150*30) / 40 = 147,75.
        Assert.Equal(297, media.LeftValue!.Value, 3);
        Assert.Equal(147.75, baixo.LeftValue!.Value, 3);
        Assert.Equal("148", baixo.LeftNumber);
        Assert.Equal("171", baixo.RightNumber);
        Assert.Equal("FPS", baixo.Unit);
        Assert.Equal((171 - 147.75) / 147.75 * 100, baixo.DiffPct!.Value, 3);
        Assert.False(baixo.LowerIsBetter);
        Assert.Equal("CS2, 1% mais baixo", baixo.Label);
    }

    [Fact]
    public void Compare_JogoSem1PorCentoBaixo_FicaSemDado()
    {
        var a = ResultBundle.Create("A", T0, null, [], [], [Partida("GTA V", 96, 0, 10)], []);
        var b = ResultBundle.Create("B", T0, null, [], [], [Partida("GTA V", 98, 61, 10)], []);
        var baixo = BundleComparison.Compare(a, b).Single(r => r.Item == "GTA V, 1% mais baixo");
        Assert.Null(baixo.LeftValue);
        Assert.Equal("-", baixo.LeftNumber);
        Assert.Null(baixo.DiffPct);
    }

    [Fact]
    public void Compare_PorPeca_NaOrdemDaTela_ComNomeCurtoEUnidade()
    {
        var a = ResultBundle.Create("A", T0, null,
            [Bench("cpu-render-multi-v1", 11850), Bench("ram-banda-v1", 38.24), Bench("ram-latencia-v1", 92), Bench("disco-v1", 2490, "1 GB · unidade Z:")], [], [], []);
        var b = ResultBundle.Create("B", T0, null,
            [Bench("cpu-render-multi-v1", 12240), Bench("ram-banda-v1", 42.9), Bench("ram-latencia-v1", 84), Bench("disco-v1", 2500, "1 GB · unidade C:")], [], [], []);
        var rows = BundleComparison.Compare(a, b);
        Assert.Equal(["cpu", "ram", "ram", "disk"], rows.Select(r => r.Part));
        Assert.Equal(["Processador", "Memória RAM", "Memória RAM", "Disco"], rows.Select(r => r.Group));
        Assert.Equal(["Vários núcleos", "Banda", "Latência", "Leitura e escrita"], rows.Select(r => r.Label));
        Assert.Equal("11.850", rows[0].LeftNumber);
        Assert.Equal("pontos", rows[0].Unit);
        Assert.Equal("38,2", rows[1].LeftNumber);
        Assert.Equal("GB/s", rows[1].Unit);
        // Latência: menos é melhor, então cair de 92 para 84 é melhorar.
        Assert.True(rows[2].LowerIsBetter);
        Assert.True(rows[2].DiffPct > 8);
        Assert.Equal("Z:", rows[3].LeftNote);
        Assert.Equal("C:", rows[3].RightNote);
    }

    private static HardwareInventory Pc(int ramMts, params DiskInfo[] disks) => Inv() with
    {
        Cpus = [new CpuInfo("Intel(R) Xeon(R) CPU E5-2667 v4 @ 3.20GHz", "GenuineIntel", 8, 16, 3200, 3600, 2048, 25600, "SOCKET 0", [])],
        Memory =
        [
            new MemoryModule("DIMM_B1", 8L << 30, "DDR4", 3200, ramMts, "Team", "TEAMGROUP-UD4-3200", null),
            new MemoryModule("DIMM_C1", 8L << 30, "DDR4", 2667, ramMts, "Rise", "RM-D4-8G-3200Z", null),
            new MemoryModule("DIMM_D1", 8L << 30, "DDR4", 2667, ramMts, "Rise", "RM-D4-8G-3200Z", null),
        ],
        Gpus = [new GpuInfo("NVIDIA GeForce RTX 5060", null, 8L << 30, "32.0.15.8180", null)],
        Disks = disks,
    };

    private static readonly DiskInfo Ssd = new("GIGABYTE GP-GSTFS31480GNTD", null, 480_103_981_056, "SSD", "SATA", "Saudável", 34, 9120, null);
    private static readonly DiskInfo Externo = new("WDC WD5000LPVX USB Device", null, 500_107_862_016, null, "USB", null, null, null, null);
    private static readonly DiskInfo Seagate = new("ST2000DM008-2UB102", null, 2_000_398_934_016, "HDD", "SATA", "Saudável", 38, 21400, null);

    [Fact]
    public void Pecas_DoPcDoLucas_EAQueMudou()
    {
        var antes = SituationParts.From(Pc(2400, Ssd, Externo, Seagate));
        var depois = SituationParts.From(Pc(2667, Ssd, Externo, Seagate));
        Assert.Equal("Xeon E5-2667 v4", antes.Cpu);
        Assert.Equal("24 GB DDR4 2400", antes.Ram);
        Assert.Equal("RTX 5060 8 GB", antes.Gpu);
        Assert.Equal("SSD Gigabyte 480 GB +2", antes.Disk);
        Assert.Equal("SSD Gigabyte 480 GB, HD externo WD 500 GB, HD Seagate 2 TB", antes.DiskAll);
        Assert.Equal([false, true, false, false], antes.Changed(depois));

        // Trocar o HD pelo SSD muda o disco; sem inventário de um lado, nada fica marcado.
        Assert.Equal([false, false, false, true], SituationParts.From(Pc(2400, Seagate)).Changed(antes));
        Assert.Equal("HD Seagate 2 TB", SituationParts.From(Pc(2400, Seagate)).Disk);
        var vazio = SituationParts.From(null);
        Assert.Equal("sem leitura", vazio.Cpu);
        Assert.Equal([false, false, false, false], vazio.Changed(antes));
    }

    private string Arquivo(string nome, string texto)
    {
        Directory.CreateDirectory(root);
        var file = Path.Combine(root, nome);
        File.WriteAllText(file, texto);
        return file;
    }

    /// <summary>Um arquivo como o que a versão antiga gravava (sem campos novos, sem a lista de capturas).</summary>
    private const string Antigo = """
        {
          "Format": 1,
          "Name": "Xeon com HD",
          "ExportedAt": "2026-11-10T20:00:00-03:00",
          "Inventory": {
            "CollectedAt": "2026-11-10T19:00:00-03:00",
            "Os": { "Name": "Windows 11", "Version": "10", "Build": "26200", "Architecture": "x64" },
            "Board": { "Manufacturer": null, "Model": null, "BiosVendor": null, "BiosVersion": null, "BiosDate": null },
            "Cpus": [ { "Name": "Intel(R) Xeon(R) CPU E5-2667 v4 @ 3.20GHz", "Manufacturer": "GenuineIntel", "Cores": 8, "Threads": 16,
                        "BaseClockMhz": 3200, "MaxClockMhz": 3600, "L2CacheKb": 2048, "L3CacheKb": 25600, "Socket": "SOCKET 0", "InstructionSets": [] } ],
            "Memory": [ { "Slot": "DIMM_B1", "CapacityBytes": 8589934592, "Type": "DDR4", "SpeedMts": 3200, "ConfiguredSpeedMts": 2400,
                          "Manufacturer": null, "PartNumber": "X", "SerialNumber": null } ],
            "Disks": [ { "Model": "ST2000DM008-2UB102", "SerialNumber": null, "SizeBytes": 2000398934016, "MediaType": "HDD", "BusType": "SATA",
                         "HealthStatus": "Saudável", "TemperatureC": 38, "PowerOnHours": 21400, "WearPercent": null } ],
            "Gpus": [ { "Name": "NVIDIA GeForce RTX 5060", "PnpDeviceId": null, "VramBytes": 8589934592, "DriverVersion": null, "DriverDate": null } ],
            "Monitors": []
          },
          "Benchmarks": [ { "Id": "1", "TestId": "cpu-jogo-v1", "Name": "n", "Config": "x", "StartedAt": "2026-11-10T20:00:00-03:00",
                            "EndedAt": "2026-11-10T20:01:00-03:00", "Outcome": "Concluido", "Reason": null, "Passes": [140], "Score": 140,
                            "VariationPct": 1, "CpuMaxC": null, "GpuMaxC": null, "Details": null, "Cpu": null, "Gpu": null } ],
          "Tests": [],
          "Sessions": [ { "Id": "s", "Game": { "ExeName": "cs2.exe", "Name": "CS2", "Width": 1920, "Height": 1080, "RefreshHz": 75 },
                          "Gpu": null, "Cpu": null, "StartedAt": "2026-11-10T20:00:00-03:00", "EndedAt": "2026-11-10T20:10:00-03:00",
                          "Fps": { "Min": 120, "Average": 288, "Max": 400, "OnePercentLow": 141, "PointOnePercentLow": 90, "Measured": "00:10:00" },
                          "Metrics": [] } ]
        }
        """;

    [Fact]
    public void ArquivoDaVersaoAntiga_ContinuaAbrindo()
    {
        var b = BundleStore.Read(Arquivo("antigo.afsbench", Antigo))!;
        Assert.Equal("Xeon com HD", b.Name);
        Assert.Empty(b.Captures);
        Assert.Equal("HD Seagate 2 TB", SituationParts.From(b.Inventory).Disk);
        Assert.Equal("8 GB DDR4 2400", SituationParts.From(b.Inventory).Ram);
        var rows = BundleComparison.Compare(b, b);
        Assert.Equal(["Processador em jogo", "CS2, FPS médio", "CS2, 1% mais baixo"], rows.Select(r => r.Item));
    }

    [Theory]
    [InlineData("""{"Format":1,"Name":5,"ExportedAt":"2026-11-10T20:00:00Z"}""")]
    [InlineData("""{"Format":99,"Name":"x","ExportedAt":"2026-11-10T20:00:00Z"}""")]
    [InlineData("""{"Format":1,"Name":"   ","ExportedAt":"2026-11-10T20:00:00Z"}""")]
    [InlineData("""{"Format":1,"Name":"x"}""")]
    [InlineData("""{"Format":1,"Name":"x","ExportedAt":"9999-12-31T23:59:59Z"}""")]
    [InlineData("""{"Format":1,"Name":"x","ExportedAt":"2026-11-10T20:00:00Z","Sessions":[{"Game":{"Name":"CS2"},"Fps":{"Average":"muito"}}]}""")]
    [InlineData("[1,2,3]")]
    [InlineData("")]
    public void ArquivoRuim_ERecusado(string texto) => Assert.Null(BundleStore.Read(Arquivo("ruim.afsbench", texto)));

    [Fact]
    public void ArquivoGrandeDemais_ERecusadoSemLer()
    {
        Directory.CreateDirectory(root);
        var file = Path.Combine(root, "grande.afsbench");
        using (var f = File.Create(file))
            f.SetLength(BundleStore.MaxBytes + 1);
        Assert.Null(BundleStore.Read(file));
        Assert.Null(BundleStore.Read(Path.Combine(root, "nao-existe.afsbench")));
        Assert.Null(BundleStore.Read("caminho\0ruim"));
    }

    [Fact]
    public void CamposAbsurdos_SaoLimpos_SemQuebrarAComparacao()
    {
        var texto = """
            {"Format":1,"Name":"..\\..\\..\\Windows\\PC\u0007 do João que tem um nome muito muito muito muito muito muito muito comprido demais",
             "ExportedAt":"2026-11-05T20:00:00Z",
             "Inventory":{"Cpus":[null,{"Name":null}],"Memory":[{"CapacityBytes":-5},{"CapacityBytes":9223372036854775807,"ConfiguredSpeedMts":-1}],
                          "Disks":null,"Gpus":[{"Name":"GTX 1050 Ti","VramBytes":-1}],"Monitors":null},
             "Benchmarks":[null,{"TestId":null,"Score":5},{"TestId":"cpu-jogo-v1","Score":-3},{"TestId":"gpu-cena-v1","Score":1e300,"Config":null},
                           {"TestId":"disco-v1","Score":900,"Config":null}],
             "Tests":[null],
             "Sessions":[null,{"Game":null},{"Game":{"Name":"CS2"},"Fps":null},{"Game":{"Name":"   "},"Fps":{"Average":100}},
                         {"Game":{"Name":"CS2"},"Fps":{"Average":176,"OnePercentLow":-50,"Measured":"-00:10:00"}},
                         {"Game":{"Name":"GTA V"},"Fps":{"Average":1e9}}],
             "Captures":[null,{"Game":null,"Fps":null}]}
            """;
        var b = BundleStore.Read(Arquivo("absurdo.afsbench", texto))!;
        Assert.NotNull(b);
        Assert.True(b.Name.Length <= ResultBundle.MaxNameLength);
        Assert.DoesNotContain('\u0007', b.Name);
        Assert.Single(b.Sessions);
        Assert.Equal(0, b.Sessions[0].Fps.OnePercentLow);
        Assert.Equal(TimeSpan.Zero, b.Sessions[0].Fps.Measured);
        Assert.Empty(b.Captures);
        Assert.Empty(b.Tests);
        Assert.Equal(3, b.Benchmarks.Count);
        Assert.Null(b.Benchmarks.Single(x => x.TestId == "cpu-jogo-v1").Score);
        Assert.Null(b.Benchmarks.Single(x => x.TestId == "gpu-cena-v1").Score);
        Assert.Equal("", b.Benchmarks.Single(x => x.TestId == "disco-v1").Config);

        var parts = SituationParts.From(b.Inventory);
        Assert.Equal("sem leitura", parts.Cpu);
        Assert.Equal("GTX 1050 Ti", parts.Gpu);
        Assert.Equal("sem leitura", parts.Disk);
        Assert.NotNull(parts.Ram);
        var rows = BundleComparison.Compare(b, b);
        Assert.Contains(rows, r => r.Item == "CS2, FPS médio" && r.LeftNumber == "176");
        Assert.Contains(rows, r => r.Item == "Disco" && r.LeftNote == "unidade?");

        // O nome que vem de dentro do arquivo nunca vira caminho: a cópia fica na pasta dos importados.
        var store = new BundleStore(new AppPaths(Path.Combine(root, "app")));
        Assert.NotNull(store.Import(Path.Combine(root, "absurdo.afsbench")));
        var (arquivo, _) = Assert.Single(store.Imported());
        Assert.Equal(Path.GetFullPath(store.ImportedDir), Path.GetDirectoryName(Path.GetFullPath(arquivo)));
    }

    [Fact]
    public void Guardar_VaiParaOsGuardados_EImportarODeNovoNaoDuplica()
    {
        var store = new BundleStore(new AppPaths(Path.Combine(root, "app")));
        var bundle = ResultBundle.Create("Memória a 2400", T0, Inv(), [Bench("cpu-jogo-v1", 140)], [], [], []);
        var guardado = store.Save(bundle);
        Assert.Equal(Path.GetFullPath(store.SavedDir), Path.GetDirectoryName(Path.GetFullPath(guardado)));
        Assert.Single(store.Saved());
        Assert.Empty(store.Imported());

        // O arquivo levado para outro lugar e importado de volta continua um só.
        var levado = BundleStore.Write(bundle, Path.Combine(root, "pendrive"));
        Assert.NotNull(store.Import(levado));
        Assert.Empty(store.Imported());
        Assert.Single(store.Saved());

        store.Delete(guardado);
        Assert.Empty(store.Saved());
        // Fora das pastas do AfsBench nada é apagado.
        store.Delete(levado);
        Assert.True(File.Exists(levado));
    }
}
