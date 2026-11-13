using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using AfsBench.Core.Hardware;
using AfsBench.Core.Settings;

namespace AfsBench.Core.Storage;

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(HardwareInventory))]
[JsonSerializable(typeof(AppSettings))]
internal sealed partial class AfsBenchJsonContext : JsonSerializerContext;

/// <summary>
/// Leitura e escrita de JSON local. Só tipos conhecidos (source generator, sem polimorfismo).
/// Arquivo ilegível é posto de lado com outro nome em vez de derrubar o programa.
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
        var target = Path.Combine(
            Path.GetDirectoryName(path)!,
            $"{Path.GetFileNameWithoutExtension(path)}.corrompido-{stamp}.json");
        File.Move(path, target, overwrite: true);
    }
}
