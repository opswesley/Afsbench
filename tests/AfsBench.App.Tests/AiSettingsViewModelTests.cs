using AfsBench.App.ViewModels;
using AfsBench.Core.Ai;
using AfsBench.Core.Settings;

namespace AfsBench.App.Tests;

public class AiSettingsViewModelTests
{
    private sealed class Prot : IKeyProtector
    {
        public string Protect(string plain) => "dpapi:" + new string(plain.Reverse().ToArray());
        public string? Unprotect(string stored) => stored.StartsWith("dpapi:") ? new string(stored[6..].Reverse().ToArray()) : null;
    }

    private sealed class Http(int status, string body) : IAiHttp
    {
        public int Calls;
        public Task<AiHttpReply> PostJsonAsync(string url, string json, IReadOnlyDictionary<string, string> headers, CancellationToken ct = default)
        {
            Calls++;
            return Task.FromResult(new AiHttpReply(status, body));
        }
    }

    private static (AiSettingsViewModel Vm, Func<AppSettings> Current, Http Http) Make(AppSettings? start = null)
    {
        var settings = start ?? new AppSettings();
        var http = new Http(200, """{"candidates":[{"content":{"parts":[{"text":"ok"}]}}]}""");
        var prot = new Prot();
        var svc = new AiService(new AiClient(http), () => settings, prot);
        var vm = new AiSettingsViewModel(() => settings, s => settings = s, prot, svc, _ => { });
        return (vm, () => settings, http);
    }

    [Fact]
    public void VemDesligada()
    {
        var (vm, _, _) = Make();
        Assert.False(vm.Enabled);
        Assert.Equal("gemini", vm.SelectedProvider.Id);
    }

    [Fact]
    public void Ligar_ETrocarProvedor_Grava_ETrocaOModeloPeloPadrao()
    {
        var (vm, cur, _) = Make();
        vm.Enabled = true;
        vm.Model = "meu-modelo";
        vm.SelectedProvider = AiProviders.Find("groq");
        Assert.True(cur().Ai.Enabled);
        Assert.Equal("groq", cur().Ai.ProviderId);
        Assert.Equal("", cur().Ai.Model);
    }

    [Fact]
    public void SalvarChave_GravaProtegida_ELimpaACaixa()
    {
        var (vm, cur, _) = Make();
        vm.KeyText = "  CHAVE-123 ";
        vm.SaveKeyCommand.Execute(null);
        Assert.Equal("", vm.KeyText);
        Assert.True(vm.HasSavedKey);
        Assert.DoesNotContain("CHAVE-123", cur().Ai.ProtectedKey);
        Assert.True(cur().Ai.ProtectedKey.Length > 0);
        vm.RemoveKeyCommand.Execute(null);
        Assert.Equal("", cur().Ai.ProtectedKey);
    }

    [Fact]
    public async Task Testar_SemChave_NaoChamaARede_ECom_Chave_Funciona()
    {
        var (vm, _, http) = Make();
        await vm.TestCommand.ExecuteAsync(null);
        Assert.Equal(0, http.Calls);
        Assert.Contains("chave", vm.Status, StringComparison.OrdinalIgnoreCase);
        vm.KeyText = "K";
        await vm.TestCommand.ExecuteAsync(null);
        Assert.Equal(1, http.Calls);
        Assert.StartsWith("Funcionando", vm.Status);
    }

    [Fact]
    public async Task TrocarModelo_OuApagarAChave_ZeraOTesteDeConexao()
    {
        var (vm, _, _) = Make();
        vm.KeyText = "K";
        await vm.TestCommand.ExecuteAsync(null);
        Assert.True(vm.TestedOk);
        vm.Model = "outro";
        Assert.False(vm.TestedOk);
        await vm.TestCommand.ExecuteAsync(null);
        vm.RemoveKeyCommand.Execute(null);
        Assert.False(vm.TestedOk);
    }

    [Fact]
    public async Task ComChaveSalva_VerificaSozinho_UmaVezPorExecucao()
    {
        var salvo = new AppSettings { Ai = new AiSettings(true, "gemini", "", new Prot().Protect("K")) };
        var memo = new AiConnectionMemo();
        var (vm, _, http) = Make(salvo);
        await vm.StartAutoCheckAsync(memo);
        Assert.True(vm.TestedOk);
        Assert.Equal("Conectado", vm.ConnectionText);
        Assert.Equal(1, http.Calls);

        // Abrir os Ajustes de novo não gasta outra chamada.
        var (outro, _, http2) = Make(salvo);
        await outro.StartAutoCheckAsync(memo);
        Assert.True(outro.TestedOk);
        Assert.Equal(0, http2.Calls);
    }

    [Fact]
    public async Task SemChave_OuDesligada_NaoVerificaNada()
    {
        var (semChave, _, h1) = Make(new AppSettings { Ai = new AiSettings(true, "gemini", "", "") });
        await semChave.StartAutoCheckAsync(new AiConnectionMemo());
        var (desligada, _, h2) = Make(new AppSettings { Ai = new AiSettings(false, "gemini", "", new Prot().Protect("K")) });
        await desligada.StartAutoCheckAsync(new AiConnectionMemo());
        Assert.Equal(0, h1.Calls + h2.Calls);
        Assert.False(desligada.TestedOk);
    }

    [Fact]
    public void ErroAoGravar_ViraAviso()
    {
        var prot = new Prot();
        var settings = new AppSettings();
        var svc = new AiService(new AiClient(new Http(200, "")), () => settings, prot);
        var vm = new AiSettingsViewModel(() => settings, _ => throw new IOException(), prot, svc, _ => { });
        vm.KeyText = "K";
        vm.SaveKeyCommand.Execute(null);
        Assert.False(vm.HasSavedKey);
        Assert.Equal("K", vm.KeyText);
        Assert.Contains("salvar", vm.Status);
    }

    [Fact]
    public void ChaveDoSteamGridDb_AntigaEmTextoPuro_NaoSePerde()
    {
        using var temp = new TempPaths();
        var store = new SettingsStore(temp.Paths);
        var prot = new Prot();
        store.Save(new AppSettings { SteamGridDbKey = "abc123" });

        Assert.Equal("abc123", SteamGridKey.Migrate(store, prot));
        Assert.StartsWith("dpapi:", store.Load().SteamGridDbKey);
        Assert.Equal("abc123", SteamGridKey.Read(store, prot));

        SteamGridKey.Write(store, prot, "");
        Assert.Equal("", SteamGridKey.Read(store, prot));
    }

    [Fact]
    public void TodaAcaoQueMudaOPc_TemTextoDeConfirmacao() =>
        Assert.All(AiActions.All.Where(a => a.ChangesPc), a => Assert.True(a.NeedsConfirm && !string.IsNullOrWhiteSpace(a.Confirm), a.Id));
}
