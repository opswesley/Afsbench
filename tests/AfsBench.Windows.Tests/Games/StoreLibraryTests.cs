using AfsBench.Core.Games;
using AfsBench.Windows.Games;

namespace AfsBench.Windows.Tests.Games;

public class StoreLibraryTests
{
    [Fact]
    public void LibraryPaths_FormatoNovo()
    {
        var root = VdfReader.Parse("\"libraryfolders\" { \"0\" { \"path\" \"C:\\\\Steam\" } \"1\" { \"path\" \"D:\\\\Jogos\" } }").Child("libraryfolders")!;
        Assert.Equal([@"C:\Steam", @"D:\Jogos"], StoreLibrary.LibraryPaths(root));
    }

    [Fact]
    public void LibraryPaths_FormatoAntigo()
    {
        var root = VdfReader.Parse("\"LibraryFolders\" { \"TimeNextStatsReport\" \"123\" \"ContentStatsID\" \"9\" \"1\" \"D:\\\\Jogos\" \"2\" \"E:\\\\Games\" }").Child("LibraryFolders")!;
        Assert.Equal([@"D:\Jogos", @"E:\Games"], StoreLibrary.LibraryPaths(root));
    }
}
