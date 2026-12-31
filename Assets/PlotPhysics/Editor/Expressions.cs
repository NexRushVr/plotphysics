using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDK3.Dynamics.Constraint.Components;

namespace NexRush.PlotPhysics
{
    /// <summary>
    /// The in-game dials: one or two synced floats, one FX layer, one menu entry. Works on copies of the avatar's own files.
    /// One dial:  0 = still, middle = as set in the inspector, 1 = softest.   Two dials: strength (0 = still, 1 = as set) and softness (0 = firmest, 1 = softest).
    /// </summary>
    internal static class Expressions
    {
        public const string Dial = ToolInfo.Id + "/Dial", Strength = ToolInfo.Id + "/Strength", Softness = ToolInfo.Id + "/Softness";
        static readonly int FloatBits = VRCExpressionParameters.TypeCost(VRCExpressionParameters.ValueType.Float);
        internal static bool HasDial(PlotPhysics s) => s.slider && !s.light;
        public static int Bits(PlotPhysics s) { return HasDial(s) ? s.softnessDial ? 2 * FloatBits : FloatBits : 0; }
        static bool Ours(string n) { return n == Dial || n == Strength || n == Softness; }

        /// <summary>What VRChat uses for an avatar without a parameter list of its own: its emotes and face poses need these three.</summary>
        static VRCExpressionParameters.Parameter[] Defaults { get { return new[] { Of("VRCEmote", VRCExpressionParameters.ValueType.Int), Of("VRCFaceBlendH", VRCExpressionParameters.ValueType.Float), Of("VRCFaceBlendV", VRCExpressionParameters.ValueType.Float) }; } }
        static VRCExpressionParameters.Parameter Of(string name, VRCExpressionParameters.ValueType type) { return new VRCExpressionParameters.Parameter { name = name, valueType = type, defaultValue = 0, saved = true, networkSynced = true }; }
        /// <summary>Which of VRChat's defaults make way for ours on the uploaded copy, because the avatar has none of its own.</summary>
        public static string[] Replaces(PlotPhysics s, VRCAvatarDescriptor d)
        {
            var l = new List<string>(); if (HasDial(s) && !(d.customExpressions && d.expressionsMenu)) l.Add("Expressions Menu"); if ((HasDial(s) || !s.light && Clothes.Used(s).Count > 0) && !OwnFx(d)) l.Add("FX"); return l.ToArray();
        }
        static RuntimeAnimatorController OwnFx(VRCAvatarDescriptor d) { return d.customizeAnimationLayers && d.baseAnimationLayers != null ? d.baseAnimationLayers.Where(l => l.type == VRCAvatarDescriptor.AnimLayerType.FX && !l.isDefault).Select(l => l.animatorController).FirstOrDefault() : null; }
        /// <summary>The avatar's FX controller if nothing can be added to it: only an animator controller, or an override of one, that is saved as a file. Null = fine, or there is none.</summary>
        public static RuntimeAnimatorController BadFx(VRCAvatarDescriptor d) { var fx = OwnFx(d); if (!fx) return null; var over = fx as AnimatorOverrideController; var c = (over ? over.runtimeAnimatorController : fx) as AnimatorController; return c && AssetDatabase.GetAssetPath(c) != "" ? null : fx; }
        static BuildError NoFx(RuntimeAnimatorController fx) { return new BuildError("Nothing can be added to the FX controller \"" + fx.name + "\": it is not a normal animator controller, or it is not saved as a file. Save it in the project, or turn off \"In-game dial\" and link no clothes.", "fx_not_supported", fx.name); }

        /// <summary>Synced bits the avatar uses now, without ours.</summary>
        public static int Used(VRCAvatarDescriptor d)
        {
            if (!d.customExpressions || !d.expressionParameters || d.expressionParameters.parameters == null) return Defaults.Sum(p => VRCExpressionParameters.TypeCost(p.valueType));
            return d.expressionParameters.CalcTotalCost() - d.expressionParameters.parameters.Where(p => p != null && p.networkSynced && Ours(p.name)).Sum(p => VRCExpressionParameters.TypeCost(p.valueType));
        }
        /// <summary>The note for an avatar that has too many synced bits even without us, or null.</summary>
        public static Problem OverLimit(VRCAvatarDescriptor d) { int used = Used(d), max = VRCExpressionParameters.MAX_PARAMETER_COST; return used > max ? Problem.With("synced_bits_over_limit", used + " of " + max) : null; }
        /// <summary>VRCFury can squeeze parameters after us, so with it a full list is a warning and not a stop.</summary>
        public static bool CanCompress { get { return AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name.StartsWith("VRCFury-Editor")); } }
        /// <summary>Null when the dials fit.</summary>
        public static string Full(PlotPhysics s, VRCAvatarDescriptor d)
        {
            int used = Used(d), max = VRCExpressionParameters.MAX_PARAMETER_COST, bits = Bits(s); if (used + bits <= max) return null;
            return "The in-game dial needs " + bits + " bits of synced parameter space, but this avatar already uses " + used + " of " + max + ". Turn off \"In-game dial\", or free some parameters.";
        }

        public const float SwitchSeconds = 0.5f;                                     // a change of support is blended; below 0.35 s it would show as a jerk

        public static void Add(PlotPhysics s, float softness, VRCAvatarDescriptor d, List<RigBuilder.Drive> drives, TempFolder temp)
        {
            bool custom = d.customExpressions, two = s.softnessDial; var dials = !HasDial(s) ? new Dictionary<string, float>() : two ? new Dictionary<string, float> { { Strength, 1 }, { Softness, softness } } : new Dictionary<string, float> { { Dial, 0.5f } };
            if (HasDial(s)) Menu(s, d, custom, two, dials, temp);
            var fx = CopyFx(d, temp); AddLayer(fx, d.transform, drives, dials, s.support, Clothes.Levels(s)); temp.Save(fx); EditorUtility.SetDirty(d);
        }

        internal static void AddButt(PlotPhysicsButt hips, VRCAvatarDescriptor avatar, RigBuilder rig, TempFolder folder)
        {
            var dials = new Dictionary<string, float> { { ButtRig.Dial, .5f } };
            Menu(null, avatar, avatar.customExpressions, false, dials, folder, ButtRig.Dial, ButtRig.Label, "Butt");
            var fx = CopyFx(avatar, folder, "Butt");
            AddLayer(fx, avatar.transform, rig.drives, dials, (Support)hips.support, Array.Empty<Support>(), ButtRig.Dial, ButtRig.Label);
            folder.Save(fx);
            EditorUtility.SetDirty(avatar);
        }

        /// <summary>The first page of the avatar's menu is full. Then this entry moves to a second page, "More", together with ours.</summary>
        public static string MovesToMore(VRCAvatarDescriptor d) { var c = d.customExpressions && d.expressionsMenu ? d.expressionsMenu.controls : null; return c != null && c.Count >= VRCExpressionsMenu.MAX_CONTROLS ? c[c.Count - 1].name : null; }

        static void Menu(PlotPhysics s, VRCAvatarDescriptor d, bool custom, bool two, Dictionary<string, float> dials, TempFolder temp, string dial = Dial, string label = ToolInfo.Name, string prefix = "")
        {
            string full = s ? Full(s, d) : null; if (full != null) { if (!CanCompress) throw new BuildError(full, "parameters_full"); Debug.LogWarning("[" + ToolInfo.Name + "] " + full + " VRCFury is installed and may compress the parameters, so the build goes on.", d); }
            // parameter
            var ps = custom && d.expressionParameters ? UnityEngine.Object.Instantiate(d.expressionParameters) : ScriptableObject.CreateInstance<VRCExpressionParameters>();
            if (!(custom && d.expressionParameters)) ps.parameters = Defaults;
            var list = (ps.parameters ?? new VRCExpressionParameters.Parameter[0]).Where(p => p != null && (s ? !Ours(p.name) : p.name != dial)).ToList();
            foreach (var x in dials) list.Add(new VRCExpressionParameters.Parameter { name = x.Key, valueType = VRCExpressionParameters.ValueType.Float, defaultValue = x.Value, saved = true, networkSynced = true });
            ps.parameters = list.ToArray(); temp.Save(ps, prefix + "Parameters.asset");
            // menu
            VRCExpressionsMenu.Control entry;
            if (!two) entry = Radial(label, dial);
            else { var page = ScriptableObject.CreateInstance<VRCExpressionsMenu>(); page.Parameters = ps; page.controls.Add(Radial("Strength", Strength)); page.controls.Add(Radial("Softness", Softness)); temp.Save(page, "Dials.asset"); entry = Page(ToolInfo.Name, page); }
            var menu = custom && d.expressionsMenu ? UnityEngine.Object.Instantiate(d.expressionsMenu) : ScriptableObject.CreateInstance<VRCExpressionsMenu>();
            if (menu.controls.Count >= VRCExpressionsMenu.MAX_CONTROLS)
            {
                // The menu page is full: its last entry and ours move to a second page.
                var more = ScriptableObject.CreateInstance<VRCExpressionsMenu>(); more.Parameters = ps; int last = menu.controls.Count - 1; more.controls.Add(menu.controls[last]); more.controls.Add(entry); temp.Save(more, prefix + "More.asset");
                menu.controls[last] = Page("More", more);
            }
            else menu.controls.Add(entry);
            menu.Parameters = ps; temp.Save(menu, prefix + "Menu.asset");
            d.customExpressions = true; d.expressionParameters = ps; d.expressionsMenu = menu;
        }

        static VRCExpressionsMenu.Control Radial(string name, string parameter) { return new VRCExpressionsMenu.Control { name = name, type = VRCExpressionsMenu.Control.ControlType.RadialPuppet, parameter = new VRCExpressionsMenu.Control.Parameter { name = "" }, subParameters = new[] { new VRCExpressionsMenu.Control.Parameter { name = parameter } }, labels = new VRCExpressionsMenu.Control.Label[0], value = 1 }; }
        static VRCExpressionsMenu.Control Page(string name, VRCExpressionsMenu page) { return new VRCExpressionsMenu.Control { name = name, type = VRCExpressionsMenu.Control.ControlType.SubMenu, subMenu = page, parameter = new VRCExpressionsMenu.Control.Parameter { name = "" }, subParameters = new VRCExpressionsMenu.Control.Parameter[0], labels = new VRCExpressionsMenu.Control.Label[0], value = 1 }; }

        static AnimatorController CopyFx(VRCAvatarDescriptor d, TempFolder temp, string prefix = "")
        {
            var bad = BadFx(d); if (bad) throw NoFx(bad);
            var all = (d.baseAnimationLayers ?? new VRCAvatarDescriptor.CustomAnimLayer[0]).ToList(); int i = all.FindIndex(l => l.type == VRCAvatarDescriptor.AnimLayerType.FX);
            if (i < 0) { i = all.Count; all.Add(new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.FX, isDefault = true }); }
            if (!d.customizeAnimationLayers) for (int n = 0; n < all.Count; n++) { var o = all[n]; o.isDefault = true; o.animatorController = null; all[n] = o; }   // what was ignored before must stay ignored
            var layer = all[i]; var now = layer.isDefault ? null : layer.animatorController; AnimatorController copy; RuntimeAnimatorController use;
            if (!now) use = copy = temp.NewController(prefix + "FX.controller");
            else if (now is AnimatorController) use = copy = temp.CopyController((AnimatorController)now, prefix + "FX.controller");
            else
            {
                // An override controller: copy it and the controller below it, and carry the replaced clips over by position.
                var over = now as AnimatorOverrideController; var below = over ? over.runtimeAnimatorController as AnimatorController : null;
                copy = temp.CopyController(below, prefix + "FX.controller"); var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>(); over.GetOverrides(pairs);
                var a = below.animationClips; var b = copy.animationClips; var c = new AnimatorOverrideController(copy) { name = over.name };
                foreach (var p in pairs) { int n = Array.IndexOf(a, p.Key); if (n >= 0 && p.Value) c[b[n]] = p.Value; }
                temp.Save(c, "FX.overrideController"); use = c;
            }
            layer.isDefault = false; layer.isEnabled = true; layer.animatorController = use; all[i] = layer; d.baseAnimationLayers = all.ToArray(); d.customizeAnimationLayers = true; return copy;
        }

        static void AddLayer(AnimatorController fx, Transform root, List<RigBuilder.Drive> drives, Dictionary<string, float> dials, Support normal, Support[] levels, string dialParameter = Dial, string label = ToolInfo.Name)
        {
            foreach (var x in dials) if (fx.parameters.All(p => p.name != x.Key)) fx.AddParameter(new AnimatorControllerParameter { name = x.Key, type = AnimatorControllerParameterType.Float, defaultFloat = x.Value });
            foreach (var x in levels) if (fx.parameters.All(p => p.name != Clothes.Parameter(x))) fx.AddParameter(Clothes.Parameter(x), AnimatorControllerParameterType.Bool);   // set by the contacts, not synced
            bool defaults = WriteDefaults(fx); T Part<T>(T o) where T : UnityEngine.Object { o.hideFlags = HideFlags.HideInHierarchy; AssetDatabase.AddObjectToAsset(o, fx); return o; }
            // one clip per dial position; the weights of every constraint add up to 1 in each of them, and so in any blend
            Motion Clip(Support support, int dial)
            {
                var clip = new AnimationClip { name = label + " " + Presets.Label(support) + new[] { " still", "", " softest", " halfway" }[dial] };
                foreach (var c in drives) { var w = c.weights(dial, support); for (int i = 0; i < w.Length; i++) AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(AnimationUtility.CalculateTransformPath(c.constraint.transform, root), typeof(VRCPositionConstraint), "Sources.source" + i + ".Weight"), AnimationCurve.Constant(0, 1 / 60f, w[i])); }
                return Part(clip);
            }
            BlendTree Tree(string parameter, params Motion[] motions)
            {
                var t = Part(new BlendTree { name = parameter, blendType = BlendTreeType.Simple1D, blendParameter = parameter, useAutomaticThresholds = false });
                t.children = motions.Select((m, i) => new ChildMotion { motion = m, threshold = i / (motions.Length - 1f), timeScale = 1 }).ToArray(); return t;
            }
            var machine = Part(new AnimatorStateMachine { name = label });
            var states = new[] { normal }.Concat(levels).Select(x =>
            {
                var state = machine.AddState(Presets.Label(x)); state.writeDefaultValues = defaults;
                state.motion = dials.Count == 0 ? Clip(x, 1) : dials.Count == 1 ? Tree(dialParameter, Clip(x, 0), Clip(x, 1), Clip(x, 2)) : Tree(Strength, Clip(x, 0), Tree(Softness, Clip(x, 1), Clip(x, 3), Clip(x, 2))); return state;
            }).ToArray();
            machine.defaultState = states[0];
            // The firmest garment that is worn wins, also over a firmer normal setting; with none of them on, the normal setting counts.
            if (levels.Length > 0) for (int i = 0; i < states.Length; i++)
                {
                    var t = machine.AddAnyStateTransition(states[i]); t.canTransitionToSelf = false; t.hasExitTime = false; t.hasFixedDuration = true; t.duration = SwitchSeconds; t.interruptionSource = TransitionInterruptionSource.None;
                    if (i > 0) t.AddCondition(AnimatorConditionMode.If, 0, Clothes.Parameter(levels[i - 1])); for (int n = i; n < levels.Length; n++) t.AddCondition(AnimatorConditionMode.IfNot, 0, Clothes.Parameter(levels[n]));
                }
            fx.AddLayer(new AnimatorControllerLayer { name = label, defaultWeight = 1, stateMachine = machine });
        }

        /// <summary>For the build log: what WriteDefaults saw last.</summary>
        public static string Counted = "";
        /// <summary>Same Write Defaults setting as most of the avatar, because mixing the two can freeze other animations.</summary>
        static bool WriteDefaults(AnimatorController fx)
        {
            int on = 0, off = 0; void Count(AnimatorStateMachine m) { if (!m) return; foreach (var s in m.states) if (s.state) { if (s.state.writeDefaultValues) on++; else off++; } foreach (var c in m.stateMachines) Count(c.stateMachine); }
            foreach (var l in fx.layers) Count(l.stateMachine); Counted = on + " states of the FX have it on, " + off + " off; ours: " + (on >= off ? "on" : "off"); return on >= off;
        }
    }

    /// <summary>Generated files of one build. The SDK can only pack things that exist as files, so they live here until the upload is done.</summary>
    internal class TempFolder
    {
        public const string Root = "Assets/_" + ToolInfo.Id + "Temp";
        readonly string path;
        public TempFolder(string destination = null)
        {
            if (destination != null) { path = destination; return; }
            if (!AssetDatabase.IsValidFolder(Root)) AssetDatabase.CreateFolder("Assets", Root.Substring("Assets/".Length));
            path = Root + "/" + Guid.NewGuid().ToString("N"); AssetDatabase.CreateFolder(Root, path.Substring(Root.Length + 1));
        }
        public void Save(UnityEngine.Object o, string file) { o.name = Path.GetFileNameWithoutExtension(file); AssetDatabase.CreateAsset(o, path + "/" + file); }
        public void Save(UnityEngine.Object o) { EditorUtility.SetDirty(o); AssetDatabase.SaveAssetIfDirty(o); }
        public AnimatorController NewController(string file) { return AnimatorController.CreateAnimatorControllerAtPath(path + "/" + file).Also(c => { while (c.layers.Length > 0) c.RemoveLayer(0); }); }
        public AnimatorController CopyController(AnimatorController c, string file)
        {
            string from = AssetDatabase.GetAssetPath(c), to = path + "/" + file;
            if (!AssetDatabase.IsMainAsset(c)) to = path + "/" + Path.GetFileName(from);
            if (!AssetDatabase.CopyAsset(from, to)) throw new BuildError("The FX controller \"" + from + "\" could not be copied.", "fx_not_supported", from);
            var copy = AssetDatabase.LoadAllAssetsAtPath(to).OfType<AnimatorController>().FirstOrDefault(x => AssetDatabase.IsMainAsset(c) ? AssetDatabase.IsMainAsset(x) : x.name == c.name);
            if (!copy) throw new BuildError("The FX controller \"" + from + "\" could not be copied.", "fx_not_supported", from); return copy;
        }
        public static void DeleteAll() { if (AssetDatabase.IsValidFolder(Root)) AssetDatabase.DeleteAsset(Root); }
    }

    internal static class Small { public static T Also<T>(this T x, Action<T> f) { f(x); return x; } }
}
