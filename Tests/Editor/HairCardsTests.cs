using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace PapaNov.Humagen.Tests
{
    public sealed class HairCardsTests
    {
        static CharacterPreset Make(HairStyle hair, BeardStyle beard, DetailProfile detail, string[] outfit = null)
        {
            var preset = CharacterPreset.Example(1);
            preset.build.Sex = 0;
            ref var face = ref preset.build.Face;
            face.hair = hair;
            face.beard = beard;
            preset.detail = detail;
            if (outfit != null) preset.outfit = outfit;
            return CharacterPreset.FromJson(preset.ToJson());
        }

        static Transform HeadBone(Figure figure) => figure.Joints[4];

        static MeshRenderer HairRenderer(Figure figure)
        {
            var hair = figure.Root.GetComponentsInChildren<MeshRenderer>(true)
                .FirstOrDefault(r => r.name == "Hair");
            Assert.NotNull(hair, "The rigid hair renderer is missing");
            Assert.AreSame(HeadBone(figure), hair.transform.parent, "Hair is not directly under the Head bone");
            Assert.AreEqual(Vector3.zero, hair.transform.localPosition);
            Assert.AreEqual(Quaternion.identity, hair.transform.localRotation);
            Assert.AreEqual(Vector3.one, hair.transform.localScale);
            var filter = hair.GetComponent<MeshFilter>();
            Assert.NotNull(filter);
            Assert.NotNull(filter.sharedMesh);
            return hair;
        }

        static SkinnedMeshRenderer FaceRenderer(Figure figure)
        {
            var face = figure.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .FirstOrDefault(r => r.sharedMaterial != null && r.sharedMaterial.shader.name == "Humagen/Face");
            Assert.NotNull(face, "The skinned Face renderer is missing");
            return face;
        }

        static int NeckSkinVerts(SkinnedMeshRenderer face)
        {
            int count = 0;
            var weights = face.sharedMesh.boneWeights;
            for (int i = 0; i < weights.Length; i++)
            {
                var w = weights[i];
                if (w.boneIndex0 == 3 || w.boneIndex1 == 3) count++;
            }
            return count;
        }

        [Test]
        public void RigidHairMesh_Under65k_UInt16_40ByteStride_AllStylesAndBeards()
        {
            foreach (HairStyle hair in Enum.GetValues(typeof(HairStyle)))
            foreach (BeardStyle beard in Enum.GetValues(typeof(BeardStyle)))
            foreach (DetailProfile detail in Enum.GetValues(typeof(DetailProfile)))
            {
                using var figure = Make(hair, beard, detail).Create();
                var hairRenderer = HairRenderer(figure);
                var mesh = hairRenderer.GetComponent<MeshFilter>().sharedMesh;
                string where = hair + "/" + beard + "/" + detail;
                Assert.Greater(mesh.vertexCount, 0, where);
                Assert.Less(mesh.vertexCount, 65000, where);
                Assert.AreEqual(IndexFormat.UInt16, mesh.indexFormat, where);
                Assert.AreEqual(40, mesh.GetVertexBufferStride(0), where);
                foreach (var p in mesh.vertices)
                    Assert.IsTrue(float.IsFinite(p.x) && float.IsFinite(p.y) && float.IsFinite(p.z) && p.sqrMagnitude < 16, where + " at " + p);
            }
        }

        [Test]
        public void HairCards_AreDeterministicBySeed()
        {
            var preset = Make(HairStyle.Quiff, BeardStyle.Full, DetailProfile.Portrait);
            using var first = preset.Create();
            using var second = preset.Create();
            var hairA = HairRenderer(first).GetComponent<MeshFilter>().sharedMesh;
            var hairB = HairRenderer(second).GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual(hairA.vertexCount, hairB.vertexCount);
            CollectionAssert.AreEqual(hairA.vertices, hairB.vertices);
            CollectionAssert.AreEqual(hairA.GetIndices(0), hairB.GetIndices(0));
            var faceA = FaceRenderer(first).sharedMesh;
            var faceB = FaceRenderer(second).sharedMesh;
            Assert.AreEqual(faceA.vertexCount, faceB.vertexCount);
            CollectionAssert.AreEqual(faceA.vertices, faceB.vertices);
            CollectionAssert.AreEqual(faceA.GetIndices(0), faceB.GetIndices(0));
        }

        [Test]
        public void AllHairstylesAndBeards_HaveHairAndBeardGeometry()
        {
            foreach (HairStyle hair in Enum.GetValues(typeof(HairStyle)))
            {
                using var figure = Make(hair, BeardStyle.Shaved, DetailProfile.Scene).Create();
                Assert.Greater(HairRenderer(figure).GetComponent<MeshFilter>().sharedMesh.vertexCount, 0, hair.ToString());
            }
            int Total(Figure figure) => HairRenderer(figure).GetComponent<MeshFilter>().sharedMesh.vertexCount
                + FaceRenderer(figure).sharedMesh.vertexCount;
            int shaved, stubble, moustache, full;
            using (var figure = Make(HairStyle.Crop, BeardStyle.Shaved, DetailProfile.Scene).Create()) shaved = Total(figure);
            using (var figure = Make(HairStyle.Crop, BeardStyle.Stubble, DetailProfile.Scene).Create()) stubble = Total(figure);
            using (var figure = Make(HairStyle.Crop, BeardStyle.Moustache, DetailProfile.Scene).Create()) moustache = Total(figure);
            using (var figure = Make(HairStyle.Crop, BeardStyle.Full, DetailProfile.Scene).Create()) full = Total(figure);
            Assert.Greater(stubble, shaved);
            Assert.Greater(moustache, shaved);
            Assert.Greater(full, shaved);
            int shavedNeck, fullNeck;
            using (var figure = Make(HairStyle.Crop, BeardStyle.Shaved, DetailProfile.Scene).Create()) shavedNeck = NeckSkinVerts(FaceRenderer(figure));
            using (var figure = Make(HairStyle.Crop, BeardStyle.Full, DetailProfile.Scene).Create()) fullNeck = NeckSkinVerts(FaceRenderer(figure));
            Assert.Greater(fullNeck, shavedNeck);
            int sceneHair, portraitHair;
            using (var figure = Make(HairStyle.Curls, BeardStyle.Full, DetailProfile.Scene).Create())
                sceneHair = HairRenderer(figure).GetComponent<MeshFilter>().sharedMesh.vertexCount;
            using (var figure = Make(HairStyle.Curls, BeardStyle.Full, DetailProfile.Portrait).Create())
                portraitHair = HairRenderer(figure).GetComponent<MeshFilter>().sharedMesh.vertexCount;
            Assert.Greater(portraitHair, sceneHair);
            // The cap builds with the headwear outfit without errors.
            Assert.DoesNotThrow(() => {
                using var figure = Make(HairStyle.Crop, BeardStyle.Shaved, DetailProfile.Scene,
                    new[] { "crew-cap", "shore-tee", "cargo-shorts", "deck-shoes" }).Create();
                Assert.Greater(HairRenderer(figure).GetComponent<MeshFilter>().sharedMesh.vertexCount, 0);
            });
        }

        [Test]
        public void BlinkAndPonytailHeadSpaceTailOffset()
        {
            var preset = Make(HairStyle.Ponytail, BeardStyle.Shaved, DetailProfile.Scene);
            using var actor = preset.Create();
            var face = FaceRenderer(actor);
            Assert.Greater(face.sharedMesh.blendShapeCount, 0);
            Assert.AreEqual("Humagen.Blink", face.sharedMesh.GetBlendShapeName(0));
            var hairMaterial = HairRenderer(actor).sharedMaterial;
            Assert.AreEqual(Vector4.zero, hairMaterial.GetVector("_HeadCentre"));
            Assert.AreEqual(new Vector4(1, 0, 0, 0), hairMaterial.GetVector("_EyeRight"));
            Assert.AreEqual(new Vector4(0, 1, 0, 0), hairMaterial.GetVector("_EyeUp"));
            float peak = 0;
            for (int tick = 0; tick <= 120; tick++)
            {
                actor.Root.localRotation = Quaternion.Euler(0, 45 * (1 - Mathf.Cos(tick * Mathf.PI / 60)), 0);
                actor.AnimateFace(1f / 60);
                peak = Mathf.Max(peak, hairMaterial.GetVector("_TailOffset").magnitude);
            }
            Assert.Greater(peak, 0.005f, "The ponytail spring did not move the hair material");
        }
    }
}
