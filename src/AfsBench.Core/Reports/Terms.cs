namespace AfsBench.Core.Reports;

/// <summary>Explicações dos termos de FPS e gargalo, iguais no programa (o "?" das telas) e no relatório.</summary>
public static class Terms
{
    public const string Fps = "Quantos quadros por segundo a placa entregou, em média, no tempo medido. Mais é mais fluido.";

    public const string OnePercentLow =
        "A média dos 1% de quadros mais lentos. Mostra as travadinhas que a média esconde: com média 60 e 1% low 20, " +
        "o jogo engasga mesmo parecendo bom no número. Quanto mais perto da média, mais liso o jogo.";

    public const string PointOnePercentLow =
        "Igual ao 1% low, mas só os 0,1% piores quadros. Pega as travadas raras e fortes, como carregamento de área " +
        "ou shader sendo compilado.";

    public const string MinMax =
        "Mín e Máx: o pior e o melhor segundo da partida (a média de FPS dentro de cada segundo). " +
        "Pausas, Alt+Tab e telas de carregamento ficam de fora.";

    public const string Bottleneck =
        "A peça que está segurando o FPS. Limitado pela GPU é o normal em jogo pesado; limitado pela CPU quer dizer " +
        "que o processador não acompanha a placa de vídeo.";
}
