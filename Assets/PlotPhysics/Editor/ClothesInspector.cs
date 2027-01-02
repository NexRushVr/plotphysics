using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NexRush.PlotPhysics
{
    [CustomEditor(typeof(ClothesWeights))]
    internal class ClothesInspector : Editor
    {
        static readonly ClothWay[] Ways = { ClothWay.Leave, ClothWay.Follow, ClothWay.Stiff };
        string settings = ""; readonly string[] stopped = { "", "" }, ticked = { "", "" }; readonly bool[] layered = new bool[2]; readonly SkinnedMeshRenderer[][] two = new SkinnedMeshRenderer[2][]; readonly double[] inners = new double[2]; readonly ClothesMaker[] makers = new ClothesMaker[2];      // 0: the chest, 1: the Butt
        internal static bool onButt; bool on0, on1; internal ClothesMaker maker { get { return makers[onButt ? 1 : 0]; } } internal ClothLook look; internal static SkinnedMeshRenderer picked; internal static float moment; static SkinnedMeshRenderer shownFor; string lookKey = ""; readonly Mesh[] shown = new Mesh[2]; readonly double[] shows = new double[2]; float drawnAt = -1; static Material paint;
        ClothesWeights C { get { return (ClothesWeights)target; } }
        internal static List<ClothSeen> found; static string foundFor = ""; static bool open; bool detailed;      // found: what "Look for skin" saw, null until it is pressed
        static string T(string key, params object[] args) { return ClothText.Get(key, args); } static GUIContent G(string key) { return new GUIContent(T(key), ClothText.All.ContainsKey(key + "_tip") ? T(key + "_tip") : ""); }
        static string Name(ClothWay w) { return w == ClothWay.Leave ? "leave" : w == ClothWay.Follow ? "follow" : "stiff"; }

        void OnEnable() { Undo.undoRedoPerformed += Forget; EditorApplication.hierarchyChanged += Forget; } void OnDisable() { Undo.undoRedoPerformed -= Forget; EditorApplication.hierarchyChanged -= Forget; foreach (var m in shown) if (m) DestroyImmediate(m); }
        void Forget() { settings = lookKey = ticked[0] = ticked[1] = ""; Repaint(); SceneView.RepaintAll(); }

        /// <summary>Reads the avatar again, only when something has changed and nothing is being dragged. The choices themselves change neither the avatar nor "before".</summary>
        internal void Look(PlotPhysics s)
        {
            if (GUIUtility.hotControl != 0 || Event.current != null && Event.current.type != EventType.Layout) return; var b = s.GetComponent<BetterWeights>(); var butt = s.GetComponent<PlotPhysicsButt>(); on0 = !butt || butt.chest; on1 = butt;
            string now = (C.body ? C.body.GetInstanceID() : 0) + EditorJsonUtility.ToJson(s) + (b ? EditorJsonUtility.ToJson(b) : "") + (butt ? EditorJsonUtility.ToJson(butt) : "") + string.Concat(s.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(r => r.enabled && r.gameObject.activeInHierarchy ? "1" : "0")); if (now != settings)
            {
                settings = now; lookKey = ""; look = null;
                for (int part = 0; part < 2; part++)
                {
                    stopped[part] = ""; two[part] = null; makers[part] = null; layered[part] = false; if (!(part == 0 ? on0 : on1)) continue;
                    try { makers[part] = new ClothesMaker(s, part == 0 ? b : null, part == 0 ? null : butt); layered[part] = makers[part].garments.Count(r => r.enabled && r.gameObject.activeInHierarchy) > 1; } catch (NoBody e) { two[part] = e.ask; stopped[part] = T(e.ask == null || e.ask.Length == 0 ? e.key : e.key == "no_body" ? "which_torso" : "which_body", e.with); } catch (BuildError e) { stopped[part] = part == 0 && WeightBuilder.Makes(s, e) ? T("bones_later") : Weights.Say(e); } catch (Problem e) { stopped[part] = e.Sentence(WeightText.Japanese); } catch (Exception e) { stopped[part] = e.GetType().Name + ": " + e.Message; Debug.LogException(e); }
                }
            }
            if (picked && !picked.transform.IsChildOf(C.transform)) picked = null; if (!(onButt ? on1 : on0)) onButt = !onButt; if (maker == null || !picked) { look = null; lookKey = ""; return; } var way = C.Of(picked, onButt); string key = (onButt ? "b" : "") + picked.GetInstanceID() + ":" + ClothesBuilder.Key(s); if (key == lookKey) return; bool other = shownFor != picked; shownFor = picked; lookKey = key; drawnAt = -1; look = maker.Look(picked, way); if (other) moment = look.worst; SceneView.RepaintAll();
        }

        public override void OnInspectorGUI()
        {
            var s = C.GetComponent<PlotPhysics>(); if (!s) { EditorGUILayout.HelpBox(T("needs_main", ToolInfo.Name), MessageType.Warning); return; } Look(s); if (again && Event.current.type == EventType.Layout) { again = false; LookForSkin(s); } if (found != null && foundFor != Stamp()) found = null; if (found != null && Event.current.type == EventType.Layout) Again(s);
            EditorGUILayout.LabelField(T("name"), EditorStyles.boldLabel); EditorGUILayout.LabelField(T("line"), EditorStyles.wordWrappedLabel); EditorGUILayout.LabelField(T("what"), EditorStyles.wordWrappedLabel); EditorGUILayout.LabelField(T("safe"), EditorStyles.wordWrappedMiniLabel);
            var listed = Listed(); detailed = false; Summary(s, listed); var top = new HashSet<SkinnedMeshRenderer>();      // pieces already shown above
            if (found != null) { var first = ClothCount.First(found.Where(e => (SkinnedMeshRenderer)e.mesh), Way); foreach (var e in first) top.Add((SkinnedMeshRenderer)e.mesh); foreach (var e in first) One(s, (SkinnedMeshRenderer)e.mesh, e.butt, listed, Number(e)); listed = listed.Where(x => !first.Any(e => (SkinnedMeshRenderer)e.mesh == x.Key && e.butt == x.Value)).ToList(); }
            for (int i = 0; i < 2; i++) if (stopped[i] != "") { EditorGUILayout.HelpBox(stopped[i], MessageType.Error); if (two[i] != null && (i == 0 || stopped[0] != stopped[1])) Which(two[i]); } else if (makers[i] != null && !makers[i].garments.Concat(makers[i].shut).Any(r => r)) EditorGUILayout.LabelField(T(i == 1 ? "none_butt" : "none"));
            if (listed.Count > 0) { EditorGUILayout.Space(); open = EditorGUILayout.Foldout(open, T(found == null ? "all" : "other", listed.Select(x => x.Key).Where(r => !top.Contains(r)).Distinct().Count()), true); }
            if (open) foreach (var part in listed.GroupBy(x => x.Value)) { EditorGUILayout.LabelField(T(part.Key ? "title_butt" : "title"), EditorStyles.boldLabel); if (part.Key) EditorGUILayout.LabelField(T("what_butt"), EditorStyles.wordWrappedMiniLabel); foreach (var x in part) { var e = found == null ? null : found.FirstOrDefault(f => (SkinnedMeshRenderer)f.mesh == x.Key && f.butt == x.Value); One(s, x.Key, x.Value, null, e == null || ClothCount.Folded(e) == "" ? "" : T(ClothCount.Folded(e))); } }
            if (on0) Notes(s, false); if (on1) Notes(s, true);
            var here = makers.Where(m => m != null).SelectMany(m => m.garments.Concat(m.shut)).Where(r => r).ToArray(); Lost(makers.Any(m => m != null) ? here : null);
            if (!detailed && picked) { EditorGUILayout.Space(); EditorGUILayout.LabelField(picked.name, EditorStyles.boldLabel); Detail(s); }      // chosen while its list is folded away
        }

        /// <summary>Which mesh is the body: one click says it, one undo takes it back.</summary>
        void Which(SkinnedMeshRenderer[] both)
        {
            foreach (var r in both) if (r && GUILayout.Button(ClothesMaker.Label(r, both))) { Undo.RecordObject(C, "Fix outfit weight painting"); C.body = r; EditorUtility.SetDirty(C); PrefabUtility.RecordPrefabInstancePropertyModifications(C); found = null; Forget(); GUIUtility.ExitGUI(); }
        }

        /// <summary>Under the chosen piece: before and after, the slider, then what explains them.</summary>
        void Detail(PlotPhysics s)
        {
            detailed = true; if (look == null || !picked || maker == null) return;
            if (found == null && GUILayout.Button(T("look_again"), EditorStyles.miniButton, GUILayout.ExpandWidth(false))) LookAgain();
            if (look.note == "cut" || look.note == "shut" || look.note == "failed") { EditorGUILayout.HelpBox(T(look.note), MessageType.Info); return; }      // nothing to fix: no numbers
            if (look.off) EditorGUILayout.HelpBox(T("off", picked.name), MessageType.Info); if (look.note != "") EditorGUILayout.HelpBox(T(look.note), MessageType.Info); if (look.hardly) EditorGUILayout.HelpBox(T("hardly"), MessageType.Info);
            double before = Before(look), after = After(look);
            EditorGUILayout.LabelField(T("numbers")); Row("", T("before"), T("after", T(Name(look.way)))); Row(T("shows"), ClothCount.Number(before) + " cm²", ClothCount.Number(after) + " cm²"); if (look.pairs.Count > 0) Row(T("inner"), ClothCount.Number(look.innerBefore) + " cm²", ClothCount.Number(look.innerAfter) + " cm²");
            if (Worse(before, after)) EditorGUILayout.HelpBox(T("worse", T(Name(look.way))), MessageType.Warning);
            if (look.pairs.Count > 0 && Worse(look.innerBefore, look.innerAfter)) EditorGUILayout.HelpBox(T("worse_inner", T(Name(look.way))), MessageType.Warning);
            EditorGUILayout.BeginHorizontal(); GUILayout.Label(G("moment"), GUILayout.Width(110)); EditorGUI.BeginChangeCheck(); moment = Mathf.Round(GUILayout.HorizontalSlider(moment, 0, look.moves.Count - 1, GUILayout.MinWidth(60))); if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll(); GUILayout.Label(T(look.moves.Word(moment)), GUILayout.Width(100)); EditorGUILayout.EndHorizontal();
            if (GUILayout.Button(T(onButt ? "back" : "front"))) Front();
            EditorGUILayout.LabelField(T("red"), EditorStyles.wordWrappedMiniLabel); if (look.layers.Count > 0) EditorGUILayout.LabelField(T("layers"), EditorStyles.wordWrappedMiniLabel);
            if (onButt) { var set = ButtSettings.Effective(maker.butt); EditorGUILayout.LabelField(T("settings_butt", ClothMoves.Feel(maker.butt).Label(WeightText.Japanese), ButtSettings.Depth(set.size, set.sizeMl, set.depthMm).ToString("0")), EditorStyles.wordWrappedMiniLabel); return; }
            EditorGUILayout.LabelField(T("settings", s.sizeMl.ToString("0"), SupportName(look.support)), EditorStyles.wordWrappedMiniLabel); if (s.softness > 1.001f) EditorGUILayout.LabelField(T("softness"), EditorStyles.wordWrappedMiniLabel);
        }

        /// <summary>Both lists as one: garment and whether it is on the Butt list.</summary>
        List<KeyValuePair<SkinnedMeshRenderer, bool>> Listed() { return Enumerable.Range(0, 2).Where(i => makers[i] != null).SelectMany(i => makers[i].garments.Concat(makers[i].shut).Where(r => r).Select(r => new KeyValuePair<SkinnedMeshRenderer, bool>(r, i == 1))).ToList(); }
        int Way(ClothSeen e) { return (int)C.Of((SkinnedMeshRenderer)e.mesh, e.butt); }
        string Stamp() { return C.GetInstanceID() + settings; }
        /// <summary>A garment that is switched off is counted on its own: whatever else is worn now would hide its skin.</summary>
        static double Before(ClothLook l) { return l.off ? l.showsBefore : l.wornBefore; } static double After(ClothLook l) { return l.off ? l.showsAfter : l.wornAfter; }
        string Number(ClothSeen e) { var n = Figures(e); return n != "" && e.alone ? T("on_own", n) : n; }
        string Figures(ClothSeen e) { var word = ClothCount.Word(e, Way(e)); return word != "" && (Way(e) == 0 || word != "row_clear") ? T(word) : Way(e) == 0 ? ClothCount.Number(e.before) + " cm²" : e.note == "" || e.note == "inside" ? ClothCount.Number(e.before) + " → " + ClothCount.Number(e.after) + " cm²" : ""; }

        ClothSeen Measure(PlotPhysics s, SkinnedMeshRenderer r, bool butt, List<object> with = null)
        {
            var m = makers[butt ? 1 : 0]; var way = C.Of(r, butt); var e = new ClothSeen { mesh = r, butt = butt, asked = (int)way, key = ClothesBuilder.Key(s) };
            try { if (m.shut.Contains(r)) e.note = "shut"; else if (m.Cut(r)) e.note = "cut"; else { var l = m.Look(r, way, with == null ? null : with.Cast<SkinnedMeshRenderer>().ToList()); e.near.AddRange(l.layers.Select(x => (object)x.mesh)); e.with.AddRange(l.assumed.Select(x => (object)x)); e.beside = ClothCount.Beside(e, x => (int)C.Of((SkinnedMeshRenderer)x, butt)); e.note = l.note; e.loose = l.loose; e.alone = l.off; e.before = Before(l); e.after = After(l); e.innerBefore = l.innerBefore; e.innerAfter = l.innerAfter; } } catch (Exception x) { e.note = "failed"; Debug.LogException(x); }
            return e;
        }
        /// <summary>Tries every listed piece. Nothing is kept when it is cancelled.</summary>
        internal void LookForSkin(PlotPhysics s)
        {
            var todo = Listed(); var seen = new List<ClothSeen>();
            try { for (int i = 0; i < todo.Count; i++) { if (EditorUtility.DisplayCancelableProgressBar(T("looking"), todo[i].Key.name, i / (float)todo.Count)) return; seen.Add(Measure(s, todo[i].Key, todo[i].Value)); } Settle(s, seen); } finally { EditorUtility.ClearProgressBar(); }
            found = seen; foundFor = Stamp(); open = false;
        }
        /// <summary>The pieces the button would set are judged with exactly that set.</summary>
        void Settle(PlotPhysics s, List<ClothSeen> seen) { ClothCount.Settle(seen, Way, (e, with) => { EditorUtility.DisplayProgressBar(T("looking"), ((SkinnedMeshRenderer)e.mesh).name, 1); return Measure(s, (SkinnedMeshRenderer)e.mesh, e.butt, with); }); }
        /// <summary>A changed choice throws the old row away; "after" of a chosen piece, or of one the button may set, is measured again when another choice changes. "Before" does not change.</summary>
        void Again(PlotPhysics s)
        {
            string key = ClothesBuilder.Key(s); bool any = false;
            for (int i = 0; i < found.Count; i++)
            {
                var e = found[i]; var r = (SkinnedMeshRenderer)e.mesh; if (!r || makers[e.butt ? 1 : 0] == null) continue; if (!ClothCount.Stale(e, (int)C.Of(r, e.butt), key, ClothCount.Beside(e, x => (int)C.Of((SkinnedMeshRenderer)x, e.butt)))) continue;
                any = true; EditorUtility.DisplayProgressBar(T("looking"), r.name, i / (float)found.Count); found[i] = Measure(s, r, e.butt);
            }
            if (any) { Settle(s, found); EditorUtility.ClearProgressBar(); }
        }
        /// <summary>"Copy from body" on exactly the pieces that show skin and are helped by it, as one undo step. Partners are asked about below, not set.</summary>
        internal void Fix()
        {
            int pieces, showing; List<ClothSeen> fix; List<object> swing, cannot; ClothCount.Total(found, Way, out pieces, out showing, out fix, out swing, out cannot);
            Undo.RecordObject(C, "Fix outfit weight painting"); foreach (var e in fix) C.Set((SkinnedMeshRenderer)e.mesh, ClothWay.Follow, e.butt); EditorUtility.SetDirty(C); PrefabUtility.RecordPrefabInstancePropertyModifications(C); lookKey = ""; SceneView.RepaintAll();
        }
        string Names(List<object> l) { var all = Listed().Select(x => x.Key).Distinct().ToList(); return string.Join(", ", l.Select(x => ClothesMaker.Label((SkinnedMeshRenderer)x, all))); }
        bool again;      // "Look again": read the avatar afresh, moved sliders and all, then look for skin again if it had been
        void LookAgain() { again = found != null; found = null; Forget(); GUIUtility.ExitGUI(); }
        /// <summary>The line on top, before the lists.</summary>
        void Summary(PlotPhysics s, List<KeyValuePair<SkinnedMeshRenderer, bool>> listed)
        {
            if (listed.Count == 0) return; EditorGUILayout.Space(); if (found != null && GUILayout.Button(T("look_again"), EditorStyles.miniButton, GUILayout.ExpandWidth(false))) LookAgain();
            if (found == null) { if (GUILayout.Button(T("look_skin"), GUILayout.Height(26))) { LookForSkin(s); GUIUtility.ExitGUI(); } EditorGUILayout.LabelField(T("look_hint"), EditorStyles.wordWrappedMiniLabel); return; }
            int pieces, showing; List<ClothSeen> fix; List<object> swing, cannot; ClothCount.Total(found.Where(e => (SkinnedMeshRenderer)e.mesh).ToList(), Way, out pieces, out showing, out fix, out swing, out cannot);
            int not = ClothCount.Unchecked(found.Where(e => (SkinnedMeshRenderer)e.mesh)); Action unchecked_ = () => { if (not > 0) EditorGUILayout.LabelField(T("unchecked", not), EditorStyles.wordWrappedLabel); };
            if (showing == 0) { EditorGUILayout.LabelField(T("found_none"), EditorStyles.wordWrappedLabel); unchecked_(); return; }
            EditorGUILayout.LabelField(T("found", showing, pieces), new GUIStyle(EditorStyles.boldLabel) { wordWrap = true }); unchecked_(); int n = fix.Select(e => e.mesh).Distinct().Count();
            if (n > 0 && GUILayout.Button(n == 1 ? T("fix_one") : T("fix", n), GUILayout.Height(26))) { Fix(); GUIUtility.ExitGUI(); }
            if (cannot.Count > 0) EditorGUILayout.LabelField(T(n > 0 ? "more" : "unhelped", cannot.Count, Names(cannot)), EditorStyles.wordWrappedLabel);
            if (swing.Count > 0) EditorGUILayout.LabelField(T("swing", swing.Count, Names(swing)), EditorStyles.wordWrappedLabel);
        }
        /// <summary>One piece: its button, its number, its choice, and under it what was opened. both: to name the part when a garment is on both lists.</summary>
        void One(PlotPhysics s, SkinnedMeshRenderer r, bool butt, List<KeyValuePair<SkinnedMeshRenderer, bool>> both, string number)
        {
            int part = butt ? 1 : 0; var m = makers[part]; if (m == null) return; var names = Ways.Select(w => butt && w != ClothWay.Follow ? new GUIContent(T(Name(w)), T(Name(w) + "_butt_tip")) : G(Name(w))).ToArray();
            string label = ClothesMaker.Label(r, m.garments.Concat(m.shut)), name = both != null && both.Count(x => x.Key == r) > 1 ? T(butt ? "on_butt" : "on_chest", label) : label;
            EditorGUILayout.BeginHorizontal(); bool shows = picked == r && onButt == butt; bool on = GUILayout.Toggle(shows, new GUIContent(name, T(shows ? "hide" : "look")), "Button", GUILayout.MinWidth(80)); if (on != shows) { picked = on ? r : null; onButt = butt; lookKey = ""; look = null; shownFor = null; if (on) Front(); SceneView.RepaintAll(); }
            if (number != "") GUILayout.Label(number, GUILayout.ExpandWidth(false));
            using (new EditorGUI.DisabledScope(m.shut.Contains(r))) { int was = Array.IndexOf(Ways, C.Of(r, butt)), now = EditorGUILayout.Popup(was, names, GUILayout.Width(number == "" ? 140 : 110)); if (now != was) { Undo.RecordObject(C, "Fix outfit weight painting"); var also = m.Choose(C, r, Ways[now]); ticked[part] = also.Count > 0 ? T("also", string.Join(", ", also.Select(x => x.name))) : ""; EditorUtility.SetDirty(C); PrefabUtility.RecordPrefabInstancePropertyModifications(C); lookKey = ""; SceneView.RepaintAll(); } } EditorGUILayout.EndHorizontal();
            if (shows && on) Detail(s);
        }
        void Notes(PlotPhysics s, bool butt)
        {
            int part = butt ? 1 : 0; var m = makers[part]; if (stopped[part] != "" || m == null) return;
            if (layered[part]) EditorGUILayout.HelpBox(T(butt ? "two_butt" : "two"), MessageType.Info); if (ticked[part] != "") EditorGUILayout.LabelField(ticked[part], EditorStyles.wordWrappedMiniLabel);
            if (layered[part]) foreach (var q in m.Asked(C)) Ask(q, butt);
            var b = s.GetComponent<BetterWeights>(); if (!butt && b && b.Active && b.clothes) EditorGUILayout.HelpBox(T("shared", ToolInfo.Name), MessageType.None);
        }
        /// <summary>A partner on the chest bone alone is not set by itself: armour and an old top look the same to the tool.</summary>
        void Ask(SkinnedMeshRenderer q, bool butt)
        {
            EditorGUILayout.HelpBox(T(butt ? "ask_butt" : "ask", q.name), MessageType.Info); EditorGUILayout.BeginHorizontal(); var way = GUILayout.Button(T("follow")) ? ClothWay.Follow : GUILayout.Button(T("stiff")) ? ClothWay.Stiff : ClothWay.Leave; EditorGUILayout.EndHorizontal();
            if (way != ClothWay.Leave) { Undo.RecordObject(C, "Fix outfit weight painting"); C.Set(q, way, butt); EditorUtility.SetDirty(C); PrefabUtility.RecordPrefabInstancePropertyModifications(C); lookKey = ""; SceneView.RepaintAll(); GUIUtility.ExitGUI(); }
        }
        /// <summary>.2 cm² more is said, also where the printed numbers round to the same.</summary>
        internal static bool Worse(double before, double after) { return ClothCount.Worse(before, after); }
        static string SupportName(Support p) { return SetupText.Worn(p, WeightText.Japanese); }
        static void Row(string a, string b, string c) { EditorGUILayout.BeginHorizontal(); GUILayout.Label(a, GUILayout.Width(110)); GUILayout.Label(b, GUILayout.Width(80)); GUILayout.Label(c); EditorGUILayout.EndHorizontal(); }
        void Lost(SkinnedMeshRenderer[] here) { int n = C.garments.Concat(on1 ? C.butt : Enumerable.Empty<ClothChoice>()).Count(g => g == null || !g.mesh || here != null && !here.Contains(g.mesh) && !g.mesh.transform.IsChildOf(C.transform)); if (n > 0) EditorGUILayout.HelpBox(T("gone", n), MessageType.Info); }
        void Front() { var v = SceneView.lastActiveSceneView; if (!v) return; var r = C.transform; v.LookAt(Middle(), Quaternion.LookRotation(onButt ? r.forward : -r.forward, r.up), .42f * maker.k.Scale, false, false); }
        Vector3 Middle() { return (maker.k.Tip(0) + maker.k.Tip(1)) / 2; }

        void OnSceneGUI()
        {
            if (Event.current.type != EventType.Repaint || look == null || !picked || maker == null || look.note == "shut" || look.note == "cut" || look.note == "failed") return; bool can = true;
            if (drawnAt != moment) { for (int i = 0; i < 2; i++) { var now = look.Worn(moment, i == 1); shows[i] = now.area; inners[i] = now.inner; Fill(ref shown[i], maker, look, now, moment, i == 1); } drawnAt = moment; }
            var cam = Camera.current; Vector3 side = cam.transform.right * .25f * maker.k.Scale; Handles.BeginGUI(); EditorGUI.DrawRect(new Rect(0, 0, cam.pixelWidth, cam.pixelHeight), new Color(.13f, .14f, .16f, .85f)); Handles.EndGUI(); GL.Clear(true, false, Color.black);      // in front of everything, the avatar stays behind it in the dark
            if (!paint) { paint = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave }; paint.SetInt("_ZTest", (int)CompareFunction.LessEqual); paint.SetInt("_Cull", (int)CullMode.Off); paint.SetInt("_ZWrite", 1); }
            for (int i = 0; i < (can ? 2 : 1); i++) { paint.SetPass(0); Graphics.DrawMeshNow(shown[i], Matrix4x4.Translate(i == 0 ? -side : side)); }
            var style = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 14, normal = { textColor = Color.white } }; var up = Middle() + C.transform.up * .27f * maker.k.Scale; Func<int, string> said = i => T("shows") + ": " + ClothCount.Number(shows[i]) + " cm²" + (look.pairs.Count > 0 ? "\n" + T("inner") + ": " + ClothCount.Number(inners[i]) + " cm²" : ""); Labels(up, side, style, T("before") + "\n" + said(0), can ? T("after", T(Name(look.way))) + "\n" + said(1) : null);
        }

        internal static Rect[] labelled = new Rect[2];
        /// <summary>Where the two labels go, in the view's own points: over their picture when there is room, else pushed apart; above each other in a narrow view.</summary>
        internal static void Place(Vector2 mid, float apart, Vector2 a, Vector2 b, Vector2 view, Rect[] o)
        {
            const float gap = 12; float w = Mathf.Max(a.x, b.x), h = Mathf.Max(a.y, b.y); bool stack = view.x < 2 * w + 3 * gap;
            if (stack) { float y = Mathf.Clamp(mid.y - h, gap, Mathf.Max(gap, view.y - 2 * h - 2 * gap)); o[0] = new Rect((view.x - w) / 2, y, w, h); o[1] = new Rect((view.x - w) / 2, y + h + gap, w, h); return; }
            float d = Mathf.Max(apart, (w + gap) / 2), x = Mathf.Clamp(mid.x, d + w / 2 + gap, view.x - d - w / 2 - gap), top = Mathf.Clamp(mid.y - h / 2, gap, Mathf.Max(gap, view.y - h - gap)); o[0] = new Rect(x - d - w / 2, top, w, h); o[1] = new Rect(x + d - w / 2, top, w, h);
        }
        static void Labels(Vector3 up, Vector3 side, GUIStyle style, string left, string right)
        {
            Vector2 mid = HandleUtility.WorldToGUIPoint(up), to = HandleUtility.WorldToGUIPoint(up + side); var view = SceneView.currentDrawingSceneView; if (!view) return; var a = new GUIContent(left); var b = new GUIContent(right ?? "");
            Place(mid, Mathf.Abs(to.x - mid.x), style.CalcSize(a), right == null ? Vector2.zero : style.CalcSize(b), new Vector2(view.position.width, view.position.height - 24), labelled);
            Handles.BeginGUI(); GUI.Label(labelled[0], a, style); if (right != null) GUI.Label(labelled[1], b, style); Handles.EndGUI();
        }

        /// <summary>The garment in grey, other clothes that are worn in dark blue, and in red the skin that comes through the garment. No other skin is drawn.</summary>
        internal static void Fill(ref Mesh m, ClothesMaker maker, ClothLook k, ClothLook.Moment now, double t = 0, bool later = false)
        {
            if (!m) m = new Mesh { hideFlags = HideFlags.HideAndDontSave, indexFormat = IndexFormat.UInt32 }; m.Clear(); var P = new List<Vector3>(now.cloth.Select(maker.World)); var T = new List<int>(); for (int i = 0; i < k.near.Length; i += 3) { T.Add(k.near[i]); T.Add(k.near[i + 2]); T.Add(k.near[i + 1]); } var N = Normals(P, T); var C = N.Select(n => Shade(maker, n, new Color(.62f, .68f, .76f))).ToList(); Through(maker, now, 0, P, N, C, 0);
            int o = P.Count; var t2 = new List<int>(); for (int i = 0; i < k.skinTris.Length; i += 3) { int a = k.skinTris[i], b = k.skinTris[i + 1], c = k.skinTris[i + 2]; if ((now.shows[a] ? 1 : 0) + (now.shows[b] ? 1 : 0) + (now.shows[c] ? 1 : 0) < 2) continue; t2.Add(o + a); t2.Add(o + c); t2.Add(o + b); }
            P.AddRange(now.skin.Select(maker.World)); var ns = Normals(P, t2); for (int i = o; i < P.Count; i++) { P[i] += ns[i] * .001f * maker.k.Scale; C.Add(Shade(maker, ns[i], new Color(.95f, .16f, .12f))); } T.AddRange(t2); foreach (var x in k.layers) { int b = P.Count; var p = k.At(t, later, x).Select(maker.World).ToList(); var tr = new List<int>(); for (int i = 0; i < x.near.Length; i += 3) { tr.Add(x.near[i]); tr.Add(x.near[i + 2]); tr.Add(x.near[i + 1]); } P.AddRange(p); var np = Normals(p, tr); C.AddRange(np.Select(n => Shade(maker, n, new Color(.16f, .24f, .45f)))); Through(maker, now, k.layers.IndexOf(x) + 1, P, np, C, b); T.AddRange(tr.Select(i => i + b)); } m.SetVertices(P); m.SetColors(C); m.SetTriangles(T, 0);
        }
        /// <summary>Points of an inner garment that come through an outer one, in orange and a hair in front of it.</summary>
        static void Through(ClothesMaker maker, ClothLook.Moment now, int garment, List<Vector3> P, Vector3[] n, List<Color> C, int at)
        {
            if (now.through == null || now.through[garment] == null) return; for (int i = 0; i < now.through[garment].Length; i++) if (now.through[garment][i]) { P[at + i] += n[i] * .0015f * maker.k.Scale; C[at + i] = Shade(maker, n[i], new Color(1f, .62f, .05f)); }
        }
        static Vector3[] Normals(List<Vector3> p, List<int> t) { var n = new Vector3[p.Count]; for (int i = 0; i < t.Count; i += 3) { var c = Vector3.Cross(p[t[i + 1]] - p[t[i]], p[t[i + 2]] - p[t[i]]); n[t[i]] += c; n[t[i + 1]] += c; n[t[i + 2]] += c; } for (int i = 0; i < n.Length; i++) n[i] = n[i].normalized; return n; }
        static Color Shade(ClothesMaker m, Vector3 n, Color c) { float f = .45f + .55f * Mathf.Abs(Vector3.Dot(n, (m.k.root.rotation * new Vector3(.35f, .45f, .82f)).normalized)); return new Color(c.r * f, c.g * f, c.b * f); }
    }
}
