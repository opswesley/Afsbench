// Adaptado de ResetExplode (MIT): OcCheck.cs
using System.Diagnostics.Eventing.Reader;
using AfsBench.Core.Testing;

namespace AfsBench.Windows.Testing;

/// <summary>
/// Erros de hardware no registro de eventos do Windows: WHEA (CPU, RAM, PCIe) e reinícios do driver de vídeo
/// (NVIDIA 13/153, AMD, e "o driver de vídeo parou de responder" 4101).
/// </summary>
public sealed class HardwareErrorLog : IHardwareErrorSource
{
    public int CountSince(DateTimeOffset since)
    {
        var t = since.UtcDateTime.ToString("o");
        try
        {
            // WHEA só conta se for Crítico (1) ou Erro (2): erro corrigido (PCIe, cache) vem como Aviso/Informação,
            // o hardware já resolveu sozinho e não é motivo para abortar o teste.
            return Count($"*[System[Provider[@Name='Microsoft-Windows-WHEA-Logger'] and (Level=1 or Level=2) and TimeCreated[@SystemTime>='{t}']]]")
                 + Count($"*[System[((Provider[@Name='nvlddmkm'] and (EventID=13 or EventID=153)) or (Provider[@Name='Display'] and EventID=4101) or Provider[@Name='amdkmdag']) and TimeCreated[@SystemTime>='{t}']]]");
        }
        catch (EventLogException)
        {
            return 0; // sem acesso ao registro: o teste segue pelas outras proteções
        }
    }

    private static int Count(string xpath)
    {
        using var reader = new EventLogReader(new EventLogQuery("System", PathType.LogName, xpath));
        var n = 0;
        for (var rec = reader.ReadEvent(); rec is not null; rec = reader.ReadEvent())
        {
            rec.Dispose();
            n++;
        }
        return n;
    }
}
