namespace AfsBench.Windows;

/// <summary>
/// Garante um AfsBench só. Dois abertos disputam a leitura de quadros do Windows (a sessão de ETW tem nome
/// fixo e a segunda derruba a primeira) e mostram dois overlays. O segundo pede para o primeiro aparecer e sai.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private readonly Mutex mutex;
    private readonly EventWaitHandle activate;
    private readonly CancellationTokenSource stop = new();

    private Thread? listener;

    private SingleInstance(Mutex mutex, EventWaitHandle activate)
    {
        this.mutex = mutex;
        this.activate = activate;
    }

    /// <summary>Disparado (fora da thread da interface) quando outra cópia do programa tenta abrir.</summary>
    public event Action? ActivationRequested;

    /// <returns>null quando já existe um AfsBench aberto.</returns>
    public static SingleInstance? TryAcquire(string name = "AfsBench")
    {
        var mutex = new Mutex(true, $@"Local\{name}-Instancia", out var createdNew);
        if (!createdNew)
        {
            mutex.Dispose();
            return null;
        }
        return new SingleInstance(mutex, new EventWaitHandle(false, EventResetMode.AutoReset, $@"Local\{name}-Mostrar"));
    }

    /// <summary>Avisa o AfsBench que já está aberto para aparecer na frente.</summary>
    public static void SignalExisting(string name = "AfsBench")
    {
        if (EventWaitHandle.TryOpenExisting($@"Local\{name}-Mostrar", out var e))
            using (e)
                e.Set();
    }

    public void Listen()
    {
        listener = new Thread(() =>
        {
            var handles = new[] { activate, stop.Token.WaitHandle };
            while (WaitHandle.WaitAny(handles) == 0)
                ActivationRequested?.Invoke();
        }) { IsBackground = true, Name = "Instância única" };
        listener.Start();
    }

    public void Dispose()
    {
        stop.Cancel();
        // Espera a escuta sair antes de soltar os handles que ela está usando.
        if (listener is not null && listener != Thread.CurrentThread)
            listener.Join(TimeSpan.FromSeconds(2));
        try { mutex.ReleaseMutex(); }
        catch (ApplicationException) { /* liberado por outra thread ou já liberado */ }
        mutex.Dispose();
        activate.Dispose();
    }
}
