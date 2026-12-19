using System;
using System.IO;
using System.Security.Cryptography;
using NUnit.Framework;
using UnityEngine;

namespace PapaNov.Humagen.Tests
{
    public sealed class FaceTests
    {
        // Expected SHA-256 of Human.bytes as shipped, before Unity import.
        const string Digest = "54fcddf2ea3a6858149c40ead4cbf3d08b4a3a78f92e32fa6c7ab6eb3791eb95";

        static byte[] LoadHuman()
        {
            var asset = Resources.Load<TextAsset>("Humagen/Human");
            Assert.That(asset, Is.Not.Null, "Missing Humagen/Human.bytes");
            return asset.bytes;
        }

        [Test]
        public void ImportedHumanMatchesPinnedDigest()
        {
            var bytes = LoadHuman();
            Assert.That(bytes.Length, Is.EqualTo(1462700));
            using var hash = SHA256.Create();
            var digest = BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
            Assert.That(digest, Is.EqualTo(Digest));
        }

        [Test]
        public void ExactlySixtyFaceFieldsFollowTheTwoBodyBases()
        {
            using var stream = new MemoryStream(LoadHuman(), false);
            using var reader = new BinaryReader(stream);
            int vertices = reader.ReadInt32();
            int quads = reader.ReadInt32();
            int uvs = reader.ReadInt32();
            Assert.That(vertices, Is.EqualTo(13380));
            Assert.That(quads, Is.EqualTo(13378));
            Assert.That(uvs, Is.EqualTo(14517));

            // Quad vertex and UV indices, UV pairs, then for each basis one
            // float3 position and four quantized short3 deltas per vertex.
            stream.Position += quads * 16 + uvs * 4 + 2 * vertices * (12 + 4 * 6);
            for (int field = 0; field < 60; field++)
            {
                int entries = reader.ReadInt32();
                Assert.That(entries, Is.InRange(1, vertices), $"Invalid face field {field}");
                stream.Position += entries * 8; // Vertex index + short3 delta.
            }

            // Two eyelids, 28 paths with 11 ushort indices each, then one
            // accessibility byte per vertex. No padding or additional fields.
            Assert.That(stream.Length - stream.Position, Is.EqualTo(2 * 28 * 11 * 2 + vertices));
        }
    }
}
