// Adaptado de ResetExplode (MIT): MainWindow.Oc.cs (limite de energia e teto de clock da NVIDIA pela NVML, com os
// tetos "Leve" -300, "Equilibrado" -500 e "Econômico" -800 MHz e o "voltar ao padrão").
// Mudanças: perfis prontos (energia e teto juntos), "Parrudo" = energia no máximo que o driver aceita, e as contas
// aqui (sem tocar na placa) para dar para testar.
namespace AfsBench.Core.Optimization;

/// <summary>O que o driver da placa permite (miliwatts) e o clock máximo do núcleo (MHz).</summary>
public sealed record GpuLimits(uint MinPowerMw, uint MaxPowerMw, uint DefaultPowerMw, uint MaxClockMhz);

public enum GpuProfileKind { Economico, Equilibrado, Padrao, Parrudo }

/// <summary>O que aplicar: limite de energia e, se tiver, teto de clock (null = sem teto).</summary>
public sealed record GpuProfilePlan(GpuProfileKind Kind, uint PowerMw, uint? ClockCapMhz);

public static class GpuProfiles
{
    /// <summary>Volta a placa ao padrão de fábrica. False se não deu (sem resposta do driver ou com algum problema).</summary>
    public static bool TryRestoreDefault(IGpuTuner tuner) =>
        tuner.Limits() is { } limits && tuner.Apply(Plan(GpuProfileKind.Padrao, limits)).Count == 0;

    /// <summary>
    /// Econômico: 80% da energia e teto 800 MHz abaixo do máximo (menos calor e barulho, perde um pouco de FPS).
    /// Equilibrado: 90% e teto -500 MHz. Padrão: como veio de fábrica. Parrudo: energia no máximo que o driver deixa,
    /// sem teto (a placa segura o clock alto por mais tempo; não mexe em voltagem nem passa do limite do fabricante).
    /// </summary>
    public static GpuProfilePlan Plan(GpuProfileKind kind, GpuLimits l)
    {
        uint Power(double f) => (uint)Math.Min(Math.Max(l.DefaultPowerMw * f, l.MinPowerMw), l.MaxPowerMw); // Clamp lança se o driver inverter mín. e máx.
        uint? Cap(uint below) => l.MaxClockMhz > below + 300 ? l.MaxClockMhz - below : null;
        return kind switch
        {
            GpuProfileKind.Economico => new(kind, Power(0.8), Cap(800)),
            GpuProfileKind.Equilibrado => new(kind, Power(0.9), Cap(500)),
            GpuProfileKind.Parrudo => new(kind, l.MaxPowerMw, null),
            _ => new(kind, l.DefaultPowerMw, null),
        };
    }

    public static string Name(GpuProfileKind kind) => kind switch
    {
        GpuProfileKind.Economico => "Econômico",
        GpuProfileKind.Equilibrado => "Equilibrado",
        GpuProfileKind.Parrudo => "Parrudo",
        _ => "Padrão",
    };

    /// <summary>"120 W · teto 2.300 MHz" para a tela.</summary>
    public static string Describe(GpuProfilePlan p) =>
        $"{p.PowerMw / 1000.0:0} W" + (p.ClockCapMhz is { } c ? $" · teto {c} MHz" : " · sem teto de clock");
}
