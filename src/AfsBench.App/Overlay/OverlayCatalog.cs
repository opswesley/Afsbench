using AfsBench.App.Overlay.Styles;
using Avalonia.Controls;

namespace AfsBench.App.Overlay;

/// <summary>Os 30 modelos do overlay, na ordem e com os nomes do anexo aprovado.</summary>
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
        new("personalizado", "31. Personalizado (você escolhe o que aparece)", () => new PersonalizadoView()),
    ];

    public static Entry Get(string? id) => All.FirstOrDefault(e => e.Id == id) ?? All[2];
}
