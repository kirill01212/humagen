using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace PapaNov.Humagen.Tests
{
    public sealed class ClassicHairTests
    {
        static Mesh Hair(Figure actor) => actor.Root.GetComponentsInChildren<MeshFilter>(true)
            .Single(filter => filter.name == "Hair").sharedMesh;

        static List<Vector4> Cards(Mesh mesh)
        {
            var result = new List<Vector4>(mesh.vertexCount);
            mesh.GetUVs(0, result);
            return result;
        }

        // Example(0), no beard. Counts from the unmodified 1.3.0 release,
        // including the shell and the loose part of the ponytail.
        [TestCase(DetailProfile.Scene, false, new[] { 2306, 1696, 1766, 1697 },
            new[] { 22183, 16611, 17975, 18979 }, new[] { 17759, 13405, 14654, 15798 })]
        [TestCase(DetailProfile.Portrait, false, new[] { 3624, 4116, 3731, 3889 },
            new[] { 34911, 40397, 41083, 40065 }, new[] { 27851, 32351, 33832, 32500 })]
        [TestCase(DetailProfile.Scene, true, new[] { 78, 48, 96, 265 },
            new[] { 780, 480, 960, 5062 }, new[] { 624, 384, 768, 4532 })]
        [TestCase(DetailProfile.Portrait, true, new[] { 102, 102, 189, 327 },
            new[] { 1020, 1020, 1890, 5660 }, new[] { 816, 816, 1512, 5006 })]
        public void OriginalPatternsKeepTheirCardAndMeshCounts(DetailProfile profile, bool cap,
            int[] cards, int[] vertices, int[] triangles)
        {
            var preset = CharacterPreset.Example(0);
            // The example palette changed after 1.3.0. The original generator
            // also uses hairRGB in the random seed of every lock.
            preset.build.Face.hairRGB = 0x271c22;
            preset.detail = profile;
            if (cap) preset.outfit = preset.outfit.Concat(new[] { "crew-cap" }).ToArray();
            preset.build.Face.beard = BeardStyle.Shaved;
            using var actor = preset.Create();
            for (int i = 0; i < cards.Length; ++i)
            {
                var face = preset.build.Face;
                face.hair = (HairStyle)i;
                actor.SetFace(face);
                Mesh mesh = Hair(actor);
                string label = face.hair.ToString();
                Assert.AreEqual(cards[i], Cards(mesh).Count(v => v.x == 0 && v.y == 0 &&
                    !(v.z > 8.30f && v.z < 8.40f)), label);
                Assert.AreEqual(vertices[i], mesh.vertexCount, label);
                Assert.AreEqual(triangles[i], mesh.GetIndexCount(0) / 3, label);
            }
        }

        [Test]
        public void EditingTheForeheadMovesClassicRootsWithoutResampling()
        {
            var preset = CharacterPreset.Example(1);
            preset.build.Face.beard = BeardStyle.Shaved;
            using var actor = preset.Create();
            foreach (var style in new[] { HairStyle.Crop, HairStyle.Quiff, HairStyle.Curls, HairStyle.Ponytail })
            {
                var face = preset.build.Face;
                face.hair = style;
                actor.SetFace(face);
                var mesh = Hair(actor);
                var reference = mesh.vertices;
                var indices = mesh.triangles;
                var cards = Cards(mesh);
                var roots = Enumerable.Range(0, cards.Count).Where(i =>
                    cards[i].x == 0 && cards[i].y == 0 && cards[i].z == 8 && reference[i].z > .04f).ToArray();
                Assert.IsNotEmpty(roots);
                foreach (float width in new[] { -.5f, .5f })
                {
                    var edited = face;
                    edited.foreheadWidth = width;
                    actor.SetFace(edited);
                    var fitted = Hair(actor);
                    Assert.IsTrue(indices.SequenceEqual(fitted.triangles), style.ToString());
                    Assert.IsTrue(cards.SequenceEqual(Cards(fitted)), style.ToString());
                    var points = fitted.vertices;
                    Assert.Greater(roots.Max(i => (Mathf.Abs(points[i].x) - Mathf.Abs(reference[i].x)) / width),
                        .0005f, style.ToString());
                }
                actor.SetFace(face);
                Assert.IsTrue(reference.SequenceEqual(Hair(actor).vertices), style.ToString());
            }
        }
    }
}
