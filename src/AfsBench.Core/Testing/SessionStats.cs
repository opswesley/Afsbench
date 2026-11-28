using AfsBench.Core.Sensors;

namespace AfsBench.Core.Testing;

public enum Metric { CpuTemp, GpuTemp, GpuHotSpot, CpuLoad, GpuLoad, CpuClock, GpuClock, CpuPower, GpuPower, RamLoad, VramUsedMb }

/// <summary>Mínimo, média e máximo de uma grandeza. Leituras ausentes não entram (nunca viram zero).</summary>
public sealed class MetricStats
{
    private double sum;

    public int Count { get; private set; }
    public double? Min { get; private set; }
    public double? Max { get; private set; }
    public double? Average => Count == 0 ? null : sum / Count;

    public void Add(double? value)
    {
        if (value is not { } v || !double.IsFinite(v))
            return;
        Count++;
        sum += v;
        Min = Min is null ? v : Math.Min(Min.Value, v);
        Max = Max is null ? v : Math.Max(Max.Value, v);
    }
}

/// <summary>Estatísticas de uma sessão de teste: sensores a cada leitura e FPS do teste de GPU.</summary>
public sealed class SessionStats
{
    private static readonly (Metric Metric, Func<SensorSnapshot, double?> Pick)[] Pickers =
    [
        (Metric.CpuTemp, SensorPicker.CpuTemp), (Metric.GpuTemp, SensorPicker.GpuTemp), (Metric.GpuHotSpot, SensorPicker.GpuHotSpot),
        (Metric.CpuLoad, SensorPicker.CpuLoad), (Metric.GpuLoad, SensorPicker.GpuLoad),
        (Metric.CpuClock, SensorPicker.CpuClock), (Metric.GpuClock, SensorPicker.GpuClock),
        (Metric.CpuPower, SensorPicker.CpuPower), (Metric.GpuPower, SensorPicker.GpuPower),
        (Metric.RamLoad, SensorPicker.RamLoad), (Metric.VramUsedMb, SensorPicker.VramUsedMb),
    ];

    private readonly Dictionary<Metric, MetricStats> metrics = Enum.GetValues<Metric>().ToDictionary(m => m, _ => new MetricStats());
    // Tempos de quadro guardados em faixas de 0,05 ms (até 1 s; acima disso, tudo na última faixa), com a soma de cada
    // faixa: memória fixa (~320 KB) mesmo num teste de horas, que antes guardava cada quadro numa lista sem limite.
    private const double BucketMs = 0.05;
    private const int Buckets = 20_001;
    private long[]? bucketCount;
    private double[]? bucketSum;
    private long frameCount;

    public MetricStats this[Metric metric] => metrics[metric];
    public MetricStats Fps { get; } = new();

    public void Add(SensorSnapshot snapshot)
    {
        foreach (var (metric, pick) in Pickers)
            metrics[metric].Add(pick(snapshot));
    }

    public void AddFps(double fps) => Fps.Add(fps);

    public void AddFrameTimes(IEnumerable<double> milliseconds)
    {
        foreach (var ms in milliseconds)
        {
            if (!(ms > 0))
                continue;
            bucketCount ??= new long[Buckets];
            bucketSum ??= new double[Buckets];
            var b = (int)Math.Min(Buckets - 1, ms / BucketMs);
            bucketCount[b]++;
            bucketSum[b] += ms;
            frameCount++;
        }
    }

    /// <summary>FPS equivalente à média do 1% de quadros mais lentos.</summary>
    public double? OnePercentLowFps => LowFps(0.01);

    /// <summary>FPS equivalente à média do 0,1% de quadros mais lentos (as engasgadas mais fortes).</summary>
    public double? PointOnePercentLowFps => LowFps(0.001);

    private double? LowFps(double fraction)
    {
        if (frameCount == 0 || bucketCount is null || bucketSum is null)
            return null;
        var take = Math.Max(1, (long)Math.Round(frameCount * fraction));
        // Dos quadros mais lentos para os mais rápidos, até juntar a quantidade pedida.
        long taken = 0;
        double sum = 0;
        for (var b = Buckets - 1; b >= 0 && taken < take; b--)
        {
            var n = bucketCount[b];
            if (n == 0)
                continue;
            var use = Math.Min(n, take - taken);
            sum += use == n ? bucketSum[b] : bucketSum[b] / n * use;
            taken += use;
        }
        return 1000 / (sum / taken);
    }
}
