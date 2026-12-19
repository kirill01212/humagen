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
                if (p.y >= 1.15f && p.y <= 1.39f)
                {
                    if (p.z > .02f) chest++;
                }
                else if (p.y >= .75f && p.y <= 1.04f)
                {
                    if (p.z > .02f) front++;
                    if (p.z < -.02f) back++;
                }
                else continue;
                var c = colors[index];
                if (c.a != 255 || detail[index].z != 0 || c.b <= c.r)
                    Assert.Fail($"Expected opaque knit at {p}, vertex {index}, found {c}");
            }
            // Covered panels may be clipped by an outer garment. An empty
            // outfit must still contain the entire base surface on both sides.
            if (requireBoth)
            {
                Assert.That(chest, Is.GreaterThan(100), "Missing top");
                Assert.That(front, Is.GreaterThan(100), "Missing front of shorts");
                Assert.That(back, Is.GreaterThan(100), "Missing seat of shorts");
            }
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
    }
}
