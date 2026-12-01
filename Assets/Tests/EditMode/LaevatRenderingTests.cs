using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Kiva.Tests
{
    public sealed class LaevatRenderingTests
    {
        [Test]
        public void ImportedCostumeUsesTheOriginalOpaqueAndTransparentGroups()
        {
            if (!TestContent.Load<TextAsset>("Laevat/OverviewStudio"))
                Assert.Ignore("The local Laevat rendering pack is not installed.");

            var renderer = TestContent.Load<GameObject>("Laevat/Model").GetComponentInChildren<SkinnedMeshRenderer>();
            var mesh = renderer.sharedMesh;
            var materials = renderer.sharedMaterials;
            Assert.That(mesh.subMeshCount, Is.EqualTo(materials.Length));
            Assert.That(mesh.blendShapeCount, Is.GreaterThan(0));
            foreach (var (name, triangles, queue) in new[] {
                ("Laevat_12", 19059, 2000), ("Laevat_16", 3566, 3000), ("Laevat_17", 7163, 2000)
            })
            {
                var index = Array.FindIndex(materials, m => m.name == name);
                Assert.That(index, Is.GreaterThanOrEqualTo(0), name);
                Assert.That(mesh.GetIndexCount(index), Is.EqualTo(triangles * 3), name);
                Assert.That(materials[index].renderQueue, Is.EqualTo(queue), name);
            }
            var face = materials.Single(m => m.name == "Laevat_00");
            Assert.That(face.GetTexture("_SDFLightmap").name, Is.EqualTo("T_actor_common_female_face_02_SDF"));
        }
    }
}
