using System.Linq;

namespace MetroDiagram.Engine
{
    public sealed partial class PortableMetroSvgRenderer
    {
        private static void ApplyOctilinearSnap(ArrayLayout layout, PortableRenderOptions options)
        {
            if (!options.SnapToOctilinearGrid || layout.Positions.Length < 2)
            {
                return;
            }

            OctilinearSnapResult snapped = OctilinearSnap.Apply(
                layout.Positions.Select(point => new MapPoint(point.X, point.Y)).ToList(),
                layout.RouteChains,
                options.StationRadius * 1.55 * 2);
            for (int i = 0; i < layout.Positions.Length; i++)
            {
                layout.Positions[i] = new Point2(snapped.Positions[i].X, snapped.Positions[i].Y);
            }
        }
    }
}
