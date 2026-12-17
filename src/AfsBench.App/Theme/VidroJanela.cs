using System.Runtime.InteropServices;
using Avalonia.Controls;

namespace AfsBench.App.Theme;

/// <summary>
/// Transparência real da janela principal para a skin Vidro: pede ao sistema o desfoque (acrílico no Windows 11, depois
/// desfoque simples, depois só transparente) e devolve a janela ao normal fora da skin ou no modo leve. A cor da
/// película vem do recurso "Skin.WindowBg" (SkinManager). Se o sistema não aceitar transparência, o fundo fica opaco.
/// </summary>
public static class VidroJanela
{
    /// <summary>Os níveis pedidos, do melhor para o pior; o Avalonia usa o primeiro que o sistema aceita.</summary>
    public static readonly WindowTransparencyLevel[] Pedidos =
        [WindowTransparencyLevel.AcrylicBlur, WindowTransparencyLevel.Blur, WindowTransparencyLevel.Transparent, WindowTransparencyLevel.None];

    private static readonly WindowTransparencyLevel[] Nenhum = [WindowTransparencyLevel.None];

    /// <summary>Para o log do programa: diz o que o Windows respondeu sobre a transparência (ajuda a achar por que o vidro não aparece).</summary>
    public static Action<string>? Registro { get; set; }

    /// <summary>Falso quando a janela pediu transparência e o sistema respondeu "nenhuma" (a skin fica opaca).</summary>
    public static bool Suportado { get; private set; } = true;

    /// <summary>Se a skin em uso quer transparência agora (Vidro e modo leve desligado).</summary>
    public static bool Quer => SkinManager.Current.Glass && !LightMode.IsOn;

    /// <summary>Liga a janela ao Vidro: aplica já e reaplica quando o sistema informar o nível de transparência real.</summary>
    public static void Registrar(Window janela)
    {
        janela.PropertyChanged += (_, e) =>
        {
            if (e.Property == TopLevel.ActualTransparencyLevelProperty)
                Atualizar(janela);
        };
        Aplicar(janela);
    }

    /// <summary>Põe o nível de transparência pedido conforme a skin e o modo leve.</summary>
    public static void Aplicar(Window janela)
    {
        var quer = Quer;
        janela.TransparencyLevelHint = quer ? Pedidos : Nenhum;
        if (!quer)
            Suportado = true;
        Atualizar(janela);
    }

    /// <summary>Para testes e capturas: finge que o sistema aceita (ou não) transparência e repinta as cores.</summary>
    public static void SimularSuporte(bool suportado)
    {
        Suportado = suportado;
        if (Avalonia.Application.Current is { } app)
            SkinManager.Repintar(app);
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int atributo, ref int valor, int tamanho);

    /// <summary>
    /// Os botões de minimizar/maximizar/fechar de verdade são do Windows e seguem o claro/escuro da janela. No Vidro a barra de
    /// cima é escura mesmo no tema claro, então pede os botões claros; fora do Vidro volta a seguir o tema.
    /// </summary>
    public static void AjustarBotoes(Window janela, bool temaClaro)
    {
        if (!OperatingSystem.IsWindows() || janela.TryGetPlatformHandle() is not { } h || h.Handle == IntPtr.Zero)
            return;
        var escuro = SkinManager.VidroAtivo || !temaClaro ? 1 : 0; // DWMWA_USE_IMMERSIVE_DARK_MODE = 20
        try { DwmSetWindowAttribute(h.Handle, 20, ref escuro, sizeof(int)); }
        catch (Exception) { /* sem dwmapi: os botões ficam como o Windows quiser */ }
    }

    private static void Atualizar(Window janela)
    {
        var suporte = !Quer || janela.ActualTransparencyLevel != WindowTransparencyLevel.None;
        var mudou = suporte != Suportado;
        if (Quer)
            Registro?.Invoke($"Vidro: nível real da janela = {janela.ActualTransparencyLevel}, suportado = {suporte}, modo leve = {LightMode.IsOn}, pedidos = {string.Join(",", janela.TransparencyLevelHint)}");
        Suportado = suporte;
        if (mudou && Avalonia.Application.Current is { } app)
            SkinManager.Repintar(app);
    }
}
