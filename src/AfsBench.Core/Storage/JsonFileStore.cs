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

    public static void Save<T>(string path, T value, JsonTypeInfo<T> typeInfo)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        using (var stream = File.Create(tmp))
            JsonSerializer.Serialize(stream, value, typeInfo);
        File.Move(tmp, path, overwrite: true);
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
