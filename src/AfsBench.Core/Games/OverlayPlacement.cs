using AfsBench.Core.Settings;

namespace AfsBench.Core.Games;

public readonly record struct PixelRect(int X, int Y, int Width, int Height);

/// <summary>Onde o overlay fica na área útil do monitor do jogo (sem cobrir a barra de tarefas).</summary>
public static class OverlayPlacement
{
    public const int Margin = 24;

    public static (int X, int Y) Position(PixelRect workArea, int width, int height, OverlayCorner corner, int margin = Margin)
    {
        var left = workArea.X + margin;
        var right = workArea.X + workArea.Width - margin - width;
        var center = workArea.X + (workArea.Width - width) / 2;
        var top = workArea.Y + margin;
        var bottom = workArea.Y + workArea.Height - margin - height;
        var middle = workArea.Y + (workArea.Height - height) / 2;

        var (x, y) = corner switch
        {
            OverlayCorner.SuperiorEsquerdo => (left, top),
            OverlayCorner.SuperiorDireito => (right, top),
            OverlayCorner.InferiorEsquerdo => (left, bottom),
            OverlayCorner.InferiorDireito => (right, bottom),
            OverlayCorner.TopoCentro => (center, top),
            OverlayCorner.MeioEsquerdo => (left, middle),
            OverlayCorner.MeioDireito => (right, middle),
            _ => (center, bottom),
        };
        // Nunca sai da área: se não couber com margem, encosta na borda.
        x = Math.Max(workArea.X, Math.Min(x, workArea.X + workArea.Width - width));
        y = Math.Max(workArea.Y, Math.Min(y, workArea.Y + workArea.Height - height));
        return (x, y);
    }
}
