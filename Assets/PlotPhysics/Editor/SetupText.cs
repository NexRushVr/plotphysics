using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace NexRush.PlotPhysics
{
    /// <summary>Every sentence of the step-by-step window, English with Japanese next to it. Problems have their own table in ApiProblems.cs.</summary>
    internal static class SetupText
    {
        public static string Get(string key, bool japanese, params object[] args) { var t = All[key][japanese ? 1 : 0]; return args.Length == 0 ? t : string.Format(t, args); }

        const string LanguageKey = ToolInfo.Id + ".Language";
        /// <summary>The language of the windows: chosen in the step-by-step window, and before that the one of the computer.</summary>
        public static bool Japanese { get { return EditorPrefs.HasKey(LanguageKey) ? EditorPrefs.GetString(LanguageKey) == "ja" : Application.systemLanguage == SystemLanguage.Japanese; } set { EditorPrefs.SetString(LanguageKey, value ? "ja" : "en"); } }

        /// <summary>The one place for the four choices of what is worn, for every menu that offers them.</summary>
        public static string Worn(Support s, bool japanese = false) { return Get("support_" + Presets.Keys[(int)s], japanese); }

        /// <summary>What to do about a problem, for someone at the window.</summary>
        public static string Fix(Problem p, bool japanese) { return All.ContainsKey("fix_" + p.code) ? Get("fix_" + p.code, japanese) : p.Fix(japanese); }

        public static readonly Dictionary<string, string[]> All = new Dictionary<string, string[]>
        {
            { "title", new[] { "Set up my avatar", "アバターの設定" } },
            { "share_copy", new[] { "Copy share link", "共有リンクをコピー" } },
            { "share_size", new[] { "Include the size ({0} mL)", "サイズ（{0} mL）を含める" } },
            { "share_see", new[] { "See it on the web page", "ウェブページで見る" } },
            { "share_by", new[] { "Link made with PlotPhysics {0}.", "PlotPhysics {0} で作成されたリンクです。" } },
            { "share_copied", new[] { "Share link copied.", "共有リンクをコピーしました。" } },
            { "share_tip", new[] { "Shares the recipe. Garment links, bones, dials and adult confirmation stay with your avatar.", "レシピを共有します。衣装のリンク、ボーン、ダイヤル、成人確認はアバターに残ります。" } },
            { "finished_save", new[] { "Save a finished copy", "完成コピーを保存" } },
            { "finished_explain", new[] { "Save a new prefab that buyers can use without PlotPhysics.", "購入者が PlotPhysics なしで使える新しいプレハブを保存します。" } },
            { "finished_parent", new[] { "Choose where to create the finished folder", "完成コピーのフォルダーを作る場所を選択" } },
            { "finished_cancel", new[] { "Cancel", "キャンセル" } },
            { "finished_saved", new[] { "Saved {0}", "{0} を保存しました。" } },
            { "finished_warning", new[] { "Save again if the body, bones, FX, menu or parameters change. Include external avatar files listed in Dependencies.txt.", "体、ボーン、FX、メニュー、パラメーターを変更したらもう一度保存してください。Dependencies.txt に記載された外部ファイルも含めてください。" } },
            { "intro", new[] { "Gives the chest of an adult avatar realistic motion, in four steps. Nothing is changed before step 4.", "成人アバターの胸に自然な動きを付けます。全部で 4 ステップです。ステップ 4 までは何も変わりません。" } },
            { "avatar", new[] { "Avatar", "アバター" } },
            { "avatar_tip", new[] { "Your avatar in the open scene. It is the object that has the VRC Avatar Descriptor.", "開いているシーンのアバターです。VRC Avatar Descriptor が付いているオブジェクトを選びます。" } },
            { "no_avatar", new[] { "Open the scene with your avatar, then choose the avatar above. You can drag it here from the Hierarchy window (the list of everything in the scene).", "アバターのあるシーンを開いて、上でアバターを選んでください。Hierarchy ウィンドウ (シーンにあるものの一覧) からドラッグできます。" } },
            { "step1", new[] { "1 Check", "1 確認" } }, { "step2", new[] { "2 Size", "2 サイズ" } }, { "step3", new[] { "3 Feel", "3 動き" } }, { "step4", new[] { "4 Ready", "4 完成" } },
            { "stale_plan", new[] { "After an update or a switch to another way of installing, the next upload may stand still at \"Compiling Scripts\". To avoid that, close Unity, delete the folder Library/Bee in your project and open it again. Unity makes that folder new.", "更新したり入れ方を変えたりしたあと、次のアップロードが「Compiling Scripts」で止まることがあります。防ぐには、Unity を閉じ、プロジェクトの Library/Bee フォルダを削除してから、もう一度開いてください。このフォルダは Unity が作り直します。" } },
            { "back", new[] { "Back", "戻る" } }, { "next", new[] { "Next", "次へ" } },

            { "check_what", new[] { "This step looks at your avatar and shows what it found.", "アバターを調べて、見つかったものを表示します。" } },
            { "adult", new[] { "This character is an adult", "このキャラクターは成人です" } },
            { "adult_why", new[] { "The motion data comes from adult bodies and may only be used on adult characters. Only you can confirm this.", "動きのデータは成人の体のもので、成人のキャラクターにだけ使えます。確認できるのはあなただけです。" } },
            { "found", new[] { "What we found", "見つかったもの" } },
            { "bones", new[] { "Chest bones", "胸のボーン" } },
            { "bones_tip", new[] { "A bone is an invisible handle inside the avatar. When it moves, the skin around it moves along.", "ボーンはアバターの中にある見えない骨組みです。動かすと、まわりの肌も一緒に動きます。" } },
            { "layout_one_bone", new[] { "One bone per side.", "左右に 1 本ずつあります。" } },
            { "layout_chain", new[] { "A short chain of bones per side.", "左右に、つながったボーンがあります。" } },
            { "layout_main_and_upper", new[] { "A main bone and an upper bone per side.", "左右に、メインと上側のボーンがあります。" } },
            { "layout_two_physbones", new[] { "A main bone and an upper bone per side, and both swing on their own.", "左右に、メインと上側のボーンがあり、別々に揺れます。" } },
            { "layout_side_by_side", new[] { "Two bones in the same place per side. They move together.", "左右それぞれ、同じ位置に 2 本あります。いっしょに動きます。" } },
            { "layout_other", new[] { "An unusual setup. It should work, and you can watch it in step 4.", "めずらしい構成ですが、動くはずです。ステップ 4 で確認できます。" } },
            { "left_bone", new[] { "Left bone", "左のボーン" } }, { "right_bone", new[] { "Right bone", "右のボーン" } },
            { "bone_tip", new[] { "Left and right as the avatar sees it. Drag another bone here if this one is wrong.", "アバターから見た左右です。違う場合は、正しいボーンをここにドラッグしてください。" } },
            { "auto", new[] { "Found automatically.", "自動で見つけました。" } },
            { "empty_auto", new[] { "Empty = automatic.", "空 = 自動" } },
            { "details", new[] { "Details", "くわしく" } }, { "by_hand", new[] { "Chosen by you.", "あなたが選びました。" } }, { "use_auto", new[] { "Go back to automatic", "自動に戻す" } },
            { "height", new[] { "Body height (m)", "身長 (m)" } }, { "height_tip", new[] { "From the floor to the top of the head, without hair or ears. The motion is scaled to it.", "床から頭のてっぺんまで。髪や耳は入れません。動きの大きさに使います。" } },


            { "replaced", new[] { "{0} PhysBones will be replaced on the uploaded copy. The avatar in your scene keeps them.", "{0} 個の PhysBone は、アップロードされるコピーで置き換わります。シーンのアバターには残ります。" } },
            { "replaced_none", new[] { "Nothing. The motion is added new.", "ありません。新しく動きを付けます。" } },
            { "physbone_tip", new[] { "A PhysBone is the part of VRChat that makes hair, ears or a chest swing. Two of them on one bone would fight.", "PhysBone は、髪や耳や胸を揺らす VRChat の部品です。1 つのボーンに 2 つあると、動きがぶつかります。" } },

            { "look_again", new[] { "Look again", "もう一度調べる" } },
            { "weights", new[] { "Skin weights", "スキンウェイト" } },
            { "weights_fine", new[] { "Leave them as they are.", "そのままにしてください。" } },
            { "weights_help", new[] { "To change that, finish the four steps first. Then add the component NexRush > {0} better weights to the avatar.", "改善するには、まず 4 つのステップを終えてください。そのあと、アバターに NexRush > {0} better weights コンポーネントを追加します。" } },
            { "weights_bones", new[] { "Chest bones can be added on the uploaded copy. Add two components to the avatar: NexRush > {0}, where you confirm that the character is an adult, and NexRush > {0} better weights, where you tick \"Add chest bones\". Then come back here.", "アップロード用のコピーに胸のボーンを追加できます。アバターに 2 つのコンポーネントを追加してください。NexRush > {0} で成人のキャラクターであることを確認し、NexRush > {0} better weights で「胸のボーンを追加」にチェックを入れます。そのあと、ここに戻ってください。" } },
            { "weights_on", new[] { "Better weights are switched on for this avatar ({0}%).", "このアバターでは新しいウェイトがオンです ({0}%)。" } },
            { "weights_made", new[] { "This avatar has no chest bones of its own. They are made on the uploaded copy.", "このアバター自体には胸のボーンがありません。アップロード用のコピーに作られます。" } },
            { "looks_good", new[] { "Both chest bones were found. Press Next. You can watch them move in step 4.", "左右の胸のボーンが見つかりました。「次へ」を押してください。動きはステップ 4 で見られます。" } },
            { "looks_good_tick", new[] { "Both chest bones were found. If this character is an adult, tick the box above and press Next. You can watch the bones move in step 4.", "左右の胸のボーンが見つかりました。成人のキャラクターなら、上のチェックを入れて「次へ」を押してください。動きはステップ 4 で見られます。" } },
            { "wrong", new[] { "Does something look wrong?", "何か違いますか?" } },
            { "wrong_check", new[] { "Open the avatar in the Hierarchy window and look below Hips, Spine and Chest for names like Breast, Boob or Bust. Drag the left and the right one into the two fields above. If there are no such bones, this tool cannot move the chest of this avatar.", "Hierarchy ウィンドウでアバターを開き、Hips、Spine、Chest の下で Breast、Boob、Bust のような名前を探してください。左と右のボーンを、上の 2 つの欄にドラッグします。そのようなボーンがないアバターの胸は動かせません。" } },
            { "use_pair", new[] { "Use {0} and {1}", "{0} と {1} を使う" } },

            { "size_what", new[] { "This step sets how big the chest is, because a bigger one swings slower and further.", "胸の大きさを決めます。大きいほど、ゆっくり大きく揺れるためです。" } },
            { "size", new[] { "Size (mL per side)", "サイズ (片側 mL)" } },
            { "size_range", new[] { "About {0} mL per side ({1} to {2} is possible).", "片側 約 {0} mL ({1} から {2} の可能性があります)。" } },
            { "size_plain", new[] { "{0} mL per side.", "片側 {0} mL です。" } },
            { "size_look", new[] { "Look at the outline on your avatar. If it fits, press Next. If not, drag the arrow.", "アバターの上の線を見てください。合っていれば「次へ」、違っていれば矢印をドラッグします。" } },
            { "size_unsure", new[] { "Not sure? Measure your avatar, or show the outline and compare.", "迷ったら、アバターを測るか、線を表示して比べてください。" } },
            { "size_compare", new[] { "Show the outline to compare it with your avatar.", "線を表示して、アバターと比べてください。" } },
            { "height_used_auto", new[] { "Body height used: {0} m, worked out from where the avatar's eyes are. The size depends on it, so correct it here if it is wrong.", "使っている身長: {0} m。目の位置から計算しました。サイズに影響するので、違っていたらここで直してください。" } },
            { "height_used_you", new[] { "Body height used: {0} m, typed by you.", "使っている身長: {0} m。あなたが入力した値です。" } },
            { "size_more", new[] { "More", "その他" } },
            { "nearest", new[] { "The nearest size with settings of its own is {0} mL.", "専用の設定がある一番近いサイズは {0} mL です。" } },
            { "size_tip", new[] { "The volume of one side. 1 mL is one cubic centimetre. The number is for a body 1.70 m tall, so that avatars can be compared.", "片側の体積です。1 mL は 1 立方センチメートル。比べやすいように、身長 1.70 m の体での数字です。" } },
            { "size_scaled", new[] { "The number is for a body 1.70 m tall, so that avatars can be compared. On this avatar it means about {0} mL.", "比べやすいように、身長 1.70 m の体での数字です。このアバターでは約 {0} mL になります。" } },

            { "tested", new[] { "Sizes to pick", "選べるサイズ" } },
            { "basis_between", new[] { "This size lies between checked sizes: its settings are scaled up from smaller ones.", "確認したサイズの間にあるサイズです。小さいサイズから計算した設定を使います。" } },
            { "basis_extended", new[] { "This size is extended: its settings are scaled up from smaller ones and compared with a second simulation.", "範囲を広げたサイズです。小さいサイズから計算し、別のシミュレーションと比べた設定を使います。" } },
            { "basis_guess", new[] { "This size is a guess: its settings are scaled up from much smaller ones, and nothing checks them.", "推測のサイズです。ずっと小さいサイズから計算した設定で、確認はできていません。" } },
            { "size_exact", new[] { "This size is fitted to the simulation.", "シミュレーションに合わせたサイズです。" } },
            { "like", new[] { "{0} This compares volume only. It is not a bra size.", "{0} 体積だけの比較で、ブラのサイズではありません。" } },
            { "like_150", new[] { "About a tennis ball or less.", "テニスボールくらいか、それ以下です。" } }, { "like_250", new[] { "About a large apple.", "大きめのりんごくらいです。" } }, { "like_370", new[] { "About a drinks can.", "缶ジュースくらいです。" } }, { "like_470", new[] { "A little less than a half-litre bottle of water.", "ふつうのペットボトルより少し小さいくらいです。" } },
            { "like_600", new[] { "About a half-litre bottle of water.", "ふつうのペットボトルくらいです。" } }, { "like_700", new[] { "Between a half-litre bottle of water and a wine bottle.", "ふつうのペットボトルとワインボトルの間くらいです。" } }, { "like_800", new[] { "About a wine bottle.", "ワインボトルくらいです。" } }, { "like_1100", new[] { "About a one-litre carton.", "大きい牛乳パックくらいです。" } }, { "like_more", new[] { "More than a one-litre carton.", "大きい牛乳パックより大きいです。" } },
            { "measure", new[] { "Measure my avatar", "アバターを測る" } }, { "measure_tip", new[] { "Works out the size from the shape of your avatar as it looks now, with its current body sliders. Press it again after you change a slider.", "今のアバターの形 (体のスライダーも含む) からサイズを計算します。スライダーを変えたら、もう一度押してください。" } },

            { "ghost_show", new[] { "Show the outline on my avatar", "アバターの上に線を表示" } }, { "ghost_hide", new[] { "Hide the outline", "線を消す" } }, { "ghost_front", new[] { "From the front", "正面から" } }, { "ghost_side", new[] { "From the side", "横から" } },
            { "ghost_tip", new[] { "The outline is in the Scene view. Look from the side first: it fits when you see about as much of the strong lines (outside the avatar) as of the faint ones (inside). Your eye decides.", "線は Scene の画面に出ます。まず横から見てください。濃い線 (アバターの外) と薄い線 (中) が同じくらい見えれば合っています。見た目を優先してください。" } },
            { "ghost_place", new[] { "Is the outline in the wrong place?", "線の位置がずれていますか?" } }, { "ghost_up", new[] { "Move up (cm)", "上へ (cm)" } }, { "ghost_forward", new[] { "Move forward (cm)", "前へ (cm)" } },
            { "size_wrong", new[] { "You do not need an exact number. Go on, look at the preview in step 4, then come back and try another size.", "ぴったりの数字でなくて大丈夫です。先に進んでステップ 4 のプレビューを見てから、戻って別のサイズを試してください。" } },

            { "feel_what", new[] { "This step sets how it moves. Choose what is worn. If you are not sure about the rest, leave it.", "動き方を決めます。まず、着ているものを選んでください。ほかはそのままで大丈夫です。" } },
            { "support", new[] { "What is worn", "着ているもの" } },
            { "support_none", new[] { "No bra, or only a loose top", "ブラなし、またはゆったりしたトップスだけ" } }, { "support_bikini", new[] { "Bikini, or a fitted stretch top", "ビキニ、またはぴったりしたストレッチのトップス" } }, { "support_bra", new[] { "Bra", "ブラ" } }, { "support_sports", new[] { "Sports bra", "スポーツブラ" } }, { "support_max", new[] { "Max support (estimate): very tight compression", "最大サポート (推定): とてもきつい着圧" } },
            { "clothes", new[] { "Clothes that change the support", "サポートを変える服" } }, { "clothes_tip", new[] { "While one of these is switched on, its support counts instead of the choice above, also if it is softer. If several are on, the firmest one wins.", "ここに入れた服を表示している間は、上の選択より弱くても、その服のサポートになります (複数のときは一番しっかりしたもの)。" } },
            { "clothes_item", new[] { "Piece of clothing", "服" } }, { "clothes_item_tip", new[] { "The object that your menu switches on and off. Drag it here from the Hierarchy window. Clothes that are only made invisible, without switching the object off, are not noticed.", "メニューでオン・オフするオブジェクトです。Hierarchy ウィンドウからドラッグしてください。オブジェクトをオフにせず、見えなくするだけの服には反応しません。" } }, { "clothes_support", new[] { "Its support", "この服のサポート" } },
            { "clothes_add", new[] { "Add clothing", "服を追加" } }, { "clothes_remove", new[] { "Take off the list", "リストから外す" } }, { "clothes_look", new[] { "Look for clothes on the chest", "胸の服を探す" } }, { "clothes_look_tip", new[] { "Adds clothes that seem to hold the chest. That is a guess from their names, so please check each one.", "胸を支えていそうな服を追加します。名前からの推測なので、確認してください。" } },
            { "clothes_loose", new[] { "Also on the chest, but not added: {0}. A jacket or another loose layer needs no entry. Add a piece by hand only if it is worn without a bra or if it holds the chest.", "胸をおおっていますが、追加していない服: {0}。ジャケットなどのゆったりした服は入れなくて大丈夫です。ブラなしで着る服か、胸を支える服だけ、手で追加してください。" } }, { "clothes_none", new[] { "No other clothes were found on the chest. You can still add them by hand.", "胸をおおう服は、ほかに見つかりませんでした。手で追加できます。" } },
            { "strength", new[] { "Strength (%)", "強さ (%)" } }, { "strength_tip", new[] { "100% is what the simulation says. 0% does not move.", "100% がシミュレーションの動きです。0% では動きません。" } },
            { "softness", new[] { "Softness", "柔らかさ" } }, { "softness_tip", new[] { "1 is normal, 2 is twice as soft.", "1 がふつう、2 は 2 倍の柔らかさです。" } },
            { "dial", new[] { "A dial in my in-game menu", "ゲーム内メニューにダイヤルを付ける" } }, { "dial_tip", new[] { "Lets you turn the motion up and down while you play. Uses 8 of the 256 bits that VRChat gives an avatar for its menu.", "ゲーム中に動きの強さを変えられます。メニュー用の 256 ビットのうち 8 ビットを使います。" } },
            { "dial2", new[] { "A second dial for softness", "柔らかさのダイヤルも付ける" } }, { "dial2_tip", new[] { "Uses 8 more bits.", "さらに 8 ビット使います。" } },
            { "touch", new[] { "React to hands", "手に反応する" } }, { "touch_tip", new[] { "It gives way when a hand bumps into it. Who may do that stays as it was on your avatar.", "手が当たると動きます。誰に反応するかは、アバターの今の設定のままです。" } },
            { "more", new[] { "More options", "その他の設定" } }, { "fine", new[] { "Fine tuning", "細かい調整" } }, { "arms", new[] { "Follow arm swing", "腕の動きに合わせる" } }, { "arms_tip", new[] { "Adds the small pull of swinging arms. Costs 3 to 5 more constraints.", "腕を振ったときの小さな引っぱりを加えます。コンストレイントが 3～5 個増えます。" } },
            { "arms_old", new[] { "Left out here: it needs VRChat SDK 3.10.6 or newer. The chest then moves as in 0.2.0-beta.1. Everything else works.", "ここでは省かれます。VRChat SDK 3.10.6 以降が必要です。胸の動きは0.2.0-beta.1と同じになります。ほかの機能は動きます。" } },
            { "side", new[] { "Side to side (%)", "左右の動き (%)" } }, { "forward", new[] { "Forward and back (%)", "前後の動き (%)" } }, { "scale_tip", new[] { "100% is what the simulation says.", "100% がシミュレーションの動きです。" } },
            { "paste", new[] { "Paste recipe", "レシピを貼り付け" } }, { "paste_tip", new[] { "A recipe is the text you copy on the " + ToolInfo.Name + " web page. It fills in the feel, and the size if you have not set one.", "レシピは、" + ToolInfo.Name + " のウェブページ (英語) でコピーした文章です。動きの設定が入ります。サイズは、まだ決めていないときだけ入ります。" } },
            { "pasted", new[] { "Recipe pasted. It changed:", "レシピを貼り付けました。変わったところ:" } }, { "pasted_line", new[] { "{0}: {1} > {2}", "{0}: {1} > {2}" } }, { "pasted_same", new[] { "Recipe pasted. Nothing changed, you had the same values.", "レシピを貼り付けました。今の設定と同じなので、何も変わりません。" } },
            { "pasted_size", new[] { "Your size stays {0} mL. The recipe was made with {1} mL.", "サイズは {0} mL のままです。レシピのサイズは {1} mL です。" } }, { "pasted_take", new[] { "Use {0} mL from the recipe", "レシピの {0} mL を使う" } }, { "damping", new[] { "Damping", "減衰" } },
            { "feel_wrong", new[] { "Too much movement: lower the strength, or choose more support. Too stiff: raise the softness. You can change all of this again later.", "動きすぎるときは、強さを下げるか、サポートの強いものを選びます。硬すぎるときは、柔らかさを上げます。あとからいつでも変えられます。" } },


 { "in_scene_text", new[] { "The button adds one component to your avatar. Nothing else is changed.", "ボタンを押すと、アバターにコンポーネントを 1 つ付けます。ほかは何も変わりません。" } },
            { "on_upload", new[] { "On the copy that VRChat uploads", "アップロードされるコピー" } },
            { "adds", new[] { "The motion is added: {0} constraints and {1} PhysBones.", "動きの部品が入ります: コンストレイント {0} 個、PhysBone {1} 個" } }, { "constraint_tip", new[] { "A constraint is a part that makes one object follow another.", "コンストレイントは、あるものを別のものに合わせて動かす部品です。" } },
            { "more_page", new[] { "The first page of your in-game menu is full. \"{0}\" moves to a new page called \"More\", together with \"{1}\".", "ゲーム内メニューの 1 ページ目がいっぱいです。「{0}」は、「{1}」と一緒に「More」という新しいページに移ります。" } },
            { "removes", new[] { "{0} old PhysBones are replaced.", "今までの PhysBone {0} 個が置き換わります。" } }, { "adds_dial", new[] { "\"{0}\" appears in your in-game menu.", "ゲーム内メニューに「{0}」が増えます。" } },
            { "ready_worn", new[] { "While {0} is on: {1}", "{0} を着ている間: {1}" } }, { "adds_contacts", new[] { "{0} contacts tell the avatar which clothes are on. A contact is a part that notices another part.", "コンタクト {0} 個が、どの服を着ているかを伝えます。コンタクトは、ほかの部品を感じ取る部品です。" } },
            { "cost", new[] { "Cost", "コスト" } }, { "before", new[] { "now", "今" } }, { "after", new[] { "after", "あと" } },
            { "c_constraints", new[] { "Constraints", "コンストレイント" } }, { "c_physbones", new[] { "PhysBones", "PhysBone" } }, { "c_contacts", new[] { "Contacts", "コンタクト" } }, { "c_bits", new[] { "Menu bits (of {0})", "メニューのビット ({0} まで)" } }, { "c_pc", new[] { "Rank on PC", "PC のランク" } }, { "c_android", new[] { "Rank on Quest", "Quest のランク" } },
            { "rank_tip", new[] { "VRChat's performance rank for the avatar as it is in your scene. Other tools you use can still change it during the upload.", "シーンにある今のアバターでの VRChat のパフォーマンスランクです。ほかのツールがアップロード時に変えることもあります。" } },
            { "uses", new[] { "Settings", "設定" } }, { "uses_text", new[] { "{0} mL per side, strength {1}%, softness {2}", "片側 {0} mL、強さ {1}%、柔らかさ {2}" } },
            { "rank_same", new[] { "Your avatar's rank stays {0} on PC and {1} on Quest.", "アバターのランクは、PC は {0}、Quest は {1} のままです。" } },
            { "rank_stays", new[] { "On {0} your avatar's rank stays {1}.", "{0} でのランクは {1} のままです。" } },
            { "rank_down", new[] { "On {0} your avatar's rank drops from {1} to {2}, because of {3}.", "{0} でのランクが {1} から {2} に下がります。原因: {3}" } },
            { "rank_up", new[] { "On {0} your avatar's rank gets better: from {1} to {2}.", "{0} でのランクが {1} から {2} に上がります。" } },
            { "rank_unknown", new[] { "VRChat's rank could not be worked out here. The VRChat SDK shows it before you upload.", "ここではランクを計算できませんでした。アップロード前に VRChat SDK で確認できます。" } },
            { "part_physbones", new[] { "the number of PhysBones", "PhysBone の数" } },
            { "part_constraints", new[] { "the added constraints", "追加されるコンストレイント" } },
            { "part_contacts", new[] { "the added contacts", "追加されるコンタクト" } },
            { "part_other", new[] { "the parts that are added", "追加される部品" } },
            { "apply", new[] { "Put it on my avatar", "アバターに付ける" } },
            { "ready_after", new[] { "After this you can preview it, test the upload, or take it off.", "このあと、プレビュー、アップロードのテスト、取り外しができます。" } }, { "update", new[] { "Update my avatar", "アバターを更新する" } },
            { "not_yet", new[] { "Not on your avatar yet: press Update my avatar.", "まだアバターに反映されていません。「アバターを更新する」を押してください。" } }, { "not_yet_then", new[] { "Until then the preview, the test and an upload use the old values.", "それまでは、プレビュー、テスト、アップロードに前の設定が使われます。" } },
            { "done", new[] { "It is on your avatar. Press Ctrl+S to save the scene, then upload as usual with the VRChat SDK.", "アバターに付きました。Ctrl+S でシーンを保存してから、いつもどおり VRChat SDK でアップロードしてください。" } },
            { "preview", new[] { "Preview", "プレビュー" } }, { "preview_tip", new[] { "Starts Unity's Play mode and shows the chest in the Scene view. This window can then move the avatar for you. Nothing from it is kept.", "Unity の再生モードを始めて、Scene の画面に胸を表示します。このウィンドウからアバターを動かせます。変更は残りません。" } },
            { "test", new[] { "Test the upload", "アップロードを試す" } }, { "test_tip", new[] { "Builds a copy, checks it and throws it away. Nothing is uploaded.", "コピーを作って確認し、すぐに消します。アップロードはしません。" } }, { "test_later", new[] { "It cannot see what other tools do to the avatar after " + ToolInfo.Name + ". The real upload checks that at the end.", "ほかのツールがそのあとにすることは、ここでは確認できません。実際のアップロードの最後に確認します。" } }, { "mobile_yes", new[] { "I understand that all of these are lost on Android and iOS", "Android と iOS では全部外れることを理解しました" } }, { "test_ok", new[] { "The test went well. This avatar is ready to upload.", "問題ありません。アップロードできます。" } },
            { "remove", new[] { "Take it off", "外す" } }, { "remove_tip", new[] { "Removes the component. Your avatar is then as it was before.", "コンポーネントを外します。アバターは元のままです。" } }, { "removed", new[] { "It was taken off. Your avatar is as it was before.", "外しました。アバターは元のままです。" } },
            { "go_step", new[] { "Go to step {0}", "ステップ {0} へ" } },

            { "ready_wrong", new[] { "If the motion is not what you want, go back a step, change it, and press the button again. If something breaks, press \"Take it off\".", "動きが違うと感じたら、前のステップで変えて、もう一度ボタンを押してください。おかしくなったら「外す」を押してください。" } },

            { "report", new[] { "Copy problem report", "問題レポートをコピー" } },
            { "report_note", new[] { "Nothing is sent. You paste it yourself.", "どこにも送信されません。自分で貼り付けます。" } },
            { "report_done", new[] { "Copied. Nothing was sent. You paste it yourself.", "コピーしました。送信はしていません。自分で貼り付けます。" } },
            { "report_copied", new[] { "Copied", "コピーしました" } },
            { "report_tip", new[] { "A short text with versions, settings and problem codes, for asking for help. It has no names, file paths or IDs in it.", "質問や報告に使う短い文章です。バージョン、設定、エラーの種類が入ります。名前、ファイルの場所、ID は入りません。" } },
            { "stopped", new[] { ToolInfo.Name + " stopped the build", ToolInfo.Name + " がビルドを止めました" } },
            { "stopped_what", new[] { "Nothing was uploaded. The avatar in your scene is as it was.", "アップロードはされていません。シーンのアバターも変わっていません。" } },
            { "stopped_fix", new[] { "What to do", "どうすればいいか" } },
            { "stopped_open", new[] { "Open the setup window", "設定ウィンドウを開く" } }, { "close", new[] { "Close", "閉じる" } },

            // what to do about a problem, in the words of the window. Codes that are not here use the sentence from ApiProblems.cs.
            { "fix_adult_not_confirmed", new[] { "If the character is an adult, tick the box in step 1. If not, this tool must not be used.", "成人のキャラクターなら、ステップ 1 のチェックを入れてください。そうでない場合、このツールは使えません。" } },
            { "fix_bones_not_found", new[] { "Drag the left and the right bone from the Hierarchy window into the two fields in step 1. If a button here suggests the right pair, press it. If the avatar is posed, put it back in its normal pose first. If the avatar has no such bones, see \"Skin weights\" below.", "Hierarchy ウィンドウから、左と右のボーンをステップ 1 の 2 つの欄にドラッグしてください。候補のボタンが正しければ、それを押してください。胸のボーンがないアバターの場合は、下の「スキンウェイト」をご覧ください。" } },
            { "fix_bones_ambiguous", new[] { "Drag the right one for each side into the two fields in step 1. The main bone is usually the one with the simplest name.", "左右それぞれ、正しいボーンをステップ 1 の欄にドラッグしてください。" } },
            { "fix_bones_uneven", new[] { "Drag the main bone of each side into the two fields in step 1.", "左右それぞれのメインのボーンを、ステップ 1 の欄にドラッグしてください。" } },
            { "fix_bone_not_on_chest", new[] { "Drag the left and the right breast bone into the two fields in step 1. They sit below the neck, in front of the chest bone. If the avatar has no such bones, this tool cannot move its chest.", "左と右の胸のボーンを、ステップ 1 の 2 つの欄にドラッグしてください。首より下で、胸 (Chest) のボーンより前にあります。胸のボーンがないアバターは動かせません。" } },
            { "fix_bones_without_skin", new[] { "Drag other breast bones into the two fields in step 1, or turn on the avatar's body in the scene.", "ステップ 1 の 2 つの欄に別の胸のボーンをドラッグするか、シーンでアバターの体を表示してください。" } },
            { "fix_same_bone", new[] { "Choose a different bone for one of the two sides in step 1.", "ステップ 1 で、片方に別のボーンを選んでください。" } },
            { "fix_height_unknown", new[] { "Type the body height in step 2, or set the view position in the VRC Avatar Descriptor.", "ステップ 2 で身長を入力するか、VRC Avatar Descriptor の View Position を設定してください。" } },
            { "fix_height_wrong", new[] { "Type the right body height below, in step 2.", "ステップ 2 で、正しい身長を入力してください。" } },
            { "fix_height_doubtful", new[] { "Check the body height below, in step 2.", "ステップ 2 で、身長を確認してください。" } },
            { "fix_chest_unlike_test_body", new[] { "Trust the outline more than the number.", "数字より、線の見た目を信じてください。" } },
            { "fix_several_components", new[] { "Press \"Take it off\" in step 4. That removes all of them. Then put it on again.", "ステップ 4 の「外す」を押すと、全部外れます。そのあと、もう一度付けてください。" } },
            { "fix_component_not_on_root", new[] { "Press \"Take it off\" in step 4, then put it on again.", "ステップ 4 の「外す」を押してから、もう一度付けてください。" } },
            { "fix_recipe_missing", new[] { "Press \"Copy recipe\" on the web page first, then press \"Paste recipe\" here.", "先にウェブページで「Copy recipe」を押してから、ここで「レシピを貼り付け」を押してください。" } },
            { "fix_value_out_of_range", new[] { "The recipe has a number that makes no sense. Copy it again from the web page.", "レシピの数字が正しくありません。ウェブページからもう一度コピーしてください。" } },
            { "fix_arm_levers_need_humanoid", new[] { "Nothing to do, everything else works. For arm swing, set the model's rig to Humanoid.", "そのままで大丈夫です。ほかの機能は動きます。腕の動きも使うには、Rig を Humanoid にしてください。" } },
            { "fix_parameters_full", new[] { "Turn off the in-game dial in step 3, or remove something from your avatar's menu.", "ステップ 3 でゲーム内ダイヤルをオフにするか、アバターのメニューを減らしてください。" } },

            { "fix_garment_not_found", new[] { "Pick it again in step 3 under \"More options\", or take it off the list.", "ステップ 3 の「その他の設定」で選び直すか、リストから外してください。" } }, { "fix_garment_ambiguous", new[] { "Pick it again in step 3 under \"More options\".", "ステップ 3 の「その他の設定」で選び直してください。" } },
            { "fix_garment_no_effect", new[] { "Nothing to do. \"What is worn\" in step 3 means what is left when all of these clothes are off.", "そのままで大丈夫です。ステップ 3 の「着ているもの」は、この服を全部脱いだときの状態です。" } },

            { "play_title", new[] { "Preview is running", "プレビュー中" } }, { "play_text", new[] { "Press a button and watch the avatar in the Scene view.", "ボタンを押して、Scene の画面でアバターを見てください。" } },
            { "play_look", new[] { "Look at the chest", "胸を見る" } },
            { "hidden_off", new[] { "Your avatar is switched off, so the preview has nothing to show. Select it, tick the box next to its name at the top of the Inspector, then press Preview.", "アバターがオフになっているため、プレビューに何も映りません。アバターを選び、Inspector の一番上にある名前の横のチェックを入れてから、「プレビュー」を押してください。" } },
            { "hidden_eye", new[] { "Your avatar is hidden in the Scene view, so the preview has nothing to show. Click the crossed-out eye next to its name in the Hierarchy window, then press Preview.", "アバターが Scene の画面で非表示になっているため、プレビューに何も映りません。Hierarchy ウィンドウで、名前の横にある斜線の入った目のマークを押してから、「プレビュー」を押してください。" } },
            { "hidden_empty", new[] { "No mesh of your avatar is switched on, so the preview has nothing to show. Switch on its body, then press Preview.", "アバターのメッシュがすべてオフになっているため、プレビューに何も映りません。体のメッシュをオンにしてから、「プレビュー」を押してください。" } },
            { "play_no_rig", new[] { "The avatar in this preview has no " + ToolInfo.Name + " yet. Stop, then press the button in step 4 first.", "このアバターにはまだ " + ToolInfo.Name + " が付いていません。止めてから、先にステップ 4 のボタンを押してください。" } },
            { "hop", new[] { "Bounce", "上下" } }, { "sway", new[] { "Side to side", "左右" } }, { "turn", new[] { "Turn", "回転" } }, { "still", new[] { "Stand still", "止まる" } }, { "stop", new[] { "Stop the preview", "プレビューを終える" } },
        };
    }
}
