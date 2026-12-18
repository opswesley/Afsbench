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
    public void Desligada_NaoEnvia()
    {
        var (vm, _) = Make("x", enabled: false);
        vm.Input = "oi";
        Assert.False(vm.SendCommand.CanExecute(null));
        Assert.True(vm.Disabled);
    }

    [Fact]
    public async Task NovaConversa_LimpaEFicaSoABoasVindas()
    {
        var (vm, _) = Make("ok");
        vm.Input = "oi";
        await vm.SendCommand.ExecuteAsync(null);
        vm.NewChatCommand.Execute(null);
        Assert.Single(vm.Messages);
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
    public void Balao_SoApareceComIaLigada_EAndaDeCanto_Gravando()
    {
        var s = new AppSettings { Ai = new AiSettings(false, "ollama") };
        var vm = new AssistantViewModel(new AiService(new AiClient(new Http()), () => s, new NoProt()), () => "", _ => null);
        var saved = new List<int>();
        var shell = new ShellViewModel(() => true, new HardwareViewModel(new FakeCollector(), new AfsBench.Core.Hardware.InventoryStore(temp.Paths), Microsoft.Extensions.Logging.Abstractions.NullLogger<HardwareViewModel>.Instance), new SensorsViewModel(a => a()), assistant: vm) { SaveBubbleCorner = saved.Add };
        Assert.False(shell.ShowBubble);
        s = new AppSettings { Ai = new AiSettings(true, "ollama") };
        vm.Refresh();
        Assert.True(shell.ShowBubble);
        Assert.Equal(2, shell.BubbleCorner);
        vm.MoveCommand.Execute(null);
        vm.MoveCommand.Execute(null);
        Assert.Equal(0, shell.BubbleCorner);
        Assert.Equal([3, 0], saved);
        Assert.Equal(Avalonia.Layout.VerticalAlignment.Top, shell.BubbleV);
    }
}
