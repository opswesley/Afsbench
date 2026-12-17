using System.ComponentModel;
using System.Globalization;
using AfsBench.App.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace AfsBench.App.Overlay.Styles;

/// <summary>
/// Liga uma tela do overlay ao OverlayViewModel para os textos derivados (ms de um fps, "REC 00:42") e para as duas
/// opções (nome do jogo e logo). Só escuta o view model enquanto a tela está montada, para telas soltas não o prenderem.
/// </summary>
internal sealed class LoteBLigacao
{
    private readonly Control _tela;
    private readonly Action<OverlayViewModel> _atualizar;
    private OverlayViewModel? _vm;
    private bool _escutando;

    public LoteBLigacao(Control tela, Action<OverlayViewModel> atualizar)
    {
        _tela = tela;
        _atualizar = atualizar;
        tela.DataContextChanged += (_, _) => Trocar();
        tela.AttachedToVisualTree += (_, _) => Escutar(true);
        tela.DetachedFromVisualTree += (_, _) => Escutar(false);
    }

    private void Trocar()
    {
        Escutar(false);
        _vm = _tela.DataContext as OverlayViewModel;
        if (_vm is not null) _atualizar(_vm);
        if (_tela.IsAttachedToVisualTree()) Escutar(true);
    }

    private void Escutar(bool ligar)
    {
        if (_vm is null) return;
        if (ligar && !_escutando)
        {
            _vm.PropertyChanged += Mudou;
            _escutando = true;
            _atualizar(_vm);
        }
        else if (!ligar && _escutando)
        {
            _vm.PropertyChanged -= Mudou;
            _escutando = false;
        }
    }

    private void Mudou(object? sender, PropertyChangedEventArgs e)
    {
        if (_vm is not null) _atualizar(_vm);
    }
}

internal static class LoteBTextos
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>Número inteiro já formatado ("131") ou NaN quando falta ("-").</summary>
    public static double Numero(string? s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v) ? v : double.NaN;

    /// <summary>Milissegundos de um fps ("88" vira 11,4), ou null sem leitura.</summary>
    public static double? MsDeFps(string? fps) => Numero(fps) is var v && v > 0 ? 1000 / v : null;

    /// <summary>"11,4 ms" de um fps, ou "-" sem leitura.</summary>
    public static string TextoMs(string? fps) => MsDeFps(fps) is { } ms ? ms.ToString("0.0", PtBr) + " ms" : "-";

    /// <summary>"● Gravando 00:42" vira "REC 00:42"; null (sem gravação) continua null.</summary>
    public static string? Rec(string? gravando)
    {
        if (string.IsNullOrWhiteSpace(gravando)) return null;
        var t = gravando.Trim();
        return "REC " + t[(t.LastIndexOf(' ') + 1)..];
    }

    /// <summary>Número com o sufixo, mas "-" sozinho quando não há leitura (nada de "-°").</summary>
    public static string Com(string? valor, string sufixo) => string.IsNullOrEmpty(valor) || valor == "-" ? "-" : valor + sufixo;

    public static bool TemNome(OverlayViewModel vm) => vm.ShowGameName && !string.IsNullOrWhiteSpace(vm.GameTitle);
}
