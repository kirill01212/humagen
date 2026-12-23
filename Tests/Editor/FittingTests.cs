using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PapaNov.Humagen.Tests
{
    public class FittingTests
    {
        internal static void Inspect(Figure figure)
        {
            const int boundary = 52;
            var mesh = new Mesh();
            Vector3[] body = null, head = null, shape = null, normals = null;
            try
            {
                foreach (var layer in figure.Root.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (!layer.enabled) continue;
                    Assert.That(layer.sharedMesh, Is.Not.Null);
                    Assert.That(layer.sharedMaterial.shader.isSupported, Is.True);
                    layer.BakeMesh(mesh,true);
                    var points = mesh.vertices;
                    Assert.That(points.Length, Is.GreaterThan(0));
                    foreach (var p in points)
                        if (!(p.sqrMagnitude < 16)) Assert.Fail($"Non-finite or outlying vertex in {layer.name} at {p}");
                    if (layer.sharedMaterial.shader.name == "Humagen/Face")
                    {
                        head = points;
                        normals = mesh.normals;
                    }
                    else if (body == null)
                    {
                        body = points;
                        shape = mesh.normals;
                    }
                }
                Assert.That(head, Is.Not.Null);
                Assert.That(body, Is.Not.Null);
                // The body starts at the neck. Match each of the 52 ring vertices
                // to the independently skinned head in the same coordinate frame.
                float max = 0, min = 1;
                for (int i=0;i<boundary;i++)
                {
                    float best = float.PositiveInfinity;
                    int match = -1;
                    for (int j=0;j<head.Length;j++)
                    {
                        float d = (body[i]-head[j]).sqrMagnitude;
                        if (d < best) { best=d; match=j; }
                    }
                    max = Mathf.Max(max,Mathf.Sqrt(best));
                    min = Mathf.Min(min,Vector3.Dot(normals[match].normalized,shape[i].normalized));
                }
                TestContext.Out.WriteLine($"neck gap {max*1000:R} mm, dot {min:R}");
                Assert.That(max, Is.LessThan(.00001f), "Neck gap in metres");
                Assert.That(min, Is.GreaterThan(.99999f), "Normal discontinuity");
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void StudioModel(int index)
        {
            var preset = CharacterPreset.Example(index);
            using var figure = CharacterPreset.FromJson(preset.ToJson()).Create();
            Inspect(figure);
            figure.Pose(1);
            Inspect(figure);
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void EditorLimits(bool high, bool female)
        {
            var preset = CharacterPreset.Example(female ? 0 : 1);
            ref var body = ref preset.build;
            body.Height = high ? 1.95f : 1.5f;
            body.Mass = (high ? 36 : 17)*body.Height*body.Height;
            body.Frame = body.Muscle = body.Face.age = high ? 1 : 0;
            body.Delta[Measure.Shoulders] = high ? .2f : -.2f;
            body.Face.jaw = body.Face.cheekbones = body.Face.noseWidth =
                body.Face.eyeSpacing = body.Face.lips = high ? 1 : -1;
            using var figure = preset.Create();
            Inspect(figure);
            figure.Pose(1);
            Inspect(figure);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void DetailBudgetAndCoverage(int index)
        {
            static int Count(Figure actor)
            {
                int total = 0;
                foreach (var layer in actor.Root.GetComponentsInChildren<SkinnedMeshRenderer>())
                    if (layer.enabled) total += layer.sharedMesh.vertexCount;
                foreach (var layer in actor.Root.GetComponentsInChildren<MeshRenderer>())
                    if (layer.enabled && layer.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh)
                        total += filter.sharedMesh.vertexCount;
                return total;
            }
            static int HairVerts(Figure actor)
            {
                int total = 0;
                foreach (var layer in actor.Root.GetComponentsInChildren<MeshRenderer>())
                    if (layer.enabled && layer.TryGetComponent<MeshFilter>(out var filter) &&
                        filter.sharedMesh && filter.sharedMesh.name == "HM08 hair")
                        total += filter.sharedMesh.vertexCount;
                return total;
            }
            var model=CharacterPreset.Example(index);
            Assert.AreEqual(DetailProfile.Scene,model.detail);
            using var scene=model.Create();
            int lightweight=Count(scene);
            Assert.LessOrEqual(lightweight,100000);
            var full=model;
            full.detail=DetailProfile.Portrait;
            Assert.IsFalse(full.TryUpdateFace(scene,model));
            var loaded=CharacterPreset.FromJson(full.ToJson());
            using var portrait=loaded.Create();
            Assert.AreEqual(DetailProfile.Portrait,portrait.Detail);
            Assert.Greater(Count(portrait),lightweight);
            Assert.Less(HairVerts(scene),65000);
            Assert.Less(HairVerts(portrait),65000);
            Assert.AreEqual(scene.CurrentFace.Serialize(),portrait.CurrentFace.Serialize());
            Inspect(portrait);
            portrait.Pose(1);
            Inspect(portrait);
            Wardrobe.Dress(portrait);
            BaseTests.Coverage(BaseTests.Body(portrait).sharedMesh);
            full.detail=(DetailProfile)(-1);
            Assert.Throws<ArgumentOutOfRangeException>(()=>CharacterPreset.FromJson(JsonUtility.ToJson(full)));
        }

        [Test]
        public void InvalidPresetsAreRejectedBeforeCreatingAnActor()
        {
            var preset = CharacterPreset.Example(0);
            string json = preset.ToJson();
            Assert.Throws<KeyNotFoundException>(()=>CharacterPreset.FromJson(json.Replace("shore-tee","nude")));
            Assert.Throws<ArgumentException>(()=>CharacterPreset.FromJson(json.Replace("shore-tee","cargo-shorts")));
            Assert.Throws<ArgumentOutOfRangeException>(()=>CharacterPreset.FromJson("{}"));
            preset.outfit = null;
            Assert.That(CharacterPreset.FromJson(preset.ToJson()).outfit, Is.Empty);
        }

        static IEnumerable<TestCaseData> Catalogue()
        {
            foreach (var item in Wardrobe.Items)
                yield return new TestCaseData(item.id).SetName("Single_" + item.id);
        }

        [TestCaseSource(nameof(Catalogue))]
        public void SingleGarmentAndReturnToBase(string id)
        {
            var preset = CharacterPreset.Example(0);
            preset.outfit = new[] {id};
            using var figure = CharacterPreset.FromJson(preset.ToJson()).Create();
            Wardrobe.DressExact(figure,id);
            figure.Pose(1);
            BaseTests.Coverage(BaseTests.Body(figure).sharedMesh,false);
            Inspect(figure);
            Wardrobe.Dress(figure);
            figure.Pose();
            BaseTests.Coverage(BaseTests.Body(figure).sharedMesh);
        }

        static IEnumerable<TestCaseData> FitCases()
        {
            // Exercise the actual demo presets and all corners of the
            // height, BMI and body-blend controls with each selectable set.
            for (int profile=0;profile<12;profile++)
                for (int look=0;look<CharacterPreset.Looks.Length;look++)
                    yield return new TestCaseData(profile,look)
                        .SetName($"Fit_{profile:D2}_{CharacterPreset.Looks[look]}");
        }

        [TestCaseSource(nameof(FitCases)), Category("FittingMatrix")]
        public void SupportedLooks(int profile, int look)
        {
            var preset = CharacterPreset.Example(profile%4);
            if (profile>=4)
            {
                int corner = profile-4;
                ref var b = ref preset.build;
                b.Height = (corner&1)==0 ? 1.5f : 1.95f;
                b.Mass = ((corner&2)==0 ? 17 : 36) * b.Height * b.Height;
                b.Sex = (corner&4)==0 ? 0 : 1;
                b.Muscle = 1-b.Sex;
                b.Frame = (corner&2)==0 ? 0 : 1;
                b.Delta[Measure.Shoulders] = (corner&1)==0 ? -.2f : .2f;
                if (b.Sex==1) b.Face.beard = BeardStyle.Shaved;
            }
            preset.outfit = CharacterPreset.Outfit(look);
            using var figure = CharacterPreset.FromJson(preset.ToJson()).Create();
            BaseTests.Coverage(BaseTests.Body(figure).sharedMesh,preset.outfit.Length==0);
            Inspect(figure);
            figure.Pose(1);
            Inspect(figure);
        }
    }
}
