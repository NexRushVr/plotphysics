using System;
using System.Collections.Generic;
using UnityEngine;

namespace NexRush.PlotPhysics
{
    // Rays are parallel to Z in the resting anchor's axes. The rest hits retain the
    // exact triangle and barycentric point, so motion is measured on the same fabric.
    internal sealed class ClothesSurface
    {
        internal struct Hit
        {
            internal int a, b, c;
            internal float u, v, depth;
            internal Vector3 At(List<Vector3> points) =>
                points[a] * (1 - u - v) + points[b] * u + points[c] * v;
        }

        struct Node
        {
            internal Rect bounds;
            internal int start, end, right;
        }

        readonly int[] triangles, order;
        readonly List<Node> tree = new List<Node>();
        internal readonly List<Vector3> points;

        internal ClothesSurface(List<Vector3> points, int[] triangles)
        {
            this.points = points;
            this.triangles = triangles;
            order = new int[triangles.Length / 3];
            for (int i = 0; i < order.Length; i++) order[i] = i * 3;
            if (order.Length != 0) Build(0, order.Length);
        }

        Vector3 Center(int index) => (points[triangles[index]] + points[triangles[index + 1]] + points[triangles[index + 2]]) / 3;

        void Build(int start, int end)
        {
            int index = tree.Count;
            tree.Add(new Node { start = start, end = end });
            if (end - start <= 12) return;
            Vector3 min = Center(order[start]), max = min;
            for (int i = start + 1; i < end; i++)
            {
                var center = Center(order[i]);
                min = Vector3.Min(min, center);
                max = Vector3.Max(max, center);
            }
            int axis = max.x - min.x > max.y - min.y ? 0 : 1;
            Array.Sort(order, start, end - start, Comparer<int>.Create((a, b) => Center(a)[axis].CompareTo(Center(b)[axis])));
            int middle = (start + end) / 2;
            Build(start, middle);
            var node = tree[index];
            node.right = tree.Count;
            tree[index] = node;
            Build(middle, end);
        }

        internal void Refit()
        {
            for (int i = tree.Count - 1; i >= 0; i--)
            {
                var node = tree[i];
                if (node.right != 0)
                {
                    var a = tree[i + 1].bounds;
                    var b = tree[node.right].bounds;
                    node.bounds = Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin),
                        Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));
                }
                else
                {
                    Vector3 min = points[triangles[order[node.start]]], max = min;
                    for (int t = node.start; t < node.end; t++)
                        for (int j = 0; j < 3; j++)
                        {
                            var p = points[triangles[order[t] + j]];
                            min = Vector3.Min(min, p);
                            max = Vector3.Max(max, p);
                        }
                    node.bounds = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                }
                tree[i] = node;
            }
        }

        internal bool Outer(float x, float y, int direction, out Hit hit)
        {
            hit = new Hit { depth = float.NegativeInfinity };
            if (tree.Count != 0) Cast(0, x, y, direction, ref hit);
            return !float.IsNegativeInfinity(hit.depth);
        }

        void Cast(int index, float x, float y, int direction, ref Hit hit)
        {
            var node = tree[index];
            var rect = node.bounds;
            if (x < rect.xMin || x > rect.xMax || y < rect.yMin || y > rect.yMax) return;
            if (node.right != 0)
            {
                Cast(index + 1, x, y, direction, ref hit);
                Cast(node.right, x, y, direction, ref hit);
                return;
            }
            for (int i = node.start; i < node.end; i++)
            {
                int t = order[i], a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                var p = points[a];
                var q = points[b] - p;
                var r = points[c] - p;
                float area = q.x * r.y - q.y * r.x;
                if (Mathf.Abs(area) < 1e-10f) continue;
                float dx = x - p.x, dy = y - p.y;
                float u = (dx * r.y - dy * r.x) / area, v = (q.x * dy - q.y * dx) / area;
                if (u < 0 || v < 0 || u + v > 1) continue;
                float depth = direction * (p.z + u * q.z + v * r.z);
                if (depth > hit.depth) hit = new Hit { a = a, b = b, c = c, u = u, v = v, depth = depth };
            }
        }
    }

    internal sealed class ClothesEvidence
    {
        struct Pair
        {
            internal ClothesSurface.Hit skin, cloth;
            internal Vector3 skinRest, clothRest;
        }

        internal struct Reading
        {
            internal float bodyMm, clothMm, share, outsideMm, motionDifferenceMm;
            internal int points, outsidePoints;
            internal bool geometryAvailable;

            // The score only bookmarks a frame for looking at it.
            internal float Difference => Mathf.Max(geometryAvailable ? outsideMm : 0, bodyMm > 0 ? motionDifferenceMm : 0);
        }

        readonly ClothesSurface skin, cloth;
        readonly int direction;
        readonly float scale;
        readonly List<Pair> pairs = new List<Pair>();
        internal int Coverage => pairs.Count;

        internal ClothesEvidence(ClothesSurface skin, ClothesSurface cloth, Rect patch, int direction, float scale)
        {
            this.skin = skin;
            this.cloth = cloth;
            this.direction = direction;
            this.scale = scale;
            const int across = 12;
            for (int y = 0; y < across; y++)
                for (int x = 0; x < across; x++)
                {
                    var p = patch.min + Vector2.Scale(patch.size, new Vector2((x + .5f) / across, (y + .5f) / across));
                    if (!skin.Outer(p.x, p.y, direction, out var s) || !cloth.Outer(p.x, p.y, direction, out var c)) continue;
                    // Sample only places where cloth covers the skin at rest. Large gaps, like a loose
                    // hem, do not give a defensible skin correspondence.
                    float gap = c.depth - s.depth;
                    if (gap < 0 || gap > .055f * scale) continue;
                    pairs.Add(new Pair { skin = s, cloth = c, skinRest = s.At(skin.points), clothRest = c.At(cloth.points) });
                }
        }

        internal Reading Read(bool measureDepth)
        {
            float skinEnergy = 0, clothEnergy = 0, along = 0, exposedDepth = 0;
            int covered = 0, outside = 0;
            foreach (var pair in pairs)
            {
                var now = pair.skin.At(skin.points);
                var bodyStep = now - pair.skinRest;
                var clothStep = pair.cloth.At(cloth.points) - pair.clothRest;
                skinEnergy += bodyStep.sqrMagnitude;
                clothEnergy += clothStep.sqrMagnitude;
                along += Vector3.Dot(bodyStep, clothStep);
                if (!measureDepth || !cloth.Outer(now.x, now.y, direction, out var front) ||
                    !skin.Outer(now.x, now.y, direction, out var skinFront)) continue;
                // Skip a tracked point that turned away or became occluded by another part of the skin.
                if (skinFront.depth - direction * now.z > .001f * scale) continue;
                covered++;
                float depth = direction * now.z - front.depth;
                float restGap = direction * (pair.clothRest.z - pair.skinRest.z);
                if (depth < Mathf.Max(.001f * scale, .15f * restGap)) continue;
                outside++;
                exposedDepth += depth;
            }

            return new Reading
            {
                points = pairs.Count,
                bodyMm = pairs.Count > 0 ? 1000 * Mathf.Sqrt(skinEnergy / pairs.Count) : 0,
                clothMm = pairs.Count > 0 ? 1000 * Mathf.Sqrt(clothEnergy / pairs.Count) : 0,
                share = skinEnergy > 0 ? along / skinEnergy : 0,
                motionDifferenceMm = pairs.Count > 0 ? 1000 * Mathf.Sqrt(Mathf.Max(0, skinEnergy + clothEnergy - 2 * along) / pairs.Count) : 0,
                outsideMm = outside >= 3 ? 1000 * exposedDepth / outside : 0,
                outsidePoints = outside,
                geometryAvailable = measureDepth && covered >= Mathf.Max(3, pairs.Count / 2)
            };
        }
    }
}
