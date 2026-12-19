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
    }
}
