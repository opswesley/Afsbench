using System.Diagnostics;
using AfsBench.Core.Games;

namespace AfsBench.Windows.Processes;

/// <summary>Lê quais programas mais ocupam memória agora (vários processos do mesmo programa, como o Chrome, vêm somados).</summary>
public static class ProcessMemoryReader
{
    /// <param name="excludePid">O jogo: fica fora da lista.</param>
    public static IReadOnlyList<ProcessMemory> Top(int excludePid, int count = 8)
    {
        var self = Environment.ProcessId;
        var groups = new Dictionary<string, (long Bytes, int Count)>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (p.Id == excludePid || p.Id == self || p.Id <= 4)
                    continue;
                var name = p.ProcessName;
                var bytes = p.WorkingSet64;
                groups[name] = groups.TryGetValue(name, out var g) ? (g.Bytes + bytes, g.Count + 1) : (bytes, 1);
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
            {
                // Processo que fechou ou protegido: fica de fora.
            }
            finally
            {
                p.Dispose();
            }
        }

        return [.. groups.OrderByDescending(g => g.Value.Bytes).Take(count).Select(g => new ProcessMemory(g.Key, (int)(g.Value.Bytes / (1024 * 1024)), g.Value.Count))];
    }
}
