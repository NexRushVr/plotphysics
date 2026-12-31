using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace NexRush.PlotPhysics
{
    [CustomEditor(typeof(PlotPhysics))]
    internal class Inspector : Editor
    {
        /// <summary>The text that the test page copies.</summary>
        [Serializable] class Recipe { public int recipe; public float size_ml = -1, softness = -1, damping = -1, strength = -1, side_scale = -1, forward_scale = -1; public string support = ""; }

        Skeleton found; PresetChoice preset; BuildError problem; bool made; string note; bool noteBad; float offered; bool tuning, stale = true, shareSize = true;

        // Reading the skin of a large avatar takes a moment, so it is done after a change and not on every repaint.
        void OnEnable() { EditorApplication.hierarchyChanged += Stale; Undo.undoRedoPerformed += Stale; }
        void OnDisable() { EditorApplication.hierarchyChanged -= Stale; Undo.undoRedoPerformed -= Stale; }
        void Stale() { stale = true; Repaint(); }

        public override void OnInspectorGUI()
        {
            var s = (PlotPhysics)target; serializedObject.Update();
            if (stale) { Look(s); stale = false; }

            Info(ToolInfo.Subtitle + ".");
            Check("adultConfirmed", "This character is an adult", "Needed before anything is built. The motion data describes adult bodies.");
            EditorGUILayout.Space();
            Bone("leftBone", "Left bone (empty = automatic)", 0); Bone("rightBone", "Right bone (empty = automatic)", 1);
            if (found != null) Info("Bones " + found.found + ". " + found.layout + " " + found.sharing);
            EditorGUILayout.Space();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("sizeMl"), new GUIContent("Size (mL per side)", "Volume of one breast on a body 1.70 m tall. The tool scales it to this avatar."));
            var sup = serializedObject.FindProperty("support"); sup.enumValueIndex = EditorGUILayout.Popup("What is worn", sup.enumValueIndex, Enum.GetValues(typeof(Support)).Cast<Support>().Select(x => SetupText.Worn(x)).ToArray());
            var st = serializedObject.FindProperty("strength"); st.floatValue = EditorGUILayout.Slider(new GUIContent("Strength (%)", "100% is true to life."), st.floatValue * 100, 0, 200) / 100;
            if (preset != null) EditorGUILayout.HelpBox(preset.text, preset.clamped ? MessageType.Warning : MessageType.None);
            if (GUILayout.Button(new GUIContent("Open the step-by-step window", "The same settings with pictures, in four steps."))) SetupWindow.Open(s.gameObject);
            SetupReport.Button(s.gameObject);
            var butt = s.GetComponent<PlotPhysicsButt>();
            EditorGUILayout.LabelField(SetupText.ButtLabel(SetupText.Japanese), butt ? butt.size.ToString() : SetupText.Japanese ? "オフ" : "Off");
            if (butt && butt.support != ButtSupport.NothingTight)
                EditorGUILayout.HelpBox(new Problem("butt_support_ignored").Sentence(SetupText.Japanese), MessageType.Info);
            if (GUILayout.Button(SetupText.Japanese ? SetupText.ButtJapanese + "を設定" : "Set up " + SetupText.ButtEnglish)) SetupWindow.Open(s.gameObject, 2);
            bool japanese = SetupText.Japanese;
            string Label(string key, params object[] args) => SetupText.Get(key, japanese, args);
            shareSize = EditorGUILayout.ToggleLeft(Label("share_size", s.sizeMl.ToString("0")), shareSize);
            if (GUILayout.Button(new GUIContent(Label("share_copy"), Label("share_tip"))))
            { serializedObject.ApplyModifiedProperties(); SetupReport.Clipboard(ShareLink.Write(s, shareSize)); note = Label("share_copied"); noteBad = false; offered = 0; }
            if (GUILayout.Button(new GUIContent(Label("share_see"), Label("share_tip"))))
            { serializedObject.ApplyModifiedProperties(); Application.OpenURL(ShareLink.Write(s, shareSize)); }
            if (GUILayout.Button(new GUIContent("Paste recipe", "Fills in the settings you copied from the test page.")))
            {
                string text = SetupReport.Copied();
                ShareLink share = null;
                try { share = ShareLink.TryRead(text); } catch (Problem) { } // Paste reports the error in the inspector
                serializedObject.ApplyModifiedProperties();
                if (share != null && share.HasButt && !butt)
                {
                    SetupWindow.Open(s.gameObject, 2);
                    EditorWindow.GetWindow<SetupWindow>().PasteButtLink(text);
                }
                else
                {
                    Undo.RecordObject(s, "Paste recipe");
                    noteBad = !Paste(s, text, out note, out offered);
                    EditorUtility.SetDirty(s);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(s);
                    serializedObject.Update();
                    stale = true;
                }
            }
            if (note != null) EditorGUILayout.HelpBox(note, noteBad ? MessageType.Error : MessageType.Info);
            if (note != null && offered > 0 && GUILayout.Button("Use " + offered.ToString("0") + " mL from the recipe")) { serializedObject.FindProperty("sizeMl").floatValue = offered; note = "Size: " + s.sizeMl.ToString("0") + " > " + offered.ToString("0") + " mL."; offered = 0; }
            EditorGUILayout.Space();
            Check("light", SetupText.Get("light", SetupText.Japanese), SetupText.Get("light_tip", SetupText.Japanese));
            Check("slider", "In-game dial", "A dial in your avatar's menu. Middle = the settings here, down = still, up = softest.");
            if (s.slider)
            {
                EditorGUI.indentLevel++; Check("softnessDial", "Second dial for softness", "Then one dial is strength (full = the settings here) and one is softness."); EditorGUI.indentLevel--;
                var d = s.GetComponent<VRCAvatarDescriptor>(); if (d) Info("Uses " + Expressions.Bits(s) + " bits of synced parameters. This avatar uses " + Expressions.Used(d) + " of 256 without it."); var over = d ? Expressions.OverLimit(d) : null; if (over != null) EditorGUILayout.HelpBox(over.Message, MessageType.Warning);
            }
            EditorGUILayout.PropertyField(serializedObject.FindProperty("clothes"), new GUIContent("Clothes that change the support", "While one of these garments is switched on, its support counts instead of the support above, also if it is softer. If several are on, the firmest one wins. Works with any menu or tool that switches the object."), true);
            if (found != null && GUILayout.Button(new GUIContent("Look for clothes on the chest", "Adds garments that cover the chest and seem to hold it, a guess from their names. Check the support of each one."))) { serializedObject.ApplyModifiedProperties(); Undo.RecordObject(s, "Add clothes"); foreach (var g in Clothes.Suggest(found)) if (g.support != Support.None && s.clothes.All(c => c.item != g.item)) s.clothes.Add(g); EditorUtility.SetDirty(s); PrefabUtility.RecordPrefabInstancePropertyModifications(s); serializedObject.Update(); stale = true; }
            int linked = Clothes.Used(s).Count; if (linked > 0) Info(linked + " garment(s) change the support. With all of them off it is \"" + Presets.Label(s.support) + "\". No synced parameters; " + (linked + Clothes.Levels(s).Length) + " contacts."); else if (s.clothes.Count > 0) Info("All of these give the same support as \"" + Presets.Label(s.support) + "\", so nothing changes. Choose the support without clothes above.");
            Check("touch", "React to hands", "It gives way when a hand bumps into it. Settings of the PhysBones it replaces are kept.");
            if (s.touch && !s.light && found != null && found.ShortTouch != null) EditorGUILayout.HelpBox(found.ShortTouch, MessageType.Warning);
            Check("armSwing", "Follow arm swing", "Adds the small pull of swinging arms. Costs 3 to 5 more constraints."); if (s.armSwing && found != null && !found.Arms) Info(found.NoArms);
            if (tuning = EditorGUILayout.Foldout(tuning, "Fine tuning", true))
            {
                EditorGUI.indentLevel++;
                foreach (var f in new[] { new[] { "softness", "Softness", "1 = average tissue, 2 = twice as soft." }, new[] { "sideScale", "Side to side", "1 = true to life." }, new[] { "forwardScale", "Forward and back", "1 = true to life." }, new[] { "bodyHeight", "Body height (m)", "0 = worked out from the view position." } })
                    EditorGUILayout.PropertyField(serializedObject.FindProperty(f[0]), new GUIContent(f[1], f[2]));
                if (found != null && found.heightGuessed) Info("Height from the view position: " + found.height.ToString("0.00") + " m.");
                EditorGUILayout.PropertyField(serializedObject.FindProperty("extraBones"), new GUIContent("Extra bones"), true);
                EditorGUI.indentLevel--;
            }
            if (serializedObject.ApplyModifiedProperties()) stale = true;

            if (found != null)
            {
                List("These PhysBones are replaced on the uploaded copy. Your scene keeps them.", found.remove); List("These PhysBones will skip the chest on the uploaded copy.", found.exclude); List("These PhysBones hang below the chest bones and stay as they are.", found.keep);
            }
            if (found != null && found.Rivals != null) EditorGUILayout.HelpBox(found.Rivals, MessageType.Warning);
            if (problem != null)
            {
                EditorGUILayout.HelpBox(problem.Message, MessageType.Error);
                if (problem.left && GUILayout.Button("Use \"" + problem.left.name + "\" and \"" + problem.right.name + "\"")) { Undo.RecordObject(s, "Pick bones"); s.leftBone = problem.left; s.rightBone = problem.right; EditorUtility.SetDirty(s); PrefabUtility.RecordPrefabInstancePropertyModifications(s); stale = true; }
            }
            else EditorGUILayout.HelpBox((made ? "This avatar has no chest bones of its own. They are made on the uploaded copy.\n" : "") + "Ready. Upload as usual, or press Play to see it. Nothing in your scene is changed.", MessageType.Info);
        }

        void Look(PlotPhysics s)
        {
            found = null; preset = null; problem = null; made = false;
            if (FinishedCopy.IsMarked(s.gameObject)) { problem = new BuildError(new Problem("finished_copy").Sentence(SetupText.Japanese), "finished_copy"); return; }
            var butt = s.GetComponent<PlotPhysicsButt>();
            if (butt && !butt.chest)
            {
                try
                {
                    if (!s.adultConfirmed) throw new Problem("adult_not_confirmed");
                    var descriptor = s.GetComponent<VRCAvatarDescriptor>();
                    if (!descriptor) throw new Problem("component_not_on_root");
                    ButtRig.Read(s, descriptor);
                    ButtRig.Choice(butt);
                    ButtRig.CheckDial(butt, descriptor);
                    Builder.CheckSdk();
                }
                catch (Problem p) { problem = new BuildError(p.Sentence(SetupText.Japanese), p.code); }
                catch (BuildError e) { problem = e; }
                return;
            }
            try { preset = Presets.Pick(s.sizeMl, s.support, s.softness, s.damping); } catch (BuildError e) { problem = e; }
            try { found = Skeleton.Read(s); } catch (BuildError e) { if (WeightBuilder.Makes(s, e)) made = true; else problem = e; }
            if (!s.adultConfirmed) { if (problem == null) problem = new BuildError(Builder.Adult, "adult_not_confirmed"); return; }
            if (problem != null) return;
            try
            {
                Builder.Check(s); if (s.transform.root.GetComponentsInChildren<PlotPhysics>(true).Count(c => c.GetComponentInParent<VRCAvatarDescriptor>() == s.GetComponent<VRCAvatarDescriptor>()) > 1) throw new BuildError("There is more than one " + ToolInfo.Name + " component on this avatar. Keep one, on the root object.", "several_components");
                string full = Expressions.HasDial(s) ? Expressions.Full(s, s.GetComponent<VRCAvatarDescriptor>()) : null; if (full != null && !Expressions.CanCompress) throw new BuildError(full, "parameters_full");
            }
            catch (BuildError e) { problem = e; }
        }

        void Bone(string field, string label, int side)
        {
            var p = serializedObject.FindProperty(field); EditorGUILayout.PropertyField(p, new GUIContent(label, "Left and right as the avatar sees it."));
            if (!p.objectReferenceValue && found != null) { EditorGUI.indentLevel++; EditorGUILayout.LabelField(" ", "automatic: " + found.main[side].name, EditorStyles.miniLabel); EditorGUI.indentLevel--; }
        }
        void Check(string field, string label, string tip) { var p = serializedObject.FindProperty(field); p.boolValue = EditorGUILayout.ToggleLeft(new GUIContent(label, tip), p.boolValue); }
        static void Info(string t) { EditorGUILayout.LabelField(t, EditorStyles.wordWrappedMiniLabel); }
        static void List(string title, List<VRC.SDK3.Dynamics.PhysBone.Components.VRCPhysBone> l)
        {
            if (l.Count == 0) return; Info(title); using (new EditorGUI.DisabledScope(true)) foreach (var p in l) EditorGUILayout.ObjectField(p, typeof(Component), true);
        }

        /// <summary>Reads a recipe. Keys that are missing keep their value. Nothing changes if any value makes no sense. The message names everything that changed. A size that is not the one a new component starts with stays, and offered is then the size of the recipe.</summary>
        public static bool Paste(PlotPhysics s, string text, out string message, out float offered)
        {
            offered = 0;
            try
            {
                var link = ShareLink.TryRead(text);
                if (link != null)
                {
                    var hipSettings = ButtSettings.From(s.GetComponent<PlotPhysicsButt>());
                    if (link.HasButt && hipSettings == null) throw new Problem("butt_link_confirmation");
                    var ja = SetupText.Japanese;
                    string Text(string key, params object[] values) => SetupText.Get(key, ja, values);
                    var shareChanges = new List<string>();
                    foreach (var setting in Setting.All.Where(x => x.group == "recipe"))
                    {
                        var value = link.Value(setting);
                        if (value == null) continue;
                        if (setting.key == "size_ml" && Mathf.Abs(s.sizeMl / ToolInfo.DefaultSize - 1) > .001f)
                        { if (Mathf.Abs((float)value / s.sizeMl - 1) > .005f) offered = (float)value; continue; }
                        var before = setting.get(s);
                        if (!Setting.Same(before, value))
                        {
                            string label = setting.key == "size_ml" ? "size" : setting.key == "side_scale" ? "side" : setting.key == "forward_scale" ? "forward" : setting.key;
                            object Show(object item) => item is string support ? Text("support_" + support) : item;
                            shareChanges.Add(Text("pasted_line", Text(label), Show(before), Show(value)));
                        }
                        setting.set(s, value);
                    }
                    bool oldButtSupport = link.HasLegacyButtSupport || link.HasButt && hipSettings.support != ButtSupport.NothingTight;
                    Problem feelNote = null;
                    if (link.HasButt)
                    {
                        var next = link.Butt(hipSettings);
                        feelNote = next.FeelNote;
                        next.support = ButtSupport.NothingTight;
                        if (next.Json().ToString() != hipSettings.Json().ToString())
                        {
                            ButtSettings.Write(s.gameObject, next, true);
                            shareChanges.Add(Text("butt_link_title"));
                        }
                    }
                    message = shareChanges.Count == 0 ? Text("pasted_same") : Text("pasted") + "\n" + string.Join("\n", shareChanges);
                    if (feelNote != null) message += "\n" + feelNote.Sentence(ja);
                    if (oldButtSupport) message += "\n" + new Problem("butt_support_ignored").Sentence(ja);
                    if (offered > 0) message += "\n" + Text("pasted_size", s.sizeMl.ToString("0"), offered.ToString("0"));
                    if (link.By != null) message += "\n" + SetupText.Get("share_by", ja, link.By);
                    if (link.Warning != null) message += "\n" + link.Warning.Sentence(ja) + " " + link.Warning.Fix(ja);
                    return true;
                }
            }
            catch (Problem p) { message = p.Sentence(SetupText.Japanese) + " " + p.Fix(SetupText.Japanese); return false; }
            Recipe r = null; try { r = JsonUtility.FromJson<Recipe>((text ?? "").Trim()); } catch (ArgumentException) { }
            if (r == null || r.recipe == 0) { message = "The clipboard does not hold a recipe. Press \"Copy recipe\" on the test page first."; return false; }
            if (r.recipe != 1) { message = "This recipe is newer than this version of " + ToolInfo.Name + ". Update the tool."; return false; }
            int sup = r.support == "" ? (int)s.support : Array.IndexOf(Presets.Keys, r.support);
            if (sup < 0) { message = "The recipe has an unknown support: \"" + r.support + "\"."; return false; }
            bool Bad(float v, float lo, float hi) { return v != -1 && !(v >= lo && v <= hi); }
            if (Bad(r.size_ml, 20, 5000) || Bad(r.softness, 0.2f, 5) || Bad(r.damping, 0.1f, 10) || Bad(r.strength, 0, 5) || Bad(r.side_scale, 0, 5) || Bad(r.forward_scale, 0, 5)) { message = "The recipe has a number that is out of range. Copy it again from the test page."; return false; }
            float Or(float v, float old) { return v == -1 ? old : v; }
            var was = new[] { s.sizeMl, s.softness, s.damping, s.strength * 100, s.sideScale * 100, s.forwardScale * 100 }; var worn = s.support; bool own = Mathf.Abs(s.sizeMl / ToolInfo.DefaultSize - 1) > 0.001f; if (own && r.size_ml != -1 && Mathf.Abs(r.size_ml / s.sizeMl - 1) > 0.005f) offered = r.size_ml;
            if (offered == 0) s.sizeMl = Or(r.size_ml, s.sizeMl); s.support = (Support)sup; s.softness = Or(r.softness, s.softness); s.damping = Or(r.damping, s.damping); s.strength = Or(r.strength, s.strength); s.sideScale = Or(r.side_scale, s.sideScale); s.forwardScale = Or(r.forward_scale, s.forwardScale);
            var now = new[] { s.sizeMl, s.softness, s.damping, s.strength * 100, s.sideScale * 100, s.forwardScale * 100 }; var names = new[] { "size (mL)", "softness", "damping", "strength (%)", "side to side (%)", "forward and back (%)" };
            var changes = Enumerable.Range(0, now.Length).Where(i => Mathf.Abs(now[i] - was[i]) > 0.005f).Select(i => names[i] + " " + was[i].ToString(i == 1 || i == 2 ? "0.##" : "0") + " > " + now[i].ToString(i == 1 || i == 2 ? "0.##" : "0")).ToList(); if (s.support != worn) changes.Insert(0, Presets.Label(worn) + " > " + Presets.Label(s.support));
            message = (changes.Count == 0 ? "Recipe pasted. Nothing changed, you had the same values." : "Recipe pasted. It changed: " + string.Join(", ", changes) + ".") + (offered > 0 ? " Your size stays " + s.sizeMl.ToString("0") + " mL. The recipe was made with " + offered.ToString("0") + " mL." : ""); return true;
        }
    }
}
