using AfsBench.App.ViewModels;
using AfsBench.Core.Benchmarks;
using AfsBench.Core.Sharing;
using AfsBench.Core.Storage;

namespace AfsBench.App.Tests;

public sealed class CompareViewModelTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 21, 20, 0, 0, TimeSpan.Zero);
    private readonly string root = Path.Combine(Path.GetTempPath(), "afsbench-compare", Guid.NewGuid().ToString("N"));

    public void Dispose() { if (Directory.Exists(root)) Directory.Delete(root, true); }

    private static ResultBundle Bundle(string name, double score) => ResultBundle.Create(name, T0, null,
        [new BenchmarkResult(name, "cpu-jogo-v1", "n", "x", T0, T0, "Concluido", null, [], score, 1, null, null, null, null, null)], [], [], []);

    [Fact]
    public async Task Export_ThenImport_ComparesSideBySide()
    {
        var store = new BundleStore(new AppPaths(Path.Combine(root, "app")));
        var outDir = Path.Combine(root, "docs");
        string? revealed = null;
        var score = 100.0;
        var vm = new CompareViewModel(n => Bundle(n, score), store, () => outDir, () => Task.FromResult<string?>(revealed), f => revealed = f)
        {
            ExportName = "com HD",
        };
        vm.Refresh();
        Assert.Single(vm.Choices);

        vm.ExportCommand.Execute(null);
        Assert.NotNull(revealed);
        score = 120; // depois da troca de peça
        await vm.ImportCommand.ExecuteAsync(null);

        Assert.Equal(2, vm.Choices.Count);
        Assert.Equal("Este PC (agora)", vm.Left!.Label);
        Assert.StartsWith("com HD", vm.Right!.Label);
        Assert.True(vm.CanDelete);
        var line = vm.Groups.Single().Lines.Single();
        Assert.Equal("-17%", line.Diff); // o importado (100) é pior que o de agora (120)
        Assert.Equal("Pior", line.Change);

        vm.DeleteCommand.Execute(null);
        Assert.Single(vm.Choices);
    }

    [Fact]
    public async Task ImportingSomethingElse_SaysSo()
    {
        Directory.CreateDirectory(root);
        var junk = Path.Combine(root, "x.afsbench");
        File.WriteAllText(junk, "lixo");
        var vm = new CompareViewModel(n => Bundle(n, 1), new BundleStore(new AppPaths(Path.Combine(root, "app"))), () => root,
            () => Task.FromResult<string?>(junk), _ => { });
        await vm.ImportCommand.ExecuteAsync(null);
        Assert.Equal("Esse arquivo não é um resultado do AfsBench.", vm.Message);
    }
}
