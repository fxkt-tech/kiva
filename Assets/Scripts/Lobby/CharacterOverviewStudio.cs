using System;
using UnityEngine;
using Kiva.Core;

namespace Kiva.Lobby
{
    // The exported charinfo rig is in character space; the UI lays its portrait out independently.
    [Serializable]
    internal sealed class CharacterOverviewStudio
    {
        [Serializable]
        struct Lamp
        {
            public Vector3 position, axis;
            public Color color;
            public float intensity, range, coneCosine;
            public int kind;
            public bool followsHead;
        }

        [SerializeField] Vector3 cameraPosition, lookAt;
        [SerializeField] float fieldOfView, nearClip, farClip, portraitOffsetY;
        [SerializeField] Vector2 keyAngles;
        [SerializeField] float keyIntensity, ambientIntensity, shadowIntensity, rangeBias, indirectSpecular;
        [SerializeField] Color skinKey, surfaceShadow, skinShadow;
        [SerializeField] float saturation, shadowLift, bloomThreshold, bloomIntensity, bloomScatter;
        [SerializeField] Lamp[] lights;

        readonly MaterialPropertyBlock block = new();
        Transform model, head;
        SkinnedMeshRenderer[] skins;
        Vector3[] headOffsets;
        Vector4[] positions, colors, axes;
        Material grade;

        public static CharacterOverviewStudio Load(TextAsset source, Transform root, bool dawn = false)
        {
            if (!source) return null;
            var studio = JsonUtility.FromJson<CharacterOverviewStudio>(source.text);
            if (dawn)
            {
                studio.keyAngles = new Vector2(10, 64);
                studio.keyIntensity = 1.12f;
                studio.skinKey = new Color(1f, .89f, .75f);
                studio.skinShadow = new Color(.84f, .85f, .96f);
                studio.surfaceShadow = new Color(.68f, .77f, 1f);
                studio.ambientIntensity = .61f;
                studio.bloomIntensity *= .55f;
                foreach (ref var lamp in studio.lights.AsSpan()) lamp.intensity *= .35f;
            }
            studio.model = root;
            studio.skins = root.GetComponentsInChildren<SkinnedMeshRenderer>();
            studio.head = Array.Find(root.GetComponentsInChildren<Transform>(), t => t.name == "頭");
            var count = studio.lights.Length;
            studio.positions = new Vector4[count];
            studio.colors = new Vector4[count];
            studio.axes = new Vector4[count];
            studio.headOffsets = new Vector3[count];
            for (int i = 0; i < count; ++i)
            {
                var lamp = studio.lights[i];
                var color = lamp.color * lamp.intensity;
                studio.colors[i] = new Vector4(color.r, color.g, color.b, lamp.kind);
                studio.axes[i] = new Vector4(lamp.axis.x, lamp.axis.y, lamp.axis.z, lamp.coneCosine);
                if (lamp.followsHead && studio.head)
                    studio.headOffsets[i] = studio.head.InverseTransformPoint(root.TransformPoint(lamp.position));
            }
            var shader = GameAssets.Get<Shader>("UI/CharacterOverviewGrade");
            studio.grade = new Material(shader);
            studio.grade.SetVector("_Grade", new Vector4(1 + studio.saturation / 100, studio.shadowLift,
                studio.bloomThreshold, studio.bloomIntensity));
            studio.grade.SetFloat("_Scatter", studio.bloomScatter);
            return studio;
        }

        public void Frame(Camera view)
        {
            view.orthographic = false;
            view.fieldOfView = fieldOfView;
            view.nearClipPlane = nearClip;
            view.farClipPlane = farClip;
            view.transform.position = model.TransformPoint(cameraPosition);
            view.transform.rotation = Quaternion.LookRotation(model.TransformPoint(lookAt) - view.transform.position, model.up);
            if (portraitOffsetY != 0)
            {
                view.ResetProjectionMatrix();
                var projection = view.projectionMatrix;
                projection.m12 -= 2 * portraitOffsetY;
                view.projectionMatrix = projection;
            }
        }

        public void Light(Camera view)
        {
            var key = view.transform.rotation * Quaternion.Euler(keyAngles.x, keyAngles.y, 0) * Vector3.back;
            for (int i = 0; i < lights.Length; i++)
            {
                var lamp = lights[i];
                var p = lamp.followsHead && head ? model.InverseTransformPoint(head.TransformPoint(headOffsets[i])) : lamp.position;
                positions[i] = new Vector4(p.x, p.y, p.z, 1 / (lamp.range * lamp.range));
            }
            foreach (var skin in skins)
            {
                skin.GetPropertyBlock(block);
                block.SetVector("_OverviewKey", new Vector4(key.x, key.y, key.z, keyIntensity));
                block.SetVector("_OverviewEnvironment", new Vector4(ambientIntensity, shadowIntensity, rangeBias, indirectSpecular));
                block.SetVector("_OverviewSkinColor", skinKey);
                block.SetVector("_OverviewSkinShadow", skinShadow);
                block.SetVector("_OverviewShadow", surfaceShadow);
                block.SetMatrix("_OverviewWorldToModel", model.worldToLocalMatrix);
                block.SetInt("_OverviewLightCount", lights.Length);
                block.SetVectorArray("_OverviewLights", positions);
                block.SetVectorArray("_OverviewColors", colors);
                block.SetVectorArray("_OverviewLightAxes", axes);
                skin.SetPropertyBlock(block);
            }
        }

        public void Composite(RenderTexture hdr, RenderTexture output)
        {
            var previous = RenderTexture.active;
            var bloom = RenderTexture.GetTemporary(Mathf.Max(1, hdr.width / 4), Mathf.Max(1, hdr.height / 4), 0,
                RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            try
            {
                bloom.filterMode = FilterMode.Bilinear;
                Graphics.Blit(hdr, bloom, grade, 0);
                grade.SetTexture("_Bloom", bloom);
                Graphics.Blit(hdr, output, grade, 1);
            }
            finally
            {
                grade.SetTexture("_Bloom", null);
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(bloom);
            }
        }

        public void Release() => UnityEngine.Object.Destroy(grade);
    }
}
