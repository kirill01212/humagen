using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using NUnit.Framework;
using UnityEngine;

namespace PapaNov.Humagen.Tests
{
    public sealed class FaceShapeTests
    {
        // Frozen 1.3.0 inputs. R000 was saved as a character, G0 as a single face.
        const string LegacyCharacter =
            @"{""build"": {""Sex"": 0.6387661695480347,""Height"": 1.542990803718567,""Mass"": 49.68678283691406,""Muscle"":" +
            @"0.3370029628276825,""Frame"": 0.16471946239471436,""Delta"": {""values"": [-0.02684278041124344,-0.04584892094135284" +
            @"7,0.09193957597017288,0.0656939223408699,-0.019591370597481729,0.03513776883482933,0.10027439147233963,-0.0505" +
            @"0714686512947,-0.02939210645854473,0.036242611706256869,-0.02033536322414875,0.027642060071229936,0.0038521019" +
            @"741892816]},""Face"": {""version"": 1,""seed"": 0,""sex"": 0.6387661695480347,""bmi"": 20.869604110717775,""european"":" +
            @"1.0,""african"": 0.0,""eastAsian"": 0.0,""jaw"": -0.24887621402740479,""chin"": -1.0,""cheekbones"":" +
            @"0.5352952480316162,""nose"": 0.30680176615715029,""noseWidth"": -0.42625048756599429,""eyeSpacing"":" +
            @"0.3070448935031891,""eyeSize"": -0.2747955024242401,""brows"": -0.5346248745918274,""lips"":" +
            @"0.18056133389472962,""ears"": 0.4307606816291809,""forehead"": 0.47163745760917666,""eyeTilt"":" +
            @"-0.49126744270324709,""jawAngle"": 0.25999999046325686,""jawDrop"": 0.18000000715255738,""projection"":" +
            @"0.30000001192092898,""underbite"": 0.0,""cleft"": 0.3199999928474426,""cheekHollow"":" +
            @"-0.27000001072883608,""cheekVolume"": -0.23000000417232514,""cheekHeight"": 0.07999999821186066,""temple"":" +
            @"0.05000000074505806,""fullness"": -0.11999999731779099,""mouthDepth"": -0.10999999940395355,""mouthWidth"":" +
            @"0.3199999928474426,""corners"": -0.12999999523162843,""browDepth"": 0.27000001072883608,""eyeBag"":" +
            @"0.3400000035762787,""lidFold"": -0.33000001311302187,""square"": 0.4000000059604645,""rectangular"":" +
            @"0.07999999821186066,""diamond"": 0.0,""age"": 0.46000000834465029,""hair"": 0,""beard"": 3,""skinRGB"":" +
            @"13666400,""hairRGB"": 3481885,""irisRGB"": 2441532}},""outfit"": [""thermal-base"",""deck-shoes""],""detail"": 0}";

        const string LegacyFace =
            @"{""version"":1,""seed"":0,""sex"":0.9572223,""bmi"":31.7032585,""european"":0.7030012,""african"":0.105781376,""eastAsian"":" +
            @"0.191217422,""jaw"":0.337599427,""chin"":0.06677382,""cheekbones"":-0.240418687,""nose"":0.109185316,""noseWidth"":-0.81" +
            @"5778732,""eyeSpacing"":-0.580032945,""eyeSize"":0.207868412,""brows"":-0.5192846,""lips"":0.393166244,""ears"":-0.023103" +
            @"1,""forehead"":-0.416572541,""eyeTilt"":0.144717142,""jawAngle"":0.23331061,""jawDrop"":0.167299777,""projection"":0.387" +
            @"741953,""underbite"":0.09477241,""cleft"":-0.08572685,""cheekHollow"":-0.14385806,""cheekVolume"":0.101908751,""cheekHe" +
            @"ight"":-0.0752583742,""temple"":-0.1731078,""fullness"":0.281446248,""mouthDepth"":-0.309418559,""mouthWidth"":0.188638" +
            @"5,""corners"":0.10059613,""browDepth"":0.145403191,""eyeBag"":-0.320112377,""lidFold"":-0.133974358,""square"":0.0743196" +
            @"9,""rectangular"":0.07800819,""diamond"":0.223120064,""age"":0.479174465,""hair"":1,""beard"":0,""skinRGB"":13605754,""hair" +
            @"RGB"":6372905,""irisRGB"":5127478}";

        // HM08 node and direction of travel for each positive control.
        static readonly (string name, int node, Vector3 direction)[] Landmarks = {
            ("faceBreadth", 11813, Vector3.right),
            ("midfaceHeight", 304, Vector3.down),
            ("faceTaper", 5187, Vector3.left),
            ("foreheadSlope", 239, Vector3.forward),
            ("foreheadWidth", 5234, Vector3.left),
            ("browAngle", 209, Vector3.down),
            ("browArch", 204, Vector3.up),
            ("eyeDepth", 3, Vector3.forward),
            ("eyeLevel", 1, Vector3.up),
            ("eyeWidth", 102, Vector3.right),
            ("lidOpening", 1, Vector3.up),
            ("lidHood", 90, Vector3.forward),
            ("noseLength", 300, Vector3.down),
            ("noseProjection", 297, Vector3.forward),
            ("bridgeWidth", 214, Vector3.left),
            ("bridgeHeight", 132, Vector3.forward),
            ("noseHump", 164, Vector3.forward),
            ("tipAngle", 297, Vector3.up),
            ("tipWidth", 7045, Vector3.right),
            ("nostrilFlare", 288, Vector3.left),
            ("cheekProjection", 219, Vector3.forward),
            ("cheekPadWidth", 11926, Vector3.left),
            ("upperLipHeight", 455, Vector3.up),
            ("lowerLipHeight", 490, Vector3.down),
            ("cupidsBow", 461, Vector3.up),
            ("mouthLevel", 370, Vector3.up),
            ("philtrumDepth", 5342, Vector3.back),
            ("chinTaper", 5222, Vector3.right),
            ("chinPad", 733, Vector3.forward),
            ("jawWidth", 740, Vector3.left),
            ("jawCornerDepth", 740, Vector3.forward),
            ("jawLineCurve", 3697, Vector3.down),
            ("earHeight", 5413, Vector3.up),
            ("earSpread", 5439, Vector3.left),
            ("earLobe", 5450, Vector3.down),
            ("submentalFullness", 783, Vector3.forward),
            ("noseOffset", 297, Vector3.right),
            ("cornerSkew", 7182, Vector3.up),
            ("jowlFullness", 5298, Vector3.down),
            ("nasolabialDepth", 5258, Vector3.back),
        };

        static Figure.HeadData Head(Figure model) =>
            (Figure.HeadData)typeof(Figure).GetField("headData", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(model);

        static void Neutral(FaceSpec face)
        {
            Assert.That(face.shapeProfile, Is.Zero);
            foreach (var group in FaceSpec.Groups)
                foreach (var axis in group.controls)
                    Assert.That(axis.read(ref face), Is.Zero, axis.key);
        }

        [Test]
        public void SavedInputsFrom130LoadOnProtectedMorphBase()
        {
            var preset = CharacterPreset.FromJson(LegacyCharacter);
            int begin = LegacyCharacter.IndexOf('{', 1);
            var body = Build.Parse(LegacyCharacter.Substring(begin, LegacyCharacter.IndexOf(",\"outfit\"", StringComparison.Ordinal) - begin));
            Neutral(body.Face);
            Neutral(preset.build.Face);
            Assert.That(body.Face.Serialize(), Is.EqualTo(preset.build.Face.Serialize()));
            var earlier = LegacyCharacter.Replace("european", "caucasian").Replace("eastAsian", "asian");
            Assert.That(CharacterPreset.FromJson(earlier).ToJson(), Is.EqualTo(preset.ToJson()));
            using var character = preset.Create();
            CheckMesh(Head(character));

            var standalone = FaceSpec.Load(LegacyFace);
            Neutral(standalone);
            var early = LegacyFace.Replace("european","caucasian").Replace("eastAsian","asian");
            Assert.That(FaceSpec.Load(early).Serialize(), Is.EqualTo(standalone.Serialize()));
            using var example = CharacterPreset.Example(0).Create();
            example.SetFace(standalone);
            CheckMesh(Head(example));
            var shape = Head(example).rest;
            standalone.shapeProfile = 1;
            example.SetFace(standalone);
            Assert.That(Head(example).rest.SequenceEqual(shape), Is.True, "Profile must not reapply sex to the skin");
        }

        [Test]
        public void OptionalTailStillRequiresEveryOriginalField()
        {
            var parts = LegacyFace.Trim('{','}').Split(',');
            Assert.That(parts.Length, Is.EqualTo(44));
            foreach (string part in parts)
            {
                string incomplete = "{" + string.Join(",", parts.Where(x => x != part)) + ",\"noseHump\":1}";
                Assert.Throws<FormatException>(() => FaceSpec.Load(incomplete));
            }
            string prefix = LegacyFace.TrimEnd('}') + ",\"noseHump\":1";
            Assert.That(FaceSpec.Load(prefix + "}").noseHump, Is.EqualTo(1));
            Assert.Throws<FormatException>(() => FaceSpec.Load(prefix + ",\"noseHump\":0}"));
            Assert.Throws<FormatException>(() => FaceSpec.Load(prefix + ",\"unexpected\":0}"));
        }

        [Test]
        public void FaceLayoutAndJsonDomains()
        {
            Assert.That(Marshal.OffsetOf<FaceSpec>(nameof(FaceSpec.hairline)).ToInt32(), Is.EqualTo(372));
            Assert.That(Marshal.OffsetOf<FaceSpec>(nameof(FaceSpec.templeRecession)).ToInt32(), Is.EqualTo(376));
            Assert.That(Marshal.OffsetOf<FaceSpec>(nameof(FaceSpec.hairVolume)).ToInt32(), Is.EqualTo(380));
            Assert.That(Marshal.OffsetOf<FaceSpec>(nameof(FaceSpec.browThickness)).ToInt32(), Is.EqualTo(384));
            Assert.That(Marshal.OffsetOf<FaceSpec>(nameof(FaceSpec.browPeak)).ToInt32(), Is.EqualTo(388));
            Assert.That(Marshal.OffsetOf<FaceSpec>(nameof(FaceSpec.lidSkew)).ToInt32(), Is.EqualTo(392));
            Assert.That(Marshal.SizeOf<FaceSpec>(), Is.EqualTo(396));
            Assert.That(Marshal.OffsetOf<FaceSpec>("shapeProfile").ToInt32(), Is.EqualTo(336));
            foreach (var bad in new[] { -1, 2 })
                Assert.Throws<ArgumentOutOfRangeException>(() =>
                    FaceSpec.Load(LegacyFace.TrimEnd('}') + ",\"shapeProfile\":" + bad + "}"));
            Assert.That(Marshal.OffsetOf<FaceSpec>("age").ToInt32(), Is.EqualTo(152));
            var controls = FaceSpec.Groups.SelectMany(g => g.controls).ToArray();
            var manual = new[] {
                "browWeight", "lashWeight", "lipTint", "lipPress",
                "lowerMidfaceHeight", "innerEyeFold", "jawSquareness", "columella",
                "hairline", "templeRecession", "hairVolume",
                "browThickness", "browPeak", "lidSkew"
            };
            Assert.That(controls.Where(c => c.spread > 0).Select(c => c.key), Is.EqualTo(Landmarks.Select(a => a.name)));
            Assert.That(controls.Where(c => c.spread == 0).Select(c => c.key), Is.EquivalentTo(manual));
            int generated = 0;
            var preset = CharacterPreset.Example(0);
            for (int i = 0; i < controls.Length; i++)
            {
                var axis = controls[i];
                int offset = axis.spread == 0 ? 340 + 4 * Array.IndexOf(manual, axis.key) : 176 + 4 * generated++;
                Assert.That(Marshal.OffsetOf<FaceSpec>(axis.key).ToInt32(), Is.EqualTo(offset));
                foreach (float v in new[] { -1f, 0, 1 })
                {
                    axis.read(ref preset.build.Face) = v;
                    string json = preset.build.Face.Serialize();
                    Assert.That(FaceSpec.Load(json).Serialize(), Is.EqualTo(json));
                    Assert.That(Build.Parse(preset.build.Serialize()).Face.Serialize(), Is.EqualTo(json));
                    Assert.That(CharacterPreset.FromJson(preset.ToJson()).build.Face.Serialize(), Is.EqualTo(json));
                }
                foreach (float bad in new[] { -1.001f, 1.001f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
                {
                    axis.read(ref preset.build.Face) = bad;
                    Assert.Throws<ArgumentOutOfRangeException>(() => preset.build.Face.Validate());
                }
                string invalid = LegacyFace.TrimEnd('}') + ",\"" + axis.key + "\":1.001}";
                Assert.Throws<ArgumentOutOfRangeException>(() => FaceSpec.Load(invalid));
                axis.read(ref preset.build.Face) = 0;
            }
        }

        [Test]
        public void SeededGenerationKeepsGroomingAndMeasurements()
        {
            for (int seed=0; seed<16; seed++)
            {
                var preset = CharacterPreset.Random(seed);
                var body = preset.build;
                Assert.That(body.Face.sex, Is.EqualTo(body.Sex));
                Assert.That(body.Face.shapeProfile, Is.EqualTo(1));
                Assert.That(body.Face.columella, Is.Zero);
                var standalone = FaceSpec.Generate(FaceSpec.Version, seed);
                Assert.That(standalone.columella, Is.Zero);
                foreach (var face in new[] { body.Face, standalone })
                {
                    Assert.That(face.hairline, Is.Zero);
                    Assert.That(face.templeRecession, Is.Zero);
                    Assert.That(face.hairVolume, Is.Zero);
                }
                Assert.That(FaceSpec.Load(body.Face.Serialize()).shapeProfile, Is.EqualTo(1));
                Assert.That(CharacterPreset.FromJson(preset.ToJson()).ToJson(), Is.EqualTo(preset.ToJson()));
                Assert.That(FaceSpec.Generate(FaceSpec.Version, seed).shapeProfile, Is.Zero);
                Assert.That(body.Face.african, Is.GreaterThan(0));
                Assert.That(body.Face.eastAsian, Is.GreaterThan(0));
                Assert.That(body.Face.european, Is.GreaterThan(0));
            }
            var original = CharacterPreset.FromJson(LegacyCharacter);
            var next = CharacterPreset.Random(0);
            Assert.That(next.outfit, Is.EqualTo(original.outfit));
            Assert.That(next.build.Frame, Is.EqualTo(original.build.Frame));
            Assert.That(next.build.Muscle, Is.EqualTo(original.build.Muscle));
            for (var key = Measure.Shoulders; key <= Measure.Foot; key++)
                Assert.That(next.build.Delta[key], Is.EqualTo(original.build.Delta[key]));
            Assert.That(next.build.Face.hair, Is.EqualTo(Build.Random(0).Face.hair));
            var kitSkins = Enumerable.Range(1, 4).Select(id => FaceSpec.Preset(id).skinRGB).ToArray();
            Assert.That(kitSkins, Does.Contain(next.build.Face.skinRGB));
            Assert.That(kitSkins.Distinct().Count(), Is.EqualTo(4));
            foreach (int rgb in kitSkins)
            {
                float r = (rgb >> 16) & 255, g = (rgb >> 8) & 255, b = rgb & 255;
                Assert.That(r / g, Is.InRange(1.15f, 1.48f), "Natural skin R/G");
                Assert.That(b / g, Is.InRange(0.72f, 0.92f), "Natural skin B/G");
            }
        }

        [Test]
        public void RandomAndGenerateAreDeterministicAndSatisfyR6()
        {
            for (int seed = 0; seed < 32; seed++)
            {
                Assert.That(CharacterPreset.Random(seed).ToJson(), Is.EqualTo(CharacterPreset.Random(seed).ToJson()));
                Assert.That(FaceSpec.Generate(FaceSpec.Version, seed).Serialize(),
                    Is.EqualTo(FaceSpec.Generate(FaceSpec.Version, seed).Serialize()));
            }

            var rnd = new FaceSpec[128];
            var gen = new FaceSpec[128];
            for (int seed = 0; seed < 128; seed++)
            {
                rnd[seed] = CharacterPreset.Random(seed).build.Face;
                gen[seed] = FaceSpec.Generate(FaceSpec.Version, seed);
            }
            var controls = FaceSpec.Groups.SelectMany(g => g.controls).ToArray();
            Assert.That(controls.Length, Is.EqualTo(54));
            for (int axis = 0; axis < controls.Length; axis++)
            {
                float rMin = float.PositiveInfinity, rMax = float.NegativeInfinity;
                float gMin = float.PositiveInfinity, gMax = float.NegativeInfinity;
                for (int seed = 0; seed < 128; seed++)
                {
                    float rv = controls[axis].read(ref rnd[seed]);
                    Assert.That(rv, Is.InRange(-1f, 1f), controls[axis].key);
                    rMin = Mathf.Min(rMin, rv); rMax = Mathf.Max(rMax, rv);
                    float gv = controls[axis].read(ref gen[seed]);
                    Assert.That(gv, Is.InRange(-1f, 1f), controls[axis].key);
                    gMin = Mathf.Min(gMin, gv); gMax = Mathf.Max(gMax, gv);
                }
                if (controls[axis].spread == 0)
                {
                    Assert.That(new[] { rMin, rMax, gMin, gMax }, Is.All.EqualTo(0f), controls[axis].key);
                    continue;
                }
                Assert.That(rMax - rMin, Is.GreaterThan(0.1f), controls[axis].key + " random spread");
                Assert.That(gMax - gMin, Is.GreaterThan(0.1f), controls[axis].key + " generate spread");
            }

            int female = 0, male = 0, middle = 0;
            float euMin = float.PositiveInfinity, euMax = float.NegativeInfinity;
            float afMin = float.PositiveInfinity, afMax = float.NegativeInfinity;
            float eaMin = float.PositiveInfinity, eaMax = float.NegativeInfinity;
            bool leadFemale = false, leadMale = false;
            for (int seed = 0; seed < 128; seed++)
            {
                var preset = CharacterPreset.Random(seed);
                var f = preset.build.Face;
                if (f.sex > .25f && f.sex < .75f) middle++;
                if (f.sex >= 0.75f) female++;
                if (f.sex <= 0.25f) male++;
                if (seed < 16 && f.sex >= 0.7f) leadFemale = true;
                if (seed < 16 && f.sex <= 0.3f) leadMale = true;
                if (f.sex >= 0.5f) Assert.That(f.beard, Is.EqualTo(BeardStyle.Shaved), "beard on female seed " + seed);
                Assert.That(f.european + f.african + f.eastAsian, Is.EqualTo(1f).Within(1e-6f), "bases seed " + seed);
                euMin = Mathf.Min(euMin, f.european); euMax = Mathf.Max(euMax, f.european);
                afMin = Mathf.Min(afMin, f.african); afMax = Mathf.Max(afMax, f.african);
                eaMin = Mathf.Min(eaMin, f.eastAsian); eaMax = Mathf.Max(eaMax, f.eastAsian);
                Build.Resolve(preset.build);
                preset.ToJson(); // outfit validity
            }
            Assert.That(female, Is.GreaterThanOrEqualTo(25), "female share");
            Assert.That(male, Is.GreaterThanOrEqualTo(25), "male share");
            Assert.That(euMax - euMin, Is.GreaterThan(0.5f), "european spread");
            Assert.That(afMax - afMin, Is.GreaterThan(0.5f), "african spread");
            Assert.That(eaMax - eaMin, Is.GreaterThan(0.5f), "eastAsian spread");
            Assert.That(middle, Is.InRange(10, 62));
            var women = rnd.Where(f => f.sex >= .5f).ToArray();
            var men = rnd.Where(f => f.sex < .5f).ToArray();
            Assert.That(women.Length, Is.InRange(42, 86));
            Assert.That(women.Average(f => f.jawWidth), Is.LessThan(men.Average(f => f.jawWidth)));
            Assert.That(women.Average(f => f.chinTaper), Is.GreaterThan(men.Average(f => f.chinTaper)));
            Assert.That(women.Average(f => f.noseLength), Is.LessThan(men.Average(f => f.noseLength)));
            Assert.That(women.Average(f => f.upperLipHeight), Is.GreaterThan(men.Average(f => f.upperLipHeight)));
            Assert.That(leadFemale, Is.True, "sheet 01 female");
            Assert.That(leadMale, Is.True, "sheet 01 male");
        }

        [Test]
        public void MouthHasSeparateWallsAndOverlappingProjection()
        {
            using var model = CharacterPreset.Example(0).Create();
            var f = CharacterPreset.Random(13).build.Face;
            f.sex = 0;
            f.eastAsian = 1;
            f.european = f.african = 0;
            f.age = 11f / 57;
            foreach (float level in new[] { -1f, 0f, 1f })
            {
                f.mouthLevel = level;
                model.SetFace(f);
                var p = Head(model).rest;
                // Central upper and lower walls on rings 2, 3 and 4.
                foreach (var (top, bottom) in new[] { (474,493), (520,523), (537,540) })
                    Assert.That(p[top].y - p[bottom].y, Is.GreaterThan(.0003f));
                Assert.That(p[540].y, Is.GreaterThan(p[474].y), "Daylight through the contact");
                Assert.That(p[474].z, Is.GreaterThan(p[540].z));
            }
        }

        [Test]
        public void CupidsBowCarriesBothLipWallsAndTintFollowsTheCurrentSkin()
        {
            using var model = CharacterPreset.Example(0).Create();
            var f = model.CurrentFace;
            foreach (float width in new[] { -.5f, .5f })
            {
                f.mouthWidth = width;
                float previous = float.NegativeInfinity;
                foreach (float bow in new[] { -1f, -.5f, 0f, .5f, 1f })
                {
                    f.cupidsBow = bow;
                    f.lipTint = -bow;
                    f.skinRGB = width > 0 ? 0x664538 : 0xd49c80;
                    model.SetFace(f);
                    var head = Head(model);
                    var p = head.rest;
                    // Both sides of the first inner ring, about two fifths of the
                    // way across the mouth. Measure relative to the centre.
                    float arc = .5f * (p[470].y + p[481].y - p[474].y - p[493].y);
                    Assert.Greater(arc, previous);
                    previous = arc;
                    Assert.Greater(p[470].y, p[481].y);
                    Assert.Greater(p[540].y, p[474].y);
                    var material = model.Root.GetComponentsInChildren<SkinnedMeshRenderer>()
                        .Single(r => r.sharedMesh == head.mesh).sharedMaterial;
                    var expected = new Vector4((f.skinRGB >> 16) / 255f,
                        ((f.skinRGB >> 8) & 255) / 255f, (f.skinRGB & 255) / 255f, f.lipTint);
                    Assert.AreEqual(expected, material.GetVector("_LipBase"));
                }
            }
        }

        [Test]
        public void CompressedNasalWingClearsTheSill()
        {
            using var model = CharacterPreset.Example(0).Create();
            var f = CharacterPreset.Random(26).build.Face;
            f.sex = 0;
            f.african = 1;
            f.european = f.eastAsian = 0;
            f.age = 2f / 57;
            foreach (float angle in new[] { -.5f, 0f, .5f })
            {
                f.tipAngle = angle;
                model.SetFace(f);
                var p = Head(model).rest;
                Assert.That(p[348].y - p[332].y, Is.GreaterThan(.002f));
                Assert.That(p[348].z, Is.GreaterThan(p[332].z));
            }
        }

        [Test]
        public void EditedNoseNormalFollowsTheSurface()
        {
            using var model = CharacterPreset.Example(0).Create();
            var f = model.CurrentFace;
            f.tipAngle = .7f;
            model.SetFace(f);
            var head = Head(model);
            var vertices = head.mesh.vertices;
            var indices = head.mesh.triangles;
            var tip = head.rest[297];
            var sum = Vector3.zero;
            for (int i = 0; i < head.skinIndices; i += 3)
            {
                var a = vertices[indices[i]];
                var b = vertices[indices[i+1]];
                var c = vertices[indices[i+2]];
                if (a.Equals(tip) || b.Equals(tip) || c.Equals(tip))
                    sum += Vector3.Cross(b - a, c - a);
            }
            var normal = head.mesh.normals[Array.IndexOf(vertices, tip)];
            Assert.That(Vector3.Angle(normal, sum), Is.LessThan(.1f));
        }

        [Test]
        public void ShallowBridgeRetainsTipProjectionAndTravel()
        {
            using var model = CharacterPreset.Example(0).Create();
            var f = CharacterPreset.Random(11).build.Face;
            f.sex = 1;
            f.eastAsian = 1;
            f.european = f.african = 0;
            f.age = 6f / 57;
            model.SetFace(f);
            var rest = Head(model).rest;
            Assert.That(rest[297].y, Is.GreaterThan(rest[348].y), "Tip covers the alar return");
            float last = .015f;
            foreach (float value in new[] { -1f, -.5f, 0f, .5f, 1f })
            {
                f.noseProjection = value;
                model.SetFace(f);
                var p = Head(model).rest;
                float reach = p[297].z - .5f * (p[0].z + p[6784].z);
                Assert.That(reach, Is.GreaterThan(last + .00025f));
                last = reach;
            }
        }

        static void CheckMesh(Figure.HeadData data)
        {
            Assert.That(data.skinCount, Is.EqualTo(4475));
            Assert.That(data.skinIndices, Is.EqualTo(8512*3));
            var mesh = data.mesh;
            var vertices = mesh.vertices;
            var indices = mesh.triangles;
            foreach (var p in vertices)
                if (!float.IsFinite(p.sqrMagnitude)) Assert.Fail("Nonfinite vertex");
            for (int i = 0; i < data.skinIndices; i += 3)
            {
                var a = vertices[indices[i]];
                var normal = Vector3.Cross(vertices[indices[i+1]] - a, vertices[indices[i+2]] - a);
                if (normal.sqrMagnitude <= 0) Assert.Fail("Collapsed triangle " + i/3);
            }
            Assert.That(data.rest[474].y - data.rest[493].y, Is.InRange(.0003f, .003f), "Lip contact");
            Assert.That(mesh.GetBlendShapeFrameCount(0), Is.EqualTo(2));
            // Test the middle column of the two opposing eyelid margins.
            // A full blink leaves the narrow parting from Tailor.Close.
            int Vertex(int node) => Array.IndexOf(vertices, data.rest[node]);
            var pairs = new[] { (Vertex(0), Vertex(44)), (Vertex(6784), Vertex(6828)) };
            var delta = new Vector3[mesh.vertexCount];
            for (int frame = 0; frame < 2; frame++)
            {
                mesh.GetBlendShapeFrameVertices(0, frame, delta, null, null);
                foreach (var (a,b) in pairs)
                {
                    float gap = vertices[a].y - vertices[b].y;
                    float now = gap + delta[a].y - delta[b].y;
                    Assert.That(gap, Is.GreaterThan(.001f));
                    Assert.That(now, Is.EqualTo(frame == 0 ? (gap + .00022f)/2 : .00022f).Within(1e-6f));
                }
                Assert.That(delta.All(d => float.IsFinite(d.sqrMagnitude)), Is.True);
            }
        }

        [Test]
        public void TiltedUpperLidsKeepClearanceOnBothSidesOfTheFold()
        {
            using var model = CharacterPreset.Example(0).Create();
            foreach (var source in new[] { CharacterPreset.Random(5).build.Face, FaceSpec.Generate(FaceSpec.Version, 123) })
            {
                var face = source;
                face.brows = -.6f;
                face.eyeBag = .6f;
                foreach (float tilt in new[] { -.5f, -.75f, -1f })
                {
                    face.eyeTilt = tilt;
                    model.SetFace(face);
                    var p = Head(model).rest;
                    // HM08 upper lid, nasal half. The fixed orbital wall must
                    // clear both mobile rows before the closing stroke.
                    foreach (var (wall, socket, inner) in new[] {
                        (1126, 1100, 1074), (1125, 1099, 1073),
                        (7818, 7792, 7766), (7817, 7791, 7765) })
                        Assert.That(p[wall].y - Mathf.Max(p[socket].y, p[inner].y), Is.AtLeast(.000349f));
                    Assert.That(p[6930].y - p[6874].y, Is.AtLeast(.000099f));
                }
            }
        }

        [Test]
        public void LowerFaceVolumeMovesInDepthAndKeepsTheNeckSeam()
        {
            using var model = CharacterPreset.Example(0).Create();
            var seam = Head(model).rest[797];
            foreach (int seed in new[] { 131, 139 })
            {
                var source = CharacterPreset.Random(seed).build.Face;
                float cheek = 0, projection = 0, shelf = float.PositiveInfinity;
                foreach (float value in new[] { -1f, -.5f, 0f, .5f, 1f })
                {
                    var f = source;
                    f.cheekVolume = value;
                    model.SetFace(f);
                    var p = Head(model).rest;
                    Assert.That(p[5300].z, Is.GreaterThan(cheek), $"Cheek {seed} at {value}");
                    cheek = p[5300].z;

                    f = source;
                    f.chinPad = value;
                    model.SetFace(f);
                    p = Head(model).rest;
                    float roll = p[733].z - p[780].z;
                    Assert.That(roll, Is.GreaterThan(projection + .002f), $"Chin {seed} at {value}");
                    projection = roll;

                    f = source;
                    f.submentalFullness = value;
                    model.SetFace(f);
                    p = Head(model).rest;
                    Assert.That(p[783].y, Is.LessThan(shelf - .001f), $"Underside {seed} at {value}");
                    Assert.That(p[797], Is.EqualTo(seam));
                    shelf = p[783].y;
                }
            }
        }

        [Test]
        public void EarAndChinSpreadCurvatureAcrossTheCrest()
        {
            using var model = CharacterPreset.Example(0).Create();
            foreach (int seed in new[] { 131, 139 })
            {
                model.SetFace(CharacterPreset.Random(seed).build.Face);
                var p = Head(model).rest;
                foreach (var (tip, root) in new[] { (5413, 5725), (12012, 12322) })
                    Assert.That(p[tip].y - p[root].y, Is.LessThan(.002f));
                foreach (var (next, outer) in new[] { (744, 746), (7464, 7466) })
                {
                    Vector2 innerEdge = p[next] - p[780];
                    Vector2 outerEdge = p[outer] - p[next];
                    Assert.That(Vector2.Angle(innerEdge, outerEdge), Is.LessThan(15f));
                }
            }
        }

        [Test]
        public void ChinSupportAndRestingLidsPreserveSliderDirection()
        {
            using var model = CharacterPreset.Example(0).Create();
            // Short chins previously reversed jawLineCurve between -0.5 and 0.
            foreach (int seed in new[] { 31, 38, 62, 72 })
            {
                var f = CharacterPreset.Random(seed).build.Face;
                float lastJaw = float.PositiveInfinity, lastGap = 0;
                foreach (float value in new[] { -1f, -.5f, 0f, .5f, 1f })
                {
                    var edited = f;
                    edited.jawLineCurve = value;
                    model.SetFace(edited);
                    float jaw = Head(model).rest[3697].y;
                    Assert.That(jaw, Is.LessThan(lastJaw), $"Jaw {seed} at {value}");
                    lastJaw = jaw;

                    edited = f;
                    edited.lidOpening = value;
                    model.SetFace(edited);
                    var data = Head(model);
                    float gap = data.rest[0].y - data.rest[44].y;
                    Assert.That(gap, Is.GreaterThan(lastGap), $"Aperture {seed} at {value}");
                    lastGap = gap;
                    CheckMesh(data);
                }
            }
        }

        [Test]
        public void ManualControlsFollowTheEditedSurfaceAndReset()
        {
            using var model = CharacterPreset.Example(0).Create();
            var neutral = model.CurrentFace;
            var rest = Head(model).rest;
            var colors = Head(model).mesh.colors32;
            foreach (float value in new[] { -1f, -.5f, .5f, 1f })
            {
                var f = neutral;
                f.lipPress = value;
                model.SetFace(f);
                var pressed = Head(model);
                Assert.That((rest[466].y - pressed.rest[466].y) / value, Is.GreaterThan(.0005f));
                Assert.That((pressed.rest[496].y - rest[496].y) / value, Is.GreaterThan(.0005f));
                Assert.That(pressed.rest[0], Is.EqualTo(rest[0]));
                CheckMesh(pressed);

                f = neutral;
                f.lipTint = value;
                model.SetFace(f);
                var head = Head(model);
                int lip = Array.IndexOf(head.mesh.vertices, head.rest[468]);
                var pigment = head.mesh.colors32[lip];
                Assert.That((pigment.r - colors[lip].r) / value, Is.GreaterThan(5));
                Assert.That((pigment.g - colors[lip].g) / value, Is.LessThan(-5));
                var before = head.mesh.vertices;
                foreach (var key in new[] { "lashWeight", "browWeight", "browThickness", "browPeak" })
                {
                    var edited = neutral;
                    if (key == "lashWeight") edited.lashWeight = value;
                    else if (key == "browWeight") edited.browWeight = value;
                    else if (key == "browThickness") edited.browThickness = value;
                    else edited.browPeak = value;
                    model.SetFace(edited);
                    var after = Head(model).mesh.vertices;
                    Assert.That(Head(model).rest.SequenceEqual(rest), Is.True, key);
                    Assert.That(after.Length, Is.EqualTo(before.Length));
                    Assert.That(Enumerable.Range(0, after.Length).Count(i =>
                        Vector3.Distance(after[i], before[i]) > .0001f), Is.GreaterThan(100), key);
                    CheckMesh(Head(model));
                }
                // Lid asymmetry moves the two upper lids in opposite directions.
                {
                    var edited = neutral;
                    edited.lidSkew = value;
                    model.SetFace(edited);
                    var skewed = Head(model);
                    float leftDelta = skewed.rest[0].y - rest[0].y;
                    float rightDelta = skewed.rest[6784].y - rest[6784].y;
                    Assert.That(leftDelta * rightDelta, Is.LessThan(0f), "lidSkew " + value);
                    Assert.That(Mathf.Abs(leftDelta), Is.GreaterThan(.00005f), "lidSkew");
                    Assert.That(Mathf.Abs(rightDelta), Is.GreaterThan(.00005f), "lidSkew");
                    float leftGap = skewed.rest[0].y - skewed.rest[44].y;
                    float rightGap = skewed.rest[6784].y - skewed.rest[6828].y;
                    float neutralGapDiff = (rest[0].y - rest[44].y) - (rest[6784].y - rest[6828].y);
                    Assert.That(Mathf.Abs((leftGap - rightGap) - neutralGapDiff), Is.GreaterThan(.0001f), "lidSkew");
                    CheckMesh(skewed);
                    model.SetFace(neutral);
                    Assert.That(Head(model).rest.SequenceEqual(rest), Is.True, "lidSkew reset");
                }
                model.SetFace(neutral);
                Assert.That(Head(model).rest.SequenceEqual(rest), Is.True);
                Assert.That(Head(model).mesh.colors32.SequenceEqual(colors), Is.True);
            }
            // Manual brow and lid controls stay zero in generated faces.
            for (int seed = 0; seed < 32; seed++)
            {
                var rnd = CharacterPreset.Random(seed).build.Face;
                Assert.That(rnd.browThickness, Is.EqualTo(0f), "browThickness seed " + seed);
                Assert.That(rnd.browPeak, Is.EqualTo(0f), "browPeak seed " + seed);
                Assert.That(rnd.lidSkew, Is.EqualTo(0f), "lidSkew seed " + seed);
                var gen = FaceSpec.Generate(FaceSpec.Version, seed);
                Assert.That(gen.browThickness, Is.EqualTo(0f), "browThickness seed " + seed);
                Assert.That(gen.browPeak, Is.EqualTo(0f), "browPeak seed " + seed);
                Assert.That(gen.lidSkew, Is.EqualTo(0f), "lidSkew seed " + seed);
            }
        }

        [Test]
        public void TempleCheekAndJawWidthMoveTheSideOfTheHead()
        {
            using var model = CharacterPreset.Example(0).Create();
            foreach (int seed in new[] { 13, 38, 72 })
            {
                var basis = CharacterPreset.Random(seed).build.Face;
                float lastTemple = 0, lastCheek = 0, lastJaw = 0;
                foreach (float value in new[] { -1f, -.5f, 0f, .5f, 1f })
                {
                    var f = basis;
                    f.foreheadWidth = value;
                    model.SetFace(f);
                    var p = Head(model).rest;
                    // The old forehead brush stopped at the lateral brow.
                    float temple = p[11999].x;
                    Assert.That(temple, Is.GreaterThan(lastTemple + .0004f));
                    lastTemple = temple;

                    f = basis;
                    f.faceBreadth = value;
                    model.SetFace(f);
                    float cheek = Head(model).rest[11813].x;
                    Assert.That(cheek, Is.GreaterThan(lastCheek + .0002f));
                    lastCheek = cheek;

                    f = basis;
                    f.jawWidth = value;
                    model.SetFace(f);
                    float jaw = -Head(model).rest[740].x;
                    Assert.That(jaw, Is.GreaterThan(lastJaw + .0001f));
                    lastJaw = jaw;
                }
            }
        }

        [Test]
        public void ManualProportionsFollowLandmarksThroughTheFullRange()
        {
            using var model = CharacterPreset.Example(0).Create();
            var neutral = model.CurrentFace;
            var rest = Head(model).rest;
            var controls = FaceSpec.Groups.SelectMany(group => group.controls);
            var landmarks = new (string name, int node, Vector3 direction)[] {
                (nameof(FaceSpec.lowerMidfaceHeight), 468, Vector3.down),
                (nameof(FaceSpec.innerEyeFold), 66, Vector3.left),
                (nameof(FaceSpec.jawSquareness), 740, Vector3.left),
                (nameof(FaceSpec.columella), 317, Vector3.down),
            };
            foreach (var (name, node, direction) in landmarks)
            {
                var axis = controls.Single(c => c.key == name);
                float previous = float.NegativeInfinity;
                foreach (float value in new[] { -1f, -.5f, 0f, .5f, 1f })
                {
                    var f = neutral;
                    axis.read(ref f) = value;
                    model.SetFace(f);
                    var head = Head(model);
                    CheckMesh(head);
                    float travel = Vector3.Dot(head.rest[node] - rest[node], direction);
                    Assert.That(travel, Is.GreaterThan(previous + .0002f), name);
                    if (value == 0) Assert.That(head.rest.SequenceEqual(rest), Is.True, name);
                    if (name != nameof(FaceSpec.innerEyeFold))
                        Assert.That(head.rest[66], Is.EqualTo(rest[66]), name);
                    if (name != nameof(FaceSpec.lowerMidfaceHeight))
                        Assert.That(head.rest[468], Is.EqualTo(rest[468]), name);
                    previous = travel;
                }
            }
        }

        [Test]
        public void EachControlMovesItsLandmarkAndResets()
        {
            using var model = CharacterPreset.Example(0).Create();
            var neutral = Head(model).rest;
            int i = 0;
            foreach (var group in FaceSpec.Groups)
            foreach (var axis in group.controls)
            {
                if (axis.spread == 0) continue; // Checked separately, including colour and brow fibres.
                var landmark = Landmarks[i++];
                var edited = model.CurrentFace;
                foreach (float sign in new[] { -1f, -.5f, .5f, 1f })
                {
                    axis.read(ref edited) = sign;
                    model.SetFace(edited);
                    var head = Head(model);
                    CheckMesh(head);
                    var delta = head.rest[landmark.node] - neutral[landmark.node];
                    Assert.That(Vector3.Dot(delta, landmark.direction) / sign, Is.GreaterThan(.0004f), axis.key);
                    int changed = Human.Data.ids.Count(k => Vector3.Distance(head.rest[k], neutral[k]) > .0001f);
                    Assert.That(changed, Is.InRange(10, 2300), axis.key);
                }
                axis.read(ref edited) = 0;
                model.SetFace(edited);
                Assert.That(Head(model).rest.SequenceEqual(neutral), Is.True, axis.key);
            }
        }

        [TestCase(-1f, false)]
        [TestCase(1f, false)]
        [TestCase(-1f, true)]
        [TestCase(1f, true)]
        public void ExtremeCombinationsKeepBlinkAndNeck(float sign, bool editProportions)
        {
            using var model = CharacterPreset.Example(1).Create();
            var f = model.CurrentFace;
            f.eyeDepth = f.eyeLevel = f.lidOpening = f.lidHood = f.lidFold = sign;
            f.eyeSize = f.eyeWidth = -sign;
            f.lips = -1;
            f.upperLipHeight = sign;
            f.lowerLipHeight = -sign;
            f.cornerSkew = f.cupidsBow = sign;
            f.tipAngle = f.noseProjection = f.noseLength = f.mouthLevel = sign;
            f.noseWidth = f.nostrilFlare = -1;
            f.ears = -1;
            f.earLobe = 1;
            f.earSpread = sign;
            f.faceBreadth = -sign;
            f.jawWidth = f.submentalFullness = sign;
            if (editProportions)
            {
                f.jawSquareness = f.innerEyeFold = f.columella = sign;
                f.lowerMidfaceHeight = -sign;
            }
            model.SetFace(f);
            CheckMesh(Head(model));
            var layer = model.Root.GetComponentsInChildren<SkinnedMeshRenderer>()
                .Single(r => r.sharedMesh == Head(model).mesh);
            var bone = layer.bones.Single(b => b.name == "Head");
            bone.localRotation *= Quaternion.Euler(12, sign*38, 0);
            foreach (float blink in new[] { 0f, 50f, 100f })
            {
                layer.SetBlendShapeWeight(0, blink);
                FittingTests.Inspect(model);
            }
        }

        // Eyelid corner regression. Both faces below are fully synthetic (seeded
        // Random/Generate presets; no captured data is used). Cover the
        // compressed outer corner with every sweeping control plus the eight
        // manual controls at -1, and the medial lower lid with high eyeBag
        // plus deep-set eyes at neutral and squinted opening.
        [Test]
        public void EyelidCornersKeepClearanceAndAvoidBlinkCrossings()
        {
            float[] outerPhases = { 0f, 1f, 2f, 3f, 4f, 5f, 25f, 50f, 75f, 85f, 100f };
            float[] medialPhases = { 0f, 1f, 2f, 3f, 4f, 5f, 25f, 50f, 75f, 80f, 85f, 90f, 95f, 100f };

            using (var model = CharacterPreset.Example(0).Create())
            {
                var extreme = CharacterPreset.Random(90).build.Face;
                int extremeCount = 0;
                foreach (var group in FaceSpec.Groups)
                foreach (var axis in group.controls)
                {
                    if (axis.spread > 0 || axis.key == nameof(FaceSpec.browWeight) ||
                        axis.key == nameof(FaceSpec.lashWeight) || axis.key == nameof(FaceSpec.lipTint) ||
                        axis.key == nameof(FaceSpec.lipPress) || axis.key == nameof(FaceSpec.lowerMidfaceHeight) ||
                        axis.key == nameof(FaceSpec.innerEyeFold) || axis.key == nameof(FaceSpec.jawSquareness) ||
                        axis.key == nameof(FaceSpec.columella))
                    {
                        axis.read(ref extreme) = -1f;
                        extremeCount++;
                    }
                }
                Assert.That(extremeCount, Is.EqualTo(48), "Outer-corner extreme field count");

                model.SetFace(extreme);
                var head = Head(model);
                CheckMesh(head);
                var rest = head.rest;
                Assert.That(rest[18].y - rest[5078].y, Is.AtLeast(0.00025f), "Left outer corner");
                Assert.That(rest[21].y - rest[27].y, Is.AtLeast(0.00020f), "Left outer corner");
                Assert.That(rest[6802].y - rest[11693].y, Is.AtLeast(0.00025f), "Right outer corner");
                Assert.That(rest[6805].y - rest[6811].y, Is.AtLeast(0.00020f), "Right outer corner");
                AssertNoEyelidCrossings(head, outerPhases);

                foreach (float skew in new[] { -1f, 1f })
                {
                    var skewed = extreme;
                    skewed.lidSkew = skew;
                    model.SetFace(skewed);
                    var skewedHead = Head(model);
                    CheckMesh(skewedHead);
                    AssertNoEyelidCrossings(skewedHead, outerPhases);
                }
            }

            using (var model = CharacterPreset.Example(0).Create())
            {
                var bases = new[] { model.CurrentFace, FaceSpec.Generate(FaceSpec.Version, 11) };
                foreach (var basis in bases)
                foreach (float lid in new[] { 0f, -0.85f })
                {
                    var face = basis;
                    face.eyeBag = 0.95f;
                    face.eyeDepth = -0.95f;
                    face.lidHood = 0.8f;
                    face.lidOpening = lid;
                    model.SetFace(face);
                    var head = Head(model);
                    CheckMesh(head);
                    var rest = head.rest;
                    Assert.That(rest[66].y - rest[69].y, Is.AtLeast(0.00010f), "Left medial corner");
                    Assert.That(rest[6850].y - rest[6853].y, Is.AtLeast(0.00010f), "Right medial corner");
                    AssertMedialCornerTriangle(rest, 4870, 66, 69, 4870, 4869, 66, "left");
                    AssertMedialCornerTriangle(rest, 11488, 6853, 6850, 11488, 6850, 11487, "right");
                    AssertNoEyelidCrossings(head, medialPhases);
                    var layer = model.Root.GetComponentsInChildren<SkinnedMeshRenderer>()
                        .Single(r => r.sharedMesh == head.mesh);
                    foreach (float blink in new[] { 0f, 50f, 100f })
                    {
                        layer.SetBlendShapeWeight(0, blink);
                        FittingTests.Inspect(model);
                    }
                }
            }
        }

        static void AssertMedialCornerTriangle(Vector3[] rest, int a0, int b0, int c0,
            int a1, int b1, int c1, string side)
        {
            var normal0 = Vector3.Cross(rest[b0] - rest[a0], rest[c0] - rest[a0]);
            Assert.That(0.5f * normal0.magnitude, Is.GreaterThan(0.05e-6f), side + " medial triangle area");
            var normal1 = Vector3.Cross(rest[b1] - rest[a1], rest[c1] - rest[a1]);
            Assert.That(Vector3.Angle(normal0, normal1), Is.LessThan(45f), side + " medial normal");
        }

        // Skin-triangle self-intersection around both eyes across the blink.
        // The head mesh has a single skin submesh (see FaceMesh.Tailor), so
        // submesh 0 is the whole skin. Blink position follows the native pose:
        // rest, frame 0 at 50%, frame 1 at 100%, linear in between.
        static void AssertNoEyelidCrossings(Figure.HeadData head, float[] percents)
        {
            var mesh = head.mesh;
            Assert.That(mesh.subMeshCount, Is.EqualTo(1), "Skin submesh");
            var baseVertices = mesh.vertices;
            var triangles = mesh.GetTriangles(0);
            var uv1 = new List<Vector4>();
            mesh.GetUVs(1, uv1);
            int skinTris = 0;
            for (int t = 0; t < triangles.Length; t += 3)
                if (uv1[triangles[t]].z == 5f && uv1[triangles[t + 1]].z == 5f && uv1[triangles[t + 2]].z == 5f)
                    skinTris++;
            Assert.That(skinTris, Is.EqualTo(8512), "Skin triangles");
            Assert.That(mesh.GetBlendShapeFrameCount(0), Is.EqualTo(2), "Blink frames");
            var frame0 = new Vector3[mesh.vertexCount];
            var frame1 = new Vector3[mesh.vertexCount];
            mesh.GetBlendShapeFrameVertices(0, 0, frame0, null, null);
            mesh.GetBlendShapeFrameVertices(0, 1, frame1, null, null);

            // Eye-corner nodes frame both eye openings; centroids within
            // 35 mm of either opening are the eyelid neighbourhood.
            var leftAnchor = 0.5f * (head.rest[66] + head.rest[18]);
            var rightAnchor = 0.5f * (head.rest[6850] + head.rest[6802]);
            var kept = new List<int>(2048);
            for (int t = 0; t < triangles.Length; t += 3)
            {
                if (!(uv1[triangles[t]].z == 5f && uv1[triangles[t + 1]].z == 5f && uv1[triangles[t + 2]].z == 5f))
                    continue;
                var centre = (baseVertices[triangles[t]] + baseVertices[triangles[t + 1]] +
                    baseVertices[triangles[t + 2]]) / 3f;
                if (Vector3.Distance(centre, leftAnchor) < 0.035f ||
                    Vector3.Distance(centre, rightAnchor) < 0.035f)
                    kept.Add(t / 3);
            }
            Assert.That(kept.Count, Is.GreaterThan(100), "Eyelid region");

            var positions = new Vector3[kept.Count * 3];
            var mins = new Vector3[kept.Count];
            var maxs = new Vector3[kept.Count];
            var order = new int[kept.Count];
            foreach (float percent in percents)
            {
                for (int k = 0; k < kept.Count; k++)
                {
                    int t = kept[k] * 3;
                    Vector3 p0 = BlinkVertex(baseVertices[triangles[t]], frame0[triangles[t]], frame1[triangles[t]], percent);
                    Vector3 p1 = BlinkVertex(baseVertices[triangles[t + 1]], frame0[triangles[t + 1]], frame1[triangles[t + 1]], percent);
                    Vector3 p2 = BlinkVertex(baseVertices[triangles[t + 2]], frame0[triangles[t + 2]], frame1[triangles[t + 2]], percent);
                    positions[k * 3] = p0;
                    positions[k * 3 + 1] = p1;
                    positions[k * 3 + 2] = p2;
                    mins[k] = new Vector3(Mathf.Min(p0.x, Mathf.Min(p1.x, p2.x)),
                        Mathf.Min(p0.y, Mathf.Min(p1.y, p2.y)), Mathf.Min(p0.z, Mathf.Min(p1.z, p2.z)));
                    maxs[k] = new Vector3(Mathf.Max(p0.x, Mathf.Max(p1.x, p2.x)),
                        Mathf.Max(p0.y, Mathf.Max(p1.y, p2.y)), Mathf.Max(p0.z, Mathf.Max(p1.z, p2.z)));
                    order[k] = k;
                }
                Array.Sort(order, (a, b) => mins[a].x.CompareTo(mins[b].x));
                for (int oi = 0; oi < order.Length; oi++)
                {
                    int i = order[oi];
                    for (int oj = oi + 1; oj < order.Length; oj++)
                    {
                        int j = order[oj];
                        if (mins[j].x > maxs[i].x) break;
                        if (maxs[j].y < mins[i].y || mins[j].y > maxs[i].y) continue;
                        if (maxs[j].z < mins[i].z || mins[j].z > maxs[i].z) continue;
                        // Shared seam vertices compare by rest position, not by
                        // mesh index, so profile duplicates cannot trigger.
                        int ti = kept[i] * 3;
                        bool shared = false;
                        foreach (int u in new[] { triangles[ti], triangles[ti + 1], triangles[ti + 2] })
                        foreach (int v in new[] { triangles[kept[j] * 3], triangles[kept[j] * 3 + 1], triangles[kept[j] * 3 + 2] })
                            if (baseVertices[u] == baseVertices[v]) shared = true;
                        if (shared) continue;
                        bool hit = TrianglesCross(
                            positions[i * 3], positions[i * 3 + 1], positions[i * 3 + 2],
                            positions[j * 3], positions[j * 3 + 1], positions[j * 3 + 2]);
                        Assert.That(hit, Is.False, $"Eyelid triangles cross at blink {percent}%");
                    }
                }
            }
        }

        static Vector3 BlinkVertex(Vector3 baseVertex, Vector3 frame0, Vector3 frame1, float percent)
        {
            if (percent <= 50f) return baseVertex + frame0 * (percent / 50f);
            return baseVertex + frame0 + (frame1 - frame0) * ((percent - 50f) / 50f);
        }

        static bool TrianglesCross(Vector3 a0, Vector3 a1, Vector3 a2, Vector3 b0, Vector3 b1, Vector3 b2)
        {
            var a = new[] { a0, a1, a2 };
            var b = new[] { b0, b1, b2 };
            for (int e = 0; e < 3; e++)
            {
                if (SegmentPiercesTriangle(a[e], a[(e + 1) % 3], b0, b1, b2)) return true;
                if (SegmentPiercesTriangle(b[e], b[(e + 1) % 3], a0, a1, a2)) return true;
            }
            return false;
        }

        // Two-sided Möller–Trumbore segment/triangle test. Only a pierce of
        // the triangle interior counts; grazing a vertex or an edge does not.
        static bool SegmentPiercesTriangle(Vector3 p0, Vector3 p1, Vector3 a, Vector3 b, Vector3 c)
        {
            double dx = p1.x - p0.x, dy = p1.y - p0.y, dz = p1.z - p0.z;
            double e1x = b.x - a.x, e1y = b.y - a.y, e1z = b.z - a.z;
            double e2x = c.x - a.x, e2y = c.y - a.y, e2z = c.z - a.z;
            double hx = dy * e2z - dz * e2y;
            double hy = dz * e2x - dx * e2z;
            double hz = dx * e2y - dy * e2x;
            double det = e1x * hx + e1y * hy + e1z * hz;
            double scale = Math.Sqrt(e1x * e1x + e1y * e1y + e1z * e1z) *
                Math.Sqrt(e2x * e2x + e2y * e2y + e2z * e2z) *
                Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (scale <= 0 || Math.Abs(det) < 1e-9 * scale) return false;
            double sx = p0.x - a.x, sy = p0.y - a.y, sz = p0.z - a.z;
            double u = (sx * hx + sy * hy + sz * hz) / det;
            if (u <= 1e-7 || u >= 1 - 1e-7) return false;
            double qx = sy * e1z - sz * e1y;
            double qy = sz * e1x - sx * e1z;
            double qz = sx * e1y - sy * e1x;
            double v = (dx * qx + dy * qy + dz * qz) / det;
            if (v <= 1e-7 || u + v >= 1 - 1e-7) return false;
            double t = (e2x * qx + e2y * qy + e2z * qz) / det;
            return t > 1e-7 && t < 1 - 1e-7;
        }
    }
}
