using MetroDiagram.Engine;

namespace MetroDiagram.Rendering;

public sealed partial class MetroSvgRenderer
{
    /// <summary>
    /// Returns the layout with every run placed exactly on a compass heading, or
    /// the input unchanged when the pass is disabled or has nothing to work with.
    /// </summary>
    private static Dictionary<string, SvgPoint> ApplyOctilinearSnap(
        Dictionary<string, SvgPoint> points,
        List<DisplayLineFamily> families,
        SvgRenderOptions options,
        List<string> warnings)
    {
        if (!options.EnableOctilinearSnap || points.Count < 2)
        {
            return points;
        }

        SchematicLayoutTopology topology = BuildSchematicLayoutTopology(families, points);
        if (topology.Routes.Length == 0)
        {
            return points;
        }

        OctilinearSnapResult snapped = OctilinearSnap.Apply(
            topology.StationIds.Select(id => new MapPoint(points[id].X, points[id].Y)).ToList(),
            topology.Routes,
            SvgVisualStyle.From(options).InterchangeMarkerRadius * 2);

        Dictionary<string, SvgPoint> result = new(points, StringComparer.Ordinal);
        double moved = 0;
        double worst = 0;
        for (int i = 0; i < topology.StationIds.Length; i++)
        {
            SvgPoint before = points[topology.StationIds[i]];
            SvgPoint after = new(snapped.Positions[i].X, snapped.Positions[i].Y);
            moved += Distance(before, after);
            worst = Math.Max(worst, Distance(before, after));
            result[topology.StationIds[i]] = after;
        }

        warnings.Add(
            $"Octilinear snap: {snapped.PinnedEdgeCount} of {snapped.EdgeCount} edges pinned to a heading, "
            + $"{snapped.TurnedEdgeCount} turned to keep stations apart; "
            + $"stations moved {Format(moved / topology.StationIds.Length)} mean, {Format(worst)} worst.");
        return result;
    }
}
