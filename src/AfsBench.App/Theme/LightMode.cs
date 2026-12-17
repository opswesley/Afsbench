using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;

namespace AfsBench.App.Theme;

/// <summary>
/// Modo leve (PC fraco), ligado e desligado na hora. Um só lugar cuida de tudo: põe a classe "leve" nas janelas
/// (os estilos de Theme/Leve.axaml tiram transições e efeitos), troca as sombras (recursos "Afs.Sombra.*") por nada
/// e avisa quem anima por conta própria (ventoinhas) pelo evento <see cref="Changed"/>.
/// </summary>
public static class LightMode
{
    public const string ClassName = "leve";

    /// <summary>Recursos de sombra das telas (Theme/Sombras.axaml); no modo leve valem "sem sombra".</summary>
    public static readonly string[] ShadowKeys = ["Afs.Sombra.Capa", "Afs.Sombra.Gaveta", "Afs.Sombra.Dock", "Afs.Sombra.Painel"];

    /// <summary>Se o modo leve está ligado agora.</summary>
    public static bool IsOn { get; private set; }

    /// <summary>O modo leve mudou (true = ligado). Sempre na thread da interface.</summary>
    public static event Action<bool>? Changed;

    /// <summary>Liga ou desliga. Sem aplicativo aberto (testes), só guarda o valor e avisa.</summary>
    public static void Apply(bool on)
    {
        var changed = IsOn != on;
        IsOn = on;
        if (Application.Current is { } app)
        {
            // Sombras: nenhuma no modo leve; fora dele, as da skin em uso (a "Padrão" volta às de Theme/Sombras.axaml).
            SkinManager.ApplyShadows(app);
            SkinManager.RefreshWindows(app); // a skin Vidro perde (ou volta a ter) a transparência
            if (app.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
                foreach (var window in desktop.Windows)
                    SetClass(window, on);
        }
        if (changed)
            Changed?.Invoke(on);
    }

    /// <summary>Põe ou tira a classe "leve" da janela (a principal e as que abrirem depois usam isto).</summary>
    public static void SetClass(Control window, bool on) => window.Classes.Set(ClassName, on);
}
