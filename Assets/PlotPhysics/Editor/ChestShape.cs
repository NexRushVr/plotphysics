using System;
using System.Collections.Generic;

namespace NexRush.PlotPhysics
{
    /// <summary>
    /// The shapes behind measuring and the ghost: NatuPy's 19 rest points for nine sizes, the torso they sit on, and one common chest wall.
    /// Plain numbers, no Unity types, so it can be tested outside Unity.
    /// Axes: x = the body's left, y = up from the tip's height, z = forward. Metres on a body 1.70 m tall.
    /// </summary>
    internal static class ChestShape
    {
        /// <summary>The nine tested sizes, mL per side.</summary>
        public static readonly double[] Sizes = { 100, 200, 300, 400, 534.21, 635.07, 743.54, 859.93, 984.55 };
        public const int Points = 19, Tip = 14;                                      // rows from top to bottom, inner to outer: T1-2, U1-5, M1-5, N1-5, B2-3. N3 is the tip

        // Rest points of NatuPy (standing, no bra), millimetres, x y z per point. https://github.com/mino-minomushi/NatuPy
        // MIT License, Copyright (c) 2026 るー (@ru__ru__ru__ru). See NOTICE.txt.
        static readonly double[][] Rest =
        {
            new double[] { 45.8, 64.6, 80.2, 67, 62.7, 77.1, 40.3, 54.3, 85, 64.4, 53.1, 80.8, 91.1, 48.2, 74.6, 111.7, 44.8, 64, 128.1, 46.7, 47.7, 43.1, 18.2, 93.1, 65, 19.4, 89.3, 93.2, 19.4, 79.1, 119.4, 20.1, 58.6, 133.3, 17.9, 33.9, 43.3, -1.2, 96.2, 68, -1.3, 92.2, 94.2, -1.4, 81.8, 119.2, -1.7, 59.3, 130.6, -2.1, 34.9, 71.3, -31.5, 95, 94.6, -26.2, 83.4 },
            new double[] { 38.6, 72.9, 77.3, 62.7, 71.5, 75.7, 32.4, 61.4, 83.2, 60, 60.9, 81, 91.1, 56.3, 76, 115, 52.2, 63.8, 132.6, 53.4, 43.7, 35.5, 21.3, 96.2, 61.1, 23.5, 96.2, 95.4, 24, 86.9, 125.3, 24.1, 60.2, 136, 19.7, 27.5, 35.6, -0.9, 100.6, 64.6, -0.9, 102.5, 97.5, -0.9, 93.6, 126.4, -1.4, 63.1, 133.8, -2.1, 29.6, 68.1, -36.5, 101, 96.7, -31, 92 },
            new double[] { 33.8, 78.2, 75, 59.8, 77.2, 74.5, 27.3, 65.6, 81, 57, 66.1, 81, 91.1, 61.9, 77.1, 117.2, 57.3, 63.8, 135.5, 57.9, 41, 30.3, 23.5, 98.2, 58.1, 26.5, 101.3, 96.8, 27.4, 92.8, 129.4, 26.9, 61.6, 137.5, 20.8, 23.5, 30.2, -0.8, 103.5, 62, -0.6, 110.1, 99.8, -0.6, 102.6, 131.6, -1.2, 66.3, 135.4, -2.2, 26.1, 65.9, -40, 105.2, 98.3, -34.5, 98.2 },
            new double[] { 30, 82.3, 73.3, 57.6, 81.6, 73.5, 23.5, 68.9, 79.4, 54.6, 70.1, 80.9, 91.1, 66.3, 77.9, 118.9, 61.2, 63.7, 137.7, 61.3, 38.8, 26.3, 25, 99.5, 55.7, 28.9, 105.4, 98.1, 30.2, 97.6, 132.8, 29.2, 62.8, 138.8, 21.6, 20.5, 26.2, -0.7, 105.3, 59.8, -0.3, 116.3, 101.8, -0.2, 109.9, 135.9, -1, 68.9, 136.7, -2.2, 23.6, 64, -42.8, 108.5, 99.6, -37.3, 103.3 },
            new double[] { 25.9, 86.7, 71.3, 55.1, 86.3, 72.3, 19.3, 72.3, 77.5, 52.1, 74.3, 80.6, 91, 71.1, 78.8, 120.8, 65.6, 63.6, 139.9, 65, 36.4, 22.2, 26.6, 100, 53.1, 31.5, 109.9, 99.5, 33.3, 103.1, 136.6, 31.8, 64.2, 139.2, 22.2, 17, 22.1, -0.7, 106.4, 57.5, -0.2, 123.3, 104, -0, 118.4, 140.9, -0.9, 71.9, 138.1, -2.2, 21, 62.1, -45.9, 111.9, 101.1, -40.9, 109 },
            new double[] { 25.9, 86.7, 71.3, 55.1, 86.7, 72.7, 19.3, 72.3, 77.5, 52, 75, 81.6, 91.4, 72.2, 80.5, 121.5, 66.5, 64.9, 140.1, 65.1, 36.5, 21.8, 26.9, 101.4, 52.7, 32.7, 114.3, 100.9, 34.9, 108.8, 138.9, 33, 67.3, 139.3, 22.2, 17.1, 21.5, -0.7, 108.5, 57.2, 0, 129.8, 106.3, 0.3, 126.8, 144.5, -0.6, 76.8, 138.6, -2.2, 21.4, 62.1, -46.8, 114.7, 102.6, -42.3, 114.8 },
            new double[] { 25.9, 86.7, 71.3, 55, 87, 73.1, 19.3, 72.3, 77.5, 51.9, 75.6, 82.6, 91.8, 73.4, 82.2, 122.2, 67.4, 66.1, 140.2, 65.2, 36.7, 21.3, 27.3, 102.9, 52.4, 33.8, 118.6, 102.4, 36.5, 114.4, 141.3, 34.1, 70.5, 139.5, 22.3, 17.2, 21, -0.6, 110.5, 57, 0.3, 136.4, 108.5, 0.6, 135.3, 148.1, -0.4, 81.6, 139.1, -2.1, 21.8, 62, -47.6, 117.5, 104.2, -43.8, 120.6 },
            new double[] { 25.9, 86.7, 71.3, 55, 87.4, 73.6, 19.3, 72.3, 77.5, 51.8, 76.3, 83.6, 92.2, 74.6, 84, 123, 68.3, 67.4, 140.4, 65.3, 36.8, 20.9, 27.6, 104.3, 52, 35, 123, 103.9, 38.1, 120.1, 143.6, 35.3, 73.6, 139.6, 22.3, 17.3, 20.4, -0.5, 112.6, 56.7, 0.6, 142.9, 110.8, 0.9, 143.8, 151.6, -0.2, 86.5, 139.6, -2.1, 22.2, 62, -48.4, 120.5, 105.7, -45.2, 126.4 },
            new double[] { 25.9, 86.7, 71.3, 55.1, 87.7, 74, 19.3, 72.2, 77.5, 51.8, 76.9, 84.6, 92.7, 75.8, 85.7, 123.7, 69.2, 68.6, 140.5, 65.4, 36.9, 20.5, 27.9, 105.8, 51.7, 36.1, 127.3, 105.4, 39.8, 125.7, 146, 36.4, 76.7, 139.7, 22.4, 17.4, 19.9, -0.4, 114.7, 56.6, 0.8, 149.4, 113.1, 1.2, 152.2, 155.3, -0.1, 91.4, 140.1, -2.1, 22.6, 62, -49.2, 123.4, 107.2, -46.7, 132.2 },
        };

        // The chest wall without a breast: distance from the body's axis in millimetres. Columns: angle from straight ahead to the left, 0 to 1.8 rad in steps
        // of 0.1. Rows: height from 140 mm below to 180 mm above the tip in steps of 20. Made from our own dress form (100 mL) with the breast smoothed away.
        const int WallA = 19, WallY = 17;
        static readonly double[] WallMm =
        {
            86.9, 87.2, 88.2, 89.7, 91.7, 94.3, 97.3, 100.8, 104.6, 108.6, 112.5, 116.2, 119.2, 121.5, 122.8, 123.2, 123.3, 123.1, 122.3,
            86.4, 86.8, 87.7, 89.3, 91.4, 94, 97.2, 100.8, 104.8, 109, 113.3, 117.3, 120.8, 123.3, 124.9, 125.4, 125.4, 125.2, 124.3,
            86, 86.3, 87.2, 88.6, 90.6, 93.3, 96.6, 100.5, 105, 110.1, 114.9, 119.5, 123.5, 126.6, 128.6, 129.2, 129.3, 129, 127.9,
            87.7, 88.2, 89.3, 91, 93.3, 96.3, 99.7, 103.5, 107.8, 112.6, 117.4, 122.1, 126.2, 129.4, 131.6, 132.8, 133.1, 132.7, 131.5,
            90.8, 91.3, 92.3, 93.9, 96, 98.7, 101.9, 105.6, 109.8, 114.3, 118.8, 123.3, 127.4, 130.8, 133.2, 134.7, 135.4, 135.2, 134,
            93.5, 93.9, 94.6, 95.9, 97.8, 100.2, 103.2, 106.7, 110.7, 114.9, 119.3, 123.7, 127.8, 131.4, 134.1, 136, 136.9, 136.9, 135.9,
            94.6, 95, 95.6, 96.7, 98.5, 100.8, 103.6, 107, 110.8, 115, 119.4, 123.8, 128, 131.8, 134.9, 137.1, 138.3, 138.5, 137.7,
            94.2, 94.6, 95.3, 96.6, 98.2, 100.4, 103.2, 106.5, 110.3, 114.6, 119.2, 123.9, 128.4, 132.5, 135.8, 138.3, 139.8, 140.2, 139.6,
            92.9, 93.2, 94, 95.1, 96.8, 99.1, 102, 105.4, 109.5, 114, 118.9, 124, 128.9, 133.4, 137.1, 139.9, 141.6, 142.1, 141.6,
            90.5, 90.8, 91.5, 92.6, 94.4, 96.8, 99.8, 103.6, 108, 113, 118.4, 124.1, 129.6, 134.6, 138.8, 141.8, 143.6, 144.2, 143.5,
            86.3, 86.6, 87.4, 88.7, 90.6, 93.2, 96.6, 100.8, 105.7, 111.4, 117.6, 124.2, 130.6, 136.4, 141.1, 144.5, 146.3, 146.7, 145.6,
            81.1, 81.4, 82.3, 83.8, 85.9, 88.8, 92.5, 97.1, 102.7, 109.2, 116.4, 124.2, 131.8, 138.7, 144.3, 147.9, 149.5, 149.5, 148,
            76.3, 76.6, 77.5, 78.9, 81, 84, 87.8, 92.8, 98.9, 106.3, 114.6, 123.7, 132.6, 141.1, 147.9, 151.8, 152.9, 152.7, 150.7,
            72.2, 72.5, 73.3, 74.8, 76.8, 79.9, 83.8, 88.9, 95.2, 103, 112.1, 122.2, 132.9, 143.3, 151.2, 155.7, 156.4, 155.7, 153.4,
            68, 68.3, 69.3, 70.9, 73.2, 76.2, 80.2, 85.1, 91.3, 98.8, 107.8, 118.2, 129.7, 141, 150.2, 155, 155.9, 155, 152.5,
            61.9, 62.2, 63.1, 64.5, 66.6, 69.4, 73, 77.5, 83.1, 89.9, 98.2, 107.7, 118.2, 128.4, 136.8, 141.2, 142, 141.3, 139.1,
            55.6, 55.8, 56.6, 57.8, 59.6, 62, 65, 68.8, 73.4, 78.9, 85.3, 92.4, 99.9, 106.8, 112.1, 114.8, 115.2, 114.8, 113.6,
        };

        /// <summary>Half the width of the reference torso 115 mm below the tip.</summary>
        public const double Trunk = 0.1282;
        /// <summary>The axis of the reference torso lies this far in front of the back, at the height of the tip.</summary>
        public const double Back = 0.092;

        public static double WallRadius(double angle, double y)
        {
            double a = Clamp(Math.Abs(angle) / 0.1, 0, WallA - 1.001), h = Clamp((y + 0.14) / 0.02, 0, WallY - 1.001); int i = (int)a, j = (int)h; a -= i; h -= j; int k = j * WallA + i;
            return ((WallMm[k] * (1 - a) + WallMm[k + 1] * a) * (1 - h) + (WallMm[k + WallA] * (1 - a) + WallMm[k + WallA + 1] * a) * h) / 1000;
        }
        /// <summary>The wall straight behind a point seen from the front. 0 (the middle of the body) beside the body.</summary>
        public static double WallDepth(double x, double y)
        {
            // the angle whose wall point lies at this x: a short bisection, the outline is round so there is only one in front
            double lo = 0, hi = Math.PI / 2; x = Math.Abs(x); if (WallRadius(hi, y) <= x) return 0;
            for (int n = 0; n < 24; n++) { double m = (lo + hi) / 2; if (WallRadius(m, y) * Math.Sin(m) < x) lo = m; else hi = m; }
            return WallRadius(lo, y) * Math.Cos(lo);
        }

        /// <summary>The 19 points at any size, left side, metres. A straight line over log(size) between the two nearest sizes, like the presets. Outside the tested sizes the nearest one.</summary>
        public static double[] RestPoints(double ml)
        {
            int i; double t; Between(ml, out i, out t); var r = new double[3 * Points];
            for (int k = 0; k < r.Length; k++) r[k] = (Rest[i][k] + (Rest[i + 1][k] - Rest[i][k]) * t) / 1000; return r;
        }
        static void Between(double ml, out int i, out double t)
        {
            ml = Clamp(ml, Sizes[0], Sizes[Sizes.Length - 1]); i = 0; while (i < Sizes.Length - 2 && ml > Sizes[i + 1]) i++;
            t = Math.Log(ml / Sizes[i]) / Math.Log(Sizes[i + 1] / Sizes[i]);
        }

        /// <summary>The tested size closest to this one, as a ratio.</summary>
        public static int NearestSize(double ml)
        {
            int b = 0; for (int i = 1; i < Sizes.Length; i++) if (Math.Abs(Math.Log(ml / Sizes[i])) < Math.Abs(Math.Log(ml / Sizes[b]))) b = i; return b;
        }
        // ---- the surface through the 19 points

        // The torso under it, our own dress form: height, half width, depth in front and behind, metres.
        static readonly double[][] Profile =
        {
            new[] { -.36, .163, .1, .118 }, new[] { -.28, .167, .103, .124 }, new[] { -.16, .124, .088, .09 }, new[] { -.06, .137, .086, .092 }, new[] { .02, .146, .083, .1 }, new[] { .09, .151, .077, .1 },
            new[] { .14, .156, .068, .095 }, new[] { .172, .128, .058, .082 }, new[] { .2, .078, .05, .062 }, new[] { .215, .058, .048, .054 }, new[] { .25, .055, .047, .052 }
        };
        static double Prof(double y, int k)
        {
            int n = Profile.Length, i = 0; while (i < n - 2 && y > Profile[i + 1][0]) i++;
            double[] a = Profile[i], b = Profile[i + 1], p = Profile[Math.Max(0, i - 1)], q = Profile[Math.Min(n - 1, i + 2)]; double h = b[0] - a[0], t = Clamp((y - a[0]) / h, 0, 1), m0 = (b[k] - p[k]) / (b[0] - p[0]) * h, m1 = (q[k] - a[k]) / (q[0] - a[0]) * h, t2 = t * t, t3 = t2 * t;
            return (2 * t3 - 3 * t2 + 1) * a[k] + (t3 - 2 * t2 + t) * m0 + (3 * t2 - 2 * t3) * b[k] + (t3 - t2) * m1;
        }
        static double Torso(double angle, double y)
        {
            const double n = 2.25; double c = Math.Cos(angle); return Math.Pow(Math.Pow(Math.Abs(Math.Sin(angle)) / Prof(y, 1), n) + Math.Pow(Math.Abs(c) / Prof(y, c > 0 ? 2 : 3), n), -1 / n);
        }
        static double Smooth(double a, double b, double x) { x = Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }

        /// <summary>A smooth skin over the torso that passes through the 19 points of one size on both sides and runs out into the torso around them.</summary>
        internal class Breast
        {
            const double R = 0.11, W = 0.036; readonly List<double[]> at = new List<double[]>(); readonly double[] c;
            public Breast(double ml)
            {
                var p = RestPoints(ml); foreach (int side in new[] { 1, -1 }) for (int i = 0; i < Points; i++) { double x = p[3 * i], y = p[3 * i + 1], z = p[3 * i + 2], a = Math.Atan2(x, z); at.Add(new[] { side * a * R, y, Math.Sqrt(x * x + z * z) - Torso(a, y) }); }
                for (int i = -6; i <= 6; i++) { at.Add(new[] { i * 0.04, 0.135, 0 }); at.Add(new[] { i * 0.04, -0.092, 0 }); }
                foreach (int side in new[] { -1, 1 }) for (int i = 0; i < 5; i++) at.Add(new[] { side * 0.235, -0.05 + 0.04 * i, 0 });
                int n = at.Count; var m = new double[n, n + 1]; for (int i = 0; i < n; i++) { for (int j = 0; j < n; j++) m[i, j] = Kernel(at[i][0], at[i][1], at[j]) + (i == j ? 8e-3 : 0); m[i, n] = at[i][2]; } c = Solve(m, n);
            }
            static double Kernel(double s, double y, double[] q) { return Math.Exp(-((s - q[0]) * (s - q[0]) + (y - q[1]) * (y - q[1])) / (2 * W * W)); }
            static double[] Solve(double[,] m, int n)
            {
                for (int k = 0; k < n; k++)
                {
                    int p = k; for (int i = k + 1; i < n; i++) if (Math.Abs(m[i, k]) > Math.Abs(m[p, k])) p = i; if (p != k) for (int j = k; j <= n; j++) { double v = m[k, j]; m[k, j] = m[p, j]; m[p, j] = v; }
                    for (int i = k + 1; i < n; i++) { double f = m[i, k] / m[k, k]; if (f != 0) for (int j = k; j <= n; j++) m[i, j] -= f * m[k, j]; }
                }
                var x = new double[n]; for (int i = n - 1; i >= 0; i--) { double v = m[i, n]; for (int j = i + 1; j < n; j++) v -= m[i, j] * x[j]; x[i] = v / m[i, i]; } return x;
            }
            /// <summary>Distance from the body's axis.</summary>
            public double Radius(double angle, double y)
            {
                double s = angle * R, r = Torso(angle, y); if (y <= -0.12 || y >= 0.16 || Math.Abs(s) >= 0.27) return r; double e = 0; for (int i = 0; i < c.Length; i++) e += c[i] * Kernel(s, y, at[i]);
                return r + e * Smooth(-0.12, -0.088, y) * (1 - Smooth(0.115, 0.16, y)) * (1 - Smooth(0.225, 0.27, Math.Abs(s)));
            }
        }
        public static double Clamp(double v, double lo, double hi) { return v < lo ? lo : v > hi ? hi : v; }
    }
}
