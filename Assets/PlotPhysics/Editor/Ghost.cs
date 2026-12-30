using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NexRush.PlotPhysics
{
    /// <summary>
    /// Matching by eye: a see-through line drawing of the chosen size over the avatar in the Scene view, on both sides. Lines in front of the avatar are strong,
    /// lines inside it are faint, so the size fits when both are about equally visible. The arrow in the middle changes the size. Nothing is added to the scene.
    /// </summary>
    public static class Ghost
    {
        /// <summary>Colour of the lines.</summary>
        public static Color Line = new Color(0.25f, 0.85f, 0.95f, 1);
        /// <summary>For avatars the automatic place does not suit: moves the ghost, in centimetres on a body of 1.70 m.</summary>
        public static float UpCm, ForwardCm;
        public static bool Visible { get { return place != null; } }
        /// <summary>The size shown, mL per side at 1.70 m. Set it from a slider; the arrow in the Scene view changes it too.</summary>
        public static float SizeMl { get { return size; } set { value = Mathf.Clamp(value, Smallest, Largest); if (value == size) return; size = value; SceneView.RepaintAll(); } }
        public const float Smallest = 50, Largest = 3000;

        static GhostPlace place; static float size = ToolInfo.DefaultSize, made, madeWidth; static GhostShape shape; static Vector3[][] lines; static Action<float> changed;

        /// <summary>
        /// Shows the ghost on this avatar. onChange is called while the user drags the arrow. Returns null, or a sentence that says why it cannot be shown.
        /// Call it again after a body slider was moved or the avatar changed.
        /// </summary>
        public static string Show(PlotPhysics settings, Action<float> onChange = null)
        {
            Skeleton k; try { k = Skeleton.Read(settings); } catch (BuildError e) { Hide(); return e.Message; }
            Show(Measure.Run(k).place ?? GhostPlace.FromBones(k), settings.sizeMl, onChange); return null;
        }
        internal static void Show(GhostPlace p, float ml, Action<float> onChange)
        {
            Hide(); place = p; size = Mathf.Clamp(ml, Smallest, Largest); changed = onChange; SceneView.duringSceneGui += Draw; SceneView.RepaintAll();
        }
        public static void Hide() { SceneView.duringSceneGui -= Draw; if (place == null) return; place = null; changed = null; SceneView.RepaintAll(); }

        /// <summary>Turns the Scene view to the front (0), the avatar's left (90) or anything between, body from the hips up.</summary>
        public static void Look(float degrees)
        {
            var v = SceneView.lastActiveSceneView; if (v == null || place == null) return; var m = place.ToWorld; Vector3 up = m.MultiplyVector(Vector3.up).normalized, forward = m.MultiplyVector(Vector3.forward).normalized, left = m.MultiplyVector(Vector3.right).normalized; float a = degrees * Mathf.Deg2Rad;
            v.LookAt(m.MultiplyPoint3x4(new Vector3(0, place.tipY, place.axisZ)), Quaternion.LookRotation(-(forward * Mathf.Cos(a) + left * Mathf.Sin(a)), up), 0.45f * m.MultiplyVector(Vector3.up).magnitude, true);
        }

        /// <summary>From the ghost's own axes to the world. The wall leans, so forward depends a little on the height.</summary>
        internal static Matrix4x4 Matrix() { var lean = Matrix4x4.identity; lean.m21 = place.tilt; return place.ToWorld * Matrix4x4.Translate(new Vector3(0, place.tipY + UpCm / 100, place.axisZ + ForwardCm / 100)) * lean; }
        /// <summary>The lines in the ghost's own axes, both sides. The first ones are the outlines.</summary>
        internal static Vector3[][] Lines(out int outlines)
        {
            if (shape == null || made != size || madeWidth != place.width)
            {
                shape = new GhostShape(made = size, madeWidth = place.width); var l = shape.lines.Select((q, i) => new { q, i }).SelectMany(x => new[] { 1, -1 }.Select(s => new { x.i, p = Enumerable.Range(0, x.q.Length / 3).Select(n => new Vector3((float)x.q[3 * n] * s, (float)x.q[3 * n + 1], (float)x.q[3 * n + 2])).ToArray() })); lines = l.Select(x => x.p).ToArray();
            }
            outlines = 2 * shape.outline; return lines;
        }

        static void Draw(SceneView view)
        {
            if (place == null || !place.bone) { Hide(); return; }                    // the avatar was deleted
            int outlines; var l = Lines(out outlines); var m = Matrix(); var old = Handles.matrix; var test = Handles.zTest; var colour = Handles.color;
            if (Event.current.type == EventType.Repaint)
            {
                Handles.matrix = m;
                foreach (bool front in new[] { false, true })
                {
                    Handles.zTest = front ? UnityEngine.Rendering.CompareFunction.LessEqual : UnityEngine.Rendering.CompareFunction.Greater;
                    for (int i = 0; i < l.Length; i++) { var c = Line; c.a *= front ? (i < outlines ? 1 : 0.75f) : 0.22f; Handles.color = c; Handles.DrawAAPolyLine(i < outlines ? 3.5f : 2, l[i]); }
                }
            }
            Handles.matrix = Matrix4x4.identity; Handles.zTest = UnityEngine.Rendering.CompareFunction.Always;

            // the arrow: pull it away from the body for bigger, push it in for smaller
            Vector3 grip = m.MultiplyPoint3x4(new Vector3(0, 0, (float)shape.tip)), out1 = m.MultiplyVector(Vector3.forward); Handles.color = Line; EditorGUI.BeginChangeCheck();
            var moved = Handles.Slider(grip, out1.normalized, HandleUtility.GetHandleSize(grip) * 0.7f, Handles.ArrowHandleCap, 0);
            if (EditorGUI.EndChangeCheck()) { SizeMl = SizeAt(shape.tip + Vector3.Dot(moved - grip, out1) / out1.sqrMagnitude, place.width); if (changed != null) changed(size); }
            Handles.Label(grip + m.MultiplyVector(Vector3.up) * 0.03f, "  about " + (Mathf.Round(size / 10) * 10).ToString("0") + " mL"); Handles.matrix = old; Handles.zTest = test; Handles.color = colour;
        }

        /// <summary>The size whose tip stands this far in front of the body's axis.</summary>
        internal static float SizeAt(double tip, float width)
        {
            double lo = Math.Log(Smallest), hi = Math.Log(Largest); for (int i = 0; i < 14; i++) { double q = (lo + hi) / 2; if (new GhostShape(Math.Exp(q), width).tip < tip) lo = q; else hi = q; } return Mathf.Round((float)Math.Exp((lo + hi) / 2));
        }
    }
}
