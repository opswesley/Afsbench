using System.Collections.ObjectModel;
using AfsBench.Core.Ai;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

/// <summary>Botão de ação que a IA sugeriu. Só existe para ids da lista fechada; quem clica é a pessoa.</summary>
public sealed partial class ChatActionRow : ObservableObject
{
    public ChatActionRow(AiAction action, Action<AiAction> run) : this(action.Label, action.Help, () => run(action)) { }

    public ChatActionRow(string label, string help, Action run)
    {
        Label = label;
        Help = help;
        RunCommand = new RelayCommand(run);
    }

    public string Label { get; }
    public string Help { get; }
    public IRelayCommand RunCommand { get; }

    /// <summary>Cartão de confirmação já respondido: os botões apagam (não dá para fazer duas vezes).</summary>
    [ObservableProperty] public partial bool Enabled { get; set; } = true;
}

public sealed class ChatMessage(bool fromUser, string text, IReadOnlyList<ChatActionRow>? actions = null)
{
    public bool FromUser { get; } = fromUser;
    public string Who => FromUser ? "Eu" : "AfsBench";

    /// <summary>Estilo WhatsApp: o que eu mando fica na direita, o que o AfsBench responde na esquerda.</summary>
    public Avalonia.Layout.HorizontalAlignment Side => FromUser ? Avalonia.Layout.HorizontalAlignment.Right : Avalonia.Layout.HorizontalAlignment.Left;
    public string Text { get; } = text;
    public IReadOnlyList<ChatActionRow> Actions { get; } = actions ?? [];
    public bool HasActions => Actions.Count > 0;
}

/// <summary>
/// Conversa simples com o AfsBench (a IA fala como o programa). Cada pergunta leva um resumo do PC; a conversa só fica na
/// memória. A IA só escreve texto e pode sugerir ações da lista fechada, que viram botões.
/// </summary>
public sealed partial class AssistantViewModel(AiService ai, Func<string> context, Func<AiAction, string?> runAction, Func<string, string>? extra = null) : ObservableObject
{
    public const string Welcome =
        "Oi! Eu sou o AfsBench.\n\n" +
        "O que eu faço por você:\n" +
        "- Explico o seu PC, as partidas e os benchmarks, e digo o que pode estar limitando.\n" +
        "- Dou dicas de upgrade e recomendo configurações.\n" +
        "- Digo se um jogo roda no seu PC ou notebook.\n" +
        "- Abro telas, ligo o overlay e o Modo leve, rodo testes, limpo a memória e instalo programas da minha lista.\n" +
        "- Antes de mudar qualquer coisa, eu peço o seu Sim.\n\n" +
        "Experimente perguntar:\n" +
        "- Tal jogo roda no meu PC ou notebook?\n" +
        "- O que limitou a minha última partida?\n" +
        "- Qual upgrade vale mais a pena?";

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

    public bool NotBusy => !Busy;
    public string SendText => Busy ? "Pensando..." : "Enviar";
    public bool Disabled => !Enabled;

    partial void OnEnabledChanged(bool value) => OnPropertyChanged(nameof(Disabled));

    /// <summary>Chamado ao abrir a aba: vê se a IA continua ligada nos Ajustes.</summary>
    public void Refresh() => Enabled = ai.Enabled;

    private bool CanSend() => Enabled && !Busy && !string.IsNullOrWhiteSpace(Input);

    [RelayCommand(CanExecute = nameof(CanSend))]
    private Task SendAsync()
    {
        var question = Input.Trim();
        Input = "";
        return AskAsync(question);
    }

    private async Task AskAsync(string question)
    {
        Notice = null;
        var history = Messages.Skip(1).Select(m => (m.FromUser, m.Text)).ToList();
        Messages.Add(new ChatMessage(true, question));
        // Balãozinho de "digitando" enquanto a IA pensa: a espera parece menor e a conversa já desce até ele.
        var typing = new ChatMessage(false, "Digitando...");
        Messages.Add(typing);
        Busy = true;
        try
        {
            var ctx = context();
            if (extra?.Invoke(question) is { Length: > 0 } more)
                ctx += "\n" + more;
            var reply = await ai.ChatAsync(history, question, ctx);
            Messages.Remove(typing);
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
            Messages.Remove(typing);
            Busy = false;
        }
    }

    public const string DiagnosisQuestion =
        "Faça um diagnóstico completo do meu PC agora: temperaturas e uso ao vivo, a última partida e os benchmarks. " +
        "Diga o que está bom, o que preocupa e o que fazer.";

    private void Run(AiAction a)
    {
        if (a.Id == "diagnostico")
        {
            if (Enabled && !Busy)
                _ = AskAsync(DiagnosisQuestion);
            return;
        }

        if (!a.NeedsConfirm)
        {
            Execute(a);
            return;
        }

        // Ação que muda algo: o AfsBench diz o que vai mudar e só faz depois do Sim. Se mexe no PC, ainda pergunta "tem certeza?".
        Ask(a.Confirm + " Posso fazer?", "Sim, fazer", () =>
        {
            if (!a.ChangesPc)
            {
                Execute(a);
                return;
            }

            Ask("Tem certeza mesmo? Isso muda o seu PC, é um recurso experimental e pode dar problema ou não funcionar como esperado. " +
                "Salve o que estiver aberto antes.", "Tenho certeza, fazer", () => Execute(a));
        });
    }

    /// <summary>Cartão de pergunta com dois botões (confirma e Não). Depois de responder, os botões apagam.</summary>
    private void Ask(string text, string yesLabel, Action yes)
    {
        ChatActionRow[]? rows = null;
        void Close() { foreach (var r in rows!) r.Enabled = false; }
        rows =
        [
            new ChatActionRow(yesLabel, "confirma e executa", () => { Close(); yes(); }),
            new ChatActionRow("Não", "cancela, nada muda", () => { Close(); Messages.Add(new ChatMessage(false, "Tudo bem, não mudei nada.")); }),
        ];
        Messages.Add(new ChatMessage(false, text, rows));
    }

    /// <summary>Uma mensagem do AfsBench que chega depois (por exemplo "terminei de instalar").</summary>
    public void Post(string text) => Messages.Add(new ChatMessage(false, text));

    private void Execute(AiAction a)
    {
        var done = runAction(a);
        if (done is not null)
            Messages.Add(new ChatMessage(false, done));
    }
}
