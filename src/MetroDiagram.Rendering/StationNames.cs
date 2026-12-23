using MetroDiagram.Core.Models;

namespace MetroDiagram.Rendering;

/// <summary>One station as the naming panel lists it.</summary>
public sealed record StationNameEntry(
    string StationId,
    string ExportedName,
    string? CustomName,
    bool NeedsName,
    IReadOnlyList<string> Lines);

/// <summary>
/// Names the player gives stations, and how they find their station again.
///
/// A station id is a game entity id, and the game hands out new ones every time
/// a save is loaded. Over 24 pairs of consecutive real exports, 19 kept not a
/// single id while the stations themselves had not moved: 1233 of 1263 sat at
/// exactly the same coordinates in the next export. A name stored against an id
/// is therefore gone the next time the player loads the city, so each name
/// carries the station's world position and is matched on that.
/// </summary>
public static class StationNames
{
    /// <summary>
    /// How far, in metres, a station may have moved and still be the same one.
    /// Rebuilding a station in place moved it up to 16 m in the real exports;
    /// the closest two different stations in any one city are 27.7 m apart.
    /// </summary>
    public const double MatchDistance = 20;

    // Two stops can share a name on purpose -- players do it to mark a transfer
    // between separate buildings. Three or more is a name nobody typed.
    private const int RepeatedNameThreshold = 3;

    /// <summary>Station id to the player's name, for the stations in this export.</summary>
    public static IReadOnlyDictionary<string, string> Resolve(
        IEnumerable<MetroStation> stations,
        LayoutOverrideDocument? overrides)
    {
        return Match(stations, overrides).ToDictionary(
            pair => pair.Key,
            pair => pair.Value.Name!.Trim(),
            StringComparer.Ordinal);
    }

    /// <summary>
    /// Names a station, or takes its name away again when <paramref name="name"/>
    /// is blank. Returns false when that changes nothing. Names that belong to no
    /// station in this export are kept: metro-export.json is overwritten by every
    /// export, so they are usually another city's, and that city will be back.
    /// </summary>
    public static bool Set(
        LayoutOverrideDocument overrides,
        IEnumerable<MetroStation> stations,
        string stationId,
        string? name)
    {
        List<MetroStation> stationList = stations.ToList();
        MetroStation? station = stationList.FirstOrDefault(candidate => candidate.Id == stationId);
        if (station is null)
        {
            return false;
        }

        string trimmed = name?.Trim() ?? string.Empty;
        Dictionary<string, StationNameOverride> matched = Match(stationList, overrides);
        if (matched.TryGetValue(stationId, out StationNameOverride? existing))
        {
            if (string.Equals(existing.Name!.Trim(), trimmed, StringComparison.Ordinal))
            {
                return false;
            }

            overrides.Names.Remove(existing);
        }
        else if (trimmed.Length == 0)
        {
            return false;
        }

        if (trimmed.Length > 0)
        {
            overrides.Names.Add(new StationNameOverride
            {
                Name = trimmed,
                ExportedName = station.Name,
                StationId = stationId,
                X = station.Position?.X,
                Z = station.Position?.Z
            });
        }

        return true;
    }

    /// <summary>
    /// The stations the map draws, in riding order -- line by line, stop by stop --
    /// so working down the list is working along a line. Intercity stops are in
    /// the export but not on the map, so they are not here to be named either.
    /// </summary>
    public static IReadOnlyList<StationNameEntry> List(MetroExportDocument document, LayoutOverrideDocument? overrides)
    {
        List<MetroStation> stations = (document.Network?.Stations ?? [])
            .Where(station => !string.IsNullOrWhiteSpace(station.Id))
            .GroupBy(station => station.Id!, StringComparer.Ordinal)
            .Select(group => group.First())
            .ToList();
        Dictionary<string, MetroStation> byId = stations.ToDictionary(station => station.Id!, StringComparer.Ordinal);
        IReadOnlyDictionary<string, string> custom = Resolve(stations, overrides);

        List<string> order = [];
        HashSet<string> seen = new(StringComparer.Ordinal);
        Dictionary<string, List<string>> linesByStation = new(StringComparer.Ordinal);
        HashSet<string> intercityStops = new(StringComparer.Ordinal);
        foreach (MetroLine line in document.Network?.Lines ?? [])
        {
            if (MetroSvgRenderer.IsIntercityLine(line))
            {
                intercityStops.UnionWith(line.Stops ?? []);
                continue;
            }

            string lineName = string.IsNullOrWhiteSpace(line.Name) ? line.Id ?? string.Empty : line.Name!.Trim();
            foreach (string stop in line.Stops ?? [])
            {
                if (!byId.ContainsKey(stop))
                {
                    continue;
                }

                if (seen.Add(stop))
                {
                    order.Add(stop);
                    linesByStation[stop] = [];
                }

                if (lineName.Length > 0 && !linesByStation[stop].Contains(lineName))
                {
                    linesByStation[stop].Add(lineName);
                }
            }
        }

        // Stations no line stops at still appear on the map, so they still list.
        order.AddRange(stations
            .Select(station => station.Id!)
            .Where(id => !intercityStops.Contains(id) && seen.Add(id)));
        Dictionary<string, int> nameCounts = order
            .Select(id => byId[id].Name?.Trim() ?? string.Empty)
            .Where(name => name.Length > 0)
            .GroupBy(name => name, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);

        return order
            .Select(id =>
            {
                string exported = byId[id].Name?.Trim() ?? string.Empty;
                bool needsName = StationLabelClassifier.IsGenericOrFallbackName(exported, id)
                    || nameCounts.GetValueOrDefault(exported) >= RepeatedNameThreshold;
                return new StationNameEntry(
                    id,
                    exported,
                    custom.GetValueOrDefault(id),
                    needsName,
                    linesByStation.TryGetValue(id, out List<string>? lines) ? lines : []);
            })
            .ToList();
    }

    /// <summary>
    /// Pairs names with stations one to one, nearest first, so a name can never
    /// land on two stations or be taken by a neighbour of the one it was given to.
    /// </summary>
    private static Dictionary<string, StationNameOverride> Match(
        IEnumerable<MetroStation> stations,
        LayoutOverrideDocument? overrides)
    {
        Dictionary<string, StationNameOverride> result = new(StringComparer.Ordinal);
        if (overrides is null || overrides.Names.Count == 0)
        {
            return result;
        }

        List<MetroStation> stationList = stations
            .Where(station => !string.IsNullOrWhiteSpace(station.Id))
            .ToList();
        List<(double Distance, StationNameOverride Name, string StationId)> pairs = [];
        foreach (StationNameOverride name in overrides.Names)
        {
            if (string.IsNullOrWhiteSpace(name.Name))
            {
                continue;
            }

            foreach (MetroStation station in stationList)
            {
                if (name.X is double x && name.Z is double z && station.Position is { } position)
                {
                    double distance = Math.Sqrt(Math.Pow(position.X - x, 2) + Math.Pow(position.Z - z, 2));
                    if (distance <= MatchDistance)
                    {
                        pairs.Add((distance, name, station.Id!));
                    }
                }
                else if (string.Equals(name.StationId, station.Id, StringComparison.Ordinal))
                {
                    // No position on one side or the other: the id is all there
                    // is, and it is right for as long as the export is.
                    pairs.Add((0, name, station.Id!));
                }
            }
        }

        HashSet<StationNameOverride> used = [];
        foreach ((_, StationNameOverride name, string stationId) in pairs
            .OrderBy(pair => pair.Distance)
            .ThenBy(pair => pair.StationId, StringComparer.Ordinal))
        {
            if (!result.ContainsKey(stationId) && used.Add(name))
            {
                result[stationId] = name;
            }
        }

        return result;
    }
}
