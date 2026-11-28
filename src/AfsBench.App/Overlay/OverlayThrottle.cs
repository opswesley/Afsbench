namespace AfsBench.App.Overlay;

/// <summary>
/// Guarda o resultado de uma consulta cara (a janela do jogo, por exemplo) e só consulta de novo depois do prazo,
/// quando a chave muda ou quando <see cref="Invalidate"/> é chamado (a janela em primeiro plano mudou).
/// </summary>
internal sealed class ThrottledQuery<TKey, TValue>(TimeSpan period, Func<DateTime>? now = null) where TKey : notnull
{
    private readonly Func<DateTime> clock = now ?? (() => DateTime.UtcNow);
    private bool has;
    private TKey? key;
    private TValue? value;
    private DateTime at;

    public TValue? Get(TKey wanted, Func<TKey, TValue?> query)
    {
        var t = clock();
        if (has && EqualityComparer<TKey>.Default.Equals(key, wanted) && t - at < period)
            return value;
        value = query(wanted);
        key = wanted;
        at = t;
        has = true;
        return value;
    }

    public void Invalidate() => has = false;
}

/// <summary>
/// Põe o overlay "sempre por cima" só quando precisa: ao perder o topo ou quando a janela em primeiro plano muda.
/// Repetir o pedido a cada atualização pode fazer o Windows recompor a tela e atrapalha jogos em tela cheia sem borda.
/// </summary>
internal sealed class TopmostGuard(Func<nint, bool> isTopmost, Action<nint> keepOnTop)
{
    /// <summary>Chamado a cada atualização: só age se a janela perdeu o topo. Devolve true se pediu o topo.</summary>
    public bool Check(nint hwnd)
    {
        if (isTopmost(hwnd))
            return false;
        keepOnTop(hwnd);
        return true;
    }

    /// <summary>A janela em primeiro plano mudou: pede o topo de qualquer jeito.</summary>
    public void Force(nint hwnd) => keepOnTop(hwnd);
}
