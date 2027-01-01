using AfsBench.App.Logging;
using AfsBench.App.Overlay;
using AfsBench.App.ViewModels;
using AfsBench.App.Views;
using AfsBench.Core.Formatting;
using AfsBench.Core.Games;
using AfsBench.Core.Hardware;
using AfsBench.Core.Reports;
using AfsBench.Core.Sensors;
using AfsBench.Core.Settings;
using AfsBench.Core.Storage;
using AfsBench.Core.Testing;
using AfsBench.Windows;
using AfsBench.Windows.Drivers;
using AfsBench.Windows.Games;
using AfsBench.Windows.Inventory;
using AfsBench.Windows.Sensors;
using AfsBench.Windows.Testing;
using AfsBench.Core.Benchmarks;
using AfsBench.Core.Sharing;
using AfsBench.Core.Benchmarks.Engines;
using AfsBench.Windows.Benchmarks;
using AfsBench.Core.Optimization;
using AfsBench.Windows.Optimization;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;

namespace AfsBench.App;

public partial class App
{
    /// <summary>Verificação de leitura velha e ritmo dos sensores.</summary>
    private void SetUpMonitoring()
    {
        // Leitura velha (sem snapshot novo há mais de 3 s ou 2 falhas seguidas): Início e Placa mostram "sem leitura".
        // Guardado num campo: um Timer sem referência é recolhido pelo coletor de lixo e para de disparar.
        staleTimer = new System.Threading.Timer(_ =>
        {
            if (IsSensorStale())
                Post(() => { overview.MarkNoReading(); gpuVm.MarkNoReading(); });
        }, null, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(1));
        configuredInterval = TimeSpan.FromMilliseconds(settings.MonitoringIntervalMs);
    }

    private void StartSensors() => _ = Task.Run(() => StartMonitoring(sensors, settings, log, snapshot =>
    {
        // Primeira leitura: a etapa "sensores" da tela de carregamento termina.
        if (Interlocked.Exchange(ref firstReading, 1) == 0)
            Post(() => shell.LoadingStepDone("sensores"));
        runner.Feed(snapshot);
        benchRunner.Feed(snapshot);
        memoryGuard.Feed(snapshot);
        gameTracker.OnSnapshot(snapshot);
        Post(() =>
        {
            overview.Add(snapshot);
            gpuVm.Add(snapshot);
            tests.Preview(snapshot);
            games.OnSensors(snapshot);
            memory.Preview(snapshot);
        });
    }));

    // Alguma coisa que exige leitura rápida está rodando? (teste, benchmark, partida ou overlay)
    private bool SensorsBusy() => ActivityRunning() || games.OverlayEnabled;

    // Teste, benchmark, medição ou partida em andamento.
    private bool ActivityRunning() =>
        runner.IsRunning || benchRunner.IsRunning || benchmarks?.IsRunning == true
        || memory?.IsChecking == true || memory?.IsMeasuring == true
        || gameTracker?.Live.Game is not null;

    // Janela minimizada e nada rodando: sensores a cada 3 s; volta ao normal ao mostrar a janela ou começar algo.
    private void ApplyPollPolicy()
    {
        if (engine is not { } e || desktop.MainWindow is not { } w)
            return;
        var hidden = w.WindowState == Avalonia.Controls.WindowState.Minimized || !w.IsVisible;
        var target = SensorPollPolicy.Decide(hidden, SensorsBusy(), configuredInterval);
        if (target == e.Interval)
            return;
        e.SetInterval(target);
        log.LogInformation("Sensores: leitura a cada {Secs:0.#} s ({Why})", target.TotalSeconds,
            target == configuredInterval ? "janela visível ou atividade em andamento" : "janela minimizada e nada rodando");
    }

    private System.Threading.Timer? staleTimer;
    private int sensorFailures;
    private int firstReading;

    /// <summary>Sem leitura nova há mais de 3 s, ou 2 falhas seguidas (só depois que o monitor começou).</summary>
    private bool IsSensorStale()
    {
        if (engine is not { Latest: { } last })
            return false;
        // Com a leitura mais lenta (janela minimizada) o limite acompanha, para não marcar "sem leitura" à toa.
        return Volatile.Read(ref sensorFailures) >= 2 || DateTimeOffset.UtcNow - last.At > TimeSpan.FromTicks(Math.Max(TimeSpan.FromSeconds(3).Ticks, engine.Interval.Ticks * 2));
    }

    private void StartMonitoring(SensorsViewModel sensors, AppSettings settings, ILogger log, Action<SensorSnapshot> onSnapshot, int attempt = 1)
    {
        LhmSensorProvider provider;
        try
        {
            provider = new LhmSensorProvider();
        }
        catch (Exception ex)
        {
            // O sensor às vezes não abre logo depois de ligar o PC (driver ainda subindo): tenta de novo em 30 s, até 3 vezes,
            // em vez de ficar sem sensores até reabrir o programa.
            log.LogError(ex, "Não foi possível abrir os sensores (tentativa {Attempt} de 3)", attempt);
            if (attempt < 3)
                // Fora da thread da interface, como a primeira tentativa: abrir os sensores leva segundos.
                _ = Task.Delay(TimeSpan.FromSeconds(30)).ContinueWith(_ =>
                {
                    if (engine is null && !shutDown)
                        StartMonitoring(sensors, settings, log, onSnapshot, attempt + 1);
                }, TaskScheduler.Default);
            return;
        }
        // O programa fechou enquanto os sensores abriam.
        if (shutDown)
        {
            provider.Dispose();
            return;
        }
        try
        {
            sensorProvider = provider;
            if (!LhmSensorProvider.IsPawnIoInstalled())
                log.LogInformation("Driver PawnIO não instalado: sensores de CPU e placa-mãe indisponíveis");
            engine = new MonitoringEngine(provider, loggerFactory!.CreateLogger<MonitoringEngine>(), TimeProvider.System);
            sensors.Attach(engine);
            engine.PollFailed += n => Volatile.Write(ref sensorFailures, n);
            engine.SnapshotReady += _ => Volatile.Write(ref sensorFailures, 0);
            engine.SnapshotReady += onSnapshot;
            engine.Start(TimeSpan.FromMilliseconds(settings.MonitoringIntervalMs));
            log.LogInformation("Abertura: janela em {Window} ms, sensores em {Sensors} ms", windowOpenedMs, Program.MsSinceProcessStart);
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Não foi possível iniciar o monitoramento de sensores");
        }
    }
}
