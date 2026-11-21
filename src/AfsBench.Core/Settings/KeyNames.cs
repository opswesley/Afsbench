namespace AfsBench.Core.Settings;

/// <summary>Nome da tecla (código virtual do Windows) para mostrar na tela.</summary>
public static class KeyNames
{
    public const int Escape = 0x1B;

    private static readonly Dictionary<int, string> Named = new()
    {
        [0x08] = "Backspace", [0x09] = "Tab", [0x0D] = "Enter", [0x13] = "Pause", [0x14] = "Caps Lock", [0x20] = "Espaço",
        [0x21] = "Page Up", [0x22] = "Page Down", [0x23] = "End", [0x24] = "Home",
        [0x25] = "Seta esquerda", [0x26] = "Seta para cima", [0x27] = "Seta direita", [0x28] = "Seta para baixo",
        [0x2C] = "Print Screen", [0x2D] = "Insert", [0x2E] = "Delete", [0x90] = "Num Lock", [0x91] = "Scroll Lock",
        [0x6A] = "Num *", [0x6B] = "Num +", [0x6D] = "Num -", [0x6E] = "Num ,", [0x6F] = "Num /",
        [0xC0] = "'", [0xBD] = "-", [0xBB] = "=", [0xDB] = "´", [0xDD] = "[", [0xDC] = "]", [0xBA] = "Ç", [0xBF] = ";",
        [0xBC] = ",", [0xBE] = ".", [0xC1] = "/",
    };

    public static string Of(int vk) => vk switch
    {
        >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A => ((char)vk).ToString(),
        >= 0x60 and <= 0x69 => $"Num {vk - 0x60}",
        >= 0x70 and <= 0x87 => $"F{vk - 0x6F}",
        _ => Named.TryGetValue(vk, out var name) ? name : $"Tecla 0x{vk:X2}",
    };

    /// <summary>Teclas que não servem de atalho: botões do mouse, Esc (cancela a escolha), Shift, Ctrl, Alt e Windows.</summary>
    public static bool CanBeShortcut(int vk) =>
        vk is >= 0x07 and <= 0xFE and not Escape and not (>= 0x10 and <= 0x12) and not (>= 0xA0 and <= 0xA5) and not 0x5B and not 0x5C;
}
