using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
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

        static Mesh HairMesh(Figure figure) => HairRenderer(figure).GetComponent<MeshFilter>().sharedMesh;

        static void WriteArray<T>(BinaryWriter writer, T[] data) where T : struct
        {
            writer.Write(data.Length);
            writer.Write(MemoryMarshal.AsBytes(data.AsSpan()).ToArray());
        }

        // Hash the published geometry, including the skinned face's binding
        // and blink frames. Compare whole arrays without per-vertex assertions.
        static string MeshStamp(Mesh mesh)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write(mesh.vertexCount);
            writer.Write((int)mesh.indexFormat);
            var layout = mesh.GetVertexAttributes();
            writer.Write(layout.Length);
            foreach (var attribute in layout)
            {
                writer.Write((int)attribute.attribute);
                writer.Write((int)attribute.format);
                writer.Write(attribute.dimension);
                writer.Write(attribute.stream);
            }
            writer.Write(mesh.subMeshCount);
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                writer.Write((int)mesh.GetTopology(sub));
                WriteArray(writer, mesh.GetIndices(sub));
            }
            WriteArray(writer, mesh.vertices);
            WriteArray(writer, mesh.normals);
            WriteArray(writer, mesh.colors32);
            WriteArray(writer, mesh.tangents);
            var uv = new List<Vector4>();
            for (int channel = 0; channel < 8; channel++)
            {
                if (!mesh.HasVertexAttribute((VertexAttribute)((int)VertexAttribute.TexCoord0 + channel)))
                    continue;
                mesh.GetUVs(channel, uv);
                WriteArray(writer, uv.ToArray());
            }
            WriteArray(writer, mesh.bindposes);
            WriteArray(writer, mesh.boneWeights);
            writer.Write(mesh.blendShapeCount);
            if (mesh.blendShapeCount > 0)
            {
                var points = new Vector3[mesh.vertexCount];
                var normals = new Vector3[mesh.vertexCount];
                var tangents = new Vector3[mesh.vertexCount];
                for (int shape = 0; shape < mesh.blendShapeCount; shape++)
                {
                    writer.Write(mesh.GetBlendShapeName(shape));
                    int frames = mesh.GetBlendShapeFrameCount(shape);
                    writer.Write(frames);
                    for (int frame = 0; frame < frames; frame++)
                    {
                        writer.Write(mesh.GetBlendShapeFrameWeight(shape, frame));
                        mesh.GetBlendShapeFrameVertices(shape, frame, points, normals, tangents);
                        WriteArray(writer, points);
                        WriteArray(writer, normals);
                        WriteArray(writer, tangents);
                    }
                }
            }
            writer.Flush();
            using var hash = SHA256.Create();
            return BitConverter.ToString(hash.ComputeHash(stream.GetBuffer(), 0, (int)stream.Length));
        }

        static (string Hair, string Face) HeadMeshes(Figure figure) =>
            (MeshStamp(HairMesh(figure)), MeshStamp(FaceRenderer(figure).sharedMesh));

        [Test]
        public void HairControlsMoveTheHairlineTemplesAndCrownIndependently()
        {
            var preset = Make(HairStyle.Quiff, BeardStyle.Shaved, DetailProfile.Scene);
            using var figure = preset.Create();
            var initial = HeadMeshes(figure);
            var reference = HairMesh(figure);
            var hair = reference.vertices;
            var skin = FaceRenderer(figure).sharedMesh.vertices;
            var uv = new List<Vector4>();
            reference.GetUVs(0, uv);
            var roots = Enumerable.Range(0, hair.Length).Where(i =>
                uv[i].z == 8 && uv[i].y == 0 && uv[i].x == 0).ToArray();
            var front = roots.Where(i => Mathf.Abs(hair[i].x) < .018f && hair[i].z > .050f).ToArray();
            var sides = roots.Where(i => Mathf.Abs(hair[i].x) > .045f && hair[i].z > .020f).ToArray();
            Assert.IsNotEmpty(front);
            Assert.IsNotEmpty(sides);
            foreach (float amount in new[] { -1f, -.5f, .5f, 1f })
            {
                var next = preset;
                next.build.Face.hairline = amount;
                Assert.IsTrue(next.TryUpdateFace(figure, preset));
                var high = HairMesh(figure).vertices;
                Assert.That(front.Average(i => (high[i].y - hair[i].y) / amount), Is.GreaterThan(.003f));
                Assert.That(FaceRenderer(figure).sharedMesh.vertices.SequenceEqual(skin), Is.True);
                Assert.AreNotEqual(initial.Face, MeshStamp(FaceRenderer(figure).sharedMesh), "Undercoat");

                var face = preset.build.Face;
                face.templeRecession = amount;
                figure.SetFace(face);
                var recessed = HairMesh(figure).vertices;
                Assert.That(sides.Average(i => (hair[i].z - recessed[i].z) / amount), Is.GreaterThan(.003f));
                Assert.That(front.Max(i => Vector3.Distance(hair[i], recessed[i])), Is.LessThan(.0004f));
                Assert.That(FaceRenderer(figure).sharedMesh.vertices.SequenceEqual(skin), Is.True);

                face = preset.build.Face;
                face.hairVolume = amount;
                figure.SetFace(face);
                var lifted = HairMesh(figure).vertices;
                Assert.That((lifted.Max(p => p.y) - hair.Max(p => p.y)) / amount, Is.GreaterThan(.001f));
                Assert.That(roots.All(i => hair[i].Equals(lifted[i])), Is.True, "Detached roots");
                Assert.AreEqual(initial.Face, MeshStamp(FaceRenderer(figure).sharedMesh));
                figure.SetFace(preset.build.Face);
                Assert.AreEqual(initial, HeadMeshes(figure));
            }
        }

        [Test]
        public void FittedHairUsesTheSameBuffersAndDefersToTheCap()
        {
            var preset = Make(HairStyle.Crop, BeardStyle.Shaved, DetailProfile.Scene);
            using var figure = preset.Create();
            foreach (HairStyle style in Enum.GetValues(typeof(HairStyle)))
            {
                var face = preset.build.Face;
                face.hair = style;
                figure.SetFace(face);
                var vertices = HairMesh(figure).vertexCount;
                var indices = HairMesh(figure).GetIndexCount(0);
                face.hairline = -.7f;
                face.templeRecession = .8f;
                face.hairVolume = 1;
                figure.SetFace(face);
                var mesh = HairMesh(figure);
                Assert.AreEqual(vertices, mesh.vertexCount, style.ToString());
                Assert.AreEqual(indices, mesh.GetIndexCount(0), style.ToString());
                Assert.IsTrue(mesh.vertices.All(p => p.sqrMagnitude < 16), style.ToString());
            }
            var edited = figure.CurrentFace;
            var original = HeadMeshes(figure);
            Wardrobe.Dress(figure, preset.outfit.Concat(new[] { "crew-cap" }).ToArray());
            var capped = HeadMeshes(figure);
            var plain = edited;
            plain.hairline = plain.templeRecession = plain.hairVolume = 0;
            figure.SetFace(plain);
            Assert.AreEqual(capped, HeadMeshes(figure));
            figure.SetFace(edited);
            Wardrobe.Dress(figure, preset.outfit);
            Assert.AreEqual(original, HeadMeshes(figure));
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
                    if (!(float.IsFinite(p.x) && float.IsFinite(p.y) && float.IsFinite(p.z) && p.sqrMagnitude < 16))
                        Assert.Fail(where + " at " + p);
            }
        }

        [Test]
        public void HairCards_AreDeterministicBySeed()
        {
            foreach (HairStyle hair in Enum.GetValues(typeof(HairStyle)))
            foreach (DetailProfile detail in Enum.GetValues(typeof(DetailProfile)))
            {
                var preset = Make(hair, BeardStyle.Full, detail);
                using var first = preset.Create();
                using var second = preset.Create();
                string where = hair + "/" + detail;
                Assert.AreEqual(preset.build.Face.Serialize(), first.CurrentFace.Serialize(), where);
                Assert.AreEqual(first.CurrentFace.Serialize(), second.CurrentFace.Serialize(), where);
                var expected = HeadMeshes(first);
                var actual = HeadMeshes(second);
                Assert.AreEqual(expected.Hair, actual.Hair, where + " hair geometry");
                Assert.AreEqual(expected.Face, actual.Face, where + " face geometry");
            }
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

        [Test]
        public void LiveHairSwitchesRestoreOriginalFaceAndHair()
        {
            foreach (DetailProfile detail in Enum.GetValues(typeof(DetailProfile)))
            {
                var original = Make(HairStyle.Ponytail, BeardStyle.Full, detail, CharacterPreset.Outfit(0));
                using var figure = original.Create();
                var initial = HeadMeshes(figure);
                var root = figure.Root;
                var head = HeadBone(figure);
                var kit = figure.Kit;
                var hairMaterial = HairRenderer(figure).sharedMaterial;
                var faceMaterial = FaceRenderer(figure).sharedMaterial;
                var seen = new HashSet<string>();
                var previous = original;

                // Leave the ponytail moving so switching to a new style must
                // also clear the old spring's material offset.
                for (int tick = 0; tick <= 120; tick++)
                {
                    root.localRotation = Quaternion.Euler(0, 45 * (1 - Mathf.Cos(tick * Mathf.PI / 60)), 0);
                    figure.AnimateFace(1f / 60);
                    if (hairMaterial.GetVector("_TailOffset").magnitude > 0.005f) break;
                }
                Assert.Greater(hairMaterial.GetVector("_TailOffset").magnitude, 0.005f);
                var savedRotation = root.localRotation;
                var savedHeadRotation = head.localRotation;

                // Start at the first new ID and finish back at Ponytail.
                for (int visit = 0; visit < 14; visit++)
                {
                    var style = (HairStyle)((visit + 4) % 14);
                    var next = original;
                    next.build.Face.hair = style;
                    string where = style + "/" + detail;
                    var rotation = root.localRotation;
                    Assert.IsTrue(next.TryUpdateFace(figure, previous), where);
                    Assert.AreEqual(next.build.Face.Serialize(), figure.CurrentFace.Serialize(), where);
                    Assert.AreSame(root, figure.Root, where);
                    Assert.AreSame(head, HeadBone(figure), where);
                    Assert.AreSame(kit, figure.Kit, where);
                    Assert.AreEqual(rotation, root.localRotation, where);
                    Assert.IsTrue(savedHeadRotation == head.localRotation, where);
                    Assert.AreSame(hairMaterial, HairRenderer(figure).sharedMaterial, where);
                    Assert.AreSame(faceMaterial, FaceRenderer(figure).sharedMaterial, where);
                    Assert.IsTrue(seen.Add(MeshStamp(HairMesh(figure))), "Repeated hair geometry: " + where);
                    if ((int)style >= 4)
                    {
                        Assert.AreEqual(Vector4.zero, hairMaterial.GetVector("_TailOffset"), where);
                        Assert.AreEqual(Vector4.zero, faceMaterial.GetVector("_TailOffset"), where);
                        root.localRotation = Quaternion.Euler(0, 90, 0) * rotation;
                        head.localRotation = Quaternion.Euler(20, -30, 0);
                        figure.AnimateFace(1f / 60);
                        Assert.AreEqual(Vector4.zero, hairMaterial.GetVector("_TailOffset"), where);
                        Assert.AreEqual(Vector4.zero, faceMaterial.GetVector("_TailOffset"), where);
                        root.localRotation = rotation;
                        head.localRotation = savedHeadRotation;
                        figure.AnimateFace(0);
                    }
                    previous = next;
                }

                Assert.AreEqual(original.build.Face.Serialize(), figure.CurrentFace.Serialize(), detail.ToString());
                Assert.IsTrue(savedRotation == root.localRotation);
                Assert.IsTrue(savedHeadRotation == head.localRotation);
                var restored = HeadMeshes(figure);
                Assert.AreEqual(initial.Hair, restored.Hair, detail + " restored hair");
                Assert.AreEqual(initial.Face, restored.Face, detail + " restored face");
            }
        }

        [Test]
        public void WearingAndRemovingCrewCapRestoresHeadMeshes()
        {
            foreach (DetailProfile detail in Enum.GetValues(typeof(DetailProfile)))
            {
                var preset = CharacterPreset.Example(0);
                preset.build.Face.hair = HairStyle.Crop;
                preset.build.Face.beard = BeardStyle.Shaved;
                preset.detail = detail;
                using var figure = preset.Create();
                var root = figure.Root;
                var head = HeadBone(figure);
                string outfitKey = figure.Kit.outfit.key;
                var withCap = preset.outfit.Concat(new[] { "crew-cap" }).ToArray();
                foreach (HairStyle hair in Enum.GetValues(typeof(HairStyle)))
                {
                    string where = hair + "/" + detail;
                    var face = figure.CurrentFace;
                    face.hair = hair;
                    figure.SetFace(face);
                    var original = HeadMeshes(figure);

                    Wardrobe.Dress(figure, withCap);
                    Assert.IsTrue(figure.Kit.outfit.Has(Slot.Headwear), where);
                    Assert.AreEqual(face.Serialize(), figure.CurrentFace.Serialize(), where);
                    var capped = HairMesh(figure);
                    Assert.Greater(capped.vertexCount, 0, where);
                    Assert.Less(capped.vertexCount, 65000, where);
                    Assert.AreEqual(IndexFormat.UInt16, capped.indexFormat, where);
                    Assert.AreEqual(40, capped.GetVertexBufferStride(0), where);
                    Assert.AreNotEqual(original.Hair, MeshStamp(capped), where + " cap did not refit hair");

                    Wardrobe.Dress(figure, preset.outfit);
                    Assert.IsFalse(figure.Kit.outfit.Has(Slot.Headwear), where);
                    Assert.AreEqual(outfitKey, figure.Kit.outfit.key, where);
                    Assert.AreSame(root, figure.Root, where);
                    Assert.AreSame(head, HeadBone(figure), where);
                    Assert.AreEqual(face.Serialize(), figure.CurrentFace.Serialize(), where);
                    var restored = HeadMeshes(figure);
                    Assert.AreEqual(original.Hair, restored.Hair, where + " restored hair");
                    Assert.AreEqual(original.Face, restored.Face, where + " restored face");
                }
            }
        }

        [Test]
        public void TemplateDimsComparisonIgnoresOnlyHair()
        {
            var original = Build.Resolve(CharacterPreset.Example(0).build);
            original.Face.hair = HairStyle.Crop;
            object boxed = original;
            int hash = original.GetHashCode();
            var comparer = EqualityComparer<Dims>.Default;
            Assert.AreEqual(typeof(ValueType),
                typeof(Dims).GetMethod(nameof(object.Equals), new[] { typeof(object) }).DeclaringType);
            Assert.AreEqual(typeof(ValueType),
                typeof(Dims).GetMethod(nameof(object.GetHashCode), Type.EmptyTypes).DeclaringType);

            foreach (HairStyle hair in Enum.GetValues(typeof(HairStyle)))
            {
                var other = original;
                other.Face.hair = hair;
                object before = other;
                int otherHash = other.GetHashCode();
                bool same = hair == HairStyle.Crop;
                Assert.IsTrue(original.Equals(other), hair.ToString());
                Assert.IsTrue(other.Equals(original), hair.ToString());
                Assert.AreEqual(same, original.Equals((object)other));
                Assert.AreEqual(same, boxed.Equals(other));
                Assert.AreEqual(same, comparer.Equals(original, other));
                Assert.AreEqual(otherHash, comparer.GetHashCode(other));
                Assert.IsTrue(before.Equals(other), "The comparison mutated its input");
                Assert.AreEqual(otherHash, other.GetHashCode());
            }
            Assert.IsTrue(boxed.Equals(original));
            Assert.AreEqual(hash, original.GetHashCode());

            // Vary every other field, including those that do not affect
            // today's garment geometry. A future field remains part of the
            // template comparison unless explicitly reviewed.
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.Public;
            foreach (var field in typeof(Dims).GetFields(fields))
            {
                if (field.Name == nameof(Dims.Face)) continue;
                object changed = original;
                field.SetValue(changed, (float)field.GetValue(changed) + 0.125f);
                var other = (Dims)changed;
                other.Face.hair = HairStyle.TwinBraids;
                Assert.IsFalse(original.Equals(other), field.Name);
                Assert.IsFalse(other.Equals(original), field.Name);
            }
            foreach (var field in typeof(FaceSpec).GetFields(fields))
            {
                if (field.Name == nameof(FaceSpec.hair)) continue;
                object face = original.Face;
                object value = field.GetValue(face);
                object changed = value switch
                {
                    float x => x + 0.125f,
                    int x => x ^ 1,
                    BeardStyle x => (BeardStyle)(((int)x + 1) % 4),
                    _ => throw new InvalidOperationException("Review new FaceSpec field " + field.Name)
                };
                field.SetValue(face, changed);
                var other = original;
                other.Face = (FaceSpec)face;
                other.Face.hair = HairStyle.TwinBraids;
                Assert.IsFalse(original.Equals(other), field.Name);
                Assert.IsFalse(other.Equals(original), field.Name);
            }
        }

        [Test]
        public void HairOnlyCreateReusesGarmentTemplateWithIndependentMeshes()
        {
            var original = CharacterPreset.Example(0);
            original.build.Face.hair = HairStyle.Crop;
            original.build.Face.beard = BeardStyle.Shaved;
            using var first = original.Create();
            var kit = first.Kit;
            Assert.IsTrue(kit.outfit.items.All(item => item.pattern));
            Assert.Greater(kit.pieces.Count, 0);
            var mesh = kit.meshes[0];
            var vertices = mesh.vertices;
            var indices = mesh.GetIndices(0);
            var colors = mesh.colors32;

            foreach (HairStyle hair in Enum.GetValues(typeof(HairStyle)))
            {
                if (hair == HairStyle.Crop) continue;
                var changed = original;
                changed.build.Face.hair = hair;
                using var next = changed.Create();
                string where = hair + "/" + changed.detail;
                Assert.AreEqual(hair, next.CurrentFace.hair, where);
                Assert.AreEqual(hair, next.Rig.Dims.Face.hair, where);
                Assert.AreNotEqual(first.BuildKey, next.BuildKey, where);
                Assert.AreEqual(changed.build.Serialize() + "|mh", next.BuildKey, where);
                Assert.IsTrue(first.Rig.Bind.SequenceEqual(next.Rig.Bind), where + " bind joints");
                Assert.AreNotSame(kit, next.Kit, where);
                Assert.AreEqual(kit.outfit.key, next.Kit.outfit.key, where);
                Assert.AreNotSame(mesh, next.Kit.meshes[0], where);
                // Make copies Piece values from the template; the rest arrays
                // are shared with it. A new draft allocates these arrays anew.
                Assert.AreEqual(kit.pieces.Count, next.Kit.pieces.Count, where);
                for (int i = 0; i < kit.pieces.Count; i++)
                {
                    Assert.NotNull(kit.pieces[i].rest, where);
                    Assert.AreSame(kit.pieces[i].rest, next.Kit.pieces[i].rest,
                        where + "/" + kit.pieces[i].def.id);
                }
                Assert.IsTrue(vertices.SequenceEqual(next.Kit.meshes[0].vertices), where + " body vertices");
                Assert.IsTrue(indices.SequenceEqual(next.Kit.meshes[0].GetIndices(0)), where + " body indices");
                Assert.IsTrue(colors.SequenceEqual(next.Kit.meshes[0].colors32), where + " body colors");
            }

            // Actual cache misses for changes to the body and face data.
            var bodyChange = original;
            bodyChange.build.Mass += 3;
            using (var differentBody = bodyChange.Create())
                Assert.AreNotSame(kit.pieces[0].rest, differentBody.Kit.pieces[0].rest);
            var faceChange = original;
            faceChange.build.Face.skinRGB ^= 0x0000ff;
            using (var differentFace = faceChange.Create())
                Assert.AreNotSame(kit.pieces[0].rest, differentFace.Kit.pieces[0].rest);
        }

        // Version 1.3.0 H0 preset from the review baseline, kept inline so
        // compatibility tests run without the review files or native builds.
        const string SavedFace = @"{
            ""version"":1, ""seed"":4, ""sex"":1, ""bmi"":17.056177139282228,
            ""european"":1, ""african"":0, ""eastAsian"":0,
            ""jaw"":-0.16, ""chin"":0.06, ""cheekbones"":0.28,
            ""nose"":-0.31, ""noseWidth"":-0.43, ""eyeSpacing"":0.29, ""eyeSize"":0.27,
            ""brows"":0.5, ""lips"":0.09, ""ears"":-0.5, ""forehead"":-0.19, ""eyeTilt"":0.59,
            ""jawAngle"":0.06, ""jawDrop"":0.055, ""projection"":0.35, ""underbite"":-0.03,
            ""cleft"":0, ""cheekHollow"":-0.13, ""cheekVolume"":-0.11, ""cheekHeight"":0.08,
            ""temple"":0.05, ""fullness"":-0.067, ""mouthDepth"":-0.36, ""mouthWidth"":-0.1,
            ""corners"":0.07, ""browDepth"":0.074, ""eyeBag"":0.08, ""lidFold"":0.08,
            ""square"":0, ""rectangular"":0.05, ""diamond"":0.14, ""age"":0.12,
            ""hair"":0, ""beard"":0, ""skinRGB"":12811088, ""hairRGB"":2563106, ""irisRGB"":6647863
        }";
        const string SavedBuild = @"{
            ""Sex"":1, ""Height"":1.66, ""Mass"":47, ""Muscle"":0.3, ""Frame"":0.32,
            ""Delta"":{""values"":[]}, ""Face"":" + SavedFace + "}";
        const string SavedPreset = @"{""build"":" + SavedBuild +
            @", ""outfit"":[""shore-tee"",""cargo-shorts"",""deck-shoes""], ""detail"":0}";

        static string WithHairId(string json, int id) => json.Replace("\"hair\":0", "\"hair\":" + id);

        [Test]
        public void HairIdsAndVersionOneJsonRoundTrip()
        {
            string[] names = {
                "Crop", "Quiff", "Curls", "Ponytail", "BuzzCut", "Receding", "SidePart",
                "Pixie", "Bob", "LongWaves", "CurlyShag", "TightCoils", "TopBun", "TwinBraids"
            };
            Assert.AreEqual(typeof(int), Enum.GetUnderlyingType(typeof(HairStyle)));
            CollectionAssert.AreEqual(names, Enum.GetNames(typeof(HairStyle)));
            Assert.AreEqual(1, FaceSpec.Version);
            Assert.AreEqual(HairStyle.Ponytail, CharacterPreset.Example(0).build.Face.hair);
            Assert.AreEqual(HairStyle.Crop, CharacterPreset.Example(1).build.Face.hair);
            Assert.AreEqual(HairStyle.Quiff, CharacterPreset.Example(2).build.Face.hair);
            Assert.AreEqual(HairStyle.Curls, CharacterPreset.Example(3).build.Face.hair);
            for (int i = 1; i <= 4; i++)
                Assert.AreEqual((HairStyle)(i - 1), FaceSpec.Preset(i).hair);
            // The standalone face generator retains its version-one choices.
            var generated = new[] { HairStyle.Quiff, HairStyle.Curls, HairStyle.Ponytail, HairStyle.Crop };
            for (int seed = 0; seed < generated.Length; seed++)
                Assert.AreEqual(generated[seed], FaceSpec.Generate(1, seed).hair, "Generate seed=" + seed);

            var example = CharacterPreset.Example(0);
            example.build.Face.hair = HairStyle.Crop;
            // Explicit pigments in a v1 save take precedence over the new palette.
            example.build.Face.skinRGB = 0xc37b50;
            example.build.Face.hairRGB = 0x271c22;
            example.build.Face.irisRGB = 0x657037;
            Assert.AreEqual(example.ToJson(), CharacterPreset.FromJson(SavedPreset).ToJson());
            for (int id = 0; id < names.Length; id++)
            {
                var hair = (HairStyle)id;
                Assert.AreEqual(names[id], hair.ToString());
                var expected = FaceSpec.Load(SavedFace);
                expected.hair = hair;
                var loadedFace = FaceSpec.Load(WithHairId(SavedFace, id));
                var loadedBuild = Build.Parse(WithHairId(SavedBuild, id));
                var loadedPreset = CharacterPreset.FromJson(WithHairId(SavedPreset, id));
                Assert.AreEqual(expected.Serialize(), loadedFace.Serialize(), names[id]);
                Assert.AreEqual(expected.Serialize(), loadedBuild.Face.Serialize(), names[id]);
                Assert.AreEqual(expected.Serialize(), loadedPreset.build.Face.Serialize(), names[id]);
                Assert.AreEqual(loadedFace.Serialize(), FaceSpec.Load(loadedFace.Serialize()).Serialize());
                Assert.AreEqual(loadedBuild.Serialize(), Build.Parse(loadedBuild.Serialize()).Serialize());
                Assert.AreEqual(loadedPreset.ToJson(), CharacterPreset.FromJson(loadedPreset.ToJson()).ToJson());
                CollectionAssert.AreEqual(CharacterPreset.Outfit(0), loadedPreset.outfit);
                Assert.AreEqual(DetailProfile.Scene, loadedPreset.detail);
                if (id < 4)
                {
                    string old = WithHairId(SavedPreset, id)
                        .Replace("\"european\"", "\"caucasian\"").Replace("\"eastAsian\"", "\"asian\"");
                    Assert.AreEqual(loadedPreset.ToJson(), CharacterPreset.FromJson(old).ToJson());
                }
            }
        }

        [Test]
        public void InvalidHairAndBeardIdsAreRejected()
        {
            foreach (int id in new[] { -1, 14 })
            {
                var face = FaceSpec.Load(SavedFace);
                face.hair = (HairStyle)id;
                Assert.Throws<ArgumentOutOfRangeException>(() => face.Validate());
                Assert.Throws<ArgumentOutOfRangeException>(() => FaceSpec.Load(WithHairId(SavedFace, id)));
                Assert.Throws<ArgumentOutOfRangeException>(() => Build.Parse(WithHairId(SavedBuild, id)));
                Assert.Throws<ArgumentOutOfRangeException>(() => CharacterPreset.FromJson(WithHairId(SavedPreset, id)));
            }
            foreach (int id in new[] { -1, 4 })
            {
                string InvalidBeard(string json) => json.Replace("\"beard\":0", "\"beard\":" + id);
                Assert.Throws<ArgumentOutOfRangeException>(() => FaceSpec.Load(InvalidBeard(SavedFace)));
                Assert.Throws<ArgumentOutOfRangeException>(() => Build.Parse(InvalidBeard(SavedBuild)));
                Assert.Throws<ArgumentOutOfRangeException>(() => CharacterPreset.FromJson(InvalidBeard(SavedPreset)));
            }
        }

        [Test]
        public void PickHairUsesCatalogWeightsAndStrictBoundaries()
        {
            foreach (float sex in new[] { 0f, 0.25f, 0.5f, 0.75f, 1f })
            {
                double male = 3 - 2 * sex, female = 1 + 2 * sex;
                double[] weights = {
                    male, male, 2, female, male, male, male,
                    female, female, female, 2, 2, 2, female
                };
                var counts = new int[weights.Length];
                for (int sample = 0; sample < 2800; sample++)
                    counts[(int)Build.PickHair(sex, (sample + 0.5) / 2800)]++;
                CollectionAssert.AreEqual(weights.Select(w => (int)(100 * w)).ToArray(), counts, "sex=" + sex);

                Assert.AreEqual(HairStyle.Crop, Build.PickHair(sex, 0));
                double sum = 0;
                for (int id = 0; id < weights.Length - 1; id++)
                {
                    sum += weights[id];
                    double boundary = sum / 28.0;
                    string where = "sex=" + sex + ", boundary after ID " + id;
                    Assert.AreEqual((HairStyle)id, Build.PickHair(sex, boundary - 1e-12), where);
                    Assert.AreEqual((HairStyle)(id + 1), Build.PickHair(sex, boundary), where);
                    Assert.AreEqual((HairStyle)(id + 1), Build.PickHair(sex, boundary + 1e-12), where);
                }
                double last = BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(1.0) - 1);
                Assert.AreEqual(HairStyle.TwinBraids, Build.PickHair(sex, last));
            }
        }

        // Replay body and grooming draws independently. Hair reuses the same
        // draw as the four-style catalog. No extra draws before the beard.
        static CharacterPreset ReplayGrooming(int seed)
        {
            var rng = new System.Random(seed);
            float Normal()
            {
                double a = 1 - rng.NextDouble(), b = rng.NextDouble();
                return (float)(Math.Sqrt(-2 * Math.Log(a)) * Math.Cos(2 * Math.PI * b));
            }
            float Unit(float mean) => Mathf.Clamp01(mean + .21f * Normal());
            var b = CharBuilds.Get(1);
            b.Sex = Mathf.Clamp01(.5f + .5f * (float)Math.Tanh(1.38 * Normal()));
            b.Frame = Unit(.5f);
            b.Muscle = Unit(.47f);
            b.Height = Mathf.Clamp(1.78f - .126f * b.Sex + .077f * Normal(), 1.5f, 1.95f);
            b.Mass = Mathf.Clamp(24 + 4 * Normal() + 3 * (b.Frame + b.Muscle - 1), 17, 36) * b.Height * b.Height;
            for (var i = Measure.Shoulders; i <= Measure.Foot; i++)
                b.Delta[i] = Mathf.Clamp(.033f * Normal(), -.2f, .2f);
            var f = CharBuilds.Get(1 + rng.Next(4)).Face;
            float Feature() => Mathf.Clamp(.46f * Normal(), -1, 1);
            f.jaw = Feature(); f.chin = Feature(); f.cheekbones = Feature(); f.nose = Feature(); f.noseWidth = Feature();
            f.eyeSpacing = Feature(); f.eyeSize = Feature(); f.brows = Feature(); f.lips = Feature(); f.ears = Feature();
            f.forehead = Feature(); f.eyeTilt = Feature();
            f.hair = (HairStyle)rng.Next(4);
            f.beard = b.Sex >= .5f || rng.NextDouble() < b.Sex ? BeardStyle.Shaved : (BeardStyle)rng.Next(4);
            f.seed = seed;
            b.Face = f;
            b.Face = b.FittedFace();
            var pick = new System.Random(seed);
            int look = pick.Next(7);
            if (look == 6) look = pick.Next(6);
            return new CharacterPreset { build = b, outfit = CharacterPreset.Outfit(look) };
        }

        static double HairDraw130(int seed)
        {
            var rng = new System.Random(seed);
            // Five body normals, thirteen adjustment normals, one base
            // choice and twelve feature normals precede the hair draw.
            for (int i = 0; i < 2 * (5 + 13); i++) rng.NextDouble();
            rng.Next(4);
            for (int i = 0; i < 2 * 12; i++) rng.NextDouble();
            return rng.NextDouble();
        }

        [Test]
        public void Random1024SeedsReachEveryStyleAndKeepBodyAndBeardSequence()
        {
            var seen = new HashSet<HairStyle>();
            var beards = new HashSet<BeardStyle>();
            for (int seed = 0; seed < 1024; seed++)
            {
                string where = "seed=" + seed;
                var actual = CharacterPreset.Random(seed);
                var replay = ReplayGrooming(seed);
                Assert.AreEqual(actual.ToJson(), CharacterPreset.Random(seed).ToJson(), where);
                Assert.AreEqual(Build.PickHair(replay.build.Sex, HairDraw130(seed)), actual.build.Face.hair, where);
                Assert.AreEqual(replay.build.Face.beard, actual.build.Face.beard, where);
                seen.Add(actual.build.Face.hair);
                if (actual.build.Sex >= .5f) Assert.AreEqual(BeardStyle.Shaved, actual.build.Face.beard, where);
                else beards.Add(actual.build.Face.beard);
                Assert.AreEqual(replay.build.Face.skinRGB, actual.build.Face.skinRGB, where);
                Assert.AreEqual(replay.build.Face.hairRGB, actual.build.Face.hairRGB, where);
                Assert.AreEqual(replay.build.Face.irisRGB, actual.build.Face.irisRGB, where);
                replay.build.Face = actual.build.Face;
                Assert.AreEqual(replay.ToJson(), actual.ToJson(), where);
            }
            CollectionAssert.AreEquivalent(Enum.GetValues(typeof(HairStyle)), seen);
            CollectionAssert.AreEquivalent(Enum.GetValues(typeof(BeardStyle)), beards);
        }
    }
}
