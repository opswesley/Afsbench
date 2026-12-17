using AfsBench.App.Controls;
using AfsBench.App.Theme;
using AfsBench.App.ViewModels;
using AfsBench.App.Views;
using AfsBench.Core.Settings;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace AfsBench.App.Tests;

// Parte da conferência final: os temas novos (Início e Hardware, claro e escuro) e o alinhamento dos ícones do dock.
public sealed partial class ConferenciaFinalTests
{
    private static readonly string[] Novos = ["areia", "floresta", "rosaneon", "oceano", "vinhoeouro", "pretopuro", "ultravioleta", "personalizado"];

    [Fact]
    public Task Temas_Novos_RenderizamInicioEHardware_ClaroEEscuro() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        using var mundo = NovoMundo(semLeitura: false);
        var antes = Ambientes.Custom;
        var variante = Application.Current!.RequestedThemeVariant;
        try
        {
            foreach (var id in Novos)
                foreach (var claro in new[] { false, true })
                {
                    // O personalizado tem a base própria: a base clara usa as cores padrão claras e vice-versa.
                    Ambientes.Custom = CustomTheme.DefaultFor(claro);
                    ThemeManager.Apply(id, claro ? "claro" : "escuro", systemIsLight: false);
                    var janela = NovoShell(mundo, 1600, 900, admin: true);
                    try
                    {
                        var shell = (ShellViewModel)janela.DataContext!;
                        foreach (var (titulo, tela) in new[] { ("Início", "inicio"), ("Peças", "hardware") })
                        {
                            var area = shell.Areas.First(a => a.Tabs.Any(t => t.Title == titulo));
                            shell.SelectedArea = area;
                            shell.SelectedTab = area.Tabs.First(t => t.Title == titulo);
                            Atualizar(janela);
                            var (bmp, pintados) = MachineArtTests.Renderizar(janela, 1600, 900);
                            Assert.True(pintados > 1600 * 900 / 2, $"{id}/{claro}/{tela}: só {pintados} pixels pintados");
                            MachineArtTests.Salvar(bmp, $"temas-novos/{id}-{(claro ? "claro" : "escuro")}-{tela}");
                            bmp.Dispose();
                            var falhas = new HashSet<string>();
                            Conferir(janela, $"{id}/{tela}", falhas);
                            Assert.True(falhas.Count == 0, string.Join("\n", falhas));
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
            Ambientes.Custom = antes;
            ThemeManager.Apply("noite", "escuro", systemIsLight: false);
            Application.Current!.RequestedThemeVariant = variante;
        }
    }), TestContext.Current.CancellationToken);

    private static void Dispatcher_Run() => Avalonia.Threading.Dispatcher.UIThread.RunJobs();

    [Fact]
    public Task Dock_IconeCentralizadoSobreORotulo_NosSeisBotoes() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        using var mundo = NovoMundo(semLeitura: false);
        ThemeManager.Apply("noite", "escuro", systemIsLight: false);
        var janela = NovoShell(mundo, 1600, 900, admin: true);
        try
        {
            var dock = janela.GetVisualDescendants().OfType<ListBox>().First(l => l.Classes.Contains("dock"));
            var itens = dock.GetVisualDescendants().OfType<ListBoxItem>().ToList();
            Assert.Equal(6, itens.Count);
            foreach (var item in itens)
            {
                var icone = item.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().First();
                var rotulo = item.GetVisualDescendants().OfType<TextBlock>().First();
                var ci = icone.TranslatePoint(new Point(icone.Bounds.Width / 2, 0), janela)!.Value.X;
                var cr = rotulo.TranslatePoint(new Point(rotulo.Bounds.Width / 2, 0), janela)!.Value.X;
                Assert.True(Math.Abs(ci - cr) <= 1.0, $"{rotulo.Text}: ícone em {ci:0.0}, rótulo em {cr:0.0}");
                // O desenho em si (não só a caixa): o meio dos pixels pintados fica no meio do rótulo.
                var (bmp, _) = MachineArtTests.Renderizar(icone, (int)icone.Width, (int)icone.Height);
                var w = (int)icone.Width;
                var buf = new byte[w * 4 * (int)icone.Height];
                var h = System.Runtime.InteropServices.GCHandle.Alloc(buf, System.Runtime.InteropServices.GCHandleType.Pinned);
                try { bmp.CopyPixels(new PixelRect(0, 0, w, (int)icone.Height), h.AddrOfPinnedObject(), buf.Length, w * 4); }
                finally { h.Free(); }
                bmp.Dispose();
                int min = w, max = -1;
                for (var i = 0; i < buf.Length; i += 4)
                    if (buf[i + 3] > 40) { var x = i / 4 % w; min = Math.Min(min, x); max = Math.Max(max, x); }
                Assert.True(max >= min, $"{rotulo.Text}: ícone não desenhou nada");
                var desenhado = ci - w / 2.0 + (min + max + 1) / 2.0;
                Assert.True(Math.Abs(desenhado - cr) <= 1.0, $"{rotulo.Text}: desenho em {desenhado:0.0}, rótulo em {cr:0.0} (pixels {min}..{max} de {w}; Data {icone.Data!.Bounds}; Path {icone.Bounds})");
            }
        }
        finally
        {
            janela.Close();
            Dispatcher_Run();
        }
    }), TestContext.Current.CancellationToken);
}
