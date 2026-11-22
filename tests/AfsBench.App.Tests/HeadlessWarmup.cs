using AfsBench.App.Tests;

// Abre a sessão headless antes de qualquer teste, para a thread dela ser a dona do Dispatcher. Com o Skia de
// verdade, outro teste pegando o Dispatcher antes fazia a montagem do app falhar de vez em quando.
[assembly: AssemblyFixture(typeof(HeadlessWarmup))]

namespace AfsBench.App.Tests;

public sealed class HeadlessWarmup
{
    public HeadlessWarmup()
    {
        // Carrega o AfsBench antes, para o Tile.axaml ser achado.
        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(AfsBench.App.Controls.Tile).TypeHandle);
        TileTests.Sessao.Dispatch(() => { }, CancellationToken.None).GetAwaiter().GetResult();
    }
}
