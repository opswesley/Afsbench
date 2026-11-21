namespace AfsBench.Windows.Games;

/// <summary>
/// O mesmo quadro de um jogo DirectX aparece duas vezes no ETW: no DXGI/D3D9 e no driver de vídeo (DxgKrnl).
/// Jogos OpenGL/Vulkan (Minecraft Java, por exemplo) só aparecem no driver. Regra: o aviso do driver só conta
/// para processos que não mandaram aviso do DXGI/D3D9 nos últimos 2 s.
/// </summary>
public sealed class PresentDeduper
{
    private const double ApiQuietMs = 2000;
    private const double PathRecentMs = 2000;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<int, double> lastApi = new();
    private readonly System.Collections.Concurrent.ConcurrentDictionary<int, double> lastKernel = new();
    private readonly System.Collections.Concurrent.ConcurrentDictionary<int, double> lastBlit = new();
    private readonly System.Collections.Concurrent.ConcurrentDictionary<int, double> lastFlip = new();

    public void ApiPresent(int pid, double timestampMs) => lastApi[pid] = timestampMs;

    /// <summary>O processo já entregou quadros pelo DXGI/D3D9 (lido fora da thread do ETW).</summary>
    public bool SawApi(int pid) => lastApi.ContainsKey(pid);

    /// <summary>true quando o aviso do driver deve contar como quadro.</summary>
    public bool KernelPresent(int pid, double timestampMs)
    {
        lastKernel[pid] = timestampMs;
        return !lastApi.TryGetValue(pid, out var t) || timestampMs - t > ApiQuietMs;
    }

    /// <summary>O driver copiou o quadro para o Windows montar a tela (Blit): janela comum.</summary>
    public void Blit(int pid, double timestampMs) => lastBlit[pid] = timestampMs;

    /// <summary>O driver trocou o quadro direto na tela (Flip): tela cheia exclusiva.</summary>
    public void Flip(int pid, double timestampMs) => lastFlip[pid] = timestampMs;

    /// <summary>
    /// Nos últimos 2 s de quadros: só Blit = o Windows monta a tela (true); algum Flip = direto na tela (false);
    /// nenhum dos dois = não dá para saber (null).
    /// </summary>
    public bool? Composed(int pid)
    {
        if (!lastKernel.TryGetValue(pid, out var now))
            return null;
        bool Recent(System.Collections.Concurrent.ConcurrentDictionary<int, double> map) =>
            map.TryGetValue(pid, out var t) && now - t <= PathRecentMs;
        if (Recent(lastFlip))
            return false;
        return Recent(lastBlit) ? true : null;
    }
}
