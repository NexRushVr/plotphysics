using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NexRush.PlotPhysics
{
    /// <summary>The arithmetic of the brush, without any window: which vertices a dab reaches and how it changes them.</summary>
    internal class WeightStrokes
    {
        public enum Mode { Add, Remove, Smooth }
        readonly WeightMaker.Part p; readonly int[] weld; readonly List<int>[] next; readonly float[] basis; public readonly float[] change;   // change = what is painted on top of basis
        public WeightStrokes(WeightMaker.Part p, WeightPaint.Layer l)
        {
            this.p = p; int n = p.at.Length; change = new float[n]; if (l != null) for (int k = 0; k < l.index.Count; k++) if (l.index[k] < n) change[l.index[k]] = l.change[k];
            basis = new float[n]; for (int i = 0; i < n; i++) basis[i] = (p.now[i] < 0 ? p.old[i] : p.now[i]);
            // vertices at the same place (texture seams) act as one
            var first = new Dictionary<Vector3, int>(); weld = new int[n]; for (int i = 0; i < n; i++) { var k = p.skin.world[i]; int j; if (!first.TryGetValue(k, out j)) first[k] = j = i; weld[i] = j; }
            next = new List<int>[n]; var t = p.skin.triangles; for (int i = 0; i < t.Length; i += 3) for (int a = 0; a < 3; a++) { int x = weld[t[i + a]], y = weld[t[i + (a + 1) % 3]]; if (x == y) continue; if (next[x] == null) next[x] = new List<int>(); if (next[y] == null) next[y] = new List<int>(); if (!next[x].Contains(y)) next[x].Add(y); if (!next[y].Contains(x)) next[y].Add(x); }
        }
        public float Value(int i) { return Mathf.Clamp01(basis[i] + change[i]); }
        public float[] Values() { return Enumerable.Range(0, change.Length).Select(Value).ToArray(); }

        /// <summary>One dab around a point (body axes, metres at 1.70 m). Mirrored = the same on the other side.</summary>
        public void Dab(Vector3 at, float radius, float strength, Mode mode, bool mirrored)
        {
            var spots = mirrored && Mathf.Abs(at.x) > 1e-4f ? new[] { at, new Vector3(-at.x, at.y, at.z) } : new[] { at }; var was = Values(); var to = new Dictionary<int, float>();
            for (int i = 0; i < was.Length; i++)
            {
                if (weld[i] != i) continue; float f = 0; foreach (var s in spots) { float d = (p.at[i] - s).magnitude / radius; if (d < 1) f = Mathf.Max(f, (1 - d * d) * (1 - d * d)); } if (f <= 0) continue; f *= strength;
                if (mode == Mode.Smooth) { if (next[i] == null) continue; float a = 0; foreach (int j in next[i]) a += was[j]; to[i] = Mathf.Lerp(was[i], a / next[i].Count, f); } else to[i] = Mathf.Clamp01(was[i] + (mode == Mode.Add ? f : -f));
            }
            for (int i = 0; i < was.Length; i++) { float v; if (to.TryGetValue(weld[i], out v)) change[i] = v - basis[i]; }
        }
        public void Store(WeightPaint paint, Mesh mesh, string name)
        {
            string f = SkinCopy.Fingerprint(mesh); var l = paint.layers.FirstOrDefault(x => x.fingerprint == f); if (l == null) paint.layers.Add(l = new WeightPaint.Layer { fingerprint = f }); l.mesh = name; l.vertices = change.Length; l.index.Clear(); l.change.Clear(); for (int i = 0; i < change.Length; i++) if (Mathf.Abs(change[i]) > 0.0005f) { l.index.Add(i); l.change.Add(change[i]); } if (l.index.Count == 0) paint.layers.Remove(l);
        }
    }

    [CustomEditor(typeof(BetterWeights))]
    internal class WeightInspector : Editor
    {
        enum View { Off, Before, After, Difference }
        static View view; static WeightStrokes.Mode mode; static float radius = 0.03f, strength = 0.2f; static bool mirror = true, anyway;
        string settings = "", stopped = ""; bool cut; WeightCheck.Result look; WeightMaker maker; bool painting; int part; WeightStrokes strokes; Mesh shown; static Material paintMaterial;
        internal static Vector3 lastHit; internal static Vector2 lastMouse;            // for the tests: where the last dab landed
        BetterWeights B { get { return (BetterWeights)target; } }
        static string T(string key, params object[] args) { return WeightText.Get(key, args); } static GUIContent G(string key) { return new GUIContent(T(key), WeightText.All.ContainsKey(key + "_tip") ? T(key + "_tip") : ""); }

        void OnEnable() { Undo.undoRedoPerformed += Forget; EditorApplication.hierarchyChanged += Stale; } void OnDisable() { Undo.undoRedoPerformed -= Forget; EditorApplication.hierarchyChanged -= Stale; if (shown) DestroyImmediate(shown); }
        void Stale() { if (!painting) settings = ""; } void Forget() { strokes = null; settings = ""; Repaint(); SceneView.RepaintAll(); }      // after undo: the strokes are read again at once, the avatar as soon as nobody paints

        /// <summary>Reads the avatar again, only when something other than the slider or the strokes has changed, and never while something is being dragged.</summary>
        void Look(PlotPhysics s)
        {
            if (painting && maker != null || GUIUtility.hotControl != 0 || Event.current != null && Event.current.type != EventType.Layout) return; string now = EditorJsonUtility.ToJson(s) + B.clothes + B.addBones + string.Join(",", B.leave.Select(x => x ? x.GetInstanceID() : 0)) + ClothesBuilder.Key(s); if (now == settings) return; settings = now; stopped = ""; cut = false; look = null; maker = null; strokes = null;
            try { var keep = B.paint; B.paint = null; try { maker = WeightBuilder.Read(s, B); } finally { B.paint = keep; } if (maker.bones != null) look = WeightCheck.Run(maker.bones, s.sizeMl); } catch (BuildError e) { stopped = Weights.Say(e); cut = e.code == WeightMaker.CutAway; } catch (Exception e) { stopped = e.GetType().Name + ": " + e.Message; Debug.LogException(e); }
        }

        public override void OnInspectorGUI()
        {
            var s = B.GetComponent<PlotPhysics>(); if (!s) { EditorGUILayout.HelpBox(T("needs_main", ToolInfo.Name), MessageType.Warning); return; }
            serializedObject.Update(); Look(s); EditorGUILayout.LabelField(T("what"), EditorStyles.wordWrappedLabel);
            if (cut) { EditorGUILayout.HelpBox(stopped, MessageType.Info); serializedObject.ApplyModifiedProperties(); return; }
            if (stopped != "") { EditorGUILayout.HelpBox(stopped, MessageType.Error); EditorGUILayout.PropertyField(serializedObject.FindProperty("addBones"), G("add")); serializedObject.ApplyModifiedProperties(); return; }
            if (maker == null) { serializedObject.ApplyModifiedProperties(); return; }

            // first the verdict; the change is only offered where it helps
            bool fine = look != null && look.verdict == WeightCheck.Fine && !maker.bare, ja = WeightText.Japanese; if (look != null && !maker.bare) EditorGUILayout.HelpBox(WeightCheck.Text(look, ja) + "\n\n" + (fine ? B.amount > 0 ? T("leave_on") : T("leave") + " " + T("leave_why") : T(maker.rig.support == "sports" ? "sports" : "help")), fine && B.amount > 0 ? MessageType.Warning : MessageType.Info); else EditorGUILayout.HelpBox(T(maker.bones == null ? "adds" : "makes"), MessageType.Info);
            if (fine && B.amount == 0 && !(B.paint && B.paint.Any) && !painting) { anyway = EditorGUILayout.Foldout(anyway, T("anyway"), true); if (!anyway) { serializedObject.ApplyModifiedProperties(); return; } }

            var amount = serializedObject.FindProperty("amount"); EditorGUI.BeginChangeCheck(); amount.floatValue = Mathf.Round(EditorGUILayout.Slider(G("amount"), amount.floatValue * 100, 0, 100)) / 100; if (EditorGUI.EndChangeCheck()) { serializedObject.ApplyModifiedProperties(); strokes = null; SceneView.RepaintAll(); }
            EditorGUILayout.PropertyField(serializedObject.FindProperty("clothes"), G("clothes")); EditorGUILayout.PropertyField(serializedObject.FindProperty("leave"), G("keep"), true); if (maker.bones == null || B.addBones) EditorGUILayout.PropertyField(serializedObject.FindProperty("addBones"), G("add")); EditorGUILayout.PropertyField(serializedObject.FindProperty("paint"), G("strokes")); if (serializedObject.ApplyModifiedProperties()) { strokes = null; SceneView.RepaintAll(); }

            if (!Ready()) return; string t = T("edges", maker.Body.hardBefore.ToString("0"), maker.Body.hardAfter.ToString("0")); foreach (var p in maker.parts.Where(p => !p.body)) t += "\n" + T(p.note == "" ? "follows" : p.note, p.Name); if (maker.skipped.Count > 0) t += "\n" + T("shut", string.Join(", ", maker.skipped)); EditorGUILayout.HelpBox(t, MessageType.None);
            if (B.paint) foreach (var l in B.paint.layers) if (l.index.Count > 0 && !maker.parts.Any(p => WeightMaker.Fits(l, p))) EditorGUILayout.HelpBox(T("lost", l.mesh), MessageType.Warning);

            EditorGUILayout.LabelField(T("show")); EditorGUI.BeginChangeCheck(); view = (View)GUILayout.Toolbar((int)view, new[] { T("off"), T("before"), T("after"), T("change") }); if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll(); if (view != View.Off) EditorGUILayout.LabelField(T(view == View.Difference ? "colours_change" : "colours"), EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.Space(); bool q = GUILayout.Toggle(painting, T(painting ? "stop" : "paint"), "Button"); if (q != painting) { painting = q; if (q && view == View.Off) view = View.After; strokes = null; SceneView.RepaintAll(); }
            if (!painting) return; if (maker.parts.Count > 1) { int n = EditorGUILayout.Popup(T("mesh"), part, maker.parts.Select(x => x.Name).ToArray()); if (n != part) { part = n; strokes = null; } }
            mode = (WeightStrokes.Mode)GUILayout.Toolbar((int)mode, new[] { T("more"), T("less"), T("smooth") }); radius = EditorGUILayout.Slider(T("radius"), radius * 100, 0.5f, 10) / 100; strength = EditorGUILayout.Slider(T("strength"), strength, 0.02f, 1); mirror = EditorGUILayout.Toggle(G("mirror"), mirror); EditorGUILayout.LabelField(T("how"), EditorStyles.wordWrappedMiniLabel);
            if (GUILayout.Button(T("clear"))) { var l = Layer(); if (l != null) { Undo.RecordObject(B.paint, "Clear brush strokes"); B.paint.layers.Remove(l); EditorUtility.SetDirty(B.paint); strokes = null; SceneView.RepaintAll(); } }
        }

        /// <summary>The weights without strokes are in the maker, the strokes on top of them in "strokes". Both are made again only when they are missing.</summary>
        bool Ready()
        {
            if (maker == null) { var s = B.GetComponent<PlotPhysics>(); if (!s) return false; try { var keep = B.paint; B.paint = null; try { maker = WeightBuilder.Read(s, B); } finally { B.paint = keep; } } catch (BuildError) { return false; } strokes = null; }
            if (strokes != null) return true; if (part >= maker.parts.Count) part = 0; maker.Set(maker.bare ? 1 : B.amount, null); strokes = new WeightStrokes(maker.parts[part], Layer()); return true;
        }
        WeightPaint.Layer Layer() { if (!B.paint || maker == null) return null; string f = SkinCopy.Fingerprint(maker.parts[part].skin.mesh); return B.paint.layers.FirstOrDefault(l => l.fingerprint == f); }

        void OnSceneGUI()
        {
            if (view == View.Off && !painting || maker == null || !Ready()) return; var p = maker.parts[part]; var e = Event.current; if (e.type == EventType.Repaint) Draw(p); if (!painting) return;
            int id = GUIUtility.GetControlID(FocusType.Passive); if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(id); Vector3 hit, n; if (!Hit(p, HandleUtility.GUIPointToWorldRay(e.mousePosition), out hit, out n)) return;
            Handles.color = mode == WeightStrokes.Mode.Remove || e.shift ? Color.red : e.control ? Color.cyan : Color.white; Handles.DrawWireDisc(hit, n, radius * maker.rig.scale); var root = maker.rig.root; if (mirror) Handles.DrawWireDisc(root.position + Vector3.Reflect(hit - root.position, root.right), Vector3.Reflect(n, root.right), radius * maker.rig.scale); if (e.type == EventType.MouseMove) SceneView.RepaintAll();
            if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && e.button == 0 && !e.alt)
            {
                if (e.type == EventType.MouseDown) { GUIUtility.hotControl = id; if (!B.paint) NewPaint(); Undo.RegisterCompleteObjectUndo(B.paint, "Paint breast weights"); }
                lastHit = hit; lastMouse = e.mousePosition; strokes.Dab(maker.rig.Local(hit), radius, strength * (e.type == EventType.MouseDrag ? 0.4f : 1), e.shift ? WeightStrokes.Mode.Remove : e.control ? WeightStrokes.Mode.Smooth : mode, mirror); if (B.paint) { strokes.Store(B.paint, p.skin.mesh, p.Name); EditorUtility.SetDirty(B.paint); } e.Use(); SceneView.RepaintAll();
            }
            if (e.type == EventType.MouseUp && GUIUtility.hotControl == id) { GUIUtility.hotControl = 0; e.Use(); }
        }
        void NewPaint()
        {
            var a = CreateInstance<WeightPaint>(); string path = AssetDatabase.GenerateUniqueAssetPath("Assets/" + B.name.Replace('/', '_') + " breast weights.asset"); AssetDatabase.CreateAsset(a, path); Undo.RecordObject(B, "Paint breast weights"); B.paint = a; EditorUtility.SetDirty(B); serializedObject.Update();
        }
        static bool Hit(WeightMaker.Part p, Ray r, out Vector3 at, out Vector3 normal)
        {
            at = normal = Vector3.zero; float best = float.MaxValue; var w = p.skin.world; var t = p.skin.triangles; for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 a = w[t[i]], e1 = w[t[i + 1]] - a, e2 = w[t[i + 2]] - a, h = Vector3.Cross(r.direction, e2); float d = Vector3.Dot(e1, h); if (Mathf.Abs(d) < 1e-12f) continue; var s = r.origin - a; float u = Vector3.Dot(s, h) / d; if (u < 0 || u > 1) continue; var q = Vector3.Cross(s, e1); float v = Vector3.Dot(r.direction, q) / d; if (v < 0 || u + v > 1) continue; float x = Vector3.Dot(e2, q) / d; if (x > 0 && x < best) { best = x; at = r.origin + r.direction * x; normal = Vector3.Cross(e1, e2).normalized; }
            }
            return best < float.MaxValue;
        }
        void Draw(WeightMaker.Part p) { if (view == View.Off) view = View.After; Fill(ref shown, p, view == View.Before ? p.old : strokes.Values(), view == View.Difference ? p.old : null); if (!paintMaterial) { paintMaterial = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave }; paintMaterial.SetInt("_ZTest", (int)CompareFunction.LessEqual); paintMaterial.SetInt("_Cull", (int)CullMode.Back); paintMaterial.SetInt("_ZWrite", 1); } paintMaterial.SetPass(0); Graphics.DrawMeshNow(shown, Matrix4x4.identity); }

        /// <summary>The skin that takes part, slightly in front of the avatar, coloured from blue (stays) to red (follows fully). With a second set: blue = less than before, red = more.</summary>
        internal static void Fill(ref Mesh m, WeightMaker.Part p, float[] value, float[] minus)
        {
            if (!m) m = new Mesh { hideFlags = HideFlags.HideAndDontSave, indexFormat = IndexFormat.UInt32 }; m.Clear(); var t = p.skin.triangles; m.vertices = p.skin.world; m.triangles = t; m.RecalculateNormals(); var n = m.normals; var v = p.skin.world.Select((x, i) => x + n[i] * 0.0007f).ToArray(); var use = new List<int>();
            for (int i = 0; i < t.Length; i += 3) if (Mathf.Max(value[t[i]], value[t[i + 1]], value[t[i + 2]], p.old[t[i]], p.old[t[i + 1]], p.old[t[i + 2]]) > 0.005f) { use.Add(t[i]); use.Add(t[i + 1]); use.Add(t[i + 2]); } m.vertices = v; m.triangles = use.ToArray(); m.colors = value.Select((x, i) => minus == null ? Heat(x) : Change(x - minus[i])).ToArray();
        }
        internal static Color Heat(float x) { return x < .25f ? Color.Lerp(new Color(.1f, .15f, .55f), new Color(.1f, .6f, .85f), x * 4) : x < .5f ? Color.Lerp(new Color(.1f, .6f, .85f), new Color(.25f, .75f, .35f), x * 4 - 1) : x < .75f ? Color.Lerp(new Color(.25f, .75f, .35f), new Color(.98f, .85f, .2f), x * 4 - 2) : Color.Lerp(new Color(.98f, .85f, .2f), new Color(.85f, .15f, .1f), x * 4 - 3); }
        static Color Change(float x) { x = Mathf.Clamp(x * 2, -1, 1); return x < 0 ? Color.Lerp(new Color(.92f, .92f, .92f), new Color(.1f, .3f, .8f), -x) : Color.Lerp(new Color(.92f, .92f, .92f), new Color(.8f, .15f, .1f), x); }
    }
}
