using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.Components;
using VRC.SDKBase.Editor.BuildPipeline;
using Package = UnityEditor.PackageManager.PackageInfo;

namespace NexRush.PlotPhysics
{
    /// <summary>
    /// The text behind "Copy problem report", in English for everybody. People paste it in public, so only versions, numbers, on or off, problem codes and fixed words go in. Never a name, a path or a
    /// sentence from an error: those can name an avatar, its bones or its clothes. A line that cannot be filled says "unknown", so there is a report even when nothing works.
    /// </summary>
    internal static class SetupReport
    {
        /// <summary>Where the text goes. The tests put something else here, so that they leave the clipboard of the PC alone.</summary>
        internal static Action<string> Clipboard = text => EditorGUIUtility.systemCopyBuffer = text;
        /// <summary>What the person copied last. The tests put something else here, so that they never touch the clipboard of the PC.</summary>
        internal static Func<string> Copied = () => EditorGUIUtility.systemCopyBuffer;

        /// <summary>The button for a window: with one line next to it that says what happens to the text.</summary>
        public static void Add(VisualElement parent, bool japanese, Func<string> text)
        {
            var row = new VisualElement(); row.AddToClassList("pp-row"); var note = new Label(SetupText.Get("report_note", japanese)) { name = "report_note" }; note.AddToClassList("pp-small"); note.style.flexShrink = 1;
            row.Add(new Button(() => { Clipboard(text()); note.text = SetupText.Get("report_done", japanese); }) { text = SetupText.Get("report", japanese), tooltip = SetupText.Get("report_tip", japanese), name = "report" }); row.Add(note); parent.Add(row);
        }
        /// <summary>The same for the inspector of the component.</summary>
        public static void Button(GameObject avatar)
        {
            if (GUILayout.Button(new GUIContent(SetupText.Get("report", false), SetupText.Get("report_tip", false)))) { Clipboard(Text(avatar)); if (EditorWindow.focusedWindow) EditorWindow.focusedWindow.ShowNotification(new GUIContent(SetupText.Get("report_copied", false))); }
            EditorGUILayout.LabelField(SetupText.Get("report_note", false), EditorStyles.wordWrappedMiniLabel);
        }

        /// <summary>request: the settings as the window sends them; without it, those of the component. measured: the window's last measurement.</summary>
        public static string Text(GameObject avatar, string request = null, Answer measured = null)
        {
            var o = new List<string> { ToolInfo.Name + " problem report 1" }; Action<string, Func<string>> line = (name, f) => { string t; try { t = f(); } catch (Exception) { t = "unknown"; } o.Add(name + t); };
            line(ToolInfo.Name + " ", () => Version(ToolInfo.Version) + " (" + (Package.FindForAssembly(typeof(SetupReport).Assembly) != null ? "Packages" : "Assets") + ") | VRChat SDK " + Sdk() + " | Unity " + Application.unityVersion + " on " + Application.platform.ToString().Replace("Editor", "") + ", building for " + Builder.Target());
            line("Build tools: ", Tools); line("Last build: ", LastBuild); var d = avatar ? avatar.GetComponent<VRCAvatarDescriptor>() : null; if (!d) { o.Add("Avatar: none found in the open scenes"); return string.Join("\n", o) + "\n"; }

            try
            {
                if (HandsUnavailable(d))
                    o.Add("A standard hand collider is missing or switched off on this avatar, so that hand cannot trigger touch for others.");
                var on = avatar.GetComponent<PlotPhysics>(); if (request == null) request = Of(on);
                using (var t = new Trial(avatar))
                {
                    var c = t.component; Request r = null; try { r = Request.Read(request); foreach (var s in Setting.All) if (r.values[s.key] != null) try { s.set(c, r.values[s.key]); } catch (Problem) { } } catch (Problem) { }   // a bone or garment that is gone shows up under Problems
                    try { t.MakeBones(false); } catch (BuildError) { } Skeleton k = null; try { k = Skeleton.Read(c); } catch (BuildError) { }
                    bool hasButt = r != null && r.hasButt ? r.butt != null : avatar.GetComponent<PlotPhysicsButt>();
                    if (hasButt && LooseSkirt(c, t.copy.GetComponent<VRCAvatarDescriptor>()))
                        o.Add("The outside of the loose skirt does not follow " + SetupText.ButtEnglish + " motion yet.");
                    var body = t.copy.GetComponent<Animator>(); Func<Func<string>, string> bones = f => k != null ? f() : "unknown";
                    line("Avatar: ", () => (body && body.avatar && body.avatar.isHuman ? "humanoid" : "not humanoid") + " | height " + (c.bodyHeight > 0 ? N(c.bodyHeight, "0.00") + " m (typed)" : bones(() => N(k.height, "0.00") + " m (from the view position)")) + " | root scale " + N(avatar.transform.lossyScale.y, "0.###") + " | uneven scale above the chest: " + bones(() => YesNo(Uneven(k.chest))));
                    line("Bones: ", () => bones(() => k.layoutCode) + ", " + (c.leftBone && c.rightBone ? "picked by hand" : k != null ? "found by name" : "searched by name") + " | extra bones " + c.extraBones.Count);
                    line("PhysBones: ", () => bones(() => k.remove.Count + " replaced, " + k.exclude.Count + " told to skip the chest, " + k.keep.Count + " kept | other constraints on the same bones: " + k.rivals.Count));
                    line("Other skeletons with the same bones: ", () => bones(() => t.copy.GetComponentsInChildren<Transform>(true).Count(x => x.name == k.main[0].name && !x.IsChildOf(k.chest)).ToString()) + " | Echo clones: " + YesNo(t.copy.GetComponentsInChildren<Transform>(true).Any(x => Echo.IsMatch(x.name))));
                    line("Skin weights: ", () => { var w = WeightCheck.Run(c); var b = avatar.GetComponent<BetterWeights>(); return w.verdict + " (" + w.reason + ") | Smooth body weight painting " + (!b ? "not added" : N(b.amount * 100) + "%, clothes " + OnOff(b.clothes) + ", add bones " + OnOff(b.addBones) + ", brush strokes " + YesNo(b.paint && b.paint.Any)); });
                    line("Size: ", () => N(c.sizeMl) + " mL per side (" + (Fresh(measured, c.sizeMl) ? "measured" : c.sizeMl == ToolInfo.DefaultSize ? "the start value" : "chosen") + ")" + bones(() => ", " + N(c.sizeMl * Mathf.Pow(k.height / 1.7f, 3)) + " mL on this body").Replace("unknown", "") + Measured(measured));
                    line("Settings: ", () => Presets.Keys[(int)c.support] + ", strength " + N(c.strength * 100) + "%, softness " + N(c.softness, "0.##") + ", sides " + N(c.sideScale * 100) + "%, forward " + N(c.forwardScale * 100) + "%, damping " + N(c.damping, "0.##"));
                    line("Options: ", () => "Light " + OnOff(c.light) + ", dial " + OnOff(c.slider) + ", second dial " + OnOff(c.softnessDial) + ", hands " + OnOff(c.touch) + ", arm swing " + OnOff(c.armSwing) + " | adult confirmed: " + YesNo(r != null ? r.adult : c.adultConfirmed));
                    line("Linked clothes: ", () => { var l = c.clothes.Where(x => x != null && x.item).ToArray(); return l.Length == 0 ? "none" : l.Length + " (" + string.Join(", ", l.GroupBy(x => x.support).OrderBy(g => g.Key).Select(g => Presets.Keys[(int)g.Key] + " " + g.Count())) + "), " + l.Count(x => x.item.activeInHierarchy) + " switched on at the start"; });
                    line("FX: ", () => Fx(d));
                }
                var plan = Api.Do("plan", request, avatar); line("Cost now > after: ", () => { var k = plan.body.Has("cost") ? plan.body["cost"] as JsonObject : null; return k == null ? "unknown" : string.Join(", ", new[] { "constraints", "physbones", "contacts", "synced_bits", "rank_pc", "rank_android" }.Select(x => x.Replace('_', ' ') + " " + k[x + "_before"] + " > " + k[x + "_after"])); });
                line("On the avatar: ", () => !on ? "not yet" : !plan.body.Has("changes") ? "yes" : ((JsonObject[])plan.body["changes"]).Length == 0 ? "yes, with these settings" : "yes, with other settings than here");
                line("Problems: ", () => List(plan.problems.Where(p => p.Stops).Select(p => p.code))); line("Notes: ", () => List(plan.problems.Where(p => !p.Stops).Select(p => p.code)));
            }
            catch (Exception e) { o.Add("Avatar: could not be read, " + e.GetType().Name); }                    // the name of the kind of error only, its message can hold names
            return string.Join("\n", o) + "\n";
        }

        static bool HandsUnavailable(VRCAvatarDescriptor descriptor)
        {
            var fields = new SerializedObject(descriptor);
            var animator = descriptor.GetComponent<Animator>();
            bool Missing(string field, HumanBodyBones hand)
            {
                var collider = fields.FindProperty(field);
                var state = collider?.FindPropertyRelative("state");
                if (state == null) return false;
                var mode = (VRCAvatarDescriptor.ColliderConfig.State)state.enumValueIndex;
                if (mode == VRCAvatarDescriptor.ColliderConfig.State.Disabled) return true;
                var target = collider.FindPropertyRelative("transform")?.objectReferenceValue as Transform;
                if (mode == VRCAvatarDescriptor.ColliderConfig.State.Custom)
                    return !target || collider.FindPropertyRelative("radius").floatValue <= 0;
                return !target && (!animator || !animator.isHuman || !animator.GetBoneTransform(hand));
            }
            return Missing("collider_handL", HumanBodyBones.LeftHand) || Missing("collider_handR", HumanBodyBones.RightHand);
        }

        static bool LooseSkirt(PlotPhysics settings, VRCAvatarDescriptor descriptor)
        {
            var skirts = descriptor.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r =>
                r.enabled && r.sharedMesh && r.sharedMesh.isReadable &&
                (r.name.IndexOf("skirt", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 r.sharedMesh.name.IndexOf("skirt", StringComparison.OrdinalIgnoreCase) >= 0)).ToArray();
            if (skirts.Length == 0) return false;
            Skeleton butt;
            try { butt = ButtRig.Read(settings, descriptor); }
            catch (Problem) { return false; }
            var moved = butt.Driven().ToArray();
            var samples = (from cheek in butt.main
                           from x in new[] { -1, 0, 1 }
                           from y in new[] { -1, 0, 1 }
                           select descriptor.transform.InverseTransformPoint(cheek.position) +
                               new Vector3(x, y, 0) * (.015f * butt.Scale / descriptor.transform.lossyScale.y)).ToArray();
            var farthest = samples.Select(v => v.z + .03f).ToArray();
            var share = new float?[samples.Length];
            foreach (var skirt in skirts)
            {
                var boneMask = skirt.bones.Select(b => b && moved.Any(t => b.IsChildOf(t))).ToArray();
                var weights = skirt.sharedMesh.boneWeights;
                var mesh = new Mesh();
                try
                {
                    skirt.BakeMesh(mesh);
                    var frame = descriptor.transform.worldToLocalMatrix * skirt.transform.localToWorldMatrix;
                    var points = mesh.vertices.Select(frame.MultiplyPoint3x4).ToArray();
                    if (weights.Length != points.Length) continue;
                    float Weight(int i) => Skeleton.Of(weights[i], boneMask);
                    var faces = mesh.triangles;
                    for (int j = 0; j + 2 < faces.Length; j += 3)
                    {
                        int a = faces[j], b = faces[j + 1], c = faces[j + 2];
                        var ab = points[b] - points[a];
                        var ac = points[c] - points[a];
                        float area = ab.x * ac.y - ab.y * ac.x;
                        if (Mathf.Abs(area) < 1e-8f) continue;
                        for (int i = 0; i < samples.Length; i++)
                        {
                            var d = samples[i] - points[a];
                            float u = (d.x * ac.y - d.y * ac.x) / area;
                            float v = (ab.x * d.y - ab.y * d.x) / area;
                            if (u < 0 || v < 0 || u + v > 1) continue;
                            float z = points[a].z + u * ab.z + v * ac.z;
                            if (z >= farthest[i]) continue;
                            farthest[i] = z;
                            share[i] = (1 - u - v) * Weight(a) + u * Weight(b) + v * Weight(c);
                        }
                    }
                }
                finally { UnityEngine.Object.DestroyImmediate(mesh); }
            }
            bool BelowLimit(int start)
            {
                var hits = share.Skip(start).Take(9).Where(x => x.HasValue).Select(x => x.Value).ToArray();
                return hits.Length >= 3 && hits.Average() < .10f;
            }
            return BelowLimit(0) && BelowLimit(9);
        }

        static string N(float v, string format = "0") { return v.ToString(format, System.Globalization.CultureInfo.InvariantCulture); }
        static string YesNo(bool b) { return b ? "yes" : "no"; }
        static string OnOff(bool b) { return b ? "on" : "off"; }
        static string List(IEnumerable<string> x) { var a = x.Distinct().ToArray(); return a.Length == 0 ? "none" : string.Join(", ", a); }
        /// <summary>A version, or "unknown" if the text is anything else.</summary>
        static string Version(string v) { return v != null && Regex.IsMatch(v, @"^[0-9a-z][0-9A-Za-z.+-]{0,30}$") ? v : "unknown"; }
        static string Sdk() { var p = Package.GetAllRegisteredPackages().FirstOrDefault(x => x.name == "com.vrchat.avatars"); return Version(p != null ? p.version : null); }

        /// <summary>The component's settings as a request, the same text that the window would send.</summary>
        static string Of(PlotPhysics c) { var o = new JsonObject { { "schema", Api.Schema } }; if (c && c.adultConfirmed) o.Add("adult_confirmed", true); var s = c ? Request.Settings(x => x.get(c)) : Request.Settings(x => x.normal); o.Add("recipe", s["recipe"]); o.Add("options", s["options"]); return o.ToString(); }

        static JsonObject Numbers(Answer a) { return a != null && a.body.Has("measured") ? a.body["measured"] as JsonObject : null; }
        static bool Fresh(Answer a, float ml) { var m = Numbers(a); return m != null && Math.Abs(Convert.ToDouble(m["likely_ml"]) - ml) <= 5; }                    // the window rounds to 10 mL
        static string Measured(Answer a) { var m = Numbers(a); return m == null ? "" : " | measured: " + N(Convert.ToSingle(m["likely_ml"])) + " (" + N(Convert.ToSingle(m["low_ml"])) + " to " + N(Convert.ToSingle(m["high_ml"])) + ")"; }

        static readonly Regex Echo = new Regex("^Echo.*_Anchor$");                                                // where Echo Easy keeps its clones
        /// <summary>Does something above this bone stretch it more in one direction than in another?</summary>
        static bool Uneven(Transform t) { for (; t; t = t.parent) { var q = t.localScale; float a = Mathf.Abs(q.x), b = Mathf.Abs(q.y), c = Mathf.Abs(q.z); if (Mathf.Max(a, b, c) > 1.005f * Mathf.Min(a, b, c)) return true; } return false; }

        /// <summary>Tools that change avatars or their materials. Only these are named; anything else is counted, because loose scripts can have private names.</summary>
        static readonly string[][] Known = { new[] { "com.vrcfury.vrcfury", "VRCFury" }, new[] { "nadena.dev.modular-avatar", "Modular Avatar" }, new[] { "nadena.dev.ndmf", "NDMF" }, new[] { "com.anatawa12.avatar-optimizer", "Avatar Optimizer" }, new[] { "d4rkpl4y3r.d4rkavataroptimizer", "d4rk Avatar Optimizer" }, new[] { "com.poiyomi.toon", "Poiyomi" }, new[] { "com.poiyomi.pro", "Poiyomi Pro" }, new[] { "jp.lilxyzw.liltoon", "lilToon" } };
        static string Tools()
        {
            var all = Package.GetAllRegisteredPackages(); var l = new List<string>(); foreach (var k in Known) { var p = all.FirstOrDefault(x => x.name == k[0]); if (p != null) l.Add(k[1] + " " + Version(p.version)); }
            foreach (var k in new[] { new[] { "EchoEasyAbout, EchoEasy.Editor", "Version", "Echo Easy" }, new[] { "PortalLog, Assembly-CSharp-Editor", "ToolVersion", "Echo Portals" } }) { var t = Type.GetType(k[0]); var f = t != null ? t.GetField(k[1], BindingFlags.Public | BindingFlags.Static) : null; if (f != null) l.Add(k[2] + " " + Version(f.GetValue(null) as string)); }
            int others = TypeCache.GetTypesDerivedFrom<IVRCSDKPreprocessAvatarCallback>().Where(t => !t.IsAbstract).Select(t => t.Assembly).Distinct().Count(a => { if (a == typeof(SetupReport).Assembly || a.GetName().Name.StartsWith("EchoEasy")) return false; var p = Package.FindForAssembly(a); return p == null ? !a.GetName().Name.StartsWith("VRC") : !p.name.StartsWith("com.vrchat.") && Known.All(k => k[0] != p.name); });
            return (l.Count == 0 ? "none known" : string.Join(", ", l)) + " | others: " + others;
        }

        /// <summary>How the last build ended. BuildLog writes the file; only its fixed words, numbers and codes are taken over, because the rest of it names bones and clothes.</summary>
        static string LastBuild()
        {
            string t = BuildLog.Read(); if (t == null) return "none yet"; Func<string, string[]> all = p => Regex.Matches(t, p, RegexOptions.Multiline).Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
            string by = all(@"^Started by +(upload|Play mode|verify)").FirstOrDefault() ?? "unknown", step = all(@"^  ([a-z ]{3,40}?) \.+ stopped after \d+ ms\r?$").LastOrDefault(); var codes = all(@"^ERROR +\[(\w+)\]").Where(Problems.All.ContainsKey).ToArray(); double min = (DateTime.Now - File.GetLastWriteTime(BuildLog.File)).TotalMinutes;
            return by + ", " + (codes.Length > 0 || step != null ? "stopped" + (step != null ? " at \"" + step + "\"" : "") : all(@"^(Result) +done").Length > 0 || all(@"^(Verify) +ok").Length > 0 ? "done" : "did not finish") + " | codes: " + List(codes) + " | " + (min < 1 ? "just now" : min < 120 ? N((float)min) + " minutes ago" : min < 2880 ? N((float)min / 60) + " hours ago" : N((float)min / 1440) + " days ago");
        }

        static string Fx(VRCAvatarDescriptor d)
        {
            var own = d.customizeAnimationLayers && d.baseAnimationLayers != null ? d.baseAnimationLayers.Where(l => l.type == VRCAvatarDescriptor.AnimLayerType.FX && !l.isDefault).Select(l => l.animatorController).FirstOrDefault() : null; if (!own) return "none of its own";
            var over = own as AnimatorOverrideController; var fx = (over ? over.runtimeAnimatorController : own) as AnimatorController; var log = Regex.Match(BuildLog.Read() ?? "", @"^Write Defaults +(\d+) \D+?(\d+) off", RegexOptions.Multiline);
            return (fx ? fx.layers.Length + " layers" : "of an unusual kind") + " | write defaults in the last build: " + (log.Success ? "on " + log.Groups[1].Value + ", off " + log.Groups[2].Value : "unknown");
        }
    }
}
