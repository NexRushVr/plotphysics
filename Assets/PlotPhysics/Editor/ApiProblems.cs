using System;
using System.Collections.Generic;
using System.Linq;

namespace NexRush.PlotPhysics
{
    /// <summary>Something to tell the caller. The code never changes, the sentences may.</summary>
    internal class Problem : Exception
    {
        public readonly string code; public readonly string[] about; public string[] aboutJapanese; public readonly string detail; public string detailJapanese; public readonly JsonObject more = new JsonObject();   // more: extra keys for some codes, such as a suggested bone
        public Problem(string code, params string[] about) : this(code, about, "") { }
        public static Problem With(string code, string detail) { return new Problem(code, new string[0], detail); }
        public Problem(string code, string[] about, string detail) { this.code = Problems.All.ContainsKey(code) ? code : "internal_error"; this.about = (about ?? new string[0]).Where(x => x != null).ToArray(); this.detail = detail ?? ""; }

        public int Exit { get { return Problems.All[code].exit; } }
        public bool Stops { get { return Exit > 0; } }
        public override string Message { get { return Sentence(false); } }
        public string Sentence(bool japanese) { return Fill(Problems.All[code].text[japanese ? 2 : 0], japanese); }
        public string Fix(bool japanese) { return Fill(Problems.All[code].text[japanese ? 3 : 1], japanese); }
        string Fill(string t, bool japanese) { return t.Replace("{0}", japanese ? string.Join("、", aboutJapanese ?? about) : string.Join(", ", about)).Replace("{1}", japanese ? detailJapanese ?? detail : detail).Trim(); }

        public JsonObject ToJson()
        {
            var o = new JsonObject { { "code", code }, { "severity", Stops ? "error" : "note" }, { "message", Sentence(false) }, { "fix", Fix(false) }, { "about", about } };
            foreach (string k in more.Keys) o.Add(k, more[k]); return o;
        }
    }

    /// <summary>Every problem code with its exit code (0 = note, 1 = avatar or project, 2 = wrong call) and its sentences: English, what to do, Japanese, what to do. {0} = the names, {1} = a detail.</summary>
    internal static class Problems
    {
        internal class Entry { public int exit; public string[] text; }
        public static readonly Dictionary<string, Entry> All = new Dictionary<string, Entry>();
        static void Add(string code, int exit, string en, string fix, string ja, string fixJa) { All.Add(code, new Entry { exit = exit, text = new[] { en, fix, ja, fixJa } }); }

        static Problems()
        {
            // ---- the call itself is wrong ----
            Add("wrong_use", 2, "The command line is wrong: {1}", "Use: -pp inspect|measure|plan|apply|verify|remove -ppScene <scene> [-ppAvatar <name or path>] [-ppIn <file>] [-ppOut <file>] [-ppSave]", "コマンドラインの書き方が違います: {1}", "書き方: -pp inspect|measure|plan|apply|verify|remove -ppScene <シーン> [-ppAvatar <名前かパス>] [-ppIn <ファイル>] [-ppOut <ファイル>] [-ppSave]");
            Add("scene_not_given", 2, "No scene was named.", "Add -ppScene with the path of the scene that holds the avatar, for example -ppScene Assets/My.unity.", "シーンが指定されていません。", "-ppScene にアバターのあるシーンのパスを書いてください。例: -ppScene Assets/My.unity");
            Add("input_not_found", 2, "The input file {0} cannot be read.", "Check the path after -ppIn. A relative path counts from the project folder.", "入力ファイル {0} を読めません。", "-ppIn のパスを確認してください。相対パスはプロジェクトのフォルダーから数えます。");
            Add("output_not_writable", 2, "The answer could not be written to {0}. {1}", "Choose another path for -ppOut. The answer is also in the log.", "結果を {0} に書けませんでした。{1}", "-ppOut に別のパスを指定してください。結果はログにもあります。");
            Add("json_invalid", 2, "The input is not a JSON object that can be read. {1}", "Correct the JSON and send it again.", "入力の JSON を読めません。{1}", "JSON を直して、もう一度送ってください。");
            Add("schema_not_supported", 2, "\"schema\" is missing or not one this version knows. This version knows schema 1.", "Add \"schema\": 1. If you have a newer input, update " + ToolInfo.Name + ".", "\"schema\" がないか、この版では使えません。この版は schema 1 です。", "\"schema\": 1 を入れてください。新しい入力の場合は " + ToolInfo.Name + " を更新してください。");
            Add("unknown_key", 2, "Unknown key: {0}.", "Check the spelling. Known here: {1}.", "知らないキーがあります: {0}", "つづりを確認してください。使えるキー: {1}");
            Add("wrong_type", 2, "{0} has the wrong kind of value.", "Expected: {1}.", "{0} の値の種類が違います。", "必要な種類: {1}");
            Add("recipe_missing", 2, "There is no recipe, so there is nothing to set.", "Add \"recipe\" with at least size_ml and support. Ask the person, use measure, or paste the recipe from the web page.", "レシピがありません。", "\"recipe\" に size_ml と support を入れてください。本人に聞くか、measure を使うか、ウェブページのレシピを貼り付けてください。");
            Add("recipe_incomplete", 2, "The recipe has no {0}.", "Add it. Size and support are never guessed, because they are the person's choice.", "レシピに {0} がありません。", "追加してください。この 2 つは本人が決めるものなので、自動では入りません。");
            Add("recipe_newer", 2, "This recipe is newer than this version of " + ToolInfo.Name + ".", "Update " + ToolInfo.Name + ", then try again.", "このレシピは、この版の " + ToolInfo.Name + " より新しいものです。", ToolInfo.Name + " を更新してから、もう一度試してください。");
            Add("support_unknown", 2, "{0} is not a support this version knows.", "Use none, bikini, bra, sports or max.", "{0} というサポートはありません。", "none、bikini、bra、sports、max のどれかを使ってください。");
            Add("value_out_of_range", 2, "{0} is out of range.", "Use a number from {1}.", "{0} が範囲外です。", "使える範囲: {1}");
            // ---- the avatar, the project or the confirmation ----
            Add("adult_not_confirmed", 1, "Nobody has confirmed that this character is an adult. The motion data describes adult bodies and may only be used on adult characters.", "Ask the person. Only if they clearly say yes, send \"adult_confirmed\": true. In the window: tick the box in step 1.", "このキャラクターが成人であることが、まだ確認されていません。このデータは成人の体のもので、成人のキャラクターにだけ使えます。", "ステップ 1 のチェックを入れてください。JSON の場合は、本人がはっきり「はい」と答えたときだけ \"adult_confirmed\": true を送ってください。");
            Add("play_mode", 1, "Unity is in Play mode, where changes are lost.", "Stop Play mode and try again.", "再生モード中です。ここでの変更は消えてしまいます。", "再生モードを止めてから、もう一度試してください。");
            Add("scene_not_found", 1, "The scene {0} was not found in this project.", "Use one of the scenes listed under \"choices\".", "シーン {0} がプロジェクトに見つかりません。", "\"choices\" にあるシーンを使ってください。");
            Add("save_would_lose_data", 1, "Nothing was changed or saved, because this scene has objects whose script or prefab is missing from the project: {0}{1}. Unity can lose their data for good when it saves the scene, also on other avatars.", "Install the missing packages first, for example with VCC or ALCOM, then try again. Send \"save_with_missing_parts\": true only if the person accepts the loss.", "このシーンには、スクリプトやプレハブがプロジェクトにないオブジェクトがあります: {0}{1}。保存すると、ほかのアバターも含めて、そのデータが消えることがあるため、何も変更せず、保存もしていません。", "先に、足りないパッケージを VCC や ALCOM などで入れてから、もう一度試してください。データが消えてもよい場合だけ \"save_with_missing_parts\": true を送ってください。");
            Add("backup_failed", 1, "No copy of the scene file could be made, so the scene was not saved. {1}", "Check that there is free space and that the folder " + SceneFile.Folder + " in the project can be written.", "シーンのコピーを作れなかったため、保存していません。{1}", "空き容量と、プロジェクトの " + SceneFile.Folder + " フォルダーに書き込めるかを確認してください。");
            Add("save_failed", 1, "The scene could not be saved. {1}", "Save the scene once by hand (File > Save) and check that the file is not read-only.", "シーンを保存できませんでした。{1}", "一度手動で保存し (File > Save)、ファイルが読み取り専用でないか確認してください。");
            Add("avatar_not_found", 1, "No avatar{1} was found in the open scenes.", "Use a name from \"choices\", or open the scene that holds the avatar.", "開いているシーンにアバターが見つかりません。{0}", "\"choices\" の名前を使うか、アバターのあるシーンを開いてください。");
            Add("avatar_ambiguous", 1, "More than one avatar fits: {0}.", "Name one of them. If the names are the same, use the \"id\" from \"choices\", or rename one of them.", "当てはまるアバターが複数あります: {0}", "どれか 1 つを指定してください。同じ名前の場合は \"choices\" の \"id\" を使うか、片方の名前を変えてください。");
            Add("not_an_avatar", 1, "{0} is not an avatar: it has no VRC Avatar Descriptor.", "Choose the avatar's root object, or add a VRC Avatar Descriptor with the VRChat SDK.", "{0} はアバターではありません (VRC Avatar Descriptor がありません)。", "アバターの一番上のオブジェクトを選ぶか、VRChat SDK で VRC Avatar Descriptor を付けてください。");
            Add("not_installed", 1, "{0} does not have " + ToolInfo.Name + " yet.", "Use apply first. In the window: press the button in step 4.", "{0} にはまだ " + ToolInfo.Name + " が付いていません。", "先に apply を使ってください。ウィンドウではステップ 4 のボタンを押してください。");
            Add("several_components", 1, "There is more than one " + ToolInfo.Name + " component on this avatar: {0}.", "Use remove, which takes all of them away, then apply again.", "このアバターには " + ToolInfo.Name + " が複数付いています: {0}", "remove で全部外してから、もう一度 apply してください。");
            Add("component_not_on_root", 1, "The " + ToolInfo.Name + " component sits on {0}, not on the avatar's root object.", "Use remove, then apply again.", ToolInfo.Name + " が一番上のオブジェクトではなく {0} に付いています。", "remove で外してから、もう一度 apply してください。");
            Add("bones_not_found", 1, "No matching pair of breast bones was found by name.", "Name the bones yourself as left_bone and right_bone{1}. If the avatar is posed, put it back in its normal pose first. If it has no such bones, this tool cannot move its chest.", "名前から胸のボーンを見つけられませんでした。", "左と右のボーンを自分で選んでください。{1}胸のボーンがないアバターは動かせません。");
            Add("bones_ambiguous", 1, "Several bones could be the breast bone: {0}.", "Name the right one for each side as left_bone and right_bone.", "胸のボーンの候補が複数あります: {0}", "左と右のボーンをそれぞれ選んでください。");
            Add("bones_uneven", 1, "The left and right breast have a different number of bones.", "Name the main bone of each side as left_bone and right_bone.", "左と右でボーンの数が違います。", "左右それぞれのメインのボーンを選んでください。");
            Add("same_bone", 1, "Left and right are the same bone: {0}.", "Name one bone per side.", "左と右に同じボーンが選ばれています: {0}", "左右で別のボーンを選んでください。");
            Add("bone_path_not_found", 1, "This avatar has no bone {0}.", "Use a path as inspect prints it, for example Armature/Hips/Spine/Chest/Breast_L.", "このアバターに {0} というボーンはありません。", "inspect が表示するパスを使ってください。例: Armature/Hips/Spine/Chest/Breast_L");
            Add("bone_path_ambiguous", 1, "The name {0} occurs more than once on this avatar.", "Use the whole path: {1}.", "{0} という名前のボーンが複数あります。", "パス全体を書いてください: {1}");
            Add("bone_outside_avatar", 1, "The bone {0} is not part of this avatar.", "Pick a breast bone from inside this avatar, or leave the bone empty to find it automatically.", "ボーン {0} はこのアバターのものではありません。", "このアバターの中のボーンを選ぶか、空にして自動で探してください。");
            Add("garment_outside_avatar", 1, "The garment {0} is not part of this avatar.", "Pick an object from inside this avatar, or leave it off the clothes list.", "服 {0} はこのアバターのものではありません。", "このアバターの中のオブジェクトを選ぶか、リストから外してください。");
            Add("garment_not_found", 1, "This avatar has no object {0}.", "Use a path below the avatar, for example Outfit/Sports Top. inspect lists clothes on the chest under \"clothes_on_chest\".", "このアバターに {0} というオブジェクトはありません。", "アバターの下のパスを書いてください。例: Outfit/Sports Top");
            Add("garment_ambiguous", 1, "The name {0} occurs more than once on this avatar.", "Use the whole path: {1}.", "{0} という名前のオブジェクトが複数あります。", "パス全体を書いてください: {1}");
            Add("garment_twice", 1, "The garment {0} is in the clothes list twice.", "Keep one entry per garment.", "服 {0} がリストに 2 回あります。", "1 つの服につき 1 つだけにしてください。");
            Add("bone_not_below_chest", 1, "The bone {0} is not below the chest bone.", "Pick the breast bone inside the avatar's own armature, not one of a piece of clothing.", "ボーン {0} は胸 (Chest) のボーンの下にありません。", "服ではなく、アバター本体のアーマチュアの中のボーンを選んでください。");
            Add("bone_not_on_chest", 1, "{0} is not on the chest, so the wrong part of the avatar would move.", "Pick the breast bones: they sit below the neck, in front of the chest bone. If the avatar has none, this tool cannot move its chest.", "{0} は胸のボーンではないため、別の部分が揺れてしまいます。", "首より下で、胸 (Chest) のボーンより前にある、胸のボーンを選んでください。胸のボーンがないアバターは動かせません。");
            Add("no_shared_chest", 1, "The two breast bones have no chest bone in common.", "Set the model's rig to Humanoid in its import settings, or pick bones inside the armature.", "左右のボーンに共通する胸 (Chest) のボーンがありません。", "モデルのインポート設定で Rig を Humanoid にするか、アーマチュアの中のボーンを選んでください。");
            Add("touch_bone_short", 0, "Touch will hardly do anything: {0} sits less than 2 cm from the tip of the breast, so turning it moves next to nothing.", "Nothing breaks. For touch that works, name a bone closer to the chest as left_bone and right_bone.", "手で触ってもほとんど動きません。{0} が胸の先端から 2 cm 以内にあり、回転してもほとんど動かないためです。", "このままでも問題はありません。触って動くようにするには、もっと胸板に近いボーンを左右それぞれ選んでください。");
            Add("arm_levers_need_humanoid", 0, "Arm swing is left out, because this avatar has no Humanoid rig with both upper arms.", "Nothing to do, everything else works. For arm swing, set the model's rig to Humanoid.", "両腕のある Humanoid の Rig がないため、「腕の動きに合わせる」は省かれます。", "そのままで大丈夫です。ほかの機能は動きます。腕の動きも使うには、Rig を Humanoid にしてください。");
            Add("arm_levers_need_newer_sdk", 0, "Arm swing is left out, because it needs VRChat SDK 3.10.6 or newer.", "Nothing to do, everything else works. For arm swing, update the VRChat SDK in VCC or ALCOM.", "「腕の動きに合わせる」には VRChat SDK 3.10.6 以降が必要なため、省かれます。", "そのままで大丈夫です。ほかの機能は動きます。腕の動きも使うには、VCC や ALCOM で VRChat SDK を更新してください。");
            Add("root_scale_uneven", 1, "The avatar's root object has a different scale on each axis.", "Give it the same number on X, Y and Z.", "一番上のオブジェクトのスケールが軸ごとに違います。", "X、Y、Z を同じ数字にしてください。");
            Add("height_unknown", 1, "The body height cannot be worked out.", "Set the view position in the VRC Avatar Descriptor, or give body_height_m.", "身長がわかりません。", "VRC Avatar Descriptor の View Position を設定するか、身長を入力してください。");
            Add("parameters_full", 1, "There is no room for the in-game dial. {1}", "Turn the in-game dial off, or free some synced parameters.", "ゲーム内ダイヤル用の空きがありません。{1}", "ゲーム内ダイヤルをオフにするか、同期パラメーターを減らしてください。");
            Add("fx_not_supported", 1, "Nothing can be added to the avatar's FX controller {0}: it is not a normal animator controller, or it is not saved as a file.", "Use a normal animator controller that is saved in the project, or turn the in-game dial off and link no clothes.", "FX コントローラー {0} には追加できません。通常の Animator Controller ではないか、ファイルとして保存されていません。", "プロジェクトに保存した通常の Animator Controller を使うか、ゲーム内ダイヤルをオフにして、サポートを変える服も外してください。");
            Add("bones_without_skin", 1, "No visible mesh of this avatar follows these bones, so moving them would change nothing: {0}.", "Pick other breast bones, or turn on the avatar's body in the scene. In the window: step 1.", "このボーンに付いて動くメッシュが見えないため、動かしても何も変わりません: {0}", "別の胸のボーンを選ぶか、シーンでアバターの体を表示してください。ウィンドウではステップ 1 です。");
            Add("other_breast_physics", 1, "This avatar already has another breast physics add-on.", "Remove it first, or keep it and leave out " + ToolInfo.Name + ".", "このアバターには、胸を揺らす別のアドオンがすでに入っています。", "先にそのアドオンを外すか、そのまま使って " + ToolInfo.Name + " を外してください。");
            Add("installed_twice", 1, ToolInfo.Name + " is in this project twice: in the folder Assets/PlotPhysics and as a package.", "Close Unity, delete the folder Assets/PlotPhysics and the file PlotPhysics.meta next to it, then remove " + ToolInfo.Name + " in VCC or ALCOM and add it again. The settings on your avatars stay.", ToolInfo.Name + " がこのプロジェクトに 2 つ入っています (Assets/PlotPhysics フォルダーとパッケージ)。", "Unity を閉じて、Assets/PlotPhysics フォルダーと、その隣の PlotPhysics.meta を削除してください。次に、VCC か ALCOM で " + ToolInfo.Name + " をいったん外して、もう一度追加します。アバターの設定は残ります。");
            Add("sdk_too_old", 1, "The VRChat SDK in this project ({0}) is too old: the chest would not move.", "Update the VRChat SDK in VCC or ALCOM to 3.9.0 or newer. If you use VRCFury, update that too.", "このプロジェクトの VRChat SDK ({0}) は古すぎるため、胸が動きません。", "VCC か ALCOM で VRChat SDK を 3.9.0 以降に更新してください。");
            Add("avatar_is_a_file", 1, "{0} is a prefab file, not the avatar in the scene. Nothing was changed.", "Pick the avatar in the Hierarchy window. If it is not there, drag the prefab into the scene first. If the prefab is open for editing, go back to the scene.", "{0} はシーンのアバターではなく、プレハブのファイルです。何も変更していません。", "Hierarchy ウィンドウのアバターを選んでください。なければ、先にプレハブをシーンに入れてください。プレハブの編集画面を開いている場合は、シーンに戻ってください。");
            Add("support_not_available", 1, "The settings file has nothing for the support {0}.", "Choose another support.", "設定ファイルに {0} のデータがありません。", "別のサポートを選んでください。");
            Add("settings_differ", 1, "The avatar has other settings than the ones you asked about: {0}.", "Use apply to set them. \"differences\" lists both values.", "アバターの設定が、指定したものと違います: {0}", "apply で設定してください。");
            Add("install_broken", 1, "A file of " + ToolInfo.Name + " is missing or cannot be read. {1}", "Install " + ToolInfo.Name + " again.", ToolInfo.Name + " のファイルがないか、読めません。{1}", ToolInfo.Name + " を入れ直してください。");
            // ---- measuring: the sentence with its numbers comes from the measuring part ----
            Add("no_mesh", 1, "{1}", "Turn on the avatar's body in the scene, or pick other breast bones, then measure again.", "胸のボーンに付いて動くメッシュが見えません。", "シーンでアバターの体を表示するか、別のボーンを選んで、もう一度測ってください。");
            Add("bones_move_nothing", 1, "{1}", "Check the left and right bone, or choose the size by hand.", "胸のボーンを動かしても、メッシュがほとんど動きません。", "左右のボーンを確認するか、サイズを手で選んでください。");
            Add("skin_missing", 1, "{1}", "Hide the clothes, turn on the full body mesh and measure again, or choose the size by hand.", "服の下の肌が切り取られているか、服を肌として測ったため、測れません。", "服を非表示にし、体全体のメッシュを表示してもう一度測るか、サイズを手で選んでください。");
            Add("nearly_flat", 1, "{1}", "If that looks wrong, choose the size by hand.", "胸の体積がほとんどありません。", "違うと思ったら、サイズを手で選んでください。");
            Add("height_wrong", 1, "{1}", "Give the right body height, then measure again. In the window: step 2.", "身長が体に合っていないため、測れません。", "ステップ 2 で正しい身長を入力して、もう一度測ってください。");
            Add("measure_failed", 1, "{1}", "Choose the size by hand.", "測れませんでした。", "サイズを手で選んでください。");
            Add("height_doubtful", 0, "{1}", "Check the body height, then measure again. In the window: step 2.", "身長が体に合っていないようです。サイズの結果に大きく影響します。", "ステップ 2 で身長を確認して、もう一度測ってください。");
            Add("chest_unlike_test_body", 0, "{1}", "Look at the range, or compare by eye in the window.", "まわりの肌から胸の位置がはっきりわからないため、数字はおおよそです。", "範囲も見てください。");
            Add("skin_unsure", 0, "{1}", "Hide the clothes and measure again.", "体がいくつかの部品に分かれているため、服を肌として測ったかもしれません。", "服を非表示にして、もう一度測ってください。");
            Add("sides_differ", 0, "{1}", "Check that both breast bones are right and that no slider changes only one side.", "左右の大きさが違います。左右とも同じサイズの設定を使います。", "左右のボーンと、片側だけ変えるスライダーがないか確認してください。");
            Add("clothes_much_bigger", 0, "{1}", "If the body was shrunk to fit under these clothes, reset that slider and measure again.", "服の下の肌を測りました。服の外側は、もっと大きいです。", "服に合わせて体を縮めるスライダーが入っていたら、戻してからもう一度測ってください。");
            Add("may_read_small", 0, "{1}", "If the outline sits inside the skin, drag it out by hand.", "大きな胸は、実際より小さく測られることがあります。", "線が肌の内側に入っていたら、手で外側にドラッグしてください。");
            Add("outside_tested_sizes", 0, "{1}", "Nothing to do.", "シミュレーションに合わせた範囲 (約 100 から 980 mL) の外です。大きいサイズの設定は、小さいサイズから計算しています。", "そのままで大丈夫です。");
            Add("measure_note", 0, "{1}", "Treat the number as rough.", "数字はおおよそです。", "範囲も見てください。");
            Add("later_tools_not_checked", 0, "This test builds only the part of " + ToolInfo.Name + ". What other tools do to the avatar after that shows only in the real upload, which checks it at the end.", "Nothing to do. If the avatar already has another breast physics add-on, use only one of the two.", "このテストで作るのは " + ToolInfo.Name + " の部分だけです。そのあとにほかのツールがすることは、実際のアップロードの最後に確認します。", "そのままで大丈夫です。胸を揺らす別のアドオンが入っている場合は、どちらか片方だけを使ってください。");
            Add("build_failed", 1, "The trial build stopped. {1}", "Read the message. If it does not help, report it with the avatar's bone names.", "試しのビルドが止まりました。{1}", "メッセージを確認してください。解決しない場合は報告してください。");
            Add("internal_error", 1, "Something went wrong inside " + ToolInfo.Name + ": {1}", "Please report this message.", ToolInfo.Name + " の中でエラーが起きました: {1}", "このメッセージを報告してください。");
            // ---- notes ----
            Add("size_outside_range", 0, "The settings do not cover this size, so the nearest one is used: {1}.", "Nothing to do. For a true match choose a size inside the range.", "このサイズのデータはないため、一番近いサイズを使います: {1}", "そのままで大丈夫です。正確に合わせるには範囲内のサイズを選んでください。");
            Add("size_not_simulated", 0, "{1}", "Nothing to do. Trust your eye more than the numbers here.", "{1}", "そのままで大丈夫です。数字より見た目を優先してください。");
            Add("support_estimated", 0, "Max support is an estimate: the sports bra settings with about 19% less movement, from a cloth simulation of three sizes.", "Nothing to do. If it looks too stiff, choose the sports bra.", "最大サポートは推定です。3 つのサイズの布シミュレーションから、スポーツブラより約 19% 動きを小さくしています。", "そのままで大丈夫です。硬すぎると感じたら、スポーツブラを選んでください。");
            Add("softness_outside_range", 0, "This softness was not measured, so the nearest one is used: {1}.", "Nothing to do. For a true match choose a softness inside the range.", "この柔らかさのデータはないため、一番近い値を使います: {1}", "そのままで大丈夫です。");
            Add("damping_not_supported", 0, "Damping cannot be changed yet, so 1 is used.", "Nothing to do.", "減衰はまだ変えられないため、1 を使います。", "そのままで大丈夫です。");
            Add("parameters_compressed", 0, "The synced parameters are full. {1}", "VRCFury is installed and may compress them. If the upload fails, turn the in-game dial off.", "同期パラメーターがいっぱいです。{1}", "VRCFury が圧縮する可能性があります。アップロードに失敗したら、ゲーム内ダイヤルをオフにしてください。");
            Add("other_constraints", 0, "This avatar has constraints of its own on the same bones: {0}. They will fight with " + ToolInfo.Name + ".", "Remove them or switch them off.", "同じボーンに別のコンストレイントが付いています: {0}", "動きがぶつかるので、外すかオフにしてください。");
            Add("extra_bones_kept", 0, "Extra bones that were set by hand are kept.", "Nothing to do. They can be changed in the component's inspector.", "手で追加したボーンはそのまま残ります。", "そのままで大丈夫です。変更はコンポーネントのインスペクターでできます。");
            Add("clothes_kept", 0, "The input has no \"clothes\", so the clothes that are linked now stay linked: {0}.", "Nothing to do. To unlink them, send \"clothes\": [].", "サポートを変える服は、今のまま残ります: {0}", "そのままで大丈夫です。");
            Add("garment_no_effect", 0, "These clothes give the same support as \"support\", so they change nothing: {0}.", "Fine if that is right. \"support\" is what is worn when all of the linked clothes are off.", "この服のサポートは普段と同じなので、何も変わりません: {0}", "正しければ、そのままで大丈夫です。「着ているもの」は、リストの服を全部脱いだときの状態です。");
            Add("component_in_prefab", 0, "The component is part of the prefab {0}, so it was only taken off the avatar in this scene.", "To remove it everywhere, open the prefab and remove the component there.", "コンポーネントはプレハブ {0} の一部なので、このシーンのアバターからだけ外しました。", "すべてから外すには、プレハブを開いてコンポーネントを削除してください。");
            Add("scene_parts_missing", 0, "This scene has objects whose script or prefab is missing from the project: {0}{1}. Saving the scene can lose their data for good, also on other avatars.", "Install the missing packages before you save, for example with VCC or ALCOM. Keep a copy of the scene.", "このシーンには、スクリプトやプレハブがプロジェクトにないオブジェクトがあります: {0}{1}。シーンを保存すると、ほかのアバターも含めて、そのデータが消えることがあります。", "保存する前に、足りないパッケージを VCC や ALCOM などで入れてください。シーンのコピーも残しておいてください。");
            Add("mobile_limits", 1, "With {0}, this avatar goes above VRChat's limits for Android and iOS. VRChat then removes ALL PhysBones, contacts and constraints of the avatar there, also those of hair, tail and skirt.", "{1}If you use this avatar only on PC, nothing changes there: tick the box in step 4 of the window, or send \"mobile_loss_accepted\": true if the person clearly says yes.", "{0}: Android と iOS の上限を超えます。そこでは、髪やしっぽやスカートも含めて、アバターの PhysBone、コンタクト、コンストレイントがすべて VRChat に外されます。", "{1}PC だけで使う場合は影響ありません。ステップ 4 のチェックを入れてください。");
            Add("mobile_limits_build", 1, "This project builds for Android or iOS. With {0}, this avatar goes above VRChat's limits there. VRChat then removes ALL PhysBones, contacts and constraints of the avatar there, also those of hair, tail and skirt.", "{1}Or take " + ToolInfo.Name + " off this version of the avatar. To upload for PC, switch the platform in the VRChat SDK window.", "このプロジェクトは Android か iOS 用です。{0}: Android と iOS の上限を超えます。そこでは、髪やしっぽやスカートも含めて、アバターの PhysBone、コンタクト、コンストレイントがすべて VRChat に外されます。", "{1}または、この版のアバターから " + ToolInfo.Name + " を外してください。PC 用にアップロードする場合は、VRChat SDK のウィンドウでプラットフォームを切り替えてください。");
            Add("mobile_limits_accepted", 0, "On Android and iOS this avatar loses all PhysBones, contacts and constraints, because it goes above a limit there: {0}. You said yes to that.", "Nothing to do for PC. {1}", "Android と iOS では上限を超えるため、このアバターの PhysBone、コンタクト、コンストレイントがすべて外されます: {0}。これは確認済みです。", "PC では何もしなくて大丈夫です。{1}");
            Add("mobile_limits_before", 0, "This avatar was above VRChat's limits for Android and iOS before: {0}. " + ToolInfo.Name + " changes nothing about that.", "Nothing to do for PC. For Android and iOS, an avatar above a limit loses all PhysBones, contacts and constraints, with or without " + ToolInfo.Name + ".", "このアバターは、もともと Android と iOS の上限を超えています: {0}。" + ToolInfo.Name + " を付けても、それは変わりません。", "PC では何もしなくて大丈夫です。Android と iOS では、上限を超えたアバターの PhysBone、コンタクト、コンストレイントは、" + ToolInfo.Name + " がなくてもすべて外されます。");
            Add("vrchat_defaults_replaced", 0, "This avatar uses VRChat's default {0}. On the uploaded copy it is replaced by one that only holds " + ToolInfo.Name + ", so the default emotes in the menu and the default face poses can be missing.", "If you use them, turn the in-game dial off and link no clothes, or give the avatar its own menu and FX controller first.", "このアバターは VRChat 標準の {0} を使っています。アップロードされるコピーでは " + ToolInfo.Name + " だけのものに置き換わるため、標準のエモートや表情が使えなくなることがあります。", "使いたい場合は、ゲーム内ダイヤルをオフにしてサポートを変える服も外すか、先にアバター専用のメニューと FX コントローラーを用意してください。");
            Add("outfit_physbones_stay", 0, "These PhysBones seem to move the chest of an outfit and stay as they are: {0}. The outfit can then swing differently from the body and cut through it.", "If the outfit moves with the avatar's own chest bones, remove these PhysBones, or give its bones the same names as the avatar's.", "服の胸を動かしているらしい PhysBone は、そのまま残ります: {0}。服だけ別に揺れて、体に食い込むことがあります。", "服がアバターの胸のボーンに合わせて動く場合は、この PhysBone を外すか、服のボーンをアバターと同じ名前にしてください。");
            Add("mesh_not_readable", 0, "Unity may not read the mesh {0}, so the tip of the breast and the share of each bone are only guessed.", "Select the model file, switch on Read/Write in the Model tab of its import settings, and press Apply.", "メッシュ {0} を Unity が読み取れないため、胸の先端の位置と各ボーンの割合は推測になります。", "モデルのファイルを選び、インポート設定の Model タブで Read/Write をオンにして、Apply を押してください。");
            Add("avatar_posed", 0, "The chest is turned by {1} degrees from the pose stored in the model. " + ToolInfo.Name + " takes the pose in the scene as standing, so the chest would rest in the wrong place.", "Put the avatar back in its normal pose, then upload. If it always stands like this, nothing needs to be done.", "胸が、モデルに保存されているポーズから {1} 度回っています。シーンのポーズを「立っている姿」として使うため、胸の位置がずれます。", "アバターを元のポーズに戻してからアップロードしてください。いつもこの姿勢なら、そのままで大丈夫です。");
            Add("synced_bits_over_limit", 0, "This avatar already uses too many synced bits, {1}, without " + ToolInfo.Name + ". It cannot be uploaded unless something such as VRCFury compresses them.", "Free some synced parameters, or make sure that the tool which compresses them is installed.", "このアバターは " + ToolInfo.Name + " なしでも同期ビットが多すぎます ({1})。VRCFury などで圧縮しないとアップロードできません。", "同期パラメーターを減らすか、圧縮するツールが入っているか確認してください。");
            Add("not_saved", 0, "The change is only in the open scene and is not saved yet.", "Save the scene (Ctrl+S), or send \"save_scene\": true or -ppSave.", "変更はまだ保存されていません。", "シーンを保存してください (Ctrl+S)。");
        }

        /// <summary>The build part of the package gives its errors a code and the names they are about.</summary>
        public static Problem From(BuildError e)
        {
            if (e.code == "bones_not_found") return new Problem(e.code, new string[0], e.left ? ", or use the suggested pair if it is right" : "") { detailJapanese = e.left ? "候補が正しければ、それを使えます。" : "" };
            return new Problem(e.code != null && All.ContainsKey(e.code) ? e.code : "build_failed", e.about, e.code == "value_out_of_range" ? "0 upwards" : e.Message);
        }
    }
}
