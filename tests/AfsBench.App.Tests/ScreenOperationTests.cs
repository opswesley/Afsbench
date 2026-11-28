using AfsBench.App.ViewModels;
using AfsBench.Core.Optimization;
using AfsBench.Core.Settings;
using AfsBench.Core.Testing;
using AfsBench.Windows.Apps;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace AfsBench.App.Tests;

public sealed class ScreenOperationTests
{
    [Fact]
    public async Task Success_RunsWork_AndClearsBusy()
    {
        var busy = new List<bool>();
        string? msg = null;
        var ran = false;
        await ScreenOperation.RunAsync(() => { ran = true; return Task.CompletedTask; }, m => msg = m, "fazer algo", busy.Add);
        Assert.True(ran);
        Assert.Null(msg);
        Assert.Equal([true, false], busy);
    }

    [Fact]
    public async Task Cancellation_ShowsNothing_OrTheStoppedText_AndClearsBusy()
    {
        var busy = new List<bool>();
        var msgs = new List<string>();
        await ScreenOperation.RunAsync(() => throw new OperationCanceledException(), msgs.Add, "fazer algo", busy.Add);
        Assert.Empty(msgs);
        await ScreenOperation.RunAsync(() => throw new TaskCanceledException(), msgs.Add, "fazer algo", busy.Add, stoppedText: "Parado.");
        Assert.Equal(["Parado."], msgs);
        Assert.Equal([true, false, true, false], busy);
    }

    [Theory]
    [InlineData(typeof(NotSupportedException))]
    [InlineData(typeof(NullReferenceException))]
    [InlineData(typeof(InvalidCastException))]
    public async Task UnexpectedException_ShowsMessage_ClearsBusy_AndDoesNotRethrow(Type tipo)
    {
        var busy = new List<bool>();
        string? msg = null;
        await ScreenOperation.RunAsync(async () =>
        {
            await Task.Yield();
            throw (Exception)Activator.CreateInstance(tipo, "deu ruim")!;
        }, m => msg = m, "fazer algo", busy.Add);
        Assert.StartsWith("Não deu para fazer algo: ", msg);
        Assert.True(busy[0]);
        Assert.False(busy[^1]);
    }

    [Fact]
    public async Task SyncThrow_IsAlsoCaught_AndLogged()
    {
        var log = new RecordingLog();
        string? msg = null;
        await ScreenOperation.RunAsync(() => throw new NotSupportedException("não suporta"), m => msg = m, "ligar", log: log);
        Assert.Equal("Não deu para ligar: não suporta", msg);
        Assert.Equal(1, log.Errors);
    }

    [Fact]
    public async Task FailingShowErrorOrLog_NeverEscapes()
    {
        var busy = new List<bool>();
        await ScreenOperation.RunAsync(() => throw new NotSupportedException(), _ => throw new InvalidOperationException(), "x", busy.Add, new ThrowingLog());
        Assert.Equal([true, false], busy);
    }

    private sealed class RecordingLog : ILogger
    {
        public int Errors { get; private set; }
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Error)
                Errors++;
        }
    }

    private sealed class ThrowingLog : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            throw new InvalidOperationException();
    }

    // ---- Telas: um erro de tipo inesperado deixa o botão livre e mostra uma frase ----

    [Fact]
    public async Task TestsScreen_UnexpectedErrorOnStart_FreesButton_AndShowsMessage()
    {
        using var temp = new TempPaths();
        var runner = new TestRunner(new NullCpuRam(), new FakeGpuLoad(), new NoErrors(), new FakeTimeProvider());
        var boom = false;
        var vm = new TestsViewModel(runner, new SettingsStore(temp.Paths), () => boom ? throw new NotSupportedException("placa") : null, a => a());
        boom = true; // a leitura da placa falha só na hora de começar, com um tipo de erro que a tela não previa
        await vm.StartCommand.ExecuteAsync(null);
        Assert.False(vm.IsRunning);
        Assert.True(vm.StartCommand.CanExecute(null));
        Assert.StartsWith("Não deu para fazer o teste: ", vm.StageText);
    }

    [Fact]
    public async Task AppsScreen_UnexpectedErrorInWinget_FreesButtons_AndShowsMessage()
    {
        var backend = new AppsBackend(true, new HashSet<string>(), () => new Dictionary<string, string>(), _ => null,
            _ => throw new NullReferenceException("nulo"), (_, _) => throw new NotSupportedException("busca"),
            (_, _, _) => throw new NotSupportedException("instala"));
        var vm = new AppsViewModel(() => null, backend);
        await vm.FindUpdatesCommand.ExecuteAsync(null);
        Assert.False(vm.IsBusy);
        Assert.StartsWith("Não deu para buscar atualizações: ", vm.Message);
        vm.Search = "spotify";
        await vm.SearchWingetCommand.ExecuteAsync(null);
        Assert.False(vm.IsBusy);
        Assert.StartsWith("Não deu para buscar no winget: ", vm.Message);
        Assert.True(vm.SearchWingetCommand.CanExecute(null));
    }

    [Fact]
    public async Task LibraryScreen_UnexpectedErrorOnRefresh_FreesButton_AndShowsMessage()
    {
        var vm = new LibraryViewModel(() => throw new NotSupportedException("loja"), () => [], _ => null, () => { }, null);
        await vm.RefreshAsync();
        Assert.False(vm.IsBusy);
        Assert.Equal("Não deu para atualizar a biblioteca: loja", vm.Message);
        await vm.RefreshAsync(); // continua dando para tentar de novo
        Assert.False(vm.IsBusy);
    }

    private sealed class BoomApps : IBackgroundApps
    {
        public IReadOnlyList<RunningApp> List() => throw new NullReferenceException("lista");
        public IReadOnlyList<ClosedApp> Close(IEnumerable<RunningApp> apps) => [];
        public void Reopen(ClosedApp app) { }
        public IReadOnlyList<KeptApp> ProtectedOpen() => [];
    }

    private sealed class BoomTweak : ITweak
    {
        public string Id => "boom";
        public string Name => "Boom";
        public string Description => "falha de um tipo que ninguém previu";
        public bool DefaultOn => true;
        public string? Capture() => throw new NotSupportedException("captura");
        public string? Apply() => null;
        public void Restore(string? captured) { }
    }

    [Fact]
    public async Task OptimizationScreen_UnexpectedErrors_FreeButtons_AndShowMessage()
    {
        using var temp = new TempPaths();
        var sessao = new OptimizationSession(new OptimizationJournalStore(temp.Paths), [new BoomTweak()], new BoomApps(), TimeProvider.System);
        var vm = new OptimizationViewModel(sessao);
        // A tela já pede a lista ao ser criada: espera esse primeiro pedido terminar antes de apertar o botão.
        for (var i = 0; vm.IsBusy && i < 500; i++)
            await Task.Delay(10, TestContext.Current.CancellationToken);
        await vm.RefreshAppsCommand.ExecuteAsync(null);
        Assert.False(vm.IsBusy);
        Assert.StartsWith("Não deu para listar os programas abertos: ", vm.Message);
        await vm.TurnOnCommand.ExecuteAsync(null);
        Assert.False(vm.IsBusy);
        Assert.False(string.IsNullOrEmpty(vm.Message));
        Assert.True(vm.ToggleGameModeCommand.CanExecute(null));
    }
}
