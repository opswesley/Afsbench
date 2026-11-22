using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AfsBench.App.Controls;

namespace AfsBench.App.Tests;

public class TestApp : Application
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<TestApp>().UseHeadless(new AvaloniaHeadlessPlatformOptions());

    public override void Initialize()
    {
        Resources["Afs.Card"] = Brushes.Black;
        Resources["Afs.Text"] = Brushes.White;
        Resources["Afs.Muted"] = Brushes.Gray;
        Resources["Afs.AccentA"] = Brushes.Cyan;
        Resources["Afs.Font"] = FontFamily.Default;
        Resources.MergedDictionaries.Add(new ResourceInclude(new Uri("avares://AfsBench/Controls/Tile.axaml"))
        {
            Source = new Uri("avares://AfsBench/Controls/Tile.axaml")
        });
    }
}

[Collection("Headless")]
public class TileTests
{
    private static readonly HeadlessUnitTestSession Sessao = HeadlessUnitTestSession.StartNew(typeof(TestApp));

    private static T Achar<T>(Tile t, string nome) where T : Control =>
        t.GetVisualDescendants().OfType<T>().First(c => c.Name == nome);

    private static Tile Montar(Action<Tile> config)
    {
        var tile = new Tile { Title = "FPS" };
        config(tile);
        var janela = new Window { Content = tile, Width = 400, Height = 400 };
        janela.Show();
        Dispatcher.UIThread.RunJobs();
        return tile;
    }

    // Um único Dispatch para os três cenários: a sessão headless não gosta de várias chamadas vindas de threads
    // diferentes do xunit.
    [Fact]
    public Task Template_MostraSemLeituraENumeroELinhaConformeOEstado() => Sessao.Dispatch(() =>
    {
        // Sem leitura: texto aparece, número e unidade somem, sem linha.
        var vazio = Montar(t => { t.Value = null; t.Unit = "fps"; });
        Assert.True(Achar<TextBlock>(vazio, "PART_NoRead").IsVisible);
        Assert.False(Achar<TextBlock>(vazio, "PART_Value").IsVisible);
        Assert.False(Achar<TextBlock>(vazio, "PART_Unit").IsVisible);
        Assert.False(Achar<SparkLine>(vazio, "PART_Spark").IsVisible);
        Assert.False(Achar<TextBlock>(vazio, "PART_Label").IsVisible);

        // Com valor: número aparece e "sem leitura" some.
        var comValor = Montar(t => t.Value = "120");
        Assert.False(Achar<TextBlock>(comValor, "PART_NoRead").IsVisible);
        Assert.True(Achar<TextBlock>(comValor, "PART_Value").IsVisible);

        // Com linha: a linha e o rótulo "último minuto" aparecem.
        var comSpark = Montar(t => { t.Value = "120"; t.Spark = new double?[] { 1, 2, 3 }; });
        Assert.True(Achar<SparkLine>(comSpark, "PART_Spark").IsVisible);
        Assert.True(Achar<TextBlock>(comSpark, "PART_Label").IsVisible);
    }, TestContext.Current.CancellationToken);
}
