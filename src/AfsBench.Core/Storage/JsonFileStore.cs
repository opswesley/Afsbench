using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using AfsBench.Core.Hardware;
using AfsBench.Core.Settings;

namespace AfsBench.Core.Storage;

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(AppSettings))]
internal sealed partial class AfsBenchJsonContext : JsonSerializerContext;

// Inventário: JSON válido mas incompleto ({} ou listas null) é tratado como corrompido,
// em vez de virar um objeto com campos obrigatórios nulos.
[JsonSourceGenerationOptions(WriteIndented = true, RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(HardwareInventory))]
internal sealed partial class InventoryJsonContext : JsonSerializerContext;

/// <summary>
/// Leitura e escrita de JSON local. Só tipos conhecidos (source generator, sem polimorfismo).
/// Arquivo ilegível é posto de lado com outro nome em vez de derrubar o programa; arquivo
/// bloqueado (editor, antivírus) só é ignorado nesta leitura.
/// </summary>
public static class JsonFileStore
{
    public static T? TryLoad<T>(string path, JsonTypeInfo<T> typeInfo) where T : class
    {
        if (!File.Exists(path))
            return null;

        try
        {
            using var stream = File.OpenRead(path);
            return JsonSerializer.Deserialize(stream, typeInfo);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or ArgumentException)
        {
            QuarantineCorrupted(path);
            return null;
        }
    }

    /// <summary>O arquivo existe mas está preso por outro programa (antivírus, editor)?</summary>
    public static bool IsLocked(string path)
    {
        if (!File.Exists(path))
            return false;
        try
        {
            using var _ = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    /// <summary>
    /// Grava num arquivo à parte, garante que chegou no disco e só então troca pelo antigo: se faltar energia, fica o
    /// arquivo velho inteiro ou o novo inteiro, nunca um vazio. Se o antigo estiver preso (antivírus), tenta de novo por ~1 s.
    /// </summary>
    public static void Save<T>(string path, T value, JsonTypeInfo<T> typeInfo)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        try
        {
            using var stream = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None);
            JsonSerializer.Serialize(stream, value, typeInfo);
            stream.Flush(flushToDisk: true);
        }
        catch
        {
            try { File.Delete(tmp); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            throw;
        }
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                File.Move(tmp, path, overwrite: true);
                return;
            }
            catch (Exception ex) when (attempt < 5 && ex is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(200);
            }
            catch
            {
                try { File.Delete(tmp); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
                throw;
            }
        }
    }

    private static void QuarantineCorrupted(string path)
    {
        var stamp = DateTime.Now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
        // Extensão não é .json: senão os carregadores que listam *.json pegam o arquivo de novo e ele é posto de lado a cada leitura
        var name = Path.GetFileNameWithoutExtension(path);
        var old = name.IndexOf(".corrompido-", StringComparison.Ordinal);
        if (old >= 0)
            name = name[..old]; // arquivo de versão antiga que ainda termina em .json: não deixa o nome crescer
        var target = Path.Combine(Path.GetDirectoryName(path)!, $"{name}.json.corrompido-{stamp}");
        try { File.Move(path, target, overwrite: true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
