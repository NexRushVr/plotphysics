using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;

namespace NexRush.PlotPhysics
{
    /// <summary>A problem the user can fix. The message is shown in the inspector and stops the build.</summary>
    internal class BuildError : Exception
    {
        public Transform left, right;                                                // a pair to offer in the inspector; never used without the user's click
        public string code;                                                          // stable word for tools
        public string[] about;                                                       // the names in the sentence
        public BuildError(string m, string code, params string[] about) : base(m) { this.code = code; this.about = about; }
    }

    /// <summary>One bone the rig moves, and the part of the movement it gets (body axes, x = outward).</summary>
    internal class Output
    {
        public Transform bone; public Matrix3 gain = Matrix3.One;
        public Func<Support, float> perSupport;                                      // set when the part follows from the skin weights and the support
        public bool Even { get { double f = gain.m[0, 0]; return f >= 0 && f <= 1 && (gain - Matrix3.One * f).Size < 1e-6; } }
        public float Part(Support s) { return perSupport != null ? perSupport(s) : (float)gain.m[0, 0]; }
    }

    /// <summary>Everything the tool needs to know about one avatar. Reads only, changes nothing.</summary>
    internal class Skeleton
    {
        public Transform root, chest, armL, armR, elbowL, elbowR;                    // elbow = the lower arm bone
        public Transform[] main = new Transform[2];                                  // left, right
        public List<Output>[] outputs = { new List<Output>(), new List<Output>() };  // per side: the main bone first, then any others
        public readonly List<Transform>[] beside = { new List<Transform>(), new List<Transform>() };   // per side: other breast bones in the same place as the main one. They share its skin and move with it
        public float height; public bool heightGuessed; public string found;         // how the bones were found
        public List<VRCPhysBone> remove = new List<VRCPhysBone>(), exclude = new List<VRCPhysBone>(), keep = new List<VRCPhysBone>();   // replaced; told to skip the breast; left alone
        public List<VRCPhysBone> stay = new List<VRCPhysBone>();                     // they seem to move the breast of an outfit, but it is not certain enough to replace them
        public List<string> unreadable = new List<string>();                         // meshes on the breast bones that Unity may not read
        public float turned;                                                         // degrees between the chest as it is now and as it is stored in the model
        public List<Component> rivals = new List<Component>();   // constraints of the avatar that place the same bones. Not touched, but reported.
        public string layoutCode;                                                    // one_bone, chain, main_and_upper, two_physbones, side_by_side or other
        public string layout;                                                        // what was found, in plain words
        public float Scale { get { return height / 1.70f; } }
        /// <summary>The rig can follow the swing of the arms. That needs both upper arms of a Humanoid rig, and an SDK whose constraints can smooth.</summary>
        public bool Arms { get { return armL && armR && RigBuilder.CanSmooth; } }
        /// <summary>The problem code when Arms is false.</summary>
        public string NoArmsCode { get { return RigBuilder.CanSmooth ? "arm_levers_need_humanoid" : "arm_levers_need_newer_sdk"; } }
        public string NoArms { get { return Problems.All[NoArmsCode].text[0] + " Everything else works."; } }

        static readonly Regex Breast = new Regex("breast|boob|bust(?!er)|oppai|opai|bosom|mune(?![a-z])|(?:left|right|(?<![a-z]))tit(?:s|ty|ties)?(?:(?![a-z])|(?=left|right|[lr](?![a-z])))|胸|乳|おっぱい|むね", RegexOptions.IgnoreCase);
        static readonly Regex NotBreast = new Regex("robust|combust|breastplate|collider|contact|target|constraint|armou?r|twist|end$", RegexOptions.IgnoreCase);
        static readonly Regex Secondary = new Regex("upper|top|sub|side|under|lower|helper|上|下", RegexOptions.IgnoreCase);
        static readonly Regex LeftName = new Regex("(^|[^a-z])(l|left)([^a-z]|$)|左", RegexOptions.IgnoreCase), RightName = new Regex("(^|[^a-z])(r|right)([^a-z]|$)|右", RegexOptions.IgnoreCase);
        static readonly Regex LeftCamel = new Regex("Left|[a-z]L$|^L[A-Z][a-z]"), RightCamel = new Regex("Right|[a-z]R$|^R[A-Z][a-z]");

        public static Skeleton Read(PlotPhysics s)
        {
            var d = s.GetComponent<VRCAvatarDescriptor>();
            if (!d) throw new BuildError("Put this component on the avatar's root object, next to the VRC Avatar Descriptor.", "component_not_on_root");
            // The steps build on each other, so their order matters.
            var k = new Skeleton { root = s.transform };
            // 1. Size. Needs the descriptor or the typed height. Fills height; all distances below are measured against it.
            Vector3 q = k.root.lossyScale; if (Mathf.Max(q.x, q.y, q.z) > 1.01f * Mathf.Min(q.x, q.y, q.z)) throw new BuildError("The avatar's root object has a different scale on each axis. Give it the same number on X, Y and Z.", "root_scale_uneven");
            k.heightGuessed = s.bodyHeight <= 0; k.height = k.heightGuessed ? d.ViewPosition.y / 0.93f : s.bodyHeight;   // eyes sit at about 93% of the body height; the view position is in world metres
            if (k.height < 0.05f) throw new BuildError("The body height cannot be worked out. Set the view position in the VRC Avatar Descriptor, or type the height under Fine tuning.", "height_unknown");
            // 2. The bone of each side. Needs height. Fills main, and outputs with the main bone first.
            var human = Human(k.root); k.Around(human);
            k.FindBones(s, human);
            for (int i = 0; i < 2; i++) { var own = k.outputs[i].FirstOrDefault(o => o.bone == k.main[i]); if (own != null) k.outputs[i].Remove(own); k.outputs[i].Insert(0, own ?? new Output { bone = k.main[i] }); }
            foreach (var b in k.Driven()) if (!b.IsChildOf(k.root)) throw new BuildError("\"" + b.name + "\" is not part of this avatar. Pick a breast bone from inside \"" + k.root.name + "\".", "bone_outside_avatar", b.name);
            // 3. What carries both sides. Needs main. Fills chest, the arms and turned.
            Transform get(HumanBodyBones h) { Transform t; return human.TryGetValue(h, out t) ? t : null; }
            var torso = new[] { get(HumanBodyBones.UpperChest), get(HumanBodyBones.Chest), get(HumanBodyBones.Spine) }.Where(t => t).ToArray();
            k.chest = torso.FirstOrDefault(t => k.main.All(b => b != t && b.IsChildOf(t)));
            if (!k.chest)
            {
                if (torso.Length > 0) { var bad = k.main.First(b => torso.All(t => b == t || !b.IsChildOf(t))); throw new BuildError("\"" + bad.name + "\" is not below the chest bone (\"" + torso[0].name + "\"). Pick the breast bone inside the avatar's armature.", "bone_not_below_chest", bad.name); }
                k.chest = CommonParent(k.main[0], k.main[1], k.root);                 // no humanoid rig: use what carries both bones
                if (!k.chest || k.chest == k.root) throw new BuildError("The breast bones do not share a chest bone. Set the model's rig to Humanoid, or pick bones inside the armature.", "no_shared_chest");
            }
            k.armL = get(HumanBodyBones.LeftUpperArm); k.armR = get(HumanBodyBones.RightUpperArm); k.elbowL = get(HumanBodyBones.LeftLowerArm); k.elbowR = get(HumanBodyBones.RightLowerArm); k.turned = k.Turned();
            // 4. The skin of the body. Needs main. Fills skin and its weights, which Chain, Tip, Share and FindPhysBones use.
            k.FindSkin(); var off = k.Driven().Where(k.OffChest).Select(b => b.name).ToArray(); if (off.Length > 0) throw new BuildError("\"" + string.Join("\", \"", off) + "\" is not on the chest. Pick the breast bones: below the neck, in front of the chest bone. If the avatar has none, this tool cannot move its chest.", "bone_not_on_chest", off);
            // 5. The avatar's PhysBones. Needs chest and skin, and only the bones that were found so far: Share may add one below them. Fills remove, exclude, keep, stay and layout.
            k.FindPhysBones();
            // 6. How much each bone gets. Needs skin. May add a main bone below each bone from step 2, so everything that asks for ALL moved bones comes after this.
            if (s.extraBones.Count == 0) k.Share(s.support); else k.sharing = "Shared as set by hand under Fine tuning.";
            if (k.layoutCode == "one_bone" && k.outputs[0].Count > 1) { k.layoutCode = "chain"; k.layout = k.layout.Replace(OneBone, ChainOfBones); }       // the second bone has no breast name, so only the skin showed it
            // 7. What else places those bones. Needs the complete outputs. Fills rivals.
            k.FindRivals();
            return k;
        }

        public IEnumerable<Transform> Driven() { return outputs.SelectMany(o => o.Select(x => x.bone)).Concat(hipCentre); }

        /// <summary>Humanoid bones by role. Falls back to the names stored in the model when the Animator is asleep.</summary>
        static Dictionary<HumanBodyBones, Transform> Human(Transform root)
        {
            var r = new Dictionary<HumanBodyBones, Transform>(); var a = root.GetComponent<Animator>();
            if (!a || !a.avatar || !a.avatar.isHuman) return r;
            var byName = root.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            foreach (var h in a.avatar.humanDescription.human)
            {
                Transform t; HumanBodyBones b;
                if (Enum.TryParse(h.humanName.Replace(" ", ""), out b) && byName.TryGetValue(h.boneName, out t)) r[b] = t;
            }
            if (a.isActiveAndEnabled) for (int i = 0; i < (int)HumanBodyBones.LastBone; i++) { var t = a.GetBoneTransform((HumanBodyBones)i); if (t) r[(HumanBodyBones)i] = t; }
            return r;
        }

        // ---- what is not the chest ----
        Transform neck, spine, butt; Vector3 front; readonly List<Transform> away = new List<Transform>(), shoulders = new List<Transform>(), ends = new List<Transform>();      // ends: hands and feet
        static readonly Regex NeckName = new Regex("(^|[^a-z])(neck|head)([^a-z]|$)|首|頭", RegexOptions.IgnoreCase);
        /// <summary>Notes the parts of the body that never carry a breast bone. Without a Humanoid rig only a bone named neck or head is known, and no heights are compared.</summary>
        void Around(Dictionary<HumanBodyBones, Transform> human)
        {
            Func<HumanBodyBones, Transform> of = b => { Transform t; return human.TryGetValue(b, out t) ? t : null; }; butt = of(HumanBodyBones.Hips); spine = of(HumanBodyBones.Spine); neck = of(HumanBodyBones.Neck) ? of(HumanBodyBones.Neck) : of(HumanBodyBones.Head);
            foreach (var b in new[] { neck, of(HumanBodyBones.Head), of(HumanBodyBones.LeftUpperArm), of(HumanBodyBones.RightUpperArm) }) if (b) away.Add(b); foreach (var b in new[] { of(HumanBodyBones.LeftShoulder), of(HumanBodyBones.RightShoulder) }) if (b) shoulders.Add(b); foreach (var b in new[] { of(HumanBodyBones.LeftHand), of(HumanBodyBones.RightHand), of(HumanBodyBones.LeftFoot), of(HumanBodyBones.RightFoot) }) if (b) ends.Add(b);
            Transform l = of(HumanBodyBones.LeftUpperArm), r = of(HumanBodyBones.RightUpperArm); front = l && r && neck && spine ? Vector3.Cross(r.position - l.position, neck.position - spine.position).normalized : root.rotation * Vector3.forward;
            if (human.Count == 0) away.AddRange(root.GetComponentsInChildren<Transform>(true).Where(t => t != root && NeckName.IsMatch(t.name) && !Breast.IsMatch(t.name)));
        }
        /// <summary>On the head, the neck or an arm: ears, hair, horns, collars, hands.</summary>
        bool Elsewhere(Transform t) { return away.Any(t.IsChildOf); }
        /// <summary>Metres above a bone, measured along the spine, so it also holds for an avatar that is bent or lying.</summary>
        float Above(Vector3 point, Transform joint) { return Vector3.Dot(point - joint.position, (neck.position - spine.position).normalized); }
        bool OverNeck(Vector3 point) { return neck && spine && Above(point, neck) >= 0; }
        /// <summary>Certainly not a breast bone. Then nothing is built, because the wrong part of the avatar would swing. Needs chest and skin.</summary>
        bool OffChest(Transform b)
        {
            if (Elsewhere(b) || neck && spine && butt && Above(b.position, butt) <= 0) return true; int i = Array.IndexOf(main, b); if (i < 0) return false;
            var tip = Tip(i); return OverNeck(b.position) && OverNeck(tip) || Vector3.Dot(tip - chest.position, front) <= 0;      // wings and backpacks sit behind the chest bone
        }

        void FindBones(PlotPhysics s, Dictionary<HumanBodyBones, Transform> human)
        {
            main[0] = s.leftBone; main[1] = s.rightBone;
            foreach (var e in s.extraBones) if (e != null && e.bone) outputs[Side(e.bone) > 0 ? 1 : 0].Add(new Output { bone = e.bone, gain = Matrix3.FromRows(new[] { e.outward.x, e.outward.y, e.outward.z, e.up.x, e.up.y, e.up.z, e.forward.x, e.forward.y, e.forward.z }) * e.follow });
            if (main[0] && main[1])
            {
                if (main[0] == main[1]) throw new BuildError("Left and right are the same bone (\"" + main[0].name + "\"). Pick one bone per side.", "same_bone", main[0].name);
                found = "chosen by you"; FindBeside(s); return;
            }
            Transform top = null; foreach (var h in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest }) if (!top) human.TryGetValue(h, out top);
            var taken = new HashSet<Transform>(human.Values); var scope = (top ? top : root).GetComponentsInChildren<Transform>(true).Where(t => t != root && !taken.Contains(t) && !InClone(t) && !Elsewhere(t)).ToArray();
            var named = scope.Where(t => Breast.IsMatch(t.name) && !NotBreast.IsMatch(t.name)).ToArray();
            for (int side = 0; side < 2; side++)
            {
                if (main[side]) continue;
                // topmost named bones of this side; a bone on the middle line that carries both sides is skipped
                var c = named.Where(t => Side(t) == (side == 0 ? -1 : 1)).ToArray(); c = c.Where(t => !c.Any(o => o != t && t.IsChildOf(o))).ToArray();
                if (c.Length == 0) continue;
                var first = c.Where(t => !Secondary.IsMatch(t.name)).ToArray(); if (first.Length == 0) first = c;
                if (first.Length > 1 && first.All(t => SamePlace(t, first[0]))) first = first.OrderBy(t => Followed(t) ? 0 : 1).Take(1).ToArray();       // several in one place move together, see FindBeside. One that no mesh follows does not lead
                if (first.Length > 1) throw new BuildError("Several bones could be the " + (side == 0 ? "left" : "right") + " breast: " + string.Join(", ", first.Select(t => t.name)) + ". Drag the right one into \"" + (side == 0 ? "Left" : "Right") + " bone\".", "bones_ambiguous", first.Select(t => t.name).ToArray());
                main[side] = first[0];
                if (s.extraBones.Count == 0) foreach (var t in c) if (t != main[side]) outputs[side].Add(new Output { bone = t, gain = Matrix3.One * 0.5 });   // a separate upper bone: measured surfaces near the top follow by about half
            }
            if (main[0] && main[1])
            {
                found = "found by name"; if (outputs[0].Count != outputs[1].Count) throw new BuildError("The left and right breast have a different number of bones. Drag the main bones into \"Left bone\" and \"Right bone\".", "bones_uneven"); FindBeside(s); return;
            }
            // no usable names: offer one mirrored pair on the front of the chest, below the neck, but let the user decide
            var pairs = new List<Transform[]>(); float h2 = height > 0 ? height : 1.7f;
            var free = scope.Where(t => t.parent && taken.Contains(t.parent) && !shoulders.Any(t.IsChildOf) && !OverNeck(t.position) && !OverNeck(EndOf(t)) && Mathf.Abs(Local(t).x) > 0.02f * h2 && Forward(EndOf(t)) > Local(t.parent).z + 0.03f * h2).ToArray();
            foreach (var a in free) foreach (var b in free) if (Local(a).x < 0 && Local(b).x > 0 && a.parent == b.parent && (Vector3.Scale(Local(a), new Vector3(-1, 1, 1)) - Local(b)).magnitude < 0.01f * h2) pairs.Add(new[] { a, b });
            string missing = !main[0] && !main[1] ? "No breast bones were found" : "Only the " + (main[0] ? "left" : "right") + " breast bone was found";
            var pair = pairs.Count == 1 && !main[0] && !main[1] ? pairs[0] : null; main[0] = main[1] = null;
            throw new BuildError(missing + ". Drag the bones into \"Left bone\" and \"Right bone\"." + (pair != null ? " Is it \"" + pair[0].name + "\" and \"" + pair[1].name + "\"?" : " If the avatar has none, add the component \"" + ToolInfo.Name + " Smooth body weight painting\" and tick \"Add chest bones\"."), "bones_not_found") { left = pair != null ? pair[0] : null, right = pair != null ? pair[1] : null };
        }

        bool SamePlace(Transform a, Transform b) { return (a.position - b.position).magnitude < 0.03f * Scale; }
        /// <summary>
        /// Some makers give a breast two bones that start in the same place and divide the skin between them. Moving one of them would leave the skin of the other behind, so each gets the whole
        /// movement. An upper or side bone that only starts there and leads somewhere else keeps its own part. Bones shared out by hand stay as they are. Needs main and outputs.
        /// </summary>
        void FindBeside(PlotPhysics s)
        {
            for (int i = 0; i < 2; i++)
            {
                var m = main[i]; Func<Transform, bool> same = t => t != m && t != main[1 - i] && Side(t) == Side(m) && SamePlace(t, m) && (!Secondary.IsMatch(t.name) || (EndOf(t) - EndOf(m)).magnitude < 0.03f * Scale);
                beside[i].AddRange(outputs[i].Select(o => o.bone).Concat(m.parent ? m.parent.Cast<Transform>().Where(t => Breast.IsMatch(t.name) && !NotBreast.IsMatch(t.name) && same(t) && Followed(t)) : new Transform[0]).Where(same).Distinct());
                if (s.extraBones.Count == 0) foreach (var t in beside[i]) { outputs[i].RemoveAll(o => o.bone == t); outputs[i].Add(new Output { bone = t }); }
            }
        }
        /// <summary>The bone, and those that share its place if it is a main bone.</summary>
        Transform[] WithBeside(Transform b) { int i = Array.IndexOf(main, b); return i < 0 ? new[] { b } : new[] { b }.Concat(beside[i]).ToArray(); }
        /// <summary>The main bone. Of several in the same place, the one that holds most of the tip: turning another one would move next to nothing.</summary>
        public Transform Leading(int side)
        {
            Vector3 tip; BoneWeight[] near; if (beside[side].Count == 0 || !Front(main[side], out tip, out near)) return main[side];
            return WithBeside(main[side]).OrderByDescending(t => { var on = skinBones.Select(b => b && b.IsChildOf(t)).ToArray(); return near.Sum(w => Of(w, on)); }).First();
        }

        Vector3 Local(Transform t) { return Quaternion.Inverse(root.rotation) * (t.position - root.position); }
        float Forward(Vector3 world) { return (Quaternion.Inverse(root.rotation) * (world - root.position)).z; }

        /// <summary>-1 = the avatar's left, 1 = right, 0 = middle. Position decides; names only help close to the middle line.</summary>
        int Side(Transform t)
        {
            float x = Local(t).x; if (Mathf.Abs(x) > 0.012f * height) return x < 0 ? -1 : 1;
            bool l = LeftName.IsMatch(t.name) || LeftCamel.IsMatch(t.name), r = RightName.IsMatch(t.name) || RightCamel.IsMatch(t.name);
            return l == r ? 0 : l ? -1 : 1;
        }

        HashSet<Transform> swinging;
        /// <summary>A PhysBone starts at this bone. Below a breast bone that is usually cloth or jewellery, not the end of the breast.</summary>
        bool Swings(Transform t) { if (swinging == null) swinging = new HashSet<Transform>(root.GetComponentsInChildren<VRCPhysBone>(true).Select(RootOf)); return swinging.Contains(t); }

        /// <summary>The bone and the bones after it, up to the tip. Side branches such as an upper bone are not part of it.</summary>
        public Transform[] Chain(Transform b)
        {
            var r = new List<Transform> { b };
            while (true)
            {
                var next = r[r.Count - 1].Cast<Transform>().Where(x => (x.position - b.position).magnitude < 0.25f * Scale && (Breast.IsMatch(x.name) || !Breast.IsMatch(b.name))).OrderByDescending(x => skin && !Secondary.IsMatch(x.name) ? Carries(x) : 0).ThenBy(x => Secondary.IsMatch(x.name) ? 1 : 0).ThenBy(x => Swings(x) ? 1 : 0).ThenByDescending(x => Forward(x.position)).FirstOrDefault();
                if (!next) return r.ToArray(); r.Add(next);
            }
        }

        /// <summary>Where the bones end: the last bone of the chain, or 7 cm ahead if there is no chain.</summary>
        Vector3 EndOf(Transform b) { var t = Chain(b).Last(); return Forward(t.position) > Forward(b.position) + 0.01f * Scale ? t.position : Ahead(b); }
        Vector3 Ahead(Transform b) { return b.position + root.rotation * new Vector3(0, 0, 0.07f * Scale); }

        /// <summary>
        /// The tip of one breast (0 = left). An end bone counts if it agrees with the skin to about 3 cm. If there is none, or it sits somewhere else, the frontmost skin of the
        /// body decides, never clothes in front of it. Only without readable skin the bones are all there is.
        /// </summary>
        internal Func<int, Vector3> tipOverride;
        internal Transform[] upperLegs;
        internal readonly List<Transform> hipCentre = new List<Transform>();
        internal readonly Dictionary<Transform, Transform> hipStableParents = new Dictionary<Transform, Transform>();
        internal readonly Dictionary<Transform, Vector2> hipDipShares = new Dictionary<Transform, Vector2>();
        internal bool hipAdjacentTransferCapped;
        internal ButtRig.SkinTransfer hipSkin;
        internal readonly List<Output> hipThigh = new List<Output>();
        public Vector3 Tip(int side)
        {
            if (tipOverride != null) return tipOverride(side);
            var chain = Chain(main[side]); var last = chain.Last(); bool leaf = !Marker(last); Vector3 front; BoneWeight[] near;
            if (!Front(main[side], out front, out near)) return leaf ? Ahead(last) : EndOf(main[side]);
            return !leaf && (last.position - front).magnitude < 0.03f * Scale ? last.position : front;
        }
        /// <summary>An end bone only marks a place: it carries (almost) no skin of the body.</summary>
        bool Marker(Transform t) { return !main.Contains(t) && (skin ? Carries(t) < 0.5f : EndName.IsMatch(t.name)); }
        static readonly Regex EndName = new Regex("end|tip|nub|先", RegexOptions.IgnoreCase);

        /// <summary>The bone that hands turn: the last one of the chain that the rig moves, or a constraint would undo it.</summary>
        public Transform TouchBone(int side)
        {
            var t = Leading(side); var chain = Chain(t); foreach (var o in outputs[side]) if (chain.Contains(o.bone) && o.bone.IsChildOf(t)) t = o.bone; return t;
        }
        /// <summary>The bone below it that leads to the tip, or null if there is none. Then touch needs an end point of its own.</summary>
        public Transform TouchChild(int side)
        {
            var b = TouchBone(side); var chain = Chain(b); return chain.Length > 1 && (chain.Last().position - Tip(side)).magnitude < 0.04f * Scale && (chain.Last().position - b.position).magnitude > 0.02f * Scale ? chain[1] : null;
        }
        /// <summary>In plain words, if a bone sits so close to the tip that turning it moves next to nothing.</summary>
        public string ShortTouch
        {
            get
            {
                for (int i = 0; i < 2; i++) { var b = TouchBone(i); if ((Tip(i) - b.position).magnitude < 0.02f * Scale) return "Touch will hardly do anything: \"" + b.name + "\" sits less than 2 cm from the tip of the breast, so turning it moves next to nothing. A bone closer to the chest works better."; }
                return null;
            }
        }

        /// <summary>The first bone above the tip that branches off below the left or right bone, or null.</summary>
        Transform Upper(int side) { var chain = Chain(main[side]); return main[side].GetComponentsInChildren<Transform>(true).FirstOrDefault(t => !chain.Contains(t) && Secondary.IsMatch(t.name) && Breast.IsMatch(t.name)); }

        public string sharing;                                                       // how the movement is shared between the bones of one side, in plain words
        /// <summary>
        /// One bone: it gets the whole movement. A root bone with a main bone below it: the main bone gets all, the root bone a part that depends on how the
        /// skin at the tip is weighted, so the skin near the chest wall moves less than the tip. A lower bone in the same place that holds more of the base than of the tip is no main bone. Other bones have no constraint and ride on their parent.
        /// Works for one or two PhysBones per side alike. If no mesh can be read, the topmost bone gets everything.
        /// </summary>
        void Share(Support support)
        {
            var rule = Presets.Bones(); var second = new Transform[2]; float sum = 0, all = 0; bool same = !cut;         // the lower bone's part of the tip, and of the whole breast
            for (int i = 0; i < 2; i++) { float c; second[i] = MainBelow(main[i], out c); if (!second[i]) { splitGuessed = cut && main[i].Cast<Transform>().Any(t => Carries(t) > 0.02f * Carries(main[i])); sharing = "The whole breast moves as one."; return; } sum += c / 2; if (!cut) all += Carries(second[i]) / Carries(main[i]) / 2; same &= SamePlace(main[i], second[i]); }
            if (sum < rule.ignore_c_below || same && sum < all) { sharing = "The whole breast moves as one."; return; }
            float share = rule.Root(support, sum); for (int i = 0; i < 2; i++) { outputs[i][0].gain = Matrix3.One * share; outputs[i][0].perSupport = x => rule.Root(x, sum); outputs[i].Add(new Output { bone = second[i], gain = Matrix3.One }); }
            splitGuessed = cut; sharing = second[0].name + " gets the full movement, " + main[0].name + " gets " + (share * 100).ToString("0") + "% of it (" + (cut ? "a typical value, no skin was found there to read it from" : "from the skin weights") + ").";
        }

        SkinnedMeshRenderer skin; Hung read; Transform[] skinBones; float[] weightOf;   // the body mesh, or null if none can be read; the mesh whose skin is read: the body, or the piece of skin an outfit brings; which bone carries how much of it
        readonly HashSet<SkinnedMeshRenderer> person = new HashSet<SkinnedMeshRenderer>();                 // all meshes that are the person's own skin, as far as it was needed to know
        bool cut;                                                                    // the skin of the breast is not there. skinBones and weightOf then hold everything that hangs on the breast, clothes too
        /// <summary>Nothing shows how the two bones of a side share the movement, so a typical value is used.</summary>
        public bool splitGuessed;
        void FindSkin()
        {
            // Clothes can carry more breast vertices than the body, but only the body also covers arms, hands and legs: take the mesh that follows most bones.
            var below = new HashSet<Transform>(main.SelectMany(WithBeside).SelectMany(m => m.GetComponentsInChildren<Transform>(true))); var named = below.Where(b => Breast.IsMatch(b.name)).ToArray(); int most = 0; var all = new List<Hung>(); var twins = new Dictionary<Transform, Transform>();
            Func<Transform, Transform> twin = b => { if (!b || below.Contains(b)) return b; Transform t; if (!twins.TryGetValue(b, out t)) twins[b] = t = Original(b, named) ?? b; return t; };
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!r.sharedMesh) continue; var h = new Hung { r = r, real = r.bones }; h.bones = h.real.Select(twin).ToArray(); h.on = h.bones.Select(b => b && below.Contains(b)).ToArray(); if (!h.on.Contains(true)) continue; bool own = h.real.Any(b => b && below.Contains(b));
                if (!r.sharedMesh.isReadable) { if (own) unreadable.Add(r.name); continue; } h.w = r.sharedMesh.boneWeights; if (h.w.Sum(x => Of(x, h.on)) < 5) continue; all.Add(h); if (!own) continue;
                var used = new HashSet<int>(h.w.Select(x => x.boneIndex0)); if (used.Count <= most) continue; most = used.Count; skin = r; read = h;
            }
            if (!skin) return; person.Add(skin); bool missing = Missing(all, read); if (missing || !Ends(read)) Person(all, missing);
            skinBones = cut ? all.SelectMany(h => h.bones).ToArray() : read.bones; weightOf = cut ? all.SelectMany(h => h.PerBone()).ToArray() : read.PerBone();
        }

        /// <summary>A mesh and what of it hangs on the breast. real: its bones; bones: the avatar's own bones they stand for, when an outfit brings a copy of them; on: which of those are breast.</summary>
        class Hung
        {
            public SkinnedMeshRenderer r; public Transform[] real, bones; public bool[] on; public BoneWeight[] w; Vector3[] at;
            /// <summary>Where a point is: right, up, forward from the avatar's root, in metres.</summary>
            public Func<int, Vector3> Place(Skeleton k)
            {
                var v = r.sharedMesh.vertices; var bind = r.sharedMesh.bindposes; var m = real.Select((b, i) => b && i < bind.Length ? b.localToWorldMatrix * bind[i] : Matrix4x4.identity).ToArray();
                return i => { var x = w[i]; return k.Local(m[x.boneIndex0].MultiplyPoint3x4(v[i]) * x.weight0 + m[x.boneIndex1].MultiplyPoint3x4(v[i]) * x.weight1 + m[x.boneIndex2].MultiplyPoint3x4(v[i]) * x.weight2 + m[x.boneIndex3].MultiplyPoint3x4(v[i]) * x.weight3); };
            }
            /// <summary>The points that follow the breast.</summary>
            public Vector3[] At(Skeleton k) { if (at == null) { var place = Place(k); at = Enumerable.Range(0, w.Length).Where(i => Of(w[i], on) > 0.3f).Select(place).ToArray(); } return at; }
            public float[] PerBone() { var s = new float[bones.Length]; Action<int, float> add = (b, x) => { if (b < s.Length) s[b] += x; }; foreach (var x in w) { add(x.boneIndex0, x.weight0); add(x.boneIndex1, x.weight1); add(x.boneIndex2, x.weight2); add(x.boneIndex3, x.weight3); } return s; }
        }

        Vector2[] middles;
        /// <summary>
        /// Finished avatars often have the body cut away below the clothes, and the edge that is left says nothing about the breast. Skin that is there has a point within 3 cm of the middle
        /// of each breast, seen from the front, and one within 5 cm on each side of it: above and below, inward and outward. On 23 whole bodies it is 1.7 and 3.6 cm at most. Where the middle is, everything that hangs on the breast tells, counted in squares of 1 cm, or a button with many points would outweigh a shirt.
        /// </summary>
        bool Missing(List<Hung> all, Hung skin)
        {
            float step = 0.01f * Scale; if (middles == null) middles = new[] { -1, 1 }.Select(s => new HashSet<Vector2Int>(all.SelectMany(h => h.At(this)).Where(p => p.x * s > 0).Select(p => Vector2Int.FloorToInt((Vector2)p / step)))).Where(q => q.Count > 0).Select(q => q.Aggregate(Vector2.zero, (sum, x) => sum + x + Vector2.one / 2) * step / q.Count).ToArray();
            float behind = Local(chest).z - 0.02f * Scale; var signs = new[] { -1, 1 };                                     // behind: some bodies have points on the back that follow the breast
            return middles.Any(m => { var near = skin.At(this).Where(p => p.z > behind).Select(p => ((Vector2)p - m) / Scale).Where(v => v.magnitude < 0.05f).ToArray(); return !near.Any(v => v.magnitude < 0.03f) || signs.Any(x => signs.Any(y => !near.Any(v => v.x * x >= 0 && v.y * y >= 0))); });
        }
        /// <summary>Whether a mesh reaches the hands or the feet, as a body does. Only for a Humanoid rig.</summary>
        bool Ends(Hung h) { var used = new HashSet<int>(h.w.Select(x => x.boneIndex0)); return h.real.Where((b, i) => b && used.Contains(i)).Any(b => ends.Any(b.IsChildOf)); }
        /// <summary>Looks for the person's own skin, by the same rule as the Smooth body weight painting. If it has no breast and no outfit brings that piece, the breast counts as cut away. missing: the mesh that is read now has none.</summary>
        void Person(List<Hung> all, bool missing)
        {
            var pieces = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.sharedMesh && r.sharedMesh.isReadable && (r == skin || !InClone(r.transform))).Select(r => all.FirstOrDefault(h => h.r == r) ?? new Hung { r = r, real = r.bones, w = r.sharedMesh.boneWeights, on = new bool[0] }).Where(h => h.w.Length > 0)
                .Select(h => new BodySkin.Piece { r = h.r, triangles = h.r.sharedMesh.triangles, bones = h.real, main = i => h.w[i].boneIndex0, breast = h.w.Select(x => Of(x, h.on)).ToArray(), points = h.r.sharedMesh.vertices, size = h.r.transform.lossyScale.x, place = () => { var place = h.Place(this); return Enumerable.Range(0, h.w.Length).Select(i => place(i) / Scale).ToArray(); } }).ToList();
            var found = new BodySkin(pieces, root, Local(chest).z / Scale - 0.02f).pieces; bool known = found.Count > 0 && found[0].ends;                            // known: there is a mesh that reaches the hands or the feet
            if (!missing && (!known || found[0].human <= pieces.First(p => p.r == skin).human || all.Any(h => found.Any(p => p.r == h.r) && !Missing(all, h)))) return;       // what is read now is skin, or as good as skin: a garment is only refused if it is certain that the body below it is cut away
            if (known) { skin = found[0].r; person.Clear(); person.UnionWith(found.Select(p => p.r)); }
            var whole = all.Where(h => person.Contains(h.r) && !Missing(all, h)).OrderByDescending(h => h.At(this).Length).FirstOrDefault(); if (whole != null) read = whole; else { cut = true; read = all.FirstOrDefault(h => h.r == skin); }
        }
        /// <summary>Body skin carried by a bone and everything below it. Bones that only move clothes or jewellery have none.</summary>
        float Carries(Transform t) { return Below(t, skinBones, weightOf); }
        static float Below(Transform t, Transform[] bones, float[] weight) { float s = 0; for (int i = 0; i < bones.Length; i++) if (bones[i] && bones[i].IsChildOf(t)) s += weight[i]; return s; }

        readonly Dictionary<Transform, KeyValuePair<Vector3, BoneWeight[]>> fronts = new Dictionary<Transform, KeyValuePair<Vector3, BoneWeight[]>>();
        /// <summary>The frontmost skin that follows a bone or the bones below it: the middle of the points around it, in the world, and their weights.</summary>
        bool Front(Transform top, out Vector3 tip, out BoneWeight[] near)
        {
            tip = Vector3.zero; near = null; if (!skin || cut) return false; KeyValuePair<Vector3, BoneWeight[]> known; if (fronts.TryGetValue(top, out known)) { tip = known.Key; near = known.Value; return near != null; }
            var tops = WithBeside(top); var mine = skinBones.Select(b => b && tops.Any(t => b.IsChildOf(t) && !Hangs(b, t))).ToArray(); var weights = read.w; var at = read.Place(this);
            var points = Enumerable.Range(0, weights.Length).Where(i => Of(weights[i], mine) > 0.3f).Select(i => new { i, p = at(i) }).ToArray(); if (points.Length == 0) { fronts[top] = new KeyValuePair<Vector3, BoneWeight[]>(tip, null); return false; }
            var first = points.OrderByDescending(x => x.p.z).First().p; var around = points.Where(x => (x.p - first).magnitude < 0.01f * Scale).ToArray();   // a centimetre around the frontmost point
            var middle = around.Aggregate(Vector3.zero, (q, x) => q + x.p) / around.Length; tip = root.position + root.rotation * middle; near = around.Select(x => weights[x.i]).ToArray(); fronts[top] = new KeyValuePair<Vector3, BoneWeight[]>(tip, near); return true;
        }

        /// <summary>Part of a ribbon or the like: between the bone and the breast bone, a PhysBone starts at something without a breast name, although the breast has a PhysBone or a clear name of its own.</summary>
        bool Hangs(Transform bone, Transform top) { if (!main.Any(m => Swings(m) || Breast.IsMatch(m.name))) return false; for (var t = bone; t && t != top; t = t.parent) if (Swings(t) && !Breast.IsMatch(t.name)) return true; return false; }

        /// <summary>The bone directly below the given one whose branch holds most of the skin at the tip, and its part of the breast weight there (c).</summary>
        Transform MainBelow(Transform top, out float c)
        {
            c = 0; if (cut) return LikelyBelow(top, out c); Vector3 tip; BoneWeight[] near; if (!Front(top, out tip, out near)) return null; var mine = skinBones.Select(b => b && b.IsChildOf(top)).ToArray();
            float whole = near.Sum(x => Of(x, mine)); Transform best = null;
            foreach (Transform t in top) { var on = skinBones.Select(b => b && b.IsChildOf(t)).ToArray(); float part = near.Sum(x => Of(x, on)) / whole; if (part > c) { c = part; best = t; } }
            // a root bone without skin of its own and with nothing beside the main bone is only a hinge: then one bone is enough
            return best && Carries(top) - Carries(best) > 0.01f * Carries(top) ? best : null;
        }
        /// <summary>The same where no skin is left to read: the branch that carries most of everything that hangs on the breast, if that is a quarter or more, with a typical part. Bodies whose two bones share the tip have 30% or more there, bones for a nipple or the upper edge up to 19%.</summary>
        Transform LikelyBelow(Transform top, out float c)
        {
            c = Presets.Bones().typical_c; float whole = Carries(top); var best = top.Cast<Transform>().OrderByDescending(Carries).FirstOrDefault(); if (!best || whole <= 0) return null; float part = Carries(best) / whole; return part >= 0.25f && part < 0.99f ? best : null;
        }
        /// <summary>Meshes other than the body that cover the breast.</summary>
        public IEnumerable<SkinnedMeshRenderer> Covering()
        {
            var body = new HashSet<Transform>(main.SelectMany(WithBeside).SelectMany(m => m.GetComponentsInChildren<Transform>(true))); var own = body.Where(b => Breast.IsMatch(b.name)).ToArray();
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (person.Contains(r) || !r.sharedMesh || !r.sharedMesh.isReadable || InClone(r.transform)) continue; var on = r.bones.Select(b => b && (body.Contains(b) || CopyInOutfit(b, own))).ToArray();
                if (on.Contains(true) && r.sharedMesh.boneWeights.Count(w => Of(w, on) > 0.3f) > 20) yield return r;
            }
        }
        /// <summary>The mesh of the body, or null if none can be read.</summary>
        public SkinnedMeshRenderer Skin { get { return skin; } }
        /// <summary>Whether any mesh hangs on this bone or on one below it. A mesh that cannot be read counts if it knows the bone.</summary>
        bool Followed(Transform t) { return t.GetComponentsInChildren<MeshRenderer>(true).Length > 0 || root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(r => r.sharedMesh && On(r, t) >= 1); }
        static float On(SkinnedMeshRenderer r, Transform t) { var on = r.bones.Select(b => b && b.IsChildOf(t)).ToArray(); return !on.Contains(true) ? 0 : !r.sharedMesh.isReadable ? 1 : r.sharedMesh.boneWeights.Sum(w => Of(w, on)); }
        bool Shown(Component c) { for (var t = c.transform; t && t != root; t = t.parent) if (!t.gameObject.activeSelf) return false; return true; }
        /// <summary>Stops when nothing that can be seen follows the left or the right bone. Moving it would change nothing, and everything else would still say ok.</summary>
        public void NeedSkin()
        {
            var seen = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.enabled && r.sharedMesh && Shown(r)).ToArray(); var idle = main.Where(m => seen.All(r => On(r, m) < 1)).Select(m => m.name).ToArray();
            if (idle.Length > 0) throw new BuildError("No visible mesh of this avatar follows \"" + string.Join("\" and \"", idle) + "\", so moving it would change nothing.", "bones_without_skin", idle);
        }
        internal static float Of(BoneWeight w, bool[] on) { float s = 0; if (w.boneIndex0 < on.Length && on[w.boneIndex0]) s += w.weight0; if (w.boneIndex1 < on.Length && on[w.boneIndex1]) s += w.weight1; if (w.boneIndex2 < on.Length && on[w.boneIndex2]) s += w.weight2; if (w.boneIndex3 < on.Length && on[w.boneIndex3]) s += w.weight3; return s; }
        Vector3 Local(Vector3 world) { return Quaternion.Inverse(root.rotation) * (world - root.position); }

        /// <summary>Null when nothing else places the breast bones.</summary>
        public string Rivals { get { return rivals.Count == 0 ? null : "This avatar has constraints of its own on the same bones (" + string.Join(", ", rivals.Select(c => c.name).Distinct().Take(5)) + "). They will fight with this tool. Remove or switch them off."; } }

        static Transform CommonParent(Transform a, Transform b, Transform stop) { for (var t = a.parent; t; t = t.parent) { if (b != t && b.IsChildOf(t)) return t; if (t == stop) break; } return null; }

        public static Transform RootOf(VRCPhysBone p) { return p.rootTransform ? p.rootTransform : p.transform; }

        /// <summary>
        /// Bones of the breast that held skin before the Smooth body weight painting moved it to others, on the uploaded copy. Without this their PhysBones would look like those of a ribbon and stay.
        /// </summary>
        internal static void Remember(Skeleton k) { held.RemoveWhere(t => !t); held.UnionWith(k.breastBones); }
        static readonly HashSet<Transform> held = new HashSet<Transform>(); HashSet<Transform> breastBones = new HashSet<Transform>();

        const string OneBone = "One bone per side", ChainOfBones = "One chain of bones per side";
        /// <summary>
        /// Sorts the avatar's PhysBones. Replaced: those of the breast itself, or between it and the chest, and those of an outfit that brings its own copy of the
        /// breast bones. Told to skip the breast: those that start at the chest or higher. Left alone: everything else, also ribbons, cloth and jewellery
        /// that hang below a breast bone, even if they are part of the same mesh as the body.
        /// </summary>
        void FindPhysBones()
        {
            var moved = Driven().ToArray(); bool ownSwing = moved.Any(Swings);
            // Breast: a moved bone, or a bone below one that has a breast name or leads to the tip. It must carry skin of the body, if there is a mesh to look at.
            // A bone without a breast name that has a PhysBone of its own, although the breast already has one, is something else that hangs there.
            var breast = new HashSet<Transform>(moved);
            // Where the skin is cut away, only what is left of it and the likely main bone count: a bone further down may just as well carry a ribbon.
            var left = cut && read != null ? read.PerBone() : null; float c;
            foreach (var b in moved) { var toTip = Chain(b); var likely = cut ? LikelyBelow(b, out c) : null; foreach (var t in b.GetComponentsInChildren<Transform>(true)) if ((!skin || (cut ? t == likely || left != null && Below(t, read.bones, left) > 0 : Carries(t) > 0 || held.Contains(t))) && (Breast.IsMatch(t.name) || toTip.Contains(t) && !(ownSwing && Swings(t)))) breast.Add(t); }
            breastBones = breast; var count = new int[2];
            foreach (var p in root.GetComponentsInChildren<VRCPhysBone>(true))
            {
                var start = RootOf(p); if (InClone(start)) continue; bool belowMoved = moved.Any(b => start.IsChildOf(b)), aboveMoved = !belowMoved && moved.Any(b => b.IsChildOf(start)) && !p.ignoreTransforms.Any(i => i && moved.All(b => b.IsChildOf(i)));
                bool copyInOutfit = CopyInOutfit(start, breast), betweenChestAndBreast = aboveMoved && start != chest && start.IsChildOf(chest);
                if (breast.Contains(start) || copyInOutfit || betweenChestAndBreast) { remove.Add(p); if (!copyInOutfit) for (int i = 0; i < 2; i++) if (outputs[i].Any(o => start.IsChildOf(o.bone) || o.bone.IsChildOf(start))) count[i]++; }
                else if (aboveMoved) exclude.Add(p);                                                       // it starts at the chest or higher and also moves other things
                else if (belowMoved) keep.Add(p);                                                          // ribbon, cloth, jewellery
                else if (Breast.IsMatch(start.name) && !NotBreast.IsMatch(start.name) && Followed(start)) stay.Add(p);   // looks like the breast of an outfit. Without a mesh it is a sensor or the like
            }
            bool upper = Upper(0) || outputs[0].Count > 1 + beside[0].Count, together = !upper && beside[0].Count > 0;
            string pb = count[0] != count[1] ? count[0] + " PhysBones left and " + count[1] + " right" : count[0] == 0 ? "no PhysBones" : count[0] == 1 ? (main[0] != null && remove.Any(p => main[0].IsChildOf(RootOf(p)) && main[1].IsChildOf(RootOf(p))) ? "one PhysBone for both sides" : "one PhysBone per side") : count[0] + " PhysBones per side";
            layoutCode = count[0] != count[1] || count[0] > 2 ? "other" : together ? "side_by_side" : count[0] == 2 ? "two_physbones" : upper ? "main_and_upper" : Chain(main[0]).Length > 1 ? "chain" : "one_bone";
            layout = (upper ? "A main and an upper bone per side" : together ? (beside[0].Count > 1 ? "Several" : "Two") + " bones in the same place per side" : Chain(main[0]).Length > 1 ? ChainOfBones : OneBone) + ", " + pb + ".";
        }

        /// <summary>
        /// A bone outside the avatar's own chest that is certainly the copy of a breast bone in an outfit. Its name is the same, or the same with an addition that the outfit's
        /// chest bone has too, such as "Breast_L.001" below "Chest.001". And it lies where the avatar's own bone lies, because outfits are fitted to the body.
        /// Dolls, props and other bodies can have the same names, but they stand somewhere else or have another size.
        /// </summary>
        bool CopyInOutfit(Transform bone, ICollection<Transform> breast) { return Original(bone, breast) != null; }
        /// <summary>The avatar's own breast bone that such a copy stands for, or null.</summary>
        Transform Original(Transform bone, ICollection<Transform> breast)
        {
            if (bone.IsChildOf(chest) || !Breast.IsMatch(bone.name) || InClone(bone)) return null;
            foreach (var own in breast.Where(b => Breast.IsMatch(b.name) && bone.name.Contains(b.name) && (b.position - bone.position).magnitude < 0.03f * Scale).OrderBy(b => b.name == bone.name ? 0 : 1))
            {
                if (bone.name == own.name) return own;
                int at = bone.name.IndexOf(own.name, StringComparison.Ordinal); string before = bone.name.Substring(0, at), after = bone.name.Substring(at + own.name.Length); for (var t = bone.parent; t && t != root; t = t.parent) if (t.name == before + chest.name + after) return own;
            }
            return null;
        }

        static readonly Regex CloneAnchor = new Regex("^Echo.*_Anchor$");
        /// <summary>Part of another body that the wearer carries along: Echo Easy keeps its clones and its swap body below such an anchor. They have the same bones as the avatar, even at the same place, and keep their own PhysBones.</summary>
        bool InClone(Transform t) { return InClone(t, root); }
        internal static bool InClone(Transform t, Transform root) { for (; t && t != root; t = t.parent) if (CloneAnchor.IsMatch(t.name)) return true; return false; }

        /// <summary>Constraints of the avatar on a bone that the rig moves, VRChat's and Unity's own.</summary>
        void FindRivals()
        {
            var moved = new HashSet<Transform>(Driven());
            foreach (var c in root.GetComponentsInChildren<Component>(true)) { var v = c as VRC.Dynamics.VRCConstraintBase; if (v ? moved.Contains(v.TargetTransform ? v.TargetTransform : v.transform) : c is UnityEngine.Animations.IConstraint && moved.Contains(c.transform)) rivals.Add(c); }
        }

        /// <summary>How far the chest is turned away from the pose stored in the model, in degrees. 0 when no pose is known. The rig takes the pose in the scene as standing.</summary>
        float Turned()
        {
            var a = root.GetComponent<Animator>(); if (!a || !a.avatar || !a.avatar.isHuman) return 0; var stored = a.avatar.humanDescription.skeleton.GroupBy(b => b.name).ToDictionary(g => g.Key, g => g.First().rotation);
            var pose = Quaternion.identity; for (var t = chest; t && t != root; t = t.parent) { Quaternion x; pose = (stored.TryGetValue(t.name, out x) ? x : t.localRotation) * pose; }
            return Quaternion.Angle(pose, Quaternion.Inverse(root.rotation) * chest.rotation);
        }
    }
}
