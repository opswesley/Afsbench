using AfsBench.Windows.Drivers;

namespace AfsBench.Windows.Tests.Drivers;

public class AuthenticodeVerifierTests
{
    // dotnet.exe tem assinatura embutida da Microsoft: serve de arquivo assinado conhecido.
    private static readonly string SignedByMicrosoft = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet", "dotnet.exe");

    // O certificado do dotnet.exe tem CN ".NET" (O=Microsoft Corporation).
    [Fact]
    public void SignedFile_RightPublisher_IsTrusted() =>
        Assert.True(AuthenticodeVerifier.IsSignedBy(SignedByMicrosoft, ".NET"));

    [Fact]
    public void RealPawnIoInstaller_IsTrusted()
    {
        var bundled = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "publish", "AfsBench", PawnIoInstaller.BundledRelativePath);
        Assert.SkipUnless(File.Exists(bundled), "pacote ainda não publicado com o instalador do PawnIO");
        Assert.True(AuthenticodeVerifier.IsSignedBy(bundled, PawnIoInstaller.OfficialPublisher));
    }

    [Fact]
    public void SignedFile_OtherPublisher_IsRejected() =>
        Assert.False(AuthenticodeVerifier.IsSignedBy(SignedByMicrosoft, "namazso.eu"));

    [Fact]
    public void UnsignedFile_IsRejected()
    {
        var path = Path.Combine(Path.GetTempPath(), $"afsbench-{Guid.NewGuid():N}.exe");
        File.WriteAllBytes(path, [0x4D, 0x5A, 0, 0]);
        try { Assert.False(AuthenticodeVerifier.IsSignedBy(path, "namazso.eu")); }
        finally { File.Delete(path); }
    }

    [Fact]
    public void TamperedFile_IsRejected()
    {
        var path = Path.Combine(Path.GetTempPath(), $"afsbench-{Guid.NewGuid():N}.exe");
        var bytes = File.ReadAllBytes(SignedByMicrosoft);
        bytes[bytes.Length / 3] ^= 0xFF;
        File.WriteAllBytes(path, bytes);
        try { Assert.False(AuthenticodeVerifier.IsSignedBy(path, ".NET")); }
        finally { File.Delete(path); }
    }

    [Fact]
    public void MissingFile_IsRejected() => Assert.False(AuthenticodeVerifier.IsSignedBy(@"C:\nao\existe.exe", "namazso.eu"));

    // Certificado cancelado (roubado) nunca passa, nem tentando de novo sem conferir o cancelamento.
    [Fact]
    public void RevokedCertificate_IsNeverAccepted() =>
        Assert.False(AuthenticodeVerifier.AcceptResult(AuthenticodeVerifier.CertRevoked, () => 0));

    // Sem internet não dá para perguntar se foi cancelado: vale a assinatura normal (a instalação automática segue).
    [Fact]
    public void Offline_FallsBackToTheNormalSignatureCheck()
    {
        Assert.True(AuthenticodeVerifier.AcceptResult(unchecked((int)0x80092013), () => 0));
        Assert.False(AuthenticodeVerifier.AcceptResult(unchecked((int)0x80092013), () => unchecked((int)0x800B0100)));
    }

    [Fact]
    public void Trusted_DoesNotNeedTheSecondCheck() =>
        Assert.True(AuthenticodeVerifier.AcceptResult(0, () => throw new InvalidOperationException("não devia chamar")));
}

public class PawnIoInstallerTests
{
    [Fact] public void Bundled_And_Trusted_UsesBundled() =>
        Assert.Equal(InstallSource.Bundled, PawnIoInstaller.ChooseSource(bundledExists: true, bundledTrusted: true, wingetAvailable: true));

    // Arquivo na pasta com assinatura errada: não roda, e não tenta outra fonte escondido.
    [Fact] public void Bundled_NotTrusted_IsRejected() =>
        Assert.Equal(InstallSource.Rejected, PawnIoInstaller.ChooseSource(bundledExists: true, bundledTrusted: false, wingetAvailable: true));

    [Fact] public void NoBundled_UsesWinget() =>
        Assert.Equal(InstallSource.Winget, PawnIoInstaller.ChooseSource(bundledExists: false, bundledTrusted: false, wingetAvailable: true));

    [Fact] public void NothingAvailable_OpensWebsite() =>
        Assert.Equal(InstallSource.Website, PawnIoInstaller.ChooseSource(bundledExists: false, bundledTrusted: false, wingetAvailable: false));
}
