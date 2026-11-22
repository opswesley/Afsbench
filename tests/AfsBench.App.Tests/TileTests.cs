using System.Collections;
using System.Collections.Specialized;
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
    // Skia de verdade (e não o desenho falso do headless) para os testes dos desenhos poderem conferir pixels.
    // O HeadlessWarmup abre a sessão antes de tudo, senão a montagem do app falha de vez em quando.
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<TestApp>().UseSkia().UseHarfBuzz()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    public override void Initialize()
    {
        Resources["Afs.Card"] = Brushes.Black;
        Resources["Afs.CardSolid"] = Brushes.Black;
        Resources["Afs.Text"] = Brushes.White;
        Resources["Afs.Muted"] = Brushes.Gray;
        Resources["Afs.AccentA"] = Brushes.Cyan;
        Resources["Afs.Font"] = FontFamily.Default;
        Resources.MergedDictionaries.Add(new ResourceInclude(new Uri("avares://AfsBench/Controls/Tile.axaml"))
        {
            Source = new Uri("avares://AfsBench/Controls/Tile.axaml")
        });
        Resources.MergedDictionaries.Add(new ResourceInclude(new Uri("avares://AfsBench/Controls/Drawer.axaml"))
        {
            Source = new Uri("avares://AfsBench/Controls/Drawer.axaml")
        });
    }
}

[Collection("Headless")]
public class TileTests
{
    // A mesma sessão serve as outras classes headless (a gaveta, por exemplo).
    internal static readonly HeadlessUnitTestSession Sessao = HeadlessUnitTestSession.StartNew(typeof(TestApp));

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
    private static void Template_MostraSemLeituraENumeroELinhaConformeOEstado()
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
    }

    private sealed class ListaContada : IReadOnlyList<double?>, INotifyCollectionChanged
    {
        public int Assinantes { get; private set; }
        private NotifyCollectionChangedEventHandler? _h;
        public event NotifyCollectionChangedEventHandler? CollectionChanged
        {
            add { _h += value; Assinantes++; }
            remove { _h -= value; Assinantes--; }
        }
        public int Count => 3;
        public double? this[int index] => 1;
        public IEnumerator<double?> GetEnumerator() { yield return 1; yield return 2; yield return 3; }
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private static void SparkLine_SoliraAListaAoSairDaTela()
    {
        var lista = new ListaContada();
        var linha = new SparkLine { Values = lista };
        Assert.Equal(0, lista.Assinantes); // fora da tela ainda não escuta

        var janela = new Window { Content = linha, Width = 200, Height = 100 };
        janela.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, lista.Assinantes);

        janela.Content = null; // sai da árvore visual
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(0, lista.Assinantes);
        Assert.Equal(0, linha.AssinaturasAtivas);
    }

    [Fact]
    public Task Quadro_E_Linha_NaTelaHeadless() => Sessao.Dispatch(() =>
    {
        Template_MostraSemLeituraENumeroELinhaConformeOEstado();
        SparkLine_SoliraAListaAoSairDaTela();
    }, TestContext.Current.CancellationToken);
}
