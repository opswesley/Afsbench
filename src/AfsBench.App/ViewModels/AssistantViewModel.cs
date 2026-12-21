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
        "Oi!\nEu sou o AfsBench, um assistente de IA.\nQual é a sua dúvida? Pode me perguntar.";

    /// <summary>Completa a pergunta de confirmação com o que vai ser usado (qual DNS, qual perfil de teste).</summary>
    public Func<AiAction, string?>? ConfirmDetail { get; set; }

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

    partial void OnEnabledChanged(bool value)
    {
        // IA desligada: os botões de cartões antigos apagam e não voltam a valer quando ela for religada.
        if (!value)
            foreach (var row in Messages.SelectMany(m => m.Actions))
                row.Enabled = false;
        OnPropertyChanged(nameof(Disabled));
    }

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

    private async Task AskAsync(string question, bool showQuestion = true, string? data = null)
    {
        Notice = null;
        var history = Messages.Skip(1).Select(m => (m.FromUser, m.Text)).ToList();
        if (showQuestion)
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
            if (data is not null)
                ctx += "\n" + data;
            // Resultado que o programa acabou de medir (rede, driver, memória): pede mais raciocínio, a resposta rápida demais analisa menos.
            var reply = await ai.ChatAsync(history, question, ctx, deep: !showQuestion);
            Messages.Remove(typing);
            if (reply.Ok)
            {
                var (text, actions) = AiActions.Extract(reply.Text);
                Messages.Add(new ChatMessage(false, text, [.. actions.Select(a => new ChatActionRow(a, Run))]));
                // O provedor avisou que o limite do dia está acabando: a pessoa fica sabendo antes de a IA parar.
                Notice = ai.UsageWarning();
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
        if (!ai.Enabled)
            return;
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
        var detail = ConfirmDetail?.Invoke(a);
        Ask(a.Confirm + (detail is null ? "" : " " + detail) + " Posso fazer?", "Sim, fazer", () =>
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

    /// <summary>O programa acabou de medir algo (teste de rede, DNS, driver): a IA avalia os números e recomenda, sem aparecer uma pergunta sua.</summary>
    public Task EvaluateAsync(string data, string instruction) =>
        Enabled && !Busy ? AskAsync(instruction, showQuestion: false, data: "Resultado que o AfsBench acabou de medir (use só estes números):\n" + data) : Task.CompletedTask;

    /// <summary>Uma mensagem do AfsBench que chega depois (por exemplo "terminei de instalar").</summary>
    public void Post(string text) => Messages.Add(new ChatMessage(false, text));

    private void Execute(AiAction a)
    {
        if (!ai.Enabled)
            return;
        var done = runAction(a);
        if (done is not null)
            Messages.Add(new ChatMessage(false, done));
    }
}
