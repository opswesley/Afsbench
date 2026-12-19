using AfsBench.Core.Ai;
using AfsBench.Core.Settings;

namespace AfsBench.App.ViewModels;

/// <summary>
/// Chave do SteamGridDB nas configurações, protegida pelo Windows como a da IA. Chave antiga em texto puro continua valendo
/// e é protegida na primeira leitura da tela. Se as configurações não couberem a versão protegida, fica a original (não se perde).
/// </summary>
public static class SteamGridKey
{
    private const string Prefix = "dpapi:";

    public static string Read(SettingsStore store, IKeyProtector protector)
    {
        var stored = store.Load().SteamGridDbKey;
        return stored.StartsWith(Prefix, StringComparison.Ordinal) ? protector.Unprotect(stored) ?? "" : stored;
    }

    /// <summary>Lê e, se ainda estiver em texto puro, grava protegida.</summary>
    public static string Migrate(SettingsStore store, IKeyProtector protector)
    {
        var stored = store.Load().SteamGridDbKey;
        if (stored.Length == 0 || stored.StartsWith(Prefix, StringComparison.Ordinal))
            return Read(store, protector);
        try { Write(store, protector, stored); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return stored;
    }

    public static void Write(SettingsStore store, IKeyProtector protector, string key)
    {
        var value = key;
        if (key.Length > 0)
        {
            try
            {
                var safe = protector.Protect(key);
                if (new AppSettings { SteamGridDbKey = safe }.Normalize().SteamGridDbKey == safe)
                    value = safe;
            }
            catch (System.Security.Cryptography.CryptographicException) { }
        }

        var current = store.Load();
        if (current.SteamGridDbKey != value)
            store.Save(current with { SteamGridDbKey = value });
    }
}
