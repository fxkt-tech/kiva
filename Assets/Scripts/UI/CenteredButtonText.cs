using UnityEngine;
using UnityEngine.UI;

namespace Kiva.UI
{
    // Font line boxes include space above and below the ink. Center the visible single line.
    public sealed class CenteredButtonText : BaseMeshEffect
    {
        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || mesh.currentVertCount == 0) return;
            UIVertex vertex = default;
            float low = float.PositiveInfinity, high = float.NegativeInfinity;
            for (int i = 0; i + 3 < mesh.currentVertCount; i += 4)
            {
                mesh.PopulateUIVertex(ref vertex, i);
                // Spaces have no geometry and must not influence the visible bounds.
                float top = vertex.position.y;
                mesh.PopulateUIVertex(ref vertex, i + 2);
                float bottom = vertex.position.y;
                if (Mathf.Approximately(top, bottom)) continue;
                low = Mathf.Min(low, Mathf.Min(bottom, top));
                high = Mathf.Max(high, Mathf.Max(bottom, top));
            }
            if (high < low) return;
            float offset = graphic.GetPixelAdjustedRect().center.y - (low + high) * .5f;
            float density = graphic.canvas.scaleFactor;
            offset = Mathf.Round(offset * density) / density;
            for (int i = 0; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref vertex, i);
                vertex.position.y += offset;
                mesh.SetUIVertex(vertex, i);
            }
        }
    }
}
