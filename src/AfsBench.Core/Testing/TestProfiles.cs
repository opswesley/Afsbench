namespace AfsBench.Core.Testing;

public enum GpuIntensity { Normal, Alta, Extrema }

/// <summary>Um teste pronto: o que carrega e quanto tempo cada etapa dura.</summary>
/// <param name="Open">Sem limite de tempo (Estabilidade em Benchmarks): fica em "Testando" até a pessoa parar ou a guarda
/// parar. Os tempos de etapa não valem.</param>
public sealed record TestProfile(
    string Id, string Name, string Description, TestLoads Loads,
    TimeSpan Warmup, TimeSpan Run, TimeSpan Cooldown, GpuIntensity Intensity = GpuIntensity.Normal,
    CpuMode CpuMode = CpuMode.Normal, bool Open = false)
{
    public TimeSpan Total => Warmup + Run + Cooldown;
}

public static class TestProfiles
{
    private static TimeSpan Min(double m) => TimeSpan.FromMinutes(m);

    public static IReadOnlyList<TestProfile> All { get; } =
    [
        new("rapido-cpu", "Rápido: CPU", "Todos os núcleos do processador em 100% por 4 minutos.",
            new(Cpu: true, Ram: false, Gpu: false), Min(1), Min(4), Min(1)),
        new("rapido-gpu", "Rápido: GPU", "Placa de vídeo no máximo (estilo FurMark) por 4 minutos.",
            new(Cpu: false, Ram: false, Gpu: true), Min(1), Min(4), Min(1)),
        new("ram", "Memória RAM", "Grava e confere padrões na RAM livre por 10 minutos, procurando erros.",
            new(Cpu: false, Ram: true, Gpu: false), Min(0.5), Min(10), Min(1)),
        new("padrao-completo", "Padrão: PC inteiro", "CPU, RAM e GPU juntas por 10 minutos. Mostra se o PC aguenta tudo ao mesmo tempo.",
            new(Cpu: true, Ram: true, Gpu: true), Min(2), Min(10), Min(2)),
        new("longo-cpu", "Longo: CPU", "Processador em 100% por 30 minutos.",
            new(Cpu: true, Ram: false, Gpu: false), Min(2), Min(30), Min(3)),
        new("longo-gpu", "Longo: GPU", "Placa de vídeo no máximo por 30 minutos, intensidade alta.",
            new(Cpu: false, Ram: false, Gpu: true), Min(2), Min(30), Min(3), GpuIntensity.Alta),
        new("extremo-cpu", "Extremo: CPU", "Estabilidade: carga AVX2 pesada (estilo Prime95/Linpack) por 20 minutos, conferindo se as contas dão certo. Esquenta bem mais que o normal.",
            new(Cpu: true, Ram: false, Gpu: false), Min(2), Min(20), Min(3), CpuMode: CpuMode.Extremo),
        new("extremo-gpu", "Extremo: GPU", "Estabilidade: GPU na intensidade máxima por 20 minutos, de olho em travamentos do driver de vídeo.",
            new(Cpu: false, Ram: false, Gpu: true), Min(2), Min(20), Min(3), GpuIntensity.Extrema),
        new("extremo-pc", "Extremo: PC inteiro", "Estabilidade: CPU no AVX2, RAM e GPU no máximo juntas por 20 minutos. Testa também a fonte.",
            new(Cpu: true, Ram: true, Gpu: true), Min(2), Min(20), Min(3), GpuIntensity.Extrema, CpuMode.Extremo),
    ];

    public static TestProfile Get(string id) => All.Single(p => p.Id == id);
}
