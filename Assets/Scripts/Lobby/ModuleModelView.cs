using System.Collections.Generic;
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
        GameObject studio;
        Transform pivot;
        Camera view;
        RenderTexture target;
        Vector3 extents;
        Vector2 angles;
        bool dirty;
        RectTransform groundShadow;
        readonly List<Vector3> hullCorners = new List<Vector3>();
        Vector3 feet;

        public void Show(ModuleDefinition module)
        {
            image = GetComponent<RawImage>();
            image.texture = module.Cover;
            if (module.ModelParts == null || module.ModelParts.Length == 0) return;
            SetUp(module.Title, module.ModelParts, module.ViewAngles);
        }

        public void Show(MechDefinition mech, RectTransform shadow)
        {
            image = GetComponent<RawImage>();
            groundShadow = shadow;
            SetUp(mech.Title, mech.HullMeshes(), mech.ViewAngles);
        }

        void SetUp(string title, IEnumerable<MeshRenderer> parts, Vector2 initialAngles)
        {
            studio = new GameObject(title + "展示摄影棚");
            pivot = new GameObject("模型转轴").transform;
            pivot.SetParent(studio.transform, false);
            var assembly = new GameObject(title).transform;
            assembly.SetParent(pivot, false);
            var layer = LayerMask.NameToLayer("ModulePreview");
            Bounds bounds = default;
            bool hasMesh = false;
            foreach (var part in parts)
            {
                if (!part || !part.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
                // Copy only visible geometry. Gameplay audio and flight behaviours belong to the equipped prefab.
                var copy = new GameObject(part.name, typeof(MeshFilter), typeof(MeshRenderer));
                copy.layer = layer;
                copy.transform.SetParent(assembly, false);
                copy.transform.SetLocalPositionAndRotation(part.transform.position, part.transform.rotation);
                copy.transform.localScale = part.transform.lossyScale;
                copy.GetComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var renderer = copy.GetComponent<MeshRenderer>();
                renderer.sharedMaterials = part.sharedMaterials;
                if (groundShadow)
                {
                    var box = renderer.localBounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var corner = new Vector3((i & 1) == 0 ? box.min.x : box.max.x,
                            (i & 2) == 0 ? box.min.y : box.max.y, (i & 4) == 0 ? box.min.z : box.max.z);
                        hullCorners.Add(copy.transform.TransformPoint(corner));
                    }
                }
                if (hasMesh) bounds.Encapsulate(renderer.bounds);
                else bounds = renderer.bounds;
                hasMesh = true;
            }
            if (!hasMesh) return;
            float radius = Mathf.Max(.01f, bounds.extents.magnitude);
            extents = bounds.extents;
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
            view.allowHDR = false;
            view.useOcclusionCulling = false;
            var data = view.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = data.renderShadows = false;
            data.volumeLayerMask = 0;
            LightPart(new Vector3(-2, 2.8f, -3), Color.white, 12, radius);
            LightPart(new Vector3(2.5f, .6f, -1.5f), new Color(.80f, .89f, 1), 5, radius);
            LightPart(new Vector3(1, 2, 2), new Color(1, .88f, .72f), 9, radius);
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
            if (!view || data.button != PointerEventData.InputButton.Left) return;
            float scale = 220 / Mathf.Max(1, image.rectTransform.rect.width * image.canvas.scaleFactor);
            angles.x -= data.delta.x * scale;
            if (!groundShadow) angles.y = Mathf.Clamp(angles.y + data.delta.y * scale, -75, 75);
            dirty = true;
        }

        void LateUpdate()
        {
            if (!view) return;
            int size = Mathf.Clamp(Mathf.CeilToInt(image.rectTransform.rect.width * image.canvas.scaleFactor), 128, 1536);
            if (!target || size != target.width || !target.IsCreated())
            {
                ReleaseTarget();
                target = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) {
                    name = "模型预览", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
                };
                target.antiAliasing = SystemInfo.GetRenderTextureSupportedMSAASampleCount(
                    new RenderTextureDescriptor(size, size, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4 });
                target.Create();
                image.texture = view.targetTexture = target;
                dirty = true;
            }
            if (!dirty) return;
            pivot.localRotation = Quaternion.Euler(angles.y, 0, 0) * Quaternion.Euler(0, angles.x, 0);
            if (groundShadow) FrameChassis();
            else
            {
                // Keep even unusually long modules inside the square during free rotation.
                var right = Quaternion.Inverse(pivot.localRotation) * Vector3.right;
                var up = Quaternion.Inverse(pivot.localRotation) * Vector3.up;
                float ProjectedHalfSize(Vector3 axis) =>
                    Mathf.Abs(axis.x) * extents.x + Mathf.Abs(axis.y) * extents.y + Mathf.Abs(axis.z) * extents.z;
                view.orthographicSize = Mathf.Max(.01f, Mathf.Max(ProjectedHalfSize(right), ProjectedHalfSize(up)) * 1.14f);
            }
            studio.SetActive(true);
            try
            {
                RenderPipeline.SubmitRenderRequest(view, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
            }
            finally
            {
                studio.SetActive(false);
            }
            dirty = false;
        }

        void FrameChassis()
        {
            var turn = pivot.localRotation;
            var projected = new Bounds(turn * hullCorners[0], Vector3.zero);
            foreach (var point in hullCorners) projected.Encapsulate(turn * point);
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
            target.Release();
            Destroy(target);
        }

        void OnDestroy()
        {
            ReleaseTarget();
            if (studio) Destroy(studio);
        }
    }
}
