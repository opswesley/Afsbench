// Adaptado de ResetExplode (MIT): WindowsTweaks.cs ("windowed" e "mouse").
// Mudanças: guardam e devolvem exatamente o valor de antes (inclusive "não existia"), raiz do registro trocável nos testes.
using System.Runtime.InteropServices;
using AfsBench.Core.Optimization;
using Microsoft.Win32;

namespace AfsBench.Windows.Optimization;

/// <summary>
/// Otimização do Windows 11 para jogos em janela: DX10/11 em janela ou sem bordas usam o modelo flip (menos atraso).
/// Fica num texto "Chave=Valor;" com outras opções do usuário, que são preservadas; desfazer devolve o texto inteiro.
/// </summary>
public sealed class WindowedGamesTweak(RegistryKey? root = null) : ITweak
{
    private const string KeyPath = @"Software\Microsoft\DirectX\UserGpuPreferences";
    private const string ValueName = "DirectXUserGlobalSettings";
    private const string Absent = "\0";
    private readonly RegistryKey root = root ?? Registry.CurrentUser;

    public string Id => "jogos-em-janela";
    public string Name => "Otimização para jogos em janela";
    public string Description => "Jogos DirectX 10 e 11 em janela ou \"sem bordas\" passam a usar o jeito moderno de mostrar a imagem: menos atraso, e o overlay continua aparecendo. É um recurso do próprio Windows 11.";
    public bool DefaultOn => true;

    public string? Capture()
    {
        using var k = root.OpenSubKey(KeyPath);
        return k?.GetValue(ValueName) as string ?? Absent;
    }

    public string? Apply()
    {
        var current = Capture();
        var parts = (current == Absent ? "" : current!).Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Where(p => !p.TrimStart().StartsWith("SwapEffectUpgradeEnable=", StringComparison.OrdinalIgnoreCase))
            .ToList();
        parts.Add("SwapEffectUpgradeEnable=1");
        using var k = root.CreateSubKey(KeyPath, writable: true);
        k.SetValue(ValueName, string.Join(";", parts) + ";", RegistryValueKind.String);
        return null;
    }

    public void Restore(string? captured)
    {
        using var k = root.CreateSubKey(KeyPath, writable: true);
        if (captured is null or Absent)
            k.DeleteValue(ValueName, throwOnMissingValue: false);
        else
            k.SetValue(ValueName, captured, RegistryValueKind.String);
    }
}

/// <summary>
/// Desliga "Aprimorar precisão do ponteiro" (aceleração do mouse): a mira anda sempre o mesmo tanto. Não muda FPS e é
/// gosto pessoal, por isso vem desmarcado. Aplica na hora pelo SystemParametersInfo; <paramref name="applyLive"/> = false
/// só nos testes, que usam uma chave de registro de teste e não podem mexer no mouse de verdade.
/// </summary>
public sealed partial class MouseAccelerationTweak(RegistryKey? root = null, bool applyLive = true) : ITweak
{
    private const string KeyPath = @"Control Panel\Mouse";
    private const string Absent = "-";
    private static readonly string[] Names = ["MouseSpeed", "MouseThreshold1", "MouseThreshold2"];
    private static readonly string[] WindowsDefault = ["1", "6", "10"];
    private readonly RegistryKey root = root ?? Registry.CurrentUser;

    public string Id => "mouse";
    public string Name => "Desligar a aceleração do mouse";
    public string Description => "O cursor anda sempre a mesma distância para o mesmo movimento da mão. Não muda o FPS, mas deixa a mira mais constante em jogo de tiro. Vem desmarcado porque é gosto pessoal.";
    public bool DefaultOn => false;

    public string? Capture()
    {
        using var k = root.OpenSubKey(KeyPath);
        return string.Join("|", Names.Select(n => k?.GetValue(n)?.ToString() ?? Absent));
    }

    public string? Apply()
    {
        using (var k = root.CreateSubKey(KeyPath, writable: true))
            foreach (var n in Names)
                k.SetValue(n, "0", RegistryValueKind.String);
        Live([0, 0, 0]);
        return null;
    }

    public void Restore(string? captured)
    {
        var parts = captured?.Split('|') ?? [];
        if (parts.Length != Names.Length)
            return;
        using (var k = root.CreateSubKey(KeyPath, writable: true))
        {
            for (var i = 0; i < Names.Length; i++)
            {
                if (parts[i] == Absent)
                    k.DeleteValue(Names[i], throwOnMissingValue: false);
                else
                    k.SetValue(Names[i], parts[i], RegistryValueKind.String);
            }
        }
        Live(ToSpiOrder([.. parts.Select((p, i) => int.TryParse(p == Absent ? WindowsDefault[i] : p, out var n) ? n : 0)]));
    }

    /// <summary>
    /// O registro guarda {MouseSpeed, MouseThreshold1, MouseThreshold2}, mas o SPI_SETMOUSE espera
    /// {limite1, limite2, aceleração}. Mandar na ordem do registro estragava o mouse ao desfazer.
    /// </summary>
    public static int[] ToSpiOrder(int[] registryOrder) => [registryOrder[1], registryOrder[2], registryOrder[0]];

    private void Live(int[] values)
    {
        if (!applyLive)
            return;
        // SPI_SETMOUSE com SPIF_UPDATEINIFILE | SPIF_SENDCHANGE: vale na hora, sem sair da conta.
        SystemParametersInfoW(0x0004, 0, values, 0x01 | 0x02);
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SystemParametersInfoW(uint action, uint param, int[] data, uint winIni);
}
