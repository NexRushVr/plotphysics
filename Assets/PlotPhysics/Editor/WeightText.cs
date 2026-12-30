using System.Collections.Generic;

namespace NexRush.PlotPhysics
{
    /// <summary>Every sentence of the weight tools in Unity, English with Japanese next to it.</summary>
    internal static class WeightText
    {
        internal static bool? test;                                                     // for the tests only: the real setting is shared by every editor on the PC
        public static bool Japanese { get { return test ?? SetupText.Japanese; } }
        public static string Get(string key, params object[] args) { return In(Japanese, key, args); }
        public static string In(bool japanese, string key, params object[] args) { var t = All[key][japanese ? 1 : 0]; return args.Length == 0 ? t : string.Format(t, args); }

        internal static readonly Dictionary<string, string[]> All = new Dictionary<string, string[]>
        {
            { "what", new[] { "Smoother skin weights for the chest, made on the uploaded copy only. Your meshes stay as they are.", "胸のスキンウェイトをなめらかにします。変わるのはアップロード用のコピーだけで、元のメッシュはそのままです。" } },
            { "needs_main", new[] { "Put this next to the {0} component.", "{0} コンポーネントと同じオブジェクトに付けてください。" } },
            { "leave", new[] { "Your weights are fine. Leave them as they are.", "今のウェイトで問題ありません。そのままにしてください。" } },
            { "leave_why", new[] { "New weights would not look better here, and at big movements they can look slightly worse.", "新しいウェイトにしても見た目は良くなりません。大きな動きでは少し悪くなることもあります。" } },
            { "leave_on", new[] { "New weights are switched on, although yours are fine. Set the slider to 0 to go back.", "今のウェイトで問題ないのに、新しいウェイトがオンになっています。スライダーを 0 にすると元に戻ります。" } },
            { "help", new[] { "New weights should help here. Move the slider to 100, then compare Before and After in the Scene view.", "新しいウェイトで良くなる見込みです。スライダーを 100 にして、Scene ビューで「前」と「後」を見比べてください。" } },
            { "sports", new[] { "In a sports bra the difference is small.", "スポーツブラでは違いはわずかです。" } },
            { "makes", new[] { "No skin follows the chest bones yet. Move the slider to 100 to make weights.", "胸のボーンに追従する肌がまだありません。スライダーを 100 にするとウェイトを作ります。" } },
            { "adds", new[] { "This avatar has no chest bones. One per side is added on the uploaded copy.", "このアバターには胸のボーンがありません。アップロード用のコピーに左右 1 本ずつ追加します。" } },
            { "anyway", new[] { "Change them anyway", "それでも変更する" } },
            { "amount", new[] { "New weights (%)", "新しいウェイト (%)" } }, { "amount_tip", new[] { "0 = your own weights, 100 = the new ones. Nothing is changed for good: set it to 0 to go back.", "0 = 元のウェイト、100 = 新しいウェイト。いつでも 0 に戻せます。" } },
            { "clothes", new[] { "Clothes too", "服にも適用" } }, { "clothes_tip", new[] { "Carry the same change over to clothes that lie on the chest, so that no skin comes through.", "胸の上の服にも同じ変更を反映し、肌の突き抜けを防ぎます。" } },
            { "keep", new[] { "Clothes to leave alone", "変更しない服" } }, { "keep_tip", new[] { "For example armour that should stay stiff.", "固いままにしたい鎧など。" } },
            { "add", new[] { "Add chest bones", "胸のボーンを追加" } }, { "add_tip", new[] { "Only for avatars that have none.", "ボーンのないアバター専用です。" } },
            { "strokes", new[] { "Brush strokes", "ブラシの記録" } }, { "strokes_tip", new[] { "A small file with your brush strokes. It holds numbers only, no part of the model.", "ブラシの記録だけが入った小さなファイルです。モデルのデータは含みません。" } },
            { "edges", new[] { "Hard edges in the skin: {0}% now, {1}% with these settings (lower is softer).", "肌の境目の硬さ: 今 {0}%、この設定で {1}% (低いほどなめらか)。" } },
            { "follows", new[] { "{0}: follows the skin", "{0}: 肌に追従します" } }, { "stiff", new[] { "{0}: stiff, stays as it is", "{0}: 固いのでそのままです" } }, { "loose", new[] { "{0}: does not follow the skin well, look at it in motion", "{0}: 肌にうまく追従しません。動かして確認してください" } },
            { "shut", new[] { "Cannot be read, so not changed: {0}. Turn on Read/Write in the import settings of the model.", "読み取れないため変更しません: {0}。モデルのインポート設定で Read/Write を有効にしてください。" } },
            { "lost", new[] { "Your brush strokes for \"{0}\" were made for another version of that mesh, so they are not used. Paint them again, or clear them.", "「{0}」のブラシの記録は別の版のメッシュ用なので使いません。塗り直すか、消してください。" } },
            { "show", new[] { "Show in the Scene view", "Scene ビューに表示" } }, { "off", new[] { "Off", "なし" } }, { "before", new[] { "Before", "前" } }, { "after", new[] { "After", "後" } }, { "change", new[] { "Change", "差" } },
            { "colours", new[] { "Blue stays with the ribs, red moves all the way with the chest.", "青 = 肋骨と一緒に止まる、赤 = 胸と一緒に動く。" } }, { "colours_change", new[] { "Red follows more than before, blue follows less.", "赤 = 前より動く、青 = 前より動かない。" } },
            { "paint", new[] { "Paint in the Scene view", "Scene ビューで塗る" } }, { "stop", new[] { "Stop painting", "塗るのをやめる" } }, { "mesh", new[] { "Mesh", "メッシュ" } },
            { "more", new[] { "Add", "増やす" } }, { "less", new[] { "Remove", "減らす" } }, { "smooth", new[] { "Smooth", "なめらかに" } }, { "radius", new[] { "Radius (cm)", "半径 (cm)" } }, { "strength", new[] { "Strength", "強さ" } }, { "mirror", new[] { "Both sides", "左右同時" } }, { "mirror_tip", new[] { "Paint left and right at once.", "左右を同時に塗ります。" } },
            { "how", new[] { "Drag to paint. Shift = remove, Ctrl = smooth, Ctrl+Z = undo.", "ドラッグで塗る。Shift = 減らす、Ctrl = なめらかに、Ctrl+Z = 元に戻す。" } }, { "clear", new[] { "Clear the strokes on this mesh", "このメッシュの記録を消す" } },
            { "e_no_bones", new[] { "No chest bones were found. If the avatar has none, turn on \"Add chest bones\". Otherwise pick them in the {0} component.", "胸のボーンが見つかりません。ない場合は「胸のボーンを追加」をオンに、ある場合は {0} コンポーネントで選んでください。" } },
            { "e_adult", new[] { "First confirm in the {0} component that this character is an adult.", "先に {0} コンポーネントで、キャラクターが成人であることを確認してください。" } },
            { "e_shut", new[] { "The mesh \"{0}\" cannot be read, so the new weights would not reach all of the chest. Turn on Read/Write in the import settings of its model.", "メッシュ「{0}」を読み取れないため、胸全体に適用できません。モデルのインポート設定で Read/Write を有効にしてください。" } },
            { "e_cut", new[] { "Your avatar's body is cut away under the clothes, so its chest weights can't be checked. New weights have no effect here: skin and clothes stay as they are.", "アバターの体が服の下で切り取られているため、胸のウェイトを確認できません。新しいウェイトは効果がなく、肌も服も今のままです。" } },
            { "e_no_shape", new[] { "This body has no breast shape to work with, so no bones are added.", "この体には胸の形がないため、ボーンは追加しません。" } }
        };
    }
}
