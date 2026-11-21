// Lista de ajustes inspirada em ResetExplode (MIT): WindowsTweaks.cs. Aqui só os leves e só no usuário (HKCU).
using System.Runtime.InteropServices;
using AfsBench.Core.Optimization;
using Microsoft.Win32;

namespace AfsBench.Windows.Optimization;

/// <summary>
/// Plano de energia Alto desempenho. Pelo powrprof (sem abrir powercfg). Se o plano não existir neste PC, pula:
/// criar um plano novo seria mudança permanente.
/// </summary>
public sealed partial class PowerPlanTweak : ITweak
{
    public static readonly Guid HighPerformance = new("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");

    public string Id => "energia";
    public string Name => "Plano de energia: Alto desempenho";
    public string Description => "O processador fica pronto para subir o clock na hora, sem economia de energia. Ajuda o FPS a não cair do nada. Gasta um pouco mais de luz.";
    public bool DefaultOn => true;

    public string? Capture()
    {
        if (PowerGetActiveScheme(0, out var ptr) != 0)
            throw new InvalidOperationException("o Windows não informou o plano de energia atual");
        try { return Marshal.PtrToStructure<Guid>(ptr).ToString(); }
        finally { LocalFree(ptr); }
    }

    public string? Apply()
    {
        var guid = HighPerformance;
        var error = PowerSetActiveScheme(0, ref guid);
        return error == 0 ? null : "o plano Alto desempenho não existe neste PC (alguns Windows escondem ele); ficou o plano atual.";
    }

    public void Restore(string? captured)
    {
        if (captured is null || !Guid.TryParse(captured, out var guid))
            return;
        var error = PowerSetActiveScheme(0, ref guid);
        if (error != 0)
            throw new InvalidOperationException($"o Windows recusou voltar o plano (erro {error})");
    }

    [LibraryImport("powrprof.dll")]
    private static partial uint PowerGetActiveScheme(nint rootPowerKey, out nint activePolicyGuid);

    [LibraryImport("powrprof.dll")]
    private static partial uint PowerSetActiveScheme(nint rootPowerKey, ref Guid schemeGuid);

    [LibraryImport("kernel32.dll")]
    private static partial nint LocalFree(nint mem);
}

/// <summary>
/// Ajuste de um ou mais valores DWORD do registro do usuário. Guarda cada valor de antes ("-" = não existia) e volta
/// exatamente a ele, apagando o que o AfsBench criou.
/// </summary>
public sealed class RegistryDwordTweak(string id, string name, string description, IReadOnlyList<(string Key, string Value, int Target)> values,
    RegistryKey? root = null, bool defaultOn = true) : ITweak
{
    private const string Absent = "-";
    private readonly RegistryKey root = root ?? Registry.CurrentUser;

    public string Id => id;
    public string Name => name;
    public string Description => description;
    public bool DefaultOn => defaultOn;

    public string? Capture() => string.Join("|", values.Select(v =>
    {
        using var k = root.OpenSubKey(v.Key);
        return k?.GetValue(v.Value) is int n ? n.ToString(System.Globalization.CultureInfo.InvariantCulture) : Absent;
    }));

    public string? Apply()
    {
        foreach (var v in values)
        {
            using var k = root.CreateSubKey(v.Key, writable: true);
            k.SetValue(v.Value, v.Target, RegistryValueKind.DWord);
        }
        return null;
    }

    public void Restore(string? captured)
    {
        var parts = captured?.Split('|') ?? [];
        for (var i = 0; i < values.Count && i < parts.Length; i++)
        {
            var v = values[i];
            using var k = root.CreateSubKey(v.Key, writable: true);
            if (parts[i] == Absent)
                k.DeleteValue(v.Value, throwOnMissingValue: false);
            else if (int.TryParse(parts[i], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var n))
                k.SetValue(v.Value, n, RegistryValueKind.DWord);
        }
    }
}

public static class WindowsTweaks
{
    public static bool IsWindows11 => Environment.OSVersion.Version.Build >= 22000;

    /// <summary>Os ajustes do modo jogo, na ordem em que são aplicados.</summary>
    public static IReadOnlyList<ITweak> All(RegistryKey? root = null) =>
    [
        new PowerPlanTweak(),
        new RegistryDwordTweak("modo-jogo", "Modo de Jogo do Windows",
            "O Modo de Jogo do próprio Windows: dá prioridade ao jogo e segura atualização e reinício durante a partida. Vem desmarcado: em alguns PCs ele piora em vez de ajudar. Marque só se quiser testar.",
            [(@"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1)], root, defaultOn: false),
        new RegistryDwordTweak("game-dvr", "Desligar a gravação em segundo plano do Xbox",
            "O Game Bar grava os últimos minutos do jogo o tempo todo, gastando placa de vídeo e disco. Desligado, você perde só o \"gravar o que aconteceu\" do Game Bar; o OBS e o TikTok LIVE Studio continuam normais.",
            [(@"System\GameConfigStore", "GameDVR_Enabled", 0), (@"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0)], root),
        // Só existe no Windows 11 (no 10 a opção nem aparece).
        .. IsWindows11 ? [new WindowedGamesTweak(root)] : Array.Empty<ITweak>(),
        // Com raiz de teste, nunca aplica no mouse de verdade.
        new MouseAccelerationTweak(root, applyLive: root is null),
    ];
}
