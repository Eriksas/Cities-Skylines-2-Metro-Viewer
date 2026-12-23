using MetroDiagram.Engine;

namespace MetroDiagram.Rendering;

public sealed partial class MetroSvgRenderer
{
    /// <summary>
    /// Lane pitch, as a multiple of the base route width. A line and the gap beside
    /// it have to stay distinguishable at the smallest size preset without the
    /// corridor swelling past what an interchange marker can hold together.
    /// </summary>
    private const double CorridorLaneSpacingFactor = 1.35;

    private static CorridorLaneLayout ArrangeCorridorLanes(List<RenderRoute> renderRoutes, SvgRenderOptions options)
    {
        double stroke = SvgVisualStyle.From(options).BaseRouteWidth;
        return CorridorLanes.Arrange(
            renderRoutes
                .SelectMany(route => route.RoutePointSet.Polylines.Select(polyline => new LaneRoute(
                    route.Family.Color ?? string.Empty,
                    polyline.Points.Select(point => new MapPoint(point.X, point.Y)).ToList())))
                .ToList(),
            stroke,
            stroke * CorridorLaneSpacingFactor,
            SvgVisualStyle.From(options).InterchangeMarkerRadius * 2,
            options.EnableStationStraightRuns);
    }

    /// <summary>
    /// What putting the lines in lanes did to the sheet: where each station's marker
    /// went, and the lines as drawn. Empty for the layouts that do not use lanes.
    /// </summary>
    private sealed record LanedDrawing(
        IReadOnlyDictionary<string, StationMarker> Markers,
        IReadOnlyList<IReadOnlyList<MapPoint>> Paths)
    {
        public static readonly LanedDrawing None = new(new Dictionary<string, StationMarker>(), []);

        public static LanedDrawing From(CorridorLaneLayout lanes, Dictionary<string, SvgPoint> layoutPoints)
        {
            Dictionary<string, StationMarker> markers = new(StringComparer.Ordinal);
            foreach ((string id, SvgPoint point) in layoutPoints)
            {
                if (lanes.Stations.TryGetValue(new MapPoint(point.X, point.Y), out StationMarker marker))
                {
                    markers[id] = marker;
                }
            }

            return new LanedDrawing(markers, lanes.Routes);
        }

        public Dictionary<string, SvgPoint> MoveStations(Dictionary<string, SvgPoint> stationPoints)
        {
            return Markers.Count == 0
                ? stationPoints
                : stationPoints.ToDictionary(
                    pair => pair.Key,
                    pair => Markers.TryGetValue(pair.Key, out StationMarker marker)
                        ? new SvgPoint(marker.Center.X, marker.Center.Y)
                        : pair.Value,
                    StringComparer.Ordinal);
        }
    }
}
