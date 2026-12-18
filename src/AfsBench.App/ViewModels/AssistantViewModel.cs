using System.Collections.ObjectModel;
using AfsBench.Core.Ai;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

/// <summary>Botão de ação que a IA sugeriu. Só existe para ids da lista fechada; quem clica é a pessoa.</summary>
public sealed class ChatActionRow(AiAction action, Action<AiAction> run)
{
    public string Label => action.Label;
    public string Help => action.Help;
    public IRelayCommand RunCommand { get; } = new RelayCommand(() => run(action));
}

public sealed class ChatMessage(bool fromUser, string text, IReadOnlyList<ChatActionRow>? actions = null)
{
    public bool FromUser { get; } = fromUser;
    public string Who => FromUser ? "Você" : "AfsBench";
    public string Text { get; } = text;
    public IReadOnlyList<ChatActionRow> Actions { get; } = actions ?? [];
    public bool HasActions => Actions.Count > 0;
}

/// <summary>
/// Conversa simples com o AfsBench (a IA fala como o programa). Cada pergunta leva um resumo do PC; a conversa só fica na
/// memória. A IA só escreve texto e pode sugerir ações da lista fechada, que viram botões.
/// </summary>
public sealed partial class AssistantViewModel(AiService ai, Func<string> context, Func<AiAction, string?> runAction) : ObservableObject
{
    public const string Welcome =
        "Oi! Eu sou o AfsBench. Pergunte sobre o seu PC, as suas partidas ou os benchmarks, que eu respondo com o que medi.";

    public ObservableCollection<ChatMessage> Messages { get; } = [new ChatMessage(false, Welcome)];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    public partial string Input { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    [NotifyPropertyChangedFor(nameof(NotBusy), nameof(SendText))]
    public partial bool Busy { get; set; }

    [ObservableProperty] public partial bool Enabled { get; set; }
    [ObservableProperty] public partial string? Notice { get; set; }

    /// <summary>Muda o balão de canto (montado pela janela principal).</summary>
    public Action? OnMove { get; set; }

    [RelayCommand]
    private void Move() => OnMove?.Invoke();

    public bool NotBusy => !Busy;
    public string SendText => Busy ? "Pensando..." : "Enviar";
    public bool Disabled => !Enabled;

    partial void OnEnabledChanged(bool value) => OnPropertyChanged(nameof(Disabled));

    /// <summary>Chamado ao abrir a aba: vê se a IA continua ligada nos Ajustes.</summary>
    public void Refresh() => Enabled = ai.Enabled;

    private bool CanSend() => Enabled && !Busy && !string.IsNullOrWhiteSpace(Input);

    [RelayCommand(CanExecute = nameof(CanSend))]
    private async Task SendAsync()
    {
        var question = Input.Trim();
        Input = "";
        Notice = null;
        var history = Messages.Skip(1).Select(m => (m.FromUser, m.Text)).ToList();
        Messages.Add(new ChatMessage(true, question));
        Busy = true;
        try
        {
            var reply = await ai.ChatAsync(history, question, context());
            if (reply.Ok)
            {
                var (text, actions) = AiActions.Extract(reply.Text);
                Messages.Add(new ChatMessage(false, text, [.. actions.Select(a => new ChatActionRow(a, Run))]));
            }
            else
                Notice = reply.Error;
        }
        finally
        {
            Busy = false;
        }
    }

    private void Run(AiAction a)
    {
        var done = runAction(a);
        if (done is not null)
            Messages.Add(new ChatMessage(false, done));
    }

    [RelayCommand]
    private void NewChat()
    {
        Messages.Clear();
        Messages.Add(new ChatMessage(false, Welcome));
        Notice = null;
    }
}
