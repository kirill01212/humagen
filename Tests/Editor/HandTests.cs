using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PapaNov.Humagen.Tests
{
    public sealed class HandTests
    {
        [Test]
        public void HandWeights_ValidNormalizedAndEqualOnUvTwins()
        {
            for (int e = 0; e < 4; e++)
            foreach (var detail in new[] { DetailProfile.Scene, DetailProfile.Portrait })
            {
                var preset = CharacterPreset.Example(e);
                preset.detail = detail;
                var parent = new GameObject($"E{e} {detail} weights").transform;
                try
                {
                    using var figure = preset.CreatePosed(0, parent);
                    var skin = BaseTests.Body(figure);
                    var mesh = skin.sharedMesh;
                    string label = $"E{e} {detail}";
                    Assert.AreEqual(51, skin.bones.Length, label);
                    Assert.AreEqual(51, mesh.bindposes.Length, label);
                    var verts = mesh.vertices;
                    var weights = mesh.boneWeights;
                    var detailUv = new List<Vector4>();
                    mesh.GetUVs(1, detailUv);
                    var chart = new List<Vector4>();
                    mesh.GetUVs(2, chart);
                    Assert.AreEqual(mesh.vertexCount, detailUv.Count, label + " UV1");
                    Assert.AreEqual(mesh.vertexCount, chart.Count, label + " UV2");
                    var twinWeights = new Dictionary<Vector3, BoneWeight>();
                    var attached = new int[51];
                    for (int i = 0; i < verts.Length; i++)
                    {
                        var p = verts[i];
                        Assert.IsTrue(float.IsFinite(p.x) && float.IsFinite(p.y) && float.IsFinite(p.z), label + $" vertex {i}");
                        var w = weights[i];
                        Assert.IsTrue(w.boneIndex0 >= 0 && w.boneIndex0 <= 50 && w.boneIndex1 >= 0 && w.boneIndex1 <= 50,
                            label + $" vertex {i} bone range");
                        Assert.AreEqual(0f, w.weight2, label + $" vertex {i} weight2");
                        Assert.AreEqual(0f, w.weight3, label + $" vertex {i} weight3");
                        float sum = w.weight0 + w.weight1;
                        Assert.IsTrue(Mathf.Abs(sum - 1f) <= 0.001f, label + $" vertex {i} weight sum {sum}");
                        attached[w.boneIndex0]++;
                        if (detailUv[i].z != 5f) continue;
                        var key = new Vector3(chart[i].x, chart[i].y, chart[i].z);
                        if (twinWeights.TryGetValue(key, out var seen))
                        {
                            Assert.AreEqual(seen.boneIndex0, w.boneIndex0, label + $" UV twin {key} boneIndex0");
                            Assert.AreEqual(seen.boneIndex1, w.boneIndex1, label + $" UV twin {key} boneIndex1");
                            Assert.AreEqual(seen.weight0, w.weight0, label + $" UV twin {key} weight0");
                            Assert.AreEqual(seen.weight1, w.weight1, label + $" UV twin {key} weight1");
                        }
                        else twinWeights.Add(key, w);
                    }
                    for (int b = 17; b <= 20; b++)
                        Assert.AreEqual(0, attached[b], label + $" legacy anchor {b} must have no attached vertices");
                    for (int b = 21; b <= 50; b++)
                        Assert.Greater(attached[b], 0, label + $" finger bone {b} has no attached vertices");
                }
                finally
                {
                    Object.DestroyImmediate(parent.gameObject);
                }
            }
        }

#if HUMAGEN_ANIMATION
        // Pad-centre selection rule: hand-panel vertices (UV1.z == 5) bound dominantly to the
        // distal bone of the finger. The pad centre is their mean in WristL/WristR local space.
        static void BakePads(Figure figure, SkinnedMeshRenderer skin, Mesh scratch, Vector3[] centers, int[] counts)
        {
            var mesh = skin.sharedMesh;
            var weights = mesh.boneWeights;
            var detail = new List<Vector4>();
            mesh.GetUVs(1, detail);
            bool hasDetail = detail.Count == mesh.vertexCount;
            for (int i = 0; i < 10; i++)
            {
                centers[i] = Vector3.zero;
                counts[i] = 0;
            }
            Physics.SyncTransforms();
            skin.BakeMesh(scratch, true);
            var verts = scratch.vertices;
            var wristL = figure.Joints[7];
            var wristR = figure.Joints[10];
            for (int i = 0; i < verts.Length; i++)
            {
                if (hasDetail && detail[i].z != 5f) continue;
                var w = weights[i];
                int bone = w.weight0 >= w.weight1 ? w.boneIndex0 : w.boneIndex1;
                if (bone < 21 || bone > 50) continue;
                int rel = bone <= 35 ? bone - 21 : bone - 36;
                if (rel % 3 != 2) continue;
                int slot = (bone <= 35 ? 0 : 5) + rel / 3;
                var wrist = bone <= 35 ? wristL : wristR;
                centers[slot] += wrist.InverseTransformPoint(verts[i]);
                counts[slot]++;
            }
            for (int i = 0; i < 10; i++)
                if (counts[i] > 0) centers[i] /= counts[i];
        }

        static int SideSlot(HandSide side) => side == HandSide.Left ? 0 : 5;

        static float MaxPadGap(Vector3[] a, Vector3[] b, int first, int count)
        {
            float mm = 0f;
            for (int i = first; i < first + count; i++)
                mm = Mathf.Max(mm, Vector3.Distance(a[i], b[i]) * 1000f);
            return mm;
        }

        [Test]
        public void HandPose_IsolatedFingerCurl_AllTenFingers()
        {
            var parent = new GameObject("Hand curl").transform;
            try
            {
                using var figure = CharacterPreset.Example(1).CreatePosed(0, parent);
                var skin = BaseTests.Body(figure);
                var scratch = new Mesh();
                try
                {
                    var centers = new Vector3[10];
                    var counts = new int[10];
                    var before = new Vector3[10];
                    foreach (HandSide side in new[] { HandSide.Left, HandSide.Right })
                    foreach (FingerId finger in new[] { FingerId.Thumb, FingerId.Index, FingerId.Middle, FingerId.Ring, FingerId.Little })
                    {
                        figure.ResetHands();
                        BakePads(figure, skin, scratch, centers, counts);
                        Array.Copy(centers, before, 10);
                        int slot = SideSlot(side) + (int)finger;
                        Assert.Greater(counts[slot], 0, $"{side} {finger} distal cluster is empty");
                        figure.SetFingerCurl(side, finger, 1f);
                        BakePads(figure, skin, scratch, centers, counts);
                        float targetMm = Vector3.Distance(before[slot], centers[slot]) * 1000f;
                        float parasiticMm = 0f;
                        for (int i = 0; i < 10; i++)
                            if (i != slot)
                                parasiticMm = Mathf.Max(parasiticMm, Vector3.Distance(before[i], centers[i]) * 1000f);
                        figure.ClearFingerOverride(side, finger);
                        BakePads(figure, skin, scratch, centers, counts);
                        float returnMm = MaxPadGap(before, centers, 0, 10);
                        Debug.Log($"HAND CURL {side} {finger}: target {targetMm:F2}mm, parasitic {parasiticMm:F2}mm, return {returnMm:F2}mm, cluster {counts[slot]} verts");
                        Assert.GreaterOrEqual(targetMm, 5f, $"{side} {finger} target pad must move at least 5mm");
                        Assert.LessOrEqual(parasiticMm, 2f, $"{side} {finger} parasitic pad motion must stay under 2mm");
                        Assert.LessOrEqual(returnMm, 0.5f, $"{side} {finger} pads must come back within 0.5mm");
                    }
                }
                finally
                {
                    Object.DestroyImmediate(scratch);
                }
            }
            finally
            {
                Object.DestroyImmediate(parent.gameObject);
            }
        }

        [Test]
        public void HandPose_PresetsTransitionsAndArmLiftPreservation()
        {
            var parent = new GameObject("Hand poses").transform;
            try
            {
                using var figure = CharacterPreset.Example(1).CreatePosed(0, parent);
                var skin = BaseTests.Body(figure);
                var scratch = new Mesh();
                try
                {
                    var relaxed = new Vector3[10];
                    var fist = new Vector3[10];
                    var grip = new Vector3[10];
                    var point = new Vector3[10];
                    var back = new Vector3[10];
                    var mid = new Vector3[10];
                    var done = new Vector3[10];
                    var counts = new int[10];

                    figure.ResetHands();
                    BakePads(figure, skin, scratch, relaxed, counts);

                    foreach (HandSide side in new[] { HandSide.Left, HandSide.Right })
                    {
                        figure.ResetHands();
                        int s = SideSlot(side);
                        figure.SetHandPose(side, HandPosePreset.Relaxed, HandPosePreset.Fist, 1f);
                        Assert.AreEqual(HandPosePreset.Fist, figure.GetHandPose(side));
                        BakePads(figure, skin, scratch, fist, counts);
                        figure.SetHandPose(side, HandPosePreset.Fist, HandPosePreset.Grip, 1f);
                        BakePads(figure, skin, scratch, grip, counts);
                        figure.SetHandPose(side, HandPosePreset.Grip, HandPosePreset.Point, 1f);
                        BakePads(figure, skin, scratch, point, counts);
                        figure.SetHandPose(side, HandPosePreset.Point, HandPosePreset.Relaxed, 1f);
                        Assert.AreEqual(HandPosePreset.Relaxed, figure.GetHandPose(side));
                        BakePads(figure, skin, scratch, back, counts);
                        float backMm = MaxPadGap(relaxed, back, 0, 10);
                        Debug.Log($"HAND PRESET {side} cycle return {backMm:F2}mm");
                        Assert.LessOrEqual(backMm, 0.5f, $"{side} preset cycle must return to relaxed within 0.5mm");

                        float pointFistIndex = Vector3.Distance(point[s + 1], fist[s + 1]) * 1000f;
                        Assert.GreaterOrEqual(pointFistIndex, 40f, $"{side} Point index must be straightened against Fist");
                        float pointIndexAngle = Quaternion.Angle(Quaternion.identity,
                            figure.Joints[(side == HandSide.Left ? 24 : 39)].localRotation);
                        Assert.LessOrEqual(pointIndexAngle, 15f, $"{side} Point index proximal joint must be straight");
                        for (int f = 2; f < 5; f++)
                        {
                            float moved = Vector3.Distance(relaxed[s + f], point[s + f]) * 1000f;
                            Assert.GreaterOrEqual(moved, 5f, $"{side} Point finger {f} pad must curl at least 5mm");
                        }
                        for (int f = 0; f < 5; f++)
                        {
                            float moved = Vector3.Distance(relaxed[s + f], fist[s + f]) * 1000f;
                            Assert.GreaterOrEqual(moved, 5f, $"{side} Fist finger {f} pad must curl at least 5mm");
                        }
                        float fistVsGrip = MaxPadGap(fist, grip, s, 5);
                        float gripVsPoint = MaxPadGap(grip, point, s, 5);
                        Debug.Log($"HAND PRESET {side} fist-grip {fistVsGrip:F2}mm grip-point {gripVsPoint:F2}mm");
                        Assert.GreaterOrEqual(fistVsGrip, 2f, $"{side} Fist and Grip must differ");
                        Assert.GreaterOrEqual(gripVsPoint, 2f, $"{side} Grip and Point must differ");

                        figure.ResetHands();
                        figure.ResetHands();
                        figure.TransitionHandPose(side, HandPosePreset.Fist, 0.25f);
                        figure.AnimateHands(0.125f);
                        BakePads(figure, skin, scratch, mid, counts);
                        figure.AnimateHands(0.125f);
                        BakePads(figure, skin, scratch, done, counts);
                        float midFromStart = MaxPadGap(relaxed, mid, s, 5);
                        float midFromFist = MaxPadGap(fist, mid, s, 5);
                        float finish = MaxPadGap(done, fist, s, 5);
                        Debug.Log($"HAND TRANSITION {side} mid-from-relaxed {midFromStart:F2}mm mid-from-fist {midFromFist:F2}mm finish {finish:F2}mm");
                        Assert.GreaterOrEqual(midFromStart, 1f, $"{side} transition must be underway at half time");
                        Assert.GreaterOrEqual(midFromFist, 1f, $"{side} transition must not snap to the end pose");
                        Assert.LessOrEqual(finish, 2f, $"{side} transition must reach the target pose");
                    }

                    figure.ResetHands();
                    figure.SetHandPose(HandSide.Left, HandPosePreset.Point, 1f);
                    figure.SetHandPose(HandSide.Right, HandPosePreset.Grip, 1f);
                    BakePads(figure, skin, scratch, point, counts);
                    foreach (float lift in new[] { 0f, 0.65f, 1f, 0f })
                    {
                        figure.Pose(lift);
                        BakePads(figure, skin, scratch, fist, counts);
                        float drift = MaxPadGap(point, fist, 0, 10);
                        Debug.Log($"HAND ARMLIFT lift={lift} drift {drift:F2}mm");
                        Assert.AreEqual(HandPosePreset.Point, figure.GetHandPose(HandSide.Left), $"lift {lift} left pose");
                        Assert.AreEqual(HandPosePreset.Grip, figure.GetHandPose(HandSide.Right), $"lift {lift} right pose");
                        Assert.LessOrEqual(drift, 0.5f, $"lift {lift} must preserve hand poses within 0.5mm");
                    }

                    figure.HandIdleMotion = false;
                    BakePads(figure, skin, scratch, point, counts);
                    for (int i = 0; i < 10; i++) figure.AnimateHands(0.05f);
                    BakePads(figure, skin, scratch, grip, counts);
                    Assert.LessOrEqual(MaxPadGap(point, grip, 0, 10), 0.5f, "AnimateHands with idle off must not move pads");
                    figure.HandIdleMotion = true;
                    float maxDrift = 0f;
                    var driftBase = (Vector3[])point.Clone();
                    var drifted = new Vector3[10];
                    for (int i = 0; i < 20; i++)
                    {
                        figure.AnimateHands(0.05f);
                        BakePads(figure, skin, scratch, drifted, counts);
                        maxDrift = Mathf.Max(maxDrift, MaxPadGap(driftBase, drifted, 0, 10));
                    }
                    Debug.Log($"HAND IDLE max drift {maxDrift:F3}mm");
                    Assert.GreaterOrEqual(maxDrift, 0.05f, "idle motion must modulate the pads");
                    Assert.LessOrEqual(maxDrift, 5f, "idle motion must stay slight");
                    figure.HandIdleMotion = false;
                    figure.ResetHands();
                    BakePads(figure, skin, scratch, grip, counts);
                    Assert.LessOrEqual(MaxPadGap(relaxed, grip, 0, 10), 0.5f, "ResetHands must return to relaxed within 0.5mm");
                    Assert.AreEqual(HandPosePreset.Relaxed, figure.GetHandPose(HandSide.Left));
                    Assert.AreEqual(HandPosePreset.Relaxed, figure.GetHandPose(HandSide.Right));
                }
                finally
                {
                    Object.DestroyImmediate(scratch);
                }
            }
            finally
            {
                Object.DestroyImmediate(parent.gameObject);
            }
        }

        [Test]
        public void Gestures_PinkyTucksInwardAndFistClearsPalm()
        {
            var parent = new GameObject("Hand gestures").transform;
            try
            {
                var preset = CharacterPreset.Example(1);
                preset.detail = DetailProfile.Scene;
                using var figure = preset.CreatePosed(0, parent);
                var skin = BaseTests.Body(figure);
                var scratch = new Mesh();
                try
                {
                    var centers = new Vector3[10];
                    var counts = new int[10];
                    foreach (HandSide side in new[] { HandSide.Left, HandSide.Right })
                    {
                        int s = SideSlot(side);
                        foreach (HandPosePreset pose in new[] { HandPosePreset.Fist, HandPosePreset.Grip, HandPosePreset.Point })
                        {
                            figure.ResetHands();
                            figure.SetHandPose(side, pose, 1f);
                            BakePads(figure, skin, scratch, centers, counts);
                            Assert.Greater(counts[s + (int)FingerId.Little], 0, $"{side} {pose} pinky cluster is empty");
                            Vector3 littlePad = centers[s + (int)FingerId.Little];
                            Assert.Greater(littlePad.z, -0.036f, $"{side} {pose} pinky pad must tuck inward, z={littlePad.z:F4}");
                        }
                        figure.ResetHands();
                        figure.SetHandPose(side, HandPosePreset.Fist, 1f);
                        BakePads(figure, skin, scratch, centers, counts);
                        foreach (FingerId finger in new[] { FingerId.Index, FingerId.Middle, FingerId.Ring, FingerId.Little })
                        {
                            Vector3 pad = centers[s + (int)finger];
                            float palmarX = (side == HandSide.Left ? 1f : -1f) * pad.x;
                            Assert.GreaterOrEqual(palmarX, 0.020f, $"{side} Fist {finger} pad must clear the palm, palmarX={palmarX:F4}");
                        }
                    }
                }
                finally
                {
                    Object.DestroyImmediate(scratch);
                }
            }
            finally
            {
                Object.DestroyImmediate(parent.gameObject);
            }
        }
#endif

        [Test]
        public void HandPose_ZeroGcAndZeroRebuilds()
        {
            var parent = new GameObject("Hand GC").transform;
            try
            {
                using var figure = CharacterPreset.Example(1).CreatePosed(0, parent);
                var renderers = figure.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var meshes = new Mesh[renderers.Length];
                var materials = new Material[renderers.Length];
                for (int i = 0; i < renderers.Length; i++)
                {
                    meshes[i] = renderers[i].sharedMesh;
                    materials[i] = renderers[i].sharedMaterial;
                }

                var sides = new[] { HandSide.Left, HandSide.Right, HandSide.Left, HandSide.Right };
                var fingers = new[] { FingerId.Index, FingerId.Ring, FingerId.Middle, FingerId.Thumb };
                var curls = new float[360];
                var random = new System.Random(42);
                for (int i = 0; i < curls.Length; i++) curls[i] = (float)random.NextDouble();

                void Step(int i)
                {
                    figure.SetHandPose(sides[i % 4], HandPosePreset.Relaxed, HandPosePreset.Fist, 0.5f);
                    figure.SetFingerCurl(sides[i % 4], fingers[i % 4], curls[i]);
                    figure.AnimateHands(1f / 60f);
                }

                for (int i = 0; i < 60; i++) Step(i);

                var stamps = new long[300];
                long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 300; i++)
                {
                    long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                    Step(i + 60);
                    stamps[i] = System.Diagnostics.Stopwatch.GetTimestamp() - t0;
                }
                long allocatedAfter = GC.GetAllocatedBytesForCurrentThread();
                Assert.AreEqual(0, allocatedAfter - allocatedBefore, "hand pose steps must allocate nothing");

                for (int i = 0; i < renderers.Length; i++)
                {
                    Assert.AreSame(meshes[i], renderers[i].sharedMesh, renderers[i].name + " mesh was rebuilt");
                    Assert.AreSame(materials[i], renderers[i].sharedMaterial, renderers[i].name + " material was rebuilt");
                }

                Array.Sort(stamps);
                double median = stamps[149] * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                double p95 = stamps[284] * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                Debug.Log($"HAND_PERF median={median:F3}ms p95={p95:F3}ms over 300 steps, alloc={allocatedAfter - allocatedBefore}B");
            }
            finally
            {
                Object.DestroyImmediate(parent.gameObject);
            }
        }

        [Test]
        public void LegacyJson_LoadsAndBuildsWith47BoneRig()
        {
            string legacy = CharacterPreset.Example(1).ToJson();
            var preset = CharacterPreset.FromJson(legacy);
            {
                using var figure = preset.Create();
                CheckRig(figure, "sync Create()");
            }

            var stageParent = new GameObject("Legacy JSON staged").transform;
            try
            {
                using var fit = preset.BeginFit(0f, stageParent);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                while (!fit.Step())
                {
                    if (watch.Elapsed.TotalSeconds > 60) Assert.Fail("Legacy staged fit timed out at " + fit.Stage);
                    System.Threading.Thread.Sleep(1);
                }
                using var staged = fit.Take();
                CheckRig(staged, "staged CharacterFit");
            }
            finally
            {
                Object.DestroyImmediate(stageParent.gameObject);
            }
        }

        static void CheckRig(Figure figure, string label)
        {
            var skin = BaseTests.Body(figure);
            Assert.AreEqual(51, skin.bones.Length, label);
            Assert.AreEqual(51, skin.sharedMesh.bindposes.Length, label);
            var scratch = new Mesh();
            try
            {
                skin.BakeMesh(scratch, true);
                Assert.Greater(scratch.vertexCount, 0, label);
                foreach (var v in scratch.vertices)
                    Assert.IsTrue(float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z), label);
            }
            finally
            {
                Object.DestroyImmediate(scratch);
            }
        }
    }
}
