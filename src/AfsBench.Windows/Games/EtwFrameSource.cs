// Adaptado de ResetExplode (MIT): FrameMonitor.cs
using AfsBench.Core.Games;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Session;

namespace AfsBench.Windows.Games;

/// <summary>
/// Quadros de qualquer programa sem injetar nada, como o PresentMon: escuta pelo ETW os eventos "Present"
/// que o Windows emite a cada quadro entregue por DXGI (DirectX 10/11/12) e Direct3D 9.
/// Vulkan e OpenGL entram pelo aviso do driver de vídeo (DxgKrnl), sem contar duas vezes os jogos DirectX.
/// Precisa de administrador.
/// </summary>
public sealed class EtwFrameSource : IFrameSource
{
    private const string SessionName = "AfsBench-Quadros";
    private static readonly Guid DxgiProvider = new("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
    private static readonly Guid D3D9Provider = new("783ACA0A-790E-4D7F-8451-AA850511C6B9");
    // Driver de vídeo: pega OpenGL e Vulkan, que não passam pelo DXGI. IDs e palavras-chave do PresentMon
    // (PresentData/ETW/Microsoft_Windows_DxgKrnl.h): Present_Info = 0xB8, Base | Present | Performance.
    // Blit_Info (166) e Flip_Info (168) dizem se o quadro passa pelo Windows ou vai direto para a tela.
    private static readonly Guid DxgKrnlProvider = new("802EC45A-1E99-4B83-9920-87C98277BA9D");
    private const int DxgiPresentStart = 42, D3D9PresentStart = 1, DxgKrnlPresentInfo = 0xB8, DxgKrnlBlitInfo = 166, DxgKrnlFlipInfo = 168;
    private const ulong DxgKrnlKeywords = 0x4000000008000001;

    private readonly PresentDeduper dedupe = new();

    public bool PresentsThroughDxgi(int pid) => dedupe.SawApi(pid);

    public bool? ComposedByWindows(int pid) => dedupe.Composed(pid);

    private TraceEventSession? session;
    private volatile bool disposed;
    private int restarts;
    // Iniciar, reiniciar e parar passam por aqui: senão um Dispose no meio de um reinício deixava a sessão viva.
    private readonly object gate = new();
    private readonly UnhandledExceptionEventHandler onCrash;
    private readonly EventHandler onExit;

    // Sessão que ficou de pé este tempo é considerada boa: a contagem de reinícios recomeça.
    private const long HealthyMs = 60_000;

    /// <summary>A contagem de reinícios depois de uma queda, conforme quanto tempo a sessão ficou de pé.</summary>
    public static int NextRestartCount(int restarts, long aliveMs) => aliveMs >= HealthyMs ? 1 : restarts + 1;

    /// <summary>Quantas vezes a captura tenta voltar sozinha depois de cair, antes de avisar.</summary>
    public const int MaxRestarts = 3;

    public event Action<int, double>? Present;

    public event Action<string>? Stopped;

    public long LostEvents
    {
        get
        {
            try { return session?.EventsLost ?? 0; }
            catch (Exception) { return 0; }
        }
    }

    public EtwFrameSource()
    {
        // A sessão de captura do Windows vive fora do programa: se o AfsBench cair por um erro, ela é fechada aqui
        // mesmo assim (encerrado à força pelo Gerenciador de Tarefas, a próxima abertura derruba a que sobrou).
        onCrash = (_, _) => Dispose();
        onExit = (_, _) => Dispose();
        AppDomain.CurrentDomain.UnhandledException += onCrash;
        AppDomain.CurrentDomain.ProcessExit += onExit;
    }

    public string? Start()
    {
        lock (gate)
        {
            if (disposed || session is not null)
                return null;
            return StartSession();
        }
    }

    private string? StartSession()
    {
        try
        {
            // Create derruba uma sessão antiga com o mesmo nome (programa fechado à força).
            // Só os eventos de "quadro entregue" (o que descartava eventos era ligar todos os do DXGI, não o tamanho do buffer).
            // Cada evento tem uns 100 bytes: no pior caso (3 programas a 240 quadros por segundo, 3 provedores) são uns
            // 200 KB/s, e o leitor consome em tempo real, então 16 MB dão mais de 1 minuto de folga. Antes eram 64 MB fixos.
            // Se mesmo assim o Windows descartar algum evento, o LostEvents continua contando e avisando.
            var s = new TraceEventSession(SessionName, TraceEventSessionOptions.Create) { StopOnDispose = true, BufferSizeMB = 16 };
            session = s;
            s.EnableProvider(DxgiProvider, TraceEventLevel.Informational, ulong.MaxValue,
                new TraceEventProviderOptions { EventIDsToEnable = [DxgiPresentStart] });
            s.EnableProvider(D3D9Provider, TraceEventLevel.Informational, ulong.MaxValue,
                new TraceEventProviderOptions { EventIDsToEnable = [D3D9PresentStart] });
            s.EnableProvider(DxgKrnlProvider, TraceEventLevel.Informational, DxgKrnlKeywords,
                new TraceEventProviderOptions { EventIDsToEnable = [DxgKrnlPresentInfo, DxgKrnlBlitInfo, DxgKrnlFlipInfo] });
            s.Source.AllEvents += OnEvent;
            new Thread(() => Listen(s)) { IsBackground = true, Name = "ETW quadros" }.Start();
            return null;
        }
        catch (Exception ex)
        {
            session?.Dispose();
            session = null;
            return ex.Message;
        }
    }

    /// <summary>
    /// Escuta até a sessão fechar. Se ela cair sem o AfsBench pedir (erro do Windows, outra ferramenta derrubou), tenta
    /// voltar algumas vezes; não dando, avisa pelo <see cref="Stopped"/> em vez de ficar sem FPS calado.
    /// </summary>
    private void Listen(TraceEventSession s)
    {
        string reason;
        var startedAt = Environment.TickCount64;
        try
        {
            s.Source.Process();
            reason = "a captura do Windows foi fechada";
        }
        catch (Exception ex)
        {
            reason = ex.Message;
        }
        bool retry;
        lock (gate)
        {
            if (disposed)
                return;
            try { s.Dispose(); } catch (Exception) { /* já fechada */ }
            if (ReferenceEquals(session, s))
                session = null;
            restarts = NextRestartCount(restarts, Environment.TickCount64 - startedAt);
            retry = restarts <= MaxRestarts;
        }
        if (retry)
        {
            Thread.Sleep(1000);
            lock (gate)
            {
                if (disposed || session is not null || StartSession() is null)
                    return;
            }
        }
        Stopped?.Invoke(reason);
    }

    private void OnEvent(TraceEvent e)
    {
        var id = (int)e.ID;
        var t = e.TimeStampRelativeMSec;
        if ((e.ProviderGuid == DxgiProvider && id == DxgiPresentStart) || (e.ProviderGuid == D3D9Provider && id == D3D9PresentStart))
        {
            dedupe.ApiPresent(e.ProcessID, t);
            Present?.Invoke(e.ProcessID, t);
        }
        else if (e.ProviderGuid == DxgKrnlProvider)
        {
            if (id == DxgKrnlPresentInfo && dedupe.KernelPresent(e.ProcessID, t))
                Present?.Invoke(e.ProcessID, t);
            else if (id == DxgKrnlBlitInfo)
                dedupe.Blit(e.ProcessID, t);
            else if (id == DxgKrnlFlipInfo)
                dedupe.Flip(e.ProcessID, t);
        }
    }

    public void Dispose()
    {
        AppDomain.CurrentDomain.UnhandledException -= onCrash;
        AppDomain.CurrentDomain.ProcessExit -= onExit;
        lock (gate)
        {
            disposed = true;
            StopSession();
        }
    }

    private void StopSession()
    {
        var s = session;
        session = null;
        if (s is null)
            return;
        try { s.Source.StopProcessing(); }
        catch (Exception) { /* já parada */ }
        try { s.Dispose(); }
        catch (Exception) { /* já fechada */ }
    }
}
