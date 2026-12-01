using System.Collections.Generic;
using UnityEngine;

namespace Kiva.Workshop
{
    // Six editable surfaces, in grid-neighbour order (left, right, bottom, top, back, front).
    public sealed class WorkshopBlock : MonoBehaviour
    {
        [Tooltip("六个面，按左、右、下、上、后、前的顺序排列。")]
        [SerializeField] MeshRenderer[] surfaces;
        [Tooltip("白面、岩石、金属、水晶、水和玻璃的材质。")]
        [SerializeField] Material plaster, rock, metal, crystal, water, glass;
        [Tooltip("六个面各自的材质，按上面的面顺序编码。")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("white")] BlockFaces faces;
        public BlockFaces Faces => faces;

        public void SetFaces(BlockFaces value)
        {
            faces = value;
            for (int i = 0; i < surfaces.Length; i++)
                surfaces[i].sharedMaterial = faces.At(i) switch
                {
                    SurfaceKind.Plaster => plaster,
                    SurfaceKind.Metal => metal,
                    SurfaceKind.Crystal => crystal,
                    SurfaceKind.Water => water,
                    SurfaceKind.Glass => glass,
                    _ => rock
                };
        }

        public void HideInternalFaces(BoundsInt bounds, Dictionary<Vector3Int, BlockFaces> occupied)
        {
            for (int side = 0; side < surfaces.Length; side++)
            {
                int axis = side / 2;
                var first = bounds.min;
                var size = bounds.size;
                if ((side & 1) != 0) first[axis] += size[axis] - 1;
                size[axis] = 1;
                var neighbours = new BoundsInt(first + PaperTerrain.Neighbour(side), size);
                bool hidden = true;
                foreach (var cell in neighbours.allPositionsWithin)
                {
                    if (occupied.TryGetValue(cell, out var neighbour))
                    {
                        var opposite = neighbour.At(side ^ 1);
                        if (!opposite.IsTransparent() || opposite == faces.At(side)) continue;
                    }
                    hidden = false;
                    break;
                }
                surfaces[side].forceRenderingOff = hidden;
            }
        }

        public void AnchorMovingTexture()
        {
            var properties = new MaterialPropertyBlock();
            properties.SetFloat("_LocalMapping", 1f);
            foreach (var surface in surfaces) surface.SetPropertyBlock(properties);
        }

        // Edited blocks outside the shared grid still use their six visible faces for physics.
        public void BuildIndividualFaces(Transform parent)
        {
            for (int i = 0; i < surfaces.Length; i++)
            {
                var side = surfaces[i].transform;
                var right = side.TransformVector(Vector3.right);
                var up = side.TransformVector(Vector3.up);
                var face = new GameObject(side.name).AddComponent<WorkshopFace>();
                face.transform.SetParent(parent, false);
                face.transform.SetPositionAndRotation(side.position, Quaternion.LookRotation(Vector3.Cross(up, right), up));
                var size = new Vector2(right.magnitude, up.magnitude);
                face.Build(new Rect(-size * .5f, size), faces.At(i));
            }
        }

    }
}
