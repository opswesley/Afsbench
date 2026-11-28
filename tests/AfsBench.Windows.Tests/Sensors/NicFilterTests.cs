using System.Diagnostics;
using AfsBench.Core.Sensors;
using AfsBench.Windows.Sensors;
using LibreHardwareMonitor.Hardware;
using Microsoft.Extensions.Time.Testing;

namespace AfsBench.Windows.Tests.Sensors;

// A leitura das placas de rede (WMI) pode falhar ou travar. Ela nunca pode segurar a leitura dos outros sensores,
// e depois de uma falha tenta de novo em 30 s (no boot o servi√ßo do WMI ainda est√° subindo).
public class NicFilterTests
{
    private static readonly Guid Realtek = Guid.Parse("6b1f6f2a-6a0e-4f43-9d0b-1a2b3c4d5e6f");
    private const string Key = "/nic/{6b1f6f2a-6a0e-4f43-9d0b-1a2b3c4d5e6f}";

    private static IReadOnlyList<NicInfo> PcDoLucas() =>
    [
        new(Realtek, "Realtek PCIe GbE Family Controller", true, true, true),
        new(Guid.NewGuid(), "Famatech Radmin VPN Ethernet Adapter", false, false, true),
    ];

    private static async Task Settle(NicFilter f)
    {
        if (f.PendingRead is { } p)
            await Task.WhenAny(p, Task.Delay(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Falha_TentaDeNovoSoDepoisDe30s()
    {
        var time = new FakeTimeProvider();
        var calls = 0;
        var fail = true;
        var f = new NicFilter(() => { calls++; return fail ? throw new InvalidOperationException("WMI subindo") : PcDoLucas(); }, time);

        Assert.Empty(f.Update(Key));
        await Settle(f);
        Assert.Empty(f.Update(Key)); // a falha conta agora
        Assert.Empty(f.Update(Key));
        Assert.Equal(1, calls);

        fail = false;
        time.Advance(TimeSpan.FromSeconds(29));
        f.Update(Key);
        Assert.Equal(1, calls);

        time.Advance(TimeSpan.FromSeconds(1));
        f.Update(Key);
        await Settle(f);
        Assert.Equal(2, calls);
        Assert.Equal("Realtek PCIe GbE", f.Update(Key)[Realtek]);

        // Deu certo: a mesma lista de placas n√£o l√™ o WMI de novo.
        time.Advance(TimeSpan.FromMinutes(5));
        f.Update(Key);
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task Travada_NaoEspera_NaoDisparaOutra_EUsaQuandoVoltar()
    {
        var time = new FakeTimeProvider();
        using var release = new ManualResetEventSlim();
        using var started = new ManualResetEventSlim();
        var calls = 0;
        var f = new NicFilter(() => { Interlocked.Increment(ref calls); started.Set(); release.Wait(TimeSpan.FromSeconds(60)); return PcDoLucas(); }, time);

        // A leitura fica bloqueada atÈ o release: se Update esperasse por ela, o teste travaria aqui (sem relÛgio de parede).
        Assert.Empty(f.Update(Key));
        Assert.Empty(f.Update(Key));
        Assert.NotNull(f.PendingRead);
        // Task.Run sÛ enfileira: com a m·quina carregada a leitura pode demorar a comeÁar. Espera ela comeÁar de verdade.
        Assert.True(started.Wait(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken), "a leitura nunca comeÁou");

        time.Advance(NicFilter.ReadTimeout);
        Assert.Empty(f.Update(Key)); // estourou: conta como falha
        time.Advance(NicFilter.RetryAfter);
        Assert.Empty(f.Update(Key)); // ainda pendente: n√£o dispara outra
        Assert.Equal(1, Volatile.Read(ref calls));

        release.Set();
        var pending = f.PendingRead;
        Assert.NotNull(pending);
        await pending.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);
        Assert.Equal("Realtek PCIe GbE", f.Update(Key)[Realtek]);
        Assert.Equal(1, Volatile.Read(ref calls));
    }

    [Fact]
    public async Task ListaNova_LeDeNovo_ListaVazia_NaoLe()
    {
        var calls = 0;
        var f = new NicFilter(() => { calls++; return PcDoLucas(); }, new FakeTimeProvider());
        Assert.Empty(f.Update(""));
        Assert.Equal(0, calls);
        f.Update(Key);
        await Settle(f);
        Assert.Single(f.Update(Key));
        f.Update(Key + "|/nic/{00000000-0000-0000-0000-000000000001}");
        await Settle(f);
        Assert.Equal(2, calls);
    }

    [Fact]
    public void ReadAll_RedeTravada_OsOutrosSensoresContinuam()
    {
        using var release = new ManualResetEventSlim();
        var f = new NicFilter(() => { release.Wait(TimeSpan.FromSeconds(10)); return PcDoLucas(); }, new FakeTimeProvider());
        var cpu = FakeHardware.Create("/intelcpu/0", "Xeon", HardwareType.Cpu, throwOnUpdate: false, sensorValue: 40f);
        var nic = FakeHardware.Create("/nic/{6b1f6f2a-6a0e-4f43-9d0b-1a2b3c4d5e6f}", "Ethernet", HardwareType.Network, throwOnUpdate: false, sensorValue: 1f);

        var watch = Stopwatch.StartNew();
        var readings = new List<SensorReading>();
        LhmSensorProvider.ReadAll([cpu, nic], f, readings);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), $"esperou {watch.Elapsed}"); // a rede travada seguraria 10 s
        Assert.Equal(40, Assert.Single(readings).Value);
        release.Set();
    }

    [Fact]
    public async Task ReadAll_RedeQueFalha_OsOutrosSensoresContinuam_EARealtekEntraComONomeCurto()
    {
        var fail = true;
        var time = new FakeTimeProvider();
        var f = new NicFilter(() => fail ? throw new InvalidOperationException("WMI") : PcDoLucas(), time);
        var cpu = FakeHardware.Create("/intelcpu/0", "Xeon", HardwareType.Cpu, throwOnUpdate: false, sensorValue: 40f);
        var nic = FakeHardware.Create("/nic/{6b1f6f2a-6a0e-4f43-9d0b-1a2b3c4d5e6f}", "Ethernet", HardwareType.Network, throwOnUpdate: false, sensorValue: 1f);

        var readings = new List<SensorReading>();
        LhmSensorProvider.ReadAll([cpu, nic], f, readings);
        await Settle(f);
        readings.Clear();
        LhmSensorProvider.ReadAll([cpu, nic], f, readings);
        Assert.Equal("CPU", Assert.Single(readings).ComponentType);

        fail = false;
        time.Advance(NicFilter.RetryAfter);
        LhmSensorProvider.ReadAll([cpu, nic], f, readings);
        await Settle(f);
        readings.Clear();
        LhmSensorProvider.ReadAll([cpu, nic], f, readings);
        var rede = Assert.Single(readings, r => r.ComponentType == "Rede");
        Assert.Equal("Realtek PCIe GbE", rede.ComponentName);
    }
}
