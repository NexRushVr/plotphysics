using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using VRC.SDK3.Dynamics.PhysBone.Components;

namespace NexRush.PlotPhysics
{
    internal partial class RigBuilder
    {
        static readonly Regex BellyBone = new Regex(
            @"^(?:tummy|belly|stomach)(?:[ ._-]*(?:jiggle|wiggle|physic|root|[0-9]+))*$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // The spring pivots at the lower abdomen in pelvis space.
        internal static PresetBone BellySpring(BellyShape shape)
        {
            float pull = shape == BellyShape.Flat ? .60f : shape == BellyShape.Round ? .44f : .52f;
            return new PresetBone { pull = pull, spring = 1, angle = 40, stretch = .5f,
                squish = .5f, limit_rotation = new float[3] };
        }

        internal static Vector3 BellyGain(BellyShape shape, float softness)
        {
            Vector3 natural, soft;
            switch (shape)
            {
                case BellyShape.Flat:
                    natural = new Vector3(1.5624f, 1.2146f, .0337f);
                    soft = new Vector3(1.8536f, 1.4677f, .0374f);
                    break;
                case BellyShape.Round:
                    natural = new Vector3(1.8489f, 1.6950f, .1488f);
                    // Round + Soft widened the waistband to 125% in the bench.
                    return natural;
                default:
                    natural = new Vector3(1.6975f, 1.4417f, .0663f);
                    soft = new Vector3(2, 1.7657f, .0747f);
                    break;
            }
            return Vector3.Lerp(natural, soft, softness - 1);
        }

        // Compare readable surfaces in the same pelvis-local window. Use its
        // largest covered surface so a tiny accessory cannot dictate compensation.
        static float BellyShare(SkinnedMeshRenderer[] renderers, Transform target, Transform torso)
        {
            float largest = 0, share = 0;
            var baked = new Mesh();
            try
            {
                foreach (var renderer in renderers)
                {
                    var bones = renderer.bones;
                    var follows = bones.Select(bone => bone && bone.IsChildOf(target)).ToArray();
                    renderer.BakeMesh(baked);
                    var vertices = baked.vertices;
                    var indices = baked.triangles;
                    var weights = renderer.sharedMesh.boneWeights;
                    if (weights.Length != vertices.Length) continue;
                    var into = torso.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
                    var local = vertices.Select(v => into.MultiplyPoint3x4(v)).ToArray();
                    var patch = new List<(Vector3 centre, float area, float share)>();
                    for (int i = 0; i < indices.Length; i += 3)
                    {
                        int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                        var middle = (local[a] + local[b] + local[c]) / 3;
                        if (Mathf.Abs(middle.x) > .060f || middle.y < .046f || middle.y > .155f || middle.z < .025f) continue;
                        var area = Vector3.Cross(local[b] - local[a], local[c] - local[a]).magnitude;
                        var skin = (Skeleton.Of(weights[a], follows) + Skeleton.Of(weights[b], follows) +
                            Skeleton.Of(weights[c], follows)) / 3;
                        if (area > 0) patch.Add((middle, area, skin));
                    }
                    var covered = patch.Sum(triangle => triangle.area);
                    if (covered <= largest) continue;
                    largest = covered;
                    var centre = patch.OrderByDescending(triangle =>
                    {
                        var p = triangle.centre;
                        var height = p.y - .096f;
                        return p.z - 2 * (p.x * p.x + height * height);
                    }).First().centre;
                    var core = patch.Where(t => (t.centre - centre).sqrMagnitude <= .030f * .030f).ToArray();
                    share = core.Sum(t => t.area * t.share) / core.Sum(t => t.area);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(baked); }
            return share;
        }

        internal string bellyResult;

        internal string BuildBelly(PlotPhysicsButt butt)
        {
            var candidate = k.chest.GetComponentsInChildren<Transform>(true).Where(t =>
                BellyBone.IsMatch(t.name) && !Skeleton.InClone(t, k.root)).ToArray();
            var roots = candidate.Where(t => !candidate.Any(other => other != t && t.IsChildOf(other))).ToArray();
            if (roots.Length != 1) return roots.Length == 0 ? "no belly bone" : "ambiguous belly branches";
            var target = roots[0];
            if (k.Driven().Any(b => b.IsChildOf(target) || target.IsChildOf(b)) || !Even(k.chest) || !Even(target.parent))
                return "unsupported belly hierarchy or scale";
            var renderers = k.root.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r =>
                r.enabled && r.sharedMesh && r.sharedMesh.isReadable && !Skeleton.InClone(r.transform, k.root)).ToArray();
            Transform axes = World(hidden, "Belly Frame", k.chest.position, body, scale);
            var share = BellyShare(renderers, target, axes);
            if (!(share >= .15f))
            {
                UnityEngine.Object.DestroyImmediate(axes.gameObject);
                return "belly surface weights below 15%";
            }
            var old = new List<VRCPhysBone>();
            foreach (var pb in k.root.GetComponentsInChildren<VRCPhysBone>(true))
            {
                var start = Skeleton.RootOf(pb);
                if (start == target || (start.IsChildOf(target) && BellyBone.IsMatch(start.name))) old.Add(pb);
                else if (target.IsChildOf(start) && !pb.ignoreTransforms.Any(skip => skip && target.IsChildOf(skip)))
                {
                    UnityEngine.Object.DestroyImmediate(axes.gameObject);
                    return "shared maker PhysBone above belly";
                }
            }
            foreach (var pb in old) UnityEngine.Object.DestroyImmediate(pb);
            var pivot = Point(axes, "Belly Spring", new Vector3(0, .096f, .107f));
            pivot.gameObject.SetActive(false);
            var tip = Point(pivot, "Belly Tip", Vector3.back * .10f);
            PhysBone(pivot, BellySpring(butt.bellyShape));
            var rest = Copy(target, "Belly Rest");
            var origin = World(axes, "Belly Base", target.position, body, scale);
            Link(origin.gameObject, origin, rest);
            Transform Read(float softness, string label)
            {
                // The current proof covers Strength through 100% and the fitted full-Dial readout.
                var gain = BellyGain(butt.bellyShape, softness) * (Mathf.Min(butt.strength, 1) * ButtRig.SkinTransfer.Correction(share));
                var matrix = Matrix3.FromRows(new[] { gain.x, 0, 0, 0, gain.y, 0, 0, 0, gain.z });
                var signal = Reader(label + " Tip", tip, matrix);
                var offset = Point(origin, label, Vector3.zero);
                var constraint = Constrain(offset.gameObject, offset);
                constraint.SolveInLocalSpace = true;
                Source(constraint, signal, 1);
                return offset;
            }
            var normal = Read(butt.softness, "Belly Normal");
            var drive = Constrain(new GameObject("Drive Belly"), target, hidden);
            if (ButtRig.HasDial(butt))
            {
                Source(drive, rest, 0);
                Source(drive, normal, 1);
                Source(drive, Read(2, "Belly Full"), 0);
                drives.Add(new Drive { constraint = drive, weights = (dial, _) =>
                    dial == 0 ? new[] { 1f, 0f, 0f } : dial == 2 ? new[] { 0f, 0f, 1f } :
                    dial == 3 ? new[] { 0f, .5f, .5f } : new[] { 0f, 1f, 0f } });
            }
            else Source(drive, normal, 1);
            pivot.gameObject.SetActive(true);
            return $"belly: {share:P0} skin share, {old.Count} maker PhysBone(s) replaced";
        }
    }
}

