using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace PapaNov.Humagen.Tests
{
    public sealed class GarmentTemplateTests
    {
        static Vector3[] HeadVertices(Figure actor, bool hair) => hair
            ? actor.Root.GetComponentsInChildren<MeshFilter>().Single(m => m.name == "Hair").sharedMesh.vertices
            : actor.Root.GetComponentsInChildren<SkinnedMeshRenderer>().Single(m => m.name == "Face").sharedMesh.vertices;

        static void AssertTemplateHit(Figure a, Figure b)
        {
            Assert.AreNotEqual(a.BuildKey, b.BuildKey);
            Assert.AreNotSame(a.Kit, b.Kit);
            for (int i = 0; i < a.Kit.meshes.Length; i++)
            {
                var mesh = a.Kit.meshes[i];
                if (!mesh) continue;
                var other = b.Kit.meshes[i];
                Assert.AreNotSame(mesh, other);
                Assert.IsTrue(mesh.vertices.SequenceEqual(other.vertices));
                Assert.IsTrue(mesh.colors32.SequenceEqual(other.colors32));
            }

            // A fresh draft allocates its own rest arrays, even for identical cuts.
            Assert.IsNotEmpty(a.Kit.pieces);
            Assert.AreEqual(a.Kit.pieces.Count, b.Kit.pieces.Count);
            for (int i = 0; i < a.Kit.pieces.Count; i++)
            {
                var piece = a.Kit.pieces[i];
                Assert.NotNull(piece.rest);
                Assert.AreSame(piece.rest, b.Kit.pieces[i].rest, piece.def.id);
            }
        }

        [TestCase(nameof(FaceSpec.hairline), true)]
        [TestCase(nameof(FaceSpec.templeRecession), true)]
        [TestCase(nameof(FaceSpec.hairVolume), true)]
        [TestCase(nameof(FaceSpec.browThickness), false)]
        [TestCase(nameof(FaceSpec.browPeak), false)]
        [TestCase(nameof(FaceSpec.lidSkew), false)]
        public void HeadEditReusesCutAndMatchesSetFace(string key, bool hair)
        {
            var preset = CharacterPreset.Example(0);
            preset.build.Face.hair = HairStyle.Quiff;
            var edit = preset;
            var axis = FaceSpec.Groups.SelectMany(g => g.controls).Single(c => c.key == key);
            axis.read(ref edit.build.Face) = .5f;
            using var first = preset.Create();
            var kit = first.Kit;
            var before = HeadVertices(first, hair);
            using var next = edit.Create();
            Assert.AreEqual(edit.build.Serialize() + "|mh", next.BuildKey);
            Assert.AreEqual(edit.build.FittedFace(), next.Rig.Dims.Face);
            Assert.IsFalse(before.SequenceEqual(HeadVertices(next, hair)));
            Assert.IsTrue(edit.TryUpdateFace(first, preset));
            Assert.AreSame(kit, first.Kit);
            Assert.AreEqual(first.CurrentFace, next.CurrentFace);
            Assert.IsTrue(HeadVertices(first, true).SequenceEqual(HeadVertices(next, true)));
            Assert.IsTrue(HeadVertices(first, false).SequenceEqual(HeadVertices(next, false)));
            AssertTemplateHit(first, next);
        }

        [TestCase(DetailProfile.Scene)]
        [TestCase(DetailProfile.Portrait)]
        public void CapAndVestKeepLiveMeshesIsolated(DetailProfile detail)
        {
            var preset = CharacterPreset.Example(1);
            preset.outfit = Wardrobe.Standard;
            preset.detail = detail;
            preset.build.Face.hair = HairStyle.Crop;
            using var first = preset.Create();
            var edit = preset;
            edit.build.Face.hairline = -.5f;
            edit.build.Face.templeRecession = .5f;
            edit.build.Face.hairVolume = .5f;
            edit.build.Face.browThickness = -.5f;
            edit.build.Face.browPeak = .5f;
            edit.build.Face.lidSkew = -.5f;
            using var next = edit.Create();
            AssertTemplateHit(first, next);

            var other = edit;
            other.detail = detail == DetailProfile.Scene ? DetailProfile.Portrait : DetailProfile.Scene;
            using var alternate = other.Create();
            Assert.AreNotSame(next.Kit, alternate.Kit);
            Assert.IsFalse(other.TryUpdateFace(next, edit));
            var mesh = next.Kit.meshes[0];
            var points = mesh.vertices;
            var piece = next.Kit.pieces.First(p => p.group == 0);
            int index = piece.vertex;
            var original = points[index];
            points[index] += Vector3.up;
            mesh.vertices = points;
            Assert.AreEqual(original, first.Kit.meshes[0].vertices[index]);
            Wardrobe.Rebuild(next, piece.def.id);
            Assert.AreEqual(original, mesh.vertices[index]);

            var withoutCap = edit.outfit.Where(id => id != "crew-cap").ToArray();
            Wardrobe.Dress(next, withoutCap);
            Assert.IsTrue(first.Kit.outfit.Has(Slot.Headwear));
            Assert.IsFalse(next.Kit.outfit.Has(Slot.Headwear));
            Assert.AreNotSame(first.Kit.pieces[0].rest, next.Kit.pieces[0].rest);
            Assert.AreEqual(edit.build.FittedFace(), next.CurrentFace);
            Wardrobe.Dress(next, edit.outfit);
            AssertTemplateHit(first, next);
        }

        [Test]
        public void HeadEditDoesNotHideOtherDifferences()
        {
            var preset = CharacterPreset.Example(0);
            using var first = preset.Create();
            var edit = preset;
            edit.build.Face.browPeak = -.5f;

            void Miss(CharacterPreset changed)
            {
                using var next = changed.Create();
                Assert.AreNotSame(first.Kit.pieces[0].rest, next.Kit.pieces[0].rest);
            }

            var body = edit;
            body.build.Delta[Measure.Shoulders] = .05f;
            Miss(body);
            var pigment = edit;
            pigment.build.Face.skinRGB ^= 0x010101;
            Miss(pigment);
            var otherFace = edit;
            otherFace.build.Face.browAngle = .75f;
            Miss(otherFace);
            var outfit = edit;
            outfit.outfit = new[] { "pier-polo", "cargo-shorts", "deck-shoes" };
            Miss(outfit);
        }

        [Test]
        public void EvictionLeavesLiveCopiesValidAndNewDraftReusable()
        {
            var preset = CharacterPreset.Example(0);
            using var first = preset.Create();
            var cut = first.Kit.pieces[0].rest;
            var edit = preset;
            edit.build.Face.lidSkew = .5f;
            // Fill all ten slots with distinct pigments while first remains live.
            for (int i = 1; i <= 10; i++)
            {
                var tone = edit;
                tone.build.Face.skinRGB ^= i;
                using var different = tone.Create();
                Assert.AreNotSame(cut, different.Kit.pieces[0].rest);
            }
            using var rebuilt = edit.Create();
            Assert.AreNotSame(cut, rebuilt.Kit.pieces[0].rest);
            Assert.IsTrue(first.Kit.meshes[0].vertices.SequenceEqual(rebuilt.Kit.meshes[0].vertices));
            Assert.IsTrue(first.Kit.meshes[0].colors32.SequenceEqual(rebuilt.Kit.meshes[0].colors32));
            edit.build.Face.hairVolume = -.5f;
            using var hit = edit.Create();
            AssertTemplateHit(rebuilt, hit);
        }
    }
}
