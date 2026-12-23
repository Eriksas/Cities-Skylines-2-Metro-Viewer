using System;
using System.Collections.Generic;

namespace MetroDiagram.Engine
{
    // Give each line its own lane where several share a corridor.
    //
    // Port of MetroSvgRenderer.CorridorLanes.cs, and the missing half of the
    // octilinear snap. The snap pulls every run onto one of eight headings,
    // which turns "nearly parallel" into "exactly collinear": two lines that
    // used to miss each other by a few degrees now lie on the same grid line and
    // one is drawn on top of the other. Measured in-game before this pass, with
    // the snap on: 37.5% of stroke length on 安岭市 and 37.6% on 肇庆 was drawn
    // over another line, against 5.5% and 20.1% with the snap off.
    //
    // The desktop shipped the snap and this pass together for that reason. The
    // in-game engine took the snap alone in d49be34 -- whose own message said it
    // must not be switched on before this landed -- and 4d8db03 switched it on
    // anyway, two commits before the 0.1.0 release. This closes that gap.
    //
    // The existing ApplyParallelCorridorOffsets keys on an *edge*, the same pair
    // of stations, so it only separates lines running station-for-station
    // together. It cannot see two lines sharing a grid line while calling at
    // different stops. This pass keys on heading and intercept instead, which is
    // exact once the layout is snapped. The mechanism is rmp's: an offset per
    // edge, applied along that edge's own normal, so a line can ramp in and out
    // of a corridor; a lane change along a straight run is drawn as a 45-degree
    // jog, which keeps the ramp on the grid too.
    public sealed partial class PortableMetroSvgRenderer
    {
        /// <summary>
        /// Lane pitch, as a multiple of the base route width.
        ///
        /// Bounded above by the interchange marker: a station served by every
        /// line in the corridor keeps one centred symbol, and that symbol has to
        /// reach both outermost lanes or it stops reading as an interchange.
        /// Same ratio as the desktop, which fixed it against a 9.8 marker radius
        /// on a 14-wide stroke.
        /// </summary>
        private const double CorridorLaneSpacingFactor = 1.35;

        private const double CorridorLaneEpsilon = 1e-6;

        /// <summary>Two headings genuinely differ by at least sin(45); below that it is float dust.</summary>
        private const double CorridorLaneParallelDot = 0.2;

        /// <summary>Spans must share more than this to count as one corridor rather than a touch.</summary>
        private const double CorridorLaneMinimumOverlap = 1.0;

        private struct CorridorSegment
        {
            public CorridorSegment(int route, int edge, int axis, double intercept, double from, double to, bool flipped)
            {
                Route = route;
                Edge = edge;
                Axis = axis;
                Intercept = intercept;
                From = from;
                To = to;
                Flipped = flipped;
            }

            public int Route { get; }
            public int Edge { get; }
            public int Axis { get; }
            public double Intercept { get; }
            public double From { get; }
            public double To { get; }
            public bool Flipped { get; }
        }

        /// <summary>
        /// Rewrites each rendered route's points so lines sharing a corridor sit
        /// in their own lanes. Routes the plan does not touch are left exactly
        /// where the layout put them.
        /// </summary>
        private static void ApplyCorridorLanes(List<RenderedRoute> rendered, PortableRenderOptions options)
        {
            Dictionary<long, double> plan = BuildCorridorLanePlan(rendered, options);
            if (plan.Count == 0)
            {
                return;
            }

            for (int route = 0; route < rendered.Count; route++)
            {
                List<Point2>? offset = OffsetRouteForCorridorLane(rendered[route].Points, route, plan);
                if (offset != null)
                {
                    rendered[route].Points.Clear();
                    rendered[route].Points.AddRange(offset);
                }
            }
        }

        /// <summary>Offsets keyed by route and edge. Absent means "draw where the layout put it".</summary>
        private static Dictionary<long, double> BuildCorridorLanePlan(
            List<RenderedRoute> rendered,
            PortableRenderOptions options)
        {
            double stroke = options.RouteWidth;
            double spacing = stroke * CorridorLaneSpacingFactor;

            List<CorridorSegment> segments = new List<CorridorSegment>();
            for (int r = 0; r < rendered.Count; r++)
            {
                // Intercity rail is drawn in its own grammar and is not part of
                // the metro corridor system.
                if (rendered[r].IsIntercity)
                {
                    continue;
                }

                List<Point2> points = rendered[r].Points;
                for (int e = 1; e < points.Count; e++)
                {
                    if (TryDescribeCorridorSegment(r, e - 1, points[e - 1], points[e], out CorridorSegment segment))
                    {
                        segments.Add(segment);
                    }
                }
            }

            Dictionary<long, double> plan = new Dictionary<long, double>();
            for (int axis = 0; axis < OctilinearAxisX.Length; axis++)
            {
                List<CorridorSegment> onAxis = new List<CorridorSegment>();
                foreach (CorridorSegment segment in segments)
                {
                    if (segment.Axis == axis)
                    {
                        onAxis.Add(segment);
                    }
                }

                if (onAxis.Count < 2)
                {
                    continue;
                }

                // Sort by intercept, then by route and edge so equal intercepts
                // keep a fixed order and the plan stays deterministic.
                onAxis.Sort(CompareByIntercept);

                // Cluster on intercept. One lane pitch, not one stroke width:
                // clustering is transitive, so a gap this size chains A-B-C into
                // a single corridor and gives all three distinct lanes at once.
                // Narrower and they separate pairwise, after which laning A away
                // from B pushes A onto C.
                double mergeGap = Math.Max(spacing, stroke);
                List<CorridorSegment> current = new List<CorridorSegment>();
                double previous = 0;
                foreach (CorridorSegment segment in onAxis)
                {
                    if (current.Count > 0 && segment.Intercept - previous > mergeGap)
                    {
                        AssignCorridorLanes(current, rendered, spacing, plan);
                        current = new List<CorridorSegment>();
                    }

                    current.Add(segment);
                    previous = segment.Intercept;
                }

                if (current.Count > 0)
                {
                    AssignCorridorLanes(current, rendered, spacing, plan);
                }
            }

            return plan;
        }

        private static int CompareByIntercept(CorridorSegment a, CorridorSegment b)
        {
            int byIntercept = a.Intercept.CompareTo(b.Intercept);
            if (byIntercept != 0)
            {
                return byIntercept;
            }

            int byRoute = a.Route.CompareTo(b.Route);
            return byRoute != 0 ? byRoute : a.Edge.CompareTo(b.Edge);
        }

        private static bool TryDescribeCorridorSegment(int route, int edge, Point2 a, Point2 b, out CorridorSegment segment)
        {
            segment = default(CorridorSegment);
            double dx = b.X - a.X;
            double dy = b.Y - a.Y;
            double length = Math.Sqrt((dx * dx) + (dy * dy));
            if (length < CorridorLaneEpsilon)
            {
                return false;
            }

            // Quantise to the nearest of the four axes. Keying on the raw
            // direction drops an edge a fraction of a degree off horizontal into
            // a bucket of its own, where it never gets a lane and keeps drawing
            // over its neighbour.
            double degrees = ((((Math.Atan2(dy, dx) * 180 / Math.PI) % 180) + 180) % 180);
            int axis = NearestAxis(degrees);
            double hx = OctilinearAxisX[axis];
            double hy = OctilinearAxisY[axis];
            bool flipped = (((dx / length) * hx) + ((dy / length) * hy)) < 0;
            double nx = -hy;
            double ny = hx;
            double from = (a.X * hx) + (a.Y * hy);
            double to = (b.X * hx) + (b.Y * hy);
            segment = new CorridorSegment(
                route,
                edge,
                axis,
                (a.X * nx) + (a.Y * ny),
                Math.Min(from, to),
                Math.Max(from, to),
                flipped);
            return true;
        }

        private static void AssignCorridorLanes(
            List<CorridorSegment> corridor,
            List<RenderedRoute> rendered,
            double spacing,
            Dictionary<long, double> plan)
        {
            if (corridor.Count < 2)
            {
                return;
            }

            // Route index -> the extent it occupies along the corridor, and the
            // intercepts it was drawn at. Routes are collected in ascending index
            // order so every later ordering step is stable.
            List<int> routeOrder = new List<int>();
            Dictionary<int, double> spanFrom = new Dictionary<int, double>();
            Dictionary<int, double> spanTo = new Dictionary<int, double>();
            Dictionary<int, double> interceptSum = new Dictionary<int, double>();
            Dictionary<int, int> interceptCount = new Dictionary<int, int>();
            foreach (CorridorSegment segment in corridor)
            {
                if (!spanFrom.ContainsKey(segment.Route))
                {
                    routeOrder.Add(segment.Route);
                    spanFrom[segment.Route] = segment.From;
                    spanTo[segment.Route] = segment.To;
                    interceptSum[segment.Route] = 0;
                    interceptCount[segment.Route] = 0;
                }

                spanFrom[segment.Route] = Math.Min(spanFrom[segment.Route], segment.From);
                spanTo[segment.Route] = Math.Max(spanTo[segment.Route], segment.To);
                interceptSum[segment.Route] += segment.Intercept;
                interceptCount[segment.Route]++;
            }

            routeOrder.Sort();

            HashSet<int> overlapping = new HashSet<int>();
            foreach (int a in routeOrder)
            {
                foreach (int b in routeOrder)
                {
                    if (a == b)
                    {
                        continue;
                    }

                    double shared = Math.Min(spanTo[a], spanTo[b]) - Math.Max(spanFrom[a], spanFrom[b]);
                    if (shared > CorridorLaneMinimumOverlap)
                    {
                        overlapping.Add(a);
                        break;
                    }
                }
            }

            if (overlapping.Count < 2)
            {
                return;
            }

            // A line and its own branch share a colour and share track; drawing
            // them as two lanes shows one service as two. They ride the same
            // lane, which is what GetLaneKey already encodes.
            List<string> laneOrder = new List<string>();
            Dictionary<string, double> laneInterceptSum = new Dictionary<string, double>();
            Dictionary<string, int> laneInterceptCount = new Dictionary<string, int>();
            foreach (int route in routeOrder)
            {
                if (!overlapping.Contains(route))
                {
                    continue;
                }

                string lane = GetLaneKey(rendered[route].Route);
                if (!laneInterceptSum.ContainsKey(lane))
                {
                    laneOrder.Add(lane);
                    laneInterceptSum[lane] = 0;
                    laneInterceptCount[lane] = 0;
                }

                laneInterceptSum[lane] += interceptSum[route] / Math.Max(1, interceptCount[route]);
                laneInterceptCount[lane]++;
            }

            if (laneOrder.Count < 2)
            {
                return;
            }

            // Lanes follow the order the lines already sit in across the
            // corridor. Ordering by anything else lets two lines swap sides,
            // which moves them towards each other instead of apart. Ties break
            // on the lane key so the result does not depend on insertion order.
            laneOrder.Sort(delegate (string a, string b)
            {
                double meanA = laneInterceptSum[a] / laneInterceptCount[a];
                double meanB = laneInterceptSum[b] / laneInterceptCount[b];
                int byMean = meanA.CompareTo(meanB);
                return byMean != 0 ? byMean : string.CompareOrdinal(a, b);
            });

            double centre = (laneOrder.Count - 1) / 2.0;
            foreach (CorridorSegment segment in corridor)
            {
                if (!overlapping.Contains(segment.Route))
                {
                    continue;
                }

                string lane = GetLaneKey(rendered[segment.Route].Route);
                double offset = (laneOrder.IndexOf(lane) - centre) * spacing;
                // The lane is chosen in the corridor's canonical direction but
                // applied along each edge's own normal, so a line running the
                // corridor the other way needs the sign flipped or the two land
                // on the same side.
                plan[CorridorLaneKey(segment.Route, segment.Edge)] = segment.Flipped ? -offset : offset;
            }
        }

        private static long CorridorLaneKey(int route, int edge)
        {
            return ((long)route << 32) | (uint)edge;
        }

        /// <summary>
        /// Rebuilds a polyline with each edge displaced along its own normal.
        /// Where two consecutive edges share a heading but sit in different
        /// lanes, the transition is a 45-degree jog rather than an impossible
        /// intersection. Returns null when the route has no offsets.
        /// </summary>
        private static List<Point2>? OffsetRouteForCorridorLane(
            List<Point2> points,
            int route,
            Dictionary<long, double> plan)
        {
            if (points.Count < 2)
            {
                return null;
            }

            double[] offsets = new double[points.Count - 1];
            bool any = false;
            for (int e = 0; e < offsets.Length; e++)
            {
                double value;
                offsets[e] = plan.TryGetValue(CorridorLaneKey(route, e), out value) ? value : 0;
                any = any || Math.Abs(offsets[e]) > CorridorLaneEpsilon;
            }

            if (!any)
            {
                return null;
            }

            List<Point2> result = new List<Point2>(points.Count + 2);
            double firstX, firstY;
            EdgeNormal(points, 0, out firstX, out firstY);
            result.Add(new Point2(points[0].X + (firstX * offsets[0]), points[0].Y + (firstY * offsets[0])));

            for (int e = 1; e < points.Count - 1; e++)
            {
                double inX, inY, outX, outY;
                EdgeNormal(points, e - 1, out inX, out inY);
                EdgeNormal(points, e, out outX, out outY);
                double before = offsets[e - 1];
                double after = offsets[e];
                Point2 vertex = points[e];
                double determinant = (inX * outY) - (inY * outX);

                if (Math.Abs(determinant) < CorridorLaneParallelDot)
                {
                    if (Math.Abs(before - after) < CorridorLaneEpsilon)
                    {
                        result.Add(new Point2(vertex.X + (inX * before), vertex.Y + (inY * before)));
                        continue;
                    }

                    double dx = points[e + 1].X - vertex.X;
                    double dy = points[e + 1].Y - vertex.Y;
                    double length = Math.Sqrt((dx * dx) + (dy * dy));
                    double jog = Math.Abs(after - before);
                    if (length > CorridorLaneEpsilon)
                    {
                        result.Add(new Point2(
                            vertex.X + (inX * before) - ((dx / length) * jog),
                            vertex.Y + (inY * before) - ((dy / length) * jog)));
                    }

                    result.Add(new Point2(vertex.X + (outX * after), vertex.Y + (outY * after)));
                    continue;
                }

                double c1 = (inX * (vertex.X + (inX * before))) + (inY * (vertex.Y + (inY * before)));
                double c2 = (outX * (vertex.X + (outX * after))) + (outY * (vertex.Y + (outY * after)));
                result.Add(new Point2(
                    ((c1 * outY) - (c2 * inY)) / determinant,
                    ((c2 * inX) - (c1 * outX)) / determinant));
            }

            double lastX, lastY;
            EdgeNormal(points, points.Count - 2, out lastX, out lastY);
            Point2 end = points[points.Count - 1];
            result.Add(new Point2(
                end.X + (lastX * offsets[offsets.Length - 1]),
                end.Y + (lastY * offsets[offsets.Length - 1])));
            return result;
        }

        private static void EdgeNormal(List<Point2> points, int edge, out double nx, out double ny)
        {
            double dx = points[edge + 1].X - points[edge].X;
            double dy = points[edge + 1].Y - points[edge].Y;
            double length = Math.Sqrt((dx * dx) + (dy * dy));
            if (length < CorridorLaneEpsilon)
            {
                nx = 0;
                ny = 0;
                return;
            }

            nx = -dy / length;
            ny = dx / length;
        }
    }
}
