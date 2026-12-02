using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;

namespace Kiva.EditorTools
{
    // Apply the original material groups to the existing skinned mesh during FBX import.
    // Vertex streams, blend shapes and the bone palette stay on the original mesh asset.
    sealed class CharacterMaterialLayoutImporter : AssetPostprocessor
    {
        const string Prefix = "kiva-material-layout:";

        [Serializable] sealed class Layer { public string source, material; }
        [Serializable] sealed class Layout
        {
            public string sourceMaterial, indexHash, triangleGroups;
            public string[] materials, hidden;
            public Layer[] layers;
        }

        void OnPostprocessModel(GameObject model)
        {
            var setting = assetImporter.userData;
            if (string.IsNullOrEmpty(setting) || !setting.StartsWith(Prefix, StringComparison.Ordinal)) return;
            var layoutPath = setting.Substring(Prefix.Length);
            context.DependsOnSourceAsset(layoutPath);
            var layout = JsonUtility.FromJson<Layout>(File.ReadAllText(layoutPath));
            var renderer = model.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Single(r => r.sharedMaterials.Any(m => m && m.name == layout.sourceMaterial));
            var mesh = renderer.sharedMesh;
            var materials = renderer.sharedMaterials.ToList();
            int Slot(string name) => materials.FindIndex(m => m && m.name == name);
            var source = Slot(layout.sourceMaterial);
            var triangles = mesh.GetTriangles(source);
            var groups = Convert.FromBase64String(layout.triangleGroups);
            var bytes = new byte[triangles.Length * sizeof(int)];
            Buffer.BlockCopy(triangles, 0, bytes, 0, bytes.Length);
            using var sha = SHA256.Create();
            if (groups.Length * 3 != triangles.Length || Convert.ToBase64String(sha.ComputeHash(bytes)) != layout.indexHash)
                throw new InvalidDataException("Character material layout does not match the triangle order in " + assetPath);

            var partitions = layout.materials.Select(_ => new List<int>()).ToArray();
            for (int face = 0; face < groups.Length; face++)
            {
                var part = partitions[groups[face]];
                int corner = face * 3;
                part.Add(triangles[corner]);
                part.Add(triangles[corner + 1]);
                part.Add(triangles[corner + 2]);
            }

            int Append(string name)
            {
                var path = Path.GetDirectoryName(assetPath).Replace('\\', '/') + "/Materials/" + name + ".mat";
                context.DependsOnArtifact(path);
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!material) throw new InvalidDataException("Missing character material " + path);
                var slot = materials.Count;
                materials.Add(material);
                mesh.subMeshCount = materials.Count;
                return slot;
            }

            mesh.SetTriangles(partitions[0], source, false);
            for (int i = 1; i < partitions.Length; i++)
            {
                var name = layout.materials[i];
                var slot = Slot(name);
                if (slot < 0) slot = Append(name);
                else partitions[i].AddRange(mesh.GetTriangles(slot));
                mesh.SetTriangles(partitions[i], slot, false);
            }
            foreach (var layer in layout.layers)
                mesh.SetTriangles(mesh.GetTriangles(Slot(layer.source)), Append(layer.material), false);
            foreach (var name in layout.hidden)
                mesh.SetTriangles(Array.Empty<int>(), Slot(name), false);
            renderer.sharedMaterials = materials.ToArray();
        }
    }
}
