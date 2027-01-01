using AfsBench.Windows.Apps;
using AfsBench.Windows.Security;
using System.Security.AccessControl;
using System.Security.Principal;

namespace AfsBench.Windows.Tests.Apps;

public sealed class WingetLocatorTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), $"afsbench-wa-{Guid.NewGuid():N}");

    public WingetLocatorTests() => Directory.CreateDirectory(root);
    public void Dispose() => Directory.Delete(root, recursive: true);

    private void Package(string folder, bool withWinget = true)
    {
        var dir = Directory.CreateDirectory(Path.Combine(root, folder)).FullName;
        if (withWinget)
            File.WriteAllBytes(Path.Combine(dir, "winget.exe"), [0x4D, 0x5A]);
    }

    // Com várias versões instaladas, usa a mais nova que tem o winget.exe (comparando número, não texto).
    [Fact]
    public void PicksTheNewestVersionThatHasWinget()
    {
        Package("Microsoft.DesktopAppInstaller_1.9.2000.0_x64__8wekyb3d8bbwe");
        Package("Microsoft.DesktopAppInstaller_1.24.25200.0_x64__8wekyb3d8bbwe");
        Package("Microsoft.DesktopAppInstaller_1.30.0.0_x64__8wekyb3d8bbwe", withWinget: false);

        Assert.Equal(Path.Combine(root, "Microsoft.DesktopAppInstaller_1.24.25200.0_x64__8wekyb3d8bbwe", "winget.exe"),
            WingetLocator.Find(root));
    }

    // Pacote com outro código de publicador (não é o da Microsoft) é ignorado.
    [Fact]
    public void IgnoresPackagesFromAnotherPublisher()
    {
        Package("Microsoft.DesktopAppInstaller_9.0.0.0_x64__outropublicador");
        Assert.Null(WingetLocator.Find(root));
    }

    [Fact]
    public void MissingFolder_ReturnsNull() => Assert.Null(WingetLocator.Find(Path.Combine(root, "nao-existe")));
}

public class ProtectedFolderBackupTests
{
    [Fact]
    public void PastaComCopiaDeSegurancaGuardada_NaoEApagadaNaLimpeza()
    {
        var run = Path.Combine(Path.GetTempPath(), "afs-run-" + Guid.NewGuid().ToString("N"));
        var work = Path.Combine(run, "AfsBench-atualizacao");
        Directory.CreateDirectory(work);
        try
        {
            Assert.False(ProtectedFolder.HoldsBackup(run));
            File.WriteAllText(Path.Combine(work, AfsBench.Core.Updates.UpdateInstaller.KeepBackupMarker), "x");
            Assert.True(ProtectedFolder.HoldsBackup(run));
        }
        finally { Directory.Delete(run, true); }
    }
}

public class ProtectedFolderTests
{
    // Só Administradores e o Windows (SYSTEM), e nada herdado da pasta de cima (onde qualquer um pode gravar).
    [Fact]
    public void AdminOnly_GrantsOnlyAdministratorsAndSystem()
    {
        var security = ProtectedFolder.AdminOnly();
        Assert.True(security.AreAccessRulesProtected);
        var who = security.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>()
            .Select(r => (SecurityIdentifier)r.IdentityReference).ToHashSet();
        Assert.Equal(new HashSet<SecurityIdentifier>
        {
            new(WellKnownSidType.BuiltinAdministratorsSid, null),
            new(WellKnownSidType.LocalSystemSid, null),
        }, who);
    }

    // Os instaladores ficam fora da pasta do usuário.
    [Fact]
    public void Root_IsNotInTheUserProfile() =>
        Assert.False(ProtectedFolder.Root.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), StringComparison.OrdinalIgnoreCase));
}
