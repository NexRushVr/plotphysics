using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.LowLevel;

namespace NexRush.PlotPhysics
{
    internal sealed class ClothesCheckWindow : EditorWindow
    {
        [SerializeField] GameObject avatar;
        [SerializeField] bool leftView;
        ClothesReplay.Part[] slots;
        string[] slotNames, hipSlotNames;
        int body, hipBody, piece, clip, frame, liveFrame, warm;
        float previousDelta;
        bool running, armed;
        double deadline;
        string error;
        ClothesReplay replay;
        Vector2 scroll;

        internal static void Open(GameObject avatar)
        {
            var window = GetWindow<ClothesCheckWindow>(true);
            window.titleContent = new GUIContent("Check clothes");
            window.minSize = new Vector2(520, 560);
            window.Clear();
            window.avatar = avatar;
            window.ReadParts();
            window.Show();
        }

        // The setup window also supplies this button in Play mode.
        bool Ready => avatar && EditorApplication.isPlaying && !avatar.GetComponentInChildren<PlotPhysics>(true);

        void ReadParts()
        {
            slots = Ready ? ClothesReplay.Parts(avatar) : Array.Empty<ClothesReplay.Part>();
            slotNames = new[] { "Pictures only" }.Concat(slots.Select(p => p.name)).ToArray();
            hipSlotNames = new[] { "Same as chest" }.Concat(slotNames).ToArray();
            body = hipBody = 0;
        }

        void OnEnable()
        {
            EditorApplication.playModeStateChanged += PlayChanged;
            EditorApplication.update += Watch;
        }

        void OnDisable()
        {
            EditorApplication.playModeStateChanged -= PlayChanged;
            EditorApplication.update -= Watch;
            Clear();
        }

        void PlayChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingPlayMode) Clear();
            if (change == PlayModeStateChange.EnteredPlayMode) ReadParts();
            Repaint();
        }

        void OnGUI()
        {
            EditorGUILayout.LabelField("Check clothes", EditorStyles.boldLabel);
            if (!Ready)
            {
                EditorGUILayout.HelpBox("Use Preview in the setup window and let your outfit tools finish. Open Check clothes again from the Preview page. The check reads the temporary Play mode avatar.", MessageType.Info);
                return;
            }
            if (slots == null) ReadParts();
            using (var view = new EditorGUILayout.ScrollViewScope(scroll))
            {
                scroll = view.scrollPosition;
                EditorGUILayout.LabelField("Current Play mode outfit", EditorStyles.miniLabel);
                using (new EditorGUI.DisabledScope(running))
                {
                    EditorGUI.BeginChangeCheck();
                    leftView = EditorGUILayout.Popup("View", leftView ? 1 : 0, new[] { "Right side", "Left side" }) == 1;
                    body = EditorGUILayout.Popup("Chest skin material", body, slotNames);
                    hipBody = EditorGUILayout.Popup(SetupText.ButtEnglish + " skin material", hipBody, hipSlotNames);
                    if (EditorGUI.EndChangeCheck()) Clear();
                    if (GUILayout.Button("Refresh visible materials")) { Clear(); ReadParts(); }
                }

                if (running)
                {
                    Rect rect = EditorGUILayout.GetControlRect();
                    EditorGUI.ProgressBar(rect, replay.Count / (float)replay.frames.Length, "Recording sway, hop and stop");
                    if (GUILayout.Button("Cancel")) Clear();
                }
                else if (GUILayout.Button("Run clothes check")) StartReplay();

                if (!string.IsNullOrEmpty(error)) EditorGUILayout.HelpBox(error, MessageType.Warning);
                if (replay != null && !running) Results();

                EditorGUILayout.HelpBox("Wear your full opaque outfit. Loose skirts can move independently. Linings can hide the outside layer, transparent materials can prevent a depth comparison, and cut-away skin leaves no surface to compare.", MessageType.Info);
                EditorGUILayout.LabelField("Play mode shows its own outfit and motion. SDK upload-only steps, saved Dial values, shader motion, and VRChat tracking can differ.", EditorStyles.wordWrappedMiniLabel);
            }
        }

        void Results()
        {
            EditorGUILayout.LabelField($"Captured at {ClothesReplay.Rate} samples/s · {replay.Seconds:F1} s to record", EditorStyles.miniLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Toggle(clip == 0, "Sway", EditorStyles.miniButtonLeft) && clip != 0) SelectClip(0);
                if (GUILayout.Toggle(clip == 1, "Hop", EditorStyles.miniButtonMid) && clip != 1) SelectClip(1);
                if (GUILayout.Toggle(clip == 2, "Stop", EditorStyles.miniButtonRight) && clip != 2) SelectClip(2);
            }
            var pieces = replay.Pieces;
            if (pieces.Count == 0)
                EditorGUILayout.LabelField("No comparable skin and cloth points here. Scrub the pictures to review the outfit.", EditorStyles.wordWrappedLabel);
            else
            {
                var names = pieces.Select(p => p.name + " · " + (p.butt ? SetupText.ButtEnglish : "Chest") + " " + (p.side == 0 ? "left" : "right")).ToArray();
                int chosen = EditorGUILayout.Popup("Outfit piece", piece, names);
                if (chosen != piece)
                {
                    piece = chosen;
                    SelectClip(clip);
                }
                var row = pieces[piece];
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(row.first[clip] < 0))
                    {
                        if (GUILayout.Button(Bookmarked("First difference", row.first[clip]))) frame = row.first[clip] % ClothesReplay.ClipFrames;
                        if (GUILayout.Button(Bookmarked("Largest difference", row.peak[clip]))) frame = row.peak[clip] % ClothesReplay.ClipFrames;
                    }
                }
            }

            frame = EditorGUILayout.IntSlider($"Time {frame / (float)ClothesReplay.Rate:F2} s", frame, 0, ClothesReplay.ClipFrames - 1);
            int absolute = clip * ClothesReplay.ClipFrames + frame;
            bool beside = position.width >= 1000;
            using (beside ? (IDisposable)new EditorGUILayout.HorizontalScope() : new EditorGUILayout.VerticalScope())
            {
                float width = Mathf.Max(ClothesReplay.PictureWidth, (position.width - (beside ? 38 : 26)) / (beside ? 2 : 1));
                Picture("At rest", replay.frames[0], width);
                Picture($"{ClothesReplay.Clips[clip]} · {frame / (float)ClothesReplay.Rate:F2} s", replay.frames[absolute], width);
            }
            if (pieces.Count > 0)
            {
                var value = pieces[piece].frames[absolute];
                string share = value.bodyMm < 1 ? "–" : $"{value.share:P0}";
                EditorGUILayout.LabelField($"Skin {value.bodyMm:F1} mm  ·  Cloth {value.clothMm:F1} mm  ·  Along skin motion {share}", EditorStyles.wordWrappedLabel);
                string depth = value.geometryAvailable
                    ? value.outsideMm > 0 ? $"Skin beyond cloth at {value.outsidePoints} sampled points, {value.outsideMm:F1} mm on average." : "No depth crossing measured at these points."
                    : "Depth comparison unavailable for this layer at this moment.";
                EditorGUILayout.LabelField(depth, EditorStyles.wordWrappedLabel);
            }
        }

        static string Bookmarked(string label, int frame) => frame < 0
            ? label + " · —" : $"{label} · {frame % ClothesReplay.ClipFrames / (float)ClothesReplay.Rate:F2} s";

        void SelectClip(int selected)
        {
            clip = selected;
            int peak = replay.Pieces.Count == 0 ? -1 : replay.Pieces[piece].peak[clip];
            frame = peak < 0 ? 0 : peak % ClothesReplay.ClipFrames;
        }

        static void Picture(string title, Texture2D image, float width)
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(width)))
            {
                EditorGUILayout.LabelField(title, EditorStyles.miniBoldLabel);
                var r = GUILayoutUtility.GetRect(width, width * ClothesReplay.PictureHeight / ClothesReplay.PictureWidth);
                if (image) GUI.DrawTexture(r, image, ScaleMode.ScaleToFit);
            }
        }

        void StartReplay()
        {
            Clear();
            if (!Ready) return;
            try
            {
                var chest = body == 0 ? null : slots[body - 1];
                var butt = hipBody == 0 ? chest : hipBody == 1 ? null : slots[hipBody - 2];
                replay = new ClothesReplay(avatar, chest, butt, true, leftView);
                liveFrame = 0;
                warm = 24;
                previousDelta = Time.captureDeltaTime;
                Time.captureFramerate = ClothesReplay.Rate;
                deadline = EditorApplication.timeSinceStartup + 45;
                running = true;
                var loop = PlayerLoop.GetCurrentPlayerLoop();
                Add(ref loop, typeof(UnityEngine.PlayerLoop.EarlyUpdate), new PlayerLoopSystem { type = typeof(DrivePhase), updateDelegate = Drive }, true);
                Add(ref loop, typeof(UnityEngine.PlayerLoop.PostLateUpdate), new PlayerLoopSystem { type = typeof(SamplePhase), updateDelegate = Sample }, false);
                PlayerLoop.SetPlayerLoop(loop);
            }
            catch (Exception e) { Fail(e.Message); }
        }

        struct DrivePhase { }
        struct SamplePhase { }

        static void Add(ref PlayerLoopSystem loop, Type phase, PlayerLoopSystem child, bool first)
        {
            var systems = loop.subSystemList;
            int index = Array.FindIndex(systems, s => s.type == phase);
            if (index < 0) throw new InvalidOperationException("The Play mode frame phases are unavailable.");
            var items = systems[index].subSystemList ?? Array.Empty<PlayerLoopSystem>();
            systems[index].subSystemList = first ? new[] { child }.Concat(items).ToArray() : items.Concat(new[] { child }).ToArray();
        }

        void Drive()
        {
            if (!running || !avatar) return;
            armed = true;
            replay.Drive(liveFrame);
        }

        void Sample()
        {
            if (!running || !armed) return;
            armed = false;
            if (warm-- > 0) return;
            try
            {
                replay.Sample();
                liveFrame++;
                if (liveFrame == replay.frames.Length)
                {
                    Stop();
                    SelectClip(0);
                }
                if (liveFrame % 8 == 0 || !running) Repaint();
            }
            catch (Exception e) { Fail(e.Message); }
        }

        void Watch()
        {
            if (!running) return;
            if (!Ready) Fail("The Play mode avatar is unavailable.");
            else if (EditorApplication.timeSinceStartup >= deadline) Fail("The replay reached its 45-second limit.");
        }

        void Stop()
        {
            if (!running) return;
            running = armed = false;
            replay.Restore();
            Time.captureDeltaTime = previousDelta;
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            var systems = loop.subSystemList;
            for (int i = 0; i < systems.Length; i++)
            {
                if (systems[i].type != typeof(UnityEngine.PlayerLoop.EarlyUpdate) &&
                    systems[i].type != typeof(UnityEngine.PlayerLoop.PostLateUpdate)) continue;
                systems[i].subSystemList = systems[i].subSystemList
                    .Where(s => s.type != typeof(DrivePhase) && s.type != typeof(SamplePhase)).ToArray();
            }
            PlayerLoop.SetPlayerLoop(loop);
        }

        void Clear()
        {
            Stop();
            replay?.Dispose();
            replay = null;
            error = null;
            clip = piece = frame = 0;
        }

        void Fail(string reason)
        {
            Clear();
            error = reason;
            Repaint();
        }
    }
}
