using AfsBench.App.Controls;
using AfsBench.App.Overlay;
using AfsBench.App.Theme;
using AfsBench.App.ViewModels;
using AfsBench.Core.Games;
using AfsBench.Core.Settings;
using Avalonia.Controls;
using Avalonia.Threading;

namespace AfsBench.App.Tests;

/// <summary>Modo leve: configuração, chave do painel, classe da janela, overlay sem redesenho à toa e topo sem exagero.</summary>
public sealed class LightModeTests
{
    [Fact]
    public void LightMode_VemDesligado_ESalvaELe()
    {
        using var temp = new TempPaths();
        var store = new SettingsStore(temp.Paths);
        Assert.False(store.Load().LightMode);
        store.Save(store.Load() with { LightMode = true });
        Assert.True(new SettingsStore(temp.Paths).Load().LightMode);
        Assert.True(new AppSettings { LightMode = true }.Normalize().LightMode);
    }

    [Fact]
    public void Painel_ChaveLiga_NaHora_ESalvaNoAplicar_ECancelarVolta()
    {
        var previews = new List<bool>();
        var saved = new List<AppSettings>();
        var vm = new SettingsPanelViewModel(new AppSettings(), (_, _) => { }, saved.Add) { LightPreview = previews.Add };
        Assert.False(vm.LightMode);
        Assert.Empty(previews);
        vm.LightMode = true;
        Assert.Equal([true], previews);
        vm.ApplyCommand.Execute(null);
        Assert.True(Assert.Single(saved).LightMode);

        previews.Clear();
        var vm2 = new SettingsPanelViewModel(new AppSettings(), (_, _) => { }, saved.Add) { LightPreview = previews.Add };
        vm2.LightMode = true;
        vm2.CancelCommand.Execute(null);
        Assert.Equal([true, false], previews);
        Assert.Single(saved);
    }

    [Fact]
    public Task LightMode_Apply_PoeATiraAClasse_EAvisa() => TileTests.Sessao.Dispatch(() =>
    {
        var janela = new Border();
        var avisos = new List<bool>();
        void Ouvir(bool on) => avisos.Add(on);
        AfsBench.App.Theme.LightMode.Changed += Ouvir;
        try
        {
            AfsBench.App.Theme.LightMode.SetClass(janela, true);
            Assert.Contains("leve", janela.Classes);
            AfsBench.App.Theme.LightMode.SetClass(janela, false);
            Assert.DoesNotContain("leve", janela.Classes);
            AfsBench.App.Theme.LightMode.Apply(true);
            AfsBench.App.Theme.LightMode.Apply(true);
            Assert.True(AfsBench.App.Theme.LightMode.IsOn);
            AfsBench.App.Theme.LightMode.Apply(false);
            Assert.Equal([true, false], avisos);
        }
        finally
        {
            AfsBench.App.Theme.LightMode.Changed -= Ouvir;
            AfsBench.App.Theme.LightMode.Apply(false);
        }
    }, TestContext.Current.CancellationToken);

    [Fact]
    public void Overlay_MesmosValores_NaoAvisaATelaDeNovo()
    {
        var vm = new OverlayViewModel();
        var s = new OverlaySettings();
        var data = OverlayDataBuilder.Sample with { FrameTimes = new double[] { 6, 7, 8 }, CoreLoads = new double[] { 10, 20 } };
        vm.Apply(data, s);
        var mudou = new List<string?>();
        // O histórico de 30 s cresce a cada leitura de propósito (o mini gráfico anda); o resto não pode mudar.
        vm.PropertyChanged += (_, e) => { if (e.PropertyName is not null && !e.PropertyName.EndsWith("History")) mudou.Add(e.PropertyName); };
        // Listas novas (outra instância) com os mesmos valores, como a leitura de cada meio segundo traz.
        vm.Apply(data with { FrameTimes = new double[] { 6, 7, 8 }, CoreLoads = new double[] { 10, 20 } }, s);
        Assert.Empty(mudou);
        vm.Apply(data with { FrameTimes = new double[] { 6, 7, 9 } }, s);
        Assert.Contains(nameof(OverlayViewModel.FrameTimes), mudou);
    }

    [Fact]
    public void Overlay_ModoLeve_VentoinhaParada()
    {
        var vm = new OverlayViewModel();
        Assert.True(vm.FanAnimated);
        vm.LightMode = true;
        Assert.False(vm.FanAnimated);
    }

    [Fact]
    public void ThrottledQuery_ConsultaUmaVezPorPrazo_MudaChave_EInvalida()
    {
        var agora = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var consultas = 0;
        var q = new ThrottledQuery<int, int>(TimeSpan.FromSeconds(1), () => agora);
        int Consulta(int k) { consultas++; return k * 10; }
        Assert.Equal(10, q.Get(1, Consulta));
        agora += TimeSpan.FromMilliseconds(500);
        Assert.Equal(10, q.Get(1, Consulta));
        Assert.Equal(1, consultas);
        Assert.Equal(20, q.Get(2, Consulta)); // chave nova
        agora += TimeSpan.FromSeconds(1.1);
        q.Get(2, Consulta); // prazo vencido
        Assert.Equal(3, consultas);
        q.Invalidate();
        q.Get(2, Consulta);
        Assert.Equal(4, consultas);
    }

    [Fact]
    public void TopmostGuard_SoPedeOTopoQuandoPerdeu_OuForcado()
    {
        var topo = true;
        var pedidos = 0;
        var g = new TopmostGuard(_ => topo, _ => pedidos++);
        for (var i = 0; i < 10; i++)
            Assert.False(g.Check(1));
        Assert.Equal(0, pedidos);
        topo = false;
        Assert.True(g.Check(1));
        Assert.Equal(1, pedidos);
        g.Force(1);
        Assert.Equal(2, pedidos);
    }

    [Fact]
    public async Task Biblioteca_CartaoQueSai_SoltaAImagem_ECacheTemLimite()
    {
        var abertas = 0;
        var jogos = Enumerable.Range(0, 100).Select(i => new LibraryGame($@"C:\J\{i}", $"Jogo {i}", "Steam", $"steam://rungameid/{i}")).ToList();
        var vm = new LibraryViewModel(() => jogos, () => [], _ => null)
        {
            LoadArt = _ => { Interlocked.Increment(ref abertas); return new GameArtImage(new GamesViewModelTests.FakeImage(), true); },
        };
        await vm.RefreshAsync();
        Assert.Equal(0, abertas); // nada é aberto até um cartão aparecer
        var linhas = vm.Games.ToList();
        foreach (var r in linhas.Take(10))
            vm.CardShown(r);
        for (var i = 0; i < 2000 && (abertas < 10 || linhas.Take(10).Any(r => r.Art is null)); i++) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(5); }
        Assert.Equal(10, abertas);
        Assert.Equal(10, vm.ShownCount);
        foreach (var r in linhas.Take(10))
            vm.CardHidden(r);
        Assert.All(linhas.Take(10), r => Assert.Null(r.Art));
        Assert.Equal(0, vm.ShownCount);
        // Passar por todos os jogos não enche a memória: no máximo os que estão na tela mais a folga.
        foreach (var r in linhas)
        {
            vm.ArtFor(r.Name);
            Assert.True(vm.CachedArtCount <= LibraryViewModel.ArtCacheExtra);
        }
    }

    [Fact]
    public Task VirtualGrid_CriaSoOsCartoesVisiveis() => TileTests.Sessao.Dispatch(() =>
    {
        var itens = new System.Collections.ObjectModel.ObservableCollection<object>(Enumerable.Range(0, 500).Select(i => (object)$"item {i}"));
        var grade = new VirtualGrid { ItemsSource = itens, MinItemWidth = 100, MinItemHeight = 150 };
        grade.DataTemplates.Add(new Avalonia.Controls.Templates.FuncDataTemplate<string>((s, _) => new TextBlock { Text = s }));
        var rolagem = new ScrollViewer { Content = grade };
        var janela = new Window { Width = 800, Height = 600, Content = rolagem };
        janela.Show();
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        Assert.Equal(8, grade.Columns);
        Assert.InRange(grade.RealizedCount, 8, 100);
        rolagem.Offset = new Avalonia.Vector(0, 5000);
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        Assert.InRange(grade.RealizedCount, 8, 100);
        janela.Close();
    }, TestContext.Current.CancellationToken);
}
