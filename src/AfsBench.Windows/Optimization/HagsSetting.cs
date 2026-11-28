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
    public bool IsOn => State == true;

    /// <summary>
    /// true/false = ligado/desligado no registro; null = o registro não define. No Windows 11 o padrão pode ser ligado
    /// conforme a placa, então ausente não é "desligado".
    /// </summary>
    public bool? State => ReadDword() switch { null => null, On => true, _ => false };

    public bool HasBackup => File.Exists(BackupFile);

    public void Set(bool enable)
    {
        if (!HasBackup)
        {
            Directory.CreateDirectory(paths.Root);
            // Arquivo à parte e no disco antes de trocar: faltar energia não perde o valor original.
            var tmp = BackupFile + ".tmp";
            using (var s = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var w = new StreamWriter(s))
            {
                w.Write(ReadDword()?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? Absent);
                w.Flush();
                s.Flush(flushToDisk: true);
            }
            File.Move(tmp, BackupFile, overwrite: true);
        }
        using var k = hive.CreateSubKey(KeyPath, writable: true);
        k.SetValue(ValueName, enable ? On : Off, RegistryValueKind.DWord);
    }

    /// <summary>Volta ao valor de antes da primeira troca feita pelo AfsBench. Anotação ilegível não é apagada.</summary>
    public void RestoreOriginal()
    {
        if (!HasBackup)
            return;
        var prev = File.ReadAllText(BackupFile).Trim();
        var isNumber = int.TryParse(prev, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var n);
        if (prev != Absent && !isNumber)
            throw new InvalidDataException("a anotação do valor original está danificada; nada foi mudado");
        using (var k = hive.CreateSubKey(KeyPath, writable: true))
        {
            if (isNumber)
                k.SetValue(ValueName, n, RegistryValueKind.DWord);
            else
                k.DeleteValue(ValueName, throwOnMissingValue: false);
        }
        File.Delete(BackupFile);
    }

    private int? ReadDword()
    {
        using var k = hive.OpenSubKey(KeyPath);
        return k?.GetValue(ValueName) is int v ? v : null;
    }
}
