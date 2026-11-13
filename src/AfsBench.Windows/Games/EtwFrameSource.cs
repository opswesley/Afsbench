// Adaptado de ResetExplode (MIT): FrameMonitor.cs
using AfsBench.Core.Games;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Session;

namespace AfsBench.Windows.Games;

/// <summary>
/// Quadros de qualquer programa sem injetar nada, como o PresentMon: escuta pelo ETW os eventos "Present"
/// que o Windows emite a cada quadro entregue por DXGI (DirectX 10/11/12) e Direct3D 9.
/// Vulkan/OpenGL só aparecem quando apresentam por DXGI (comum em drivers recentes, não garantido).
/// Precisa de administrador.
/// </summary>
public sealed class EtwFrameSource : IFrameSource
{
    private const string SessionName = "AfsBench-Quadros";
    private static readonly Guid DxgiProvider = new("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
    private static readonly Guid D3D9Provider = new("783ACA0A-790E-4D7F-8451-AA850511C6B9");
    private const int DxgiPresentStart = 42, D3D9PresentStart = 1;

    private TraceEventSession? session;
    private Thread? thread;

    public event Action<int, double>? Present;

    public string? Start()
    {
        if (thread is { IsAlive: true })
            return null;
        try
        {
            // Create derruba uma sessão antiga com o mesmo nome (programa fechado à força).
            session = new TraceEventSession(SessionName, TraceEventSessionOptions.Create) { StopOnDispose = true };
            session.EnableProvider(DxgiProvider, TraceEventLevel.Informational);
            session.EnableProvider(D3D9Provider, TraceEventLevel.Informational);
            session.Source.AllEvents += OnEvent;
            var s = session;
            thread = new Thread(() =>
            {
                try { s.Source.Process(); }
                catch (Exception) { /* sessão fechada: nada a fazer */ }
            }) { IsBackground = true, Name = "ETW quadros" };
            thread.Start();
            return null;
        }
        catch (Exception ex)
        {
            session?.Dispose();
            session = null;
            return ex.Message;
        }
    }

    private void OnEvent(TraceEvent e)
    {
        var id = (int)e.ID;
        if ((e.ProviderGuid == DxgiProvider && id == DxgiPresentStart) || (e.ProviderGuid == D3D9Provider && id == D3D9PresentStart))
            Present?.Invoke(e.ProcessID, e.TimeStampRelativeMSec);
    }

    public void Dispose()
    {
        try { session?.Source.StopProcessing(); }
        catch (Exception) { /* já parada */ }
        session?.Dispose();
        session = null;
    }
}
