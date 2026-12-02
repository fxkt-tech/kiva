using System;
using NUnit.Framework;
using UnityEngine;

namespace Kiva.Tests
{
    public sealed class MifuRenderingTests
    {
        [Test]
        public void CoatHairAndEyesUseTheirAuthoredLayers()
        {
            var model = TestContent.Load<GameObject>("Mifu/Model");
            if (!model) Assert.Ignore("The local Mifu pack is not installed.");
            var renderer = model.GetComponentInChildren<SkinnedMeshRenderer>();
            var mesh = renderer.sharedMesh;
            var materials = renderer.sharedMaterials;
            int Slot(string name) => Array.FindIndex(materials, m => m.name == name);
            Assert.That(mesh.subMeshCount, Is.EqualTo(materials.Length));

            var coat = materials[Slot("Mifu_12")];
            Assert.That(mesh.GetIndexCount(Slot("Mifu_12")), Is.EqualTo(213 * 3));
            Assert.That(coat.renderQueue, Is.EqualTo(3000));
            Assert.That(coat.IsKeywordEnabled("_CLOTH_CLEARCOAT"), Is.True);
            Assert.That(coat.GetTexture("_ClearCoatMask").name, Is.EqualTo("T_actor_mifu_cloth_01_M"));
            Assert.That(coat.GetTexture("_SpecRampMap").name, Is.EqualTo("T_actor_yvonne_cloth_04_RS"));
            Assert.That(coat.GetTexture("_CharacterReflection"), Is.InstanceOf<Cubemap>());
            Assert.That(materials[Slot("Mifu_10")].GetFloat("_EmissionBrightness"), Is.Zero);
            Assert.That(materials[Slot("Mifu_11")].GetFloat("_EmissionBrightness"), Is.GreaterThan(0));

            Assert.That(mesh.GetTriangles(Slot("Mifu_16")), Is.EqualTo(mesh.GetTriangles(Slot("Mifu_07"))));
            Assert.That(mesh.GetTriangles(Slot("Mifu_15")), Is.EqualTo(mesh.GetTriangles(Slot("Mifu_04"))));
            Assert.That(materials[Slot("Mifu_13")].GetFloat("_Transparent"), Is.EqualTo(1));
            Assert.That(materials[Slot("Mifu_13")].GetFloat("_Cull"), Is.Zero);
            Assert.That(mesh.GetIndexCount(Slot("Mifu_14")), Is.Zero);
        }
    }
}
