using AfsBench.App.Controls.Art;
using AfsBench.App.ViewModels;
using AfsBench.App.Views;
using AfsBench.Core.Sensors;
using AfsBench.Core.Storage;
using AfsBench.Windows.Drivers;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.Logging.Abstractions;

namespace AfsBench.App.Tests;

/// <summary>
/// Ferramentas > Drivers: a tela dentro do programa, nas duas larguras. Nada aqui baixa nem instala driver, abre o Windows Update,
/// copia drivers ou abre o navegador: o serviço é um falso que só guarda o registro do que a tela pediu.
/// </summary>
[Collection("Headless")]
public sealed class DriversViewTests
{
    private static readonly DriverRow[] Lista =
    [
        new("NVIDIA GeForce RTX 5060", "DISPLAY", "NVIDIA", "32.0.15.8157", "14/11/2026", true),
        new("Realtek PCIe GbE", "NET", "Realtek", "10.68.815.2023", "15/08/2023", true),
        new("Realtek High Definition Audio", "MEDIA", "Realtek", "6.0.9549.1", "02/04/2024", true),
        new("Intel C610/X99 chipset", "SYSTEM", "Intel", "10.1.1.45", "13/06/2017", true),
        new("Standard NVM Express", "HDC", "Microsoft", "10.0.26100.1", "07/05/2022", true),
        new("ITE9320 capture", "USB", "ITE", "1.0.3.4", "20/10/2021", false),
        new("PawnIO", "SYSTEM", "namazso", "2.0.1.0", "12/03/2026", true),
        new("USB 3.0 eXtensible Host", "USB", "Microsoft", "10.0.26100.1", "07/05/2022", true),
        new("Logitech G HUB Virtual Bus", "USB", "Logitech", "2023.6.1", "01/06/2023", true),
        new("Radmin VPN", "NET", "Famatech", "1.4.4642", "10/02/2025", true),
    ];

    /// <summary>O serviço falso: lê dados de exemplo (o PC do Lucas) e registra cada pedido. Nada toca no sistema.</summary>
    internal sealed class FakeDrivers(bool soUmaPlaca = true, bool semCopia = false) : IDriverService
    {
        public List<string> Pedidos { get; } = [];

        public IReadOnlyList<GpuDriverStatus> ReadGpus()
        {
            var nvidia = new GpuDriverStatus
            {
                Vendor = "NVIDIA", GpuName = "NVIDIA GeForce RTX 5060", Installed = "581.57", InstalledDate = "14/11/2026",
                VramBytes = 8L * 1024 * 1024 * 1024, OfficialPage = "https://www.nvidia.com/Download/index.aspx",
            };
            if (soUmaPlaca)
                return [nvidia];
            return [new GpuDriverStatus { Vendor = "Intel", GpuName = "Intel(R) UHD Graphics 630", Installed = "31.0.101.2111", OfficialPage = "https://www.intel.com/content/www/us/en/download-center/home.html" }, nvidia];
        }

        public BoardInfo ReadBoard() => new("Huananzhi", "X99-H9S", "5.11 (10/03/2022)", "", "");
        public IReadOnlyList<DriverRow> Inventory() => Lista;
        public BackupInfo? LastBackup() => semCopia ? null : new BackupInfo(new DateTime(2026, 11, 15, 20, 30, 0), 38);

        public Task CheckNvidiaAsync(GpuDriverStatus gpu, bool studio, CancellationToken ct)
        {
            Pedidos.Add("consultar-nvidia:" + (studio ? "studio" : "gamerready"));
            gpu.Latest = studio ? "582.08" : "582.10";
            gpu.DownloadUrl = "https://us.download.nvidia.com/falso.exe";
            gpu.SizeText = "812 MB";
            gpu.Message = $"Há um driver mais novo: {gpu.Latest} (instalado: {gpu.Installed}).";
            return Task.CompletedTask;
        }

        public Task CheckAmdAsync(GpuDriverStatus gpu, CancellationToken ct)
        {
            Pedidos.Add("consultar-amd");
            return Task.CompletedTask;
        }

        public Task<string> DownloadAndLaunchAsync(GpuDriverStatus gpu, Action<string, double> progress, CancellationToken ct)
        {
            Pedidos.Add("instalar:" + gpu.Latest);
            return Task.FromResult("Instalador aberto (falso).");
        }

        public Task<IReadOnlyList<WuDriver>> SearchWindowsUpdateAsync()
        {
            Pedidos.Add("windows-update-buscar");
            return Task.FromResult<IReadOnlyList<WuDriver>>([new("Realtek Audio 6.0.9600", 24_000_000, new object()), new("Intel Management Engine", 12_000_000, new object())]);
        }

        public Task<string> InstallWindowsUpdateAsync(IReadOnlyList<WuDriver> items, Action<string> progress, CancellationToken ct)
        {
            Pedidos.Add("windows-update-instalar:" + string.Join("|", items.Select(i => i.Title)));
            return Task.FromResult("Instalado (falso).");
        }

        public Task<string> BackupAsync(Action<string> progress, CancellationToken ct)
        {
            Pedidos.Add("copia");
            return Task.FromResult("38 drivers salvos (falso).");
        }

        public void OpenUrl(string url) => Pedidos.Add("abrir:" + url);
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

    private static (ShellView Janela, DriversView View) Shell(DriversViewModel vm, int w, int h, TempPaths temp, bool aviso = false)
    {
        var hw = new HardwareViewModel(new FakeCollector(), new InventoryStore(temp.Paths), NullLogger<HardwareViewModel>.Instance);
        var shell = new ShellViewModel(() => !aviso, hw, new SensorsViewModel(a => a()), drivers: vm);
        shell.SelectedArea = shell.Areas.First(a => a.Title == "Ferramentas");
        shell.SelectedTab = shell.SelectedArea.Tabs.First(t => t.Title == "Drivers");
        var janela = new ShellView { Width = w, Height = h, DataContext = shell };
        janela.Resources["Afs.Font"] = new FontFamily("avares://AfsBench/Assets/Fonts#Onest");
        janela.DataTemplates.Add(new FuncDataTemplate<DriversViewModel>((_, _) => new DriversView()));
        janela.Show();
        Dispatcher.UIThread.RunJobs();
        Bombear(() => vm.HasMain && vm.Installed.Count > 0);
        janela.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        return (janela, janela.GetVisualDescendants().OfType<DriversView>().Single());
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

    private static Button Botao(Control raiz, string nome) => raiz.GetVisualDescendants().OfType<Button>().First(b => b.Name == nome);

    private static void Clicar(Button b)
    {
        Assert.True(b.IsEffectivelyEnabled && b.IsEffectivelyVisible, $"botão {b.Name} desligado ou escondido");
        b.Command!.Execute(b.CommandParameter);
        Dispatcher.UIThread.RunJobs();
    }

    private static double Baixo(Control c, Visual raiz) => c.TranslatePoint(new Point(0, c.Bounds.Height), raiz)!.Value.Y;

    private static void Tela(int w, int h, string nome, bool cabe, bool aviso = false, bool salvar = true)
    {
        using var temp = new TempPaths();
        var vm = new DriversViewModel(new FakeDrivers());
        var (janela, view) = Shell(vm, w, h, temp, aviso);

        // Antes de consultar: placa, versão de agora e o segmento Game Ready / Studio.
        Assert.Equal("NVIDIA GeForce RTX 5060", vm.Main!.Name);
        Assert.Equal("581.57", vm.Main.InstalledVersion);
        Assert.True(vm.ShowChannel);
        var tipo = view.FindControl<ListBox>("Tipo")!;
        Assert.True(tipo.IsEffectivelyVisible);
        Assert.Equal(["Game Ready", "Studio"], tipo.Items.OfType<ListBoxItem>().Select(i => (string)i.Content!));
        Assert.Equal(0, tipo.SelectedIndex);
        Assert.NotNull(view.GetVisualDescendants().OfType<GpuArt>().SingleOrDefault(a => a.Name == "HeroGpu"));

        // Consultar (falso): "mais novo" e o botão de instalar com a versão.
        Clicar(Botao(view, "Verificar"));
        Bombear(() => !vm.IsBusy && vm.Main.Latest is not null);
        janela.UpdateLayout();
        Assert.Equal("582.10", vm.Main.Latest);
        Assert.Equal("Game Ready, 812 MB", vm.Main.LatestSub);
        Assert.True(vm.Main.UpdateAvailable);
        Assert.Equal("Instalar 582.10", vm.Main.InstallText);
        Assert.Equal("582.10", view.FindControl<TextBlock>("MaisNovo")!.Text);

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

        // Sem vazio grande: o destaque e os três quadros terminam no conteúdo, e a lista toma o resto com altura de verdade.
        var hero = view.FindControl<Border>("Hero")!;
        var quadros = view.FindControl<Grid>("Quadros")!;
        var lista = view.FindControl<Border>("CartaoLista")!;
        Assert.InRange(hero.Bounds.Height, 150, 260);
        Assert.InRange(quadros.Bounds.Height, 150, 330);
        Assert.True(lista.Bounds.Height >= 230, $"{nome}: a lista tem só {lista.Bounds.Height}");
        Assert.True(Baixo(lista, root) <= root.Bounds.Height + 1, $"{nome}: o cartão passa do fim da página");
        var rolagem = view.FindControl<ScrollViewer>("ListaInstalados")!;
        if (cabe)
        {
            Assert.True(rolagem.Viewport.Height >= 150, $"{nome}: a lista mostra só {rolagem.Viewport.Height}");
            // A lista não deixa faixa vazia: as linhas preenchem a altura (ou passam dela e rolam).
            Assert.True(rolagem.Extent.Height >= rolagem.Viewport.Height - 1, $"{nome}: faixa vazia na lista ({rolagem.Extent.Height} de {rolagem.Viewport.Height})");
        }
        Assert.Equal(10, rolagem.GetVisualDescendants().OfType<Border>().Count(b => b.Classes.Contains("drow")));
        // As quatro colunas de texto e a etiqueta de assinatura de cada linha.
        Assert.Equal(9, rolagem.GetVisualDescendants().OfType<Border>().Count(b => b.Classes.Contains("ok") && b.IsEffectivelyVisible));
        Assert.Equal(1, rolagem.GetVisualDescendants().OfType<Border>().Count(b => b.Classes.Contains("warn") && b.IsEffectivelyVisible));

        // Os três quadros têm o mesmo fundo e as bordas de baixo alinhadas.
        var q = new[] { "CartaoPlaca", "CartaoWu", "CartaoCopia" }.Select(n => view.FindControl<Border>(n)!).ToList();
        Assert.All(q, c => Assert.Equal(Baixo(q[0], root), Baixo(c, root), 1.5));
        Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.StartsWith("Consultar não muda nada; só os botões de instalar mudam") == true);
        Assert.Equal("Huananzhi X99-H9S", view.FindControl<TextBlock>("PlacaNome")!.Text);
        Assert.Equal("última cópia: 15/11/2026, 38 drivers", view.FindControl<Border>("UltimaCopia")!.GetVisualDescendants().OfType<TextBlock>().Single().Text);
        Assert.False(view.FindControl<Border>("SemCopia")!.IsEffectivelyVisible);

        if (salvar)
        {
            var (bmp, pintados) = MachineArtTests.Renderizar(janela, w, h);
            Assert.True(pintados > w * h / 2, $"{nome}: só {pintados} pixels pintados");
            MachineArtTests.Salvar(bmp, nome);
            bmp.Dispose();
        }

        janela.Close();
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public Task Drivers_DentroDoPrograma_NasDuasLarguras() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        Tela(1920, 1040, "ferramentas-drivers-1920", cabe: true);
        Tela(1366, 768, "ferramentas-drivers-1366", cabe: false);
        // Aviso de administrador aberto: 1920x985 dá uns 785 à página; cabe, e se não coubesse ela rolaria sem cortar.
        Tela(1920, 985, "ferramentas-drivers-1920-aviso", cabe: true, aviso: true, salvar: false);
    }), TestContext.Current.CancellationToken);

    [Fact]
    public Task Drivers_BotoesChamamOsFalsos_ENadaInstalaDeVerdade() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        using var temp = new TempPaths();
        var falso = new FakeDrivers(soUmaPlaca: false, semCopia: true);
        var vm = new DriversViewModel(falso);
        var (janela, view) = Shell(vm, 1920, 1040, temp);

        // A placa da NVIDIA fica em destaque; a Intel vai para a linha das outras placas. Sem cópia antes: o quadro diz isso.
        Assert.Equal("NVIDIA GeForce RTX 5060", vm.Main!.Name);
        Assert.Single(vm.OtherGpus);
        Assert.True(view.FindControl<ItemsControl>("Outras")!.IsEffectivelyVisible);
        Assert.True(view.FindControl<Border>("SemCopia")!.IsEffectivelyVisible);
        Assert.False(view.FindControl<Border>("UltimaCopia")!.IsEffectivelyVisible);
        Assert.False(Botao(view, "Instalar").IsEffectivelyEnabled);
        Assert.Empty(falso.Pedidos);

        // Studio troca o que a consulta pede e a legenda.
        var tipo = view.FindControl<ListBox>("Tipo")!;
        tipo.SelectedIndex = 1;
        Dispatcher.UIThread.RunJobs();
        Assert.True(vm.Studio);
        Clicar(Botao(view, "Verificar"));
        Bombear(() => !vm.IsBusy && vm.Main.Latest is not null);
        Assert.Equal("582.08", vm.Main.Latest);
        Assert.Equal("Studio, 812 MB", vm.Main.LatestSub);
        Assert.Contains("consultar-nvidia:studio", falso.Pedidos);

        // Voltar a Game Ready limpa a consulta (era de outro driver) e consulta de novo.
        tipo.SelectedIndex = 0;
        Dispatcher.UIThread.RunJobs();
        Assert.Null(vm.Main.Latest);
        Assert.False(Botao(view, "Instalar").IsEffectivelyEnabled);
        Clicar(Botao(view, "Verificar"));
        Bombear(() => !vm.IsBusy && vm.Main.Latest is not null);
        Assert.Equal("582.10", vm.Main.Latest);

        // Instalar e Site oficial: só chamam o falso.
        Clicar(Botao(view, "Instalar"));
        Bombear(() => !vm.IsBusy && vm.Message == "Instalador aberto (falso).");
        Assert.Contains("instalar:582.10", falso.Pedidos);
        Clicar(Botao(view, "Site"));
        Assert.Contains("abrir:https://www.nvidia.com/Download/index.aspx", falso.Pedidos);

        // Windows Update: buscar mostra as duas linhas, desmarcar uma muda o que vai ser instalado.
        Clicar(Botao(view, "Buscar"));
        Bombear(() => !vm.IsBusy && vm.WindowsUpdate.Count == 2);
        Assert.Equal("2 drivers no Windows Update. Marque e instale.", vm.Message);
        janela.UpdateLayout();
        vm.WindowsUpdate[1].IsChecked = false;
        Clicar(Botao(view, "InstalarMarcados"));
        Bombear(() => !vm.IsBusy && vm.Message == "Instalado (falso).");
        Assert.Contains("windows-update-instalar:Realtek Audio 6.0.9600", falso.Pedidos);

        // Cópia de segurança: chama o falso e a etiqueta passa a mostrar a última cópia.
        var antes = falso.Pedidos.Count(p => p == "copia");
        Clicar(Botao(view, "Copiar"));
        Bombear(() => !vm.IsBusy && vm.Message == "38 drivers salvos (falso).");
        Assert.Equal(antes + 1, falso.Pedidos.Count(p => p == "copia"));

        // Placa-mãe sem página de suporte: o botão não aparece (a placa X99 não tem).
        Assert.Contains("X99-H9S", vm.BoardText);
        Assert.True(view.FindControl<TextBlock>("SemSuporte")!.IsEffectivelyVisible);
        Assert.False(view.GetVisualDescendants().OfType<Button>().First(b => b.Name == "Suporte").IsEffectivelyVisible);

        // O Parar existe enquanto algo roda: a faixa de resposta tem o botão ligado ao comando.
        Assert.Contains(view.GetVisualDescendants().OfType<Button>(), b => b.Command == vm.StopCommand);

        var (bmp, _) = MachineArtTests.Renderizar(janela, 1920, 1040);
        MachineArtTests.Salvar(bmp, "ferramentas-drivers-1920-consultado");
        bmp.Dispose();

        janela.Close();
        Dispatcher.UIThread.RunJobs();
    }), TestContext.Current.CancellationToken);

    [Fact]
    public void Drivers_UltimaCopia_PluralESingular()
    {
        Assert.Equal("última cópia: 15/11/2026, 38 drivers", DriversViewModel.BackupLine(new BackupInfo(new DateTime(2026, 11, 15), 38)));
        Assert.Equal("última cópia: 02/01/2026, 1 driver", DriversViewModel.BackupLine(new BackupInfo(new DateTime(2026, 1, 2), 1)));
        Assert.Null(DriversViewModel.BackupLine(null));
    }

    [Fact]
    public void Drivers_Vram_VemDoDirectX_ENaoDoLimiteDeQuatroGigasDoWmi()
    {
        const long oito = 8L << 30, quatro = 4L * 1024 * 1024 * 1024 - 1;
        // A RTX 5060 de 8 GB: o WMI diz 4 GB (limite de 32 bits), o DirectX diz 8 GB, e vale o do DirectX.
        Assert.Equal(oito, DriverUpdates.PickVram(oito, quatro));
        // Sem resposta do DirectX, sobra o que o WMI deu.
        Assert.Equal(quatro, DriverUpdates.PickVram(null, quatro));
        Assert.Equal(quatro, DriverUpdates.PickVram(0, quatro));
        // E o desenho da placa de 8 GB não sai como integrada.
        Assert.False(AfsBench.Core.Presentation.PartArtSpec.Gpu("NVIDIA GeForce RTX 5060", DriverUpdates.PickVram(oito, quatro)).Integrated);
    }

    [Fact]
    public void Drivers_FraseDeConsulta_SoQuandoAsEtiquetasNaoDizemOMesmo()
    {
        var linha = new GpuDriverRow(new GpuDriverStatus { Vendor = "NVIDIA", GpuName = "NVIDIA GeForce RTX 5060", Installed = "581.57" });
        Assert.False(linha.ShowMessage);
        linha.Message = "Consultando...";
        Assert.True(linha.ShowMessage);
        linha.UpdateAvailable = true;
        Assert.False(linha.ShowMessage);
        linha.UpdateAvailable = false;
        linha.UpToDate = true;
        Assert.False(linha.ShowMessage);
    }
}
