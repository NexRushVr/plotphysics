# PlotPhysics for agents

PlotPhysics adds chest or Butt motion to **adult** VRChat avatars. The rig builds on the upload copy.

## Rules

1. **Ask the person: "Is this character an adult?"** Send `"adult_confirmed": true` only after a clear yes, then in every call. A yes counts for one avatar only. No yes: stop.
2. Let the person choose size and clothing. Offer `measure` after adjusting sliders. Show the estimate, range, `body_height_m` and `body_height_from`. Check the outline in step 2. Trust their eye.

3. **Run `plan` before `apply`.** Show the changes, wait for their OK.
4. **Never upload.** The person does that.
5. Work on a copy of the project that has every package the avatar needs. Don't edit the avatar or the package to get around a problem.

## Before you start

- It is installed if the project has `Packages/com.nexrush.plotphysics` or `Assets/PlotPhysics`. If not, ask the person to [install it](https://github.com/NexRushVr/plotphysics#install).
- Close the project in the Unity editor, or the command may hang.
- Use the Unity version from `ProjectSettings/ProjectVersion.txt`, usually `C:\Program Files\Unity\Hub\Editor\<version>\Editor\Unity.exe`.

## Commands, in this order

| Command | What it does | `-ppIn` | Changes the avatar |
|---|---|---|---|
| `inspect` | Finds setup, bones, height, clothes, weights and `share_link` | optional | no |
| `measure` | Size of one breast: `measured.likely_ml`, `low_ml`, `high_ml` | needed | no |
| `plan` | Dry run: every change, cost and rank | needed | no |
| `apply` | Adds or updates the component | needed | yes |
| `bake` | Saves a finished prefab for distribution | needed | no |
| `verify` | Checks a throwaway build. With `-ppIn` also compares settings | optional | no |
| `remove` | Takes the component off | optional | yes |

```
Unity -batchmode -projectPath "<project>" -executeMethod NexRush.PlotPhysics.Cli.Run -logFile "<folder>/pp.log" -pp <command> -ppScene "Assets/My Scene.unity" -ppAvatar "My Avatar" -ppIn "<folder>/in.json" -ppOut "<folder>/out.json"
```

- Use full paths. Don't add `-quit`.
- Omit `-ppAvatar` on first `inspect`. Ask which avatar if `choices` lists several.
- `apply` and `remove` require `-ppSave` for persistence. This saves the entire scene. Resolve missing prefabs or scripts first.
- Allow several minutes. Use a fresh output path. Missing output? Check the log.
- Exit 0 succeeds, 1 reports problems, 2 indicates incorrect usage.
- In the open editor use `NexRush.PlotPhysics.Api.Plan(json)` and related methods.

## Butt

For buttock bones, `plan` and `apply` accept `butt` with `size` (small, medium, large), `feel` (calm, natural, dance, anime), `softness`, `strength` and `dial`. Set `butt.chest` false for Butt alone. Omit `butt` to keep, send null to remove. Ask before enabling Butt from a link.

## Finished copies for distribution

Prefer VCC or ALCOM. For a requested prefab, confirm adulthood again. Creator and buyer need VRChat SDK 3.10.6+. Run `-pp bake` or `Api.Bake(json)` with `{"schema":1,"adult_confirmed":true,"finished_folder":"Assets/My Avatar finished"}` in `-ppIn`. Choose a new folder or omit it. Omit `-ppSave`, recipes and options. Check `finished_prefab`, explain `dependencies_outside_folder` and include notices and buyer text.

## Example

`in.json` (`measure` also works without `recipe`):

```json
{"schema": 1, "avatar": "My Avatar", "adult_confirmed": true,
 "recipe": {"recipe": 1, "size_ml": 534.21, "support": "bra"}}
```

Shortened `plan` output for two chest bones per side. Use the avatar’s actual plan for costs.

```json
{"schema": 1, "tool": "PlotPhysics", "command": "plan", "ok": true, "problems": [],
 "changes": [{"setting": "component", "from": null, "to": "added to My Avatar"}],
 "on_upload": {"adds_constraints": 27, "adds_physbones": 4, "removes_physbones": 4, "adds_contacts": 0, "adds_synced_bits": 8},
 "cost": {"rank_pc_before": "Medium", "rank_pc_after": "Medium"}}
```

`apply` must answer with `saved` true, `verify` with `trial_build_ok` true. With a `synced_bits_over_limit` note, don't say "ready to upload".

**Recipe** uses `size_ml` per side at 1.70 m (100–3000). Above 984.55 report `uses.size_basis`. For `support` choose `none` (loose top), `bikini` (fitted), `bra`, `sports` or `max` (estimated compression). Optional `softness` 1–2 and `strength` (1 matches simulation).

Replace `recipe` with `share_link` to retain unspecified size and options. Rule 1 still applies.

**Options** and their normal values:

```json
{"options": {"in_game_dial": true, "softness_dial": false, "touch": true, "arm_levers": true, "left_bone": "", "right_bone": "", "body_height_m": 0}}
```

**Clothes the menu switches:** add `"clothes": [{"item": "Outfit/Sports Top", "support": "sports"}]` to `options`. While one is on, it counts instead of `support`, even if softer. The firmest one on wins. `inspect` lists candidates in `clothes_on_chest`, guessed from the name: check, then ask. Left out, the links stay. `[]` removes them.

With `recipe`, any other key you leave out goes back to normal. To change one thing, send `installed.recipe` and `installed.options` from `inspect` with that change. [All keys](https://github.com/NexRushVr/plotphysics/blob/main/Assets/PlotPhysics/Editor/Api.schema.json).

**Skin weights:** pass on `weights.text`. If `weights.verdict` is `fine` or `unknown`, leave them. Otherwise the person can add the component [PlotPhysics Smooth body weight painting](https://github.com/NexRushVr/plotphysics/blob/main/GUIDE.md#skin-weights).

## Problem codes

Each problem has `code`, `severity`, `message` and `fix`. Stop on errors. Explain notes.

| Code | What to do |
|---|---|
| `adult_not_confirmed` | Rule 1 |
| `chest_rig_changed` `butt_rig_changed` | Check the log for another tool changing the spring |
| `butt_measure_skin` | Unhide the body and remeasure or enter Size |
| `butt_depth_default` | Explain preset depth |
| `butt_feel_replaced` `butt_support_ignored` | Explain the replacement Feel or Nothing tight |
| `bones_not_found` `bones_ambiguous` `bones_uneven` `same_bone` `bone_path_not_found` `bone_path_ambiguous` `bone_outside_avatar` `bone_not_below_chest` `bone_not_on_chest` `bones_without_skin` `no_shared_chest` | Ask, then set `left_bone` and `right_bone` |
| `no_mesh` `bones_move_nothing` `skin_missing` `nearly_flat` `measure_failed` | Ask for a size |
| `height_wrong` `height_unknown` | Ask, then set `body_height_m` |
| `avatar_not_found` `avatar_is_a_file` `avatar_ambiguous` `not_an_avatar` `scene_not_found` `scene_not_given` | `choices` lists the avatars or scenes. Ask which |
| `garment_not_found` `garment_ambiguous` `garment_twice` `garment_outside_avatar` | Correct `clothes` with paths from `inspect` |
| `parameters_full` `support_not_available` | Ask before you turn off `in_game_dial` or change the support |
| `share_invalid` `share_open_first` `share_multiple` | Copy one full link |
| `share_newer` `share_support` | Check the version |
| `share_twice` `share_incomplete` `share_value` `share_conflict` | Correct the input |
| `share_unknown` `share_unknown_hidden` | Report skipped keys |
| `butt_link_confirmation` | Ask before enabling Butt |
| `butt_dial_exists` | Rename the existing parameter or turn off the Butt Dial |
| `butt_bones_missing` `butt_bones_ambiguous` `butt_bones_no_skin` | Check the named buttock bones and skin |
| `finished_copy` | Return to the original avatar to change the motion |
| `finished_folder_exists` `finished_folder_invalid` | Choose a fresh folder under Assets |
| `finished_sdk_old` `finished_save_failed` | Stop and show the message |
| Note: `finished_dependencies` | Include the files listed in Dependencies.txt |
| `not_installed` `settings_differ` | `plan` and `apply`, or compare |
| `mobile_limits` | Show the message and ask. Only after a clear yes: `"mobile_loss_accepted": true` in `options` |
| `mobile_limits_build` | Ask: `touch` off saves 2 PhysBones |
| `weights_not_readable` `weights_no_body` `weights_no_skin` `weights_no_shape` `weights_need_humanoid` `weights_failed` `component_missing` | Smooth body weight painting: do what `fix` says |
| `clothes_failed` | Fix outfit weight painting: set the garments to Leave as it is, and report it |
| `other_breast_physics` `installed_twice` `sdk_too_old` `save_would_lose_data` `play_mode` `several_components` `component_not_on_root` `root_scale_uneven` | Ask the person to correct it in Unity |
| `wrong_use` `input_not_found` `output_not_writable` `json_invalid` `schema_not_supported` `unknown_key` `wrong_type` `recipe_missing` `recipe_incomplete` `recipe_newer` `support_unknown` `value_out_of_range` | Correct your call or `in.json` |
| `fx_not_supported` `install_broken` `backup_failed` `save_failed` `build_failed` `internal_error` | Stop, show the message |
| Notes: `height_doubtful` `chest_unlike_test_body` `skin_unsure` `sides_differ` `clothes_much_bigger` `outside_tested_sizes` `may_read_small` `measure_note` | The size is rough. Say why |
| Notes: `size_not_simulated` `support_estimated` `size_outside_range` `softness_outside_range` `damping_not_supported` `parameters_compressed` `other_constraints` `clothes_kept` `garment_no_effect` `extra_bones_kept` `component_in_prefab` `not_saved` `touch_bone_short` `arm_levers_need_humanoid` `arm_levers_need_newer_sdk` `scene_parts_missing` `synced_bits_over_limit` `mobile_limits_accepted` `mobile_limits_pc` `mobile_limits_before` `later_tools_not_checked` `vrchat_defaults_replaced` `outfit_physbones_stay` `mesh_not_readable` `split_guessed` `weights_cut_away` `avatar_posed` | Go on, say so. `not_saved`: add `-ppSave` |
