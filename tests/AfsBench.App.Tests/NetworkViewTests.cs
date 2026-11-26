using AfsBench.App.Controls;
using AfsBench.App.ViewModels;
using AfsBench.App.Views;
using AfsBench.Core.Network;
using AfsBench.Core.Sensors;
using AfsBench.Core.Storage;
using AfsBench.Windows.Network;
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
/// Ferramentas > Rede: a tela dentro do programa, nas duas larguras. Nada aqui toca na rede nem no DNS do PC: o teste, o teste
/// de DNS e a rota são funções falsas, e o "netsh" do DnsSwitcher é um registro em lista (nenhum comando roda de verdade).
/// </summary>
[Collection("Headless")]
public sealed class NetworkViewTests
{
    private static ConnectionResult Boa => new(14, 2, 0, 512, 254, 52);
    private static ConnectionResult UploadBaixo => new(14, 2, 0, 512, 5.4, 52);

    private static NetworkResult Resultado(ConnectionResult c) => new(NetworkLevel.Estavel, "ESTÁVEL", "Ethernet (cabo) · testado às 20:00:00",
        "Latência baixa.", [new("Roteador (192.168.0.1)", "média 1 ms · perda 0%"), new("Resolução de DNS", "18 ms"),
            new("Download", "512 Mbps"), new("Upload", "254 Mbps"), new("Latência sob carga", "52 ms (durante o download)"),
            new("Adaptador", "Realtek PCIe GbE · Ethernet (cabo) · link 1000 Mbps"), new("IP / Gateway / DNS", "192.168.0.20 / 192.168.0.1 / 1.1.1.1")],
        c.PingMs, c.DownloadMbps, c.UploadMbps, c);

    private static readonly RouteHop[] Rota =
    [
        new(1, "192.168.0.1", 1), new(2, "100.64.0.1", 6), new(3, "187.16.210.3", 9), new(4, "200.219.143.2", 28), new(5, "1.1.1.1", 14),
    ];

    /// <summary>O modelo da tela com tudo falso. O registro guarda cada "netsh" que o DnsSwitcher pediria (nenhum roda).</summary>
    internal sealed class Mundo : IDisposable
    {
        public TempPaths Temp { get; } = new();
        public List<string> Comandos { get; } = [];
        public int Testes { get; private set; }
        public int TestesDns { get; private set; }
        public int Rotas { get; private set; }
        public NetworkViewModel Vm { get; }

        public Mundo(ConnectionResult? conexao = null)
        {
            var resultado = Resultado(conexao ?? Boa);
            var switcher = new DnsSwitcher(Temp.Paths, (arquivo, args) => { Comandos.Add(arquivo + " " + args); return (0, ""); },
                () => [new DnsAdapter("{A}", 12, "Ethernet", "cabo", false, ["1.1.1.1", "1.0.0.1"])]);
            Vm = new NetworkViewModel(
                (progresso, _) => { Testes++; progresso("Medindo...", 0.5); return Task.FromResult(resultado); },
                (p, _) =>
                {
                    TestesDns++;
                    var ms = p.Name switch { "Cloudflare" => 9d, "Google" => 13d, "Quad9" => 21d, "OpenDNS (Cisco)" => 41d, _ => 55d };
                    return Task.FromResult(new DnsTestResult(p, ms, 0, 6));
                },
                _ => { Rotas++; return Task.FromResult<IReadOnlyList<RouteHop>>(Rota); }, switcher, a => a());
        }

        public void Dispose() => Temp.Dispose();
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

    private static (ShellView Janela, NetworkView View) Shell(NetworkViewModel vm, int w, int h, TempPaths temp, bool aviso = false)
    {
        var hw = new HardwareViewModel(new FakeCollector(), new InventoryStore(temp.Paths), NullLogger<HardwareViewModel>.Instance);
        // Com aviso de administrador aberto a página perde uns 56 de altura.
        var shell = new ShellViewModel(() => !aviso, hw, new SensorsViewModel(a => a()), network: vm);
        shell.SelectedArea = shell.Areas.First(a => a.Title == "Ferramentas");
        shell.SelectedTab = shell.SelectedArea.Tabs.First(t => t.Title == "Rede");
        var janela = new ShellView { Width = w, Height = h, DataContext = shell };
        janela.Resources["Afs.Font"] = new FontFamily("avares://AfsBench/Assets/Fonts#Onest");
        janela.DataTemplates.Add(new FuncDataTemplate<NetworkViewModel>((_, _) => new NetworkView()));
        janela.Show();
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        return (janela, janela.GetVisualDescendants().OfType<NetworkView>().Single());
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

    private static double Baixo(Control c, Visual raiz) => c.TranslatePoint(new Point(0, c.Bounds.Height), raiz)!.Value.Y;

    /// <summary>Roda o teste, o teste de DNS e a rota (tudo falso) e espera acabar.</summary>
    private static void RodarTudo(Mundo mundo, Control view)
    {
        var vm = mundo.Vm;
        Clicar(Botao(view, vm.TestConnectionCommand));
        Bombear(() => vm.HasResult && !vm.IsBusy);
        Clicar(Botao(view, vm.TestAllDnsCommand));
        Bombear(() => !vm.IsBusy && vm.DnsList.Any(d => d.IsBest));
        Clicar(Botao(view, vm.TraceCommand));
        Bombear(() => vm.HasHops && !vm.IsBusy);
    }

    private static void Tela(int w, int h, string nome, bool cabe, bool aviso = false, bool salvar = true)
    {
        using var mundo = new Mundo();
        var vm = mundo.Vm;
        var (janela, view) = Shell(vm, w, h, mundo.Temp, aviso);

        // Antes do primeiro teste: os seis quadros dizem "sem leitura" e o botão chama para testar.
        Assert.False(vm.HasResult);
        Assert.Equal("Testar a conexão", vm.TestButtonText);
        Assert.Equal(6, view.GetVisualDescendants().OfType<Tile>().Count(t => t.Value is null));

        RodarTudo(mundo, view);
        janela.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();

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

        // O veredito e os seis quadros, dentro da página, e os dois cartões de baixo alinhados pelo fundo.
        Assert.True(vm.ShowOk);
        Assert.Equal("Aguenta jogo e live juntos", vm.VerdictTitle);
        Assert.Contains("o ping sobe 38 ms", vm.VerdictNote);
        var tiles = view.FindControl<Avalonia.Controls.Primitives.UniformGrid>("Quadros")!.GetVisualDescendants().OfType<Tile>().ToList();
        Assert.Equal(6, tiles.Count);
        Assert.Equal(["14", "2", "0", "512", "254", "+38"], tiles.Select(t => t.Value));
        Assert.Equal(["ms", "ms", "%", "Mb/s", "Mb/s", "ms"], tiles.Select(t => t.Unit));
        Assert.All(tiles, t => Assert.True(t.Bounds.Width > 200 && t.Bounds.Height > 100, $"{nome}: quadro {t.Bounds.Width}x{t.Bounds.Height}"));
        var dns = view.FindControl<Border>("CartaoDns")!;
        var rota = view.FindControl<Border>("CartaoRota")!;
        Assert.Equal(Baixo(dns, root), Baixo(rota, root), 1.5);
        Assert.True(dns.Bounds.Height > 300 && rota.Bounds.Height > 300, $"{nome}: cartões de baixo com {dns.Bounds.Height} e {rota.Bounds.Height}");
        Assert.True(Baixo(dns, root) <= root.Bounds.Height + 1, $"{nome}: o cartão passa do fim da página");

        // DNS: o mais rápido sobe, o que está em uso é marcado, e a lista rola dentro do cartão.
        Assert.Equal("Cloudflare", vm.DnsList[0].Name);
        Assert.True(vm.DnsList[0].IsBest && vm.DnsList[0].IsCurrent);
        Assert.Equal("Em uso", vm.DnsList[0].ApplyText);
        Assert.Equal(1.0 * 9 / 45, vm.DnsList[0].Bar, 3);
        Assert.Equal(["Cloudflare", "Google", "Quad9", "OpenDNS (Cisco)"], vm.DnsList.Take(4).Select(d => d.Name));
        var listaDns = view.FindControl<ScrollViewer>("ListaDns")!;
        Assert.True(listaDns.Extent.Height > listaDns.Viewport.Height, $"{nome}: a lista de DNS devia rolar");
        if (cabe)
            Assert.True(listaDns.Viewport.Height >= 200, $"{nome}: lista de DNS com só {listaDns.Viewport.Height}");

        // Rota: o salto 4 é o do pulo (o maior aumento) e é o único em laranja.
        Assert.Equal([false, false, false, true, false], vm.Hops.Select(x => x.IsJump));
        Assert.Contains("salto 4", vm.RouteNote);
        Assert.Equal("Seu roteador", vm.Hops[0].Name);
        Assert.Equal("Cloudflare", vm.Hops[4].Name);
        var saltos = view.FindControl<ScrollViewer>("ListaRota")!.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("nrow")).ToList();
        Assert.Equal(5, saltos.Count);
        Assert.Equal([false, false, false, true, false], saltos.Select(b => b.Classes.Contains("jump")));
        Assert.Equal(Colors.Transparent, ((ISolidColorBrush)saltos[0].BorderBrush!).Color);
        Assert.Equal(((ISolidColorBrush)Application.Current!.FindResource("Afs.Warn")!).Color, ((ISolidColorBrush)saltos[3].BorderBrush!).Color);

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
    public Task Rede_DentroDoPrograma_NasDuasLarguras() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        Tela(1920, 1040, "ferramentas-rede-1920", cabe: true);
        Tela(1366, 768, "ferramentas-rede-1366", cabe: false);
        // Aviso de administrador aberto: 1920x985 dá uns 785 à página. Se não couber, ela rola, mas nada é cortado.
        Tela(1920, 985, "ferramentas-rede-1920-aviso", cabe: false, aviso: true, salvar: false);
    }), TestContext.Current.CancellationToken);

    [Fact]
    public Task Rede_BotoesChamamOsFalsos_ENadaTocaNaRedeNemNoDns() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        using var mundo = new Mundo();
        var vm = mundo.Vm;
        var (janela, view) = Shell(vm, 1920, 1040, mundo.Temp);

        RodarTudo(mundo, view);
        Assert.Equal((1, 1 * DnsProviders.All.Count, 1), (mundo.Testes, mundo.TestesDns, mundo.Rotas));
        Assert.Equal("Testar de novo", vm.TestButtonText);

        // Trocar o DNS: o comando do Windows só vai para o registro de teste, e o "voltar" passa a existir.
        Assert.Empty(mundo.Comandos);
        Assert.False(Botao(view, vm.RestoreOriginalCommand).IsEffectivelyEnabled);
        var google = vm.DnsList.Single(d => d.Name == "Google");
        Clicar(Botao(view, vm.ApplyCommand, google));
        Assert.NotEmpty(mundo.Comandos);
        Assert.All(mundo.Comandos, c => Assert.True(c.Contains("netsh", StringComparison.OrdinalIgnoreCase) || c.Contains("ipconfig", StringComparison.OrdinalIgnoreCase), c));
        Assert.Contains("DNS trocado para Google", vm.Message);
        Assert.True(vm.CanRestore);
        Assert.True(Botao(view, vm.RestoreOriginalCommand).IsEffectivelyEnabled);

        // Voltar ao que era, Automático e o DNS de outro endereço: os três chamam o falso.
        mundo.Comandos.Clear();
        Clicar(Botao(view, vm.RestoreOriginalCommand));
        Assert.Contains("voltou a ser o de antes", vm.Message);
        Assert.NotEmpty(mundo.Comandos);
        mundo.Comandos.Clear();
        Clicar(Botao(view, vm.AutomaticCommand));
        Assert.Contains("automático", vm.Message);
        Assert.NotEmpty(mundo.Comandos);
        mundo.Comandos.Clear();
        vm.CustomPrimary = "9.9.9.9";
        Clicar(Botao(view, vm.ApplyCustomCommand));
        Assert.Contains("personalizado", vm.Message);
        Assert.NotEmpty(mundo.Comandos);

        // Os números completos do teste continuam à mão (roteador, adaptador, IP...).
        Assert.False(vm.ShowDetails);
        Clicar(Botao(view, vm.ToggleDetailsCommand));
        Assert.True(vm.ShowDetails);
        janela.UpdateLayout();
        Assert.True(view.FindControl<Border>("Detalhes")!.IsEffectivelyVisible);
        Assert.Equal(7, vm.Metrics.Count);
        Assert.Equal(7, view.FindControl<Border>("Detalhes")!.GetVisualDescendants().OfType<TextBlock>().Count(t => t.Text == "média 1 ms · perda 0%" || t.Text == "18 ms"
            || t.Text == "512 Mbps" || t.Text == "254 Mbps" || t.Text == "52 ms (durante o download)" || t.Text?.StartsWith("Realtek") == true || t.Text?.StartsWith("192.168.0.20") == true));
        var (bmp, _) = MachineArtTests.Renderizar(janela, 1920, 1040);
        MachineArtTests.Salvar(bmp, "ferramentas-rede-1920-numeros");
        bmp.Dispose();

        janela.Close();
        Dispatcher.UIThread.RunJobs();
    }), TestContext.Current.CancellationToken);

    [Fact]
    public Task Rede_UploadBaixo_PintaDeLaranja_ETrocaDeTemaRepinta() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        using var mundo = new Mundo(UploadBaixo);
        var vm = mundo.Vm;
        var (janela, view) = Shell(vm, 1920, 1040, mundo.Temp);
        var app = Application.Current!;
        Color Cor(string chave) => ((ISolidColorBrush)app.FindResource(chave)!).Color;
        Color Fundo() => ((ISolidColorBrush)view.FindControl<Border>("Veredito")!.Background!).Color;

        Clicar(Botao(view, vm.TestConnectionCommand));
        Bombear(() => vm.HasResult && !vm.IsBusy);
        janela.UpdateLayout();
        Assert.False(vm.ShowOk);
        Assert.True(vm.ShowWarn);
        Assert.Equal("A live pode travar: o upload é baixo", vm.VerdictTitle);
        Assert.Equal("5", vm.UploadTile.Value);
        Assert.Equal("abaixo dos 8 da live em 1080p", vm.UploadTile.Sub);
        Assert.Equal(Cor("Afs.WarnSoft"), Fundo());

        var (bmp, _) = MachineArtTests.Renderizar(janela, 1920, 1040);
        MachineArtTests.Salvar(bmp, "ferramentas-rede-1920-upload-baixo");
        bmp.Dispose();

        // Troca de ambiente e de modo com a tela aberta: o quadro do veredito segue o tema novo na hora.
        var antes = Cor("Afs.WarnSoft");
        AfsBench.App.Theme.ThemeManager.Apply("oceano", "claro", systemIsLight: true);
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        Assert.NotEqual(antes, Cor("Afs.WarnSoft"));
        Assert.Equal(Cor("Afs.WarnSoft"), Fundo());
        var etiqueta = view.GetVisualDescendants().OfType<Border>().First(b => b.Classes.Contains("vt"));
        Assert.Equal(Cor("Afs.Warn"), ((ISolidColorBrush)etiqueta.Background!).Color);

        janela.Close();
        Dispatcher.UIThread.RunJobs();
    }), TestContext.Current.CancellationToken);
}
