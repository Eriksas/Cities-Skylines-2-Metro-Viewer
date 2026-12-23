using MetroDiagram.Core.Models;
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

    private static Dictionary<string, StationMarker> FindStationMarkers(
        CorridorLaneLayout lanes,
        Dictionary<string, SvgPoint> layoutPoints)
    {
        Dictionary<string, StationMarker> markers = new(StringComparer.Ordinal);
        foreach ((string id, SvgPoint point) in layoutPoints)
        {
            if (lanes.Stations.TryGetValue(new MapPoint(point.X, point.Y), out StationMarker marker))
            {
                markers[id] = marker;
            }
        }

        return markers;
    }

    private static Dictionary<string, SvgPoint> MoveStationsToMarkers(
        Dictionary<string, SvgPoint> stationPoints,
        Dictionary<string, StationMarker> markers)
    {
        return markers.Count == 0
            ? stationPoints
            : stationPoints.ToDictionary(
                pair => pair.Key,
                pair => markers.TryGetValue(pair.Key, out StationMarker marker)
                    ? new SvgPoint(marker.Center.X, marker.Center.Y)
                    : pair.Value,
                StringComparer.Ordinal);
    }

    /// <summary>Radius labels keep clear of: the marker's, or a stretched marker's far end.</summary>
    private static double GetClearStationRadius(
        MetroStation station,
        Dictionary<string, StationMarker> markers,
        SvgRenderOptions options)
    {
        double radius = GetStationRadius(station, options);
        return markers.TryGetValue(station.Id!, out StationMarker marker)
            ? marker.ClearRadius(radius, SvgVisualStyle.From(options).BaseRouteWidth)
            : radius;
    }
}
