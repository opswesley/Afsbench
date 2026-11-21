// Adaptado de ResetExplode (MIT): WindowsTweaks.cs (ajuste "hags" e RegTweak/SetDword/RestoreDword).
// Mesma lógica: HwSchMode 2 = ligado, 1 = desligado, valor ausente = desligado; guarda o original na primeira troca.
// Mudança: o original fica num arquivo do AfsBench (não nas configurações), e a raiz do registro é trocável nos testes.
using AfsBench.Core.Storage;
using Microsoft.Win32;

namespace AfsBench.Windows.Optimization;

/// <summary>
/// Agendamento de GPU acelerado por hardware (HAGS): a própria placa organiza a fila de trabalho dela. É a mesma chave
/// do interruptor em Configurações > Sistema > Tela > Gráficos. Fica fora do modo jogo porque só vale depois de reiniciar.
/// </summary>
public sealed class HagsSetting(AppPaths paths, RegistryKey? hive = null)
{
    private const string KeyPath = @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers";
    private const string ValueName = "HwSchMode";
    private const int On = 2, Off = 1;
    private const string Absent = "<ausente>";
    private readonly RegistryKey hive = hive ?? Registry.LocalMachine;
    private string BackupFile => Path.Combine(paths.Root, "hags-original.txt");

    /// <summary>Ligado no registro agora (vale de verdade só depois de reiniciar).</summary>
    public bool IsOn => ReadDword() is { } v ? v == On : false;

    public bool HasBackup => File.Exists(BackupFile);

    public void Set(bool enable)
    {
        if (!HasBackup)
        {
            Directory.CreateDirectory(paths.Root);
            File.WriteAllText(BackupFile, ReadDword()?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? Absent);
        }
        using var k = hive.CreateSubKey(KeyPath, writable: true);
        k.SetValue(ValueName, enable ? On : Off, RegistryValueKind.DWord);
    }

    /// <summary>Volta ao valor de antes da primeira troca feita pelo AfsBench.</summary>
    public void RestoreOriginal()
    {
        if (!HasBackup)
            return;
        var prev = File.ReadAllText(BackupFile).Trim();
        using (var k = hive.CreateSubKey(KeyPath, writable: true))
        {
            if (prev == Absent)
                k.DeleteValue(ValueName, throwOnMissingValue: false);
            else if (int.TryParse(prev, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var n))
                k.SetValue(ValueName, n, RegistryValueKind.DWord);
        }
        File.Delete(BackupFile);
    }

    private int? ReadDword()
    {
        using var k = hive.OpenSubKey(KeyPath);
        return k?.GetValue(ValueName) is int v ? v : null;
    }
}
