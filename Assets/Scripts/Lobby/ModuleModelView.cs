using System.Collections.Generic;
using Kiva.Core;
using Kiva.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Kiva.Lobby
{
    [RequireComponent(typeof(RawImage))]
    public sealed class ModuleModelView : MonoBehaviour, IDragHandler
    {
        RawImage image;
        AssetScope assets;
        GameObject studio;
        Transform pivot;
        Camera view;
        RenderTexture target, portraitHdr;
        CharacterOverviewStudio characterStudio;
        Vector3 extents;
        Vector2 angles;
        bool dirty, archiveFraming;
        RectTransform groundShadow;
        readonly List<Vector3> hullCorners = new List<Vector3>();
        Vector3 feet;
        Vector3 portraitCenter;
        VermilionModel portraitModel;
        GameObject animatedModel;
        MechDefinition character;
        Transform previewSword;
        bool showSword, swordStartsVisible;
        float swordChangeTime;
        Transform[] joints;
        (Vector3 position, Quaternion rotation, Vector3 scale)[] restPose;
        AnimationClip playing, idle;
        double started;
        bool looping, covered, previewingAction;
        bool lobbyPortrait;
        double pausedAt;
        Transform chest, head, knee;
        float crownHeight;
        Vector3 faceAxis;

        public bool HasCharacterPortrait => animatedModel;
        // True while a character's model and overview clips are still loading.
        public bool Loading { get; private set; }
        // The portrait's character content; released with this view.
        internal AssetScope Assets => assets ??= new AssetScope();

        public void Show(ModuleDefinition module)
        {
            image = GetComponent<RawImage>();
            image.texture = module.Cover;
            if (module.ModelParts == null || module.ModelParts.Length == 0) return;
            SetUp(module.Title, module.ModelParts, module.ViewAngles);
        }

        public async Awaitable ShowAsync(MechDefinition mech, RectTransform shadow, bool lobby = false)
        {
            character = mech;
            lobbyPortrait = lobby;
            image = GetComponent<RawImage>();
            groundShadow = shadow;
            Loading = true;
            if (lobby)
                await Assets.LoadAsync(mech.ModelAddress, mech.AssetFolder + "/OverviewStudio", mech.OverviewIdle);
            else
                await Assets.LoadAsync(PortraitKeys(mech));
            if (!this) return;
            Loading = false;
            var replacement = assets.Get<GameObject>(mech.ModelAddress);
            SetUp(mech.Title, mech.HullMeshes(), new Vector2(180, 0), replacement);
            if (!HasCharacterPortrait || !view) return;
            var entrance = lobby ? null : assets.Get<AnimationClip>(mech.OverviewEntrance);
            idle = assets.Get<AnimationClip>(mech.OverviewIdle);
            if (CanPlay(entrance)) StartPlayback(entrance, false);
            else StartIdle();
        }

        // The model, its overview lighting and clips, and the archive's catalogues.
        static string[] PortraitKeys(MechDefinition mech)
        {
            string actions = mech.AssetFolder + "/Actions/";
            return new[]
            {
                mech.AssetFolder, mech.OverviewEntrance, mech.OverviewIdle, actions + "Catalog", actions + "Available",
                string.IsNullOrEmpty(mech.VoiceFolder) ? null : mech.VoiceFolder + "/Catalog"
            };
        }

        // Load a clip from the character's content on demand, then play it.
        public async Awaitable PlayAsync(string address, bool loop = false, bool sword = false)
        {
            var clip = await Assets.LoadAsync<AnimationClip>(address);
            if (this) Play(clip, loop, sword);
        }

        void SetUp(string title, IEnumerable<MeshRenderer> parts, Vector2 initialAngles, GameObject replacement = null)
        {
            studio = new GameObject(title + "展示摄影棚");
            pivot = new GameObject("模型转轴").transform;
            pivot.SetParent(studio.transform, false);
            var assembly = new GameObject(title).transform;
            assembly.SetParent(pivot, false);
            var layer = LayerMask.NameToLayer("ModulePreview");
            Bounds bounds = default;
            bool hasMesh = false;
            if (replacement)
            {
                portraitModel = new VermilionModel(Instantiate(replacement, assembly), layer);
                animatedModel = portraitModel.Root.gameObject;
                characterStudio = CharacterOverviewStudio.Load(
                    assets.Get<TextAsset>(character.AssetFolder + "/OverviewStudio"), portraitModel.Root, lobbyPortrait);
                joints = animatedModel.GetComponentsInChildren<Transform>();
                restPose = new (Vector3, Quaternion, Vector3)[joints.Length];
                for (int i = 0; i < joints.Length; i++)
                    restPose[i] = (joints[i].localPosition, joints[i].localRotation, joints[i].localScale);
                foreach (var skin in animatedModel.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    // Frame the neutral pose without relying on the rig's culling bounds.
                    var mesh = new Mesh();
                    skin.BakeMesh(mesh);
                    mesh.RecalculateBounds();
                    AddBounds(skin.transform, mesh.bounds);
                    Destroy(mesh);
                }
            }
            else foreach (var part in parts)
            {
                if (!part || !part.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
                // Copy only visible geometry. Gameplay audio and flight behaviours belong to the equipped prefab.
                AddPart(part, filter.sharedMesh);
            }

            void AddPart(Renderer part, Mesh mesh)
            {
                var copy = new GameObject(part.name, typeof(MeshFilter), typeof(MeshRenderer));
                copy.layer = layer;
                copy.transform.SetParent(assembly, false);
                copy.transform.SetLocalPositionAndRotation(part.transform.position, part.transform.rotation);
                copy.transform.localScale = part.transform.lossyScale;
                copy.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = copy.GetComponent<MeshRenderer>();
                renderer.sharedMaterials = part.sharedMaterials;
                AddBounds(copy.transform, mesh.bounds);
            }

            void AddBounds(Transform part, Bounds box)
            {
                for (int i = 0; i < 8; i++)
                {
                    var corner = part.TransformPoint(new Vector3((i & 1) == 0 ? box.min.x : box.max.x,
                        (i & 2) == 0 ? box.min.y : box.max.y, (i & 4) == 0 ? box.min.z : box.max.z));
                    if (groundShadow) hullCorners.Add(corner);
                    if (hasMesh) bounds.Encapsulate(corner);
                    else bounds = new Bounds(corner, Vector3.zero);
                    hasMesh = true;
                }
            }
            if (!hasMesh) return;
            float radius = Mathf.Max(.01f, bounds.extents.magnitude);
            extents = bounds.extents;
            if (animatedModel)
            {
                foreach (var joint in joints)
                {
                    if (joint.name != "頭") continue;
                    portraitCenter = joint.position - bounds.center;
                    break;
                }
                if (groundShadow) groundShadow.gameObject.SetActive(false);
                if (lobbyPortrait)
                {
                    chest = System.Array.Find(joints, t => t.name == "上半身2");
                    head = System.Array.Find(joints, t => t.name == "頭");
                    knee = System.Array.Find(joints, t => t.name == "ひざ.L");
                    if (head)
                    {
                        crownHeight = Mathf.Clamp(bounds.max.y - head.position.y, .16f, .42f);
                        faceAxis = head.InverseTransformDirection(portraitModel.Root.forward);
                    }
                }
            }
            assembly.localPosition = -bounds.center;
            if (groundShadow)
            {
                Bounds sole = default;
                bool found = false;
                for (int i = 0; i < hullCorners.Count; i++)
                {
                    hullCorners[i] -= bounds.center;
                    if (hullCorners[i].y > -extents.y * .90f) continue;
                    if (found) sole.Encapsulate(hullCorners[i]);
                    else sole = new Bounds(hullCorners[i], Vector3.zero);
                    found = true;
                }
                feet = new Vector3(sole.center.x, -extents.y, sole.center.z);
            }
            studio.transform.position = Vector3.down * 4096;
            view = new GameObject("预览相机", typeof(Camera)).GetComponent<Camera>();
            view.enabled = false;
            view.transform.SetParent(studio.transform, false);
            view.transform.localPosition = Vector3.back * (4 * radius);
            view.orthographic = true;
            view.nearClipPlane = radius * .1f;
            view.farClipPlane = radius * 8;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = Color.clear;
            view.cullingMask = 1 << layer;
            view.allowHDR = characterStudio != null;
            view.useOcclusionCulling = false;
            var data = view.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = data.renderShadows = false;
            data.volumeLayerMask = 0;
            if (lobbyPortrait)
            {
                LightPart(new Vector3(-2.3f, .8f, -1.2f), new Color(1f, .83f, .63f), 12, radius);
                LightPart(new Vector3(1.6f, 1.1f, -1.4f), new Color(.64f, .77f, 1f), 4, radius);
            }
            else if (portraitModel != null && characterStudio == null)
            {
                LightPart(new Vector3(-1.4f, 1.25f, -2.5f), new Color(1, .95f, .89f), 9, radius);
                LightPart(new Vector3(2.1f, .75f, -2), new Color(.89f, .94f, 1), 4, radius);
                LightPart(new Vector3(1.1f, 1.35f, 1.65f), new Color(1, .82f, .61f), 10, radius);
            }
            else if (portraitModel == null)
            {
                LightPart(new Vector3(-2, 2.8f, -3), Color.white, 12, radius);
                LightPart(new Vector3(2.5f, .6f, -1.5f), new Color(.80f, .89f, 1), 5, radius);
                LightPart(new Vector3(1, 2, 2), new Color(1, .88f, .72f), 9, radius);
            }
            angles = initialAngles;
            // Only the camera being drawn should see its own geometry and lights.
            studio.SetActive(false);
            dirty = true;
        }

        void LightPart(Vector3 position, Color color, float power, float radius)
        {
            var light = new GameObject("展示灯", typeof(Light)).GetComponent<Light>();
            light.transform.SetParent(studio.transform, false);
            light.transform.localPosition = position * radius;
            light.type = LightType.Point;
            light.range = radius * 7;
            light.intensity = power * radius * radius;
            light.color = color;
            light.cullingMask = view.cullingMask;
        }

        public void OnDrag(PointerEventData data)
        {
            if (!view || groundShadow || lobbyPortrait || data.button != PointerEventData.InputButton.Left) return;
            float scale = 220 / Mathf.Max(1, image.rectTransform.rect.width * image.canvas.scaleFactor);
            angles.x -= data.delta.x * scale;
            angles.y = Mathf.Clamp(angles.y + data.delta.y * scale, -75, 75);
            dirty = true;
        }

        public bool CanPlay(AnimationClip clip) => animatedModel && clip && clip.length > 0;

        public void Play(AnimationClip clip, bool loop = false, bool sword = false)
        {
            if (covered || !CanPlay(clip)) return;
            StartPlayback(clip, loop, sword: sword);
            previewingAction = true;
        }

        internal void EndActionPreview()
        {
            if (previewingAction) StartIdle();
        }

        void StartIdle(double start = double.NaN) => StartPlayback(idle, true, start);

        void StartPlayback(AnimationClip clip, bool loop, double start = double.NaN, bool sword = false)
        {
            RestorePose();
            previewingAction = false;
            showSword = sword && clip;
            if (showSword && !previewSword)
            {
                var wrist = System.Array.Find(joints, joint => joint.name == "手首.R");
                var definition = character.Sword;
                if (wrist && definition && definition.ModelParts.Length > 0 && definition.ModelParts[0])
                    previewSword = definition.AttachSword(wrist, LayerMask.NameToLayer("ModulePreview"));
            }
            swordStartsVisible = showSword;
            swordChangeTime = float.PositiveInfinity;
            if (showSword)
                foreach (var marker in clip.events)
                    if (marker.functionName == "WeaponVisible")
                    {
                        swordStartsVisible = marker.intParameter != 7;
                        swordChangeTime = marker.time;
                        break;
                    }
            if (previewSword) previewSword.gameObject.SetActive(swordStartsVisible);
            playing = CanPlay(clip) ? clip : null;
            looping = loop;
            started = start;
            dirty = true;
        }

        internal void SetArchiveFraming(bool value)
        {
            archiveFraming = value;
            if (view) view.ResetProjectionMatrix();
            dirty = true;
        }

        public void SetCovered(bool value)
        {
            if (covered == value) return;
            covered = value;
            if (covered) playing = null;
            else if (HasCharacterPortrait) StartIdle();
        }

        void SamplePose()
        {
            if (!playing) return;
            double now = Time.unscaledTimeAsDouble;
            if (double.IsNaN(started)) started = now;
            double elapsed = now - started;
            if (!looping && elapsed >= playing.length)
            {
                StartIdle(started + playing.length);
                if (!playing) return;
                elapsed = now - started;
            }
            float time = (float)(looping ? elapsed % playing.length : elapsed);
            if (showSword && previewSword)
                previewSword.gameObject.SetActive(time < swordChangeTime ? swordStartsVisible : !swordStartsVisible);
            playing.SampleAnimation(animatedModel, time);
        }

        void RestorePose()
        {
            for (int i = 0; i < joints.Length; i++)
            {
                var (position, rotation, scale) = restPose[i];
                joints[i].SetLocalPositionAndRotation(position, rotation);
                joints[i].localScale = scale;
            }
        }

        void LateUpdate()
        {
            if (!view || covered) return;
            var pixelSize = image.rectTransform.rect.size * image.canvas.scaleFactor;
            float limit = characterStudio != null ? Mathf.Min(4096, SystemInfo.maxTextureSize) : 1536;
            pixelSize *= Mathf.Min(1, limit / Mathf.Max(1, Mathf.Max(pixelSize.x, pixelSize.y)));
            if (lobbyPortrait)
                pixelSize *= Mathf.Min(1, Mathf.Sqrt(2560f * 1440f / Mathf.Max(1, pixelSize.x * pixelSize.y)));
            int width = Mathf.Max(128, Mathf.CeilToInt(pixelSize.x));
            int height = Mathf.Max(128, Mathf.CeilToInt(pixelSize.y));
            if (!target || width != target.width || height != target.height || !target.IsCreated())
            {
                ReleaseTarget();
                target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) {
                    name = "模型预览", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
                };
                target.antiAliasing = characterStudio != null ? 1 : SystemInfo.GetRenderTextureSupportedMSAASampleCount(
                    new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4 });
                target.Create();
                if (characterStudio != null)
                {
                    portraitHdr = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBHalf) {
                        name = "角色总览 HDR", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
                    };
                    portraitHdr.antiAliasing = SystemInfo.GetRenderTextureSupportedMSAASampleCount(
                        new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGBHalf, 24) { msaaSamples = 4 });
                    portraitHdr.Create();
                }
                image.texture = target;
                if (lobbyPortrait) image.color = Color.white;
                view.targetTexture = portraitHdr ? portraitHdr : target;
                view.aspect = (float)width / height;
                dirty = true;
            }
            if (!dirty && !playing) return;
            if (dirty)
            {
                pivot.localRotation = Quaternion.Euler(angles.y, 0, 0) * Quaternion.Euler(0, angles.x, 0);
                if (lobbyPortrait) FrameLobby();
                else if (characterStudio != null) characterStudio.Frame(view);
                else if (groundShadow) FrameChassis();
                else
                {
                    // Keep even unusually long modules inside the square during free rotation.
                    var right = Quaternion.Inverse(pivot.localRotation) * Vector3.right;
                    var up = Quaternion.Inverse(pivot.localRotation) * Vector3.up;
                    float ProjectedHalfSize(Vector3 axis) =>
                        Mathf.Abs(axis.x) * extents.x + Mathf.Abs(axis.y) * extents.y + Mathf.Abs(axis.z) * extents.z;
                    view.orthographicSize = Mathf.Max(.01f, Mathf.Max(ProjectedHalfSize(right), ProjectedHalfSize(up)) * 1.14f);
                }
                if (archiveFraming && animatedModel) FrameArchive();
                dirty = false;
            }
            studio.SetActive(true);
            try
            {
                SamplePose();
                portraitModel?.UpdateFaceLighting();
                characterStudio?.Light(view);
                RenderPipeline.SubmitRenderRequest(view, new UniversalRenderPipeline.SingleCameraRequest { destination = view.targetTexture });
                if (portraitHdr) characterStudio.Composite(portraitHdr, target);
            }
            finally
            {
                studio.SetActive(false);
            }
        }

        void FrameArchive()
        {
            // Keep the entire neutral silhouette in frame, even when the action travels to one side.
            Quaternion cameraRotation = view.transform.localRotation;
            Quaternion modelToCamera = Quaternion.Inverse(cameraRotation) * pivot.localRotation;
            var bounds = new Bounds(modelToCamera * hullCorners[0], Vector3.zero);
            foreach (var corner in hullCorners) bounds.Encapsulate(modelToCamera * corner);
            if (showSword && previewSword && playing)
                IncludeSwordTravel(ref bounds);
            view.ResetProjectionMatrix();
            view.orthographic = true;
            view.orthographicSize = Mathf.Max(bounds.extents.y, bounds.extents.x / view.aspect) * 1.18f;
            float radius = extents.magnitude;
            view.transform.localPosition = cameraRotation * (bounds.center + Vector3.back * (4 * radius));
            view.nearClipPlane = .1f * radius;
            view.farClipPlane = 8 * radius;
        }

        void FrameLobby()
        {
            // Frame the resting torso and knees, independently of weapon length and idle sway.
            if (playing) playing.SampleAnimation(animatedModel, 0);
            if (head)
            {
                var forward = Vector3.ProjectOnPlane(head.TransformDirection(faceAxis), Vector3.up);
                float yaw = Vector3.SignedAngle(forward, Vector3.back, Vector3.up);
                pivot.localRotation = Quaternion.AngleAxis(Mathf.Clamp(yaw * .8f, -42, 42), Vector3.up) * pivot.localRotation;
            }
            float radius = extents.magnitude;
            float top = head ? head.position.y - pivot.position.y + crownHeight : extents.y;
            float bottom = knee ? knee.position.y - pivot.position.y - .04f : -extents.y;
            float height = Mathf.Max(.1f, top - bottom);
            top += .075f * height;
            view.orthographic = true;
            view.orthographicSize = (top - bottom) * .5f;
            float x = chest ? chest.position.x - pivot.position.x : 0;
            view.transform.localPosition = new Vector3(x, (top + bottom) * .5f, -4 * radius);
        }

        void IncludeSwordTravel(ref Bounds frame)
        {
            // Fit the whole swing at selection time. Following the blade each frame would move the camera.
            var meshes = previewSword.GetComponentsInChildren<MeshFilter>(true);
            var worldToCameraAxes = Quaternion.Inverse(view.transform.rotation);
            int steps = Mathf.Clamp(Mathf.CeilToInt(playing.length * 20), 8, 64);
            for (int step = 0; step <= steps; step++)
            {
                float time = playing.length * step / steps;
                bool visible = time < swordChangeTime ? swordStartsVisible : !swordStartsVisible;
                if (!visible) continue;
                playing.SampleAnimation(animatedModel, time);
                foreach (var part in meshes)
                {
                    if (!part.sharedMesh) continue;
                    Bounds blade = part.sharedMesh.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var local = new Vector3((i & 1) == 0 ? blade.min.x : blade.max.x,
                            (i & 2) == 0 ? blade.min.y : blade.max.y, (i & 4) == 0 ? blade.min.z : blade.max.z);
                        frame.Encapsulate(worldToCameraAxes * (part.transform.TransformPoint(local) - pivot.position));
                    }
                }
            }
            RestorePose();
        }

        void FrameChassis()
        {
            var turn = pivot.localRotation;
            var projected = new Bounds(turn * hullCorners[0], Vector3.zero);
            foreach (var point in hullCorners) projected.Encapsulate(turn * point);
            if (animatedModel)
            {
                float centerX = (turn * portraitCenter).x;
                float halfWidth = Mathf.Max(projected.max.x - centerX, centerX - projected.min.x);
                float cropHeight = Mathf.Max(projected.size.y * .325f, halfWidth * 1.04f / view.aspect) * 1.90f;
                view.orthographicSize = cropHeight * .5f;
                view.transform.localPosition = new Vector3(centerX, projected.max.y - view.orthographicSize,
                    view.transform.localPosition.z);
                return;
            }
            view.orthographicSize = Mathf.Max(.01f, Mathf.Max(projected.extents.x, projected.extents.y) * 1.07f);
            view.transform.localPosition = new Vector3(projected.center.x, projected.center.y, view.transform.localPosition.z);
            Vector2 contact = (turn * feet - projected.center) / (2 * view.orthographicSize);
            groundShadow.anchorMin = groundShadow.anchorMax = Vector2.one * .5f + contact;
            groundShadow.sizeDelta = new Vector2(.48f, .055f) * image.rectTransform.rect.width;
        }

        void ReleaseTarget()
        {
            if (!target) return;
            if (view) view.targetTexture = null;
            if (image) image.texture = null;
            if (portraitHdr)
            {
                portraitHdr.Release();
                Destroy(portraitHdr);
                portraitHdr = null;
            }
            target.Release();
            Destroy(target);
        }

        void OnEnable()
        {
            if (lobbyPortrait)
            {
                if (playing && !double.IsNaN(started)) started += Time.unscaledTimeAsDouble - pausedAt;
            }
            else if (view && HasCharacterPortrait && !covered) StartIdle();
        }

        void OnDisable()
        {
            if (lobbyPortrait) pausedAt = Time.unscaledTimeAsDouble;
            else playing = null;
        }

        void OnDestroy()
        {
            ReleaseTarget();
            characterStudio?.Release();
            if (studio) Destroy(studio);
            assets?.Dispose();
        }
    }
}
