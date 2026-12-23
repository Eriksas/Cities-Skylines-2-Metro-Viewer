using System.Collections.Generic;
using System.Linq;

namespace MetroDiagram.Engine
{
    public sealed partial class PortableMetroSvgRenderer
    {
        /// <summary>Lane pitch as a multiple of the route width; the desktop uses the same.</summary>
        private const double CorridorLaneSpacingFactor = 1.35;

        /// <summary>
        /// Moves the routes into their lanes and returns where their stations belong.
        /// Only for a snapped layout, and in place of the edge-keyed parallel
        /// offsets rather than on top of them.
        /// </summary>
        private static Dictionary<string, StationMarker> ApplyCorridorLanes(
            List<RenderedRoute> rendered,
            Dictionary<string, Point2> stationPoints,
            PortableRenderOptions options)
        {
            List<RenderedRoute> laned = rendered.Where(route => !route.IsIntercity).ToList();
            CorridorLaneLayout lanes = CorridorLanes.Arrange(
                laned.Select(route => new LaneRoute(
                    GetLaneKey(route.Route),
                    route.Points.Select(point => new MapPoint(point.X, point.Y)).ToList())).ToList(),
                options.RouteWidth,
                options.RouteWidth * CorridorLaneSpacingFactor,
                options.StationRadius * 1.55 * 2,
                keepStopsOffCorners: true);
            for (int i = 0; i < laned.Count; i++)
            {
                laned[i].Points.Clear();
                laned[i].Points.AddRange(lanes.Routes[i].Select(point => new Point2(point.X, point.Y)));
            }

            return stationPoints
                .Where(pair => lanes.Stations.ContainsKey(new MapPoint(pair.Value.X, pair.Value.Y)))
                .ToDictionary(
                    pair => pair.Key,
                    pair => lanes.Stations[new MapPoint(pair.Value.X, pair.Value.Y)],
                    System.StringComparer.Ordinal);
        }
    }
}
