using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDK3.Dynamics.PhysBone.Components;
using VRC.SDKBase.Validation.Performance;
using VRC.SDKBase.Validation.Performance.Stats;

namespace NexRush.PlotPhysics
{
    /// <summary>
    /// For scripts and AI agents: JSON text in, JSON text out. The step-by-step window uses the same calls. Never throws, opens no dialogs, uploads nothing.
    /// Input, answers and problem codes are described in Api.schema.json.
    /// </summary>
    public static class Api
    {
        public const int Schema = 1;

        /// <summary>What the tool sees on this avatar, and what is installed. Changes nothing.</summary>
        public static string Inspect(string json) { return Do("inspect", json).ToString(); }
        /// <summary>The size of the avatar's own chest. Changes nothing.</summary>
        public static string Measure(string json) { return Do("measure", json).ToString(); }
        /// <summary>A dry run of Apply: what would change, what an upload would add and replace, and what it costs. Changes nothing.</summary>
        public static string Plan(string json) { return Do("plan", json).ToString(); }
        /// <summary>Puts the component with these settings on the avatar's root object. The same input twice gives the same result.</summary>
        public static string Apply(string json) { return Do("apply", json).ToString(); }
        /// <summary>Builds a throwaway copy with the installed settings and says whether an upload would work. Changes nothing.</summary>
        public static string Verify(string json) { return Do("verify", json).ToString(); }
        /// <summary>Takes the component away again. Nothing else was ever changed, so the avatar is as it was.</summary>
        public static string Remove(string json) { return Do("remove", json).ToString(); }

        /// <summary>Saves a new prefab using the installed settings. No scene changes or uploads.</summary>
        public static string Bake(string json) { return Do("bake", json).ToString(); }

        internal static readonly string[] Commands = { "inspect", "measure", "plan", "apply", "verify", "remove", "bake" };

        /// <summary>avatar: an object that is already known (the window). avatarName, save: from the command line, on top of the JSON.</summary>
        internal static Answer Do(string command, string json, GameObject avatar = null, string avatarName = null, bool save = false)
        {
            var a = new Answer(command);
            try
            {
                var r = Request.Read(json); if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Problem("play_mode"); if (Twice.Found) throw new Problem("installed_twice");
                if (r.share?.Warning != null) a.problems.Add(r.share.Warning);
                var d = Find(avatar, avatarName ?? r.avatar); a.body.Add("avatar", About(d.gameObject));
                if (command != "remove" && FinishedCopy.IsMarked(d.gameObject)) throw new Problem("finished_copy");
                var previousButt = d.GetComponent<PlotPhysicsButt>();
                if (command != "remove" && (r.butt != null && r.butt.support != ButtSupport.NothingTight ||
                    r.share?.HasLegacyButtSupport == true || previousButt && previousButt.support != ButtSupport.NothingTight))
                    a.problems.Add(new Problem("butt_support_ignored"));
                if (command != "remove" && command != "plan" && command != "apply" &&
                    ButtSettings.Effective(previousButt)?.FeelNote is Problem feelNote)
                    a.problems.Add(feelNote);
                var scene = d.gameObject.scene; bool keep = save || r.save; var missing = command == "measure" || command == "verify" || command == "bake" ? null : SceneFile.Warning(scene); if (missing != null) a.problems.Add(missing);
                switch (command)
                {
                    case "inspect": Look(a, d, r); break;
                    case "measure": Size(a, d, r); break;
                    case "plan": Prepare(a, d, r); break;
                    case "apply": Prepare(a, d, r); if (a.Ok && keep && (Changes(a).Length > 0 || scene.isDirty)) Guard(a, missing, r); if (a.Ok) Write(a, d, r); break;
                    case "verify": Check(a, d, r); break;
                    case "bake":
                        if (keep || r.hasRecipe || r.hasOptions) throw Problem.With("wrong_use", "bake uses the installed settings and does not save the scene.");
                        a.body.Add("finished_prefab", FinishedCopy.Save(d.gameObject, r.finishedFolder, r.adult, out var dependencies));
                        a.body.Add("dependencies_outside_folder", dependencies);
                        if (dependencies.Any(p => p.StartsWith("Assets/"))) a.problems.Add(new Problem("finished_dependencies"));
                        break;
                    case "remove": if (keep && (d.GetComponentInChildren<PlotPhysics>(true) || d.GetComponentInChildren<BetterWeights>(true) || d.GetComponentInChildren<ClothesWeights>(true) || scene.isDirty)) Guard(a, missing, r); Clear(a, d); break;
                    default: throw Problem.With("wrong_use", "unknown command \"" + command + "\".");
                }
                if (a.Ok && (command == "apply" || command == "remove")) Save(a, scene, keep);
            }
            catch (Problem p) { a.problems.Add(p); }
            catch (BuildError e) { a.problems.Add(Problems.From(e)); }
            catch (Exception e) { a.problems.Add(Problem.With("internal_error", e.GetType().Name + ": " + e.Message)); Debug.LogException(e); }
            if (a.body.Has("build_log")) { foreach (var p in a.problems.Where(x => x.Stops)) BuildLog.Say(p); BuildLog.Line("Verify", a.Ok ? "ok" : "not ok"); }
            return a;
        }

        // ---- finding the avatar ----
        static VRCAvatarDescriptor Find(GameObject known, string name)
        {
            if (!ReferenceEquals(known, null) && !known) throw new Problem("avatar_not_found");                     // it was deleted: never fall back to another avatar
            if (known && (EditorUtility.IsPersistent(known) || UnityEditor.SceneManagement.PrefabStageUtility.GetPrefabStage(known) != null)) throw new Problem("avatar_is_a_file", known.name);   // the component would go into the file, and from there into every scene that uses it
            if (known) { var d = known.GetComponent<VRCAvatarDescriptor>(); if (d) return d; throw new Problem("not_an_avatar", known.name); }
            var roots = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Where(s => s.isLoaded).SelectMany(s => s.GetRootGameObjects()).ToArray();
            var all = roots.SelectMany(g => g.GetComponentsInChildren<VRCAvatarDescriptor>(true)).ToArray(); bool any = string.IsNullOrEmpty(name);
            var hit = any ? all : all.Where(d => d.name == name).ToArray();
            if (hit.Length == 0) hit = all.Where(d => Names.Path(d.transform, null) == name).ToArray(); if (hit.Length == 0 && !any) hit = all.Where(d => Id(d.gameObject) == name).ToArray();   // two avatars with the same name are never guessed
            if (hit.Length == 1) return hit[0]; Problem p;
            if (hit.Length > 1) p = new Problem("avatar_ambiguous", hit.Select(d => Names.Path(d.transform, null)).ToArray());
            else if (!any && roots.Any(g => g.GetComponentsInChildren<Transform>(true).Any(t => t.name == name || Names.Path(t, null) == name))) p = new Problem("not_an_avatar", name);
            else p = new Problem("avatar_not_found", any ? new string[0] : new[] { name }, any ? "" : " called " + name);
            p.more.Add("choices", (hit.Length > 1 ? hit : all).Select(d => About(d.gameObject)).ToArray()); throw p;
        }
        static string Id(GameObject g) { var id = GlobalObjectId.GetGlobalObjectIdSlow(g); return id.identifierType == 0 || id.targetObjectId == 0 ? null : id.ToString(); }
        static JsonObject About(GameObject g) { return new JsonObject { { "name", g.name }, { "path", Names.Path(g.transform, null) }, { "scene", g.scene.path }, { "id", Id(g) } }; }

        // ---- inspect ----
        static void Look(Answer a, VRCAvatarDescriptor d, Request r)
        {
            var c = Installed(a, d); a.body.Add("installed", c ? State(c) : null); a.body.Add("share_link", c ? ShareLink.Write(c, true) : null);
            a.body.Add("available", new JsonObject { { "sizes_ml", Presets.Load().cases.Select(x => x.size_ml).Distinct().OrderBy(x => x).ToArray() }, { "supports", Presets.Keys.Where(k => Presets.Load().cases.Any(x => x.support == k)).ToArray() }, { "softness_min", Presets.Load().cases.SelectMany(x => x.readouts).Min(x => x.softness) }, { "softness_max", Presets.Load().cases.SelectMany(x => x.readouts).Max(x => x.softness) } });
            a.body.Add("synced_bits_used", Expressions.Used(d)); a.body.Add("synced_bits_max", VRCExpressionParameters.MAX_PARAMETER_COST); Bits(a, d);
            using (var t = new Trial(d.gameObject))
            {
                if (r.hasOptions || !c) Picks(t, r);
                var w = d.GetComponent<BetterWeights>(); a.body.Add("better_weights", w ? new JsonObject { { "amount", Math.Round((double)w.amount, 2) }, { "clothes", w.clothes }, { "add_chest_bones", w.addBones }, { "painted", w.paint && w.paint.Any } } : null);
                a.weights = Weigh(t); a.body.Add("weights", a.weights != null ? WeightCheck.Json(a.weights) : null); t.MakeBones(r.adult);
                a.body.Add("chest", null); a.body["chest"] = Chest(t); a.body.Add("clothes_on_chest", ApiClothes.OnChest(t));
            }
        }

        /// <summary>The check of the skin weights. Null when the bones have a problem, which is reported with the bones. The check is an extra, so nothing that goes wrong in it may keep the avatar from being set up.</summary>
        static WeightCheck.Result Weigh(Trial t) { try { return WeightCheck.Run(t.component); } catch (BuildError) { return null; } catch (Exception e) { Debug.LogWarning("[" + ToolInfo.Name + "] The skin weights could not be checked (" + e.GetType().Name + "). Everything else works."); return null; } }

        /// <summary>Bones and height from the input, for the commands that only look.</summary>
        internal static void Picks(Trial t, Request r)
        {
            foreach (var s in Setting.All.Where(x => x.key.EndsWith("_bone") || x.key == "body_height_m"))
            {
                var value = r.values[s.key];
                if (value != null) s.set(t.component, value);
            }
        }

        static void Size(Answer a, VRCAvatarDescriptor d, Request r)
        {
            var c = Installed(a, d); if (!a.Ok) return; if (!r.adult) throw new Problem("adult_not_confirmed"); a.body.Add("measured", null);
            using (var t = new Trial(d.gameObject))
            {
                if (r.hasOptions || !c) Picks(t, r);
                var butt = r.hasButt ? r.butt : ButtSettings.From(d.GetComponent<PlotPhysicsButt>());
                if (butt != null)
                {
                    ButtMeasure.Reading reading = null;
                    try
                    {
                        var bones = ButtRig.Read(t.component, t.copy.GetComponent<VRCAvatarDescriptor>());
                        reading = ButtMeasure.TryRun(bones);
                    }
                    catch (Problem) when (butt.chest) { }
                    a.body.Add("butt_skin_share", new ButtRig.SkinTransfer(reading?.left?.skinShare, reading?.right?.skinShare).Json());
                    if (reading?.left != null && reading.right != null)
                        a.body.Add("butt_measured", new JsonObject
                        {
                            { "depth_mm", Math.Round(reading.DepthMm) },
                            { "size_ml", Math.Round(reading.Rough ? ButtGrid.Reference(reading.DepthMm, false) : reading.VolumeMl) },
                            { "size_rough", reading.Rough }
                        });
                    else if (!butt.chest) throw new Problem("butt_measure_skin");
                    if (!butt.chest) return;
                }
                t.MakeBones(true); Chest(t); a.body["measured"] = ApiMeasure.Run(a, t);
            }
        }

        static JsonObject State(PlotPhysics c) { var o = new JsonObject { { "adult_confirmed", c.adultConfirmed } }; var s = Request.Settings(x => x.get(c)); o.Add("recipe", s["recipe"]); o.Add("options", s["options"]); o.Add("extra_bones", c.extraBones.Count); var butt = ButtSettings.From(c.GetComponent<PlotPhysicsButt>()); if (butt != null) o.Add("butt", butt.Json()); return o; }

        /// <summary>The component on the root object, or null. Components in the wrong place are reported.</summary>
        static PlotPhysics Installed(Answer a, VRCAvatarDescriptor d)
        {
            var all = d.GetComponentsInChildren<PlotPhysics>(true); var c = d.GetComponent<PlotPhysics>();
            if (all.Length > 1) a.problems.Add(new Problem("several_components", all.Select(x => x == c ? d.name : Names.Path(x.transform, d.transform)).ToArray())); else if (all.Length == 1 && !c) a.problems.Add(new Problem("component_not_on_root", Names.Path(all[0].transform, d.transform)));
            return c;
        }

        static JsonObject Chest(Trial t)
        {
            Skeleton k; try { k = Skeleton.Read(t.component); }
            catch (BuildError e) { var p = Problems.From(e); if (e.left) { p.more.Add("suggested_left_bone", t.Path(e.left)); p.more.Add("suggested_right_bone", t.Path(e.right)); } throw p; }
            var animator = t.copy.GetComponent<Animator>(); bool byHand = t.component.leftBone && t.component.rightBone;
            return new JsonObject {
                { "rig", animator && animator.avatar && animator.avatar.isHuman ? "humanoid" : "other" }, { "body_height_m", Math.Round((double)k.height, 4) }, { "body_height_from", k.heightGuessed ? "view_position" : "you" },
                { "layout", k.layoutCode }, { "layout_text", k.layout }, { "sharing_text", k.sharing }, { "bones_from", byHand ? "you" : "names" }, { "left_bone", t.Path(k.main[0]) }, { "right_bone", t.Path(k.main[1]) }, { "chest_bone", t.Path(k.chest) },
                { "physbones_replaced", k.remove.Select(p => t.Path(p.transform)).ToArray() }, { "physbones_that_skip_the_chest", k.exclude.Select(p => t.Path(p.transform)).ToArray() }, { "physbones_kept", k.keep.Select(p => t.Path(p.transform)).ToArray() } };
        }

        // ---- plan and apply ----
        static void Prepare(Answer a, VRCAvatarDescriptor d, Request r)
        {
            if (!r.hasRecipe && !r.hasButt) throw new Problem("recipe_missing");
            var c = Installed(a, d); if (!a.Ok) return; if (!r.adult) a.problems.Add(new Problem("adult_not_confirmed"));
            if (r.share != null && r.share.HasButt)
            {
                var prior = r.hasButt ? r.butt : ButtSettings.From(d.GetComponent<PlotPhysicsButt>());
                if (prior == null) throw new Problem("butt_link_confirmation");
                r.butt = r.share.Butt(prior);
                r.hasButt = true;
            }
            var feelNote = r.butt?.FeelNote ?? ButtSettings.Effective(d.GetComponent<PlotPhysicsButt>())?.FeelNote;
            if (feelNote != null) a.problems.Add(feelNote);
            if (r.butt != null) r.butt.support = ButtSupport.NothingTight;
            var settings = Request.Settings(s => r.values[s.key]); a.body.Add("settings", settings);
            var changes = new List<JsonObject>(); if (!c) changes.Add(Change("component", null, "added to " + d.name)); if (r.adult && !(c && c.adultConfirmed)) changes.Add(Change("adult_confirmed", c ? (object)false : null, true));
            bool depth = SetChestDepth(r, d.GetComponent<PlotPhysicsButt>());
            if (depth && c && !c.chestDepth) changes.Add(Change("chest_depth", false, true));
            using (var t = new Trial(d.gameObject))
            {
                if (depth) t.component.chestDepth = true;
                bool usable = true; foreach (var s in Setting.All) if (r.values[s.key] != null) try { s.set(t.component, r.values[s.key]); } catch (Problem p) { a.problems.Add(p); usable = false; }
                foreach (var s in Setting.All) { object now = c ? s.get(c) : null, then = Wanted(s, t, r); if (!Setting.Same(now, then)) changes.Add(Change(s.key, now, then)); if (s.group == "options" || r.share != null || r.hasButt) ((JsonObject)settings[s.group])[s.key] = then; }
                if (r.hasButt)
                {
                    var prior = d.GetComponent<PlotPhysicsButt>();
                    var before = ButtSettings.From(prior)?.Json();
                    var next = r.butt?.Json();
                    settings.Add("butt", next);
                    if (before?.ToString() != next?.ToString()) changes.Add(Change("butt", before, next));
                    if (prior && prior.buttRigRevision != ButtRig.CurrentRevision && r.butt != null)
                        changes.Add(Change("butt_rig", prior.levelRig ? "level" : "original", "shaped level"));
                    ButtSettings.Write(t.copy, r.butt, false);
                }
                a.body.Add("changes", changes.ToArray()); if (c && c.extraBones.Count > 0) a.problems.Add(new Problem("extra_bones_kept")); if (c && r.values["clothes"] == null && ApiClothes.Read(c).Length > 0) a.problems.Add(new Problem("clothes_kept", c.clothes.Where(x => x != null && x.item).Select(x => x.item.name).ToArray()));
                if (usable) { t.MakeBones(r.adult); Expect(a, d, t, changes.Count == 0); }
            }
        }
        internal static bool SetChestDepth(Request r, PlotPhysicsButt installed) =>
            RigBuilder.CanSmooth && (r.hasButt ? r.butt == null || r.butt.chest : !installed || installed.chest);

        static JsonObject[] Changes(Answer a) { return (JsonObject[])a.body["changes"]; }
        static JsonObject Change(string what, object from, object to) { return new JsonObject { { "setting", what }, { "from", from }, { "to", to } }; }
        /// <summary>The value as it will be read back. A bone or a garment given by its name turns into its full path.</summary>
        static object Wanted(Setting s, Trial t, Request r) { return (r.share != null || r.hasButt) && r.values[s.key] == null || s.keep || s.key.EndsWith("_bone") && s.get(t.component) as string != "" ? s.get(t.component) : r.values[s.key]; }

        /// <summary>What an upload with the settings on the copy would do. Builds the rig on the copy, so the numbers are counted and not estimated.</summary>
        /// <param name="on">These settings are on the avatar already, so there is nothing left to ask about.</param>
        static void Expect(Answer a, VRCAvatarDescriptor d, Trial t, bool on)
        {
            var c = t.component;
            var butt = t.copy.GetComponent<PlotPhysicsButt>();
            if (butt) { ExpectButt(a, d, t, butt, on); return; }
            var choice = Presets.Pick(c.sizeMl, c.support, c.softness, c.damping); var uses = Uses(c, choice); a.body.Add("uses", uses); a.problems.AddRange(SizeNotes(c, choice));
            Skeleton k; a.body.Add("chest", null); a.body["chest"] = Chest(t); k = Skeleton.Read(c); foreach (var x in new[] { "body_height_m", "body_height_from" }) uses.Add(x, ((JsonObject)a.body["chest"])[x]); uses.Add("size_on_this_body_ml", Math.Round(Convert.ToDouble(uses["size_ml"]) * Math.Pow(k.height / 1.7, 3), 1)); a.problems.AddRange(AvatarNotes(c, k, d, t.Path));
            k.NeedSkin(); Clothes.Check(c); Builder.CheckSdk();
            if (Expressions.HasDial(c) && !Expressions.CanCompress && Expressions.Full(c, d) != null) a.problems.Add(NoRoom("parameters_full", c, d));
            if (Expressions.HasDial(c) || !c.light && Clothes.Used(c).Count > 0)
            {
                var fx = Expressions.BadFx(d); if (fx) a.problems.Add(new Problem("fx_not_supported", fx.name));
            }
            if (!a.Ok) return; int bits = Expressions.Bits(c); bool dial = Expressions.HasDial(c), touch = c.touch && !c.light, accepted = c.mobileLossAccepted; string moved = Expressions.MovesToMore(d); var before = new Cost(t.copy, Expressions.Used(d)); var rig = new RigBuilder(k, c, choice); rig.Build(); UnityEngine.Object.DestroyImmediate(c); var after = new Cost(t.copy, before.bits + bits);
            a.body.Add("on_upload", new JsonObject { { "adds_constraints", rig.constraints }, { "adds_physbones", after.physbones - before.physbones + k.remove.Count }, { "removes_physbones", k.remove.Count }, { "adds_contacts", after.contacts - before.contacts }, { "adds_synced_bits", after.bits - before.bits }, { "adds_menu_entry", dial ? ToolInfo.Name : null }, { "moves_to_more_page", dial ? moved : null } });
            a.body.Add("cost", Cost.Both(before, after)); var mobile = Cost.MobileLimits(before, after, touch, accepted, on); if (mobile != null) a.problems.Add(mobile);
        }

        static void ExpectButt(Answer a, VRCAvatarDescriptor d, Trial t, PlotPhysicsButt butt, bool installed)
        {
            var main = t.component;
            Builder.CheckSdk();
            var descriptor = t.copy.GetComponent<VRCAvatarDescriptor>();
            var bones = ButtRig.Read(main, descriptor);
            var choice = ButtRig.Choice(butt);
            ButtRig.CheckDial(butt, d);
            bool chestOn = butt.chest, chestDial = chestOn && Expressions.HasDial(main);
            int bits = ButtRig.Bits(butt) + (chestOn ? Expressions.Bits(main) : 0);
            var before = new Cost(t.copy, Expressions.Used(d));
            if (bits > 0 && before.bits + bits > VRCExpressionParameters.MAX_PARAMETER_COST && !Expressions.CanCompress)
                a.problems.Add(Problem.With("parameters_full", "Chest and " + SetupText.ButtEnglish + " together need " + bits + " synced bits."));
            var badFx = Expressions.BadFx(d);
            if (badFx && (bits > 0 || chestOn && !main.light && Clothes.Used(main).Count > 0))
                a.problems.Add(new Problem("fx_not_supported", badFx.name));
            if (!a.Ok) return;
            int removed = 0, constraints = 0;
            if (chestOn)
            {
                var chest = Skeleton.Read(main);
                chest.NeedSkin();
                Clothes.Check(main);
                var chestChoice = Presets.Pick(main.sizeMl, main.support, main.softness, main.damping);
                var rig = new RigBuilder(chest, main, chestChoice);
                rig.Build();
                constraints = rig.constraints;
                removed = chest.remove.Count;
                bones = ButtRig.Read(main, descriptor);
            }
            var hipReplaced = bones.remove.Select(p => t.Path(Skeleton.RootOf(p))).Distinct().ToArray();
            var hipShared = bones.exclude.Select(p => t.Path(Skeleton.RootOf(p))).Distinct().ToArray();
            var buttRig = ButtRig.Build(butt, bones, choice);
            a.body.Add("butt_skin_share", bones.hipSkin.Json());
            if (choice.hipMotionScale < 1) a.body.Add("butt_motion_scale", Math.Round(choice.hipMotionScale, 3));
            a.body.Add("butt_depth", new JsonObject { { "requested_mm", Math.Round(choice.requestedHipDepth, 1) },
                { "used_mm", Math.Round(choice.usedHipDepth, 1) }, { "clamped", choice.requestedHipDepth != choice.usedHipDepth } });
            if (butt.depthMm <= 0 && butt.sizeMl <= 0)
                a.problems.Add(new Problem("butt_depth_default", choice.usedHipDepth.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)));
            removed += bones.remove.Count;
            var after = new Cost(t.copy, before.bits + bits);
            a.body.Add("on_upload", new JsonObject { { "adds_constraints", constraints + buttRig.constraints },
                { "adds_physbones", after.physbones - before.physbones + removed }, { "removes_physbones", removed },
                { "adds_contacts", after.contacts - before.contacts }, { "adds_synced_bits", bits },
                { "butt_constraints", buttRig.constraints }, { "butt_springs", buttRig.ForeSpring ? 2 : 1 }, { "butt_removed_physbones", bones.remove.Count },
                { "butt_physbones_replaced", hipReplaced }, { "butt_physbones_kept_for_other_branches", hipShared },
                { "adds_menu_entry", ButtRig.HasDial(butt) ? ButtRig.Label : chestDial ? ToolInfo.Name : null },
                { "moves_to_more_page", bits > 0 ? Expressions.MovesToMore(d) : null } });
            a.body.Add("cost", Cost.Both(before, after));
            var mobile = Cost.MobileLimits(before, after, chestOn && main.touch && !main.light, main.mobileLossAccepted, installed);
            if (mobile != null) a.problems.Add(mobile);
        }

        /// <summary>An avatar that is over the limit even without us cannot be uploaded as it is. That is not our doing and not ours to stop, but nobody should find out only at the upload.</summary>
        static void Bits(Answer a, VRCAvatarDescriptor d) { var p = Expressions.OverLimit(d); if (p != null) a.problems.Add(p); }

        static JsonObject Uses(PlotPhysics c, PresetChoice choice)
        {
            var row = choice.file.cases.Where(x => x.support == Presets.Keys[(int)c.support]).Select(x => x.size_ml).OrderBy(x => x).ToArray(); float v = Mathf.Clamp(c.sizeMl, row[0], row[row.Length - 1]), lo = row.Last(x => x <= v), hi = row.First(x => x >= v);
            if (v / lo < 1.001f) hi = lo; else if (hi / v < 1.001f) lo = hi;                                                    // the same rounding as Presets.Pick
            return new JsonObject { { "size_ml", lo == hi ? lo : v }, { "size_basis", Presets.Basis(c.sizeMl) == "" ? "fitted" : Presets.Basis(c.sizeMl) }, { "between_sizes_ml", lo == hi ? new[] { lo } : new[] { lo, hi } }, { "support", Presets.Keys[(int)c.support] }, { "softness", choice.softness }, { "text", choice.text } };
        }
        static Problem NoRoom(string code, PlotPhysics c, VRCAvatarDescriptor d) { return Problem.With(code, "It needs " + Expressions.Bits(c) + " bits, and this avatar already uses " + Expressions.Used(d) + " of " + VRCExpressionParameters.MAX_PARAMETER_COST + "."); }

        /// <summary>What is worth knowing about the chosen settings, although the build goes on. For the commands and for the build log.</summary>
        internal static List<Problem> SizeNotes(PlotPhysics c, PresetChoice choice)
        {
            var l = new List<Problem>();
            float used = (float)Uses(c, choice)["size_ml"]; if (Mathf.Abs(c.sizeMl / used - 1) > 0.001f) l.Add(Problem.With("size_outside_range", used.ToString("0") + " mL"));
            string basis = Presets.Basis(c.sizeMl); if (basis != "") l.Add(new Problem("size_not_simulated", new string[0], SetupText.Get("basis_" + basis, false)) { detailJapanese = SetupText.Get("basis_" + basis, true) });
            if (c.support == Support.Max || !c.light && Clothes.Used(c).Any(x => x.support == Support.Max)) l.Add(new Problem("support_estimated"));
            if (choice.softness != c.softness) l.Add(Problem.With("softness_outside_range", choice.softness.ToString("0.##"))); if (c.damping != 1) l.Add(new Problem("damping_not_supported"));
            var idle = c.clothes.Where(x => x != null && x.item && !Clothes.Used(c).Contains(x)).Select(x => x.item.name).ToArray(); if (!c.light && idle.Length > 0) l.Add(new Problem("garment_no_effect", idle)); return l;
        }
        /// <summary>The same about the avatar. path: how to name one of its bones.</summary>
        internal static List<Problem> AvatarNotes(PlotPhysics c, Skeleton k, VRCAvatarDescriptor d, Func<Transform, string> path)
        {
            var l = new List<Problem>(); if (k.Rivals != null) l.Add(new Problem("other_constraints", k.rivals.Select(x => x.name).Distinct().ToArray())); if (c.armSwing && !k.Arms) l.Add(new Problem(k.NoArmsCode)); if (c.touch && !c.light && k.ShortTouch != null) l.Add(new Problem("touch_bone_short", path(k.TouchBone(0)), path(k.TouchBone(1))));
            if (k.stay.Count > 0) l.Add(new Problem("outfit_physbones_stay", k.stay.Select(p => path(p.transform)).ToArray())); if (k.unreadable.Count > 0) l.Add(new Problem("mesh_not_readable", k.unreadable.Distinct().ToArray())); if (k.splitGuessed) l.Add(new Problem("split_guessed")); if (k.turned > 5) l.Add(Problem.With("avatar_posed", Mathf.RoundToInt(k.turned).ToString()));
            var gone = Expressions.Replaces(c, d); if (gone.Length > 0) l.Add(new Problem("vrchat_defaults_replaced", gone));
            var over = Expressions.OverLimit(d); if (over != null) l.Add(over); if (Expressions.HasDial(c) && Expressions.CanCompress && Expressions.Full(c, d) != null) l.Add(NoRoom("parameters_compressed", c, d)); return l;
        }

        static void Write(Answer a, VRCAvatarDescriptor d, Request r)
        {
            if (Changes(a).Length == 0) return;
            var c = d.GetComponent<PlotPhysics>(); if (!c) c = Undo.AddComponent<PlotPhysics>(d.gameObject); else Undo.RecordObject(c, "Set up " + ToolInfo.Name);
            foreach (var s in Setting.All) if (r.values[s.key] != null) s.set(c, r.values[s.key]); c.adultConfirmed = r.adult;
            if (SetChestDepth(r, d.GetComponent<PlotPhysicsButt>())) c.chestDepth = true;
            if (r.hasButt) ButtSettings.Write(d.gameObject, r.butt, true);
            EditorUtility.SetDirty(c); PrefabUtility.RecordPrefabInstancePropertyModifications(c); EditorSceneManager.MarkSceneDirty(d.gameObject.scene); a.changed = true;
        }

        // ---- verify ----
        static void Check(Answer a, VRCAvatarDescriptor d, Request r)
        {
            var c = Installed(a, d); if (!a.Ok) return; if (!c) throw new Problem("not_installed", d.name); BuildLog.Start("verify, a test that uploads nothing"); a.body.Add("build_log", BuildLog.File);
            a.body.Add("installed", State(c)); bool adult = c.adultConfirmed; if (!adult) a.problems.Add(new Problem("adult_not_confirmed"));
            if (r.hasRecipe || r.hasOptions) using (var t = new Trial(d.gameObject))
                {
                    var diff = new List<JsonObject>(); foreach (var s in Setting.All) if ((s.group == "recipe" ? r.hasRecipe : r.hasOptions) && r.values[s.key] != null) { s.set(t.component, r.values[s.key]); object now = s.get(c), asked = Wanted(s, t, r); if (!Setting.Same(now, asked)) diff.Add(new JsonObject { { "setting", s.key }, { "avatar_has", now }, { "you_asked_about", asked } }); }
                    if (diff.Count > 0) { var p = new Problem("settings_differ", diff.Select(x => (string)x["setting"]).ToArray()); p.more.Add("differences", diff.ToArray()); a.problems.Add(p); }
                }
            using (var t = new Trial(d.gameObject)) { var own = new Answer("verify"); if (!adult) own.problems.Add(new Problem("adult_not_confirmed")); t.MakeBones(adult); Expect(own, d, t, true); foreach (string k in own.body.Keys) a.body.Add(k, own.body[k]); a.problems.AddRange(own.problems.Where(p => p.code != "adult_not_confirmed")); if (!own.Ok) return; }
            // the real thing: our own part of a VRChat build on a copy, with its files, which are deleted again
            using (var t = new Trial(d.gameObject))
            {
                var log = new Listener(); var was = Debug.unityLogger.logHandler; bool ok; string bad = null;
                try { Debug.unityLogger.logHandler = log; ok = WeightBuilder.TryBuild(t.copy) && Builder.TryBuild(t.copy); if (ok) { var butt = c.GetComponent<PlotPhysicsButt>(); if (!butt || butt.chest) bad = LastLook.ChestDepthTrouble(t.copy) ?? Flaw(t.copy, Expressions.HasDial(c), c.light ? 0 : Clothes.Used(c).Count); if (bad == null && butt) bad = Flaw(t.copy, ButtRig.HasDial(butt), -1, ButtRig.Hidden, ButtRig.Dial); } } finally { Debug.unityLogger.logHandler = was; LastLook.Forget(t.copy); TempFolder.DeleteAll(); WeightBuilder.DeleteAll(); }
                a.body.Add("trial_build_ok", ok && bad == null); if (!ok) { a.problems.Add(Problem.With("build_failed", string.Join(" ", log.errors))); } else if (bad != null) a.problems.Add(Problem.With("build_failed", bad)); if (a.Ok && BuildLog.OtherTools) a.problems.Add(new Problem("later_tools_not_checked"));
            }
        }

        /// <summary>Looks at a finished copy. Null when everything points somewhere and the menu is there.</summary>
        static string Flaw(GameObject copy, bool dial, int garments, string hidden = RigBuilder.Hidden, string parameter = ToolInfo.Id + "/")
        {
            if (copy.GetComponentInChildren<PlotPhysics>(true) || copy.GetComponentInChildren<BetterWeights>(true) || copy.GetComponentInChildren<ClothesWeights>(true) || copy.GetComponentInChildren<PlotPhysicsButt>(true)) return "The component is still on the copy.";
            var rig = copy.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == hidden); if (!rig) return "The copy has no rig.";
            foreach (var x in rig.GetComponentsInChildren<VRCConstraintBase>(true)) { if (!x.IsActive || !x.gameObject.activeInHierarchy) return "The constraint \"" + x.name + "\" is switched off."; for (int i = 0; i < x.Sources.Count; i++) if (!x.Sources[i].SourceTransform) return "The constraint \"" + x.name + "\" has an empty source."; }
            var d = copy.GetComponent<VRCAvatarDescriptor>(); if (dial && !(d.expressionParameters && d.expressionParameters.parameters.Any(p => p.name.StartsWith(parameter)))) return "The in-game dial is missing.";
            int senders = copy.GetComponentsInChildren<ContactSender>(true).Count(x => x.collisionTags.Any(g => g.StartsWith(ToolInfo.Id + "/"))); return garments < 0 || senders == garments ? null : "Only " + senders + " of " + garments + " garments are linked.";
        }
        class Listener : ILogHandler
        {
            public readonly List<string> errors = new List<string>();
            public void LogFormat(LogType type, UnityEngine.Object context, string format, params object[] args) { if (type == LogType.Error) errors.Add(string.Format(format, args)); }
            public void LogException(Exception e, UnityEngine.Object context) { errors.Add(e.GetType().Name + ": " + e.Message); }
        }

        // ---- remove and save ----
        /// <summary>Stops before anything is changed, if saving this scene would lose data and nobody has said that this is fine.</summary>
        static void Guard(Answer a, Problem missing, Request r) { if (missing == null || r.saveAnyway) return; a.problems.Remove(missing); throw new Problem("save_would_lose_data", missing.about, missing.detail); }

        static void Clear(Answer a, VRCAvatarDescriptor d)
        {
            foreach (var c in d.GetComponentsInChildren<PlotPhysics>(true).Cast<Component>().Concat(d.GetComponentsInChildren<BetterWeights>(true)).Concat(d.GetComponentsInChildren<ClothesWeights>(true)).Concat(d.GetComponentsInChildren<PlotPhysicsButt>(true)))      // Smooth body weight painting do nothing on their own; the file with the brush strokes stays in the project
            {
                if (PrefabUtility.IsPartOfPrefabInstance(c) && !PrefabUtility.IsAddedComponentOverride(c)) a.problems.Add(new Problem("component_in_prefab", PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(c)));
                Undo.DestroyObjectImmediate(c); a.changed = true;
            }
            if (a.changed) EditorSceneManager.MarkSceneDirty(d.gameObject.scene); TempFolder.DeleteAll();
        }

        static void Save(Answer a, Scene scene, bool asked)
        {
            if (!asked) { if (a.changed) a.problems.Add(new Problem("not_saved")); return; } if (!a.changed && !scene.isDirty) return;
            a.body.Add("scene_backup", SceneFile.Save(scene, true)); a.saved = true;                       // missing parts were looked for before the change
        }
    }

    /// <summary>One answer, before it becomes text.</summary>
    internal class Answer
    {
        public readonly string command; public bool changed, saved; public WeightCheck.Result weights; public readonly List<Problem> problems = new List<Problem>(); public readonly JsonObject body = new JsonObject();
        public Answer(string command) { this.command = command; }
        public bool Ok { get { return problems.All(p => !p.Stops); } }
        public int Exit { get { return problems.Count == 0 ? 0 : problems.Max(p => p.Exit); } }
        public override string ToString()
        {
            var o = new JsonObject { { "schema", Api.Schema }, { "tool", ToolInfo.Name }, { "command", command }, { "ok", Ok }, { "changed", changed }, { "saved", saved }, { "problems", problems.Select(p => p.ToJson()).ToArray() } };
            foreach (string k in body.Keys) o.Add(k, body[k]); return o.ToString();
        }
    }

    /// <summary>A throwaway copy of the avatar in a scene of its own, outside the user's scenes. Everything is tried on it, so looking never changes the avatar.</summary>
    internal class Trial : IDisposable
    {
        public readonly GameObject copy; public readonly PlotPhysics component; readonly Scene stage; readonly GameObject holder;
        public Trial(GameObject avatar)
        {
            stage = EditorSceneManager.NewPreviewScene();
            try
            {
                holder = EditorUtility.CreateGameObjectWithHideFlags(ToolInfo.Name + " trial", HideFlags.DontSave); SceneManager.MoveGameObjectToScene(holder, stage);
                copy = UnityEngine.Object.Instantiate(avatar, holder.transform); copy.name = avatar.name; copy.transform.SetParent(null, false); copy.SetActive(true);
                foreach (var c in copy.GetComponentsInChildren<PlotPhysics>(true)) if (c.gameObject != copy) UnityEngine.Object.DestroyImmediate(c);
                component = copy.GetComponent<PlotPhysics>(); if (!component) component = copy.AddComponent<PlotPhysics>();
            }
            catch { Dispose(); throw; }
        }
        public string Path(Transform t) { return Names.Path(t, copy.transform); }
        readonly List<Mesh> made = new List<Mesh>();
        /// <summary>If chest bones, or skin on them, are only made during the upload, they are made on this copy too, so that everything after it finds them. Without the adult box nothing is made.</summary>
        public void MakeBones(bool adult)
        {
            adult |= component.adultConfirmed; var b = copy.GetComponent<BetterWeights>(); if (!adult || !b || !b.Active) return; try { Skeleton.Read(component).NeedSkin(); return; } catch (BuildError e) { if (!WeightBuilder.Makes(component, e)) return; }
            component.adultConfirmed = true; WeightBuilder.Change(component, WeightBuilder.Read(component, b), made.Add);
        }
        public void Dispose() { foreach (var m in made) UnityEngine.Object.DestroyImmediate(m); if (copy) UnityEngine.Object.DestroyImmediate(copy); if (holder) UnityEngine.Object.DestroyImmediate(holder); EditorSceneManager.ClosePreviewScene(stage); }
    }

    /// <summary>What an avatar costs, counted on the avatar itself. Other tools that change it during an upload are not included.</summary>
    internal class Cost
    {
        public readonly int constraints, physbones, contacts, bits; readonly string pc, android; int[] mobile; readonly bool mobileCountsKnown;
        public Cost(GameObject g, int bits) { constraints = g.GetComponentsInChildren<VRCConstraintBase>(true).Length; physbones = g.GetComponentsInChildren<VRCPhysBone>(true).Length; contacts = g.GetComponentsInChildren<ContactBase>(true).Length; this.bits = bits; pc = Rank(g, false); android = Rank(g, true); mobileCountsKnown = mobile != null; if (mobile == null) mobile = new[] { physbones, 0, 0, 0, contacts, constraints, 0 }; else { physbones = mobile[0]; contacts = mobile[4]; constraints = mobile[5]; } }
        string Rank(GameObject g, bool android)
        {
            try { var s = new AvatarPerformanceStats(android); AvatarPerformance.CalculatePerformanceStats(g.name, g, s, android); if (android) { var p = s.physBone.GetValueOrDefault(); mobile = new[] { p.componentCount, p.transformCount, p.colliderCount, p.collisionCheckCount, s.contactCount.GetValueOrDefault(), s.constraintsCount.GetValueOrDefault(), SetupRank.Depth(g) }; } return SetupRank.Rate(g, s, android).Values.Max().ToString(); }
            catch (Exception) { return "unknown"; }                                              // some SDK versions need their own window open first
        }
        // creators.vrchat.com, "Performance Ranks", Mobile Avatar Component Limits (December 2026)
        static readonly string[] Parts = { "PhysBones", "PhysBone transforms", "PhysBone colliders", "PhysBone collision checks", "Contacts", "Constraints", "Constraint depth" }, PartsJapanese = { "PhysBone", "PhysBone の Transform", "PhysBone コライダー", "PhysBone の衝突判定", "コンタクト", "コンストレイント", "コンストレイントの深さ" }; static readonly int[] Limits = { 8, 64, 16, 64, 16, 150, 50 };
        static readonly int[] Medium = { 6, 32, 8, 32, 8, 120, 35 };

        internal JsonObject[] Headroom()
        {
            if (!mobileCountsKnown) return null;
            return Enumerable.Range(0, Limits.Length).Select(i => new JsonObject
            {
                { "category", Parts[i] }, { "category_ja", PartsJapanese[i] },
                { "medium", Medium[i] - mobile[i] }, { "hard", Limits[i] - mobile[i] }
            }).ToArray();
        }

        /// <summary>On Android and iOS, one part above its limit costs an avatar all PhysBones, contacts and constraints, also those that have nothing to do with us. Null when all is well.</summary>
        /// <summary>If the avatar was above one of them before, it lost everything there already, and we are not the reason. That is another code, for a quiet line.</summary>
        public static Problem MobileLimits(Cost a, Cost b, bool touch, bool accepted, bool on)
        {
            Func<Cost, int[]> above = c => Enumerable.Range(0, Limits.Length).Where(i => c.mobile[i] > Limits[i]).ToArray(); int[] was = above(a), now = above(b); if (now.Length == 0) return null;
            if (was.Length > 0) return new Problem("mobile_limits_before", was.Select(i => a.mobile[i] + " " + Parts[i] + " (limit " + Limits[i] + ")").ToArray()) { aboutJapanese = was.Select(i => PartsJapanese[i] + " " + a.mobile[i] + " (上限 " + Limits[i] + ")").ToArray() };
            // the easiest way back: without touch there are two PhysBones less
            string help = "", helpJapanese = ""; if (touch && now.Contains(0)) { int still = b.mobile[0] - 2 - Limits[0]; bool enough = still <= 0 && now.Length == 1; help = "Turning touch off (\"React to hands\" in step 3) saves 2 PhysBones" + (enough ? ", and that is enough here. " : still > 0 ? "; " + still + " more would have to go. " : ". "); helpJapanese = "ステップ 3 の「手に反応する」をオフにすると、PhysBone が 2 つ減" + (enough ? "り、上限以下になります。" : still > 0 ? "ります。あと " + still + " つ減らす必要があります。" : "ります。"); }
            var platform = Builder.Target(); string code = platform == BuildTarget.Android || platform == BuildTarget.iOS ? "mobile_limits_build" : accepted ? "mobile_limits_accepted" : on ? "mobile_limits_pc" : "mobile_limits";
            return new Problem(code, now.Select(i => b.mobile[i] + " " + Parts[i] + " (limit " + Limits[i] + ", " + a.mobile[i] + " before)").ToArray(), help) { detailJapanese = helpJapanese, aboutJapanese = now.Select(i => PartsJapanese[i] + " " + b.mobile[i] + " (上限 " + Limits[i] + "、今は " + a.mobile[i] + ")").ToArray() };
        }
        /// <summary>The same as Both, in one line for the build log.</summary>
        public static string Text(Cost a, Cost b) { var o = Both(a, b); return string.Join(", ", o.Keys.Where(k => k.EndsWith("_before")).Select(k => k.Replace("_before", "").Replace('_', ' ') + " " + o[k] + " > " + o[k.Replace("_before", "_after")])); }
        public static JsonObject Both(Cost a, Cost b)
        {
            return new JsonObject { { "constraints_before", a.constraints }, { "constraints_after", b.constraints }, { "physbones_before", a.physbones }, { "physbones_after", b.physbones }, { "contacts_before", a.contacts }, { "contacts_after", b.contacts }, { "synced_bits_before", a.bits }, { "synced_bits_after", b.bits }, { "synced_bits_max", VRCExpressionParameters.MAX_PARAMETER_COST }, { "rank_pc_before", a.pc }, { "rank_pc_after", b.pc }, { "rank_android_before", a.android }, { "rank_android_after", b.android }, { "mobile_headroom", b.Headroom() } };
        }
    }
}
