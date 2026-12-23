using System;
using System.Collections.Generic;
using System.Linq;

namespace MetroDiagram.Engine
{
    /// <summary>A line as the layout left it: one point per stop, corners included.</summary>
    public sealed class LaneRoute
    {
        /// <param name="laneKey">Lines with the same key share a lane, as a line and its own branch do.</param>
        /// <param name="points">Stop positions in riding order.</param>
        public LaneRoute(string laneKey, IReadOnlyList<MapPoint> points)
        {
            LaneKey = laneKey;
            Points = points;
        }

        public string LaneKey { get; }

        public IReadOnlyList<MapPoint> Points { get; }
    }

    /// <summary>Where a station's marker goes, and how far apart the lines that stop there are.</summary>
    public readonly struct StationMarker
    {
        internal StationMarker(MapPoint center, MapPoint from, MapPoint to)
        {
            Center = center;
            From = from;
            To = to;
        }

        public MapPoint Center { get; }

        /// <summary>The outermost two places a line passes the station. Equal when every line passes through the centre.</summary>
        public MapPoint From { get; }

        public MapPoint To { get; }

        /// <summary>Whether a round marker leaves one of its lines untouched and has to be stretched to reach.</summary>
        public bool NeedsSpan(double radius, double stroke)
        {
            double reach = radius + (stroke / 2) - 1;
            return CorridorLanes.Distance(Center, From) > reach || CorridorLanes.Distance(Center, To) > reach;
        }

        /// <summary>How far the marker extends each way from its centre, stretched if it has to be.</summary>
        public (double X, double Y) Reach(double radius, double stroke)
        {
            return NeedsSpan(radius, stroke)
                ? (radius + Math.Max(Math.Abs(From.X - Center.X), Math.Abs(To.X - Center.X)),
                    radius + Math.Max(Math.Abs(From.Y - Center.Y), Math.Abs(To.Y - Center.Y)))
                : (radius, radius);
        }
    }

    public sealed class CorridorLaneLayout
    {
        internal CorridorLaneLayout(
            IReadOnlyList<IReadOnlyList<MapPoint>> routes,
            IReadOnlyDictionary<MapPoint, StationMarker> stations)
        {
            Routes = routes;
            Stations = stations;
        }

        /// <summary>What to draw for each input route, in the same order.</summary>
        public IReadOnlyList<IReadOnlyList<MapPoint>> Routes { get; }

        /// <summary>Layout position of a stop to where its marker belongs now that its lines have moved.</summary>
        public IReadOnlyDictionary<MapPoint, StationMarker> Stations { get; }
    }

    /// <summary>
    /// Gives lines that share a corridor their own lanes, and keeps every station
    /// on the lines that stop there.
    ///
    /// The octilinear snap turns "nearly parallel" into "exactly collinear": lines
    /// land on one grid line and all but the last are drawn underneath. Pulling
    /// them apart is a separation problem along the corridor's normal, and is
    /// solved as one: lines that run side by side end up one pitch apart, moving
    /// as little as that takes. A line only makes room where it has company, so a
    /// corridor several lines pass through in turn is no wider than the busiest
    /// stretch of it.
    ///
    /// Everything on one straight run moves together, so lanes never put a kink in
    /// a line. Turns go between stations wherever there is room. Used by both
    /// renderers; there is one copy on purpose.
    /// </summary>
    public static class CorridorLanes
    {
        // An edge this far off its axis, end to end, is not on the grid and does
        // not take part. As a multiple of the stroke.
        private const double MaximumDrift = 0.5;

        // Lines this close in the layout count as being on the same grid line, so
        // which side each goes is free to choose. As a multiple of the stroke.
        private const double SameLineDistance = 0.5;

        // How far a stop slides off its corner: enough for a full curve to start
        // after the marker. As a multiple of the stroke, and never more than this
        // share of the edge it slides along, so two stops cannot meet in the middle.
        private const double SlideDistance = 2.5;
        private const double SlideShare = 0.3;

        private const double Epsilon = 1e-6;
        private const double SideMatters = 1000;

        private static readonly double[] AxisX = { 1, 0.70710678118654752, 0, -0.70710678118654752 };
        private static readonly double[] AxisY = { 0, 0.70710678118654752, 1, 0.70710678118654752 };

        /// <param name="routes">Lines in drawing order.</param>
        /// <param name="stroke">Width the lines are drawn at.</param>
        /// <param name="pitch">Distance between the centres of neighbouring lanes.</param>
        /// <param name="markerSize">Width of the largest station marker; stops do not slide closer than this.</param>
        /// <param name="keepStopsOffCorners">Slide a plain stop along its line when the line turns there.</param>
        public static CorridorLaneLayout Arrange(
            IReadOnlyList<LaneRoute> routes,
            double stroke,
            double pitch,
            double markerSize,
            bool keepStopsOffCorners)
        {
            HashSet<MapPoint> stops = new HashSet<MapPoint>(routes.SelectMany(route => route.Points));
            routes = BendBetweenStations(routes, stroke);
            List<Run>[] runs = routes.Select((route, index) => FindRuns(route, index, stroke * MaximumDrift)).ToArray();
            for (int axis = 0; axis < AxisX.Length; axis++)
            {
                SeparateAxis(routes, runs.SelectMany(route => route).Where(run => run.Axis == axis).ToList(), stroke, pitch);
            }

            EdgeLane[][] edges = routes.Select((route, index) => DescribeEdges(route, runs[index])).ToArray();
            Dictionary<MapPoint, MapPoint> centers = PlaceStations(routes, edges);
            Dictionary<MapPoint, (MapPoint Towards, double Distance)> slides = keepStopsOffCorners
                ? SlideStopsOffCorners(routes, stops, centers, stroke, markerSize)
                : new Dictionary<MapPoint, (MapPoint Towards, double Distance)>();

            List<IReadOnlyList<MapPoint>> drawn = new List<IReadOnlyList<MapPoint>>(routes.Count);
            for (int i = 0; i < routes.Count; i++)
            {
                drawn.Add(Draw(routes[i].Points, edges[i], centers, slides));
            }

            return new CorridorLaneLayout(drawn, MeasureMarkers(routes, drawn, centers));
        }

        /// <summary>
        /// Finds plain stops their line turns at, and which way to slide each along
        /// the line so the turn falls between stations. The line itself does not
        /// change. Interchanges stay: their marker is big enough to own the corner,
        /// and moving it would take it off its other lines. Moves the centres of
        /// the stops it slides.
        /// </summary>
        private static Dictionary<MapPoint, (MapPoint Towards, double Distance)> SlideStopsOffCorners(
            IReadOnlyList<LaneRoute> routes,
            HashSet<MapPoint> stops,
            Dictionary<MapPoint, MapPoint> centers,
            double stroke,
            double markerSize)
        {
            Dictionary<MapPoint, HashSet<MapPoint>> neighbours = new Dictionary<MapPoint, HashSet<MapPoint>>();
            Dictionary<MapPoint, HashSet<string>> laneKeys = new Dictionary<MapPoint, HashSet<string>>();

            // Where a line only ends. Two lines of one colour that both end at a
            // stop look like one line turning there, but sliding the marker along
            // either of them would leave the other's end behind.
            HashSet<MapPoint> termini = new HashSet<MapPoint>();
            foreach (LaneRoute route in routes)
            {
                foreach (MapPoint end in new[] { route.Points[0], route.Points[route.Points.Count - 1] })
                {
                    HashSet<MapPoint> reached = new HashSet<MapPoint>();
                    for (int i = 0; i < route.Points.Count; i++)
                    {
                        if (route.Points[i].Equals(end))
                        {
                            reached.UnionWith(route.Points.Skip(i - 1).Take(i == 0 ? 2 : 3).Where(point => !point.Equals(end)));
                        }
                    }

                    if (reached.Count < 2)
                    {
                        termini.Add(end);
                    }
                }

                for (int i = 0; i < route.Points.Count; i++)
                {
                    if (!neighbours.TryGetValue(route.Points[i], out HashSet<MapPoint>? around))
                    {
                        around = new HashSet<MapPoint>();
                        neighbours.Add(route.Points[i], around);
                        laneKeys.Add(route.Points[i], new HashSet<string>(StringComparer.Ordinal));
                    }

                    laneKeys[route.Points[i]].Add(route.LaneKey);
                    if (i > 0 && !route.Points[i - 1].Equals(route.Points[i]))
                    {
                        around.Add(route.Points[i - 1]);
                    }

                    if (i + 1 < route.Points.Count && !route.Points[i + 1].Equals(route.Points[i]))
                    {
                        around.Add(route.Points[i + 1]);
                    }
                }
            }

            Dictionary<MapPoint, (MapPoint Towards, double Distance)> slides =
                new Dictionary<MapPoint, (MapPoint Towards, double Distance)>();
            foreach (KeyValuePair<MapPoint, HashSet<MapPoint>> stop in neighbours)
            {
                if (!stops.Contains(stop.Key)
                    || stop.Value.Count != 2
                    || laneKeys[stop.Key].Count != 1
                    || termini.Contains(stop.Key))
                {
                    continue;
                }

                MapPoint[] ends = stop.Value.OrderByDescending(end => Distance(end, stop.Key)).ToArray();
                if (TurnAt(ends[0], stop.Key, ends[1]) < 20)
                {
                    continue;
                }

                // The longer edge has more room; the other will do if a neighbour is
                // in the way. With no room on either side the stop keeps its corner.
                foreach (MapPoint end in ends)
                {
                    (MapPoint Towards, double Distance) slide =
                        (end, Math.Min(stroke * SlideDistance, Distance(end, stop.Key) * SlideShare));
                    MapPoint moved = Slide(centers[stop.Key], stop.Key, slide);
                    if (slide.Distance >= stroke
                        && stops.All(other => other.Equals(stop.Key) || Distance(centers[other], moved) > markerSize * 1.1))
                    {
                        slides.Add(stop.Key, slide);
                        centers[stop.Key] = moved;
                        break;
                    }
                }
            }

            return slides;
        }

        private static MapPoint Slide(MapPoint corner, MapPoint stop, (MapPoint Towards, double Distance) slide)
        {
            double share = slide.Distance / Distance(stop, slide.Towards);
            return new MapPoint(
                corner.X + ((slide.Towards.X - stop.X) * share),
                corner.Y + ((slide.Towards.Y - stop.Y) * share));
        }

        /// <summary>
        /// Gives an edge the snap could not put on a heading one bend part way
        /// along: straight, then diagonal, or the other way round, whichever leaves
        /// the lines running straighter through the two stations. The turn goes
        /// between the stations, where a drawn map has it.
        /// </summary>
        private static IReadOnlyList<LaneRoute> BendBetweenStations(IReadOnlyList<LaneRoute> routes, double stroke)
        {
            Dictionary<(MapPoint, MapPoint), MapPoint> bends = new Dictionary<(MapPoint, MapPoint), MapPoint>();
            foreach (LaneRoute route in routes)
            {
                for (int i = 0; i + 1 < route.Points.Count; i++)
                {
                    MapPoint a = route.Points[i];
                    MapPoint b = route.Points[i + 1];
                    if (bends.ContainsKey((a, b)) || bends.ContainsKey((b, a)))
                    {
                        continue;
                    }

                    double dx = b.X - a.X;
                    double dy = b.Y - a.Y;
                    double diagonal = Math.Min(Math.Abs(dx), Math.Abs(dy));
                    double straight = Math.Max(Math.Abs(dx), Math.Abs(dy)) - diagonal;

                    // Anything shorter would be a notch, not a bend.
                    if (diagonal < stroke || straight < stroke)
                    {
                        continue;
                    }

                    double stepX = Math.Sign(dx) * diagonal;
                    double stepY = Math.Sign(dy) * diagonal;
                    MapPoint diagonalFirst = new MapPoint(a.X + stepX, a.Y + stepY);
                    MapPoint straightFirst = new MapPoint(b.X - stepX, b.Y - stepY);
                    bends.Add(
                        (a, b),
                        TurningAtStations(routes, a, b, diagonalFirst) < TurningAtStations(routes, a, b, straightFirst)
                            ? diagonalFirst
                            : straightFirst);
                }
            }

            if (bends.Count == 0)
            {
                return routes;
            }

            return routes.Select(route =>
            {
                List<MapPoint> points = new List<MapPoint>(route.Points.Count + 2);
                for (int i = 0; i < route.Points.Count; i++)
                {
                    if (i > 0
                        && (bends.TryGetValue((route.Points[i - 1], route.Points[i]), out MapPoint bend)
                            || bends.TryGetValue((route.Points[i], route.Points[i - 1]), out bend)))
                    {
                        points.Add(bend);
                    }

                    points.Add(route.Points[i]);
                }

                return new LaneRoute(route.LaneKey, points);
            }).ToList();
        }

        /// <summary>Total turning at both ends of an edge, over every line on it, if it bent there.</summary>
        private static double TurningAtStations(IReadOnlyList<LaneRoute> routes, MapPoint a, MapPoint b, MapPoint bend)
        {
            double turning = 0;
            foreach (LaneRoute route in routes)
            {
                for (int i = 0; i + 1 < route.Points.Count; i++)
                {
                    bool forward = route.Points[i].Equals(a) && route.Points[i + 1].Equals(b);
                    if (!forward && !(route.Points[i].Equals(b) && route.Points[i + 1].Equals(a)))
                    {
                        continue;
                    }

                    if (i > 0)
                    {
                        turning += TurnAt(route.Points[i - 1], route.Points[i], bend);
                    }

                    if (i + 2 < route.Points.Count)
                    {
                        turning += TurnAt(bend, route.Points[i + 1], route.Points[i + 2]);
                    }
                }
            }

            return turning;
        }

        private static double TurnAt(MapPoint from, MapPoint at, MapPoint to)
        {
            return Math.Abs(Turn(at.X - from.X, at.Y - from.Y, to.X - at.X, to.Y - at.Y));
        }

        /// <summary>Finds, for each station, where each of its lines passes it.</summary>
        private static Dictionary<MapPoint, StationMarker> MeasureMarkers(
            IReadOnlyList<LaneRoute> routes,
            List<IReadOnlyList<MapPoint>> drawn,
            Dictionary<MapPoint, MapPoint> centers)
        {
            Dictionary<MapPoint, List<MapPoint>> passes = centers.Keys.ToDictionary(station => station, _ => new List<MapPoint>());
            for (int route = 0; route < routes.Count; route++)
            {
                foreach (MapPoint station in routes[route].Points.Distinct().Where(centers.ContainsKey))
                {
                    passes[station].Add(NearestOnPath(drawn[route], centers[station]));
                }
            }

            Dictionary<MapPoint, StationMarker> markers = new Dictionary<MapPoint, StationMarker>();
            foreach (KeyValuePair<MapPoint, List<MapPoint>> station in passes)
            {
                MapPoint center = centers[station.Key];
                MapPoint from = station.Value.OrderByDescending(pass => Distance(pass, center)).First();
                MapPoint to = station.Value.OrderByDescending(pass => Distance(pass, from)).First();
                markers.Add(station.Key, new StationMarker(center, from, to));
            }

            return markers;
        }

        private static MapPoint NearestOnPath(IReadOnlyList<MapPoint> path, MapPoint point)
        {
            MapPoint nearest = path[0];
            for (int i = 0; i + 1 < path.Count; i++)
            {
                double dx = path[i + 1].X - path[i].X;
                double dy = path[i + 1].Y - path[i].Y;
                double square = (dx * dx) + (dy * dy);
                double along = square < Epsilon
                    ? 0
                    : (((point.X - path[i].X) * dx) + ((point.Y - path[i].Y) * dy)) / square;
                along = Math.Max(0, Math.Min(1, along));
                MapPoint candidate = new MapPoint(path[i].X + (dx * along), path[i].Y + (dy * along));
                if (Distance(candidate, point) < Distance(nearest, point))
                {
                    nearest = candidate;
                }
            }

            return nearest;
        }

        /// <summary>A maximal straight stretch of one line, on one of the four axes.</summary>
        private sealed class Run
        {
            public int Route;
            public int FirstEdge;
            public int LastEdge;
            public int Axis;
            public int Direction;
            public double Intercept;
            public double From;
            public double To;
            public double Offset;
            public Unit? Unit;
        }

        /// <summary>Runs that must share a lane: one colour, over the same stretch.</summary>
        private sealed class Unit
        {
            public readonly List<Run> Runs = new List<Run>();
            public string LaneKey = string.Empty;
            public double Wanted;
            public double Placed;
        }

        private struct EdgeLane
        {
            public double NormalX;
            public double NormalY;
            public double Offset;
            public bool IsEmpty;
        }

        private static List<Run> FindRuns(LaneRoute route, int routeIndex, double maximumDrift)
        {
            List<Run> runs = new List<Run>();
            Run? current = null;
            for (int edge = 0; edge + 1 < route.Points.Count; edge++)
            {
                MapPoint a = route.Points[edge];
                MapPoint b = route.Points[edge + 1];
                double dx = b.X - a.X;
                double dy = b.Y - a.Y;
                if (Math.Sqrt((dx * dx) + (dy * dy)) < Epsilon)
                {
                    continue;
                }

                int axis = 0;
                for (int candidate = 1; candidate < AxisX.Length; candidate++)
                {
                    if (Math.Abs(Along(dx, dy, candidate)) > Math.Abs(Along(dx, dy, axis)) + Epsilon)
                    {
                        axis = candidate;
                    }
                }

                if (Math.Abs(Across(dx, dy, axis)) > maximumDrift)
                {
                    current = null;
                    continue;
                }

                int direction = Along(dx, dy, axis) > 0 ? 1 : -1;
                double intercept = (Across(a.X, a.Y, axis) + Across(b.X, b.Y, axis)) / 2;
                double start = Along(a.X, a.Y, axis);
                double end = Along(b.X, b.Y, axis);
                if (current == null
                    || current.Axis != axis
                    || current.Direction != direction
                    || Math.Abs(current.Intercept - intercept) > maximumDrift)
                {
                    current = new Run
                    {
                        Route = routeIndex,
                        FirstEdge = edge,
                        Axis = axis,
                        Direction = direction,
                        Intercept = intercept,
                        From = Math.Min(start, end),
                        To = Math.Max(start, end)
                    };
                    runs.Add(current);
                }

                current.LastEdge = edge;
                current.From = Math.Min(current.From, Math.Min(start, end));
                current.To = Math.Max(current.To, Math.Max(start, end));
            }

            return runs;
        }

        private static void SeparateAxis(IReadOnlyList<LaneRoute> routes, List<Run> runs, double stroke, double pitch)
        {
            if (runs.Count < 2)
            {
                return;
            }

            List<Unit> units = GroupIntoUnits(routes, runs, stroke);
            foreach (List<Unit> group in ConnectedGroups(units, stroke, pitch))
            {
                List<Unit> order = OrderAcross(routes, group, stroke);
                Separate(order, stroke, pitch);
                foreach (Unit unit in order)
                {
                    foreach (Run run in unit.Runs)
                    {
                        run.Offset = unit.Placed - unit.Wanted;
                    }
                }
            }
        }

        private static List<Unit> GroupIntoUnits(IReadOnlyList<LaneRoute> routes, List<Run> runs, double stroke)
        {
            int[] parent = Enumerable.Range(0, runs.Count).ToArray();
            for (int i = 0; i < runs.Count; i++)
            {
                for (int j = i + 1; j < runs.Count; j++)
                {
                    // End to end counts: a branch that carries on where the trunk
                    // stops is still one line to the reader.
                    if (string.Equals(routes[runs[i].Route].LaneKey, routes[runs[j].Route].LaneKey, StringComparison.Ordinal)
                        && Math.Abs(runs[i].Intercept - runs[j].Intercept) <= stroke * SameLineDistance
                        && Overlap(runs[i], runs[j]) > -Epsilon)
                    {
                        Join(parent, i, j);
                    }
                }
            }

            List<Unit> units = new List<Unit>();
            for (int i = 0; i < runs.Count; i++)
            {
                Run root = runs[Find(parent, i)];
                if (root.Unit == null)
                {
                    root.Unit = new Unit { LaneKey = routes[root.Route].LaneKey };
                    units.Add(root.Unit);
                }

                runs[i].Unit = root.Unit;
                root.Unit.Runs.Add(runs[i]);
            }

            foreach (Unit unit in units)
            {
                double length = unit.Runs.Sum(run => run.To - run.From);
                unit.Wanted = unit.Runs.Sum(run => run.Intercept * (run.To - run.From)) / length;
                unit.Placed = unit.Wanted;
            }

            return units;
        }

        /// <summary>
        /// Units that can affect each other: too close already, or close enough to
        /// be pushed into. Groups with nothing to pull apart are left out.
        /// </summary>
        private static IEnumerable<List<Unit>> ConnectedGroups(List<Unit> units, double stroke, double pitch)
        {
            int[] parent = Enumerable.Range(0, units.Count).ToArray();
            bool[] crowded = new bool[units.Count];
            for (int i = 0; i < units.Count; i++)
            {
                for (int j = i + 1; j < units.Count; j++)
                {
                    double distance = Math.Abs(units[i].Wanted - units[j].Wanted);
                    if (distance < pitch * 4 && RunSideBySide(units[i], units[j], stroke))
                    {
                        Join(parent, i, j);
                        crowded[i] |= distance < pitch - Epsilon;
                    }
                }
            }

            return Enumerable.Range(0, units.Count)
                .GroupBy(index => Find(parent, index))
                .Where(group => group.Any(index => crowded[index]))
                .Select(group => group.Select(index => units[index]).ToList());
        }

        /// <summary>
        /// Decides which side each line takes. Lines the layout already put on
        /// different grid lines keep their sides. Lines on the same one are ordered
        /// by where they go when they leave: a line that turns off to the left
        /// belongs on the left, or it has to cross its neighbours to get there.
        /// </summary>
        private static List<Unit> OrderAcross(IReadOnlyList<LaneRoute> routes, List<Unit> group, double stroke)
        {
            List<Unit> order = group
                .OrderBy(unit => unit.Wanted)
                .ThenBy(unit => unit.LaneKey, StringComparer.Ordinal)
                .ThenBy(unit => unit.Runs[0].From)
                .ToList();
            int count = order.Count;
            double[,] prefer = new double[count, count];
            for (int i = 0; i < count; i++)
            {
                for (int j = i + 1; j < count; j++)
                {
                    double distance = order[j].Wanted - order[i].Wanted;
                    double value = distance > stroke * SameLineDistance
                        ? SideMatters
                        : ComparePaths(routes, order[i], order[j], stroke);
                    prefer[i, j] = value;
                    prefer[j, i] = -value;
                }
            }

            // Move one line at a time to wherever it disagrees least. Corridors hold
            // a handful of lines, and ties keep the order above.
            List<int> positions = Enumerable.Range(0, count).ToList();
            for (bool improved = true; improved;)
            {
                improved = false;
                foreach (int unit in Enumerable.Range(0, count))
                {
                    int from = positions.IndexOf(unit);
                    double gain = 0;
                    double bestGain = Epsilon;
                    int bestPosition = from;
                    for (int to = from - 1; to >= 0; to--)
                    {
                        gain += 2 * prefer[unit, positions[to]];
                        if (gain > bestGain)
                        {
                            bestGain = gain;
                            bestPosition = to;
                        }
                    }

                    gain = 0;
                    for (int to = from + 1; to < count; to++)
                    {
                        gain += 2 * prefer[positions[to], unit];
                        if (gain > bestGain)
                        {
                            bestGain = gain;
                            bestPosition = to;
                        }
                    }

                    if (bestPosition != from)
                    {
                        positions.RemoveAt(from);
                        positions.Insert(bestPosition, unit);
                        improved = true;
                    }
                }
            }

            return positions.Select(index => order[index]).ToList();
        }

        /// <summary>Positive when <paramref name="first"/> belongs on the lower side of <paramref name="second"/>.</summary>
        private static double ComparePaths(IReadOnlyList<LaneRoute> routes, Unit first, Unit second, double stroke)
        {
            double forward = 0;
            double backward = 0;
            foreach (Run a in first.Runs)
            {
                foreach (Run b in second.Runs)
                {
                    if (Overlap(a, b) > stroke * SameLineDistance)
                    {
                        forward += CompareBeyond(routes, a, b, 1);
                        backward += CompareBeyond(routes, a, b, -1);
                    }
                }
            }

            return Math.Sign(forward) + Math.Sign(backward);
        }

        /// <summary>
        /// Follows two lines out of the stretch they share, in the direction
        /// <paramref name="outward"/> along the axis, to the first place they part.
        /// Bends they take together keep them side by side, so those are followed
        /// through. +1 when <paramref name="a"/> ends up on the lower side, 0 when
        /// one of them simply ends.
        /// </summary>
        private static int CompareBeyond(IReadOnlyList<LaneRoute> routes, Run a, Run b, int outward)
        {
            IReadOnlyList<MapPoint> pointsA = routes[a.Route].Points;
            IReadOnlyList<MapPoint> pointsB = routes[b.Route].Points;
            int stepA = a.Direction * outward;
            int stepB = b.Direction * outward;
            double at = (Math.Max(a.From, b.From) + Math.Min(a.To, b.To)) / 2;
            int nextA = FirstVertexBeyond(pointsA, a, stepA, at, outward);
            int nextB = FirstVertexBeyond(pointsB, b, stepB, at, outward);
            double headingX = AxisX[a.Axis] * outward;
            double headingY = AxisY[a.Axis] * outward;
            MapPoint here = new MapPoint(
                (AxisX[a.Axis] * at) - (AxisY[a.Axis] * a.Intercept),
                (AxisY[a.Axis] * at) + (AxisX[a.Axis] * a.Intercept));

            for (int guard = pointsA.Count + pointsB.Count; guard > 0; guard--)
            {
                if (nextA < 0 || nextA >= pointsA.Count || nextB < 0 || nextB >= pointsB.Count)
                {
                    return 0;
                }

                MapPoint fromA = pointsA[nextA - stepA];
                MapPoint fromB = pointsB[nextB - stepB];
                double turnA = Turn(headingX, headingY, pointsA[nextA].X - fromA.X, pointsA[nextA].Y - fromA.Y);
                double turnB = Turn(headingX, headingY, pointsB[nextB].X - fromB.X, pointsB[nextB].Y - fromB.Y);
                if (Math.Abs(turnA) > 170 || Math.Abs(turnB) > 170)
                {
                    return 0;
                }

                if (Math.Abs(turnA - turnB) > 5)
                {
                    // Turning further left puts a line on the left of its direction
                    // of travel, which is the upper side when heading outward.
                    return (turnA < turnB ? 1 : -1) * outward;
                }

                double distanceA = Distance(here, pointsA[nextA]);
                double distanceB = Distance(here, pointsB[nextB]);
                double length = Distance(fromA, pointsA[nextA]);
                if (length > Epsilon)
                {
                    headingX = (pointsA[nextA].X - fromA.X) / length;
                    headingY = (pointsA[nextA].Y - fromA.Y) / length;
                }

                here = distanceA <= distanceB ? pointsA[nextA] : pointsB[nextB];
                bool together = Math.Abs(distanceA - distanceB) < 1;
                if (together || distanceA < distanceB)
                {
                    nextA += stepA;
                }

                if (together || distanceB < distanceA)
                {
                    nextB += stepB;
                }
            }

            return 0;
        }

        private static int FirstVertexBeyond(IReadOnlyList<MapPoint> points, Run run, int step, double at, int outward)
        {
            int index = step > 0 ? run.FirstEdge + 1 : run.LastEdge;
            int last = step > 0 ? run.LastEdge + 1 : run.FirstEdge;
            while (index != last && Along(points[index].X, points[index].Y, run.Axis) * outward <= at * outward)
            {
                index += step;
            }

            return index;
        }

        /// <summary>Signed turn in degrees, positive towards the axis normal.</summary>
        private static double Turn(double headingX, double headingY, double dx, double dy)
        {
            return Math.Atan2((headingX * dy) - (headingY * dx), (headingX * dx) + (headingY * dy)) * 180 / Math.PI;
        }

        /// <summary>
        /// Moves the units apart, least squares, subject to neighbours that run
        /// side by side being at least a pitch apart. Hildreth's method: one
        /// multiplier per constraint, relaxed in turn. Exact enough to draw within
        /// a few dozen sweeps at the size of any real corridor.
        /// </summary>
        private static void Separate(List<Unit> order, double stroke, double pitch)
        {
            List<(int Low, int High)> constraints = new List<(int Low, int High)>();
            for (int low = 0; low < order.Count; low++)
            {
                for (int high = low + 1; high < order.Count; high++)
                {
                    if (RunSideBySide(order[low], order[high], stroke))
                    {
                        constraints.Add((low, high));
                    }
                }
            }

            double[] force = new double[constraints.Count];
            for (int sweep = 0; sweep < 1000; sweep++)
            {
                double largest = 0;
                for (int i = 0; i < constraints.Count; i++)
                {
                    Unit low = order[constraints[i].Low];
                    Unit high = order[constraints[i].High];
                    double change = Math.Max(-force[i], (pitch - (high.Placed - low.Placed)) / 2);
                    force[i] += change;
                    low.Placed -= change;
                    high.Placed += change;
                    largest = Math.Max(largest, Math.Abs(change));
                }

                if (largest < 1e-4)
                {
                    break;
                }
            }
        }

        private static EdgeLane[] DescribeEdges(LaneRoute route, List<Run> runs)
        {
            EdgeLane[] edges = new EdgeLane[Math.Max(0, route.Points.Count - 1)];
            for (int i = 0; i < edges.Length; i++)
            {
                double dx = route.Points[i + 1].X - route.Points[i].X;
                double dy = route.Points[i + 1].Y - route.Points[i].Y;
                double length = Math.Sqrt((dx * dx) + (dy * dy));
                edges[i] = length < Epsilon
                    ? new EdgeLane { IsEmpty = true }
                    : new EdgeLane { NormalX = -dy / length, NormalY = dx / length };
            }

            foreach (Run run in runs)
            {
                for (int i = run.FirstEdge; i <= run.LastEdge; i++)
                {
                    if (!edges[i].IsEmpty)
                    {
                        edges[i] = new EdgeLane
                        {
                            NormalX = -AxisY[run.Axis],
                            NormalY = AxisX[run.Axis],
                            Offset = run.Offset
                        };
                    }
                }
            }

            return edges;
        }

        /// <summary>
        /// Puts each marker in the middle of the lanes that stop there: on the line
        /// for a plain stop, between the outermost two for an interchange.
        /// </summary>
        private static Dictionary<MapPoint, MapPoint> PlaceStations(IReadOnlyList<LaneRoute> routes, EdgeLane[][] edges)
        {
            Dictionary<MapPoint, List<EdgeLane>> lanesByStation = new Dictionary<MapPoint, List<EdgeLane>>();
            for (int route = 0; route < routes.Count; route++)
            {
                IReadOnlyList<MapPoint> points = routes[route].Points;
                for (int i = 0; i < points.Count; i++)
                {
                    if (!lanesByStation.TryGetValue(points[i], out List<EdgeLane>? lanes))
                    {
                        lanes = new List<EdgeLane>();
                        lanesByStation.Add(points[i], lanes);
                    }

                    if (i > 0 && !edges[route][i - 1].IsEmpty)
                    {
                        lanes.Add(edges[route][i - 1]);
                    }

                    if (i < edges[route].Length && !edges[route][i].IsEmpty)
                    {
                        lanes.Add(edges[route][i]);
                    }
                }
            }

            Dictionary<MapPoint, MapPoint> stations = new Dictionary<MapPoint, MapPoint>();
            foreach (KeyValuePair<MapPoint, List<EdgeLane>> station in lanesByStation)
            {
                double xx = 1e-9;
                double xy = 0;
                double yy = 1e-9;
                double bx = 0;
                double by = 0;
                List<EdgeLane> lanes = station.Value;
                for (int i = 0; i < lanes.Count; i++)
                {
                    double nx = lanes[i].NormalX;
                    double ny = lanes[i].NormalY;
                    bool Parallel(EdgeLane other) => Math.Abs((other.NormalX * ny) - (other.NormalY * nx)) < 0.02;
                    if (lanes.Take(i).Any(Parallel))
                    {
                        continue;
                    }

                    double low = double.MaxValue;
                    double high = double.MinValue;
                    foreach (EdgeLane lane in lanes.Where(Parallel))
                    {
                        double offset = lane.Offset * Math.Sign((lane.NormalX * nx) + (lane.NormalY * ny));
                        low = Math.Min(low, offset);
                        high = Math.Max(high, offset);
                    }

                    double middle = (low + high) / 2;
                    xx += nx * nx;
                    xy += nx * ny;
                    yy += ny * ny;
                    bx += nx * middle;
                    by += ny * middle;
                }

                double determinant = (xx * yy) - (xy * xy);
                stations.Add(station.Key, bx == 0 && by == 0
                    ? station.Key
                    : new MapPoint(
                        station.Key.X + (((bx * yy) - (by * xy)) / determinant),
                        station.Key.Y + (((by * xx) - (bx * xy)) / determinant)));
            }

            return stations;
        }

        private static IReadOnlyList<MapPoint> Draw(
            IReadOnlyList<MapPoint> points,
            EdgeLane[] edges,
            Dictionary<MapPoint, MapPoint> stations,
            Dictionary<MapPoint, (MapPoint Towards, double Distance)> slides)
        {
            if (edges.All(edge => edge.Offset == 0) && !points.Any(slides.ContainsKey))
            {
                return points;
            }

            // A loop line starts and ends at the same station, and turns there like
            // anywhere else. Drawn as two loose ends, it would not close.
            bool loop = points.Count > 3 && points[0].Equals(points[points.Count - 1]) && edges.Any(edge => !edge.IsEmpty);
            List<MapPoint> drawn = new List<MapPoint>(points.Count + 2);
            for (int i = 0; i < points.Count; i++)
            {
                int before = i - 1;
                while (before >= 0 && edges[before].IsEmpty)
                {
                    before--;
                }

                int after = i;
                while (after < edges.Length && edges[after].IsEmpty)
                {
                    after++;
                }

                if (loop && before < 0)
                {
                    before = Array.FindLastIndex(edges, edge => !edge.IsEmpty);
                }

                if (loop && after >= edges.Length)
                {
                    after = Array.FindIndex(edges, edge => !edge.IsEmpty);
                }

                bool starts = before < 0;
                bool ends = after >= edges.Length;
                if (starts && ends)
                {
                    drawn.Add(points[i]);
                    continue;
                }

                MapPoint marker = stations[points[i]];
                if (starts || ends)
                {
                    drawn.Add(NearestOnLane(points[i], edges[starts ? after : before], marker));
                    continue;
                }

                EdgeLane a = edges[before];
                EdgeLane b = edges[after];
                double cross = (a.NormalX * b.NormalY) - (a.NormalY * b.NormalX);

                // On the outside of a hairpin the two lanes meet well past the
                // station, which draws as a spike. Cut across at the marker instead.
                bool spikes = Math.Abs(TurnAt(points[before], points[i], points[after + 1])) > 100
                    && SpikesPast(points[before], points[i], points[after + 1], a, b);
                if (Math.Abs(cross) > 0.02 && !spikes)
                {
                    MapPoint corner = new MapPoint(
                        points[i].X + (((a.Offset * b.NormalY) - (b.Offset * a.NormalY)) / cross),
                        points[i].Y + (((b.Offset * a.NormalX) - (a.Offset * b.NormalX)) / cross));
                    if (!slides.TryGetValue(points[i], out (MapPoint Towards, double Distance) slide))
                    {
                        drawn.Add(corner);
                        continue;
                    }

                    MapPoint stop = Slide(corner, points[i], slide);
                    bool stopFirst = slide.Towards.Equals(points[before]);
                    if (stopFirst)
                    {
                        drawn.Add(stop);
                    }

                    // A loop opens and closes at the stop, with the corner inside it.
                    bool outsideLoop = loop && (i == 0 ? !stopFirst : i == points.Count - 1 && stopFirst);
                    if (!outsideLoop)
                    {
                        drawn.Add(corner);
                    }

                    if (!stopFirst)
                    {
                        drawn.Add(stop);
                    }

                    continue;
                }

                // Straight through, or turning back: both sides are the same lane.
                MapPoint arrive = NearestOnLane(points[i], a, marker);
                MapPoint leave = NearestOnLane(points[i], b, marker);
                drawn.Add(arrive);
                if (Distance(arrive, leave) > Epsilon)
                {
                    drawn.Add(leave);
                }
            }

            return drawn;
        }

        /// <summary>Whether two offset edges meet beyond their shared station rather than short of it.</summary>
        private static bool SpikesPast(MapPoint from, MapPoint at, MapPoint to, EdgeLane a, EdgeLane b)
        {
            double cross = (a.NormalX * b.NormalY) - (a.NormalY * b.NormalX);
            if (Math.Abs(cross) <= 0.02)
            {
                return false;
            }

            double tipX = ((a.Offset * b.NormalY) - (b.Offset * a.NormalY)) / cross;
            double tipY = ((b.Offset * a.NormalX) - (a.Offset * b.NormalX)) / cross;
            return (tipX * (at.X - from.X)) + (tipY * (at.Y - from.Y)) > Epsilon
                && (tipX * (at.X - to.X)) + (tipY * (at.Y - to.Y)) > Epsilon;
        }

        /// <summary>The point of an offset edge level with the marker, so a line that ends there ends at it.</summary>
        private static MapPoint NearestOnLane(MapPoint vertex, EdgeLane edge, MapPoint marker)
        {
            double along = ((marker.X - vertex.X) * edge.NormalY) - ((marker.Y - vertex.Y) * edge.NormalX);
            return new MapPoint(
                vertex.X + (edge.NormalX * edge.Offset) + (edge.NormalY * along),
                vertex.Y + (edge.NormalY * edge.Offset) - (edge.NormalX * along));
        }

        private static bool RunSideBySide(Unit first, Unit second, double stroke)
        {
            return !string.Equals(first.LaneKey, second.LaneKey, StringComparison.Ordinal)
                && first.Runs.Any(a => second.Runs.Any(b => Overlap(a, b) > stroke * SameLineDistance));
        }

        private static double Overlap(Run a, Run b)
        {
            return Math.Min(a.To, b.To) - Math.Max(a.From, b.From);
        }

        private static double Along(double x, double y, int axis) => (x * AxisX[axis]) + (y * AxisY[axis]);

        private static double Across(double x, double y, int axis) => (y * AxisX[axis]) - (x * AxisY[axis]);

        internal static double Distance(MapPoint a, MapPoint b)
        {
            return Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)));
        }

        private static int Find(int[] parent, int index)
        {
            while (parent[index] != index)
            {
                index = parent[index] = parent[parent[index]];
            }

            return index;
        }

        private static void Join(int[] parent, int a, int b)
        {
            int rootA = Find(parent, a);
            int rootB = Find(parent, b);
            parent[Math.Max(rootA, rootB)] = Math.Min(rootA, rootB);
        }
    }
}
