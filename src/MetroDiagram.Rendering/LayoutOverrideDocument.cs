using System.Text.Json;
using System.Text.Json.Serialization;

namespace MetroDiagram.Rendering;

public sealed class LayoutOverrideDocument
{
    public int Version { get; set; } = 1;

    public Dictionary<string, StationLayoutOverride> Stations { get; set; } = new(StringComparer.Ordinal);

    public Dictionary<string, LabelLayoutOverride> Labels { get; set; } = new(StringComparer.Ordinal);

    // User-added bend points on the edge between two adjacent stations. Keyed by a
    // canonical "stationIdA|stationIdB" edge key (see BendEdgeKey), value is the bend
    // vertex in final rendered SVG coordinates. The auto-routed sub-path between the
    // two stations is replaced with stationA -> bend -> stationB at render time.
    public Dictionary<string, BendLayoutOverride> Bends { get; set; } = new(StringComparer.Ordinal);

    // User-authored map symbols are render-time annotations. They deliberately
    // live in the layout sidecar instead of MetroExportDocument so game exports
    // remain source data rather than presentation state.
    public Dictionary<string, MapIconLayoutOverride> Icons { get; set; } = new(StringComparer.Ordinal);

    // Names the player gives stations the game never named. They live in the
    // sidecar for the same reason every other override does: metro-export.json
    // stays the game's data, untouched. A list rather than a dictionary by
    // station id, because an id does not outlive the game session that exported
    // it -- StationNames matches each entry to its station by position.
    public List<StationNameOverride> Names { get; set; } = [];

    [JsonIgnore]
    public bool IsEmpty => Stations.Count == 0 && Labels.Count == 0 && Bends.Count == 0 && Icons.Count == 0
        && Names.Count == 0;

    // Canonical, order-independent key for the edge between two stations.
    public static string BendEdgeKey(string stationIdA, string stationIdB)
    {
        return string.CompareOrdinal(stationIdA, stationIdB) <= 0
            ? stationIdA + "|" + stationIdB
            : stationIdB + "|" + stationIdA;
    }
}

public sealed class BendLayoutOverride
{
    public double X { get; set; }

    public double Y { get; set; }

    public bool Enabled { get; set; } = true;

    public string? Note { get; set; }
}

public sealed class StationLayoutOverride
{
    public double? X { get; set; }

    public double? Y { get; set; }

    public double? Dx { get; set; }

    public double? Dy { get; set; }

    public bool Enabled { get; set; } = true;

    public string? Note { get; set; }
}

public sealed class StationNameOverride
{
    public string? Name { get; set; }

    /// <summary>What the game called it. For whoever reads the file; matching ignores it.</summary>
    public string? ExportedName { get; set; }

    public string? StationId { get; set; }

    /// <summary>World position at the time of naming, which is what identifies the station.</summary>
    public double? X { get; set; }

    public double? Z { get; set; }
}

public sealed class LabelLayoutOverride
{
    public double? X { get; set; }

    public double? Y { get; set; }

    public double? Dx { get; set; }

    public double? Dy { get; set; }

    public bool? Hidden { get; set; }

    public string? Position { get; set; }

    public string? Note { get; set; }
}

public sealed class MapIconLayoutOverride
{
    public string Type { get; set; } = "information";

    public double X { get; set; }

    public double Y { get; set; }

    public double Size { get; set; } = 34;

    public string? Label { get; set; }

    public string? Title { get; set; }

    public string? Text { get; set; }

    public double? Width { get; set; }

    public double? Height { get; set; }

    public string? Color { get; set; }

    public bool Enabled { get; set; } = true;

    public string? Note { get; set; }
}

public static class LayoutOverrideLoader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static LayoutOverrideDocument LoadFromFile(string path)
    {
        string json = File.ReadAllText(path);
        LayoutOverrideDocument document = JsonSerializer.Deserialize<LayoutOverrideDocument>(json, Options)
            ?? new LayoutOverrideDocument();
        document.Stations ??= new Dictionary<string, StationLayoutOverride>(StringComparer.Ordinal);
        document.Labels ??= new Dictionary<string, LabelLayoutOverride>(StringComparer.Ordinal);
        document.Bends ??= new Dictionary<string, BendLayoutOverride>(StringComparer.Ordinal);
        document.Icons ??= new Dictionary<string, MapIconLayoutOverride>(StringComparer.Ordinal);
        document.Names ??= [];
        return document;
    }

    public static void SaveToFile(string path, LayoutOverrideDocument document)
    {
        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string json = JsonSerializer.Serialize(document, Options);
        File.WriteAllText(path, json);
    }

    public static string GetDefaultSidecarPath(string jsonPath)
    {
        string directory = Path.GetDirectoryName(jsonPath) ?? string.Empty;
        string fileName = Path.GetFileNameWithoutExtension(jsonPath);
        return Path.Combine(directory, $"{fileName}.layout-overrides.json");
    }

    public static bool TryLoadDefaultSidecar(string jsonPath, out LayoutOverrideDocument? document, out string? path, out string? error)
    {
        path = GetDefaultSidecarPath(jsonPath);
        document = null;
        error = null;

        if (!File.Exists(path))
        {
            path = null;
            return false;
        }

        try
        {
            document = LoadFromFile(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            error = ex.Message;
            return false;
        }
    }
}
