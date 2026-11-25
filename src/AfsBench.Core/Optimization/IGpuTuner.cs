namespace AfsBench.Core.Optimization;

/// <summary>
/// Quem mexe no limite de energia e no teto de clock da placa (no Windows, o NvmlTuner pelo driver da NVIDIA).
/// Existe para a tela poder ser testada com uma placa falsa, sem nunca tocar na de verdade.
/// </summary>
public interface IGpuTuner
{
    /// <summary>Limites da placa; null se não for NVIDIA ou o driver não responder.</summary>
    GpuLimits? Limits();

    /// <summary>Limite de energia aplicado agora (mW).</summary>
    uint? PowerLimitMw();

    /// <summary>Aplica o perfil; devolve os problemas (lista vazia = tudo certo).</summary>
    IReadOnlyList<string> Apply(GpuProfilePlan plan);
}
