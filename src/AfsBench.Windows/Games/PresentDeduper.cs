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

    /// <summary>Processo sem aviso há mais que isso sai dos mapas (o PID pode até ser reaproveitado).</summary>
    public const double EvictAfterMs = 60_000;
    private double lastSweep;

    public void ApiPresent(int pid, double timestampMs)
    {
        lastApi[pid] = timestampMs;
        Sweep(timestampMs);
    }

    /// <summary>Tira dos mapas os processos que não aparecem há 60 s (no máximo uma varredura a cada 10 s).</summary>
    private void Sweep(double now)
    {
        if (now - lastSweep < 10_000)
            return;
        lastSweep = now;
        foreach (var map in new[] { lastApi, lastKernel, lastBlit, lastFlip })
            foreach (var (pid, t) in map)
                if (now - t > EvictAfterMs)
                    map.TryRemove(pid, out _);
    }

    /// <summary>Quantos processos estão sendo lembrados (para teste).</summary>
    public int TrackedCount => lastApi.Keys.Concat(lastKernel.Keys).Concat(lastBlit.Keys).Concat(lastFlip.Keys).Distinct().Count();

    /// <summary>O processo já entregou quadros pelo DXGI/D3D9 (lido fora da thread do ETW).</summary>
    public bool SawApi(int pid) => lastApi.ContainsKey(pid);

    /// <summary>true quando o aviso do driver deve contar como quadro.</summary>
    public bool KernelPresent(int pid, double timestampMs)
    {
        lastKernel[pid] = timestampMs;
        Sweep(timestampMs);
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
