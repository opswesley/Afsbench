using AfsBench.App.Overlay.Styles;
using Avalonia.Controls;

namespace AfsBench.App.Overlay;

/// <summary>Os modelos do overlay, na ordem do seletor: os 30 do anexo aprovado, os escolhidos na galeria de dezembro e o personalizado.</summary>
public static class OverlayCatalog
{
    public sealed record Entry(string Id, string Name, Func<Control> Create);

    public static IReadOnlyList<Entry> All { get; } =
    [
        new("grande", "1. Painel grande", () => new GrandeView()),
        new("medio", "2. Painel com aviso", () => new MedioView()),
        new("vidro", "3. Vidro arredondado", () => new VidroView()),
        new("faixa", "4. Faixa de transmissão", () => new FaixaView()),
        new("gauges", "5. Velocímetros", () => new GaugesView()),
        new("cyber", "6. Cyber chanfrado", () => new CyberView()),
        new("coluna", "7. Coluna lateral", () => new ColunaView()),
        new("placar", "8. Placar de campeonato", () => new PlacarView()),
        new("holo", "9. Holográfico", () => new HoloView()),
        new("vitrine", "10. Vitrine da placa", () => new VitrineView()),
        new("aneis", "11. Anel da placa", () => new AnelView()),
        new("sunset", "12. Pôr do sol", () => new SunsetView()),
        new("fita", "13. Fita diagonal", () => new FitaView()),
        new("luta", "14. Placar de luta", () => new LutaView()),
        new("claro", "15. Vidro claro", () => new ClaroView()),
        new("carbono", "16. Fibra de carbono", () => new CarbonoView()),
        new("pecas", "17. Colorido por peça", () => new PecasView()),
        new("capsula", "18. Cápsula central", () => new CapsulaView()),
        new("arco", "19. Arco de topo", () => new ArcoView()),
        new("rodape", "20. Rodapé com a placa", () => new RodapeView()),
        new("c3d", "21. Cartões em 3D", () => new Cartoes3dView()),
        new("vasas", "22. Vidro em asas", () => new VidroAsasView()),
        new("aovivo", "23. Ao vivo", () => new AoVivoView()),
        new("torre", "24. Torre de tempos", () => new TorreView()),
        new("nave", "25. Painel de nave", () => new NaveView()),
        new("vidro-placa", "26. Vidro com a placa", () => new VidroPlacaView()),
        new("tatico", "27. Tático", () => new TaticoView()),
        new("bench", "28. Tabela de benchmark", () => new BenchView()),
        new("synth", "29. Synthwave escuro", () => new SynthView()),
        new("build", "30. Montagem do PC", () => new BuildView()),
        new("mesa", "31. Mesa de benchmark", () => new MesaView()),
        new("terminal", "32. Terminal verde", () => new TerminalView()),
        new("labquadros", "33. Laboratório de quadros", () => new LabQuadrosView()),
        new("placacpu", "34. Placa e processador", () => new PlacaCpuView()),
        new("tendencias", "35. Linhas com tendência", () => new TendenciasView()),
        new("placarfps", "36. Placar de FPS", () => new PlacarFpsView()),
        new("tickador", "37. Tickador", () => new TickadorView()),
        new("dockicones", "38. Dock de ícones", () => new DockIconesView()),
        new("aurora", "39. Aurora", () => new AuroraView()),
        new("nascer", "40. Nascer do sol", () => new NascerSolView()),
        new("fumaca", "41. Fumaça", () => new FumacaView()),
        new("polaroide", "42. Polaroide", () => new PolaroideView()),
        new("pilulas", "43. Pílulas", () => new PilulasView()),
        new("linhatempo", "44. Linha do tempo", () => new LinhaTempoView()),
        new("boletim", "45. Boletim", () => new BoletimView()),
        new("geforcepainel", "46. GeForce painel", () => new GeForcePainelView()),
        new("geforcefaixa", "47. GeForce faixa", () => new GeForceFaixaView()),
        new("ryzenpainel", "48. Ryzen painel", () => new RyzenPainelView()),
        new("ryzenfaixa", "49. Ryzen faixa", () => new RyzenFaixaView()),
        new("verdevermelho", "50. Verde e vermelho", () => new VerdeVermelhoView()),
        new("radeonpainel", "51. Radeon painel", () => new RadeonPainelView()),
        new("placaprocunidos", "52. Placa e processador unidos", () => new PlacaProcUnidosView()),
        new("relatorio", "53. Relatório completo", () => new RelatorioView()),
        new("ficha", "54. Ficha do jogo", () => new FichaJogoView()),
        new("planilha", "55. Planilha", () => new PlanilhaView()),
        new("placaresportivo", "56. Placar esportivo", () => new PlacarEsportivoView()),
        new("cartaoglass", "57. Cartão glass benchmark", () => new CartaoGlassView()),
        new("radar", "58. Radar", () => new RadarView()),
        new("geforcevertical", "59. GeForce vertical", () => new GeForceVerticalView()),
        new("geforcelarga", "60. GeForce faixa larga", () => new GeForceLargaView()),
        new("radeonvertical", "61. Radeon vertical", () => new RadeonVerticalView()),
        new("radeonlarga", "62. Radeon faixa larga", () => new RadeonLargaView()),
        new("placaciano", "63. Placa neutra ciano", () => new PlacaCianoView()),
        new("placaambar", "64. Placa neutra âmbar", () => new PlacaAmbarView()),
        new("personalizado", "65. Personalizado (você escolhe o que aparece)", () => new PersonalizadoView()),
    ];

    public static Entry Get(string? id) => All.FirstOrDefault(e => e.Id == id) ?? All[2];
}
