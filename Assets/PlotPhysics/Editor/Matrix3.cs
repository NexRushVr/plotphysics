using System;
using UnityEngine;

namespace NexRush.PlotPhysics
{
    /// <summary>A small 3x3 matrix with the one thing the rig needs: splitting any matrix into rotation, scale, rotation.</summary>
    internal struct Matrix3
    {
        public double[,] m;
        public static Matrix3 Zero { get { return new Matrix3 { m = new double[3, 3] }; } }
        public static Matrix3 One { get { var r = Zero; r.m[0, 0] = r.m[1, 1] = r.m[2, 2] = 1; return r; } }
        public static Matrix3 FromColumns(Vector3 a, Vector3 b, Vector3 c) { var r = Zero; for (int i = 0; i < 3; i++) { r.m[i, 0] = a[i]; r.m[i, 1] = b[i]; r.m[i, 2] = c[i]; } return r; }
        public static Matrix3 FromRows(float[] a) { var r = Zero; for (int i = 0; i < 9; i++) r.m[i / 3, i % 3] = a[i]; return r; }
        /// <summary>Preset axes (x = left) to Unity axes (x = right), or the mirror image for the other side: both flip x on input and output.</summary>
        public Matrix3 FlipX() { var r = Zero; for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) r.m[i, j] = m[i, j] * ((i == 0) != (j == 0) ? -1 : 1); return r; }
        public static Matrix3 operator *(Matrix3 a, double k) { var r = Zero; for (int i = 0; i < 9; i++) r.m[i / 3, i % 3] = a.m[i / 3, i % 3] * k; return r; }
        public static Matrix3 operator *(Matrix3 a, Matrix3 b) { var r = Zero; for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) for (int k = 0; k < 3; k++) r.m[i, j] += a.m[i, k] * b.m[k, j]; return r; }
        public static Matrix3 operator -(Matrix3 a, Matrix3 b) { var r = Zero; for (int i = 0; i < 9; i++) r.m[i / 3, i % 3] = a.m[i / 3, i % 3] - b.m[i / 3, i % 3]; return r; }
        public double Size { get { double x = 0; foreach (var v in m) x += v * v; return Math.Sqrt(x); } }

        const double Least = 0.01;
        /// <summary>
        /// Two nested transforms (outer: rotation and scale, inner: rotation) such that a point p, seen from inside them, reads (this matrix) * p.
        /// A direction with little or no gain gets a scale at most 100 times larger than the others. Unity works with rounded numbers: at 600 times the chest sat up to 1 cm off its place.
        /// </summary>
        public void ToHolder(out Quaternion outer, out Vector3 scale, out Quaternion inner)
        {
            // Jacobi eigenvectors of MtM give V; then U = M V / s.  Holder = V * diag(1/s) * Ut
            var a = new double[3, 3]; var v = new double[3, 3];
            for (int i = 0; i < 3; i++) { v[i, i] = 1; for (int j = 0; j < 3; j++) for (int k = 0; k < 3; k++) a[i, j] += m[k, i] * m[k, j]; }
            for (int sweep = 0; sweep < 60; sweep++)
                for (int p = 0; p < 2; p++) for (int q = p + 1; q < 3; q++)
                    {
                        if (Math.Abs(a[p, q]) < 1e-300) continue;
                        double th = (a[q, q] - a[p, p]) / (2 * a[p, q]), t = Math.Sign(th) / (Math.Abs(th) + Math.Sqrt(th * th + 1)); if (th == 0) t = 1;
                        double c = 1 / Math.Sqrt(t * t + 1), s = t * c;
                        for (int k = 0; k < 3; k++) { double x = a[k, p], y = a[k, q]; a[k, p] = c * x - s * y; a[k, q] = s * x + c * y; }
                        for (int k = 0; k < 3; k++) { double x = a[p, k], y = a[q, k]; a[p, k] = c * x - s * y; a[q, k] = s * x + c * y; }
                        for (int k = 0; k < 3; k++) { double x = v[k, p], y = v[k, q]; v[k, p] = c * x - s * y; v[k, q] = s * x + c * y; }
                    }
            var order = new[] { 0, 1, 2 }; Array.Sort(order, (i, j) => a[j, j].CompareTo(a[i, i]));
            var sv = new double[3]; var V = new Vector3[3]; var U = new Vector3[3]; double top = Math.Sqrt(Math.Max(a[order[0], order[0]], 1e-24));
            for (int n = 0; n < 3; n++)
            {
                int j = order[n]; sv[n] = Math.Max(Math.Sqrt(Math.Max(a[j, j], 0)), 1e-4 * top); V[n] = new Vector3((float)v[0, j], (float)v[1, j], (float)v[2, j]);
                if (n < 2 && Math.Sqrt(Math.Max(a[j, j], 0)) > 1e-4 * top) { var u = new double[3]; for (int i = 0; i < 3; i++) for (int k = 0; k < 3; k++) u[i] += m[i, k] * v[k, j] / sv[n]; U[n] = new Vector3((float)u[0], (float)u[1], (float)u[2]); }
                else if (n == 1) U[1] = Vector3.Cross(U[0], Math.Abs(U[0].y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            }
            // The third pair closes two right-handed frames; a mirror image ends up in the sign of the third scale.
            U[1] = (U[1] - Vector3.Dot(U[1], U[0]) * U[0]).normalized;
            Vector3 v3 = Vector3.Cross(V[0], V[1]), u3 = Vector3.Cross(U[0], U[1]); double sign = 0;
            for (int i = 0; i < 3; i++) for (int k = 0; k < 3; k++) sign += u3[i] * m[i, k] * v3[k];
            V[2] = v3; U[2] = u3; for (int n = 1; n < 3; n++) sv[n] = Math.Max(sv[n], Least * top); scale = new Vector3((float)(1 / sv[0]), (float)(1 / sv[1]), (float)((sign < 0 ? -1 : 1) / sv[2]));
            outer = Quaternion.LookRotation(V[2], V[1]); inner = Quaternion.Inverse(Quaternion.LookRotation(U[2], U[1]));
        }
    }
}
