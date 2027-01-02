using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.Components;

namespace NexRush.PlotPhysics
{
    /// <summary>
    /// The same four steps as the JSON commands, for a person: check, size, feel, ready. The window only collects answers. Everything that looks at the avatar or changes it is a call to Api
    /// with the JSON text that a script would send, so both ways give the same result.
    /// </summary>
    public class SetupWindow : EditorWindow
    {
        const string Menu = "Tools/" + ToolInfo.Name + "/Set up my avatar";

        [SerializeField] GameObject avatar; [SerializeField] string avatarPath = "", choices = ""; [SerializeField] int step; [SerializeField] float height; [SerializeField] bool adult, japanese, playing, ownSize, showChest; [SerializeField] Vector3 aim; [SerializeField] Quaternion aimTurn; [SerializeField] float aimSize;      // ownSize: measured or set by hand, so a recipe does not replace it without asking
        [FormerlySerializedAs("hipsDraft"), SerializeField] string buttDraft;
        [FormerlySerializedAs("editHips"), SerializeField] bool editButt;
        JsonObject settings; ScrollView body; VisualElement page; Button back, next; readonly List<Button> tabs = new List<Button>(); string heightFrom = "view_position"; Problem heightBad; Answer measured; SliderInt size; ObjectField field; VisualElement notYet; List<string[]> worn; bool more, shareSize = true; Vector3 homeAt; Quaternion homeTurn; string move = ""; int wait; float offered; readonly List<string> pasted = new List<string>();

        [MenuItem(Menu)] static void OpenMenu() { Open(null); }
        /// <summary>Opens the window, for one avatar or for the one that is selected.</summary>
        public static void Open(GameObject avatar)
        {
            var w = GetWindow<SetupWindow>(); w.titleContent = new GUIContent(ToolInfo.Name); w.minSize = new Vector2(300, 320); w.Show();
            var pick = avatar ? avatar.GetComponentInParent<VRCAvatarDescriptor>() : Selection.activeGameObject ? Selection.activeGameObject.GetComponentInParent<VRCAvatarDescriptor>() : null; if (pick) w.Choose(pick.gameObject);
        }
        /// <summary>The same, at one of the four steps (0 to 3).</summary>
        internal static void Open(GameObject avatar, int step) { Open(avatar); var w = GetWindow<SetupWindow>(); w.step = step; if (w.page != null) w.Draw(); }

        string T(string key, params object[] args) { return SetupText.Get(key, japanese, args); }
        static string N(double v, string format = "0") { return v.ToString(format, CultureInfo.InvariantCulture); }

        // ---- the answers so far, kept as the JSON that is sent ----
        void Normal() { worn = null; settings = Request.Settings(s => s.normal); }
        JsonObject Group(string key) { return (JsonObject)settings[Setting.All.First(s => s.key == key).group]; }
        float Number(string key) { return Convert.ToSingle(Group(key)[key]); }
        bool On(string key) { return (bool)Group(key)[key]; }
        string Word(string key) { return (string)Group(key)[key]; }
        void Set(string key, object value) { Group(key)[key] = value; choices = settings.ToString(); NotYet(); }
        /// <summary>What the window sends. A script that sends the same text gets the same result.</summary>
        internal string RequestText() { var o = new JsonObject { { "schema", Api.Schema } }; if (adult) o.Add("adult_confirmed", true); o.Add("recipe", settings["recipe"]); o.Add("options", settings["options"]); if (editButt) o.Add("butt", buttDraft == null || buttDraft == "" ? null : Json.Read(buttDraft)); return o.ToString(); }
        Answer Ask(string command, bool withSettings = true) { if (Here()) return Api.Do(command, withSettings ? RequestText() : null, avatar); var a = new Answer(command); a.problems.Add(new Problem("avatar_not_found")); return a; }

        /// <summary>False when the avatar is gone, for example because another scene was opened. The choice and the adult box are then forgotten, because they belong to that one character.</summary>
        bool Here()
        {
            if (avatar) return true; if (avatarPath == "") return false;
            if (playing) { var same = Avatars().Where(d => Names.Path(d.transform, null) == avatarPath).ToArray(); if (same.Length == 1) avatar = same[0].gameObject; if (avatar) return true; if (EditorApplication.isPlayingOrWillChangePlaymode) return false; }   // Play mode makes new objects of the same scene
            Choose(null); return false;
        }
        void OnHierarchyChange() { if (!avatar && avatarPath != "" && page != null) Draw(); }

        internal void Choose(GameObject g)
        {
            avatar = g; hipReading = null; hipCustomFeel = false; showHipOutline = false; buttDraft = null; editButt = false; adult = false; measured = null; height = 0; Ghost.Hide(); Ghost.UpCm = Ghost.ForwardCm = 0; Normal(); step = 0; avatarPath = ""; ownSize = false;
            if (g) { avatarPath = Names.Path(g.transform, null); Load(Api.Do("inspect", null, g)); } choices = settings.ToString(); if (page != null) Draw();
        }
        /// <summary>An avatar that has the component already starts with its settings.</summary>
        void Load(Answer a)
        {
            var c = a.body["installed"] as JsonObject; if (c == null) return; adult = (bool)c["adult_confirmed"]; buttDraft = c["butt"]?.ToString(); editButt = buttDraft != null;
            var savedButt = avatar.GetComponent<PlotPhysicsButt>();
            if (savedButt && savedButt.buttRigRevision >= ButtRig.CurrentRevision) buttDraft = ButtSettings.From(savedButt).Draft();
            foreach (var s in Setting.All) ((JsonObject)settings[s.group])[s.key] = ((JsonObject)c[s.group])[s.key]; worn = null; ownSize = Mathf.Abs(Number("size_ml") / ToolInfo.DefaultSize - 1) > 0.001f;
        }

        // ---- frame ----
        void OnEnable()
        {
            japanese = SetupText.Japanese;
            settings = null; if (choices != "") try { settings = Json.Read(choices) as JsonObject; } catch (FormatException) { } if (settings == null) Normal();
            SceneView.duringSceneGui += DrawHipOutline; Undo.undoRedoPerformed += Again; EditorApplication.playModeStateChanged += PlayChanged; EditorApplication.update += Move;
        }
        void OnDisable() { SceneView.duringSceneGui -= DrawHipOutline; Undo.undoRedoPerformed -= Again; EditorApplication.playModeStateChanged -= PlayChanged; EditorApplication.update -= Move; Ghost.Hide(); }
        void Again() { if (page != null) Draw(); }
        void PlayChanged(PlayModeStateChange s) { move = ""; if (s == PlayModeStateChange.ExitingEditMode) playing = true; if (s == PlayModeStateChange.EnteredPlayMode && showChest) { showChest = false; wait = 4; } if (s == PlayModeStateChange.EnteredEditMode || s == PlayModeStateChange.EnteredPlayMode) Again(); if (s == PlayModeStateChange.EnteredEditMode) playing = false; }

        internal static StyleSheet Style(EditorWindow w) { return AssetDatabase.LoadAssetAtPath<StyleSheet>(Path.GetDirectoryName(AssetDatabase.GetAssetPath(MonoScript.FromScriptableObject(w))) + "/SetupWindow.uss"); }   // the file next to the scripts

        public void CreateGUI()
        {
            rootVisualElement.Clear(); var root = Add(rootVisualElement, "pp-root"); root.EnableInClassList("pp-ja", japanese); var style = Style(this); if (style) root.styleSheets.Add(style); tabs.Clear();
            if (!avatar && avatarPath == "") { var all = Avatars(); if (all.Length == 1) { avatar = all[0].gameObject; avatarPath = Names.Path(avatar.transform, null); Load(Api.Do("inspect", null, avatar)); choices = settings.ToString(); } }
            var head = Add(root, "pp-head"); var top = Add(head, "pp-row pp-spread"); top.style.flexWrap = Wrap.NoWrap; top.Add(Styled(new Label(T("title")), "pp-title"));
            var language = Styled(new DropdownField(new List<string> { "English", "日本語" }, japanese ? 1 : 0) { tooltip = "Language / 言語" }, "pp-language"); language.RegisterValueChangedCallback(e => { japanese = e.newValue != "English"; SetupText.Japanese = japanese; CreateGUI(); }); top.Add(language);
            Text(head, T("intro"), "pp-small");
            field = new ObjectField(T("avatar")) { objectType = typeof(VRCAvatarDescriptor), allowSceneObjects = true, tooltip = T("avatar_tip"), name = "avatar" }; field.SetValueWithoutNotify(avatar ? avatar.GetComponent<VRCAvatarDescriptor>() : null); field.RegisterValueChangedCallback(e => Choose(e.newValue ? ((Component)e.newValue).gameObject : null)); head.Add(field);
            var bar = Add(head, "pp-steps"); for (int i = 0; i < 4; i++) { int n = i; var b = Styled(new Button(() => Go(n)) { text = T("step" + (n + 1)) }, "pp-step"); tabs.Add(b); bar.Add(b); }
            if (StalePlan("Library")) root.Add(new HelpBox(T("stale_plan"), HelpBoxMessageType.Warning) { name = "stale_plan" });
            body = Styled(new ScrollView(ScrollViewMode.Vertical), "pp-body"); root.Add(body); page = Add(body, "pp-page"); page.RegisterCallback<FocusInEvent>(e => { if (e.target is VisualElement) body.ScrollTo((VisualElement)e.target); });   // the keyboard never leaves the visible part
            notYet = Add(root, "pp-foot pp-notyet"); notYet.name = "not_yet_strip"; Text(notYet, T("not_yet")); Press(notYet, T("update"), () => { var r = Ask("apply"); Go(3); if (r.Ok) ReadyStep(T("done"), null); }, null, "update_now"); var foot = Add(root, "pp-foot"); foot.Add(back = new Button(() => Go(step - 1)) { text = T("back") }); foot.Add(next = new Button(() => Go(step + 1)) { text = T("next") }); Draw();
        }
        /// <summary>The runtime assembly is called PlotPhysics.Runtime in the .unitypackage and in 0.1.0-beta.1, and NexRush.PlotPhysics.Runtime in the package for VCC and ALCOM. While Unity's plan for player builds names one of them and its file is gone, the next upload stands still at "Compiling Scripts". This only looks. Unity makes a new plan by itself once the folder Library/Bee is gone.</summary>
        internal static bool StalePlan(string library)
        {
            try { var gone = new[] { "", "NexRush." }.Select(x => "ScriptAssemblies/" + x + "PlotPhysics.Runtime.dll").Where(x => !File.Exists(library + "/" + x)).ToArray(); return Directory.GetFiles(library + "/Bee", "*P.dag.json").Select(File.ReadAllText).Any(plan => gone.Any(plan.Contains)); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; }
        }

        internal static VRCAvatarDescriptor[] Avatars() { return Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Where(s => s.isLoaded).SelectMany(s => s.GetRootGameObjects()).SelectMany(g => g.GetComponentsInChildren<VRCAvatarDescriptor>(true)).ToArray(); }

        /// <summary>Whether the avatar has the component, but with other values than the ones chosen here.</summary>
        bool Differs()
        {
            var c = avatar ? avatar.GetComponent<PlotPhysics>() : null; if (!c) return false; if (adult && !c.adultConfirmed) return true;
            try
            {
                var r = Request.Read(RequestText());
                var butt = c.GetComponent<PlotPhysicsButt>();
                return !c.chestDepth && Api.SetChestDepth(r, butt) ||
                    r.hasButt && ButtSettings.From(butt)?.Json().ToString() != r.butt?.Json().ToString() ||
                    Setting.All.Any(s => r.values[s.key] != null && !Setting.Same(s.get(c), r.values[s.key]));
            }
            catch (Problem) { return true; }
        }
        /// <summary>In steps 1 to 3, a line with a button as long as the avatar still has the old values. Step 4 says it at the top.</summary>
        void NotYet() { if (notYet != null) notYet.style.display = step < 3 && !EditorApplication.isPlaying && Differs() ? DisplayStyle.Flex : DisplayStyle.None; }

        internal void Go(int to) { step = Mathf.Clamp(to, 0, 3); body.scrollOffset = Vector2.zero; Draw(); }

        void Draw()
        {
            Here(); page.Clear(); if (field != null) field.SetValueWithoutNotify(avatar ? avatar.GetComponent<VRCAvatarDescriptor>() : null); size = null; bool play = EditorApplication.isPlaying; if (step != 1 || play || !avatar) Ghost.Hide(); for (int i = 0; i < 4; i++) { tabs[i].EnableInClassList("pp-step--now", i == step); tabs[i].SetEnabled(avatar && !play); }
            NotYet(); back.SetEnabled(step > 0 && !play); next.SetEnabled(avatar && step < 3 && !play);
            if (!avatar) { page.Add(new HelpBox(T("no_avatar"), HelpBoxMessageType.Info)); return; }
            if (play) Play(); else if (step == 0) CheckStep(); else if (step == 1) SizeStep(); else if (step == 2) FeelStep(); else ReadyStep();
        }

        // ---- small parts ----
        static T1 Styled<T1>(T1 e, string classes) where T1 : VisualElement { foreach (var c in classes.Split(' ')) e.AddToClassList(c); return e; }
        static VisualElement Add(VisualElement parent, string classes) { var e = Styled(new VisualElement(), classes); parent.Add(e); return e; }
        static Label Text(VisualElement p, string text, string classes = "pp-text", string tip = null) { var l = Styled(new Label(text) { tooltip = tip }, classes); p.Add(l); return l; }
        static Button Press(VisualElement p, string text, Action action, string tip = null, string name = null) { var b = new Button(action) { text = text, tooltip = tip, name = name }; p.Add(b); return b; }
        /// <summary>The end of every step: what to try, and the text for a problem report.</summary>
        void Wrong(string text) { var f = new Foldout { text = T("wrong"), value = false, name = "wrong" }; page.Add(f); Text(f, T(text)); SetupReport.Add(f, japanese, () => SetupReport.Text(avatar, RequestText(), measured)); }
        void Switch(VisualElement p, string key, string text, string tip, Action<bool> after = null) { var t = new Toggle { text = T(text), value = On(key), name = key }; p.Add(t); Text(p, T(tip), "pp-small"); t.RegisterValueChangedCallback(e => { Set(key, e.newValue); if (after != null) after(e.newValue); }); }
        void Percent(VisualElement p, string key, string text, string tip, float max) { var f = new Slider(T(text), 0, max) { value = Mathf.Round(Number(key) * 1000) / 10, showInputField = true, name = key }; p.Add(f); Text(p, T(tip), "pp-small"); f.RegisterValueChangedCallback(e => Set(key, Mathf.Round(e.newValue) / 100)); }

        void Tell(VisualElement p, IEnumerable<Problem> list)
        {
            foreach (var x in list)
            {
                p.Add(new HelpBox((x.Sentence(japanese) + "\n" + SetupText.Fix(x, japanese)), x.Stops ? HelpBoxMessageType.Error : HelpBoxMessageType.Warning) { name = x.code });
                if (x.more.Has("suggested_left_bone")) { string l = (string)x.more["suggested_left_bone"], r = (string)x.more["suggested_right_bone"]; Press(p, T("use_pair", Last(l), Last(r)), () => { Set("left_bone", l); Set("right_bone", r); Draw(); }, l + "\n" + r, "use_pair"); }
                int at = StepOf(x.code, step); if (at != step) Press(p, T("go_step", at + 1), () => Go(at), null, "go_step");
            }
        }
        /// <summary>The step where a problem can be solved (0 to 3), or "other".</summary>
        internal static int StepOf(string code, int other) { return code == "adult_not_confirmed" || code.StartsWith("weights_") || code.StartsWith("bone") || code == "same_bone" ? 0 : code.StartsWith("height_") ? 1 : code == "parameters_full" || code == "fx_not_supported" ? 2 : other; }
        /// <summary>Notes about the whole scene or avatar. They matter when it is saved and uploaded, so step 4 shows them.</summary>
        static bool ForLater(Problem p) { return p.code == "scene_parts_missing" || p.code == "synced_bits_over_limit"; }
        static string Last(string path) { return path.Substring(path.LastIndexOf('/') + 1); }

        // ---- step 1 ----
        void CheckStep()
        {
            Text(page, T("check_what")); var yes = new Toggle { text = T("adult"), value = adult, name = "adult" }; page.Add(yes); Text(page, T("adult_why"), "pp-small");
            var butt = CurrentButt();
            if (butt != null && !butt.chest)
            {
                yes.RegisterValueChangedCallback(e => { adult = e.newValue; NotYet(); });
                using (var trial = new Trial(avatar))
                {
                    try
                    {
                        var bones = ButtRig.Read(trial.component, trial.copy.GetComponent<VRCAvatarDescriptor>());
                        Text(page, string.Join(" / ", bones.main.Select(bone => bone.name)));
                    }
                    catch (Problem p) { Tell(page, new[] { p }); }
                }
                Press(page, japanese ? SetupText.ButtJapanese + "を設定" : "Set up " + SetupText.ButtEnglish, () => Go(2));
                return;
            }
            Text(page, T("found"), "pp-group"); var a = Ask("inspect"); var chest = a.body["chest"] as JsonObject; HelpBox good = null; Look(a); if (chest != null) page.Add(good = new HelpBox(T(adult ? "looks_good" : "looks_good_tick"), HelpBoxMessageType.Info) { name = "looks_good" });
            yes.RegisterValueChangedCallback(e => { adult = e.newValue; NotYet(); if (chest == null) { Draw(); return; } if (good != null) good.text = T(adult ? "looks_good" : "looks_good_tick"); }); Tell(page, a.problems.Where(p => !ForLater(p))); Bone("left_bone", chest); Bone("right_bone", chest);
            if (chest != null)
            {
                var old = (string[])chest["physbones_replaced"]; var f = new Foldout { text = T("details"), value = false, name = "details" }; page.Add(f); Text(f, T("bones") + ": " + T("layout_" + chest["layout"])); Text(f, T("bones_tip"), "pp-small"); Text(f, old.Length > 0 ? T("replaced", old.Length) : T("replaced_none")); Text(f, T("physbone_tip"), "pp-small");
                foreach (var path in old) { string q = path; f.Add(Styled(new Button(() => { var t = Names.Bone(q, avatar.transform); EditorGUIUtility.PingObject(t); Selection.activeTransform = t; }) { text = Last(path), tooltip = path }, "pp-link")); }
            }
            Weights(a); Wrong("wrong_check"); Press(page, T("look_again"), Draw);
        }
        /// <summary>What the check of the skin weights says, and what can be done about it. It only informs: Smooth body weight painting are a component of their own.</summary>
        void Weights(Answer a)
        {
            var w = a.weights; var on = a.body.Has("better_weights") ? a.body["better_weights"] as JsonObject : null; if (w == null && on == null) return; Text(page, w != null ? w.Title(japanese) : T("weights"), "pp-group").name = "weights_title"; if (w != null) Text(page, WeightCheck.Text(w, japanese).Substring(w.Title(japanese).Length + 1).Trim()).name = "weights";
            double amount = on != null ? Convert.ToDouble(on["amount"]) : 0; bool none = w != null && w.reason == "no_bones"; string more = none && on != null && (bool)on["add_chest_bones"] ? T(a.body["chest"] != null ? "weights_made" : "weights_bones", ToolInfo.Name) : amount > 0 ? T("weights_on", N(amount * 100)) : w == null || w.verdict == WeightCheck.Unknown ? "" : w.verdict == WeightCheck.Fine ? T("weights_fine") : T(none ? "weights_bones" : "weights_help", ToolInfo.Name); if (more != "") Text(page, more).name = "weights_more";
        }
        /// <summary>Remembers which body height is used and where it came from.</summary>
        void Look(Answer a) { var chest = a.body["chest"] as JsonObject; heightBad = a.problems.FirstOrDefault(p => p.code == "height_unknown"); height = chest != null ? Convert.ToSingle(chest["body_height_m"]) : 0; if (chest != null) heightFrom = (string)chest["body_height_from"]; }
        void Bone(string key, JsonObject chest)
        {
            var f = new ObjectField(T(key)) { objectType = typeof(Transform), allowSceneObjects = true, tooltip = T("bone_tip"), name = key }; Transform now = null; try { now = Names.Bone(chest != null ? (string)chest[key] : Word(key), avatar.transform); } catch (Problem) { } f.SetValueWithoutNotify(now); page.Add(f);
            f.RegisterValueChangedCallback(e => { var t = e.newValue as Transform; if (t && (t == avatar.transform || !t.IsChildOf(avatar.transform))) { f.SetValueWithoutNotify(now); Tell(page, new[] { new Problem("bone_outside_avatar", t.name) }); return; } Set(key, Names.Path(t, avatar.transform)); Draw(); });
            Source(Word(key) != "", chest != null ? "auto" : "empty_auto", () => Set(key, ""));
        }
        /// <summary>Says who chose a value, and offers the way back to automatic.</summary>
        void Source(bool byHand, string auto, Action reset) { if (!byHand && auto != null) Text(page, T(auto), "pp-small"); if (!byHand) return; var r = Add(page, "pp-row"); Text(r, T("by_hand"), "pp-small"); Press(r, T("use_auto"), () => { reset(); Draw(); }); }

        // ---- step 2 ----
        void SizeStep()
        {
            if (height == 0) Look(Ask("inspect")); Text(page, T("size_what")); float[] sizes; try { sizes = Presets.Load().cases.Select(c => c.size_ml).Distinct().OrderBy(v => v).ToArray(); } catch (BuildError e) { Tell(page, new[] { Problems.From(e) }); Wrong("size_wrong"); return; }
            var row = Add(page, "pp-row"); Press(row, T("measure"), Measure, T("measure_tip"), "measure"); var hints = new VisualElement(); Compare(hints, row); if (!Ghost.Visible) Text(page, T("measure_tip"), "pp-small"); var says = Text(page, "", "pp-lead"); says.name = "size_says"; if (measured != null) Tell(page, measured.problems); page.Add(hints);
            int lo = Mathf.Min((int)sizes[0], Mathf.RoundToInt(Number("size_ml"))), hi = Mathf.Max(Mathf.RoundToInt(sizes[sizes.Length - 1]), Mathf.RoundToInt(Number("size_ml"))); var f = new SliderInt(T("size"), lo, hi) { value = Mathf.RoundToInt(Number("size_ml")), showInputField = true, name = "size_ml", tooltip = T("size_tip") }; page.Add(f); size = f; var like = Text(page, "", "pp-small");
            Height(); var other = new Foldout { text = T("size_more"), value = false, name = "size_more" }; page.Add(other); Text(other, T("tested")); var tested = Add(other, "pp-row"); var picks = new List<Button>(); var fine = Add(other, "");
            Action show = () =>
            {
                float v = Number("size_ml"); var m = measured != null ? measured.body["measured"] as JsonObject : null; bool fresh = m != null && Ten(m["likely_ml"]) == v;           // one whole number: the size that is set now
                says.text = (fresh ? T("size_range", N(v), N(Ten(m["low_ml"])), N(Ten(m["high_ml"]))) : T("size_plain", N(v))) + " " + T(Ghost.Visible ? "size_look" : fresh ? "size_compare" : "size_unsure");
                like.text = T("like", T(v <= 150 ? "like_150" : v <= 250 ? "like_250" : v <= 370 ? "like_370" : v <= 470 ? "like_470" : v <= 570 ? "like_600" : v <= 700 ? "like_700" : v <= 820 ? "like_800" : v <= 1100 ? "like_1100" : "like_more"));
                fine.Clear(); int at = Array.FindIndex(sizes, x => Mathf.Abs(v / x - 1) < 0.001f); for (int i = 0; i < sizes.Length; i++) picks[i].EnableInClassList("pp-pick--now", i == at); if (at < 0 || Presets.Basis(v) == "") Text(fine, at >= 0 ? T("size_exact") : T("nearest", N(sizes.OrderBy(x => Mathf.Abs(Mathf.Log(x / v))).First())), "pp-small"); if (Presets.Basis(v) != "") Text(fine, T("basis_" + Presets.Basis(v)), "pp-small"); if (height > 0) Text(fine, T("size_scaled", N(v * Math.Pow(height / 1.7, 3))), "pp-small");
            };
            foreach (float x in sizes) { float v = x; string basis = Presets.Basis(v); var b = Press(tested, N(v), () => { f.SetValueWithoutNotify(Mathf.RoundToInt(v)); Set("size_ml", v); ownSize = true; if (Ghost.Visible) Ghost.SizeMl = v; show(); }, basis == "" ? null : T("basis_" + basis)); b.name = "pick_" + N(v); b.AddToClassList("pp-pick"); picks.Add(b); }
            f.RegisterValueChangedCallback(e => { Set("size_ml", (float)e.newValue); ownSize = true; if (Ghost.Visible) Ghost.SizeMl = e.newValue; show(); }); show(); Wrong("size_wrong");
        }
        /// <summary>The body height decides how the measured size is read, so it is shown where the size is set, with its source.</summary>
        void Height()
        {
            bool you = Number("body_height_m") > 0; if (heightBad != null) Tell(page, new[] { heightBad }); else if (height > 0) Text(page, T(you || heightFrom == "you" ? "height_used_you" : "height_used_auto", N(height, "0.00")), "pp-text").name = "height_says";
            var h = new FloatField(T("height")) { value = (float)Math.Round(height > 0 ? height : Number("body_height_m"), 2), isDelayed = true, tooltip = T("height_tip"), name = "body_height_m" }; page.Add(h); Text(page, T("height_tip"), "pp-small"); Action<float> use = v => { Set("body_height_m", v); height = 0; if (measured != null) Measure(); else Draw(); };
            h.RegisterValueChangedCallback(e => use(Mathf.Clamp(e.newValue, 0, 100))); if (you) Press(page, T("use_auto"), () => use(0), null, "height_auto");
        }
        void Measure()
        {
            measured = Ask("measure"); var m = measured.body["measured"] as JsonObject; if (m != null) { Set("size_ml", Ten(m["likely_ml"])); ownSize = true; } if (Outline() == null) Ghost.Look(90); Draw();       // also without a number: then the eye is all there is
        }
        Problem Outline() { return Here() ? ApiMeasure.ShowGhost(avatar, RequestText(), Number("size_ml"), v => { if (size == null) return; int n = Mathf.RoundToInt(v); size.highValue = Mathf.Max(size.highValue, n); size.lowValue = Mathf.Min(size.lowValue, n); size.value = n; Repaint(); }) : new Problem("avatar_not_found"); }
        /// <summary>The size as lines over the avatar in the Scene view. The arrow there and the slider here move together.</summary>
        void Compare(VisualElement p, VisualElement row)
        {
            bool on = Ghost.Visible;
            Press(row, T(on ? "ghost_hide" : "ghost_show"), () => { Problem bad = null; if (on) Ghost.Hide(); else { bad = Outline(); if (bad == null) Ghost.Look(90); } Draw(); if (bad != null) Tell(page, new[] { bad }); }, T("ghost_tip"), "ghost");
            if (on) { Press(row, T("ghost_side"), () => Ghost.Look(90), null, "ghost_side"); Press(row, T("ghost_front"), () => Ghost.Look(0), null, "ghost_front"); } if (!on) return; Text(p, T("ghost_tip"), "pp-small");
            var place = new Foldout { text = T("ghost_place"), value = false }; p.Add(place); var up = new Slider(T("ghost_up"), -10, 10) { value = Ghost.UpCm, showInputField = true, name = "ghost_up" }; up.RegisterValueChangedCallback(e => { Ghost.UpCm = e.newValue; SceneView.RepaintAll(); }); place.Add(up); var ahead = new Slider(T("ghost_forward"), -10, 10) { value = Ghost.ForwardCm, showInputField = true, name = "ghost_forward" }; ahead.RegisterValueChangedCallback(e => { Ghost.ForwardCm = e.newValue; SceneView.RepaintAll(); }); place.Add(ahead);
        }
        static float Ten(object ml) { return (float)(Math.Round(Convert.ToDouble(ml) / 10) * 10); }

        // ---- step 3 ----
        static bool oldSdk = !RigBuilder.CanSmooth;                                                          // arm swing needs a part of the SDK that older versions do not have
        void FeelStep()
        {
            Text(page, T("feel_what")); var note = Add(page, "");
            Text(page, T("support"), "pp-group"); var g = new GroupBox { name = "support" }; g.style.marginTop = g.style.marginBottom = 0; g.style.paddingTop = g.style.paddingBottom = 0; page.Add(g); foreach (string x in Presets.Keys) { string k = x; var b = new RadioButton { text = T("support_" + k), value = Word("support") == k, name = "support_" + k }; b.RegisterValueChangedCallback(e => { if (e.newValue) Set("support", k); }); g.Add(b); }   // not a RadioButtonGroup: the Tab key does not reach the buttons in one
            var s = new Slider(T("softness"), Mathf.Min(1, Number("softness")), Mathf.Max(2, Number("softness"))) { value = Number("softness"), showInputField = true, name = "softness" }; s.RegisterValueChangedCallback(e => Set("softness", Mathf.Round(e.newValue * 100) / 100)); page.Add(s); Text(page, T("softness_tip"), "pp-small");
            Switch(page, "light", "light", "light_tip", _ => Draw());
            var second = new VisualElement(); Switch(page, "in_game_dial", "dial", "dial_tip", v => second.style.display = v ? DisplayStyle.Flex : DisplayStyle.None); second.style.marginLeft = 16; second.style.display = On("in_game_dial") ? DisplayStyle.Flex : DisplayStyle.None; page.Add(second); Switch(second, "softness_dial", "dial2", "dial2_tip"); Switch(page, "touch", "touch", "touch_tip");
            page.Q<Toggle>("in_game_dial").SetEnabled(!On("light")); second.SetEnabled(!On("light")); page.Q<Toggle>("touch").SetEnabled(!On("light"));
            var other = new Foldout { text = T("more"), value = more || Worn().Count > 0 || !On("arm_levers") || Number("side_scale") != 1 || Number("forward_scale") != 1, name = "more" }; other.RegisterValueChangedCallback(e => { if (e.target == other) more = e.newValue; }); page.Add(other); var outfitSettings = Add(other, ""); ClothesList(outfitSettings); outfitSettings.SetEnabled(!On("light")); Text(other, T("fine"), "pp-group"); Percent(other, "side_scale", "side", "scale_tip", Mathf.Max(200, Number("side_scale") * 100)); Percent(other, "forward_scale", "forward", "scale_tip", Mathf.Max(200, Number("forward_scale") * 100)); Switch(other, "arm_levers", "arms", oldSdk ? "arms_old" : "arms_tip"); if (oldSdk) other.Q<Toggle>("arm_levers").SetEnabled(false);
            Percent(other, "strength", "strength", "strength_tip", Mathf.Max(200, Number("strength") * 100));
            Press(page, T("paste"), () => { var p = Paste(SetupReport.Copied()); Draw(); var top = page.ElementAt(1); if (p != null) Tell(top, new[] { p }); else Pasted(top); body.scrollOffset = Vector2.zero; }, T("paste_tip"), "paste"); Text(page, T("paste_tip"), "pp-small"); ButtControls(); Wrong("feel_wrong");
        }
        ButtMeasure.Reading hipReading;
        bool hipCustomFeel;
        GhostPlace hipOutline;
        bool showHipOutline;

        void MeasureButt()
        {
            var butt = CurrentButt();
            if (butt == null) return;
            if (!adult) { Tell(page, new[] { new Problem("adult_not_confirmed") }); return; }
            try
            {
                using (var trial = new Trial(avatar))
                {
                    var k = ButtRig.Read(trial.component, trial.copy.GetComponent<VRCAvatarDescriptor>());
                    hipReading = ButtMeasure.Run(k);
                    hipOutline = new GhostPlace
                    {
                        bone = Names.Bone(trial.Path(hipReading.place.bone), avatar.transform),
                        toBone = hipReading.place.toBone
                    };
                }
                butt.depthMm = Mathf.Round(hipReading.DepthMm);
                butt.sizeRough = hipReading.Rough;
                butt.sizeMl = Mathf.Round(hipReading.Rough ? ButtGrid.Reference(butt.depthMm, false) : hipReading.VolumeMl);
                SaveHipDraft(butt);
                showHipOutline = true;
                SceneView.RepaintAll();
                Draw();
            }
            catch (Problem problem) { hipReading = null; showHipOutline = false; Tell(page, new[] { problem }); }
        }

        void SaveHipDraft(ButtSettings butt)
        {
            editButt = true;
            buttDraft = butt?.Draft();
            NotYet();
        }

        void DrawHipOutline(SceneView view)
        {
            if (!showHipOutline || !avatar || hipReading == null || hipOutline == null || !hipOutline.bone || EditorApplication.isPlaying) return;
            var butt = CurrentButt();
            if (butt == null) return;
            float scale = ButtSettings.Depth(butt.size, butt.sizeMl, butt.depthMm) / hipReading.DepthMm;
            var body = hipOutline.ToWorld;
            var rear = body.MultiplyVector(Vector3.forward);
            Handles.color = new Color(.2f, .85f, .9f, .8f);
            foreach (var measuredSide in new[] { hipReading.left, hipReading.right })
            {
                float depth = (float)measuredSide.depth * rear.magnitude;
                if (depth < .005f) continue;
                var anchor = body.MultiplyPoint3x4(measuredSide.baseline);
                var edge = anchor + rear.normalized * depth * scale;
                Handles.DrawLine(anchor, edge);
                EditorGUI.BeginChangeCheck();
                var moved = Handles.Slider(edge, rear.normalized, HandleUtility.GetHandleSize(edge) * .09f, Handles.DotHandleCap, 0);
                if (EditorGUI.EndChangeCheck())
                {
                    float ratio = Mathf.Max(.1f, Vector3.Dot(moved - anchor, rear.normalized) / depth);
                    butt.depthMm = Mathf.Clamp(Mathf.Round(hipReading.DepthMm * ratio), 1, ButtSettings.MaxDimension);
                    butt.sizeMl = Mathf.Round(ButtGrid.Reference(butt.depthMm, false));
                    butt.sizeRough = true;
                    SaveHipDraft(butt);
                    Draw();
                }
            }
        }

        ButtSettings CurrentButt() => string.IsNullOrEmpty(buttDraft) ? null : ButtSettings.Read((JsonObject)Json.Read(buttDraft));

        void ButtControls()
        {
            var butt = CurrentButt();
            void SaveButt() => SaveHipDraft(butt);
            var enabled = new Toggle { text = SetupText.ButtLabel(japanese), value = butt != null, name = "butt_enabled" };
            enabled.RegisterValueChangedCallback(e => { butt = e.newValue ? ButtSettings.Default() : null; SaveButt(); Draw(); });
            page.Add(enabled);
            if (butt == null) return;
            if (butt.FeelNote != null) Text(page, butt.FeelNote.Sentence(japanese), "pp-small");
            var options = ButtGrid.Feels.Visible;
            var labels = options.Select(option => option.Label(japanese)).ToList();
            int own = labels.Count;
            labels.Add(T("butt_feel_own"));
            int selected = butt.FeelIndex();
            var feel = new PopupField<string>(T("butt_feel"), labels, hipCustomFeel || selected < 0 ? own : selected) { name = "butt_feel" };
            page.Add(feel);
            var description = Text(page, feel.index == own ? "" : options[feel.index].Tip(japanese), "pp-small");
            feel.RegisterValueChangedCallback(e =>
            {
                int index = labels.IndexOf(e.newValue);
                hipCustomFeel = index == own;
                if (hipCustomFeel) { description.text = ""; return; }
                if (index < 0) return;
                butt.Start(options[index].key);
                SaveButt(); Draw();
            });
            void OwnFeel()
            {
                hipCustomFeel = true;
                feel.SetValueWithoutNotify(labels[own]);
                description.text = "";
                SaveButt();
            }
            var affectsChest = new Toggle { text = japanese ? "胸も動かす" : "Also move the chest", value = butt.chest, name = "butt_with_chest" };
            affectsChest.RegisterValueChangedCallback(e => { butt.chest = e.newValue; SaveButt(); });
            page.Add(affectsChest);
            var sizeLabels = (japanese ? new[] { "小", "中", "大" } : new[] { "Small", "Medium", "Large" }).ToList();
            var sizeChoice = new PopupField<string>(T("butt_size"), sizeLabels, (int)butt.size) { name = "butt_size" };
            sizeChoice.RegisterValueChangedCallback(e => { butt.size = (ButtSize)sizeLabels.IndexOf(e.newValue); butt.sizeMl = butt.depthMm = 0; butt.sizeRough = false; showHipOutline = false; SaveButt(); Draw(); });
            page.Add(sizeChoice);
            var sizeMl = new FloatField(japanese ? "片側 mL" : "mL per side")
                { value = Mathf.Round(ButtSettings.Volume(butt.size, butt.sizeMl)), name = "butt_size_ml" };
            var dimensions = Text(page, "", "pp-small");
            var projection = Text(page, "", "pp-small");
            void ShowSize()
            {
                float ml = ButtSettings.Volume(butt.size, butt.sizeMl);
                float depth = ButtGrid.UsedDepth(ButtSettings.Depth(butt.size, butt.sizeMl, butt.depthMm)) / 10;
                dimensions.text = japanese ? $"サイズ：片側 {ml:0} mL" : $"Size: {ml:0} mL per side";
                if (butt.sizeRough) dimensions.text += japanese ? "（目安）" : " (rough)";
                projection.text = japanese ? $"張り出し {depth:0.#} cm" : $"Stands out {depth:0.#} cm";
            }
            ShowSize();
            sizeMl.RegisterValueChangedCallback(e =>
            {
                butt.sizeMl = Mathf.Clamp(e.newValue, 1, ButtSettings.MaxVolume);
                butt.depthMm = 0; butt.sizeRough = false;
                sizeMl.SetValueWithoutNotify(butt.sizeMl);
                ShowSize(); SaveButt(); SceneView.RepaintAll();
            });
            page.Add(sizeMl);
            Press(page, japanese ? SetupText.ButtJapanese + "を測る" : "Measure " + SetupText.ButtEnglish, MeasureButt, null, "measure_butt");
            if (hipReading?.sidesSwapped == true) Text(page, T("butt_sides_swapped"), "pp-small");
            if (hipReading != null)
            {
                var details = new Foldout { text = T("details"), value = false }; page.Add(details);
                SkinShare(details, new ButtRig.SkinTransfer(hipReading.left.skinShare, hipReading.right.skinShare).Json());
            }
            if (hipReading != null)
                Press(page, showHipOutline ? "Hide " + SetupText.ButtEnglish + " outline" : "Show " + SetupText.ButtEnglish + " outline", () => { showHipOutline = !showHipOutline; SceneView.RepaintAll(); Draw(); }, null, "butt_outline");
            if (butt.support != ButtSupport.NothingTight)
                Text(page, new Problem("butt_support_ignored").Sentence(japanese), "pp-small");
            var softness = new Slider(T("butt_softness"), .2f, 5) { value = butt.softness, showInputField = true, name = "butt_softness" };
            softness.RegisterValueChangedCallback(e => { butt.softness = e.newValue; OwnFeel(); });
            page.Add(softness); Text(page, T("butt_softness_tip"), "pp-small");
            var bounce = new Slider(T("butt_bounce"), 0, 100)
                { value = butt.bounce * 100, showInputField = true, name = "butt_bounce" };
            bounce.RegisterValueChangedCallback(e => { butt.bounce = e.newValue / 100; OwnFeel(); });
            page.Add(bounce); Text(page, T("butt_bounce_tip"), "pp-small");
            var thighs = new Toggle { text = T("butt_thighs"), value = butt.thighs, name = "butt_thighs" };
            page.Add(thighs); thighs.RegisterValueChangedCallback(e => { butt.thighs = e.newValue; SaveButt(); });
            var belly = new Toggle { text = T("butt_belly"), value = butt.belly, name = "butt_belly" };
            var bellyShapes = new List<string> { T("butt_belly_flat"), T("butt_belly_normal"), T("butt_belly_round") };
            var bellyShape = new PopupField<string>(T("butt_belly_shape"), bellyShapes, (int)butt.bellyShape)
                { name = "butt_belly_shape" };
            bellyShape.SetEnabled(butt.belly);
            bellyShape.RegisterValueChangedCallback(e => { butt.bellyShape = (BellyShape)bellyShapes.IndexOf(e.newValue); SaveButt(); });
            belly.RegisterValueChangedCallback(e => { butt.belly = e.newValue; bellyShape.SetEnabled(e.newValue); SaveButt(); });
            page.Add(belly);
            page.Add(bellyShape);
            var dial = new Toggle { text = T("butt_dial"), value = butt.dial, name = "butt_dial" };
            dial.RegisterValueChangedCallback(e => { butt.dial = e.newValue; SaveButt(); });
            page.Add(dial); dial.SetEnabled(!On("light"));
            var fine = new Foldout { text = japanese ? "微調整" : "Fine tuning", value = false };
            page.Add(fine);
            var strength = new Slider(T("butt_strength"), 0, 500) { value = butt.strength * 100, showInputField = true, name = "butt_strength" };
            strength.RegisterValueChangedCallback(e => { butt.strength = e.newValue / 100; OwnFeel(); });
            fine.Add(strength);
        }

        void SkinShare(VisualElement parent, JsonObject shares)
        {
            foreach (string key in new[] { "left", "right" })
            {
                if (!(shares[key] is JsonObject side)) continue;
                bool left = key == "left";
                string name = japanese ? (left ? "左" : "右") : (left ? "Left" : "Right");
                string percent = (100 * (double)side["share"]).ToString("0") + "%";
                string detail = (bool)side["assumed"]
                    ? (japanese ? $"{name}は肌のウェイトを測れないため、{percent}として補正します。" : $"{name}: using {percent} to compensate because the body weights could not be measured.")
                    : (japanese ? $"{name}の肌はボーンの動きの{percent}に追従します。動きを補正します。" : $"{name}: skin follows the bone by {percent}, made up for.");
                if ((bool)side["very_loose"]) detail += japanese ? " ウェイトの追従が弱いため、補正量を制限します。" : " The weights are very loose, so compensation is limited.";
                Text(parent, detail, "pp-small");
            }
        }

        /// <summary>One row per garment: its path and its support. A new row has no garment yet and is not sent.</summary>
        List<string[]> Worn() { if (worn == null) worn = ((System.Collections.IEnumerable)Group("clothes")["clothes"]).Cast<JsonObject>().Select(o => new[] { (string)o["item"], (string)o["support"] }).ToList(); return worn; }
        void KeepWorn() { Set("clothes", worn.Where(x => x[0] != "").Select(x => ApiClothes.One(x[0], x[1])).ToArray()); }

        void ClothesList(VisualElement p)
        {
            Text(p, T("clothes"), "pp-group"); Text(p, T("clothes_tip")); var list = Worn(); var labels = Presets.Keys.Select(k => T("support_" + k)).ToList();
            for (int i = 0; i < list.Count; i++)
            {
                var x = list[i]; var box = Add(p, "pp-worn"); GameObject now = null; if (x[0] != "") try { now = Names.Bone(x[0], avatar.transform).gameObject; } catch (Problem) { }
                var f = new ObjectField(T("clothes_item")) { objectType = typeof(GameObject), allowSceneObjects = true, tooltip = T("clothes_item_tip"), name = "clothes_item_" + i }; f.SetValueWithoutNotify(now); box.Add(f); var says = Add(box, "");
                f.RegisterValueChangedCallback(e =>
                {
                    var g = e.newValue as GameObject; string path = ""; Problem bad = null; says.Clear(); if (g && (g == avatar || !g.transform.IsChildOf(avatar.transform))) bad = new Problem("garment_outside_avatar", g.name); else if (g) { path = Names.Path(g.transform, avatar.transform); if (list.Any(y => y != x && y[0] == path)) bad = new Problem("garment_twice", g.name); }
                    if (bad != null) { f.SetValueWithoutNotify(e.previousValue); Tell(says, new[] { bad }); return; } x[0] = path; KeepWorn();
                });
                var s = new DropdownField(T("clothes_support"), labels, Array.IndexOf(Presets.Keys, x[1])) { name = "clothes_support_" + i }; s.RegisterValueChangedCallback(e => { x[1] = Presets.Keys[labels.IndexOf(e.newValue)]; KeepWorn(); }); box.Add(s);
                Press(box, T("clothes_remove"), () => { list.Remove(x); KeepWorn(); Draw(); }, null, "clothes_remove_" + i);
            }
            var note = new VisualElement { name = "clothes_note" }; var row = Add(p, "pp-row"); Press(row, T("clothes_add"), () => { list.Add(new[] { "", "sports" }); Draw(); page.Q("clothes_item_" + (list.Count - 1)).Focus(); }, T("clothes_item_tip"), "clothes_add");
            Press(row, T("clothes_look"), () =>
            {
                var a = Ask("inspect"); var found = (a.body["clothes_on_chest"] as JsonObject[] ?? new JsonObject[0]).Where(o => list.All(y => y[0] != (string)o["item"])).ToArray(); if (!a.Ok) { Tell(note, a.problems); return; }
                if (found.Length == 0) { note.Clear(); note.Add(new HelpBox(T("clothes_none"), HelpBoxMessageType.Info) { name = "clothes_none" }); return; } foreach (var o in found) if ((string)o["support_guess"] != "none") list.Add(new[] { (string)o["item"], (string)o["support_guess"] }); KeepWorn(); more = true; Draw();
                // linked as "none", a jacket would switch the support off while it is worn. So a garment without a clear name is only mentioned
                var loose = found.Where(o => (string)o["support_guess"] == "none").Select(o => Last((string)o["item"])).ToArray(); if (loose.Length > 0) page.Q("clothes_note").Add(new HelpBox(T("clothes_loose", string.Join(", ", loose)), HelpBoxMessageType.Info) { name = "clothes_loose" });
            }, T("clothes_look_tip"), "clothes_look"); p.Add(note); Text(p, T("clothes_look_tip") + " " + T("clothes_item_tip"), "pp-small");
        }

        /// <summary>Says what a recipe changed. A size that was measured or set by hand stays, with a button that takes the one from the recipe.</summary>
        void Pasted(VisualElement p)
        {
            p.Clear(); float keep = offered; p.Add(new HelpBox((pasted.Count == 0 ? T("pasted_same") : T("pasted") + "\n" + string.Join("\n", pasted)) + (keep > 0 ? "\n" + T("pasted_size", N(Number("size_ml")), N(keep)) : ""), HelpBoxMessageType.Info) { name = "pasted" });
            if (keep > 0) Press(p, T("pasted_take", N(keep)), () => { pasted.Add(Changed("size_ml", Number("size_ml"), keep)); Set("size_ml", keep); ownSize = false; offered = 0; Pasted(p); }, null, "pasted_take");
        }
        string Changed(string key, object from, object to)
        {
            string label = key == "size_ml" ? "size" : key == "side_scale" ? "side" : key == "forward_scale" ? "forward" : key; Func<object, string> say = v => v is string ? T("support_" + v) : key == "size_ml" ? N(Convert.ToDouble(v)) : key == "softness" || key == "damping" ? N(Convert.ToDouble(v), "0.##") : N(Convert.ToDouble(v) * 100); return T("pasted_line", T(label), say(from), say(to));
        }

        /// <summary>Reads a recipe with the same reader as the JSON commands. What it does not name stays. Null when it went well; pasted then lists what changed, and offered is a size that waits for a yes.</summary>
        internal void PasteButtLink(string text)
        {
            var problem = Paste(text);
            Draw();
            var note = page.ElementAt(1);
            if (problem != null) Tell(note, new[] { problem });
            else Pasted(note);
        }

        internal Problem Paste(string text)
        {
            try {
                var link = ShareLink.TryRead(text);
                if (link != null)
                {
                    bool oldButtSupport = link.HasLegacyButtSupport;
                    Problem feelNote = null;
                    if (link.HasButt)
                    {
                        var current = CurrentButt();
                        if (current == null && !EditorUtility.DisplayDialog(T("butt_link_title"), T("butt_link_question"), T("butt_link_yes"), T("finished_cancel"))) { pasted.Clear(); offered = 0; return null; }
                        var next = link.Butt(current);
                        feelNote = next.FeelNote ?? current?.FeelNote;
                        oldButtSupport |= next.support != ButtSupport.NothingTight;
                        next.support = ButtSupport.NothingTight;
                        buttDraft = next.Draft();
                        editButt = true;
                    }
                    pasted.Clear(); offered = 0;
                    if (link.HasButt) pasted.Add(T("butt_link_title"));
                    if (oldButtSupport) pasted.Add(new Problem("butt_support_ignored").Sentence(japanese));
                    if (feelNote != null) pasted.Add(feelNote.Sentence(japanese));
                    foreach (var s in Setting.All.Where(x => x.group == "recipe"))
                    {
                        object now = link.Value(s); if (now == null) continue;
                        object was = Group(s.key)[s.key];
                        if (s.key == "size_ml" && ownSize && !Equals(was, now)) { offered = Convert.ToSingle(now); continue; }
                        if (!Equals(was, now)) pasted.Add(Changed(s.key, was, now));
                        Set(s.key, now);
                    }
                    if (link.By != null) pasted.Add(T("share_by", link.By));
                    if (link.Warning != null) pasted.Add(link.Warning.Sentence(japanese) + " " + link.Warning.Fix(japanese));
                    return null;
                }
                JsonObject o; try { o = Json.Read((text ?? "").Trim()) as JsonObject; } catch (FormatException) { o = null; } if (o == null || !o.Has("recipe")) return new Problem("recipe_missing"); var r = Request.Read(new JsonObject { { "schema", Api.Schema }, { "recipe", o } }.ToString()); pasted.Clear(); offered = 0; foreach (var s in Setting.All.Where(x => x.group == "recipe" && o.Has(x.key))) { object was = Group(s.key)[s.key], now = r.values[s.key]; if (now is string ? Equals(was, now) : Math.Abs(Convert.ToDouble(was) - Convert.ToDouble(now)) < 0.005 * Math.Max(1, Math.Abs(Convert.ToDouble(now)))) { if (s.key != "size_ml") Set(s.key, now); continue; } if (s.key == "size_ml" && ownSize) { offered = Convert.ToSingle(now); continue; } pasted.Add(Changed(s.key, was, now)); Set(s.key, now); } return null; }
            catch (Problem p) { return p; }
        }

        // ---- step 4 ----
        void ReadyStep() { ReadyStep(null, null); }
        void ReadyStep(string message, IEnumerable<Problem> trouble, string hidden = null)
        {
            if (!Here()) return; page.Clear(); var a = Ask("plan"); var c = avatar.GetComponent<PlotPhysics>(); var up = a.body["on_upload"] as JsonObject; var changes = a.body.Has("changes") ? (JsonObject[])a.body["changes"] : null; bool same = a.Ok && changes.Length == 0, old = c && changes != null && changes.Length > 0;      // old: the avatar still has other values than the ones chosen here
            Action put = () => { var b = Press(page, T(c ? "update" : "apply"), () => { var r = Ask("apply"); if (r.Ok) ReadyStep(T("done"), null); else ReadyStep(); }, null, "apply"); b.AddToClassList("pp-main"); b.SetEnabled(a.Ok); };
            Action behind = () => { page.Add(new HelpBox(T("not_yet") + " " + T("not_yet_then"), HelpBoxMessageType.Warning) { name = "not_yet" }); put(); }; if (old && a.Ok) behind();
            var cost = a.body["cost"] as JsonObject;
            if (a.Ok && cost != null) foreach (string line in RankLines(cost)) Text(page, line, "pp-lead").name = "rank";
            if (cost != null)
            {
                var room = cost["mobile_headroom"] as JsonObject[];
                Text(page, room == null ? T("mobile_room_unknown") : T("mobile_room"), "pp-small").name = "mobile_room";
                if (room != null)
                    Text(page, string.Join(" · ", room.Select(x => x[japanese ? "category_ja" : "category"] + " " + x["medium"] + " / " + x["hard"])), "pp-small").name = "mobile_headroom";
                if (On("light")) Text(page, T("light_tip") + (up != null && Equals(up["butt_springs"], 2) ? " " + T("butt_light_level") : ""), "pp-small");
                Text(page, T(On("light") ? "light_room_left" : "light_drop"), "pp-small").name = "light_drop";
            }
            if (message == null && same) message = T("done"); if (message != null) page.Add(new HelpBox(message, HelpBoxMessageType.Info) { name = "message" }); if (hidden != null) page.Add(new HelpBox(T(hidden), HelpBoxMessageType.Warning) { name = hidden }); if (trouble != null) Tell(page, trouble); Tell(page, a.problems.Where(p => p.code != "mobile_limits_before" && p.code != "mobile_limits_accepted"));
            // above a limit only because of us: the button works after a clear yes, and the yes can be taken back
            if (a.problems.Any(p => p.code == "mobile_limits" || p.code == "mobile_limits_accepted")) { var yes = new Toggle { text = T("mobile_yes"), value = On("mobile_loss_accepted"), name = "mobile_yes" }; yes.RegisterValueChangedCallback(e => { Set("mobile_loss_accepted", e.newValue); ReadyStep(); }); page.Add(yes); } if (old && !a.Ok) behind();
            if (a.Ok)
            {
                var chosenButt = CurrentButt();
                if (chosenButt == null || chosenButt.chest)
                {
                    Text(page, T("uses"), "pp-group"); Text(page, T("uses_text", N(Number("size_ml")), N(Number("strength") * 100), N(Number("softness"), "0.##"))); Text(page, T("support") + ": " + T("support_" + Word("support"))); foreach (var x in Worn().Where(x => !On("light") && x[0] != "")) Text(page, T("ready_worn", Last(x[0]), T("support_" + x[1])));
                }
                if (chosenButt != null)
                {
                    Text(page, SetupText.ButtLabel(japanese), "pp-group");
                }
                if (up["moves_to_more_page"] != null) Text(page, T("more_page", up["moves_to_more_page"], up["adds_menu_entry"])).name = "more_page"; if (!c) Text(page, T("in_scene_text"));
            }
            if (!same && !old) { put(); if (!c) Text(page, T("ready_after"), "pp-text"); }
            if (avatar.GetComponentInChildren<PlotPhysics>(true))
            {
                var row = Add(page, "pp-row"); if (c) Press(row, T("preview"), () => { string why = Hidden(); if (why != null) { ReadyStep(null, null, why); return; } Aim(); showChest = true; EditorApplication.EnterPlaymode(); }, T("preview_tip"), "preview").SetEnabled(!old); if (c) Press(row, T("test"), () => { var r = Ask("verify", false); ReadyStep(r.Ok ? T("test_ok") + (r.problems.Any(p => p.code == "later_tools_not_checked") ? " " + T("test_later") : "") : null, r.problems.Where(p => p.Stops)); }, T("test_tip"), "test").SetEnabled(!old); Press(row, T("remove"), () => { var r = Ask("remove", false); ReadyStep(r.Ok ? T("removed") : null, r.problems.Where(p => p.code != "not_saved" && !ForLater(p))); }, T("remove_tip"), "remove");
                if (c && !FinishedCopy.IsMarked(avatar))
                {
                    Text(page, T("finished_explain"), "pp-small");
                    if (!RigBuilder.CanSmooth) Text(page, new Problem("finished_sdk_old", FinishedCopy.MinimumSdk).Sentence(japanese), "pp-small");
                    Press(page, T("finished_save"), SaveFinished, null, "save_finished").SetEnabled(same && RigBuilder.CanSmooth);
                }
                Text(page, T("preview") + ": " + T("preview_tip") + "\n" + T("test") + ": " + T("test_tip") + "\n" + T("remove") + ": " + T("remove_tip"), "pp-small");
            }
            if (a.Ok)
            {
                var f = new Foldout { text = T("details"), value = false, name = "details" }; page.Add(f); Text(f, T("on_upload"), "pp-group"); Text(f, T("adds", up["adds_constraints"], up["adds_physbones"])); if ((int)up["removes_physbones"] > 0) Text(f, T("removes", up["removes_physbones"])); if (up["adds_menu_entry"] != null) Text(f, T("adds_dial", up["adds_menu_entry"])); if ((int)up["adds_contacts"] > 0) Text(f, T("adds_contacts", up["adds_contacts"])); Text(f, T("constraint_tip") + " " + T("physbone_tip"), "pp-small");
                if (a.body["butt_depth"] is JsonObject depth && Equals(depth["clamped"], true))
                    Text(f, japanese
                        ? $"張り出し {depth["requested_mm"]} mm は表の範囲（31～120 mm）外です。動きには {depth["used_mm"]} mm を使用します。"
                        : $"The {depth["requested_mm"]} mm projection is outside the motion table (31 to 120 mm). Motion uses {depth["used_mm"]} mm.", "pp-small");
                if (a.body.Has("butt_motion_scale")) Text(f, T("butt_motion_limited"), "pp-small");
                if (a.body["butt_skin_share"] is JsonObject shares) SkinShare(f, shares);
                if (up["butt_physbones_replaced"] is string[] replaced && replaced.Length > 0)
                    Text(f, (SetupText.Japanese ? "置き換える" + SetupText.ButtJapanese + "の PhysBone：" : SetupText.ButtEnglish + " PhysBones replaced: ") + string.Join(", ", replaced));
                if (up["butt_physbones_kept_for_other_branches"] is string[] shared && shared.Length > 0)
                    Text(f, (SetupText.Japanese ? "他の枝に残す PhysBone：" : "PhysBones kept for other branches: ") + string.Join(", ", shared));
                Text(f, T("cost"), "pp-group"); var k = (JsonObject)a.body["cost"]; Line(f, "", T("before"), T("after")); Line(f, T("c_constraints"), k["constraints_before"], k["constraints_after"]); Line(f, T("c_physbones"), k["physbones_before"], k["physbones_after"]); if (!Equals(k["contacts_after"], 0)) Line(f, T("c_contacts"), k["contacts_before"], k["contacts_after"]); Line(f, T("c_bits", k["synced_bits_max"]), k["synced_bits_before"], k["synced_bits_after"]); Line(f, T("c_pc"), Rank(k["rank_pc_before"]), Rank(k["rank_pc_after"])); Line(f, T("c_android"), Rank(k["rank_android_before"]), Rank(k["rank_android_after"])); Text(f, T("rank_tip"), "pp-small"); foreach (var x in a.problems.Where(p => p.code == "mobile_limits_before" || p.code == "mobile_limits_accepted")) Text(f, x.Sentence(japanese), "pp-small").name = x.code;
            }
            var include = new Toggle { text = T("share_size", N(Number("size_ml"))), value = shareSize, name = "share_size" };
            include.RegisterValueChangedCallback(e => shareSize = e.newValue);
            page.Add(include);
            var share = Add(page, "pp-row");
            Func<string> link = () => ShareLink.Write(s => Group(s.key)[s.key], shareSize, CurrentButt());
            Press(share, T("share_copy"), () => { SetupReport.Clipboard(link()); ReadyStep(T("share_copied"), null); }, T("share_tip"), "share_copy");
            Press(share, T("share_see"), () => Application.OpenURL(link()), T("share_tip"), "share_see");
            Wrong("ready_wrong");
        }

        void SaveFinished()
        {
            if (!Here()) return;
            string parent = EditorUtility.OpenFolderPanel(T("finished_parent"), Application.dataPath, "");
            if (parent == "") return;
            var proposed = FinishedCopy.Suggest(avatar, parent);
            string folder;
            try { folder = FinishedCopy.Destination(proposed); }
            catch (Problem p) { ReadyStep(null, new[] { p }); return; }

            if (!EditorUtility.DisplayDialog(T("finished_save"),
                T("finished_warning") + "\n\n" + folder, T("adult"), T("finished_cancel"))) return;
            var request = new JsonObject { { "schema", Api.Schema }, { "adult_confirmed", true }, { "finished_folder", folder } };
            var answer = Api.Do("bake", request.ToString(), avatar);
            if (answer.Ok) EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath((string)answer.body["finished_prefab"]));
            ReadyStep(answer.Ok ? T("finished_saved", answer.body["finished_prefab"]) : null, answer.problems);
        }

        static readonly string[] Ranks = { "Excellent", "Good", "Medium", "Poor", "VeryPoor" };
        /// <summary>What happens to VRChat's rank, in one sentence, or one for PC and one for Quest when they differ. A drop names the part that causes it.</summary>
        IEnumerable<string> RankLines(JsonObject k)
        {
            var all = new[] { "pc", "android" }.Select(x => new { place = x == "pc" ? "PC" : "Quest", was = Array.IndexOf(Ranks, (string)k["rank_" + x + "_before"]), now = Array.IndexOf(Ranks, (string)k["rank_" + x + "_after"]) }).ToArray(); if (all.Any(x => x.was < 0 || x.now < 0)) return new[] { T("rank_unknown") };
            if (all.All(x => x.was == x.now)) return new[] { T("rank_same", Rank(Ranks[all[0].now]), Rank(Ranks[all[1].now])) };
            return all.Select(x => x.was == x.now ? T("rank_stays", x.place, Rank(Ranks[x.now])) : x.now < x.was ? T("rank_up", x.place, Rank(Ranks[x.was]), Rank(Ranks[x.now])) : T("rank_down", x.place, Rank(Ranks[x.was]), Rank(Ranks[x.now]), string.Join(japanese ? "、" : " and ", SetupRank.Cause(avatar, RequestText(), x.place == "Quest").Select(y => T(y))))).ToArray();
        }
        void Line(VisualElement p, string name, object now, object then) { var r = Add(p, "pp-row"); r.style.flexWrap = Wrap.NoWrap; Text(r, name, "pp-cell pp-cell--name"); Text(r, now.ToString(), "pp-cell"); Text(r, then.ToString(), "pp-cell"); }
        static string Rank(object r) { return (string)r == "VeryPoor" ? "Very Poor" : (string)r; }

        // ---- preview: only in Play mode, where Unity works on a copy of the scene ----
        void Play()
        {
            string hidden = Hidden(); if (hidden != null) { page.Add(new HelpBox(T(hidden), HelpBoxMessageType.Warning) { name = hidden }); Press(page, T("stop"), EditorApplication.ExitPlaymode, null, "stop").AddToClassList("pp-main"); return; }
            Text(page, T("play_title"), "pp-group"); bool rig = avatar.GetComponentsInChildren<Transform>(true).Any(t => t.name == RigBuilder.Hidden); if (!rig) page.Add(new HelpBox(T("play_no_rig"), HelpBoxMessageType.Warning)); else Text(page, T("play_text"));
            Press(page, "Check clothes", () => { move = ""; ClothesCheckWindow.Open(avatar); }, null, "check_clothes").SetEnabled(!avatar.GetComponentInChildren<PlotPhysics>(true));
            homeAt = avatar.transform.position; homeTurn = avatar.transform.rotation; var row = Add(page, "pp-row"); foreach (string m in new[] { "hop", "sway", "turn", "still" }) { string n = m; Press(row, T(m), () => move = n, null, m); } Press(row, T("play_look"), () => { Aim(); LookAtChest(); }, null, "play_look"); Press(page, T("stop"), EditorApplication.ExitPlaymode, null, "stop").AddToClassList("pp-main");
        }
        /// <summary>Why nobody would see the avatar in the preview, as the key of a sentence. Null when it can be seen.</summary>
        string Hidden()
        {
            if (!avatar.activeInHierarchy) return "hidden_off"; var seen = avatar.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray(); if (seen.Length == 0) return "hidden_empty";
            return seen.All(r => SceneVisibilityManager.instance.IsHidden(r.gameObject)) ? "hidden_eye" : null;
        }
        /// <summary>Where the chest is and from where it is seen best: a little from the side. Worked out before Play mode starts, because the component is gone there.</summary>
        void Aim()
        {
            var t = avatar.transform; float tall = height > 0 ? height : 1.7f; aim = t.position + t.up * 0.72f * tall; var c = avatar.GetComponent<PlotPhysics>(); var rig = c ? null : avatar.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == RigBuilder.Hidden);
            if (c) try { var k = Skeleton.Read(c); aim = (k.Tip(0) + k.Tip(1)) / 2; tall = k.height; } catch (BuildError) { } else if (rig) aim = rig.parent.position + t.forward * 0.06f * tall;
            aimTurn = t.rotation * Quaternion.Euler(4, 180 + 35, 0); aimSize = 0.17f * tall;
        }
        /// <summary>Brings the Scene view to the front and turns it to the chest. The Game view shows what the scene's camera sees, and that is often the back of the avatar, far away.</summary>
        void LookAtChest() { var v = SceneView.lastActiveSceneView ? SceneView.lastActiveSceneView : GetWindow<SceneView>(); v.ShowTab(); v.LookAt(aim, aimTurn, aimSize, false, true); v.Repaint(); Focus(); }

        void Move()
        {
            if (wait > 0 && EditorApplication.isPlaying && --wait == 0) LookAtChest();                              // Unity brings the Game view to the front first
            if (move == "" || !EditorApplication.isPlaying || !avatar) return; float t = Time.time, w = 2 * Mathf.PI, height = this.height > 0 ? this.height : 1.7f; var at = Vector3.zero; float turn = 0;
            if (move == "hop") at.y = 0.03f * height * (1 - Mathf.Cos(w * 1.8f * t)); else if (move == "sway") at.x = 0.08f * height * Mathf.Sin(w * 0.9f * t); else if (move == "turn") turn = 40 * Mathf.Sin(w * 0.7f * t);
            avatar.transform.SetPositionAndRotation(homeAt + homeTurn * at, homeTurn * Quaternion.Euler(0, turn, 0)); if (move == "still") move = "";
        }
    }
}
