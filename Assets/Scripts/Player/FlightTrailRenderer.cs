using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace Kiva.Player
{
    public sealed class FlightTrailRenderer : ScriptableRendererFeature
    {
        [SerializeField] Shader shader;
        Material material;
        TrailPass pass;

        public override void Create()
        {
            CoreUtils.Destroy(material);
            material = shader ? CoreUtils.CreateEngineMaterial(shader) : null;
            pass = new TrailPass(material);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (!material || Time.timeScale == 0) return;
            var camera = renderingData.cameraData.camera;
            if (!camera.TryGetComponent<FlightView>(out var view) || view.ScreenTrail.sqrMagnitude < .00000001f) return;
            pass.SetMotion(view.ScreenTrail, view.LinePhase);
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing) => CoreUtils.Destroy(material);

        sealed class TrailPass : ScriptableRenderPass
        {
            const int LineCount = 12;
            static readonly int Direction = Shader.PropertyToID("_FlightDirection");
            readonly Material material;
            readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
            readonly MaterialPropertyBlock lineProperties = new MaterialPropertyBlock();

            sealed class LinePassData
            {
                public Material material;
                public MaterialPropertyBlock properties;
            }

            public TrailPass(Material material)
            {
                this.material = material;
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
                requiresIntermediateTexture = true;
            }

            public void SetMotion(Vector3 trail, float phase)
            {
                var motion = new Vector4(trail.x, trail.y, trail.z, phase);
                properties.SetVector(Direction, motion);
                lineProperties.SetVector(Direction, motion);
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                var source = resources.activeColorTexture;
                var desc = graph.GetTextureDesc(source);
                desc.name = "Flight trail color";
                desc.clearBuffer = false;
                var destination = graph.CreateTexture(desc);
                var blit = new RenderGraphUtils.BlitMaterialParameters(source, destination, material, 0)
                    { propertyBlock = properties };
                graph.AddBlitPass(blit, passName: "Flight trail");
                using (var lines = graph.AddRasterRenderPass<LinePassData>("Flight speed lines", out var data))
                {
                    data.material = material;
                    data.properties = lineProperties;
                    lines.SetRenderAttachment(destination, 0, AccessFlags.ReadWrite);
                    lines.SetRenderFunc(static (LinePassData draw, RasterGraphContext ctx) =>
                        ctx.cmd.DrawProcedural(Matrix4x4.identity, draw.material, 1, MeshTopology.Triangles,
                            LineCount * 6, 1, draw.properties));
                }
                resources.cameraColor = destination;
            }
        }
    }
}
