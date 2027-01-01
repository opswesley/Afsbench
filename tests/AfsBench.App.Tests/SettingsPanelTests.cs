using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AfsBench.App.Controls;
using AfsBench.App.ViewModels;
using AfsBench.Core.Settings;
using AfsBench.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;

namespace AfsBench.App.Tests;

[Collection("Headless")] // mexe em Ambientes.Custom (estático)
public sealed class SettingsPanelTests
{
    private readonly List<(string Ambiente, string Modo)> previews = [];
    private readonly List<AppSettings> saved = [];

    private SettingsPanelViewModel Vm(AppSettings? current = null) =>
        new(current ?? new AppSettings(), (a, m) => previews.Add((a, m)), s => saved.Add(s));

    private const string ZipUrl = "https://github.com/opswesley/Afsbench/releases/download/v0.0.9-beta/AfsBench.zip";
    private static string ReleaseJson => "{\"tag_name\":\"v0.0.9-beta\",\"assets\":[{\"browser_download_url\":\"" + ZipUrl + "\"}]}";

    [Fact]
    public async Task VerificarAtualizacao_DuasVezesSeguidas_ConsultaOGitHubUmaVezSo()
    {
        var chamadas = 0; var agora = new DateTime(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc);
        var vm = new SettingsPanelViewModel(new AppSettings(), (a, m) => { }, s => { })
        {
            GetText = (_, _) => { chamadas++; return Task.FromResult<string?>(ReleaseJson); },
            CurrentVersion = new Version(0, 0, 4, 2),
            UtcNow = () => agora,
        };
        await vm.CheckUpdateCommand.ExecuteAsync(null);
        await vm.CheckUpdateCommand.ExecuteAsync(null);
        Assert.Equal(1, chamadas);
        Assert.True(vm.HasUpdate);                     // o resultado anterior continua na tela
        agora = agora.AddSeconds(31);
        await vm.CheckUpdateCommand.ExecuteAsync(null);
        Assert.Equal(2, chamadas);
    }

    [Fact]
    public async Task BaixarEAtualizar_DepoisDeEntregarOScript_NaoRodaDeNovo()
    {
        var raiz = Path.Combine(Path.GetTempPath(), "afs-trava-" + Guid.NewGuid().ToString("N"));
        var app = Path.Combine(raiz, "app"); Directory.CreateDirectory(app); File.WriteAllText(Path.Combine(app, "AfsBench.exe"), "x");
        var zip = Path.Combine(raiz, "novo.zip");
        using (var z = System.IO.Compression.ZipFile.Open(zip, System.IO.Compression.ZipArchiveMode.Create))
        {
            using var w = new StreamWriter(z.CreateEntry("AfsBench/AfsBench.exe").Open()); w.Write(new string('x', 5000));
        }
        int baixou = 0, aplicou = 0;
        try
        {
            var vm = new SettingsPanelViewModel(new AppSettings(), (a, m) => { }, s => { })
            {
                GetText = (_, _) => Task.FromResult<string?>(ReleaseJson),
                CurrentVersion = new Version(0, 0, 4, 2),
                DownloadFile = (_, dest, _, _) => { baixou++; File.Copy(zip, dest, true); return Task.CompletedTask; },
                ApplyUpdate = _ => { aplicou++; return true; },
                AppFolder = app,
                WorkFolder = () => raiz,
            };
            await vm.CheckUpdateCommand.ExecuteAsync(null);
            Assert.True(vm.CanInstallUpdate);
            await vm.InstallUpdateCommand.ExecuteAsync(null);
            await vm.InstallUpdateCommand.ExecuteAsync(null);   // segundo clique antes de o programa fechar
            Assert.Equal(1, baixou);
            Assert.Equal(1, aplicou);
        }
        finally { try { Directory.Delete(raiz, true); } catch (IOException) { } }
    }

    [Fact]
    public async Task BaixarEAtualizar_SeOScriptNaoAbre_LiberaOBotaoEAvisa_ESoUmaPorVez()
    {
        var raiz = Path.Combine(Path.GetTempPath(), "afs-trava-" + Guid.NewGuid().ToString("N"));
        var app = Path.Combine(raiz, "app"); Directory.CreateDirectory(app); File.WriteAllText(Path.Combine(app, "AfsBench.exe"), "x");
        var zip = Path.Combine(raiz, "novo.zip");
        using (var z = System.IO.Compression.ZipFile.Open(zip, System.IO.Compression.ZipArchiveMode.Create))
        {
            using var w = new StreamWriter(z.CreateEntry("AfsBench/AfsBench.exe").Open()); w.Write(new string('x', 5000));
        }
        var baixou = 0;
        var trava = new AfsBench.Core.Updates.UpdateGate();
        try
        {
            var vm = new SettingsPanelViewModel(new AppSettings(), (a, m) => { }, s => { })
            {
                GetText = (_, _) => Task.FromResult<string?>(ReleaseJson),
                CurrentVersion = new Version(0, 0, 4, 2),
                DownloadFile = (_, dest, _, _) => { baixou++; File.Copy(zip, dest, true); return Task.CompletedTask; },
                ApplyUpdate = _ => false,
                AppFolder = app,
                WorkFolder = () => raiz,
                Gate = trava,
            };
            await vm.CheckUpdateCommand.ExecuteAsync(null);

            Assert.True(trava.TryEnter()); // a automática está baixando
            await vm.InstallUpdateCommand.ExecuteAsync(null);
            Assert.Equal(0, baixou);
            Assert.Contains("em andamento", vm.UpdateText);
            trava.Release();

            await vm.InstallUpdateCommand.ExecuteAsync(null);
            Assert.False(vm.UpdateBusy);
            Assert.Contains("Não consegui iniciar", vm.UpdateText);
            Assert.True(trava.TryEnter());
        }
        finally { try { Directory.Delete(raiz, true); } catch (IOException) { } }
    }

    [Fact]
    public void Choose_AplicaPrevia_SemSalvar()
    {
        var vm = Vm();
        vm.Choose("vidro");
        Assert.Equal(("vidro", "escuro"), previews.Last());
        Assert.Equal("vidro", vm.Ambiente);
        Assert.Empty(saved);
        Assert.True(vm.IsPreview);
    }

    [Fact]
    public void Cancel_VoltaAoDeAntes()
    {
        var vm = Vm(new AppSettings { Ambiente = "cobre", Theme = "escuro" });
        var closed = 0;
        vm.Closed += () => closed++;
        vm.Choose("papel");
        vm.SetMode("claro");
        Assert.Equal(("papel", "claro"), previews.Last());
        vm.CancelCommand.Execute(null);
        Assert.Equal(("cobre", "escuro"), previews.Last());
        Assert.Empty(saved);
        Assert.Equal(1, closed);
    }

    [Fact]
    public void Apply_Salva()
    {
        var vm = Vm();
        var closed = 0;
        vm.Closed += () => closed++;
        vm.Choose("papel");
        vm.SetMode("sistema");
        vm.ApplyCommand.Execute(null);
        var s = Assert.Single(saved);
        Assert.Equal("papel", s.Ambiente);
        Assert.Equal("sistema", s.Theme);
        Assert.Equal(1, closed);
    }

    [Fact]
    public void ErroAoSalvar_SomeQuandoOUsuarioMudaAlgo()
    {
        var vm = new SettingsPanelViewModel(new AppSettings(), (_, _) => { }, _ => throw new IOException("preso"));
        vm.ApplyCommand.Execute(null);
        Assert.Contains("Não foi possível salvar", vm.Note);
        vm.Choose("vidro");
        Assert.DoesNotContain("Não foi possível salvar", vm.Note);
    }

    [Fact]
    public void Esc_SegundoEscRapido_NaoEEngolido()
    {
        var vm = Vm();
        vm.ChangeCaptureKeyCommand.Execute(null);
        Assert.True(vm.OnKey(KeyNames.Escape));
        Assert.True(vm.TakeEscape());
        Thread.Sleep(350);
        Assert.False(vm.TakeEscape()); // passou da janela: o Esc seguinte fecha a gaveta
    }

    [Fact]
    public void Apply_ErroAoSalvar_ContinuaAbertoEAvisa()
    {
        var vm = new SettingsPanelViewModel(new AppSettings(), (_, _) => { }, _ => throw new IOException("preso"));
        var closed = 0;
        vm.Closed += () => closed++;
        vm.ApplyCommand.Execute(null);
        Assert.Equal(0, closed);
        Assert.Contains("Não foi possível salvar", vm.Note);
    }

    [Fact]
    public void ValorInvalido_EIgnorado()
    {
        var vm = Vm();
        vm.Choose("nada");
        vm.SetMode("roxo");
        Assert.Equal("noite", vm.Ambiente);
        Assert.Equal("escuro", vm.Mode);
        Assert.Empty(previews);
    }

    [Fact]
    public void Cartoes_TodosOsAmbientes_MarcaEscolhidoEEmUso()
    {
        var vm = Vm(new AppSettings { Ambiente = "cobre" });
        Assert.Equal(["noite", "cobre", "vidro", "papel", "blocos", "areia", "floresta", "rosaneon", "oceano", "vinhoeouro", "pretopuro", "ultravioleta", "personalizado"], vm.Cards.Select(c => c.Id));
        Assert.True(vm.Cards.Single(c => c.Id == "cobre").IsSelected);
        vm.Choose("blocos");
        Assert.True(vm.Cards.Single(c => c.Id == "blocos").IsSelected);
        Assert.False(vm.Cards.Single(c => c.Id == "cobre").IsSelected);
        Assert.True(vm.Cards.Single(c => c.Id == "cobre").IsInUse);
        Assert.All(vm.Cards, c => Assert.False(string.IsNullOrWhiteSpace(c.Description)));
    }

    [Fact]
    public void Personalizado_EditarCor_AplicaNaHora_SalvaEAplicarERestaurarVoltaAoPadrao()
    {
        var antes = AfsBench.App.Theme.Ambientes.Custom;
        try
        {
            var vm = Vm();
            Assert.False(vm.IsCustom);
            vm.Choose("personalizado");
            Assert.True(vm.IsCustom);
            var n = previews.Count;
            vm.CustomRows.Single(r => r.Key == "A").Hex = "#ff0000";
            Assert.True(previews.Count > n);
            Assert.Equal("#ff0000", AfsBench.App.Theme.Ambientes.Custom.A);
            // Texto ainda incompleto não vale e não estraga a cor.
            vm.CustomRows.Single(r => r.Key == "A").Hex = "#ff00";
            Assert.False(vm.CustomRows.Single(r => r.Key == "A").IsValid);
            Assert.Equal("#ff0000", AfsBench.App.Theme.Ambientes.Custom.A);
            vm.PickSwatchCommand.Execute("#00ff00");
            Assert.Equal("#00ff00", AfsBench.App.Theme.Ambientes.Custom.Bg);
            vm.ApplyCommand.Execute(null);
            Assert.Equal("#00ff00", saved.Single().CustomTheme.Bg);
            Assert.Equal("personalizado", saved.Single().Ambiente);

            vm.ResetCustomCommand.Execute(null);
            Assert.Equal(AfsBench.Core.Settings.CustomTheme.Default, AfsBench.App.Theme.Ambientes.Custom);
            Assert.Equal("#10131a", vm.CustomRows[0].Hex);
            vm.CustomLight = true;
            Assert.True(AfsBench.App.Theme.Ambientes.Custom.Light);
            Assert.Equal(AfsBench.Core.Settings.CustomTheme.DefaultFor(true).Bg, vm.CustomRows[0].Hex);
        }
        finally { AfsBench.App.Theme.Ambientes.Custom = antes; }
    }

    [Fact]
    public void Personalizado_Cancelar_VoltaAsCoresSalvas()
    {
        var antes = AfsBench.App.Theme.Ambientes.Custom;
        try
        {
            var vm = Vm();
            vm.Choose("personalizado");
            vm.CustomRows[0].Hex = "#123456";
            vm.CancelCommand.Execute(null);
            Assert.Equal(AfsBench.Core.Settings.CustomTheme.Default.Bg, AfsBench.App.Theme.Ambientes.Custom.Bg);
            Assert.Empty(saved);
        }
        finally { AfsBench.App.Theme.Ambientes.Custom = antes; }
    }

    [Fact]
    public void Modo_SegueOSegmento()
    {
        var vm = Vm();
        Assert.True(vm.IsDark);
        vm.SetModeCommand.Execute("sistema");
        Assert.True(vm.IsSystem);
        Assert.False(vm.IsDark);
        vm.SetModeCommand.Execute("claro");
        Assert.True(vm.IsLight);
    }

    [Fact]
    public void Abas_TrocaPeloComando()
    {
        var vm = Vm();
        Assert.Equal("aparencia", vm.Tab);
        vm.ShowTabCommand.Execute("teclas");
        Assert.Equal("teclas", vm.Tab);
        Assert.True(vm.IsTeclas);
        vm.ShowTabCommand.Execute("outra");
        Assert.Equal("teclas", vm.Tab);
    }

    [Fact]
    public void Geral_IntervaloEAvisosUsb_VaoNoSalvar()
    {
        var vm = Vm(new AppSettings { MonitoringIntervalMs = 750, DeviceToasts = true });
        // Valor que não está na lista entra nela, para não sumir.
        Assert.Equal(750, vm.Interval.Ms);
        vm.Interval = vm.Intervals.Single(i => i.Ms == 500);
        vm.DeviceToasts = false;
        vm.ApplyCommand.Execute(null);
        Assert.Equal(500, saved[0].MonitoringIntervalMs);
        Assert.False(saved[0].DeviceToasts);
    }

    [Fact]
    public void Teclas_PegaAProxima_RecusaAOutra_EscCancela_SoSalvaNoAplicar()
    {
        var vm = Vm();
        Assert.False(vm.OnKey(0x41)); // sem esperar tecla: não pega nada
        vm.ChangeOverlayKeyCommand.Execute(null);
        Assert.True(vm.IsWaitingKey);
        Assert.NotNull(vm.KeyPrompt);
        Assert.True(vm.OnKey(AppSettings.DefaultCaptureKey)); // Insert já é a de gravar
        Assert.Contains("já está em uso", vm.KeyPrompt);
        Assert.True(vm.OnKey(0x10)); // Shift não serve: continua esperando
        Assert.True(vm.IsWaitingKey);
        Assert.True(vm.OnKey(0x24));
        Assert.Null(vm.KeyPrompt);
        Assert.Equal("Home", vm.OverlayKeyName);
        Assert.Empty(saved);

        vm.ChangeCaptureKeyCommand.Execute(null);
        Assert.True(vm.OnKey(KeyNames.Escape));
        Assert.False(vm.IsWaitingKey);
        Assert.Equal("Insert", vm.CaptureKeyName);
        // O Esc que cancelou a espera não fecha a gaveta.
        Assert.True(vm.TakeEscape());
        Assert.False(vm.TakeEscape());

        vm.ApplyCommand.Execute(null);
        Assert.Equal(0x24, saved[0].OverlayKey);
        Assert.Equal(AppSettings.DefaultCaptureKey, saved[0].CaptureKey);
    }

    [Fact]
    public void Teclas_Zerar_PadraoDeleteEEscolheNovaTecla()
    {
        var vm = Vm();
        Assert.Equal("Delete", vm.ResetStatsKeyName);
        vm.ChangeResetStatsKeyCommand.Execute(null);
        Assert.True(vm.IsWaitingKey);
        Assert.Contains("zerar", vm.KeyPrompt);
        Assert.True(vm.OnKey(AppSettings.DefaultCaptureKey)); // Insert é a de gravar
        Assert.Contains("já está em uso", vm.KeyPrompt);
        Assert.True(vm.OnKey(AppSettings.DefaultOverlayKey)); // Scroll Lock é a do overlay
        Assert.Contains("já está em uso", vm.KeyPrompt);
        Assert.True(vm.OnKey(0x24)); // Home
        Assert.Null(vm.KeyPrompt);
        Assert.Equal("Home", vm.ResetStatsKeyName);
        // A tecla de zerar também bloqueia as outras duas.
        vm.ChangeCaptureKeyCommand.Execute(null);
        Assert.True(vm.OnKey(0x24));
        Assert.Contains("já está em uso", vm.KeyPrompt);
        vm.ApplyCommand.Execute(null);
        Assert.Equal(0x24, saved[0].ResetStatsKey);
    }

    [Fact]
    public void Teclas_ZerarNaoMudou_SalvaOPadrao()
    {
        var vm = Vm();
        vm.ApplyCommand.Execute(null);
        Assert.Equal(AppSettings.DefaultResetStatsKey, saved[0].ResetStatsKey);
    }

    [Fact]
    public void Teclas_EscAntesDaTeclaCrua_CancelaAEsperaEFicaAberto()
    {
        var vm = Vm();
        vm.ChangeCaptureKeyCommand.Execute(null);
        Assert.True(vm.TakeEscape());
        Assert.False(vm.IsWaitingKey);
        // O mesmo Esc chegando depois pela escuta do teclado não faz nada.
        Assert.False(vm.OnKey(KeyNames.Escape));
    }

    [Fact]
    public void Avisos_RemoverProtegido_SoNoAplicar()
    {
        var vm = Vm(new AppSettings { ProtectedComponentIds = ["PCI\\GPU1", "PCI\\GPU2"] });
        vm.ComponentName = id => id == "PCI\\GPU1" ? "RTX 4070" : null;
        Assert.Equal(["RTX 4070", "PCI\\GPU2"], vm.Protected.Select(p => p.Name));
        vm.RemoveProtectedCommand.Execute(vm.Protected[0]);
        Assert.Equal(["PCI\\GPU2"], vm.Protected.Select(p => p.Id));
        Assert.True(vm.HasProtected);
        vm.ApplyCommand.Execute(null);
        Assert.Equal(["PCI\\GPU2"], saved[0].ProtectedComponentIds);
    }
}

public sealed class ShellSettingsTests : IDisposable
{
    private readonly TempPaths temp = new();
    public void Dispose() => temp.Dispose();

    private ShellViewModel Shell(Func<SettingsPanelViewModel>? make = null, Func<TimeSpan, CancellationToken, Task>? delay = null) =>
        new(() => true, new HardwareViewModel(new FakeCollector(), new InventoryStore(temp.Paths), NullLogger<HardwareViewModel>.Instance),
            new SensorsViewModel(a => a()))
        {
            MakeSettings = make,
            ReportDelay = delay ?? ((_, _) => new TaskCompletionSource().Task),
        };

    [Fact]
    public void Dismissed_ContaComoCancelar()
    {
        var previews = new List<(string, string)>();
        var saved = 0;
        var shell = Shell(() => new SettingsPanelViewModel(new AppSettings { Ambiente = "cobre" }, (a, m) => previews.Add((a, m)), _ => saved++));
        shell.OpenSettingsCommand.Execute(null);
        var panel = Assert.IsType<SettingsPanelViewModel>(shell.Settings);
        panel.Choose("papel");
        // Fechar a gaveta por fora (clique fora, X ou Esc) desliga IsSettingsOpen pela ligação.
        shell.IsSettingsOpen = false;
        Assert.Equal(("cobre", "escuro"), previews.Last());
        Assert.Equal(0, saved);
        Assert.Null(shell.Settings);
    }

    [Fact]
    public void Aplicar_FechaAGaveta_SemVoltarAPrevia()
    {
        var previews = new List<(string, string)>();
        var shell = Shell(() => new SettingsPanelViewModel(new AppSettings(), (a, m) => previews.Add((a, m)), _ => { }));
        shell.OpenSettingsCommand.Execute(null);
        shell.Settings!.Choose("vidro");
        shell.Settings.ApplyCommand.Execute(null);
        Assert.False(shell.IsSettingsOpen);
        Assert.Equal(("vidro", "escuro"), previews.Last());
        Assert.Single(previews);
    }

    [Fact]
    public void Teclas_ComAGavetaEsperando_AShellPegaATecla()
    {
        var shell = Shell(() => new SettingsPanelViewModel(new AppSettings(), (_, _) => { }, _ => { }));
        Assert.False(shell.TakeKey(0x24)); // gaveta fechada: a tecla segue para a tela de jogos
        shell.OpenSettingsCommand.Execute(null);
        Assert.False(shell.TakeKey(0x24));
        shell.Settings!.ChangeCaptureKeyCommand.Execute(null);
        Assert.True(shell.TakeKey(0x24));
        Assert.Equal("Home", shell.Settings.CaptureKeyName);
    }

    [Fact]
    public async Task AvisoDoRelatorio_SomeDepoisDeUmTempo_ESoDaUltimaMensagem()
    {
        var waits = new List<TaskCompletionSource>();
        var tokens = new List<CancellationToken>();
        var shell = Shell(delay: (time, ct) =>
        {
            Assert.Equal(TimeSpan.FromSeconds(6), time);
            var tcs = new TaskCompletionSource();
            waits.Add(tcs);
            tokens.Add(ct);
            return tcs.Task;
        });
        var hold = new TaskCompletionSource<string>();
        var shellReport = new ShellViewModel(() => true, shell.Hardware, shell.Sensors)
        {
            MakeReport = () => hold.Task.Result,
            ReportDelay = shell.ReportDelay,
        };
        var running = shellReport.ReportCommand.ExecuteAsync(null);
        // "Gerando..." fica até acabar: não marca tempo.
        Assert.Empty(waits);
        hold.SetResult("r.html");
        await running;
        Assert.StartsWith("Relatório salvo", shellReport.ReportText);
        Assert.Single(waits);

        // Mensagem nova antes do tempo: o tempo da antiga é cancelado.
        await shellReport.ReportCommand.ExecuteAsync(null);
        Assert.Equal(2, waits.Count);
        Assert.True(tokens[0].IsCancellationRequested);
        waits[0].SetResult();
        Assert.NotNull(shellReport.ReportText);
        waits[1].SetResult();
        Assert.Null(shellReport.ReportText);
    }
}

[Collection("Headless")]
public class DrawerTests
{
    private static (Window Janela, Drawer Gaveta, List<DrawerDismissReason> Motivos) Montar()
    {
        var motivos = new List<DrawerDismissReason>();
        var gaveta = new Drawer { Title = "Configurações", Content = new TextBlock { Text = "conteúdo" }, IsOpen = true };
        gaveta.Dismissed += (_, e) => motivos.Add(e.Reason);
        var janela = new Window { Content = gaveta, Width = 1200, Height = 800 };
        janela.Show();
        Dispatcher.UIThread.RunJobs();
        // O foco do teclado é um só para o processo: sem isto o Esc pode ir para uma janela de outro teste.
        janela.Activate();
        Achar<Button>(gaveta, "PART_Close").Focus();
        Dispatcher.UIThread.RunJobs();
        return (janela, gaveta, motivos);
    }

    private static T Achar<T>(Drawer d, string nome) where T : Control =>
        d.GetVisualDescendants().OfType<T>().First(c => c.Name == nome);

    // Um único Dispatch para todos os cenários (a sessão headless é a mesma do TileTests).
    private static void Cenarios()
    {
        // Abre pela direita, com 580 de largura.
        var (janela, gaveta, motivos) = Montar();
        var painel = Achar<Border>(gaveta, "PART_Panel");
        Assert.Equal(580, painel.Bounds.Width);
        Assert.True(painel.Bounds.Right > 1150);
        Assert.True(Achar<Border>(gaveta, "PART_Veil").IsVisible);

        // Esc fecha.
        janela.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal([DrawerDismissReason.Escape], motivos);
        Assert.False(gaveta.IsOpen);
        Assert.False(gaveta.IsVisible);
        janela.Close();

        // X fecha.
        (janela, gaveta, motivos) = Montar();
        Achar<Button>(gaveta, "PART_Close").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal([DrawerDismissReason.Close], motivos);
        Assert.False(gaveta.IsOpen);
        janela.Close();

        // Clique no véu (fora da gaveta) fecha; quem ouve pode segurar aberta.
        (janela, gaveta, motivos) = Montar();
        gaveta.Dismissed += (_, e) => e.Cancel = true;
        janela.MouseDown(new Avalonia.Point(100, 400), MouseButton.Left);
        janela.MouseUp(new Avalonia.Point(100, 400), MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal([DrawerDismissReason.Outside], motivos);
        Assert.True(gaveta.IsOpen);

        // Clique dentro da gaveta não fecha.
        janela.MouseDown(new Avalonia.Point(900, 400), MouseButton.Left);
        janela.MouseUp(new Avalonia.Point(900, 400), MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Assert.Single(motivos);
        janela.Close();
    }

    [Fact]
    public Task Gaveta_FechaPorFora_PeloX_EPeloEsc() => TileTests.Sessao.Dispatch(Cenarios, TestContext.Current.CancellationToken);
}
