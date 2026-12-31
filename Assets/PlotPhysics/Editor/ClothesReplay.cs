using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.SDK3.Avatars.Components;
using Object = UnityEngine.Object;

namespace NexRush.PlotPhysics
{
    internal sealed class ClothesReplay : IDisposable
    {
        internal const int Rate = 60, ClipFrames = 96;
        internal static readonly string[] Clips = { "Sway", "Hop", "Stop" };

        internal sealed class Piece
        {
            internal readonly string name;
            internal readonly int side;
            internal readonly bool butt;
            internal readonly ClothesEvidence measure;
            internal readonly ClothesEvidence.Reading[] frames = new ClothesEvidence.Reading[Clips.Length * ClipFrames];
            internal readonly int[] first = { -1, -1, -1 }, peak = { -1, -1, -1 };
            readonly bool opaque;

            internal Piece(string name, int side, bool butt, ClothesEvidence measure, bool opaque)
            {
                this.name = name;
                this.side = side;
                this.butt = butt;
                this.measure = measure;
                this.opaque = opaque;
            }

            internal void Record(int frame, float scale)
            {
                var reading = frames[frame] = measure.Read(opaque);
                // Bookmarks use a noise floor and an allowance relative to local skin travel.
                if (reading.points < 3 || reading.Difference < Mathf.Max(2f * scale, .15f * reading.bodyMm)) return;
                int clip = frame / ClipFrames;
                if (first[clip] < 0) first[clip] = frame;
                if (peak[clip] < 0 || reading.Difference > frames[peak[clip]].Difference) peak[clip] = frame;
            }
        }

        internal sealed class Part
        {
            internal readonly Renderer renderer;
            internal readonly int slot;
            internal readonly string name;
            internal Part(Renderer renderer, int slot, string path, Material material)
            {
                this.renderer = renderer;
                this.slot = slot;
                name = path + " / " + (material ? material.name : "material " + (slot + 1));
            }
        }

        sealed class DrawnMesh : IDisposable
        {
            internal readonly Renderer source;
            internal readonly Mesh mesh;
            internal readonly Mesh baked;
            internal readonly List<Vector3> chestPoints = new List<Vector3>();
            internal readonly List<Vector3> hipPoints = new List<Vector3>();
            readonly List<Vector3> vertices = new List<Vector3>();
            internal readonly List<Material> materials = new List<Material>();
            internal readonly Material[] restMaterials;
            internal Transform proxy;
            internal MeshRenderer proxyRenderer;
            readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();

            internal DrawnMesh(Renderer source)
            {
                this.source = source;
                mesh = SourceMesh(source);
                if (source is SkinnedMeshRenderer)
                    baked = new Mesh { name = "Clothes check baked mesh", hideFlags = HideFlags.HideAndDontSave };
                restMaterials = source.sharedMaterials;
            }

            internal Mesh Read(Matrix4x4 toChest, Matrix4x4 toButt, Vector3 rootPosition, bool chest, bool butt)
            {
                if (!Visible(source) || SourceMesh(source) != mesh)
                    throw new InvalidOperationException("A renderer changed during the replay. Pause outfit changes and run it again.");
                source.GetSharedMaterials(materials);
                if (!materials.SequenceEqual(restMaterials))
                    throw new InvalidOperationException("An outfit material changed during the replay.");
                var actual = mesh;
                if (source is SkinnedMeshRenderer skin)
                {
                    skin.BakeMesh(baked, false);
                    actual = baked;
                }
                if (proxy)
                {
                    var tr = source.transform;
                    proxy.SetPositionAndRotation(tr.position - rootPosition, tr.rotation);
                    proxy.localScale = tr.lossyScale;
                    source.GetPropertyBlock(properties);
                    proxyRenderer.SetPropertyBlock(properties);
                    for (int i = 0; i < materials.Count; i++)
                    {
                        source.GetPropertyBlock(properties, i);
                        proxyRenderer.SetPropertyBlock(properties, i);
                    }
                }
                if ((chest || butt) && actual.isReadable)
                {
                    actual.GetVertices(vertices);
                    if (chest) Project(chestPoints, toChest * source.localToWorldMatrix);
                    if (butt) Project(hipPoints, toButt * source.localToWorldMatrix);
                }
                return actual;
            }

            void Project(List<Vector3> points, Matrix4x4 matrix)
            {
                points.Clear();
                foreach (var vertex in vertices) points.Add(matrix.MultiplyPoint3x4(vertex));
            }

            public void Dispose()
            {
                if (baked) Object.DestroyImmediate(baked);
            }
        }

        static Mesh SourceMesh(Renderer r) =>
            r is SkinnedMeshRenderer skin ? skin.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;

        static bool Visible(Renderer r) => r && r.enabled && !r.forceRenderingOff && r.gameObject.activeInHierarchy &&
            r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;

        static IEnumerable<Renderer> VisibleMeshes(GameObject avatar)
        {
            var alternateLods = new HashSet<Renderer>();
            foreach (var group in avatar.GetComponentsInChildren<LODGroup>())
                foreach (var lod in group.GetLODs().Skip(1))
                    alternateLods.UnionWith(lod.renderers);
            return avatar.GetComponentsInChildren<Renderer>().Where(r => Visible(r) &&
                (r is SkinnedMeshRenderer || r is MeshRenderer) && SourceMesh(r) && !alternateLods.Contains(r));
        }

        internal static Part[] Parts(GameObject avatar)
        {
            var parts = new List<Part>();
            foreach (var r in VisibleMeshes(avatar))
            {
                var mats = r.sharedMaterials;
                int count = Mathf.Min(SourceMesh(r).subMeshCount, mats.Length);
                for (int slot = 0; slot < count; slot++)
                    parts.Add(new Part(r, slot, AnimationUtility.CalculateTransformPath(r.transform, avatar.transform), mats[slot]));
            }
            return parts.ToArray();
        }

        static bool Opaque(Material mat)
        {
            // Restrict numeric depth evidence to known opaque shader configurations.
            if (!mat || !mat.shader || mat.renderQueue > 2500 || mat.GetTag("RenderType", false) != "Opaque") return false;
            return (mat.shader.name == "Standard" || mat.shader.name == "Standard (Specular setup)" ||
                mat.shader.name == "Diffuse" || mat.shader.name == "Universal Render Pipeline/Lit") &&
                !mat.IsKeywordEnabled("_ALPHATEST_ON") && !mat.IsKeywordEnabled("_ALPHABLEND_ON") &&
                !mat.IsKeywordEnabled("_ALPHAPREMULTIPLY_ON") &&
                (!mat.HasProperty("_AlphaClip") || mat.GetFloat("_AlphaClip") == 0) &&
                (!mat.HasProperty("_Surface") || mat.GetFloat("_Surface") == 0);
        }

        readonly GameObject avatar;
        readonly Transform chestAnchor, hipAnchor;
        readonly Vector3 origin;
        readonly Quaternion facing, chestAlignment, hipAlignment;
        readonly float scale;
        readonly bool pictures, leftView;
        readonly Part chestBody, hipBody;
        internal const int PictureWidth = 480, PictureHeight = 600;
        readonly List<DrawnMesh> meshes = new List<DrawnMesh>();
        readonly List<ClothesSurface> surfaces = new List<ClothesSurface>();
        readonly List<Piece> pieces = new List<Piece>();
        readonly Scene preview;
        readonly Camera camera;
        readonly RenderTexture target;
        Bounds frameBounds;
        readonly Stopwatch clock = Stopwatch.StartNew();
        internal readonly Texture2D[] frames = new Texture2D[Clips.Length * ClipFrames];

        internal IReadOnlyList<Piece> Pieces => pieces;
        internal double Seconds => clock.Elapsed.TotalSeconds;
        internal int Count { get; private set; }

        internal ClothesReplay(GameObject avatar, Part chestBody, Part hipBody, bool pictures, bool leftView = false)
        {
            this.avatar = avatar;
            this.chestBody = chestBody;
            this.hipBody = hipBody;
            this.pictures = pictures;
            this.leftView = leftView;
            origin = avatar.transform.position;
            facing = avatar.transform.rotation;
            var anim = avatar.GetComponent<Animator>();
            Transform FindAnchor(HumanBodyBones bone)
            {
                var humanoid = anim && anim.isHuman ? anim.GetBoneTransform(bone) : null;
                return humanoid ? humanoid : avatar.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == bone.ToString());
            }
            chestAnchor = FindAnchor(HumanBodyBones.Chest);
            hipAnchor = FindAnchor(HumanBodyBones.Hips);
            chestAlignment = chestAnchor ? Quaternion.Inverse(chestAnchor.rotation) * facing : Quaternion.identity;
            hipAlignment = hipAnchor ? Quaternion.Inverse(hipAnchor.rotation) * facing : Quaternion.identity;

            var first = true;
            foreach (var renderer in VisibleMeshes(avatar))
            {
                if (first) frameBounds = renderer.bounds;
                else frameBounds.Encapsulate(renderer.bounds);
                first = false;
            }
            if (first) throw new InvalidOperationException("No visible mesh is available.");
            var descriptor = avatar.GetComponent<VRCAvatarDescriptor>();
            float viewHeight = descriptor ? descriptor.ViewPosition.y * avatar.transform.lossyScale.y : 0;
            scale = Mathf.Max(.15f, viewHeight > .2f ? viewHeight / 1.58f : frameBounds.size.y / 1.7f);

            if (pictures) preview = EditorSceneManager.NewPreviewScene();
            try
            {
                if (pictures)
                {
                    const int width = PictureWidth, height = PictureHeight;
                    camera = PreviewObject("Clothes check camera").AddComponent<Camera>();
                    camera.scene = preview;
                    camera.enabled = false;
                    camera.orthographic = true;
                    camera.aspect = width / (float)height;
                    camera.nearClipPlane = .01f;
                    camera.farClipPlane = Mathf.Max(20, frameBounds.size.magnitude * 10);
                    camera.clearFlags = CameraClearFlags.SolidColor;
                    camera.backgroundColor = new Color(.15f, .17f, .21f, 1);
                    camera.allowHDR = false;
                    target = new RenderTexture(width, height, 24) { hideFlags = HideFlags.HideAndDontSave };
                    target.Create();
                    camera.targetTexture = target;

                    var key = PreviewObject("Clothes check light").AddComponent<Light>();
                    key.type = LightType.Directional;
                    key.intensity = 1.15f;
                    key.transform.rotation = facing * Quaternion.Euler(24, -105, 0);
                    var fill = PreviewObject("Clothes check fill").AddComponent<Light>();
                    fill.type = LightType.Directional;
                    fill.intensity = .45f;
                    fill.transform.rotation = facing * Quaternion.Euler(25, 100, 0);
                }

                foreach (var renderer in VisibleMeshes(avatar))
                {
                    var entry = new DrawnMesh(renderer);
                    meshes.Add(entry);
                    if (!pictures) continue;
                    var display = PreviewObject(renderer.name);
                    entry.proxy = display.transform;
                    display.AddComponent<MeshFilter>().sharedMesh = entry.baked ? entry.baked : entry.mesh;
                    entry.proxyRenderer = display.AddComponent<MeshRenderer>();
                    entry.proxyRenderer.sharedMaterials = entry.restMaterials;
                }
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        GameObject PreviewObject(string name)
        {
            var obj = EditorUtility.CreateGameObjectWithHideFlags(name, HideFlags.HideAndDontSave);
            SceneManager.MoveGameObjectToScene(obj, preview);
            return obj;
        }

        Matrix4x4 ToAnchor(Transform anchor, Quaternion alignment, float height)
        {
            if (anchor) return Matrix4x4.TRS(anchor.position, anchor.rotation * alignment, Vector3.one).inverse;
            return Matrix4x4.TRS(avatar.transform.position + facing * Vector3.up * (height * 1.7f * scale), facing, Vector3.one).inverse;
        }

        internal static Vector3 Offset(int frame)
        {
            int clip = frame / ClipFrames;
            float t = (frame % ClipFrames) / (float)Rate;
            switch (clip)
            {
                case 0:
                    if (t >= .9f) return Vector3.zero;
                    float window = Mathf.Sin(Mathf.PI * t / .9f);
                    return Vector3.right * (.12f * window * window * Mathf.Sin(2 * Mathf.PI * t / .9f));
                case 1:
                    if (t >= .5f) return Vector3.zero;
                    return Vector3.up * (.0834f * (1 - Mathf.Cos(2 * Mathf.PI * t / .5f)));
                default:
                    // A continuous strafe with 0.15 s acceleration and a three-frame stop.
                    const float velocity = 1f, accelerate = .15f, brakeAt = .42f, brake = .05f;
                    if (t < accelerate) return Vector3.right * (velocity * t * t / (2 * accelerate));
                    if (t < brakeAt) return Vector3.right * (velocity * (t - accelerate / 2));
                    float since = Mathf.Min(brake, t - brakeAt);
                    return Vector3.right * (velocity * (brakeAt - accelerate / 2 + since - since * since / (2 * brake)));
            }
        }

        internal void Drive(int frame)
        {
            if (avatar) avatar.transform.SetPositionAndRotation(origin + facing * (Offset(frame) * scale), facing);
        }

        // The analysis follows the material slots in the actual Play copy. It does not infer
        // garment identity from bone names, which fails after a mesh merger.
        void Map(Dictionary<DrawnMesh, Mesh> read, Part body, bool butt)
        {
            ClothesSurface Surface(DrawnMesh source, int slot)
            {
                var mesh = read[source];
                if (!mesh.isReadable || mesh.GetTopology(slot) != MeshTopology.Triangles) return null;
                var surface = new ClothesSurface(butt ? source.hipPoints : source.chestPoints, mesh.GetTriangles(slot));
                surface.Refit();
                surfaces.Add(surface);
                return surface;
            }
            if (body == null) return;
            var skinSource = meshes.FirstOrDefault(m => m.source == body.renderer);
            if (skinSource == null) return;
            var skin = Surface(skinSource, body.slot);
            if (skin == null) return;
            int direction = butt ? -1 : 1;
            foreach (var mesh in meshes)
                for (int slot = 0; slot < Mathf.Min(mesh.restMaterials.Length, read[mesh].subMeshCount); slot++)
                {
                    if (mesh == skinSource && slot == body.slot) continue;
                    var cloth = Surface(mesh, slot);
                    if (cloth == null) continue;
                    bool keep = false;
                    for (int side = 0; side < 2; side++)
                    {
                        const float width = .24f;
                        // In Unity's root axes X is positive on the avatar's right.
                        var patch = new Rect((side == 0 ? -width : 0) * scale,
                            (butt ? -.22f : -.10f) * scale, width * scale, (butt ? .29f : .30f) * scale);
                        var measure = new ClothesEvidence(skin, cloth, patch, direction, scale);
                        if (measure.Coverage < 3) continue;
                        keep = true;
                        var name = AnimationUtility.CalculateTransformPath(mesh.source.transform, avatar.transform);
                        var material = mesh.restMaterials[slot];
                        if (mesh.restMaterials.Length > 1) name += " / " + (material ? material.name : "material " + (slot + 1));
                        pieces.Add(new Piece(name, side, butt, measure, Opaque(skinSource.restMaterials[body.slot]) && Opaque(material)));
                    }
                    if (!keep) surfaces.RemoveAt(surfaces.Count - 1);
                }
        }

        internal void Sample()
        {
            var toChest = ToAnchor(chestAnchor, chestAlignment, .72f);
            var toButt = ToAnchor(hipAnchor, hipAlignment, .54f);
            var rootPosition = avatar.transform.position;
            Dictionary<DrawnMesh, Mesh> read = Count == 0 ? new Dictionary<DrawnMesh, Mesh>() : null;
            foreach (var mesh in meshes)
            {
                var geometry = mesh.Read(toChest, toButt, rootPosition, chestBody != null, hipBody != null);
                read?.Add(mesh, geometry);
            }
            if (read != null)
            {
                Map(read, chestBody, false);
                Map(read, hipBody, true);
                if (pictures) FrameFigure(read);
            }
            foreach (var surface in surfaces) surface.Refit();
            foreach (var piece in pieces) piece.Record(Count, scale);
            if (pictures) frames[Count] = Picture();
            Count++;
            if (Count == frames.Length) clock.Stop();
        }

        void FrameFigure(Dictionary<DrawnMesh, Mesh> drawn)
        {
            var rotation = facing * Quaternion.Euler(0, leftView ? 65 : -65, 0);
            var basis = Matrix4x4.Rotate(Quaternion.Inverse(rotation));
            bool first = true;
            foreach (var entry in drawn)
            {
                var meshBounds = entry.Value.bounds;
                var transform = basis * entry.Key.proxy.localToWorldMatrix;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 sign = new Vector3((corner & 1) == 0 ? -1 : 1,
                        (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1);
                    var point = transform.MultiplyPoint3x4(meshBounds.center + Vector3.Scale(meshBounds.extents, sign));
                    if (first) frameBounds = new Bounds(point, Vector3.zero);
                    else frameBounds.Encapsulate(point);
                    first = false;
                }
            }
        }

        Texture2D Picture()
        {
            var rotation = facing * Quaternion.Euler(0, leftView ? 65 : -65, 0);
            var center = rotation * frameBounds.center;
            camera.transform.SetPositionAndRotation(center - rotation * Vector3.forward * (frameBounds.size.magnitude + 1), rotation);
            // Ortho, same side and framing throughout, including head and feet.
            camera.orthographicSize = Mathf.Max(frameBounds.extents.y, frameBounds.extents.x / camera.aspect) * 1.14f;
            var previous = RenderTexture.active;
            var texture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false)
            { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                camera.Render();
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0, false);
                texture.Apply(false, true);
                return texture;
            }
            catch
            {
                Object.DestroyImmediate(texture);
                throw;
            }
            finally { RenderTexture.active = previous; }
        }

        internal void Restore()
        {
            if (avatar) avatar.transform.SetPositionAndRotation(origin, facing);
        }

        public void Dispose()
        {
            if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
            if (target)
            {
                target.Release();
                Object.DestroyImmediate(target);
            }
            foreach (var mesh in meshes) mesh.Dispose();
            foreach (var frame in frames)
                if (frame) Object.DestroyImmediate(frame);
        }
    }
}
