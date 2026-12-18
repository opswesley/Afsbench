using AfsBench.App.ViewModels;
using AfsBench.Core.Ai;
using AfsBench.Core.Settings;

namespace AfsBench.App.Tests;

public class AssistantViewModelTests
{
    private sealed class NoProt : IKeyProtector
    {
        public string Protect(string plain) => plain;
        public string? Unprotect(string stored) => stored;
    }

    private sealed class Http(string content) : IAiHttp
    {
        public Task<AiHttpReply> PostJsonAsync(string url, string json, IReadOnlyDictionary<string, string> headers, CancellationToken ct = default) =>
            Task.FromResult(new AiHttpReply(200, "{\"choices\":[{\"message\":{\"content\":" + System.Text.Json.JsonSerializer.Serialize(content) + "}}]}"));
    }

    private static (AssistantViewModel Vm, List<string> Ran) Make(string reply, bool enabled = true)
    {
        var s = new AppSettings { Ai = new AiSettings(enabled, "ollama") };
        var ran = new List<string>();
        var vm = new AssistantViewModel(new AiService(new AiClient(new Http(reply)), () => s, new NoProt()), () => "ctx", a => { ran.Add(a.Id); return null; });
        vm.Refresh();
        return (vm, ran);
    }

    [Fact]
    public async Task Envia_MostraResposta_EVirabotaoDeAcao()
    {
        var (vm, ran) = Make("Veja os sensores. [[acao:abrir_sensores]]");
        vm.Input = "por que esquenta?";
        await vm.SendCommand.ExecuteAsync(null);
        Assert.Equal("", vm.Input);
        Assert.Equal(3, vm.Messages.Count);
        var answer = vm.Messages[^1];
        Assert.Equal("Veja os sensores.", answer.Text);
        Assert.Single(answer.Actions);
        answer.Actions[0].RunCommand.Execute(null);
        Assert.Equal(["abrir_sensores"], ran);
    }

    [Fact]
    public async Task AcaoQueMudaAlgo_PedeConfirmacao_ESoFazDepoisDoSim()
    {
        var (vm, ran) = Make("Posso ligar. [[acao:ligar_overlay]]");
        vm.Input = "liga o overlay";
        await vm.SendCommand.ExecuteAsync(null);
        vm.Messages[^1].Actions[0].RunCommand.Execute(null);
        Assert.Empty(ran); // clicar na sugestão só mostra o cartão
        var card = vm.Messages[^1];
        Assert.Contains("Posso fazer?", card.Text);
        Assert.Equal(["Sim, fazer", "Não"], card.Actions.Select(a => a.Label));
        card.Actions[0].RunCommand.Execute(null);
        Assert.Equal(["ligar_overlay"], ran);
        Assert.All(card.Actions, a => Assert.False(a.Enabled)); // não dá para confirmar duas vezes
    }

    [Fact]
    public async Task AcaoQueMexeNoPc_TemSegundaConfirmacao_ComAvisoDeProblema()
    {
        var (vm, ran) = Make("[[acao:iniciar_teste]]");
        vm.Input = "roda um teste";
        await vm.SendCommand.ExecuteAsync(null);
        vm.Messages[^1].Actions[0].RunCommand.Execute(null);   // cartão 1
        vm.Messages[^1].Actions[0].RunCommand.Execute(null);   // Sim
        Assert.Empty(ran);                                      // ainda não fez
        var second = vm.Messages[^1];
        Assert.Contains("Tem certeza mesmo?", second.Text);
        Assert.Contains("pode dar problema", second.Text);
        second.Actions[0].RunCommand.Execute(null);
        Assert.Equal(["iniciar_teste"], ran);
    }

    [Fact]
    public async Task AcaoQueMudaAlgo_Nao_NaoFazNada()
    {
        var (vm, ran) = Make("[[acao:iniciar_teste]]");
        vm.Input = "roda um teste";
        await vm.SendCommand.ExecuteAsync(null);
        vm.Messages[^1].Actions[0].RunCommand.Execute(null);
        vm.Messages[^1].Actions[1].RunCommand.Execute(null);
        Assert.Empty(ran);
        Assert.Contains("não mudei nada", vm.Messages[^1].Text);
    }

    [Fact]
    public async Task AcaoSemMudanca_RodaNaHora()
    {
        var (vm, ran) = Make("[[acao:abrir_sensores]]");
        vm.Input = "mostra";
        await vm.SendCommand.ExecuteAsync(null);
        vm.Messages[^1].Actions[0].RunCommand.Execute(null);
        Assert.Equal(["abrir_sensores"], ran);
    }

    [Fact]
    public async Task Diagnostico_FazAPerguntaPronta_ESemBalaoDigitandoNoFim()
    {
        var (vm, ran) = Make("Tudo certo. [[acao:diagnostico]]");
        vm.Input = "como está meu pc?";
        await vm.SendCommand.ExecuteAsync(null);
        vm.Messages[^1].Actions[0].RunCommand.Execute(null);
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.Empty(ran);
        Assert.Contains(vm.Messages, m => m.FromUser && m.Text == AssistantViewModel.DiagnosisQuestion);
        Assert.DoesNotContain(vm.Messages, m => m.Text == "Digitando...");
    }

    [Fact]
    public void Desligada_NaoEnvia()
    {
        var (vm, _) = Make("x", enabled: false);
        vm.Input = "oi";
        Assert.False(vm.SendCommand.CanExecute(null));
        Assert.True(vm.Disabled);
    }

    [Fact]
    public void ChaveSalva_MostraMascaraFixa_ETrocaChaveReabreACaixa()
    {
        var s = new AppSettings { Ai = new AiSettings(true, "gemini", "", "dpapi:x") };
        var prot = new NoProt();
        var vm = new AiSettingsViewModel(() => s, n => s = n, prot, new AiService(new AiClient(new Http("")), () => s, prot), _ => { });
        Assert.True(vm.ShowKeyMask);
        Assert.False(vm.ShowKeyBox);
        vm.ChangeKeyCommand.Execute(null);
        Assert.True(vm.ShowKeyBox);
        Assert.False(vm.ShowKeyMask);
        Assert.Equal(24, AiSettingsViewModel.KeyMask.Length);
    }
}

public sealed class AssistantBubbleTests : IDisposable
{
    private readonly TempPaths temp = new();
    public void Dispose() => temp.Dispose();

    private sealed class NoProt : IKeyProtector
    {
        public string Protect(string plain) => plain;
        public string? Unprotect(string stored) => stored;
    }

    private sealed class Http : IAiHttp
    {
        public Task<AiHttpReply> PostJsonAsync(string url, string json, IReadOnlyDictionary<string, string> headers, CancellationToken ct = default) =>
            Task.FromResult(new AiHttpReply(200, "{}"));
    }

    [Fact]
    public void Balao_SoApareceComIaLigada_ELembraOndeFoiSolto()
    {
        var s = new AppSettings { Ai = new AiSettings(false, "ollama") };
        var vm = new AssistantViewModel(new AiService(new AiClient(new Http()), () => s, new NoProt()), () => "", _ => null);
        var saved = new List<(double, double)>();
        var shell = new ShellViewModel(() => true, new HardwareViewModel(new FakeCollector(), new AfsBench.Core.Storage.InventoryStore(temp.Paths), Microsoft.Extensions.Logging.Abstractions.NullLogger<HardwareViewModel>.Instance), new SensorsViewModel(a => a()), assistant: vm)
        { SaveBubblePosition = (x, y) => saved.Add((x, y)) };
        Assert.False(shell.ShowBubble);
        s = new AppSettings { Ai = new AiSettings(true, "ollama") };
        vm.Refresh();
        Assert.True(shell.ShowBubble);
        Assert.False(shell.BubbleOpen);
        shell.ToggleBubbleCommand.Execute(null);
        Assert.True(shell.BubbleOpen);
        shell.ToggleBubbleCommand.Execute(null);
        Assert.False(shell.BubbleOpen);
        shell.BubbleDropped(0.25, 0.5);
        Assert.Equal([(0.25, 0.5)], saved);
        Assert.Equal(0.25, shell.BubbleX);
    }

    private sealed class FakeInstaller(bool available, AfsBench.Core.Programs.ProgramInstallResult result) : AfsBench.Core.Programs.IProgramInstaller
    {
        public List<string> Installed { get; } = [];
        public bool IsAvailable() => available;
        public Task<AfsBench.Core.Programs.ProgramInstallResult> InstallAsync(string wingetId, CancellationToken ct)
        {
            Installed.Add(wingetId);
            return Task.FromResult(result);
        }
    }

    private ShellViewModel ShellWith(AssistantViewModel vm, AfsBench.Core.Programs.IProgramInstaller installer) =>
        new(() => true, new HardwareViewModel(new FakeCollector(), new AfsBench.Core.Storage.InventoryStore(temp.Paths), Microsoft.Extensions.Logging.Abstractions.NullLogger<HardwareViewModel>.Instance), new SensorsViewModel(a => a()), assistant: vm)
        { ProgramInstaller = installer };

    [Fact]
    public async Task Instalar_Chrome_UsaOIdOficialDaLista_EAvisaNoChatQuandoTermina()
    {
        var s = new AppSettings { Ai = new AiSettings(true, "ollama") };
        var vm = new AssistantViewModel(new AiService(new AiClient(new Http()), () => s, new NoProt()), () => "", _ => null);
        var fake = new FakeInstaller(true, AfsBench.Core.Programs.ProgramInstallResult.Installed);
        var shell = ShellWith(vm, fake);
        var msg = shell.RunAiAction(AiActions.Find("instalar_chrome")!);
        Assert.Contains("Google Chrome", msg);
        await Task.Delay(200, TestContext.Current.CancellationToken);
        Assert.Equal(["Google.Chrome"], fake.Installed);
        Assert.Contains(vm.Messages, m => m.Text.Contains("foi instalado"));
    }

    [Fact]
    public void Instalar_SemWinget_ExplicaEnaoTentaInstalar()
    {
        var s = new AppSettings { Ai = new AiSettings(true, "ollama") };
        var vm = new AssistantViewModel(new AiService(new AiClient(new Http()), () => s, new NoProt()), () => "", _ => null);
        var fake = new FakeInstaller(false, AfsBench.Core.Programs.ProgramInstallResult.Installed);
        var msg = ShellWith(vm, fake).RunAiAction(AiActions.Find("instalar_vlc")!);
        Assert.Contains("winget", msg);
        Assert.Empty(fake.Installed);
    }

    [Theory]
    [InlineData(double.NaN, 1.0)]
    [InlineData(-3.0, 0.0)]
    [InlineData(7.0, 1.0)]
    [InlineData(0.4, 0.4)]
    public void PosicaoDoBalao_SempreDentroDaJanela(double entrada, double esperado) =>
        Assert.Equal(esperado, new AppSettings { AiBubbleX = entrada }.Normalize().AiBubbleX);
}
