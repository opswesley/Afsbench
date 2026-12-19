using AfsBench.Core.Storage;

namespace AfsBench.Core.Settings;

/// <param name="lockRetries">Quantas vezes tentar de novo (a cada 200 ms) quando o arquivo está bloqueado.</param>
public sealed class SettingsStore(AppPaths paths, int lockRetries = 5)
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(200);
    private AppSettings? lastGood;
    // Várias telas salvam ao mesmo tempo e usam o mesmo arquivo .tmp.
    private readonly Lock gate = new();

    // O arquivo existe mas nunca deu para ler (antivírus segurando na abertura): o que a tela tem são os padrões, e
    // salvar isso apagaria as configurações da pessoa.
    private bool blind;

    /// <summary>
    /// Lê as configurações. Se o arquivo está em uso (antivírus, outra tela salvando), espera um pouco e tenta de novo;
    /// se continuar preso, devolve a última leitura boa (ou os padrões, sem deixar salvar por cima).
    /// </summary>
    public AppSettings Load()
    {
        lock (gate)
            return LoadCore();
    }

    private AppSettings LoadCore()
    {
        for (var attempt = 0; ; attempt++)
        {
            var raw = JsonFileStore.TryLoad(paths.SettingsFile, AfsBenchJsonContext.Default.AppSettings);
            if (raw is not null)
            {
                blind = false;
                return lastGood = raw.Normalize();
            }
            if (!JsonFileStore.IsLocked(paths.SettingsFile))
                break;
            if (attempt >= lockRetries)
            {
                if (lastGood is { } known)
                    return known;
                blind = true;
                return new AppSettings().Normalize();
            }
            Thread.Sleep(RetryDelay);
        }
        blind = false;
        return new AppSettings().Normalize();
    }

    /// <summary>
    /// Salva. Se as configurações de agora vieram dos padrões porque o arquivo estava preso, não grava por cima:
    /// perde-se só esta mudança, e não todas as configurações.
    /// </summary>
    public void Save(AppSettings settings)
    {
        lock (gate)
            SaveCore(settings);
    }

    private void SaveCore(AppSettings settings)
    {
        if (blind && File.Exists(paths.SettingsFile))
        {
            if (JsonFileStore.TryLoad(paths.SettingsFile, AfsBenchJsonContext.Default.AppSettings) is { } onDisk)
            {
                lastGood = onDisk.Normalize();
                blind = false;
            }
            return;
        }
        blind = false;
        JsonFileStore.Save(paths.SettingsFile, settings.Normalize(), AfsBenchJsonContext.Default.AppSettings);
        lastGood = settings.Normalize();
    }
}
