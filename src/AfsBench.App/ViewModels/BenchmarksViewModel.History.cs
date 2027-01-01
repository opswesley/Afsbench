using System.Collections.ObjectModel;
using System.Globalization;
using AfsBench.App.Presentation;
using AfsBench.Core.Benchmarks;
using AfsBench.Core.Formatting;
using AfsBench.Core.Games;
using AfsBench.Core.Hardware;
using AfsBench.Core.Overview;
using AfsBench.Core.Presentation;
using AfsBench.Core.Testing;
using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

/// <summary>Benchmarks: resultados salvos, histórico, apagar e desfazer.</summary>
public sealed partial class BenchmarksViewModel
{
    [RelayCommand]
    private void Delete(BenchmarkHistoryRow row)
    {
        EndUndo();
        try
        {
            store.Delete(row.Result.Id);
            // "Apagado. Desfazer" na faixa de cima por alguns segundos.
            deleted = row.Result with { Note = row.Note };
            Message = DeletedMessage;
            CanUndo = true;
            undoTimer = Time.CreateTimer(_ => post(EndUndo), null, UndoFor, Timeout.InfiniteTimeSpan);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message = "Não foi possível apagar: " + ex.Message; }
        Reload();
    }

    /// <summary>Põe de volta o último resultado apagado (enquanto o "Desfazer" está na tela).</summary>
    [RelayCommand]
    private void UndoDelete()
    {
        if (deleted is not { } r)
            return;
        EndUndo();
        try
        {
            store.Save(r);
            Message = "Resultado de volta no histórico.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message = "Não foi possível pôr de volta: " + ex.Message; }
        Reload();
    }

    private void EndUndo()
    {
        undoTimer?.Dispose();
        undoTimer = null;
        deleted = null;
        if (!CanUndo)
            return;
        CanUndo = false;
        if (Message == DeletedMessage)
            Message = null;
    }

    private void SaveResult(BenchmarkResult result, bool once = true)
    {
        // A mesma Estabilidade pode chegar aqui duas vezes (fechamento do programa e o fim normal): grava uma.
        if (once && savedId == result.Id)
            return;
        savedId = result.Id;
        Finished?.Invoke(result);
        try { store.Save(result); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message = "Não foi possível salvar o resultado: " + ex.Message; }
    }

    private string Summary(BenchmarkResult r)
    {
        if (r.Score is not { } score)
            return r.Outcome switch
            {
                nameof(TestOutcome.Abortado) => $"Parado por segurança: {r.Reason}",
                nameof(TestOutcome.Interrompido) => "Benchmark parado. Nada foi salvo como nota.",
                _ => $"O benchmark não rodou: {r.Reason}",
            };
        var text = $"{r.Name}: {Score(r.TestId, score)} {BenchmarkCatalog.Find(r.TestId)?.Unit}.";
        if (BenchmarkComparison.Of(r, history) is { } c)
            text += " " + c.Text + ".";
        if (!r.Reliable)
            text += " As passadas variaram bastante: feche programas e rode de novo para confirmar.";
        return text + " Anote o que mudou no histórico.";
    }

    private void Reload()
    {
        try { history = [.. store.LoadAll()]; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { history = []; }
        foreach (var row in Rows)
        {
            var mine = history.Where(h => h.TestId == row.Test.Id && h.Score is not null && OnShownDrive(h)).OrderBy(h => h.StartedAt).ToList();
            var last = mine.LastOrDefault();
            row.ScoreText = last?.Score is { } s ? Score(row.Test.Id, s) : "-";
            row.UnitText = last is null ? (row.Test.UsesDrive ? "ainda não rodou nesta unidade" : "ainda não rodou") : row.Test.Unit;
            row.WhenText = last?.StartedAt.ToLocalTime().ToString("dd/MM 'às' HH:mm", PtBr);
            var c = last is null ? null : BenchmarkComparison.Of(last, history);
            row.ChangeText = c?.Text;
            row.ChangeKind = c?.Change.ToString();
            row.ShortChange = c is not null ? ShortChange(c, row.Test.LowerIsBetter) : mine.Count == 1 ? "primeira vez" : null;
            row.CountText = mine.Count == 0 ? "" : mine.Count == 1 ? "1 vez" : $"{mine.Count} vezes";
            row.HistoryPoints = [.. mine.TakeLast(HistoryPointsMax).Select(h => h.Score!.Value)];
            row.Reliable = last?.Reliable == true;
            row.IsNew = mine.Count == 0 && row.Test.Part == BenchmarkPart.Memoria;
        }
        foreach (var row in StabilityRows)
            if (!row.IsRunningNow)
                FillStability(row);
        FillHistory();
        // A ficha mostra a melhor nota: muda depois de rodar ou apagar.
        RefreshParts();
    }

    private void FillHistory()
    {
        History.Clear();
        var mine = history.Where(h => h.TestId == Selected.Test.Id && OnShownDrive(h)).OrderByDescending(h => h.StartedAt).ToList();
        foreach (var r in mine)
        {
            var inventory = PcParts?.Invoke();
            var hints = BenchmarkHints.For(r, mine, inventory);
            var test = Selected.Test.Name;
            History.Add(new BenchmarkHistoryRow(r, BenchmarkComparison.Of(r, mine), SaveNote)
            {
                Hints = hints,
                Ai = Ai is { } svc ? new AiExplainState(() => svc.AnalyzeBenchmarkAsync(r, hints, test, inventory is null ? null : "PEÇAS DO PC:\n" + AfsBench.Core.Ai.AiContext.Build(inventory, null, null, []))) { Enabled = svc.Enabled } : null,
            });
        }

        var scored = mine.Where(h => h.Score is not null).OrderBy(h => h.StartedAt).Select(h => h.Score!.Value).ToList();
        ChartLowerIsBetter = Selected.Test.LowerIsBetter;
        ChartValues = scored;
        if (scored.Count < 2)
        {
            ChartPoints = [];
            ChartRange = "";
            return;
        }
        double lo = scored.Min(), hi = scored.Max(), span = Math.Max(hi - lo, hi * 0.05);
        ChartPoints = [.. scored.Select((v, i) => new Point(i * ChartWidth / (scored.Count - 1), ChartHeight - 8 - (v - lo) / span * (ChartHeight - 16)))];
        ChartRange = $"de {Score(Selected.Test.Id, lo)} a {Score(Selected.Test.Id, hi)}";
    }

    private void SaveNote(BenchmarkHistoryRow row, string? note)
    {
        BenchmarkResult? saved;
        try { saved = store.SetNote(row.Result.Id, note); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Message = "Não foi possível salvar a anotação: " + ex.Message;
            return;
        }
        // A lista em memória também muda: trocar de teste e voltar remonta as linhas a partir dela.
        var i = history.FindIndex(h => h.Id == row.Result.Id);
        if (saved is not null && i >= 0)
            history[i] = saved;
    }
}
