using System.Text.Encodings.Web;
using System.Text.Json;

namespace Lumikey.Core.Storage;

/// <summary>
/// Liest und schreibt eine JSON-Datei. Schreiben erfolgt atomar (temporäre Datei, dann ersetzen),
/// damit bei einem Absturz keine halbe Datei zurückbleibt. Beschädigte Dateien werden beiseitegelegt
/// statt überschrieben.
/// </summary>
public static class JsonFileStore
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>Ergebnis des Ladens.</summary>
    public sealed record LoadResult<T>(T Value, bool FileExisted, string? CorruptBackupPath);

    public static LoadResult<T> Load<T>(string path, Func<T> fallback)
    {
        if (!File.Exists(path))
        {
            return new(fallback(), false, null);
        }

        try
        {
            using var stream = File.OpenRead(path);
            var value = JsonSerializer.Deserialize<T>(stream, Options);
            return value is null ? new(fallback(), true, null) : new(value, true, null);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException)
        {
            var backup = MoveAsideCorrupt(path);
            return new(fallback(), true, backup);
        }
    }

    /// <summary>Schreibt die Datei nur, wenn sich ihr Inhalt ändert.</summary>
    public static void Save<T>(string path, T value)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(value, Options);
        if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(json))
        {
            return;
        }

        var directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(directory);

        var temp = path + ".tmp";
        File.WriteAllBytes(temp, json);
        File.Move(temp, path, overwrite: true);
    }

    private static string MoveAsideCorrupt(string path)
    {
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        var backup = Path.ChangeExtension(path, $".defekt-{stamp}.json");
        File.Move(path, backup, overwrite: true);
        return backup;
    }
}
