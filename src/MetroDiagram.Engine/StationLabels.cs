using System;
using System.Collections.Generic;
using System.Linq;

namespace MetroDiagram.Engine
{
    public readonly struct LabelBox
    {
        public LabelBox(double left, double top, double right, double bottom)
        {
            Left = left;
            Top = top;
            Right = right;
            Bottom = bottom;
        }

        public double Left { get; }

        public double Top { get; }

        public double Right { get; }

        public double Bottom { get; }

        internal double Area => Math.Max(0, Right - Left) * Math.Max(0, Bottom - Top);

        internal double OverlapArea(LabelBox other)
        {
            return Math.Max(0, Math.Min(Right, other.Right) - Math.Max(Left, other.Left))
                * Math.Max(0, Math.Min(Bottom, other.Bottom) - Math.Max(Top, other.Top));
        }

        internal double DistanceTo(MapPoint point)
        {
            double dx = Math.Max(0, Math.Max(Left - point.X, point.X - Right));
            double dy = Math.Max(0, Math.Max(Top - point.Y, point.Y - Bottom));
            return Math.Sqrt((dx * dx) + (dy * dy));
        }
    }

    /// <summary>One place a station's name could go.</summary>
    public sealed class LabelSlot
    {
        internal LabelSlot(string name, LabelBox box, string anchor, double sideX, double sideY, double cost)
        {
            Name = name;
            Box = box;
            Anchor = anchor;
            SideX = sideX;
            SideY = sideY;
            Cost = cost;
        }

        /// <summary>"right", "top-left" and so on, with "-far" for the outer ring.</summary>
        public string Name { get; }

        public LabelBox Box { get; }

        /// <summary>SVG text-anchor that keeps the text against the station when fonts differ.</summary>
        public string Anchor { get; }

        internal double SideX { get; }

        internal double SideY { get; }

        internal double Cost { get; }
    }

    /// <summary>A station marker, and its name if it has one to place.</summary>
    public sealed class LabelledStation
    {
        /// <param name="center">Middle of the marker.</param>
        /// <param name="reachX">How far the marker extends sideways; more than its radius when stretched.</param>
        /// <param name="reachY">How far it extends up and down.</param>
        /// <param name="slots">Where the name may go; empty for a station drawn without one.</param>
        /// <param name="mayHide">Whether the name may be left out when nowhere is clear.</param>
        public LabelledStation(MapPoint center, double reachX, double reachY, IReadOnlyList<LabelSlot> slots, bool mayHide)
        {
            Center = center;
            ReachX = reachX;
            ReachY = reachY;
            Slots = slots;
            MayHide = mayHide;
        }

        public MapPoint Center { get; }

        public double ReachX { get; }

        public double ReachY { get; }

        public IReadOnlyList<LabelSlot> Slots { get; }

        public bool MayHide { get; }

        internal LabelBox Marker => new LabelBox(Center.X - ReachX, Center.Y - ReachY, Center.X + ReachX, Center.Y + ReachY);
    }

    /// <summary>
    /// Decides where every station name goes, all of them together.
    ///
    /// Names used to be placed one at a time, each taking the best spot left. That
    /// keeps them off each other and nothing else: next-door stops agreed on a side
    /// 29% of the time over the 29 real exports and took opposite sides 32%, which
    /// is chance. On a drawn map a line's names run down one side of it, so a reader
    /// can follow them, and that is a property of the line, not of any one name.
    ///
    /// So the whole sheet is one choice, priced as a sum: names over names, names
    /// over stations, lines through names, and neighbours on different sides. Each
    /// line is solved exactly end to end with everything else held still, over and
    /// over until no line can improve. Used by both renderers.
    /// </summary>
    public static class StationLabels
    {
        /// <summary>The name is left out.</summary>
        public const int Hidden = -1;

        // Prices, worst first: a name nobody can read or that is not there, one a
        // line runs through, one cut off from its station, one on the wrong side of
        // its line. Leaving a name out has to stay dearer than a line behind it:
        // that can still be read. Between those, the numbers only have to keep the
        // order when a few small faults add up.
        private const double NameOverName = 60;
        private const double NameOverStation = 60;
        private const double OutsideSheet = 80;
        private const double HiddenName = 90;
        private const double LineThroughName = 26;
        private const double NearerWrongStation = 10;
        private const double SideChange = 12;
        private const double SlotChange = 4;
        private const double LineBetween = 14;
        private const double WorstStillReadable = 70;
        private const double FarSlot = 8;
        private const double TightAgainstLine = 4;
        private const double DiagonalSlot = 2;

        private const int Rounds = 12;

        /// <summary>
        /// The usual places round a station: beside, above and below, corners, and
        /// all of them again further out.
        /// </summary>
        public static IReadOnlyList<LabelSlot> SlotsAround(
            MapPoint center,
            double reachX,
            double reachY,
            double width,
            double height,
            double gap)
        {
            List<LabelSlot> slots = new List<LabelSlot>(16);
            foreach (bool far in new[] { false, true })
            {
                double extra = far ? height : 0;
                string suffix = far ? "-far" : string.Empty;
                double cost = far ? FarSlot : 0;
                double x = reachX + gap + extra;
                double y = reachY + gap + extra;
                double cornerX = (reachX * 0.7) + (gap * 0.9) + extra;
                double cornerY = (reachY * 0.7) + (gap * 0.6) + extra;

                void Add(string name, double left, double top, string anchor, double sideX, double sideY, double price)
                {
                    slots.Add(new LabelSlot(
                        name + suffix,
                        new LabelBox(left, top, left + width, top + height),
                        anchor,
                        sideX,
                        sideY,
                        cost + price));
                }

                const double Half = 0.70710678118654752;
                Add("right", center.X + x, center.Y - (height / 2), "start", 1, 0, 0);
                Add("left", center.X - x - width, center.Y - (height / 2), "end", -1, 0, 0.2);
                Add("top", center.X - (width / 2), center.Y - y - height, "middle", 0, -1, 0.4);
                Add("bottom", center.X - (width / 2), center.Y + y, "middle", 0, 1, 0.6);
                Add("top-right", center.X + cornerX, center.Y - cornerY - height, "start", Half, -Half, DiagonalSlot);
                Add("bottom-right", center.X + cornerX, center.Y + cornerY, "start", Half, Half, DiagonalSlot);
                Add("top-left", center.X - cornerX - width, center.Y - cornerY - height, "end", -Half, -Half, DiagonalSlot);
                Add("bottom-left", center.X - cornerX - width, center.Y + cornerY, "end", -Half, Half, DiagonalSlot);
            }

            return slots;
        }

        /// <param name="stations">Every marker on the sheet, named or not.</param>
        /// <param name="lines">Lines as indices into <paramref name="stations"/>, in riding order.</param>
        /// <param name="paths">What is drawn for the lines.</param>
        /// <param name="stroke">Width the lines are drawn at.</param>
        /// <param name="sheet">Where names may go.</param>
        /// <returns>For each station, an index into its slots, or <see cref="Hidden"/>.</returns>
        public static int[] Place(
            IReadOnlyList<LabelledStation> stations,
            IReadOnlyList<IReadOnlyList<int>> lines,
            IReadOnlyList<IReadOnlyList<MapPoint>> paths,
            double stroke,
            LabelBox sheet)
        {
            Sheet problem = new Sheet(stations, lines, paths, stroke, sheet);
            int[] best = problem.StartFromOwnBest();
            double bestCost = problem.Total(best);
            for (int round = 0; round < Rounds; round++)
            {
                double before = bestCost;
                foreach (int[] chain in problem.Chains)
                {
                    int[] candidate = problem.SolveChain(chain, best);
                    double cost = problem.Total(candidate);
                    if (cost < bestCost - 1e-9)
                    {
                        best = candidate;
                        bestCost = cost;
                    }
                }

                if (bestCost > before - 1e-6)
                {
                    break;
                }
            }

            return best;
        }

        private sealed class Sheet
        {
            private readonly IReadOnlyList<LabelledStation> _stations;

            // Price of each slot by itself, with one more entry at the end for
            // leaving the name out.
            private readonly double[][] _own;
            private readonly Dictionary<int, double[,]>[] _between;

            public Sheet(
                IReadOnlyList<LabelledStation> stations,
                IReadOnlyList<IReadOnlyList<int>> lines,
                IReadOnlyList<IReadOnlyList<MapPoint>> paths,
                double stroke,
                LabelBox sheet)
            {
                _stations = stations;
                _own = new double[stations.Count][];
                _between = new Dictionary<int, double[,]>[stations.Count];
                for (int i = 0; i < stations.Count; i++)
                {
                    _own[i] = stations[i].Slots
                        .Select(slot => PriceSlot(i, slot, paths, stroke, sheet))
                        .Concat(new[] { stations[i].MayHide ? HiddenName : double.PositiveInfinity })
                        .ToArray();
                    _between[i] = new Dictionary<int, double[,]>();
                }

                PriceOverlaps();
                Chains = PriceSides(lines);
            }

            /// <summary>Named stops of each line in riding order, then every one alone.</summary>
            public List<int[]> Chains { get; }

            public int[] StartFromOwnBest()
            {
                return _own.Select((prices, i) => _stations[i].Slots.Count == 0
                    ? Hidden
                    : Array.IndexOf(prices, prices.Take(prices.Length - 1).Min())).ToArray();
            }

            public double Total(int[] choice)
            {
                double total = 0;
                for (int i = 0; i < choice.Length; i++)
                {
                    if (_stations[i].Slots.Count == 0)
                    {
                        continue;
                    }

                    total += _own[i][Row(i, choice[i])];
                    foreach (KeyValuePair<int, double[,]> other in _between[i])
                    {
                        if (other.Key > i)
                        {
                            total += other.Value[Row(i, choice[i]), Row(other.Key, choice[other.Key])];
                        }
                    }
                }

                return total;
            }

            /// <summary>
            /// The best slots for one line's names, given everyone else's. Exact
            /// between neighbours; names further along the same line are held where
            /// they are, and the caller checks the real total before accepting.
            /// </summary>
            public int[] SolveChain(int[] chain, int[] choice)
            {
                HashSet<int> moving = new HashSet<int>(chain);
                double[][] cost = new double[chain.Length][];
                int[][] from = new int[chain.Length][];
                for (int position = 0; position < chain.Length; position++)
                {
                    int station = chain[position];
                    int previous = position == 0 ? -1 : chain[position - 1];
                    int next = position == chain.Length - 1 ? -1 : chain[position + 1];
                    cost[position] = (double[])_own[station].Clone();
                    from[position] = new int[cost[position].Length];
                    foreach (KeyValuePair<int, double[,]> other in _between[station])
                    {
                        if (other.Key == previous || other.Key == next)
                        {
                            continue;
                        }

                        // Between two that both move, half each, so neither the
                        // first nor the last to be looked at carries it all.
                        double share = moving.Contains(other.Key) ? 0.5 : 1;
                        int fixedRow = Row(other.Key, choice[other.Key]);
                        for (int row = 0; row < cost[position].Length; row++)
                        {
                            cost[position][row] += share * other.Value[row, fixedRow];
                        }
                    }

                    if (position == 0)
                    {
                        continue;
                    }

                    _between[station].TryGetValue(previous, out double[,]? step);
                    for (int row = 0; row < cost[position].Length; row++)
                    {
                        double best = double.PositiveInfinity;
                        for (int before = 0; before < cost[position - 1].Length; before++)
                        {
                            double total = cost[position - 1][before] + (step == null ? 0 : step[row, before]);
                            if (total < best)
                            {
                                best = total;
                                from[position][row] = before;
                            }
                        }

                        cost[position][row] += best;
                    }
                }

                int[] solved = (int[])choice.Clone();
                int chosen = Array.IndexOf(cost[chain.Length - 1], cost[chain.Length - 1].Min());
                for (int position = chain.Length - 1; position >= 0; position--)
                {
                    int station = chain[position];
                    solved[station] = chosen == _stations[station].Slots.Count ? Hidden : chosen;
                    chosen = from[position][chosen];
                }

                return solved;
            }

            private int Row(int station, int slot)
            {
                return slot == Hidden ? _stations[station].Slots.Count : slot;
            }

            private double PriceSlot(
                int station,
                LabelSlot slot,
                IReadOnlyList<IReadOnlyList<MapPoint>> paths,
                double stroke,
                LabelBox sheet)
            {
                LabelBox box = slot.Box;
                double height = box.Bottom - box.Top;
                double price = slot.Cost;
                double outside = box.Area - box.OverlapArea(sheet);
                if (outside > 0.01)
                {
                    price += OutsideSheet * (1 + (outside / box.Area));
                }

                double own = box.DistanceTo(_stations[station].Center);
                bool nearerAnother = false;
                for (int other = 0; other < _stations.Count; other++)
                {
                    if (other == station)
                    {
                        continue;
                    }

                    double covered = box.OverlapArea(_stations[other].Marker) / _stations[other].Marker.Area;
                    if (covered > 0)
                    {
                        price += NameOverStation * (0.5 + covered);
                    }

                    nearerAnother |= box.DistanceTo(_stations[other].Center) < own - 1;
                }

                // These add up, but not past the price of leaving the name out: a
                // name with a grid of lines behind it is still there to be read.
                double untidy = nearerAnother ? NearerWrongStation : 0;

                // The letters themselves are less tall than the line of text.
                LabelBox letters = new LabelBox(box.Left, box.Top + (height * 0.12), box.Right, box.Bottom - (height * 0.12));
                (MapPoint edge, MapPoint near) = Gap(_stations[station], box);
                bool cutOff = false;
                foreach (IReadOnlyList<MapPoint> path in paths)
                {
                    double inside = 0;
                    double closest = double.MaxValue;
                    double toStation = double.MaxValue;
                    LabelBox marker = _stations[station].Marker;
                    for (int i = 0; i + 1 < path.Count; i++)
                    {
                        double distance = Distance(path[i], path[i + 1], letters);
                        closest = Math.Min(closest, distance);
                        toStation = Math.Min(toStation, Distance(path[i], path[i + 1], marker));
                        if (distance < (stroke / 2) - 1)
                        {
                            inside += Math.Max(1, LengthInside(path[i], path[i + 1], letters));
                        }

                        cutOff |= Crosses(edge, near, path[i], path[i + 1]);
                    }

                    if (inside > 0)
                    {
                        // Crossing the name costs less than running along it.
                        untidy += LineThroughName * Math.Min(3, 0.6 + (0.4 * inside / height));
                    }
                    else if (toStation > 0 && closest < (stroke / 2) + (height * 0.2))
                    {
                        // The outline round the letters bites into a line this near.
                        // The station's own lines are always near, and look right.
                        untidy += TightAgainstLine;
                    }
                }

                untidy += cutOff ? LineBetween : 0;
                return price + Math.Min(untidy, WorstStillReadable);
            }

            private static double Distance(MapPoint a, MapPoint b, LabelBox box)
            {
                if (LengthInside(a, b, box) > 0)
                {
                    return 0;
                }

                // Apart, so the closest pair has a corner of the box or an end of
                // the segment in it.
                double dx = b.X - a.X;
                double dy = b.Y - a.Y;
                double square = Math.Max(1e-9, (dx * dx) + (dy * dy));
                double ToSegment(double x, double y)
                {
                    double along = Math.Max(0, Math.Min(1, (((x - a.X) * dx) + ((y - a.Y) * dy)) / square));
                    return CorridorLanes.Distance(new MapPoint(x, y), new MapPoint(a.X + (dx * along), a.Y + (dy * along)));
                }

                return new[]
                {
                    box.DistanceTo(a),
                    box.DistanceTo(b),
                    ToSegment(box.Left, box.Top),
                    ToSegment(box.Right, box.Top),
                    ToSegment(box.Left, box.Bottom),
                    ToSegment(box.Right, box.Bottom)
                }.Min();
            }

            /// <summary>The clear space between a marker and a name: from the one's edge to the other's.</summary>
            private static (MapPoint Edge, MapPoint Near) Gap(LabelledStation station, LabelBox box)
            {
                MapPoint near = new MapPoint(
                    Math.Max(box.Left, Math.Min(box.Right, station.Center.X)),
                    Math.Max(box.Top, Math.Min(box.Bottom, station.Center.Y)));
                double dx = near.X - station.Center.X;
                double dy = near.Y - station.Center.Y;
                double share = Math.Min(
                    1,
                    Math.Min(station.ReachX / Math.Max(1e-6, Math.Abs(dx)), station.ReachY / Math.Max(1e-6, Math.Abs(dy))));
                return (new MapPoint(station.Center.X + (dx * share), station.Center.Y + (dy * share)), near);
            }

            private static bool Crosses(MapPoint a, MapPoint b, MapPoint c, MapPoint d)
            {
                double Side(MapPoint from, MapPoint to, MapPoint point) =>
                    ((to.X - from.X) * (point.Y - from.Y)) - ((to.Y - from.Y) * (point.X - from.X));
                return Side(a, b, c) * Side(a, b, d) < 0 && Side(c, d, a) * Side(c, d, b) < 0;
            }

            private void PriceOverlaps()
            {
                for (int a = 0; a < _stations.Count; a++)
                {
                    for (int b = a + 1; b < _stations.Count; b++)
                    {
                        IReadOnlyList<LabelSlot> slotsA = _stations[a].Slots;
                        IReadOnlyList<LabelSlot> slotsB = _stations[b].Slots;
                        double[,]? prices = null;
                        for (int i = 0; i < slotsA.Count; i++)
                        {
                            for (int j = 0; j < slotsB.Count; j++)
                            {
                                // With a letter's space between them, or two names end
                                // to end read as one.
                                LabelBox spaced = slotsA[i].Box;
                                double space = (spaced.Bottom - spaced.Top) * 0.5;
                                spaced = new LabelBox(spaced.Left - space, spaced.Top, spaced.Right + space, spaced.Bottom);
                                double area = spaced.OverlapArea(slotsB[j].Box);
                                if (area <= 0)
                                {
                                    continue;
                                }

                                prices = prices ?? new double[slotsA.Count + 1, slotsB.Count + 1];
                                prices[i, j] = NameOverName
                                    * Math.Min(1.5, 0.4 + (2 * area / Math.Min(slotsA[i].Box.Area, slotsB[j].Box.Area)));
                            }
                        }

                        if (prices != null)
                        {
                            Link(a, b, prices);
                        }
                    }
                }
            }

            private List<int[]> PriceSides(IReadOnlyList<IReadOnlyList<int>> lines)
            {
                List<int[]> chains = new List<int[]>();
                HashSet<long> priced = new HashSet<long>();
                foreach (IReadOnlyList<int> line in lines)
                {
                    int[] chain = line.Where(station => _stations[station].Slots.Count > 0).Distinct().ToArray();
                    if (chain.Length == 0)
                    {
                        continue;
                    }

                    chains.Add(chain);
                    for (int i = 0; i + 1 < chain.Length; i++)
                    {
                        int a = Math.Min(chain[i], chain[i + 1]);
                        int b = Math.Max(chain[i], chain[i + 1]);
                        if (!priced.Add(((long)a << 32) | (uint)b))
                        {
                            continue;
                        }

                        // Which side is a matter of the line's direction: beside a
                        // vertical line, "right" and "top-right" are the same side.
                        IReadOnlyList<LabelSlot> slotsA = _stations[a].Slots;
                        IReadOnlyList<LabelSlot> slotsB = _stations[b].Slots;
                        double dx = _stations[b].Center.X - _stations[a].Center.X;
                        double dy = _stations[b].Center.Y - _stations[a].Center.Y;
                        double length = Math.Max(1e-6, Math.Sqrt((dx * dx) + (dy * dy)));

                        // -1, 0 or 1: a name straight beside a diagonal line is as
                        // much on that side of it as one off its corner.
                        int Across(LabelSlot slot)
                        {
                            double across = ((slot.SideY * dx) - (slot.SideX * dy)) / length;
                            return across > 0.35 ? 1 : across < -0.35 ? -1 : 0;
                        }

                        double[,] prices = new double[slotsA.Count + 1, slotsB.Count + 1];
                        for (int x = 0; x < slotsA.Count; x++)
                        {
                            for (int y = 0; y < slotsB.Count; y++)
                            {
                                double apart = Math.Abs(Across(slotsA[x]) - Across(slotsB[y])) / 2.0;
                                double agreement = (slotsA[x].SideX * slotsB[y].SideX) + (slotsA[x].SideY * slotsB[y].SideY);
                                prices[x, y] = (SideChange * apart) + (SlotChange * (1 - agreement) / 2);
                            }
                        }

                        Link(a, b, prices);
                    }
                }

                chains.AddRange(Enumerable.Range(0, _stations.Count)
                    .Where(station => _stations[station].Slots.Count > 0)
                    .Select(station => new[] { station }));
                return chains;
            }

            private void Link(int a, int b, double[,] prices)
            {
                if (!_between[a].TryGetValue(b, out double[,]? forward))
                {
                    forward = new double[prices.GetLength(0), prices.GetLength(1)];
                    _between[a].Add(b, forward);
                    _between[b].Add(a, new double[prices.GetLength(1), prices.GetLength(0)]);
                }

                double[,] backward = _between[b][a];
                for (int i = 0; i < prices.GetLength(0); i++)
                {
                    for (int j = 0; j < prices.GetLength(1); j++)
                    {
                        forward[i, j] += prices[i, j];
                        backward[j, i] += prices[i, j];
                    }
                }
            }

            /// <summary>Length of a segment inside a box, by clipping it against each side in turn.</summary>
            private static double LengthInside(MapPoint a, MapPoint b, LabelBox box)
            {
                double dx = b.X - a.X;
                double dy = b.Y - a.Y;
                double enter = 0;
                double leave = 1;
                bool Clip(double speed, double room)
                {
                    if (Math.Abs(speed) < 1e-9)
                    {
                        return room > 0;
                    }

                    if (speed < 0)
                    {
                        enter = Math.Max(enter, room / speed);
                    }
                    else
                    {
                        leave = Math.Min(leave, room / speed);
                    }

                    return enter < leave;
                }

                return Clip(-dx, a.X - box.Left) && Clip(dx, box.Right - a.X)
                    && Clip(-dy, a.Y - box.Top) && Clip(dy, box.Bottom - a.Y)
                    ? Math.Sqrt((dx * dx) + (dy * dy)) * (leave - enter)
                    : 0;
            }
        }
    }
}
