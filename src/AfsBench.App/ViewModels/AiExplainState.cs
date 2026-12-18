using AfsBench.Core.Ai;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

/// <summary>
/// Estado do botão "Explicar com IA" de uma linha (partida ou benchmark): botão, "Analisando...", resposta ou erro.
/// A resposta fica só na memória (some quando o programa fecha).
/// </summary>
public sealed partial class AiExplainState(Func<Task<AiReply>> ask, string buttonText = "Explicar com IA") : ObservableObject
{
    public string ButtonText { get; } = buttonText;

    /// <summary>A IA está ligada nos Ajustes (o botão só aparece assim).</summary>
    [ObservableProperty] public partial bool Enabled { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasText))]
    public partial string? Text { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NotBusy))]
    public partial bool Busy { get; set; }

    public bool HasText => !string.IsNullOrEmpty(Text);
    public bool HasError => !string.IsNullOrEmpty(Error);
    public bool NotBusy => !Busy;

    [RelayCommand]
    private async Task Analyze()
    {
        if (Busy)
            return;
        Busy = true;
        Error = null;
        try
        {
            var reply = await ask();
            if (reply.Ok)
                Text = reply.Text;
            else
                Error = reply.Error;
        }
        finally
        {
            Busy = false;
        }
    }
}
