using AfsBench.App.Theme;
using AfsBench.App.ViewModels;
using AfsBench.App.Views;
using AfsBench.Core.Settings;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace AfsBench.App.Tests;

// Parte da conferência final: as skins (forma do visual) em todas as telas, em um tema escuro e um claro, e os PNGs de amostra.
public sealed partial class ConferenciaFinalTests
{
    // Um ambiente escuro e um claro: a skin não mexe na cor, então dois bastam para ver contorno e fundo nos dois lados.
    private static readonly (string Ambiente, string Modo)[] TemasDaSkin = [("noite", "escuro"), ("papel", "claro")];

    [Fact]
    public Task Skins_TodasAsTelas_SemTextoCortadoNemVazando() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        using var mundo = NovoMundo(semLeitura: false);
        var falhas = new SortedSet<string>(StringComparer.Ordinal);
        try
        {
            foreach (var skin in Skins.All.Where(s => s.Id != "padrao"))
                foreach (var (ambiente, modo) in TemasDaSkin)
                {
                    SkinManager.Apply(skin.Id);
                    ThemeManager.Apply(ambiente, modo, systemIsLight: false);
                    var janela = NovoShell(mundo, 1600, 900, admin: true);
                    try
                    {
                        var achadas = new HashSet<string>();
                        PercorrerTabs(janela, ambiente, modo, 1600, 900, salvarTudo: false, salvarAmostra: false, achadas);
                        foreach (var f in achadas)
                            falhas.Add($"[{skin.Id}/{ambiente}/{modo}] {f}");
                    }
                    finally
                    {
                        janela.Close();
                        Dispatcher_Run();
                    }
                }
        }
        finally
        {
            SkinManager.Apply("padrao");
            ThemeManager.Apply("noite", "escuro", systemIsLight: false);
        }
        SemFalhas(falhas);
    }), TestContext.Current.CancellationToken);

    // Início, Hardware, Testes e Jogos nas cinco skins, em um tema escuro e um claro (PNGs em art/skins só com AFSBENCH_SAVEART=1).
    [Fact]
    public Task Skins_QuatroTelas_NasCincoSkins_SalvaPngs() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        if (Environment.GetEnvironmentVariable("AFSBENCH_SAVEART") != "1")
            return;
        using var mundo = NovoMundo(semLeitura: false);
        try
        {
            foreach (var skin in Skins.All)
                foreach (var (ambiente, modo) in TemasDaSkin)
                {
                    SkinManager.Apply(skin.Id);
                    ThemeManager.Apply(ambiente, modo, systemIsLight: false);
                    var janela = NovoShell(mundo, 1600, 900, admin: true);
                    try
                    {
                        var shell = (ShellViewModel)janela.DataContext!;
                        foreach (var (area, aba, tela) in new[] { ("Início", "Início", "inicio"), ("Hardware", "Peças", "hardware"), ("Testes", "Ao vivo", "testes"), ("Jogos", "Agora", "jogos") })
                        {
                            shell.SelectedArea = shell.Areas.First(a => a.Title == area);
                            shell.SelectedTab = shell.SelectedArea.Tabs.First(t => t.Title == aba);
                            Atualizar(janela);
                            var (bmp, pintados) = MachineArtTests.Renderizar(janela, 1600, 900);
                            Assert.True(pintados > 1600 * 900 / 2, $"{skin.Id}/{ambiente}/{tela}: só {pintados} pixels pintados");
                            MachineArtTests.Salvar(bmp, $"skins/{skin.Id}-{ambiente}-{tela}");
                            bmp.Dispose();
                        }
                    }
                    finally
                    {
                        janela.Close();
                        Dispatcher_Run();
                    }
                }
        }
        finally
        {
            SkinManager.Apply("padrao");
            ThemeManager.Apply("noite", "escuro", systemIsLight: false);
        }
    }), TestContext.Current.CancellationToken);

    // A skin Vidro: o desfoque só existe numa janela de verdade, então aqui a janela (com a película e os cartões translúcidos de verdade)
    // é desenhada sobre um fundo colorido, sem desfoque (PNGs em art/vidro só com AFSBENCH_SAVEART=1).
    [Fact]
    public Task Vidro_QuatroTelas_SobreFundoColorido_SalvaPngs() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        if (Environment.GetEnvironmentVariable("AFSBENCH_SAVEART") != "1")
            return;
        using var mundo = NovoMundo(semLeitura: false);
        try
        {
            foreach (var (ambiente, modo) in TemasDaSkin)
            {
                SkinManager.Apply("vidro");
                ThemeManager.Apply(ambiente, modo, systemIsLight: false);
                var janela = NovoShell(mundo, 1600, 900, admin: true);
                try
                {
                    VidroJanela.SimularSuporte(true); // o teste não tem desfoque de sistema, mas mostra a película e os cartões translúcidos
                    var shell = (ShellViewModel)janela.DataContext!;
                    foreach (var (area, aba, tela) in new[] { ("Início", "Início", "inicio"), ("Hardware", "Peças", "hardware"), ("Testes", "Ao vivo", "testes"), ("Benchmarks", "Benchmarks", "benchmarks"), ("Jogos", "Agora", "jogos") })
                    {
                        shell.SelectedArea = shell.Areas.First(a => a.Title == area);
                        shell.SelectedTab = shell.SelectedArea.Tabs.First(t => t.Title == aba);
                        Atualizar(janela);
                        var (janelaBmp, _) = MachineArtTests.Renderizar(janela, 1600, 900);
                        // Dois "papéis de parede" atrás, como o desktop que o desfoque mostraria: um bem colorido e um bem claro (pior caso).
                        foreach (var (nomeFundo, cores) in new[]
                        {
                            ("colorido", new[] { "#ff3d81", "#ffb347", "#3ed6ff", "#7a4dff" }),
                            ("claro", new[] { "#ffffff", "#fff6d6", "#e8f4ff", "#ffffff" }),
                        })
                        {
                            var composto = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(1600, 900), new Vector(96, 96));
                            using (var ctx = composto.CreateDrawingContext())
                            {
                                var fundo = new LinearGradientBrush
                                {
                                    StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                                    GradientStops = [new(Color.Parse(cores[0]), 0), new(Color.Parse(cores[1]), 0.3), new(Color.Parse(cores[2]), 0.65), new(Color.Parse(cores[3]), 1)],
                                };
                                ctx.DrawRectangle(fundo, null, new Rect(0, 0, 1600, 900));
                                ctx.DrawImage(janelaBmp, new Rect(0, 0, 1600, 900));
                            }
                            MachineArtTests.Salvar(composto, $"vidro3/{nomeFundo}-{ambiente}-{tela}");
                            composto.Dispose();
                        }
                        janelaBmp.Dispose();
                    }
                }
                finally
                {
                    janela.Close();
                    Dispatcher_Run();
                }
            }
        }
        finally
        {
            VidroJanela.SimularSuporte(true);
            SkinManager.Apply("padrao");
            ThemeManager.Apply("noite", "escuro", systemIsLight: false);
        }
    }), TestContext.Current.CancellationToken);

    // Benchmarks > Processador na skin Padrão, tema escuro e claro: prova de que o brilho atrás da peça é só uma tinta fraca (PNGs em art/vidro3 só com AFSBENCH_SAVEART=1).
    [Fact]
    public Task Benchmarks_Processador_BrilhoFraco_SalvaPngs() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        if (Environment.GetEnvironmentVariable("AFSBENCH_SAVEART") != "1")
            return;
        using var mundo = NovoMundo(semLeitura: false);
        try
        {
            foreach (var (ambiente, modo) in TemasDaSkin)
            {
                SkinManager.Apply("padrao");
                ThemeManager.Apply(ambiente, modo, systemIsLight: false);
                var janela = NovoShell(mundo, 1600, 900, admin: true);
                try
                {
                    var shell = (ShellViewModel)janela.DataContext!;
                    shell.SelectedArea = shell.Areas.First(a => a.Title == "Benchmarks");
                    shell.SelectedTab = shell.SelectedArea.Tabs.First(t => t.Title == "Benchmarks");
                    Atualizar(janela);
                    var (bmp, _) = MachineArtTests.Renderizar(janela, 1600, 900);
                    MachineArtTests.Salvar(bmp, $"vidro3/brilho-padrao-{ambiente}-benchmarks");
                    bmp.Dispose();
                }
                finally
                {
                    janela.Close();
                    Dispatcher_Run();
                }
            }
        }
        finally
        {
            ThemeManager.Apply("noite", "escuro", systemIsLight: false);
        }
    }), TestContext.Current.CancellationToken);

    // O painel de Ajustes (Aparência) rolado até as skins, com a skin Macio escolhida (PNG só com AFSBENCH_SAVEART=1).
    [Fact]
    public Task Skins_PainelDeAparencia_MostraOsCartoesDeSkin() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        using var mundo = NovoMundo(semLeitura: false);
        var janela = NovoShell(mundo, 1600, 900, admin: true,
            configuracoes: () => new SettingsPanelViewModel(new AppSettings(), (_, _) => { }, _ => { }) { SkinPreview = _ => { } });
        try
        {
            var shell = (ShellViewModel)janela.DataContext!;
            janela.DataTemplates.Add(new FuncDataTemplate<SettingsPanelViewModel>((_, _) => new SettingsPanel()));
            shell.OpenSettingsCommand.Execute(null);
            var painel = (SettingsPanelViewModel)shell.Settings!;
            painel.ChooseSkin("macio");
            Atualizar(janela);
            var rolagem = janela.GetVisualDescendants().OfType<SettingsPanel>().First().GetVisualDescendants().OfType<ScrollViewer>().First();
            rolagem.ScrollToEnd();
            Atualizar(janela);
            var falhas = new HashSet<string>();
            Conferir(janela, "painel de aparência", falhas);
            Assert.True(falhas.Count == 0, string.Join("\n", falhas));
            var (bmp, _) = MachineArtTests.Renderizar(janela, 1600, 900);
            MachineArtTests.Salvar(bmp, "skins/painel-aparencia-macio");
            bmp.Dispose();
            Assert.Equal(5, janela.GetVisualDescendants().OfType<Button>().Count(b => b.Classes.Contains("thm") && b.DataContext is SkinCard));
        }
        finally
        {
            janela.Close();
            Dispatcher_Run();
        }
    }), TestContext.Current.CancellationToken);
}

[Collection("Headless")] // mexe no SkinManager (estático) e nos recursos do Application
public sealed class SkinManagerTests
{
    [Fact]
    public void Skins_SaoCinco_ComOsIdsDasConfiguracoes()
    {
        Assert.Equal(["padrao", "reto", "macio", "contorno", "vidro"], Skins.All.Select(s => s.Id));
        Assert.Equal(AppSettings.Skins, Skins.All.Select(s => s.Id));
        Assert.Equal(["Padrão", "Reto", "Macio", "Contorno", "Vidro"], Skins.All.Select(s => s.Name));
        Assert.Same(Skins.Padrao, Skins.Get("nao-existe"));
        Assert.Same(Skins.Padrao, Skins.Get(null));
    }

    [Fact]
    public Task Padrao_TemExatamenteOsValoresDeSkinAxaml() => TileTests.Sessao.Dispatch(() =>
    {
        var app = Application.Current!;
        var dic = new ResourceInclude(new Uri("avares://AfsBench/")) { Source = new Uri("avares://AfsBench/Theme/Skin.axaml") };
        app.Resources.MergedDictionaries.Add(dic);
        try
        {
            object V(string k) { Assert.True(app.TryGetResource(k, null, out var v), k); return v!; }
            var p = Skins.Padrao;
            Assert.Equal(new CornerRadius(p.Hero), V("Skin.RadiusHero"));
            Assert.Equal(new CornerRadius(p.Card), V("Skin.RadiusCard"));
            Assert.Equal(new CornerRadius(p.CardM), V("Skin.RadiusCardM"));
            Assert.Equal(new CornerRadius(p.Box), V("Skin.RadiusBox"));
            Assert.Equal(new CornerRadius(p.Control), V("Skin.RadiusControl"));
            Assert.Equal(new CornerRadius(p.ControlS), V("Skin.RadiusControlS"));
            Assert.Equal(new CornerRadius(p.Inner), V("Skin.RadiusInner"));
            Assert.Equal(new Thickness(p.BorderWidth), V("Skin.CardBorderWidth"));
            Assert.Equal(p.PadCard, V("Skin.PadCard"));
            Assert.Equal(p.PadCardM, V("Skin.PadCardM"));
            Assert.Equal(p.PadCardS, V("Skin.PadCardS"));
            Assert.Equal(p.PadBig, V("Skin.PadBig"));
            Assert.Equal(p.TitleWeight, V("Skin.TitleWeight"));
            Assert.Equal(default(BoxShadows), (BoxShadows)V("Skin.CardShadow"));
        }
        finally { app.Resources.MergedDictionaries.Remove(dic); }
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Apply_TrocaOsRecursos_ECorDoCartaoSegueOAmbiente() => TileTests.Sessao.Dispatch(() => MachineArtTests.ComTemaDeVerdade(() =>
    {
        var app = Application.Current!;
        SkinManager.Apply("reto");
        Assert.Equal("reto", SkinManager.Current.Id);
        Assert.True(app.TryGetResource("Skin.RadiusCard", null, out var r));
        Assert.Equal(new CornerRadius(4), r);
        var bg = (SolidColorBrush)Rec(app, "Skin.CardBg");
        var borda = (SolidColorBrush)Rec(app, "Skin.CardBorder");
        Assert.Equal(Ambientes.ParseHex(Ambientes.Get("noite", false).Card), bg.Color);
        Assert.Equal(Ambientes.ParseHex(Ambientes.Get("noite", false).Line), borda.Color);

        // Contorno: cartão sem preenchimento; trocar o ambiente repinta o contorno.
        SkinManager.Apply("contorno");
        Assert.Equal(Colors.Transparent, bg.Color);
        ThemeManager.Apply("papel", "claro", systemIsLight: false);
        Assert.Equal(Colors.Transparent, bg.Color);
        Assert.Equal(Ambientes.ParseHex(Ambientes.Get("papel", true).Line), borda.Color);

        // Macio: contorno invisível (só folga), preenchimento volta.
        SkinManager.Apply("macio");
        Assert.Equal(Ambientes.ParseHex(Ambientes.Get("papel", true).Card), bg.Color);
        Assert.Equal(Colors.Transparent, borda.Color);
        Assert.Equal(new Thickness(3), Rec(app, "Skin.CardBorderWidth"));
        Assert.NotEqual(default, (BoxShadows)Rec(app, "Skin.CardShadow"));

        // Padrão de volta: valores de antes e sombras originais (sem sobrescrita no Application).
        SkinManager.Apply("padrao");
        Assert.Equal(new CornerRadius(18), Rec(app, "Skin.RadiusCard"));
        Assert.False(app.Resources.ContainsKey("Afs.Sombra.Capa"));
        Assert.Equal(default, (BoxShadows)Rec(app, "Skin.CardShadow"));
    }), TestContext.Current.CancellationToken);

    [Fact]
    public Task ModoLeve_SemSombras_EmQualquerSkin() => TileTests.Sessao.Dispatch(() => MachineArtTests.ComTemaDeVerdade(() =>
    {
        var app = Application.Current!;
        try
        {
            foreach (var skin in Skins.All)
            {
                LightMode.Apply(false);
                SkinManager.Apply(skin.Id);
                LightMode.Apply(true);
                foreach (var chave in LightMode.ShadowKeys.Append("Skin.CardShadow"))
                    Assert.Equal(default, (BoxShadows)Rec(app, chave));
                // Trocar de skin com o modo leve ligado também não traz sombra de volta.
                foreach (var outra in Skins.All)
                {
                    SkinManager.Apply(outra.Id);
                    foreach (var chave in LightMode.ShadowKeys.Append("Skin.CardShadow"))
                        Assert.Equal(default, (BoxShadows)Rec(app, chave));
                }
                // Desligando o modo leve, a sombra volta como a da skin.
                LightMode.Apply(false);
                SkinManager.Apply(skin.Id);
                Assert.Equal(skin.ShadowCard != Skins.None, (BoxShadows)Rec(app, "Skin.CardShadow") != default);
            }
        }
        finally { LightMode.Apply(false); }
    }), TestContext.Current.CancellationToken);

    [Fact]
    public void Painel_EscolherSkin_MostraNaHora_AplicarSalva_CancelarVolta()
    {
        var previews = new List<string>();
        var saved = new List<AppSettings>();
        var vm = new SettingsPanelViewModel(new AppSettings { Skin = "reto" }, (_, _) => { }, saved.Add) { SkinPreview = previews.Add };
        Assert.Equal(5, vm.SkinCards.Count);
        Assert.True(vm.SkinCards.Single(c => c.Id == "reto").IsInUse);
        Assert.False(vm.IsPreview);
        vm.ChooseSkin("macio");
        vm.ChooseSkin("nao-existe");
        Assert.Equal(["macio"], previews);
        Assert.True(vm.IsPreview);
        Assert.True(vm.SkinCards.Single(c => c.Id == "macio").IsSelected);
        Assert.False(vm.SkinCards.Single(c => c.Id == "reto").IsSelected);
        vm.ApplyCommand.Execute(null);
        Assert.Equal("macio", Assert.Single(saved).Skin);

        previews.Clear();
        var vm2 = new SettingsPanelViewModel(new AppSettings { Skin = "reto" }, (_, _) => { }, saved.Add) { SkinPreview = previews.Add };
        vm2.ChooseSkin("contorno");
        vm2.CancelCommand.Execute(null);
        Assert.Equal(["contorno", "reto"], previews);
        Assert.Single(saved);
    }

    private static object Rec(Application app, string chave)
    {
        Assert.True(app.TryGetResource(chave, null, out var v), chave);
        return v!;
    }
}
