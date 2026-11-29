using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Kiva.Core
{
    // Graphics options change a runtime copy of the pipeline asset, so play mode in the editor
    // never writes player choices back into the project's URP asset.
    public static class RenderQuality
    {
        static UniversalRenderPipelineAsset runtimeCopy;
        static RenderPipelineAsset previousOverride;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            runtimeCopy = null;
            previousOverride = null;
        }

        public static void SetMainLightShadowResolution(int resolution)
        {
            var pipeline = RuntimePipeline();
            if (pipeline) pipeline.mainLightShadowmapResolution = resolution;
        }

        static UniversalRenderPipelineAsset RuntimePipeline()
        {
            if (runtimeCopy) return runtimeCopy;
            if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset source) return null;
            previousOverride = QualitySettings.renderPipeline;
            runtimeCopy = Object.Instantiate(source);
            runtimeCopy.name = source.name + " (Runtime)";
            runtimeCopy.hideFlags = HideFlags.DontSave;
            QualitySettings.renderPipeline = runtimeCopy;
            Application.quitting += Restore;
            return runtimeCopy;
        }

        // Leaving play mode also raises quitting. Hand the project its own asset back.
        static void Restore()
        {
            Application.quitting -= Restore;
            if (!runtimeCopy) return;
            QualitySettings.renderPipeline = previousOverride;
            Object.Destroy(runtimeCopy);
            runtimeCopy = null;
        }
    }
}
