using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace NexRush.PlotPhysics
{
    /// <summary>
    /// A small window for the moment when this tool stops an upload. VRChat itself only shows a general error there, and the reason is a line in the Console. It is an ordinary window, never a dialog:
    /// it opens after the build has returned, and Unity goes on working while it is open.
    /// </summary>
    public class SetupStopped : EditorWindow
    {
        [SerializeField] string code = "", detail = "", avatarName = ""; [SerializeField] string[] about = new string[0]; [SerializeField] bool japanese;
        static bool waiting; static string last = ""; static double lastAt = -100;

        /// <summary>No window for scripts, and none in Play mode, where the avatar is only a copy. A test can set this.</summary>
        internal static System.Func<bool> Quiet = () => Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode;

        [InitializeOnLoadMethod] static void Listen() { Builder.Stopped += Say; }

        /// <summary>Called in the middle of the build, so it only remembers the reason. One build can report the same thing more than once; the first report counts.</summary>
        static void Say(GameObject copy, Problem p)
        {
            if (Quiet() || waiting || !copy || EditorSceneManager.IsPreviewScene(copy.scene)) return;               // "Test the upload" builds in a preview scene and shows the reason itself
            string name = copy.name.EndsWith("(Clone)") ? copy.name.Substring(0, copy.name.Length - 7) : copy.name, now = name + "\n" + p.code; double t = EditorApplication.timeSinceStartup; bool again = now == last && t - lastAt < 2; last = now; lastAt = t; if (again) return; waiting = true;
            EditorApplication.CallbackFunction show = null; EditorApplication.update += show = () => { EditorApplication.update -= show; waiting = false; if (Quiet()) return; var w = GetWindow<SetupStopped>(true, ToolInfo.Name, true); w.code = p.code; w.detail = p.detail; w.about = p.about; w.avatarName = name; w.minSize = new Vector2(320, 200); w.CreateGUI(); };
        }

        void OnEnable() { japanese = SetupText.Japanese; }
        public void CreateGUI()
        {
            rootVisualElement.Clear(); if (code == "") return; bool ja = japanese; var root = new ScrollView(ScrollViewMode.Vertical); root.AddToClassList("pp-root"); root.EnableInClassList("pp-ja", ja); var style = SetupWindow.Style(this); if (style) root.styleSheets.Add(style); rootVisualElement.Add(root);
            var page = new VisualElement(); page.AddToClassList("pp-page"); root.Add(page); System.Func<string, string, Label> text = (t, c) => { var l = new Label(t); l.AddToClassList(c); page.Add(l); return l; };
            var p = new Problem(code, about, detail); var avatar = Avatar(); text(SetupText.Get("stopped", ja), "pp-title"); text(SetupText.Get("stopped_what", ja), "pp-small"); text(SetupText.Get("avatar", ja) + ": " + avatarName, "pp-small");
            page.Add(new HelpBox(p.Sentence(ja), HelpBoxMessageType.Error) { name = "reason" }); text(SetupText.Get("stopped_fix", ja), "pp-group"); text(SetupText.Fix(p, ja), "pp-text").name = "fix";
            var row = new VisualElement(); row.AddToClassList("pp-row"); page.Add(row); var open = new Button(() => SetupWindow.Open(Avatar(), SetupWindow.StepOf(code, code.StartsWith("garment") ? 2 : 3))) { text = SetupText.Get("stopped_open", ja), name = "open" }; open.SetEnabled(avatar); row.Add(open); row.Add(new Button(Close) { text = SetupText.Get("close", ja), name = "close" });
            SetupReport.Add(page, ja, () => SetupReport.Text(Avatar()));
        }

        /// <summary>The avatar in the scene that the copy was made from. Null when it is gone or when two have the same name, because a guess could open the wrong one.</summary>
        GameObject Avatar() { var all = SetupWindow.Avatars().Where(d => d.name == avatarName && d.GetComponentInChildren<PlotPhysics>(true)).ToArray(); return all.Length == 1 ? all[0].gameObject : null; }
    }
}
