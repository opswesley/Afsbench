namespace AfsBench.Windows.Games;

/// <summary>
/// Transforma os avisos crus do teclado em "apertou": segurar não repete, um "soltar" perdido (tela do UAC,
/// Ctrl+Alt+Del) não trava a tecla, e o 0 do teclado numérico com NumLock desligado não conta como Insert.
/// </summary>
public sealed class KeyPressFilter
{
    private const int VkInsert = 0x2D;
    // Segurar a tecla repete o aviso a cada ~33 ms; um intervalo maior que isso é um aperto novo.
    private const long RepeatGapMs = 1000;

    private readonly Dictionary<int, long> lastDown = [];

    /// <param name="extended">Flag RI_KEY_E0: tecla do bloco de navegação (o Insert de verdade).</param>
    public bool Down(int vk, bool extended, long nowMs)
    {
        if (vk == VkInsert && !extended)
            return false;
        var isRepeat = lastDown.TryGetValue(vk, out var last) && nowMs - last < RepeatGapMs;
        lastDown[vk] = nowMs;
        return !isRepeat;
    }

    public void Up(int vk) => lastDown.Remove(vk);
}
