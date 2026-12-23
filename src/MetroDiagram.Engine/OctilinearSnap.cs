using System;
using System.Collections.Generic;
using System.Linq;

namespace MetroDiagram.Engine
{
    public sealed class OctilinearSnapResult
    {
        internal OctilinearSnapResult(IReadOnlyList<MapPoint> positions, int edges, int pinned, int turned)
        {
            Positions = positions;
            EdgeCount = edges;
            PinnedEdgeCount = pinned;
            TurnedEdgeCount = turned;
        }

        public IReadOnlyList<MapPoint> Positions { get; }

        public int EdgeCount { get; }

        /// <summary>Edges placed exactly on a compass heading.</summary>
        public int PinnedEdgeCount { get; }

        /// <summary>Edges given a second-choice heading, or none, to keep stations apart.</summary>
        public int TurnedEdgeCount { get; }
    }

    /// <summary>
    /// Pulls an annealed layout onto the eight compass headings, exactly.
    ///
    /// The annealer treats octilinearity as one cost among several, so it lands
    /// near the grid rather than on it. Once every edge has a heading, "this edge
    /// lies on that heading" is linear in the two station positions, so the map is
    /// one weighted least-squares problem: stations stay where the annealer put
    /// them as far as the headings allow. Headings go to runs rather than edges,
    /// or a line that is meant to be straight comes out as a staircase.
    ///
    /// Headings chosen one run at a time can contradict each other. Three stations
    /// joined in a small triangle whose sides round to east, east and north-east
    /// have exactly one solution: all three on the same spot. No amount of
    /// "keep apart" helps, because nothing is free to move, so when stations end
    /// up on top of each other the headings around them are reconsidered. A
    /// station that has vanished under its neighbour is a worse map than an edge
    /// on its second-choice heading, or one left off the grid for CorridorLanes to
    /// draw with a bend in it.
    ///
    /// Used by both renderers; there is one copy on purpose.
    /// </summary>
    public static class OctilinearSnap
    {
        /// <summary>
        /// How far an edge may stray from its run's heading before it starts a run
        /// of its own. Just under half the 45 degrees between headings, so an edge
        /// never joins a run it is not nearest to.
        /// </summary>
        private const double RunToleranceDegrees = 22;

        /// <summary>
        /// Weight of a heading against 1 for "stay put". Heading rows are relative,
        /// so sliding a whole run sideways satisfies them for free; the ratio has to
        /// be large enough that sliding always beats bending an edge off its heading.
        /// </summary>
        private const double HeadingWeight = 12000;

        private const double SpacingWeight = 40;

        /// <summary>Station spacing to restore, as a share of the median edge.</summary>
        private const double SpacingFraction = 0.45;

        /// <summary>Closer than this share of the wanted spacing, two stations read as one.</summary>
        private const double CollapsedFraction = 0.6;

        private const int SpacingRounds = 6;

        /// <summary>
        /// Price of an edge with a bend in it, on the scale where moving one station
        /// by the wanted spacing costs 1 and losing a station costs 1000 or more.
        /// </summary>
        private const double UnpinnedCost = 30;

        private const int Unpinned = -1;

        private const double Epsilon = 1e-9;

        private static readonly double[] AxisX = { 1, 0.70710678118654752, 0, -0.70710678118654752 };
        private static readonly double[] AxisY = { 0, 0.70710678118654752, 1, 0.70710678118654752 };

        /// <param name="positions">Station positions.</param>
        /// <param name="routes">Lines as indices into <paramref name="positions"/>, in riding order.</param>
        /// <param name="markerSize">Width of the largest station marker; no two stations may end up closer.</param>
        public static OctilinearSnapResult Apply(
            IReadOnlyList<MapPoint> positions,
            IReadOnlyList<IReadOnlyList<int>> routes,
            double markerSize)
        {
            Problem problem = new Problem(positions, routes, markerSize);
            if (problem.Edges.Count == 0)
            {
                return new OctilinearSnapResult(positions, 0, 0, 0);
            }

            int[] firstChoice = problem.AssignHeadings();
            int[] headings = (int[])firstChoice.Clone();
            Solution best = problem.Solve(headings);

            // Each round fixes at least one collapse or is the last.
            for (int round = 0; round < problem.Edges.Count && best.Collapsed.Count > 0; round++)
            {
                Solution? improved = null;
                int improvedEdge = -1;
                int improvedHeading = 0;
                foreach (int edge in problem.EdgesAround(best.Collapsed[0]))
                {
                    int current = headings[edge];
                    foreach (int candidate in problem.Alternatives(edge, current))
                    {
                        headings[edge] = candidate;
                        Solution solution = problem.Solve(headings);
                        if (solution.Cost < (improved ?? best).Cost - Epsilon)
                        {
                            improved = solution;
                            improvedEdge = edge;
                            improvedHeading = candidate;
                        }
                    }

                    headings[edge] = current;
                }

                if (improved == null)
                {
                    // Nothing next to this pair helps. Leave it, and try the others.
                    best.Collapsed.RemoveAt(0);
                    continue;
                }

                headings[improvedEdge] = improvedHeading;
                best = improved;
            }

            return new OctilinearSnapResult(
                best.Positions,
                problem.Edges.Count,
                headings.Count(heading => heading != Unpinned),
                headings.Where((heading, edge) => heading != firstChoice[edge]).Count());
        }

        private sealed class Solution
        {
            public MapPoint[] Positions = Array.Empty<MapPoint>();
            public List<(int A, int B)> Collapsed = new List<(int A, int B)>();
            public double Cost;
        }

        private sealed class Problem
        {
            private readonly MapPoint[] _original;
            private readonly IReadOnlyList<IReadOnlyList<int>> _routes;
            private readonly Dictionary<long, int> _edgeIndex = new Dictionary<long, int>();
            private readonly double _spacing;
            private readonly double _collapsed;

            public Problem(IReadOnlyList<MapPoint> positions, IReadOnlyList<IReadOnlyList<int>> routes, double markerSize)
            {
                _original = positions.ToArray();
                _routes = routes;

                // Sorted, because the solver sums floating-point rows in this order
                // and the result has to come out the same every time.
                SortedSet<long> keys = new SortedSet<long>();
                foreach (IReadOnlyList<int> route in routes)
                {
                    for (int i = 1; i < route.Count; i++)
                    {
                        if (Length(_original[route[i - 1]], _original[route[i]]) > 1e-4)
                        {
                            keys.Add(Key(route[i - 1], route[i]));
                        }
                    }
                }

                foreach (long key in keys)
                {
                    _edgeIndex.Add(key, Edges.Count);
                    Edges.Add(((int)(key >> 32), (int)(key & 0xFFFFFFFFL)));
                }

                List<double> lengths = Edges.Select(edge => Length(_original[edge.A], _original[edge.B])).ToList();
                lengths.Sort();
                double typical = lengths.Count == 0 ? 0 : lengths[lengths.Count / 2] * SpacingFraction;

                // Some slack over the marker itself: the sheet may still be scaled
                // to fit, and lanes shift markers by up to a stroke.
                _collapsed = Math.Max(typical * CollapsedFraction, markerSize * 1.2);
                _spacing = Math.Max(typical, _collapsed * 1.1);
            }

            public List<(int A, int B)> Edges { get; } = new List<(int A, int B)>();

            /// <summary>
            /// One heading per edge, from the run it belongs to. The first line to
            /// reach a shared edge decides, so a trunk keeps one heading.
            /// </summary>
            public int[] AssignHeadings()
            {
                int[] headings = Enumerable.Repeat(Unpinned, Edges.Count).ToArray();
                foreach (IReadOnlyList<int> route in _routes)
                {
                    int current = Unpinned;
                    for (int i = 1; i < route.Count; i++)
                    {
                        if (!_edgeIndex.TryGetValue(Key(route[i - 1], route[i]), out int edge))
                        {
                            continue;
                        }

                        if (current == Unpinned || HeadingError(edge, current) > RunToleranceDegrees)
                        {
                            current = Enumerable.Range(0, AxisX.Length).OrderBy(axis => HeadingError(edge, axis)).First();
                        }

                        if (headings[edge] == Unpinned)
                        {
                            headings[edge] = current;
                        }
                    }
                }

                return headings;
            }

            /// <summary>Edges at either station of a pair, and one stop further out.</summary>
            public IEnumerable<int> EdgesAround((int A, int B) pair)
            {
                HashSet<int> near = new HashSet<int> { pair.A, pair.B };
                foreach ((int a, int b) in Edges)
                {
                    if (a == pair.A || a == pair.B || b == pair.A || b == pair.B)
                    {
                        near.Add(a);
                        near.Add(b);
                    }
                }

                return Enumerable.Range(0, Edges.Count)
                    .Where(edge => near.Contains(Edges[edge].A) && near.Contains(Edges[edge].B));
            }

            /// <summary>The next heading round on either side; no heading at all only when those run out.</summary>
            public IEnumerable<int> Alternatives(int edge, int current)
            {
                foreach (int axis in Enumerable.Range(0, AxisX.Length))
                {
                    if (axis != current && HeadingError(edge, axis) < 67.5)
                    {
                        yield return axis;
                    }
                }

                if (current != Unpinned)
                {
                    yield return Unpinned;
                }
            }

            public Solution Solve(int[] headings)
            {
                double[][] fixedRows = BuildHeadingRows(headings);
                Dictionary<long, (int A, int B)> requests = new Dictionary<long, (int A, int B)>();
                MapPoint[] solved = SolveRows(fixedRows, requests.Values);
                List<(int A, int B)> crowded = Crowded(solved, _spacing);
                for (int round = 0; round < SpacingRounds && crowded.Count > 0; round++)
                {
                    // A pair stays requested once it has been: dropping it as soon as
                    // it is satisfied only lets it spring back the next time round.
                    int before = requests.Count;
                    foreach ((int a, int b) in crowded)
                    {
                        requests[Key(a, b)] = (a, b);
                    }

                    if (requests.Count == before)
                    {
                        break;
                    }

                    solved = SolveRows(fixedRows, requests.Values);
                    crowded = Crowded(solved, _spacing);
                }

                return Judge(headings, solved);
            }

            private Solution Judge(int[] headings, MapPoint[] solved)
            {
                Solution solution = new Solution { Positions = solved, Collapsed = Crowded(solved, _collapsed) };
                double cost = 0;
                foreach ((int a, int b) in solution.Collapsed)
                {
                    cost += 1000 * (2 - (Length(solved[a], solved[b]) / _spacing));
                }

                for (int i = 0; i < solved.Length; i++)
                {
                    double moved = Length(solved[i], _original[i]) / _spacing;
                    cost += moved * moved;
                }

                for (int edge = 0; edge < Edges.Count; edge++)
                {
                    (int a, int b) = Edges[edge];
                    double along = ((solved[b].X - solved[a].X) * (_original[b].X - _original[a].X))
                        + ((solved[b].Y - solved[a].Y) * (_original[b].Y - _original[a].Y));
                    cost += along < 0 ? 1000 : 0;
                    cost += headings[edge] == Unpinned ? UnpinnedCost : 0;
                }

                for (int i = 0; i < Edges.Count; i++)
                {
                    for (int j = i + 1; j < Edges.Count; j++)
                    {
                        if (Crosses(solved, Edges[i], Edges[j]) && !Crosses(_original, Edges[i], Edges[j]))
                        {
                            cost += 100;
                        }
                    }
                }

                // A line that wanders off its run and back reads as a mistake.
                foreach (IReadOnlyList<int> route in _routes)
                {
                    int previous = Unpinned;
                    for (int i = 1; i < route.Count; i++)
                    {
                        if (_edgeIndex.TryGetValue(Key(route[i - 1], route[i]), out int edge))
                        {
                            cost += previous != Unpinned && headings[edge] != previous ? 2 : 0;
                            previous = headings[edge];
                        }
                    }
                }

                solution.Cost = cost;
                return solution;
            }

            private static bool Crosses(MapPoint[] points, (int A, int B) first, (int A, int B) second)
            {
                if (first.A == second.A || first.A == second.B || first.B == second.A || first.B == second.B)
                {
                    return false;
                }

                MapPoint a = points[first.A];
                MapPoint b = points[first.B];
                MapPoint c = points[second.A];
                MapPoint d = points[second.B];
                return Side(a, b, c) * Side(a, b, d) < 0 && Side(c, d, a) * Side(c, d, b) < 0;
            }

            private static double Side(MapPoint a, MapPoint b, MapPoint p)
            {
                double side = ((b.X - a.X) * (p.Y - a.Y)) - ((b.Y - a.Y) * (p.X - a.X));
                return Math.Abs(side) < 1e-3 ? 0 : side;
            }

            private List<(int A, int B)> Crowded(MapPoint[] points, double spacing)
            {
                List<(int A, int B)> pairs = new List<(int A, int B)>();
                for (int i = 0; i < points.Length; i++)
                {
                    for (int j = i + 1; j < points.Length; j++)
                    {
                        if (Length(points[i], points[j]) < spacing * 0.999 && Length(_original[i], _original[j]) > 1e-4)
                        {
                            pairs.Add((i, j));
                        }
                    }
                }

                return pairs;
            }

            private double HeadingError(int edge, int axis)
            {
                (int a, int b) = Edges[edge];
                double degrees = Math.Atan2(_original[b].Y - _original[a].Y, _original[b].X - _original[a].X) * 180 / Math.PI;
                double difference = Math.Abs((((degrees - (axis * 45)) % 180) + 180) % 180);
                return Math.Min(difference, 180 - difference);
            }

            /// <summary>Lower triangle of the normal matrix for "stay put" and the headings.</summary>
            private double[][] BuildHeadingRows(int[] headings)
            {
                double[][] normal = new double[_original.Length * 2][];
                for (int i = 0; i < normal.Length; i++)
                {
                    normal[i] = new double[i + 1];
                    normal[i][i] = 1;
                }

                for (int edge = 0; edge < Edges.Count; edge++)
                {
                    if (headings[edge] != Unpinned)
                    {
                        AddDifference(normal, Edges[edge], -AxisY[headings[edge]], AxisX[headings[edge]], HeadingWeight);
                    }
                }

                return normal;
            }

            /// <summary>
            /// Adds the row "component of B - A along (x, y)". Every row in the
            /// problem has this shape, so the normal matrix is summed directly.
            /// </summary>
            private static void AddDifference(double[][] normal, (int A, int B) pair, double x, double y, double weight)
            {
                int[] columns = { 2 * pair.A, (2 * pair.A) + 1, 2 * pair.B, (2 * pair.B) + 1 };
                double[] values = { -x * weight, -y * weight, x * weight, y * weight };
                for (int row = 0; row < 4; row++)
                {
                    for (int column = 0; column < 4; column++)
                    {
                        if (columns[column] <= columns[row])
                        {
                            normal[columns[row]][columns[column]] += values[row] * values[column];
                        }
                    }
                }
            }

            private MapPoint[] SolveRows(double[][] headingRows, IEnumerable<(int A, int B)> requests)
            {
                double[][] normal = headingRows.Select(row => (double[])row.Clone()).ToArray();
                double[] right = new double[normal.Length];
                for (int i = 0; i < _original.Length; i++)
                {
                    right[2 * i] = _original[i].X;
                    right[(2 * i) + 1] = _original[i].Y;
                }

                foreach ((int a, int b) in requests)
                {
                    // Apart in the direction they were apart to begin with, so that
                    // east stays east. The solved positions cannot say: a collapsed
                    // pair has no direction left.
                    double length = Length(_original[a], _original[b]);
                    double x = (_original[b].X - _original[a].X) / length;
                    double y = (_original[b].Y - _original[a].Y) / length;
                    AddDifference(normal, (a, b), x, y, SpacingWeight);
                    double pull = _spacing * SpacingWeight * SpacingWeight;
                    right[2 * a] -= x * pull;
                    right[(2 * a) + 1] -= y * pull;
                    right[2 * b] += x * pull;
                    right[(2 * b) + 1] += y * pull;
                }

                SolveCholesky(normal, right);
                MapPoint[] result = new MapPoint[_original.Length];
                for (int i = 0; i < result.Length; i++)
                {
                    double x = right[2 * i];
                    double y = right[(2 * i) + 1];
                    bool usable = !double.IsNaN(x + y) && !double.IsInfinity(x + y);
                    result[i] = usable ? new MapPoint(x, y) : _original[i];
                }

                return result;
            }

            /// <summary>In place. "Stay put" keeps the diagonal at 1 or more, so it is always positive definite.</summary>
            private static void SolveCholesky(double[][] matrix, double[] right)
            {
                int size = right.Length;
                for (int i = 0; i < size; i++)
                {
                    double[] row = matrix[i];
                    for (int j = 0; j <= i; j++)
                    {
                        double[] other = matrix[j];
                        double sum = row[j];
                        for (int k = 0; k < j; k++)
                        {
                            sum -= row[k] * other[k];
                        }

                        row[j] = i == j ? Math.Sqrt(Math.Max(sum, 1e-12)) : sum / other[j];
                    }
                }

                for (int i = 0; i < size; i++)
                {
                    double sum = right[i];
                    for (int k = 0; k < i; k++)
                    {
                        sum -= matrix[i][k] * right[k];
                    }

                    right[i] = sum / matrix[i][i];
                }

                for (int i = size - 1; i >= 0; i--)
                {
                    double value = right[i] / matrix[i][i];
                    right[i] = value;
                    for (int k = 0; k < i; k++)
                    {
                        right[k] -= matrix[i][k] * value;
                    }
                }
            }

            private static long Key(int a, int b)
            {
                return a <= b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
            }

            private static double Length(MapPoint a, MapPoint b)
            {
                return Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)));
            }
        }
    }
}
