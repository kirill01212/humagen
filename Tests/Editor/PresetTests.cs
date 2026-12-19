using System;
using NUnit.Framework;
using UnityEngine;

namespace PapaNov.Humagen.Tests
{
    public sealed class PresetTests
    {
        [TestCase(17f)]
        [TestCase(36f)]
        public void RepeatedHeightDragsRetainValidMass(float limit)
        {
            var preset = CharacterPreset.Example(0);
            preset.Resize(1.5f,limit);
            for (int step=0;step<=284;step++)
            {
                preset.Resize(Mathf.Lerp(1.5f,1.95f,step/284f),preset.build.BMI);
                Build.Resolve(preset.build);
                Assert.That(preset.build.BMI, Is.EqualTo(limit).Within(.0001f));
            }
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void BodyRefitKeepsFaceAndSeed(int index)
        {
            var preset = new CharacterPreset { build=CharBuilds.Get(index), outfit=CharacterPreset.Outfit(0) };
            preset.build.Face.jawDrop = -.3456f;
            preset.build.Face.seed = 739 + index;
            string expected = preset.build.Face.Serialize();
            preset.build.Delta[Measure.Shoulders] = -.1f;
            var copy = CharacterPreset.FromJson(preset.ToJson());
            using var figure = copy.Create();
            Assert.That(figure.CurrentFace.Serialize(),Is.EqualTo(expected));
        }

        [Test]
        public void FixedSeedRegeneratesAllPresetFields()
        {
            var a=CharacterPreset.Random(1841);
            var b=CharacterPreset.Random(1841);
            Assert.That(a.ToJson(),Is.EqualTo(b.ToJson()));
            Assert.That(a.build.Face.seed,Is.EqualTo(1841));
            Assert.That(CharacterPreset.FromJson(a.ToJson()).ToJson(),Is.EqualTo(a.ToJson()));
        }

        // 1.0.0 JSON named the first and third base face shares caucasian and asian.
        static string Legacy(string json)=>json.Replace("\"european\"","\"caucasian\"").Replace("\"eastAsian\"","\"asian\"");

        // Random presets start from the examples, which use one base shape. Mix all three.
        static CharacterPreset Mixed(int seed,float european=.25f,float african=.5f,float eastAsian=.25f)
        {
            var preset=CharacterPreset.Random(seed);
            preset.build.Face.european=european;
            preset.build.Face.african=african;
            preset.build.Face.eastAsian=eastAsian;
            return CharacterPreset.FromJson(preset.ToJson());
        }

        static Vector3[] Vertices(Figure figure)
        {
            var all=new System.Collections.Generic.List<Vector3>();
            foreach (var renderer in figure.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (renderer.sharedMesh) all.AddRange(renderer.sharedMesh.vertices);
            return all.ToArray();
        }

        [Test]
        public void JsonUsesRenamedBaseShapeKeys()
        {
            var preset=Mixed(1841);
            string json=preset.ToJson();
            StringAssert.Contains("\"european\"",json);
            StringAssert.Contains("\"african\"",json);
            StringAssert.Contains("\"eastAsian\"",json);
            StringAssert.DoesNotContain("caucasian",json);
            StringAssert.DoesNotContain("\"asian\"",json);
            var face=preset.build.Face;
            Assert.That(face.european+face.african+face.eastAsian,Is.EqualTo(1).Within(1e-6f));
            Assert.That(face.european,Is.LessThan(1f),"the seed must mix the base shapes");
            Assert.That(CharacterPreset.FromJson(json).ToJson(),Is.EqualTo(json));
            StringAssert.DoesNotContain("caucasian",face.Serialize());
            StringAssert.DoesNotContain("caucasian",preset.build.Serialize());
        }

        [TestCase(1841,.25f,.5f,.25f)]
        [TestCase(77,.625f,.125f,.25f)]
        public void LegacyBaseShapeKeysStillLoad(int seed,float european,float african,float eastAsian)
        {
            var preset=Mixed(seed,european,african,eastAsian);
            Assert.That(preset.build.Face.eastAsian,Is.EqualTo(eastAsian));
            string json=preset.ToJson();
            string old=Legacy(json);
            Assert.That(old,Is.Not.EqualTo(json));
            StringAssert.Contains("\"caucasian\"",old);
            // Old keys load as the new fields and save under the new names.
            var loaded=CharacterPreset.FromJson(old);
            Assert.That(loaded.ToJson(),Is.EqualTo(json));
            Assert.That(loaded.build.Face.Serialize(),Is.EqualTo(preset.build.Face.Serialize()));
            // The same holds for a single build and a single face.
            Assert.That(Build.Parse(Legacy(preset.build.Serialize())).Serialize(),Is.EqualTo(preset.build.Serialize()));
            Assert.That(FaceSpec.Load(Legacy(preset.build.Face.Serialize())).Serialize(),Is.EqualTo(preset.build.Face.Serialize()));
            // Compact JSON as written by hand or by another tool.
            string compact=Legacy(JsonUtility.ToJson(preset,false));
            Assert.That(CharacterPreset.FromJson(compact).ToJson(),Is.EqualTo(json));
        }

        [Test]
        public void LegacyAndRenamedKeyTogetherFail()
        {
            string json=CharacterPreset.Random(5).ToJson().Replace("\"eastAsian\"","\"asian\": 0.0, \"eastAsian\"");
            Assert.Throws<FormatException>(()=>CharacterPreset.FromJson(json));
            string face=CharacterPreset.Random(5).build.Face.Serialize().Replace("\"european\"","\"caucasian\":0,\"european\"");
            Assert.Throws<FormatException>(()=>FaceSpec.Load(face));
        }

        [Test]
        public void JsonRoundTripAndLegacyJsonBuildTheSameCharacter()
        {
            var preset=Mixed(1841);
            string json=preset.ToJson();
            using var fromNew=CharacterPreset.FromJson(json).Create();
            using var fromOld=CharacterPreset.FromJson(Legacy(json)).Create();
            Assert.That(fromOld.CurrentFace.Serialize(),Is.EqualTo(fromNew.CurrentFace.Serialize()));
            var a=Vertices(fromNew);
            var b=Vertices(fromOld);
            Assert.That(a.Length,Is.GreaterThan(0));
            Assert.That(b,Is.EqualTo(a));
        }
    }
}
