using System.Globalization;
using AfsBench.Core.Games;
using AfsBench.Core.Settings;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AfsBench.App.ViewModels;

/// <summary>Textos, barras e cores do overlay. Ausente vira "-" (nunca 0). Atualizado 2 vezes por segundo.</summary>
public sealed partial class OverlayViewModel : ObservableObject
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    private const string Dash = "-";
    // Pincéis de cada instância (não estáticos): um pincel é preso à thread que o criou, e o overlay e a miniatura
    // nascem em threads diferentes (a tela, os testes).
    private readonly IBrush warningRed = new SolidColorBrush(Color.Parse("#FF4F6A"));
    private readonly IBrush warningAmber = new SolidColorBrush(Color.Parse("#FFB020"));

    [ObservableProperty] public partial string GpuName { get; private set; } = "GPU";
    [ObservableProperty] public partial string CpuName { get; private set; } = "CPU";
    [ObservableProperty] public partial string Fps { get; private set; } = Dash;
    [ObservableProperty] public partial string FrameTime { get; private set; } = Dash;
    [ObservableProperty] public partial string Min { get; private set; } = Dash;
    [ObservableProperty] public partial string Average { get; private set; } = Dash;
    [ObservableProperty] public partial string Max { get; private set; } = Dash;
    [ObservableProperty] public partial string Low { get; private set; } = Dash;
    /// <summary>0,1% low (as engasgadas mais fortes).</summary>
    [ObservableProperty] public partial string PointOneLow { get; private set; } = Dash;
    [ObservableProperty] public partial string GpuTemp { get; private set; } = Dash;
    [ObservableProperty] public partial string GpuLoad { get; private set; } = Dash;
    [ObservableProperty] public partial string GpuPower { get; private set; } = Dash;
    [ObservableProperty] public partial string GpuClock { get; private set; } = Dash;
    [ObservableProperty] public partial string CpuTemp { get; private set; } = Dash;
    [ObservableProperty] public partial string CpuLoad { get; private set; } = Dash;
    [ObservableProperty] public partial string CpuClock { get; private set; } = Dash;
    [ObservableProperty] public partial string Ram { get; private set; } = Dash;
    [ObservableProperty] public partial string Vram { get; private set; } = Dash;
    /// <summary>" / 8 GB" com o total da placa, ou só " GB".</summary>
    [ObservableProperty] public partial string VramUnit { get; private set; } = " GB";
    /// <summary>Ponto mais quente da GPU, quando a placa informa.</summary>
    [ObservableProperty] public partial string? GpuHotspot { get; private set; }
    [ObservableProperty] public partial string FanText { get; private set; } = Dash;
    [ObservableProperty] public partial string FanUnit { get; private set; } = "";
    [ObservableProperty] public partial string RamPercent { get; private set; } = Dash;
    [ObservableProperty] public partial string? RecordingText { get; private set; }
    [ObservableProperty] public partial string GameTitle { get; private set; } = "";
    [ObservableProperty] public partial string? WarningTitle { get; private set; }
    [ObservableProperty] public partial string? WarningDetail { get; private set; }
    [ObservableProperty] public partial bool HasWarning { get; private set; }
    [ObservableProperty] public partial bool NoWarning { get; private set; } = true;
    [ObservableProperty] public partial IBrush WarningBrush { get; private set; }
    [ObservableProperty] public partial IReadOnlyList<double> FrameTimes { get; private set; } = [];
    [ObservableProperty] public partial IReadOnlyList<double> CoreLoads { get; private set; } = [];

    // Histórico dos últimos 30 s (uma leitura a cada 0,5 s, no máximo 60 pontos) para os mini gráficos dos modelos.
    // Leituras ausentes não entram (nunca viram zero). Do mais antigo para o mais novo.
    public const int HistoryLength = 60;
    private readonly Queue<double>[] histories = [.. Enumerable.Range(0, 6).Select(_ => new Queue<double>(HistoryLength))];
    [ObservableProperty] public partial IReadOnlyList<double> FpsHistory { get; private set; } = [];
    [ObservableProperty] public partial IReadOnlyList<double> GpuTempHistory { get; private set; } = [];
    [ObservableProperty] public partial IReadOnlyList<double> GpuLoadHistory { get; private set; } = [];
    [ObservableProperty] public partial IReadOnlyList<double> CpuLoadHistory { get; private set; } = [];
    [ObservableProperty] public partial IReadOnlyList<double> GpuPowerHistory { get; private set; } = [];
    [ObservableProperty] public partial IReadOnlyList<double> VramHistory { get; private set; } = [];
    [ObservableProperty] public partial string Resolution { get; private set; } = "";
    /// <summary>Configuração gráfica que o usuário escreveu para o jogo aberto (Jogos > Agora). Vazia se não escreveu.</summary>
    [ObservableProperty] public partial string GraphicsNote { get; set; } = "";
    /// <summary>Linhas do modelo personalizado (só os itens que o usuário marcou).</summary>
    [ObservableProperty] public partial IReadOnlyList<OverlayLine> CustomLines { get; private set; } = [];
    [ObservableProperty] public partial bool CustomGraph { get; private set; }

    [ObservableProperty] public partial double FpsFraction { get; private set; }
    [ObservableProperty] public partial double AverageOfMax { get; private set; }
    [ObservableProperty] public partial double MinOfMax { get; private set; }
    [ObservableProperty] public partial double LowOfMax { get; private set; }
    [ObservableProperty] public partial double GpuLoadFraction { get; private set; }
    [ObservableProperty] public partial double GpuTempFraction { get; private set; }
    [ObservableProperty] public partial double CpuLoadFraction { get; private set; }
    [ObservableProperty] public partial double CpuTempFraction { get; private set; }
    [ObservableProperty] public partial double RamFraction { get; private set; }

    [ObservableProperty] public partial string Style { get; private set; } = "vidro";
    [ObservableProperty] public partial IBrush Accent { get; private set; } = new SolidColorBrush(Color.Parse(OverlaySettings.DefaultAccent));
    [ObservableProperty] public partial IBrush AccentGlow { get; private set; } = new SolidColorBrush(Color.Parse(OverlaySettings.DefaultAccent), 0.4);
    [ObservableProperty] public partial Color AccentColor { get; private set; } = Color.Parse(OverlaySettings.DefaultAccent);
    [ObservableProperty] public partial double Scale { get; private set; } = 1;
    [ObservableProperty] public partial double FanTargetRpm { get; private set; }
    [ObservableProperty] public partial bool ShowFans { get; private set; } = true;

    /// <summary>Os modelos novos mostram o nome do jogo e o logo só se estas duas estiverem ligadas (Jogos > Overlay).</summary>
    [ObservableProperty] public partial bool ShowGameName { get; private set; } = true;
    [ObservableProperty] public partial bool ShowLogo { get; private set; } = true;

    /// <summary>Modo leve: sem brilho nos números, sem sombras e com a ventoinha parada.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FanAnimated))]
    public partial bool LightMode { get; set; }

    /// <summary>A ventoinha desenhada gira (fora do modo leve).</summary>
    public bool FanAnimated => !LightMode;

    private string accentHex = OverlaySettings.DefaultAccent;

    public OverlayViewModel() => WarningBrush = warningAmber;

    public void Apply(OverlayData d, OverlaySettings s)
    {
        GpuName = d.GpuName;
        CpuName = d.CpuName;
        Fps = Whole(d.Fps);
        FrameTime = d.FrameTimeMs is { } ft ? ft.ToString("0.0", PtBr) + " ms" : Dash;
        Min = Whole(d.Stats?.Min);
        Average = Whole(d.Stats?.Average);
        Max = Whole(d.Stats?.Max);
        Low = Whole(d.Stats?.OnePercentLow);
        PointOneLow = Whole(d.Stats?.PointOnePercentLow);
        FpsHistory = Push(0, d.Fps);
        GpuTempHistory = Push(1, d.GpuTemp);
        GpuLoadHistory = Push(2, d.GpuLoad);
        CpuLoadHistory = Push(3, d.CpuLoad);
        GpuPowerHistory = Push(4, d.GpuPower);
        VramHistory = Push(5, d.VramUsedGb);
        GpuTemp = Whole(d.GpuTemp);
        GpuLoad = Whole(d.GpuLoad);
        GpuPower = Whole(d.GpuPower);
        GpuClock = Whole(d.GpuClock);
        CpuTemp = Whole(d.CpuTemp);
        CpuLoad = Whole(d.CpuLoad);
        CpuClock = OneDecimal(d.CpuClockGhz);
        Ram = OneDecimal(d.RamUsedGb);
        Vram = OneDecimal(d.VramUsedGb);
        VramUnit = d.VramTotalGb is { } total && double.IsFinite(total) && total > 0 ? $" / {Math.Round(total).ToString("0", PtBr)} GB" : " GB";
        GpuHotspot = d.GpuHotspot is { } hs && double.IsFinite(hs) ? Whole(hs) : null;
        RamPercent = Whole(d.RamLoad);
        GameTitle = d.Game?.Name.ToUpperInvariant() ?? "";
        WarningTitle = d.Warning?.Title;
        WarningDetail = d.Warning?.Detail;
        HasWarning = d.Warning is not null;
        NoWarning = d.Warning is null;
        WarningBrush = d.Warning is { IsThermal: true } ? warningRed : warningAmber;
        // Listas novas a cada leitura avisariam a tela (e redesenhariam o gráfico) mesmo com os mesmos valores.
        var frameTimes = d.FrameTimes ?? [];
        if (!FrameTimes.SequenceEqual(frameTimes))
            FrameTimes = frameTimes;
        var coreLoads = d.CoreLoads ?? [];
        if (!CoreLoads.SequenceEqual(coreLoads))
            CoreLoads = coreLoads;
        Resolution = d.Game is { Width: { } w, Height: { } h } g ? $"{w}×{h}" + (g.RefreshHz is { } hz ? $" · {hz} HZ" : "") : "";
        RecordingText = d.Recording is { } t ? $"● Gravando {(int)t.TotalMinutes:00}:{t.Seconds:00}" : null;
        if (s.Style == "personalizado")
        {
            var lines = OverlayLines.Build(d, s.CustomItems, DateTime.Now);
            if (!CustomLines.SequenceEqual(lines))
                CustomLines = lines;
            CustomGraph = s.CustomItems.Contains("graph");
        }

        FpsFraction = Fraction(d.Fps, 240);
        var top = d.Stats is { Max: > 0 } st ? st.Max : 1;
        AverageOfMax = Fraction(d.Stats?.Average, top);
        MinOfMax = Fraction(d.Stats?.Min, top);
        LowOfMax = Fraction(d.Stats?.OnePercentLow, top);
        GpuLoadFraction = Fraction(d.GpuLoad, 100);
        GpuTempFraction = Fraction(d.GpuTemp, 100);
        CpuLoadFraction = Fraction(d.CpuLoad, 100);
        CpuTempFraction = Fraction(d.CpuTemp, 100);
        RamFraction = Fraction(d.RamLoad, 100);

        var auto = s.Fans == FanMode.Automatico && FanAnimator.HasSensor(d.FanRpm, d.FanPercent);
        FanTargetRpm = FanAnimator.Target(s.Fans, d.FanRpm, d.FanPercent, s.ManualFanPercent);
        ShowFans = s.Fans != FanMode.Desligado;
        FanText = s.Fans == FanMode.Desligado ? "PARADA"
            : !auto ? (s.ManualFanPercent == 0 ? "PARADA" : "GIRANDO")
            : d.FanRpm is { } rpm ? (rpm < 1 ? "PARADA" : Whole(rpm))
            : d.FanPercent is { } p ? (p < 1 ? "PARADA" : Whole(p) + "%")
            : Dash;
        FanUnit = FanText.All(char.IsDigit) ? "RPM" : "";

        ShowGameName = s.ShowGameName;
        ShowLogo = s.ShowLogo;
        Style = s.Style;
        Scale = s.Scale;
        if (s.Accent != accentHex)
        {
            accentHex = s.Accent;
            var c = Color.Parse(s.Accent);
            Accent = new SolidColorBrush(c);
            AccentGlow = new SolidColorBrush(c, 0.4);
            AccentColor = c;
        }
    }

    /// <summary>Põe a leitura no histórico (se houver) e devolve uma cópia dele para a tela.</summary>
    private IReadOnlyList<double> Push(int which, double? value)
    {
        var q = histories[which];
        if (value is { } v && double.IsFinite(v))
        {
            if (q.Count >= HistoryLength)
                q.Dequeue();
            q.Enqueue(v);
        }
        return [.. q];
    }

    private static string Whole(double? v) => v is { } x && double.IsFinite(x) ? Math.Round(x).ToString("0", PtBr) : Dash;
    private static string OneDecimal(double? v) => v is { } x && double.IsFinite(x) ? x.ToString("0.0", PtBr) : Dash;
    private static double Fraction(double? v, double max) => v is { } x && double.IsFinite(x) ? Math.Clamp(x / max, 0, 1) : 0;
}
