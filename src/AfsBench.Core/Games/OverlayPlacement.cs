using AfsBench.Core.Settings;

namespace AfsBench.Core.Games;

public readonly record struct PixelRect(int X, int Y, int Width, int Height);

/// <summary>Onde o overlay fica na área útil do monitor do jogo (sem cobrir a barra de tarefas).</summary>
public static class OverlayPlacement
{
    public const int Margin = 24;

    public static (int X, int Y) Position(PixelRect workArea, int width, int height, OverlayCorner corner)
    {
        var left = workArea.X + Margin;
        var right = workArea.X + workArea.Width - Margin - width;
        var center = workArea.X + (workArea.Width - width) / 2;
        var top = workArea.Y + Margin;
        var bottom = workArea.Y + workArea.Height - Margin - height;

        var (x, y) = corner switch
        {
            OverlayCorner.SuperiorEsquerdo => (left, top),
            OverlayCorner.SuperiorDireito => (right, top),
            OverlayCorner.InferiorEsquerdo => (left, bottom),
            OverlayCorner.InferiorDireito => (right, bottom),
            OverlayCorner.TopoCentro => (center, top),
            _ => (center, bottom),
        };
        // Nunca sai da área: se não couber com margem, encosta na borda.
        x = Math.Max(workArea.X, Math.Min(x, workArea.X + workArea.Width - width));
        y = Math.Max(workArea.Y, Math.Min(y, workArea.Y + workArea.Height - height));
        return (x, y);
    }
}
