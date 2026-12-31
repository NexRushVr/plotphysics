using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NexRush.PlotPhysics
{
    internal static class ButtMeasure
    {
        const double Step = .004; // metres on a 1.70 m body
        public sealed class Side
        {
            public double depth, volume;
            public bool rough;
            public float? skinShare;
            public Vector3 baseline;
        }

        public sealed class Reading
        {
            public Side left, right;
            public GhostPlace place;
            public bool sidesSwapped;
            public float VolumeMl => (float)((left.volume + right.volume) / 2);
            public bool Rough => left.rough || right.rough;
            public float DepthMm => (float)((left.depth + right.depth) * 500);
        }

        public static Reading Run(Skeleton hips)
        {
            var reading = TryRun(hips);
            if (reading?.left == null || reading.right == null) throw new Problem("butt_measure_skin");
            return reading;
        }

        public static Reading TryRun(Skeleton hips)
        {
            var reader = new BodyReader(hips, true);
            if (!reader.Read()) return null;
            var b = reader.body;
            // Estimate Size and skin share on the same inner mesh. Rank by
            // bones that actually carry vertices, not the renderer's bone slots.
            int picked = Enumerable.Range(0, reader.names.Length)
                .Where(i => !ClothingName(reader.names[i]) &&
                    Enumerable.Range(0, b.left.Length).Any(v => reader.part[v] == i && (b.left[v] > .08f || b.right[v] > .08f)))
                .OrderByDescending(i => BodyName(reader.names[i]))
                .ThenByDescending(i => reader.weightedBones[i])
                .DefaultIfEmpty(-1).First();
            if (picked < 0) return null;
            var points = Enumerable.Range(0, reader.part.Length).Where(i => reader.part[i] == picked).ToArray();
            var triangles = Enumerable.Range(0, b.t.Length / 3).Where(t => reader.part[b.t[3 * t]] == picked)
                .SelectMany(t => new[] { b.t[3 * t], b.t[3 * t + 1], b.t[3 * t + 2] }).ToArray();
            var result = Measure(b.still ?? b.p, b.p, triangles, points, b.left, b.right);
            if (result != null)
            {
                result.place = reader.place;
                result.sidesSwapped = reader.HipSidesSwapped;
            }
            return result;
        }

        static bool BodyName(string name) => System.Text.RegularExpressions.Regex.IsMatch(name, @"(?:^|[^a-z])(body|skin|torso)(?:$|[^a-z])", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        static bool ClothingName(string name) => System.Text.RegularExpressions.Regex.IsMatch(name, @"(?:^|[^a-z])(jeans|skirt|dress|pants|shorts|leggings|clothes|clothing|outfit|bodysuit|tights)(?:$|[^a-z])", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        internal static Reading Read(double[] neutral, double[] shaped, int[] triangles, int[] points, float[] left, float[] right)
        {
            var reading = Measure(neutral, shaped, triangles, points, left, right);
            if (reading?.left == null || reading.right == null) throw new Problem("butt_measure_skin");
            return reading;
        }

        static Reading Measure(double[] neutral, double[] shaped, int[] triangles, int[] points, float[] left, float[] right)
        {
            var a = One(neutral, shaped, triangles, points, left, right, 1);
            var b = One(neutral, shaped, triangles, points, right, left, -1);
            if (a == null && b == null) return null;
            return new Reading { left = a, right = b };
        }

        static Side One(double[] rest, double[] shape, int[] tri, int[] points, float[] weight, float[] other, int side)
        {
            double P(int i, int c) => rest[3 * i + c];
            var seed = points.Where(i => weight[i] > .08 && side * P(i, 0) > 0).ToArray();
            if (seed.Length < 8) return null;
            double back = Quantile(seed.Select(i => P(i, 2)), .15);
            var core = seed.Where(i => P(i, 2) >= back).ToArray();
            double top = Quantile(core.Select(i => P(i, 1)), .98), bottom = Quantile(core.Select(i => P(i, 1)), .02);
            double inside = Math.Max(0, core.Min(i => side * P(i, 0)) - .02);
            double outside = core.Max(i => side * P(i, 0)) + .02;
            if (top - bottom < .025 || outside > .8) return null;
            var surround = points.Where(i => side * P(i, 0) >= 0 && side * P(i, 0) <= outside + .035
                && P(i, 1) > bottom - .045 && P(i, 1) < top + .045
                && P(i, 2) >= back - .035 && weight[i] + other[i] < .08).ToArray();
            if (surround.Length < 8) return null;
            int cols = (int)Math.Ceiling((outside - inside) / Step), rows = (int)Math.Ceiling((top - bottom) / Step);
            if (cols < 1 || rows < 1 || cols * rows > 20000) return null;
            var baseZ = new double[rows];
            var uncertainty = new double[rows];
            for (int row = 0; row < rows; row++)
            {
                double y = bottom + (row + .5) * Step;
                var near = surround.Where(i => Math.Abs(P(i, 1) - y) < .025).Select(i => P(i, 2)).OrderBy(v => v).ToArray();
                if (near.Length < 4) near = surround.OrderBy(i => Math.Abs(P(i, 1) - y)).Take(12).Select(i => P(i, 2)).OrderBy(v => v).ToArray();
                baseZ[row] = near[(int)((near.Length - 1) * .70)];
                uncertainty[row] = Math.Max(.005, (near[(int)((near.Length - 1) * .85)] - near[(int)((near.Length - 1) * .35)]) * .55);
            }

            // Raster the outer surface once per column, from a fixed neutral support mask.
            // The slider change is the signed sweep relative to the same pelvis estimate.
            double[] Raster(double[] v)
            {
                var grid = Enumerable.Repeat(double.NegativeInfinity, rows * cols).ToArray();
                for (int j = 0; j < tri.Length; j += 3)
                {
                    int a = tri[j], b = tri[j + 1], c = tri[j + 2];
                    if (Math.Max(weight[a], Math.Max(weight[b], weight[c])) <= .08 || (P(a, 2) + P(b, 2) + P(c, 2)) / 3 < back - .025) continue;
                    double x0 = side * v[3 * a], x1 = side * v[3 * b], x2 = side * v[3 * c];
                    double y0 = v[3 * a + 1], y1 = v[3 * b + 1], y2 = v[3 * c + 1];
                    double det = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0);
                    if (Math.Abs(det) < 1e-12) continue;
                    int xa = Math.Max(0, (int)Math.Ceiling((Math.Min(x0, Math.Min(x1, x2)) - inside) / Step - .5));
                    int xb = Math.Min(cols - 1, (int)Math.Floor((Math.Max(x0, Math.Max(x1, x2)) - inside) / Step - .5));
                    int ya = Math.Max(0, (int)Math.Ceiling((Math.Min(y0, Math.Min(y1, y2)) - bottom) / Step - .5));
                    int yb = Math.Min(rows - 1, (int)Math.Floor((Math.Max(y0, Math.Max(y1, y2)) - bottom) / Step - .5));
                    for (int y = ya; y <= yb; y++) for (int x = xa; x <= xb; x++)
                    {
                        double dx = inside + (x + .5) * Step - x0, dy = bottom + (y + .5) * Step - y0;
                        double u = (dx * (y2 - y0) - dy * (x2 - x0)) / det, q = ((x1 - x0) * dy - (y1 - y0) * dx) / det;
                        if (u < 0 || q < 0 || u + q > 1 || (1 - u - q) * weight[a] + u * weight[b] + q * weight[c] < .08) continue;
                        double z = (1 - u - q) * v[3 * a + 2] + u * v[3 * b + 2] + q * v[3 * c + 2];
                        int cell = y * cols + x;
                        grid[cell] = Math.Max(grid[cell], z);
                    }
                }
                return grid;
            }

            var moved = Raster(shape);
            var depths = moved.Select((z, cell) => z - baseZ[cell / cols]).Where(z => z > 0).ToArray();
            if (depths.Length < 20) return null;
            double depth = Quantile(depths, .95);
            if (depth > .22) return null;
            double volume = 0, low = 0, high = 0;
            Vector3 baseline = Vector3.zero;
            double nearest = double.PositiveInfinity;
            for (int cell = 0; cell < moved.Length; cell++)
            {
                int y = cell / cols;
                double z = moved[cell] - baseZ[y];
                double error = Math.Abs(z - depth);
                if (z > 0 && error < nearest)
                {
                    nearest = error;
                    baseline = new Vector3((float)(side * (inside + (cell % cols + .5) * Step)),
                        (float)(bottom + (y + .5) * Step), (float)baseZ[y]);
                }
                volume += Math.Max(0, z);
                low += Math.Max(0, z - uncertainty[y]);
                high += Math.Max(0, z + uncertainty[y]);
            }
            return new Side { depth = depth, baseline = baseline, volume = volume * Step * Step * 1e6, skinShare = SkinShare(shape, points, weight, side),
                rough = volume * Step * Step * 1e6 < 1 || low < .20 * volume || high > 3 * volume };
        }

        internal static float? SkinShare(double[] shape, int[] points, float[] weight, int side)
        {
            var rear = points.Where(i => side * shape[3 * i] > 0 && weight[i] > .08f);
            int tip = rear.OrderByDescending(i => shape[3 * i + 2]).DefaultIfEmpty(-1).First();
            if (tip < 0) return null;
            const double radiusSquared = .03 * .03;
            var near = points.Where(i =>
            {
                double x = shape[3 * i] - shape[3 * tip], y = shape[3 * i + 1] - shape[3 * tip + 1],
                    z = shape[3 * i + 2] - shape[3 * tip + 2];
                return side * shape[3 * i] > 0 && x * x + y * y + z * z <= radiusSquared;
            }).ToArray();
            return near.Length >= 3 ? near.Average(i => weight[i]) : (float?)null;
        }

        static double Quantile(IEnumerable<double> values, double at)
        {
            var sorted = values.OrderBy(v => v).ToArray();
            return sorted[(int)((sorted.Length - 1) * at)];
        }
    }
}
