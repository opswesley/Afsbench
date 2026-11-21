using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;

namespace AfsBench.Windows.Drivers;

/// <summary>
/// Confere a assinatura digital (Authenticode) de um executável antes de o programa — que roda como
/// administrador — executá-lo: a assinatura precisa ser válida E ser do publicador esperado.
/// </summary>
public static partial class AuthenticodeVerifier
{
    private static readonly Guid GenericVerifyV2 = new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
    private const uint UiNone = 2;
    private const uint RevokeNone = 0;
    private const uint ChoiceFile = 1;
    private const uint StateActionVerify = 1;
    private const uint StateActionClose = 2;

    /// <param name="publisherCommonName">CN do certificado do publicador, ex.: "namazso.eu".</param>
    public static bool IsSignedBy(string path, string publisherCommonName)
    {
        if (!File.Exists(path))
            return false;
        return IsTrusted(path) && SignerCommonName(path) == publisherCommonName;
    }

    private static string? SignerCommonName(string path)
    {
        try
        {
#pragma warning disable SYSLIB0057 // não há substituto para ler o certificado de um arquivo assinado
            using var cert = new X509Certificate2(X509Certificate.CreateFromSignedFile(path));
#pragma warning restore SYSLIB0057
            return cert.GetNameInfo(X509NameType.SimpleName, forIssuer: false);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static unsafe bool IsTrusted(string path)
    {
        fixed (char* filePath = path)
        {
            var file = new WintrustFileInfo { cbStruct = (uint)sizeof(WintrustFileInfo), pcwszFilePath = (IntPtr)filePath };
            var data = new WintrustData
            {
                cbStruct = (uint)sizeof(WintrustData),
                dwUIChoice = UiNone,
                fdwRevocationChecks = RevokeNone,
                dwUnionChoice = ChoiceFile,
                pFile = (IntPtr)(&file),
                dwStateAction = StateActionVerify,
            };
            var action = GenericVerifyV2;
            var result = WinVerifyTrust(new IntPtr(-1), ref action, ref data);
            data.dwStateAction = StateActionClose;
            WinVerifyTrust(new IntPtr(-1), ref action, ref data);
            return result == 0;
        }
    }

    [LibraryImport("wintrust.dll")]
    private static partial int WinVerifyTrust(IntPtr hwnd, ref Guid action, ref WintrustData data);

    [StructLayout(LayoutKind.Sequential)]
    private struct WintrustFileInfo
    {
        public uint cbStruct;
        public IntPtr pcwszFilePath;
        public IntPtr hFile;
        public IntPtr pgKnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WintrustData
    {
        public uint cbStruct;
        public IntPtr pPolicyCallbackData;
        public IntPtr pSIPClientData;
        public uint dwUIChoice;
        public uint fdwRevocationChecks;
        public uint dwUnionChoice;
        public IntPtr pFile;
        public uint dwStateAction;
        public IntPtr hWVTStateData;
        public IntPtr pwszURLReference;
        public uint dwProvFlags;
        public uint dwUIContext;
        public IntPtr pSignatureSettings;
    }
}
