using System.Collections.Generic;

namespace NexRush.PlotPhysics
{
    /// <summary>Every sentence about clothes on the chest and on the Butt, English with Japanese next to it.</summary>
    internal static class ClothText
    {
        public static string Get(string key, params object[] args) { return In(WeightText.Japanese, key, args); }
        public static string In(bool japanese, string key, params object[] args) { var t = All[key][japanese ? 1 : 0]; return args.Length == 0 ? t : string.Format(t, args); }

        internal static readonly Dictionary<string, string[]> All = new Dictionary<string, string[]>
        {
            { "name", new[] { "Fix outfit weight painting", "衣装のウェイトを修正" } },
            { "line", new[] { "Can reduce skin poking through when the chest or Butt bounces. Chest and Butt only.", "胸やお尻が揺れたときの貫通を減らせることがあります。対象は胸とお尻だけです。" } },
            { "what", new[] { "Outfits made for your body usually look right. Try this only if you see skin come through.", "自分の素体に合わせて作られた衣装は、たいていそのままで大丈夫です。貫通が見えるときだけ試してください。" } },
            { "safe", new[] { "Changes only the uploaded copy. Your outfit files stay as they are.", "変わるのはアップロード用のコピーだけで、衣装のファイルはそのままです。" } },
            { "needs_main", new[] { "Put this next to the {0} component.", "{0} コンポーネントと同じオブジェクトに付けてください。" } },
            { "title", new[] { "Clothes on the chest", "胸の衣装" } },
            { "none", new[] { "No clothes lie on the chest of this avatar.", "このアバターの胸に衣装はありません。" } },
            { "leave", new[] { "Leave as it is", "そのまま" } }, { "follow", new[] { "Copy from body", "素体からコピー" } }, { "stiff", new[] { "Keep stiff", "固いまま" } },
            { "leave_tip", new[] { "As the outfit's maker set it up.", "衣装の作者の設定のまま動きます。" } }, { "follow_tip", new[] { "The garment moves like the skin right below it.", "すぐ下の肌と同じように動きます。" } }, { "stiff_tip", new[] { "For armour and other hard parts: moves with the chest in one piece, without bending.", "鎧などの硬いパーツ用です。曲がらず、一体として胸と一緒に動きます。" } },
            { "look", new[] { "Show in the Scene view", "Scene ビューに表示" } }, { "hide", new[] { "Stop showing", "表示をやめる" } }, { "front", new[] { "View from the front", "正面から見る" } },
            { "before", new[] { "Before", "変更前" } }, { "after", new[] { "After: {0}", "変更後: {0}" } },
            { "moment", new[] { "Movement", "動き" } }, { "moment_tip", new[] { "Far left: standing still. The rest are the biggest movements for this size and support.", "左端は静止した状態です。そのほかは、このサイズとサポートでの大きな動きです。" } },
            { "red", new[] { "Red is skin that would show through the garment. Only skin that is switched on counts.", "赤は衣装を貫通して見える肌です。表示されている肌だけを数えます。" } },
            { "layers", new[] { "Dark blue is other clothing that is switched on. Orange is an inner layer that comes through an outer one.", "濃い青は、表示中のほかの衣装です。オレンジは、外側の衣装を貫通した内側の衣装です。" } },
            { "two", new[] { "Wearing two layers on the chest? Choose \"Copy from body\" for both. With only one, the layer underneath can show through in a big bounce.\nCheck both in the preview; layers that already cross will still cross.", "胸に衣装を重ねていますか？両方を「素体からコピー」にしてください。片方だけだと、大きく揺れたときに下の衣装が貫通することがあります。\nプレビューで両方を確認してください。もともと重なって交差している部分は、そのままです。" } },
            { "also", new[] { "Also set to \"Copy from body\": {0}. You can set it back.", "こちらも「素体からコピー」にしました: {0}。元に戻すこともできます。" } },
            { "ask", new[] { "{0} also lies on the chest. Should it copy from the body too, or stay stiff?", "{0} も胸の上にあります。素体からコピーしますか、固いままにしますか？" } },
            { "worse", new[] { "\"{0}\" shows more skin than before on this garment. Not recommended here.", "この衣装では「{0}」にすると、変更前より貫通が増えます。おすすめしません。" } },
            { "worse_inner", new[] { "\"{0}\" lets more of the layer underneath come through than before. Not recommended here.", "「{0}」にすると、下の衣装が変更前より多く貫通します。おすすめしません。" } },
            { "inner", new[] { "Inner layer through", "内側の衣装の貫通" } },
            { "numbers", new[] { "Most in the whole movement", "動き全体での最大値" } }, { "shows", new[] { "Skin showing", "見えている肌" } },
            { "settings", new[] { "Movement: {0} mL, {1}", "動き: {0} mL、{1}" } }, { "softness", new[] { "The preview does not include your softness setting: a softer chest moves more than shown.", "このプレビューには「やわらかさ」の設定は含まれません。やわらかい胸は表示より大きく動きます。" } },
            { "off", new[] { "\"{0}\" is switched off in the scene. Switch it on together with what is worn with it, so that the right skin is counted.", "「{0}」はシーンでオフになっています。正しく数えるため、一緒に着るものと合わせてオンにしてください。" } },
            { "cut", new[] { "The body is already cut away here, nothing to fix.", "ここは素体がすでに削除されているので、直す必要はありません。" } },
            { "inside", new[] { "This garment sits inside the body. Fit it in Blender first.", "この衣装は素体の中に入り込んでいます。先に Blender で合わせてください。" } },
            { "bare", new[] { "No skin is switched on under this garment, so none can show.", "この衣装の下に表示中の肌がないため、貫通することはありません。" } },
            { "shut", new[] { "This mesh cannot be read. Turn on Read/Write in the import settings of its model.", "このメッシュは読み取れません。モデルのインポート設定で Read/Write を有効にしてください。" } },
            { "skin", new[] { "This is part of the body, not a garment.", "これは衣装ではなく、素体の一部です。" } },
            { "same", new[] { "It already moves like this. Nothing changes.", "すでにこの動き方をしています。変更はありません。" } },
            { "shared", new[] { "{0} Smooth body weight painting has \"Clothes too\" on, so clothes on \"Leave as it is\" still change there. The ones you choose here are changed only here.", "「素体のウェイトを滑らかにする」（{0} Smooth body weight painting）の「服にも適用」がオンなので、「そのまま」の衣装もそちらで変わります。ここで選んだ衣装は、ここでだけ変わります。" } },
            { "bones_later", new[] { "The chest bones of this avatar are only added during the upload, so there is no preview.", "このアバターの胸のボーンはアップロード時に追加されるため、プレビューはありません。" } },
            { "look_again", new[] { "Look again", "もう一度確認" } },
            { "look_skin", new[] { "Look for skin", "貫通を確認する" } },
            { "look_hint", new[] { "Tries every piece in motion. This can take a few minutes, and you can cancel.", "すべての衣装を動かして確認します。数分かかることがあり、中止できます。" } },
            { "looking", new[] { "Looking for skin", "貫通を確認中" } },
            { "found", new[] { "Skin shows on {0} of {1} pieces when you move.", "動くと貫通する衣装: {1}点中{0}点" } },
            { "found_none", new[] { "No problems found in the pieces checked.", "確認した衣装に問題は見つかりませんでした。" } },
            { "unchecked", new[] { "{0} piece(s) could not be checked.", "{0}点は確認できませんでした。" } },
            { "row_skipped", new[] { "not checked", "未確認" } }, { "row_failed", new[] { "check failed", "確認失敗" } }, { "row_clear", new[] { "no problem", "問題なし" } },
            { "fix", new[] { "Fix these {0}", "この{0}点を直す" } }, { "fix_one", new[] { "Fix this one", "この1点を直す" } },
            { "more", new[] { "{0} more show skin, but this does not help them: {1}", "ほかに{0}点で貫通していますが、この方法では直りません: {1}" } },
            { "swing", new[] { "{0} loose pieces also show skin. Copying would stop them from swinging: {1}", "ゆったりした衣装{0}点でも貫通しています。コピーすると揺れなくなります: {1}" } },
            { "on_own", new[] { "{0} on its own", "{0}（単体）" } },
            { "unhelped", new[] { "This does not help these {0}: {1}", "この{0}点は、この方法では直りません: {1}" } },
            { "other", new[] { "Other pieces ({0})", "その他の衣装（{0}点）" } }, { "all", new[] { "All pieces ({0})", "すべての衣装（{0}点）" } },
            { "on_chest", new[] { "{0} (chest)", "{0}（胸）" } }, { "on_butt", new[] { "{0} (Butt)", "{0}（お尻）" } },
            { "still", new[] { "Standing still", "静止" } }, { "hop", new[] { "Hop", "ジャンプ" } }, { "sway", new[] { "Sway", "左右の揺れ" } }, { "circle", new[] { "Hip circle", "腰回し" } },
            { "up", new[] { "Bounce up", "上への揺れ" } }, { "down", new[] { "Bounce down", "下への揺れ" } }, { "fwd", new[] { "Forward", "前への揺れ" } }, { "bwd", new[] { "Back", "後ろへの揺れ" } },
            { "to_left", new[] { "To the left", "左への揺れ" } }, { "to_right", new[] { "To the right", "右への揺れ" } }, { "apart", new[] { "Apart", "外への揺れ" } }, { "together", new[] { "Together", "内への揺れ" } },
            { "no_body", new[] { "No mesh reaches the hands or feet, so nothing is changed. Open the \"Fix outfit weight painting\" component and choose the body.", "手や足まで届くメッシュがないため、何も変更しません。「衣装のウェイトを修正」のコンポーネントを開いて、素体を選んでください。" } },
            { "which_torso", new[] { "No mesh reaches the hands or feet. Which one is the body?", "手や足まで届くメッシュがありません。どれが素体ですか？" } },
            { "two_bodies", new[] { "\"{0}\" and \"{1}\" could both be the body, so nothing is changed. Open the \"Fix outfit weight painting\" component and choose the body.", "「{0}」と「{1}」のどちらも素体の可能性があるため、何も変更しません。「衣装のウェイトを修正」のコンポーネントを開いて、素体を選んでください。" } },
            { "which_body", new[] { "\"{0}\" and \"{1}\" could both be the body. Which one is it?", "「{0}」と「{1}」のどちらも素体の可能性があります。どちらが素体ですか？" } },
            { "keys", new[] { "Copying would distort this garment's shape keys, because its bones are scaled or turned by hand. It is left as it is.", "手で拡大や回転をしたボーンがあるため、コピーすると衣装のシェイプキーが崩れます。この衣装はそのままにします。" } },
            { "unsound", new[] { "Some points of this garment would break with the new weights, so it is left as it is.", "新しいウェイトにすると崩れる頂点があるため、この衣装はそのままにします。" } },
            { "failed", new[] { "check failed", "確認失敗" } },
            { "title_butt", new[] { "Clothes on the Butt", "お尻の衣装" } },
            { "none_butt", new[] { "No clothes lie on the Butt of this avatar.", "このアバターのお尻に衣装はありません。" } },
            { "what_butt", new[] { "For tight clothes. Loose clothes and clothes with bones of their own are hardly helped.", "素体に密着する衣装向けです。ゆったりした衣装や、衣装自身のボーンで動く衣装にはあまり効果がありません。" } },
            { "hardly", new[] { "This garment is loose or moves on bones of its own, so this will hardly help.", "この衣装はゆったりしているか衣装自身のボーンで動くため、あまり効果はありません。" } },
            { "leave_butt_tip", new[] { "As the outfit's maker set it up.", "衣装の作者の設定のまま動きます。" } },
            { "stiff_butt_tip", new[] { "For armour and other hard parts: moves with the Butt in one piece, without bending.", "鎧などの硬いパーツ用です。曲がらず、一体としてお尻と一緒に動きます。" } },
            { "two_butt", new[] { "Wearing two layers on the Butt? Choose \"Copy from body\" for both. With only one, the layer underneath can show through in a big bounce.\nCheck both in the preview; layers that already cross will still cross.", "お尻に衣装を重ねていますか？両方を「素体からコピー」にしてください。片方だけだと、大きく揺れたときに下の衣装が貫通することがあります。\nプレビューで両方を確認してください。もともと重なって交差している部分は、そのままです。" } },
            { "ask_butt", new[] { "{0} also lies on the Butt. Should it copy from the body too, or stay stiff?", "{0} もお尻の上にあります。素体からコピーしますか、固いままにしますか？" } },
            { "back", new[] { "View from behind", "後ろから見る" } },
            { "settings_butt", new[] { "Movement: {0}, depth {1} mm", "動き: {0}、奥行き {1} mm" } },
            { "gone", new[] { "{0} garment(s) you chose are no longer on this avatar.", "選んだ衣装のうち{0}点は、このアバターにもうありません。" } }
        };
    }
}
