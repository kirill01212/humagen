using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PapaNov.Humagen.Tests
{
    public sealed class LightenTests
    {
        const string Root = "Assets/PapaNov/Humagen/Runtime/Resources/Humagen";
        const string PackageRoot = "Packages/com.papanov.humagen/Runtime/Resources/Humagen";

        static readonly string[] Clothing =
        {
            "Woodland/UniformNormal", "Woodland/UniformDye",
            "Carrier/FieldNormal", "Carrier/FieldDye"
        };

        [Test]
        public void ClothingTextures_AreCompressedWithPlatformOverrides()
        {
            var roots = new List<string>();
            if (AssetDatabase.IsValidFolder(Root)) roots.Add(Root);
            if (AssetDatabase.IsValidFolder(PackageRoot)) roots.Add(PackageRoot);
            Assert.That(roots.Count, Is.GreaterThan(0), "No textures found under " + Root + " or " + PackageRoot);
            var paths = new HashSet<string>();
            foreach (var root in roots)
                foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { root }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!string.IsNullOrEmpty(path)) paths.Add(path);
                }
            Assert.That(paths.Count, Is.GreaterThan(0), "No textures found under " + Root);
            foreach (var root in roots)
                foreach (var name in Clothing) paths.Add(root + "/" + name + ".png");

            var clothingPaths = new HashSet<string>();
            foreach (var root in roots)
                foreach (var name in Clothing) clothingPaths.Add(root + "/" + name + ".png");

            foreach (var path in paths)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer, Is.Not.Null, path);
                Assert.That(importer.textureCompression, Is.Not.EqualTo(TextureImporterCompression.Uncompressed), path);
                var standalone = importer.GetPlatformTextureSettings("Standalone");
                Assert.That(standalone.overridden, Is.True, path);
                Assert.That(standalone.format, Is.EqualTo(TextureImporterFormat.BC7), path);
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (texture) Assert.That(texture.format, Is.Not.EqualTo(TextureFormat.RGBA32).And.Not.EqualTo(TextureFormat.RGB24), path);

                if (clothingPaths.Contains(path))
                {
                    Assert.That(standalone.maxTextureSize, Is.EqualTo(4096), path);
                    var webgl = importer.GetPlatformTextureSettings("WebGL");
                    Assert.That(webgl.overridden, Is.True, path);
                    Assert.That(webgl.format, Is.EqualTo(TextureImporterFormat.DXT5), path);
                    Assert.That(webgl.maxTextureSize, Is.EqualTo(4096), path);
                    Assert.That(texture, Is.Not.Null, path);
                    Assert.That(texture.width, Is.EqualTo(2048), path);
                    Assert.That(texture.height, Is.EqualTo(4096), path);
                }
            }
        }

        [Test]
        public void DermisChart_UsesRGBAHalf()
        {
            var stand = new GameObject("Lighten dermis chart test").transform;
            Figure figure = null;
            try
            {
                figure = CharacterPreset.Example(0).Create(stand);
                Texture2D tex = null;
                foreach (var renderer in figure.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    foreach (var material in renderer.sharedMaterials)
                    {
                        if (material != null && material.shader != null && material.shader.name == "Humagen/Face")
                            tex = (Texture2D)material.GetTexture("_DermisChart");
                    }
                }
                Assert.That(tex, Is.Not.Null, "Missing _DermisChart");
                Assert.That(tex.format, Is.EqualTo(TextureFormat.RGBAHalf));
                Assert.That(Figure.Tailor.ChartSize, Is.EqualTo(256));
                Assert.That(tex.width, Is.EqualTo(256));
                Assert.That(tex.height, Is.EqualTo(256));
            }
            finally
            {
                figure?.Dispose();
                Object.DestroyImmediate(stand.gameObject);
            }
        }
    }
}
