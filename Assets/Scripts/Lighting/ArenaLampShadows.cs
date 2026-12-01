using UnityEngine;
using UnityEngine.Rendering;
using Kiva.Workshop;

namespace Kiva.Lighting
{
    public sealed class ArenaLampShadows : MonoBehaviour
    {
        [Tooltip("阴影预算按观察相机分配，关卡里的灯都在这个布局下面。")]
        [SerializeField] WorkshopLayout layout;
        (Light light, LightShadows mode, float strength)[] lamps;

        void OnEnable()
        {
            var lights = layout.GetComponentsInChildren<Light>();
            lamps = new (Light, LightShadows, float)[lights.Length];
            for (int i = 0; i < lights.Length; i++)
                lamps[i] = (lights[i], lights[i].shadows, lights[i].shadowStrength);
            RenderPipelineManager.beginCameraRendering += UpdateShadows;
        }

        void UpdateShadows(ScriptableRenderContext context, Camera camera)
        {
            // Each point shadow takes six atlas tiles. Select from the observing camera
            // so a distant portal also renders the shadows near its own exit.
            var eye = camera.transform.position;
            foreach (var lamp in lamps)
            {
                float distanceSquared = (lamp.light.transform.position - eye).sqrMagnitude;
                float fade = Mathf.InverseLerp(26f * 26f, 18f * 18f, distanceSquared);
                var mode = fade > 0 ? lamp.mode : LightShadows.None;
                if (lamp.light.shadows != mode) lamp.light.shadows = mode;
                float strength = Mathf.SmoothStep(0, lamp.strength, fade);
                if (mode != LightShadows.None && !Mathf.Approximately(lamp.light.shadowStrength, strength))
                    lamp.light.shadowStrength = strength;
            }
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= UpdateShadows;
            foreach (var lamp in lamps)
            {
                if (!lamp.light) continue;
                lamp.light.shadows = lamp.mode;
                lamp.light.shadowStrength = lamp.strength;
            }
        }
    }
}
