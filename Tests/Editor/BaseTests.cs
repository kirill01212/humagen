using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PapaNov.Humagen.Tests
{
    public sealed class BaseTests
    {
        internal static SkinnedMeshRenderer Body(Figure figure)
        {
            foreach (var renderer in figure.Root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!renderer.enabled || !renderer.sharedMesh ||
                    renderer.sharedMaterial.shader.name != "Humagen/Figure") continue;
                var chart = new List<Vector4>();
                renderer.sharedMesh.GetUVs(2, chart);
                if (!chart.Exists(v => v.w < 0)) continue;
                Assert.That(renderer.sharedMaterial.renderQueue, Is.LessThan(2501));
                return renderer;
            }
            throw new AssertionException("Missing opaque body renderer");
        }

        // Inspect the indexed mesh independently of the wardrobe catalogue.
        // UV2.xyz is the height-independent fitting chart. Its W separates
        // the body from hands, head, equipment and the arm chart.
        // The crotch is never bare: briefs or, under clothing, opaque fabric.
        // With nothing worn (requireBoth) the chest is skin and the briefs are dark.
        internal static void Coverage(Mesh mesh, bool requireBoth = true)
        {
            var chart = new List<Vector4>();
            var detail = new List<Vector4>();
            mesh.GetUVs(2, chart);
            mesh.GetUVs(1, detail);
            var colors = mesh.colors32;
            Assert.That(chart.Count, Is.EqualTo(mesh.vertexCount));
            Assert.That(detail.Count, Is.EqualTo(mesh.vertexCount));
            Assert.That(colors.Length, Is.EqualTo(mesh.vertexCount));
            int chest = 0, front = 0, back = 0;
            foreach (int index in mesh.triangles)
            {
                var p = chart[index];
                if (p.w >= 0 || p.w < -1 || Mathf.Abs(p.x) > .16f) continue;
                var c = colors[index];
                if (p.y >= 1.15f && p.y <= 1.39f)
                {
                    if (!requireBoth || p.z <= .02f) continue;
                    chest++;
                    if (c.a == 255) Assert.Fail($"Expected bare skin on the chest at {p}, vertex {index}, found {c}");
                    continue;
                }
                if (p.y < .86f || p.y > .96f || Mathf.Abs(p.x) > .06f) continue;
                if (p.z > .02f) front++;
                if (p.z < -.02f) back++;
                if (c.a != 255 || detail[index].z != 0)
                    Assert.Fail($"Expected opaque underwear at {p}, vertex {index}, found {c}");
                if (requireBoth && Mathf.Max(c.r, Mathf.Max(c.g, c.b)) > 80)
                    Assert.Fail($"Expected dark briefs at {p}, vertex {index}, found {c}");
            }
            if (requireBoth)
            {
                Assert.That(chest, Is.GreaterThan(100), "Missing chest skin");
                Assert.That(front, Is.GreaterThan(30), "Missing front of briefs");
                Assert.That(back, Is.GreaterThan(30), "Missing seat of briefs");
            }
        }

        static void Briefs(Figure figure, bool worn)
        {
            const BindingFlags inner = BindingFlags.NonPublic | BindingFlags.Instance;
            var kit = typeof(Figure).GetProperty("Kit", inner).GetValue(figure);
            var outfit = kit.GetType().GetField("outfit", inner).GetValue(kit);
            var key = (string)outfit.GetType().GetField("key").GetValue(outfit);
            Assert.That(Array.IndexOf(key.Split('|'), "briefs") >= 0, Is.EqualTo(worn), key);
            foreach (var piece in (System.Collections.IList)kit.GetType().GetField("pieces", inner).GetValue(kit))
            {
                var def = (GarmentDef)piece.GetType().GetField("def", inner).GetValue(piece);
                Assert.That(def.id, Is.Not.EqualTo("briefs"), "Briefs are drawn on the body");
            }
        }

        [Test]
        public void BriefsAreAWardrobeItemOnTheBody()
        {
            var def = Wardrobe.Find("briefs");
            Assert.That(def.slot, Is.EqualTo(Slot.Underwear));
            Assert.That(CharacterPreset.Catalogue[(int)Slot.Underwear], Does.Contain(def));
            Assert.That(def.ease + def.thickness, Is.Zero);
        }

        [TestCase(1)]
        [TestCase(3)]
        public void BriefsWheneverNothingCoversTheCrotch(int profile)
        {
            var figure = new Figure(null, CharBuilds.Get(profile));
            try
            {
                Wardrobe.DressExact(figure);
                Briefs(figure, true);
                Coverage(Body(figure).sharedMesh);
                foreach (var top in new[] { "shore-tee", "shell-open", "wood-coat", "crew-cap" })
                {
                    Wardrobe.DressExact(figure, top);
                    Briefs(figure, true);
                    Coverage(Body(figure).sharedMesh, false);
                }
                foreach (var bottom in new[] { "cargo-shorts", "wood-pants", "dive-full", "thermal-base" })
                {
                    Wardrobe.DressExact(figure, bottom);
                    Briefs(figure, false);
                    Coverage(Body(figure).sharedMesh, false);
                }
                Wardrobe.DressExact(figure, "briefs", "shore-tee");
                Briefs(figure, true);
                Assert.Throws<ArgumentException>(() => Wardrobe.DressExact(figure, "briefs", "briefs"));
            }
            finally { figure.Dispose(); }
        }

        [Test]
        public void JsonWithoutLowerGarmentWearsBriefs()
        {
            foreach (var json in new[] {
                CharacterPreset.Example(1).ToJson().Replace("\"wood-pants\",", ""),
                CharacterPreset.Example(0).ToJson().Replace("\"cargo-shorts\",", ""),
                JsonUtility.ToJson(new CharacterPreset { build = CharacterPreset.Example(3).build }) })
            {
                var preset = CharacterPreset.FromJson(json);
                Assert.That(preset.outfit, Has.None.EqualTo("briefs"), "JSON keeps the outfit as written");
                using var figure = preset.Create();
                Briefs(figure, true);
                Coverage(Body(figure).sharedMesh, preset.outfit.Length == 0);
                if (preset.outfit.Length == 0) continue;
                // Upper garments keep the chest they were fitted to.
                Assert.That(Body(figure).sharedMesh.colors32, Has.Some.Matches<Color32>(c => c.a == 255 && c.b > c.r));
            }
        }

        [Test]
        public void RandomAndExamplesAreAlwaysDressed()
        {
            Assert.That(CharacterPreset.Looks[CharacterPreset.BaseLook], Is.EqualTo("Base"));
            Assert.That(CharacterPreset.Outfit(CharacterPreset.BaseLook), Is.Empty);
            var seen = new HashSet<int>();
            for (int seed = 0; seed < 2000; seed++)
            {
                var outfit = CharacterPreset.Random(seed).outfit;
                Assert.That(outfit, Is.Not.Empty, $"Random({seed}) chose the Base look");
                for (int i = 0; i < CharacterPreset.Looks.Length; i++)
                    if (string.Join("|", CharacterPreset.Outfit(i)) == string.Join("|", outfit)) seen.Add(i);
                // Seeds that drew a dressed look in 1.0 keep it.
                int first = new System.Random(seed).Next(CharacterPreset.Looks.Length);
                if (first != CharacterPreset.BaseLook)
                    Assert.That(outfit, Is.EqualTo(CharacterPreset.Outfit(first)));
            }
            Assert.That(seen, Is.EquivalentTo(new[] { 0, 1, 2, 3, 4, 5 }));
            for (int i = 0; i < 4; i++) Assert.That(CharacterPreset.Example(i).outfit, Is.Not.Empty);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void RemovingEveryItemPreservesKnit(int profile)
        {
            var figure = new Figure(null, CharBuilds.Get(profile));
            try
            {
                Coverage(Body(figure).sharedMesh, false);
                Wardrobe.Dress(figure);
                Coverage(Body(figure).sharedMesh);
                Wardrobe.Dress(figure, (string[])null);
                Coverage(Body(figure).sharedMesh);
                Wardrobe.DressExact(figure, "shell-open");
                Wardrobe.Rebuild(figure, "shell-open");
                Coverage(Body(figure).sharedMesh);
                Wardrobe.DressExact(figure, (string[])null);
                Assert.Throws<KeyNotFoundException>(() => Wardrobe.DressExact(figure, "nude"));
                Coverage(Body(figure).sharedMesh);
            }
            finally { figure.Dispose(); }
        }

        [TestCase(18)]
        [TestCase(735)]
        public void RandomBuildSurvivesJsonAndPoseBake(int seed)
        {
            var preset = CharacterPreset.Random(seed);
            preset.outfit = Array.Empty<string>();
            var imported = CharacterPreset.FromJson(preset.ToJson());
            var figure = imported.Create(null);
            var baked = new Mesh();
            try
            {
                figure.Pose(1);
                var body = Body(figure);
                Coverage(body.sharedMesh);
                body.BakeMesh(baked);
                Coverage(baked);
            }
            finally
            {
                Object.DestroyImmediate(baked);
                figure.Dispose();
            }
        }

        [Test]
        public void ReducedGeometryRetainsKnit()
        {
            // Empty outfits normally fall below the decimation budget.
            // Exercise that same production reducer with an explicit budget
            // here, without shipping a debug switch or a second mesh path.
            var preset = CharacterPreset.Random(12);
            preset.outfit = Array.Empty<string>();
            var figure = preset.Create(null);
            const BindingFlags instance = BindingFlags.NonPublic | BindingFlags.Instance;
            try
            {
                var kit = typeof(Figure).GetProperty("Kit", instance).GetValue(figure);
                var tailor = typeof(Figure).GetNestedType("Tailor", BindingFlags.NonPublic);
                var draft = tailor.GetMethod("Draft", BindingFlags.NonPublic | BindingFlags.Static)
                    .Invoke(null, new object[] { figure.Field, kit, 0, null });
                int removed = (int)tailor.GetMethod("ReduceLimbs", instance)
                    .Invoke(draft, new object[] { kit, 500 });
                Assert.That(removed, Is.GreaterThan(0));
                var mesh = (Mesh)tailor.GetMethod("Finish", instance)
                    .Invoke(draft, new object[] { "Reduced" });
                try
                {
                    Assert.That(mesh.triangles.Length,
                        Is.EqualTo(Body(figure).sharedMesh.triangles.Length - 3 * removed));
                    Coverage(mesh);
                }
                finally { Object.DestroyImmediate(mesh); }
            }
            finally { figure.Dispose(); }
        }

        [Test]
        public void BriefsContourIsLevelAndMonotonic()
        {
            const float Hem = .80f, Band = .966f, Waist = .985f;
            static float Qy(float y, Vector4 frame)
            {
                float dy = y - frame.x;
                return .92f + dy * (dy < 0 ? frame.y : frame.z);
            }
            var presets = new List<(string label, CharacterPreset preset)>();
            for (int e = 0; e < 4; e++) presets.Add(($"example {e}", CharacterPreset.Example(e)));
            // Include high-BMI female (#80-like) and male (#144-like) builds.
            var heavyF = CharacterPreset.Example(3);
            heavyF.build.Height = 1.54f; heavyF.build.Mass = 85.2f;
            presets.Add(("high-BMI female", heavyF));
            var heavyM = CharacterPreset.Example(1);
            heavyM.build.Height = 1.74f; heavyM.build.Mass = 103.4f;
            presets.Add(("high-BMI male", heavyM));

            foreach (var (label, src) in presets)
            {
                var preset = src;
                preset.outfit = Array.Empty<string>();
                using var figure = preset.Create();
                var body = Body(figure);
                Assert.That(body.sharedMaterial.GetFloat("_Briefs"), Is.EqualTo(1f), label);
                var frame = body.sharedMaterial.GetVector("_BriefsFrame");
                Assert.That(frame.x, Is.GreaterThan(.5f), label);
                Assert.That(frame.w, Is.GreaterThan(.5f), label);

                var mesh = body.sharedMesh;
                var rest = new List<Vector3>();
                var chart = new List<Vector4>();
                var detail = new List<Vector4>();
                mesh.GetUVs(0, rest);
                mesh.GetUVs(2, chart);
                mesh.GetUVs(1, detail);
                var colors = mesh.colors32;

                float minBandY = float.PositiveInfinity, maxBandY = float.NegativeInfinity;
                int bandCount = 0;
                var bodyVertex = new bool[rest.Count];
                var inBriefs = new bool[rest.Count];
                for (int i = 0; i < rest.Count; i++)
                {
                    if (chart[i].w >= 0 || chart[i].w < -1 || detail[i].z != 0) continue;
                    bodyVertex[i] = true;
                    float qy = Qy(rest[i].y, frame);
                    bool dark = colors[i].a == 255 && Mathf.Max(colors[i].r, Mathf.Max(colors[i].g, colors[i].b)) <= 80;
                    inBriefs[i] = dark;
                    if (qy >= Hem + 1e-4f && qy <= Waist - 1e-4f)
                        Assert.That(dark, Is.True, $"Expected briefs at qy={qy:F4} on {label}, vertex {i}");
                    else if (qy > .50f && qy < Hem - 1e-4f)
                        Assert.That(colors[i].a, Is.LessThan(255), $"Expected bare thigh below hem at qy={qy:F4} on {label}, vertex {i}");

                    if (dark && qy >= Band && qy <= Waist)
                    {
                        minBandY = Mathf.Min(minBandY, rest[i].y);
                        maxBandY = Mathf.Max(maxBandY, rest[i].y);
                        bandCount++;
                    }
                }
                Assert.That(bandCount, Is.GreaterThan(20), $"Missing waistband vertices on {label}");
                // Physical waistband width is 0.019 * trunk (~0.019 m); must not sag or dip beyond it.
                Assert.That(maxBandY - minBandY, Is.LessThan(.025f), $"Warped waistband on {label}");

                // Collect every lower-hem boundary crossing around both thighs (front, back, outer, inner).
                float minHemY = float.PositiveInfinity, maxHemY = float.NegativeInfinity;
                double frontSum = 0, backSum = 0;
                int frontCount = 0, backCount = 0, outerCount = 0, innerCount = 0;
                var tris = mesh.triangles;
                for (int t = 0; t < tris.Length; t += 3)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        int a = tris[t + k], b = tris[t + (k + 1) % 3];
                        if (!bodyVertex[a] || !bodyVertex[b] || inBriefs[a] == inBriefs[b]) continue;
                        int lo = inBriefs[a] ? b : a, hi = inBriefs[a] ? a : b;
                        float qLo = Qy(rest[lo].y, frame), qHi = Qy(rest[hi].y, frame);
                        if (qLo >= Hem || qHi < Hem || qHi > .90f) continue;
                        float u = (Hem - qLo) / (qHi - qLo);
                        var hit = Vector3.Lerp(rest[lo], rest[hi], u);
                        minHemY = Mathf.Min(minHemY, hit.y);
                        maxHemY = Mathf.Max(maxHemY, hit.y);
                        float qx = Mathf.Abs(hit.x) * frame.w;
                        float qz = hit.z * frame.w;
                        if (qz > .02f) { frontSum += hit.y; frontCount++; }
                        if (qz < -.02f) { backSum += hit.y; backCount++; }
                        if (qx > .10f) outerCount++;
                        if (qx < .05f) innerCount++;
                    }
                }
                Assert.That(frontCount, Is.GreaterThan(10), $"Missing front hem crossings on {label}");
                Assert.That(backCount, Is.GreaterThan(10), $"Missing back hem crossings on {label}");
                Assert.That(outerCount, Is.GreaterThan(10), $"Missing outer-thigh hem crossings on {label}");
                Assert.That(innerCount, Is.GreaterThan(10), $"Missing inner-thigh hem crossings on {label}");
                // Hem height around the full thigh circumference must be constant within 3 mm, front == back.
                Assert.That(maxHemY - minHemY, Is.LessThanOrEqualTo(.003f), $"Uneven hem on {label}: span={(maxHemY - minHemY) * 1000f:F2} mm");
                double frontMean = frontSum / frontCount, backMean = backSum / backCount;
                Assert.That(Math.Abs(frontMean - backMean), Is.LessThanOrEqualTo(.003), $"Front/back hem mismatch on {label}");
                // Hem sits below the gluteal fold (HipY - 0.041 * height).
                float foldY = frame.x - .041f * preset.build.Height;
                Assert.That(maxHemY, Is.LessThan(foldY), $"Hem above gluteal fold on {label}");
            }
        }
    }
}
