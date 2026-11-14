namespace AfsBench.Windows.Games;

/// <summary>
/// O mesmo quadro de um jogo DirectX aparece duas vezes no ETW: no DXGI/D3D9 e no driver de vídeo (DxgKrnl).
/// Jogos OpenGL/Vulkan (Minecraft Java, por exemplo) só aparecem no driver. Regra: o aviso do driver só conta
/// para processos que não mandaram aviso do DXGI/D3D9 nos últimos 2 s.
/// </summary>
public sealed class PresentDeduper
{
    private const double ApiQuietMs = 2000;
    private readonly Dictionary<int, double> lastApi = [];

    public void ApiPresent(int pid, double timestampMs) => lastApi[pid] = timestampMs;

    /// <summary>true quando o aviso do driver deve contar como quadro.</summary>
    public bool KernelPresent(int pid, double timestampMs) =>
        !lastApi.TryGetValue(pid, out var t) || timestampMs - t > ApiQuietMs;
}
