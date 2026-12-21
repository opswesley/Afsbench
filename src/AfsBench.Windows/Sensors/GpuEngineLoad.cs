using System.Globalization;
using System.Management;

namespace AfsBench.Windows.Sensors;

/// <summary>
/// Uso da placa de vídeo pelos contadores do próprio Windows (os mesmos do Gerenciador de Tarefas). Serve para as placas que o
/// LibreHardwareMonitor não lê, principalmente a integrada do processador (Intel HD, UHD, Iris). A leitura roda em segundo plano:
/// pedir o valor nunca espera o WMI, e a primeira resposta só vem alguns segundos depois de ligar.
/// </summary>
public sealed class GpuEngineLoad
{
    private static readonly TimeSpan MinGap = TimeSpan.FromSeconds(2);
    private readonly object gate = new();
    private readonly Func<IReadOnlyList<(string Name, double Utilization)>> read;
    private readonly TimeProvider time;
    private DateTimeOffset lastStart = DateTimeOffset.MinValue;
    private bool running;
    private double? latest;

    public GpuEngineLoad(Func<IReadOnlyList<(string Name, double Utilization)>>? read = null, TimeProvider? time = null)
    {
        this.read = read ?? ReadWmi;
        this.time = time ?? TimeProvider.System;
    }

    /// <summary>Último valor conhecido (0 a 100) ou null. Dispara uma nova leitura em segundo plano se já passou o intervalo.</summary>
    public double? Latest()
    {
        lock (gate)
        {
            if (!running && time.GetUtcNow() - lastStart >= MinGap)
            {
                running = true;
                lastStart = time.GetUtcNow();
                _ = Task.Run(Refresh);
            }
            return latest;
        }
    }

    private void Refresh()
    {
        double? value = null;
        try { value = Compute(read()); }
        catch (Exception ex) when (ex is ManagementException or System.Runtime.InteropServices.COMException or InvalidOperationException or UnauthorizedAccessException) { }
        lock (gate)
        {
            latest = value ?? latest;
            running = false;
        }
    }

    /// <summary>
    /// Cada instância se chama "pid_1234_luid_0x..._0x..._phys_0_eng_0_engtype_3D". Soma os processos de cada tipo de motor
    /// (3D, Copy, VideoDecode...) de cada placa e fica com o motor mais ocupado da placa mais ocupada, como o Gerenciador de Tarefas.
    /// </summary>
    public static double? Compute(IEnumerable<(string Name, double Utilization)> instances)
    {
        var perEngine = new Dictionary<(string Luid, string Type), double>();
        foreach (var (name, util) in instances)
        {
            var luidAt = name.IndexOf("luid_", StringComparison.Ordinal);
            var typeAt = name.IndexOf("engtype_", StringComparison.Ordinal);
            if (luidAt < 0 || typeAt < 0 || !double.IsFinite(util))
                continue;
            var luidEnd = name.IndexOf("_phys_", luidAt, StringComparison.Ordinal);
            var luid = luidEnd > luidAt ? name[luidAt..luidEnd] : name[luidAt..];
            var type = name[(typeAt + "engtype_".Length)..];
            perEngine[(luid, type)] = perEngine.GetValueOrDefault((luid, type)) + util;
        }
        return perEngine.Count == 0 ? null : Math.Clamp(perEngine.Values.Max(), 0, 100);
    }

    private static IReadOnlyList<(string Name, double Utilization)> ReadWmi()
    {
        var list = new List<(string, double)>();
        using var searcher = new ManagementObjectSearcher(@"root\CIMV2",
            "SELECT Name, UtilizationPercentage FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine");
        foreach (ManagementBaseObject o in searcher.Get())
        {
            using (o)
            {
                if (o["Name"] is string n && o["UtilizationPercentage"] is { } u
                    && double.TryParse(Convert.ToString(u, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
                    list.Add((n, v));
            }
        }
        return list;
    }
}
