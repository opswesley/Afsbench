using AfsBench.App.Controls;
using AfsBench.Core.Settings;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AfsBench.App.Tests;

[Collection("Headless")]
public sealed class MonitorPositionPickerTests
{
    [Fact]
    public Task Seletor_TemOitoPontos_ClicarEscolhe_TecladoAnda() => TileTests.Sessao.Dispatch(() =>
    {
        var picker = new MonitorPositionPicker();
        var janela = new Window { Content = picker, Width = 300, Height = 220 };
        janela.Show();
        Dispatcher.UIThread.RunJobs();

        // 8 pontos, todos os valores do enum menos nenhum extra, sem ponto no centro.
        Assert.Equal(8, picker.Spots.Count);
        Assert.Equal(Enum.GetValues<OverlayCorner>().Order(), picker.Spots.Select(s => (OverlayCorner)s.Tag!).Order());
        Assert.Equal(8, picker.Spots.Select(s => ToolTip.GetTip(s)).Distinct().Count());
        Assert.Equal("Meio, na esquerda", ToolTip.GetTip(picker.Spots.First(s => (OverlayCorner)s.Tag! == OverlayCorner.MeioEsquerdo)));
        var tela = new Rect(14, 8, 192, 108);
        Assert.All(picker.Spots, s => Assert.True(tela.Contains(s.Bounds), "ponto fora da tela do monitor"));
        Assert.DoesNotContain(picker.Spots, s => s.Bounds.Contains(tela.Center));

        // Começa no padrão (canto superior direito): só ele está marcado, com a cor de destaque.
        Assert.Equal(OverlayCorner.SuperiorDireito, picker.Value);
        Assert.Equal([OverlayCorner.SuperiorDireito], Marcados(picker));
        Assert.Same(Brushes.Cyan, Ponto(picker, OverlayCorner.SuperiorDireito).Background);
        Assert.NotSame(Brushes.Cyan, Ponto(picker, OverlayCorner.InferiorEsquerdo).Background);

        // Clique no meio da esquerda: a propriedade muda e a marca anda junto.
        var alvo = Ponto(picker, OverlayCorner.MeioEsquerdo);
        var p = alvo.TranslatePoint(new Point(alvo.Bounds.Width / 2, alvo.Bounds.Height / 2), janela)!.Value;
        janela.MouseDown(p, MouseButton.Left);
        janela.MouseUp(p, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(OverlayCorner.MeioEsquerdo, picker.Value);
        Assert.Equal([OverlayCorner.MeioEsquerdo], Marcados(picker));
        Assert.Same(Brushes.Cyan, alvo.Background);
        Assert.Equal("Meio, na esquerda", picker.GetVisualDescendants().OfType<TextBlock>().First(n => n.Name == "Legenda").Text);

        // Ligação de fora: mudar a propriedade atualiza o desenho.
        picker.Value = OverlayCorner.BaseCentro;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal([OverlayCorner.BaseCentro], Marcados(picker));

        // Teclado: seta para a esquerda anda o foco até o canto, Espaço escolhe.
        picker.Focus();
        Dispatcher.UIThread.RunJobs();
        janela.KeyPressQwerty(PhysicalKey.ArrowLeft, RawInputModifiers.None);
        janela.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(OverlayCorner.InferiorEsquerdo, picker.Value);
        janela.KeyPressQwerty(PhysicalKey.ArrowUp, RawInputModifiers.None);
        janela.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(OverlayCorner.MeioEsquerdo, picker.Value);
        janela.Close();
    }, TestContext.Current.CancellationToken);

    private static Border Ponto(MonitorPositionPicker p, OverlayCorner c) => p.Spots.First(s => (OverlayCorner)s.Tag! == c);

    private static List<OverlayCorner> Marcados(MonitorPositionPicker p) =>
        [.. p.Spots.Where(s => s.Classes.Contains("sel")).Select(s => (OverlayCorner)s.Tag!)];
}
