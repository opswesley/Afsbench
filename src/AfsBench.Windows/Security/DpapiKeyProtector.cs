using System.Security.Cryptography;
using System.Text;
using AfsBench.Core.Ai;

namespace AfsBench.Windows.Security;

/// <summary>Guarda a chave da IA com a proteção do Windows (DPAPI, só este usuário e este PC pode abrir).</summary>
public sealed class DpapiKeyProtector : IKeyProtector
{
    private const string Prefix = "dpapi:";
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("AfsBench.Ai.v1");

    public string Protect(string plain)
    {
        if (string.IsNullOrEmpty(plain))
            return "";
        var data = ProtectedData.Protect(Encoding.UTF8.GetBytes(plain), Entropy, DataProtectionScope.CurrentUser);
        return Prefix + Convert.ToBase64String(data);
    }

    public string? Unprotect(string stored)
    {
        if (string.IsNullOrEmpty(stored) || !stored.StartsWith(Prefix, StringComparison.Ordinal))
            return null;
        try
        {
            var data = ProtectedData.Unprotect(Convert.FromBase64String(stored[Prefix.Length..]), Entropy, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(data);
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            return null;
        }
    }
}
