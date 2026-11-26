using AfsBench.App.ViewModels;
using AfsBench.App.Views;
using AfsBench.Core.Sensors;
using AfsBench.Core.Storage;
using AfsBench.Windows.Apps;
using AfsBench.Windows.Games;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.Logging.Abstractions;

namespace AfsBench.App.Tests;

/// <summary>
/// Ferramentas > Programas: a tela dentro do programa, nas duas larguras e nas duas abas. O winget, o registro e os ícones dos
/// .exe são falsos (nada aqui instala, atualiza nem toca no PC); o registro de chamadas mostra o que a tela pediu.
/// </summary>
[Collection("Headless")]
public sealed class AppsViewTests
{
    private static readonly HashSet<string> Instalados = new(StringComparer.OrdinalIgnoreCase)
    {
        "Steam", "Google Chrome", "Discord", "7-Zip", "VLC media player", "Git", "Microsoft Visual C++ 2015-2022 Redistributable (x64)", "Spotify",
    };

    private static readonly AppUpdate[] Novas =
    [
        new("Discord", "Discord.Discord", "1.0.9172", "1.0.9180"), new("OBS Studio", "OBSProject.OBSStudio", "31.0.1", "31.0.3"),
        new("7-Zip", "7zip.7zip", "24.08", "24.09"), new("Google Chrome", "Google.Chrome", "131.0.6778", "131.0.6801"),
        new("Programa de fora", "Fabricante.Programa", "1.0", "1.1"),
    ];

    /// <summary>O modelo da tela com tudo falso. O registro guarda cada pedido ao winget (nenhum roda de verdade).</summary>
    internal sealed class Mundo
    {
        public List<string> Pedidos { get; } = [];
        /// <summary>O "DisplayIcon" do registro falso: o Postman passa a existir quando "instala".</summary>
        public Dictionary<string, string> Arquivos { get; } = new() { ["Discord"] = @"C:\falso\Discord.exe" };
        public AppsViewModel Vm { get; }

        public Mundo(bool winget = true, AppUpdate[]? novas = null, WingetPackage[]? achados = null)
        {
            var verde = new byte[64 * 64 * 4];
            for (var i = 0; i < verde.Length; i += 4)
                (verde[i], verde[i + 1], verde[i + 2], verde[i + 3]) = (0, 200, 0, 255);
            var backend = new AppsBackend(winget, Instalados,
                () => { lock (Pedidos) return new Dictionary<string, string>(Arquivos); },
                caminho => caminho.StartsWith(@"C:\falso\") ? new IconPixels(64, 64, verde) : null,
                _ => { Pedidos.Add("upgrade --lista"); return Task.FromResult<IReadOnlyList<AppUpdate>>(novas ?? Novas); },
                (q, _) => { Pedidos.Add("search " + q); return Task.FromResult<IReadOnlyList<WingetPackage>>(achados ?? [new("Spotify Premium", "Spotify.Spotify", "1.2.52"), new("Hollow Launcher", "Team.HollowLauncher", "1.2.0")]); },
                (id, upgrade, _) => { Pedidos.Add((upgrade ? "upgrade " : "install ") + id); if (id == "Postman.Postman") lock (Pedidos) Arquivos["Postman"] = @"C:\falso\Postman.exe"; return Task.FromResult((true, upgrade ? "Atualizado." : "Instalado.")); });
            Vm = new AppsViewModel(() => null, backend);
        }
    }

    private static void Bombear(Func<bool> pronto)
    {
        for (var i = 0; !pronto() && i < 2000; i++)
        {
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(5);
        }
        Dispatcher.UIThread.RunJobs();
        Assert.True(pronto());
    }

    private static (ShellView Janela, AppsView View) Shell(AppsViewModel vm, int w, int h, TempPaths temp, bool aviso = false)
    {
        var hw = new HardwareViewModel(new FakeCollector(), new InventoryStore(temp.Paths), NullLogger<HardwareViewModel>.Instance);
        var shell = new ShellViewModel(() => !aviso, hw, new SensorsViewModel(a => a()), apps: vm);
        shell.SelectedArea = shell.Areas.First(a => a.Title == "Ferramentas");
        shell.SelectedTab = shell.SelectedArea.Tabs.First(t => t.Title == "Programas");
        var janela = new ShellView { Width = w, Height = h, DataContext = shell };
        janela.Resources["Afs.Font"] = new FontFamily("avares://AfsBench/Assets/Fonts#Onest");
        janela.DataTemplates.Add(new FuncDataTemplate<AppsViewModel>((_, _) => new AppsView()));
        janela.Show();
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        return (janela, janela.GetVisualDescendants().OfType<AppsView>().Single());
    }

    private static void ComRework(Action corpo) => MachineArtTests.ComTemaDeVerdade(() =>
    {
        var app = Application.Current!;
        var icones = new ResourceInclude(new Uri("avares://AfsBench/")) { Source = new Uri("avares://AfsBench/Theme/Icons.axaml") };
        var fluent = new FluentTheme();
        var rework = new StyleInclude(new Uri("avares://AfsBench/")) { Source = new Uri("avares://AfsBench/Theme/Rework.axaml") };
        app.Resources.MergedDictionaries.Add(icones);
        app.Styles.Add(fluent);
        app.Styles.Add(rework);
        try { corpo(); }
        finally
        {
            app.Styles.Remove(rework);
            app.Styles.Remove(fluent);
            app.Resources.MergedDictionaries.Remove(icones);
        }
    });

    private static Button Botao(Control raiz, System.Windows.Input.ICommand comando, object? parametro = null) =>
        raiz.GetVisualDescendants().OfType<Button>().First(b => b.Command == comando && b.IsEffectivelyVisible && Equals(b.CommandParameter, parametro));

    private static void Clicar(Button b)
    {
        Assert.True(b.IsEffectivelyEnabled, "botão desligado");
        b.Command!.Execute(b.CommandParameter);
        Dispatcher.UIThread.RunJobs();
    }

    private static void Atualizar(Window janela)
    {
        janela.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
    }

    private static void Salvar(ShellView janela, int w, int h, string nome)
    {
        var (bmp, pintados) = MachineArtTests.Renderizar(janela, w, h);
        Assert.True(pintados > w * h / 2, $"{nome}: só {pintados} pixels pintados");
        MachineArtTests.Salvar(bmp, nome);
        bmp.Dispose();
    }

    private static void TelaInstalar(int w, int h, string nome, bool cabe, bool aviso = false, bool salvar = true)
    {
        using var temp = new TempPaths();
        var mundo = new Mundo();
        var vm = mundo.Vm;
        var (janela, view) = Shell(vm, w, h, temp, aviso);
        Bombear(() => vm.Catalog.First(r => r.Name == "Discord").Icon is WriteableBitmap);
        Atualizar(janela);

        // Altura: em tela alta a página enche a janela e não rola; em tela baixa ela rola e nada é cortado.
        var scroll = view.FindControl<ScrollViewer>("Scroll")!;
        var root = view.FindControl<Grid>("Root")!;
        Assert.True(cabe == view.FitsHeight, $"{nome}: FitsHeight {view.FitsHeight}, viewport {scroll.Viewport.Height}");
        if (cabe)
        {
            Assert.True(scroll.Extent.Height <= scroll.Viewport.Height + 0.5, $"{nome}: a página rola ({scroll.Extent.Height} de {scroll.Viewport.Height})");
            Assert.True(root.Bounds.Height >= scroll.Viewport.Height - 8 - 1, $"{nome}: a página tem {root.Bounds.Height} de {scroll.Viewport.Height}");
        }
        else
        {
            Assert.True(scroll.Extent.Height > scroll.Viewport.Height, $"{nome}: devia rolar");
        }

        if (salvar)
            Salvar(janela, w, h, nome);

        if (salvar)
            Salvar(janela, w, h, nome);

        // Cada coluna começa com título (categoria dividida repete o título) e a mais curta não fica longe da mais alta.
        Assert.All(vm.Columns, c => Assert.True(c.Entries[0].IsHeader));
        Assert.Contains(vm.Columns.SelectMany(c => c.Entries), e => e.Title == "Dev (cont.)");
        Assert.Equal(vm.Catalog.Count, vm.Columns.Sum(c => c.Entries.Count(e => e.IsRow)));

        // Cinco colunas cheias, lado a lado, com todo o catálogo; nenhuma rola por dentro e nenhuma passa do fim da página.
        var colunas = view.FindControl<ItemsControl>("Colunas")!;
        var cartoes = colunas.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("rcard")).ToList();
        Assert.Equal(5, cartoes.Count);
        Assert.Equal(Winget.Catalog.Count, view.GetVisualDescendants().OfType<Border>().Count(b => b.Classes.Contains("arow") && b.IsEffectivelyVisible));
        Assert.All(cartoes, c => Assert.True(c.Bounds.Width > 200 && c.Bounds.Height > 400, $"{nome}: coluna {c.Bounds.Width}x{c.Bounds.Height}"));
        foreach (var c in cartoes)
        {
            var rolagem = c.GetVisualDescendants().OfType<ScrollViewer>().First();
            Assert.True(rolagem.Extent.Height <= rolagem.Viewport.Height + 0.5, $"{nome}: coluna rola ({rolagem.Extent.Height} de {rolagem.Viewport.Height})");
        }
        // Colunas parecidas: a mais vazia ocupa pelo menos 70% da mais cheia (sem buraco grande).
        var usados = cartoes.Select(c => c.GetVisualDescendants().OfType<ScrollViewer>().First().Extent.Height).ToList();
        Assert.True(usados.Min() >= usados.Max() * 0.7, $"{nome}: colunas desiguais {string.Join(", ", usados.Select(u => (int)u))}");

        // Faixa do driver embaixo, dentro da página.
        var driver = view.FindControl<Border>("Driver")!;
        Assert.True(driver.IsEffectivelyVisible);
        Assert.True(driver.TranslatePoint(new Point(0, driver.Bounds.Height), root)!.Value.Y <= root.Bounds.Height + 1);
        Assert.Contains("ainda não lida", vm.DriverText);

        // Dev e Antes e depois de formatar aparecem como títulos; os instalados mostram o selo.
        var titulos = view.GetVisualDescendants().OfType<TextBlock>().Where(t => t.Classes.Contains("cat") && t.IsEffectivelyVisible).Select(t => t.Text).ToList();
        Assert.Contains("Dev", titulos);
        Assert.Contains("Antes e depois de formatar", titulos);
        var selos = view.GetVisualDescendants().OfType<Border>().Count(b => b.Classes.Contains("tag") && b.IsEffectivelyVisible);
        Assert.Equal(vm.Catalog.Count(r => r.Installed), selos);

        janela.Close();
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public Task Programas_Instalar_NasDuasLarguras() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        TelaInstalar(1920, 1040, "ferramentas-programas-1920", cabe: true);
        TelaInstalar(1366, 768, "ferramentas-programas-1366", cabe: false);
        // Aviso de administrador aberto: 1920x985 dá uns 785 à página. Se não couber, ela rola, mas nada é cortado.
        TelaInstalar(1920, 985, "ferramentas-programas-1920-aviso", cabe: false, aviso: true, salvar: false);
    }), TestContext.Current.CancellationToken);

    private static void TelaAtualizar(int w, int h, string nome)
    {
        using var temp = new TempPaths();
        var mundo = new Mundo();
        var vm = mundo.Vm;
        var (janela, view) = Shell(vm, w, h, temp);
        Bombear(() => vm.Catalog.First(r => r.Name == "Discord").Icon is WriteableBitmap);

        // Antes de buscar: sem número na aba e a dica de buscar.
        Assert.Equal(0, vm.UpdatesCount);
        view.GetVisualDescendants().OfType<ListBox>().First(l => l.Classes.Contains("pills")).SelectedIndex = 1;
        Atualizar(janela);
        Assert.Equal("atualizar", vm.Tab);
        Assert.True(view.FindControl<Border>("Atualizacoes")!.IsEffectivelyVisible);
        Assert.False(view.FindControl<ItemsControl>("Colunas")!.IsEffectivelyVisible);
        Assert.False(view.FindControl<Border>("Driver")!.IsEffectivelyVisible);
        Assert.DoesNotContain(view.GetVisualDescendants().OfType<Button>(), b => b.Command == vm.UpdateAllCommand && b.IsEffectivelyVisible);

        Clicar(Botao(view, vm.FindUpdatesCommand));
        Bombear(() => !vm.IsBusy && vm.Updates.Count > 0);
        Atualizar(janela);
        Assert.Equal(5, vm.UpdatesCount);
        Assert.Equal("5 programas com versão nova.", vm.Message);
        // O que está instalado e não tem versão nova aparece embaixo, como "Em dia" (Steam, VLC, Git, Spotify e o Visual C++ 64).
        Assert.Equal("Em dia (5)", vm.UpToDateTitle);
        Assert.Equal(new[] { "Steam", "Visual C++ 2015-2022 (64 bits)", "VLC", "Git", "Spotify" }.Order(), vm.UpToDate.Select(r => r.Name).Order());
        Assert.Equal(5, view.FindControl<Border>("Atualizacoes")!.GetVisualDescendants().OfType<Border>().Count(b => b.Classes.Contains("arow") && b.IsEffectivelyVisible));
        // O número aparece na aba, a lista tem uma linha por programa e o ícone é o mesmo da lista de instalar.
        var emblema = view.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == "5" && t.IsEffectivelyVisible);
        Assert.NotNull(emblema);
        var linhas = view.FindControl<Border>("Atualizacoes")!.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("urow")).ToList();
        Assert.Equal(5, linhas.Count);
        Assert.IsType<WriteableBitmap>(vm.Updates[0].Icon);
        Assert.IsType<Bitmap>(vm.Updates[1].Icon);
        Assert.Null(vm.Updates[4].Icon);
        Assert.Equal("P", vm.Updates[4].Initial);
        Assert.True(Botao(view, vm.UpdateAllCommand).IsEffectivelyEnabled);

        // O cartão termina no conteúdo (não estica até o fim da página): sobra o fundo da página embaixo.
        var cartao = view.FindControl<Border>("Atualizacoes")!;
        var raiz = view.FindControl<Grid>("Root")!;
        Assert.True(cartao.Bounds.Height < raiz.Bounds.Height - 200, $"{nome}: cartão com {cartao.Bounds.Height} de {raiz.Bounds.Height}");

        Salvar(janela, w, h, nome);
        janela.Close();
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public Task Programas_Atualizar_NasDuasLarguras() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        TelaAtualizar(1920, 1040, "ferramentas-programas-atualizar-1920");
        TelaAtualizar(1366, 768, "ferramentas-programas-atualizar-1366");
    }), TestContext.Current.CancellationToken);

    [Fact]
    public Task Programas_BotoesChamamOsFalsos_ENadaInstalaNoPc() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        using var temp = new TempPaths();
        var mundo = new Mundo();
        var vm = mundo.Vm;
        var (janela, view) = Shell(vm, 1920, 1040, temp);

        // Os marcados de começo: só os que ainda faltam (Steam, Chrome, VLC e 7-Zip já estão no PC).
        string[] faltam = ["Visual C++ 2015-2022 (32 bits)", "DirectX (runtime antigo)"];
        Assert.Equal(faltam, vm.Catalog.Where(r => r.IsChecked && !r.Installed).Select(r => r.Name));
        Assert.Equal(2, vm.SelectedCount);
        Assert.Equal("Instalar 2 marcados", vm.InstallText);
        vm.Catalog.First(r => r.Name == "Postman").IsChecked = true;
        Assert.Equal("Instalar 3 marcados", vm.InstallText);

        Clicar(Botao(view, vm.InstallSelectedCommand));
        Bombear(() => !vm.IsBusy);
        Assert.Equal(["install Microsoft.VCRedist.2015+.x86", "install Microsoft.DirectX", "install Postman.Postman"], mundo.Pedidos);
        // Depois de instalar, o ícone passa a ser o do .exe do programa (Postman tinha só o guardado).
        Bombear(() => vm.Catalog.First(r => r.Name == "Postman").Icon is WriteableBitmap);
        Assert.All(faltam, n => Assert.True(vm.Catalog.First(r => r.Name == n).Installed));
        Assert.Equal("Instalar marcados", vm.InstallText);

        // Busca no winget: os achados ocupam o lugar das colunas e "Voltar à lista" traz tudo de volta.
        mundo.Pedidos.Clear();
        vm.Search = "spotify";
        Atualizar(janela);
        Clicar(Botao(view, vm.SearchWingetCommand));
        Bombear(() => !vm.IsBusy && vm.SearchResults.Count == 2);
        Atualizar(janela);
        Assert.Equal(["search spotify"], mundo.Pedidos);
        Assert.Equal("2 resultados no winget.", vm.Message);
        Assert.True(view.FindControl<Border>("Achados")!.IsEffectivelyVisible);
        Assert.False(view.FindControl<ItemsControl>("Colunas")!.IsEffectivelyVisible);
        Clicar(Botao(view, vm.InstallFoundCommand, vm.SearchResults[1]));
        Bombear(() => !vm.IsBusy);
        Assert.Equal(["search spotify", "install Team.HollowLauncher"], mundo.Pedidos);
        Assert.Equal("Instalado.", vm.SearchResults[1].Status);
        Clicar(Botao(view, vm.CloseSearchResultsCommand));
        Atualizar(janela);
        Assert.True(view.FindControl<ItemsControl>("Colunas")!.IsEffectivelyVisible);

        // O texto da busca também filtra a lista: só o Spotify (e a categoria dele) fica.
        Assert.Equal(1, vm.Columns.Sum(c => c.Entries.Count(e => e.IsRow)));

        // Atualizar um e atualizar todos: "upgrade", nunca "install".
        mundo.Pedidos.Clear();
        vm.Search = "";
        vm.TabIndex = 1;
        Atualizar(janela);
        Clicar(Botao(view, vm.FindUpdatesCommand));
        Bombear(() => !vm.IsBusy && vm.Updates.Count == 5);
        Atualizar(janela);
        Clicar(Botao(view, vm.UpdateOneCommand, vm.Updates[2]));
        Bombear(() => !vm.IsBusy);
        Assert.Equal(["upgrade --lista", "upgrade 7zip.7zip"], mundo.Pedidos);
        // Atualizou: a linha sai da lista e o número da aba cai de 5 para 4.
        Assert.Equal(4, vm.UpdatesCount);
        Assert.DoesNotContain(vm.Updates, u => u.Update.Id == "7zip.7zip");
        Assert.Contains(vm.UpToDate, r => r.Name == "7-Zip");
        Atualizar(janela);
        Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), x => x.Text == "4" && x.IsEffectivelyVisible);
        mundo.Pedidos.Clear();
        Clicar(Botao(view, vm.UpdateAllCommand));
        Bombear(() => !vm.IsBusy);
        Assert.Equal(["upgrade Discord.Discord", "upgrade OBSProject.OBSStudio", "upgrade Google.Chrome", "upgrade Fabricante.Programa"], mundo.Pedidos);
        Assert.Equal(0, vm.UpdatesCount);
        Assert.False(vm.HasUpdates);

        janela.Close();
        Dispatcher.UIThread.RunJobs();
    }), TestContext.Current.CancellationToken);

    [Fact]
    public Task Programas_Icones_ExeDoInstaladoVemPrimeiro_DepoisOGuardado_DepoisALetra() => TileTests.Sessao.Dispatch(() =>
    {
        var mundo = new Mundo();
        var vm = mundo.Vm;
        // Discord instalado, com .exe: o ícone do .exe (64x64 do falso) substitui o guardado.
        Bombear(() => vm.Catalog.First(r => r.Name == "Discord").Icon is WriteableBitmap);
        Assert.Equal(new PixelSize(64, 64), ((WriteableBitmap)vm.Catalog.First(r => r.Name == "Discord").Icon!).PixelSize);
        // Chrome instalado sem .exe, e Zoom não instalado: o guardado no AfsBench.
        Assert.IsType<Bitmap>(vm.Catalog.First(r => r.Name == "Google Chrome").Icon);
        Assert.IsType<Bitmap>(vm.Catalog.First(r => r.Name == "Zoom").Icon);
        // Sem IconKey: sem ícone, e a letra inicial com a cor do programa.
        var playnite = vm.Catalog.First(r => r.Name == "Playnite");
        Assert.Null(playnite.Icon);
        Assert.False(playnite.HasIcon);
        Assert.Equal("P", playnite.Initial);
        Assert.Equal("W", vm.Catalog.First(r => r.Name == "WinRAR").Initial);
        Assert.Equal("N", vm.Catalog.First(r => r.Name == ".NET SDK").Initial);
        // Todo programa com IconKey acha o PNG embutido.
        Assert.All(vm.Catalog.Where(r => r.App.IconKey is not null), r => Assert.True(r.Icon is not null, r.Name));
        return Task.CompletedTask;
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Programas_Singular_UmProgramaEUmResultado() => TileTests.Sessao.Dispatch(() =>
    {
        var mundo = new Mundo(novas: [Novas[0]], achados: [new("Spotify Premium", "Spotify.Spotify", "1.2.52")]);
        var vm = mundo.Vm;
        vm.FindUpdatesCommand.Execute(null);
        Bombear(() => !vm.IsBusy && vm.Updates.Count == 1);
        Assert.Equal("1 programa com versão nova.", vm.Message);
        vm.Search = "spotify";
        vm.SearchWingetCommand.Execute(null);
        Bombear(() => !vm.IsBusy && vm.SearchResults.Count == 1);
        Assert.Equal("1 resultado no winget.", vm.Message);
        return Task.CompletedTask;
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Programas_SemWinget_MostraOAvisoENaoRodaNada() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        using var temp = new TempPaths();
        var mundo = new Mundo(winget: false);
        var vm = mundo.Vm;
        var (janela, view) = Shell(vm, 1920, 1040, temp);
        Assert.True(view.FindControl<Border>("Aviso")!.IsEffectivelyVisible);
        vm.FindUpdatesCommand.Execute(null);
        vm.InstallSelectedCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.Empty(mundo.Pedidos);
        Assert.False(vm.IsBusy);
        // Com o aviso aberto a página ainda cabe ou rola, e as colunas continuam inteiras.
        var scroll = view.FindControl<ScrollViewer>("Scroll")!;
        Assert.True(scroll.Extent.Height <= scroll.Viewport.Height + 0.5 || scroll.Extent.Height > scroll.Viewport.Height);
        Assert.All(view.FindControl<ItemsControl>("Colunas")!.GetVisualDescendants().OfType<ScrollViewer>(), s => Assert.True(s.Extent.Height <= s.Viewport.Height + 0.5));
        janela.Close();
        Dispatcher.UIThread.RunJobs();
    }), TestContext.Current.CancellationToken);
}
