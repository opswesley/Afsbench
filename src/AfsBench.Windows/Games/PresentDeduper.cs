namespace AfsBench.Windows.Games;

/// <summary>
/// O mesmo quadro de um jogo DirectX aparece duas vezes no ETW: no DXGI/D3D9 e no driver de vídeo (DxgKrnl).
/// Jogos OpenGL/Vulkan (Minecraft Java, por exemplo) só aparecem no driver. Regra: o aviso do driver só conta
/// para processos que não mandaram aviso do DXGI/D3D9 nos últimos 2 s.
/// </summary>
public sealed class PresentDeduper
{
    private const double ApiQuietMs = 2000;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<int, double> lastApi = new();

    public void ApiPresent(int pid, double timestampMs) => lastApi[pid] = timestampMs;

    /// <summary>O processo já entregou quadros pelo DXGI/D3D9 (lido fora da thread do ETW).</summary>
    public bool SawApi(int pid) => lastApi.ContainsKey(pid);

    /// <summary>true quando o aviso do driver deve contar como quadro.</summary>
    public bool KernelPresent(int pid, double timestampMs) =>
        !lastApi.TryGetValue(pid, out var t) || timestampMs - t > ApiQuietMs;
}
