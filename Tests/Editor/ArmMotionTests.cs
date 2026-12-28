using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace PapaNov.Humagen.Tests
{
    public sealed class ArmMotionTests
    {
        [Test]
        public void CurlIsLocalReversibleAndPrivate()
        {
            var preset = CharacterPreset.Example(0);
            preset.outfit = CharacterPreset.Outfit(CharacterPreset.BaseLook);
            using var figure = preset.Create();
            using var neighbour = preset.Create();
            var skin = BaseTests.Body(figure);
            var shared = skin.sharedMesh;
            Assert.AreSame(shared, BaseTests.Body(neighbour).sharedMesh);
            Assert.AreEqual(-1, shared.GetBlendShapeIndex("Elbow contour"));
            figure.SetHandPose(HandSide.Left, HandPosePreset.Point);
            figure.Root.SetPositionAndRotation(new Vector3(1, 2, -3), Quaternion.Euler(8, 71, 0));
            figure.PoseLateralCurl(.28f);
            var fitted = skin.sharedMesh;
            Assert.AreNotSame(shared, fitted);
            Assert.AreSame(shared, BaseTests.Body(neighbour).sharedMesh);
            int pressure = fitted.GetBlendShapeIndex("Elbow compression");
            int contour = fitted.GetBlendShapeIndex("Elbow contour");
            Assert.AreEqual(14, fitted.GetBlendShapeFrameCount(pressure));
            Assert.AreEqual(16, fitted.GetBlendShapeFrameCount(contour));
            Assert.Greater(skin.GetBlendShapeWeight(contour), 0);
            var joints = skin.bones;
            var wrist = figure.Root.InverseTransformPoint(joints[7].position);
            var sample = new Mesh();
            try
            {
                skin.BakeMesh(sample);
                var forward = sample.vertices;
                figure.PoseLateralCurl(.5f);
                Assert.AreEqual(100f, skin.GetBlendShapeWeight(pressure), .001f);
                figure.Root.rotation = Quaternion.identity;
                figure.PoseLateralCurl(.72f);
                Assert.That(Vector3.Distance(figure.Root.InverseTransformPoint(joints[7].position), wrist), Is.LessThan(.00001f));
                skin.BakeMesh(sample);
                var reverse = sample.vertices;
                float max = 0;
                for (int i = 0; i < forward.Length; i++)
                    max = Mathf.Max(max, Vector3.Distance(forward[i], reverse[i]));
                Assert.Less(max, .00001f);
            }
            finally { UnityEngine.Object.DestroyImmediate(sample); }
            figure.PoseLateralCurl(0);
            var axis = (joints[7].position - joints[5].position).normalized;
            Assert.Greater(Vector3.Dot(axis, Vector3.left), .9999f);
            Assert.AreSame(fitted, skin.sharedMesh);
            figure.Pose(.3f);
            Assert.AreSame(shared, skin.sharedMesh);
            Assert.AreEqual(HandPosePreset.Point, figure.GetHandPose(HandSide.Left));
            Assert.AreEqual(HandPosePreset.Relaxed, figure.GetHandPose(HandSide.Right));
        }

        [Test]
        public void PullKeepsBothHandsOnSupportAndDoesNotMoveRoot()
        {
            using var figure = CharacterPreset.Example(1).Create();
            var skin = BaseTests.Body(figure);
            var mesh = skin.sharedMesh;
            var j = skin.bones;
            figure.Root.SetPositionAndRotation(new Vector3(2, -1, 3), Quaternion.Euler(0, 53, 0));
            var start = j[0].position;
            figure.PoseLateralCurl(.5f);
            figure.PosePullUp(0);
            Assert.AreSame(mesh, skin.sharedMesh);
            var left = j[7].position;
            var right = j[10].position;
            foreach (float phase in new[] { .25f, .5f, .75f, 1f })
            {
                figure.PosePullUp(phase);
                Assert.Less(Vector3.Distance(j[7].position, left), .00001f);
                Assert.Less(Vector3.Distance(j[10].position, right), .00001f);
                Assert.AreEqual(HandPosePreset.Grip, figure.GetHandPose(HandSide.Right));
                if (phase == .5f)
                {
                    Assert.Greater(j[0].position.y - start.y, .35f);
                    Assert.Greater(Vector3.Angle(j[6].position - j[5].position, j[7].position - j[6].position), 110);
                }
            }
            Assert.AreEqual(new Vector3(2, -1, 3), figure.Root.position);
            figure.Pose();
            Assert.Less(Vector3.Distance(j[0].position, start), .00001f);
            Assert.AreEqual(HandPosePreset.Relaxed, figure.GetHandPose(HandSide.Right));
        }

        [Test]
        public void StudioCanSeekRefitAndReturnToLineup()
        {
            var host = new GameObject("Studio motion", typeof(Camera));
            var studio = host.AddComponent<CharacterStudio>();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            void Run(string method) => typeof(CharacterStudio).GetMethod(method, flags).Invoke(studio, null);
            try
            {
                studio.BackdropShader = Shader.Find("Humagen/Studio Backdrop");
                Run("Start");
                var figures = (Figure[])typeof(CharacterStudio).GetField("figures", flags).GetValue(studio);
                var previous = figures[0];
                studio.SetMotion(CharacterStudio.Motion.Curl, .5f, false);
                Assert.IsFalse(figures[1].Root.gameObject.activeSelf);
                var preset = CharacterPreset.Example(0);
                preset.outfit = CharacterPreset.Outfit(CharacterPreset.BaseLook);
                studio.SetPreset(preset);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                while (studio.IsFitting)
                {
                    if (watch.Elapsed.TotalSeconds > 60) Assert.Fail("Studio refit timed out");
                    Run("AdvanceFit");
                    if (studio.IsFitting) System.Threading.Thread.Sleep(1);
                }
                Assert.IsFalse(studio.FitFailed);
                Assert.AreNotSame(previous, figures[0]);
                var skin = BaseTests.Body(figures[0]);
                int compression = skin.sharedMesh.GetBlendShapeIndex("Elbow compression");
                Assert.AreEqual(100, skin.GetBlendShapeWeight(compression), .001f);
                studio.SetMotion(CharacterStudio.Motion.PullUp, .5f, false);
                Assert.AreEqual(-1, skin.sharedMesh.GetBlendShapeIndex("Elbow compression"));
                studio.Select(1, CharacterStudio.Framing.Lineup, CharacterStudio.Section.Body);
                Assert.IsTrue(figures[1].Root.gameObject.activeSelf);
                Assert.AreEqual(HandPosePreset.Relaxed, figures[0].GetHandPose(HandSide.Left));
                Assert.Less(Vector3.Distance(skin.bones[0].localPosition, figures[0].Rig.Bind[0]), .00001f);
            }
            finally
            {
                Run("OnDestroy");
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void SamplingAfterFitReusesMeshAndAllocatesNoManagedMemory()
        {
            using var figure = CharacterPreset.Example(0).Create();
            var skin = BaseTests.Body(figure);
            void Check(Action<float> sample)
            {
                for (int i = 0; i < 10; i++) sample(i * .1f);
                var mesh = skin.sharedMesh;
                long start = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 100; i++) sample(i * .01f);
                long allocated = GC.GetAllocatedBytesForCurrentThread() - start;
                Assert.AreEqual(0, allocated, sample.Method.Name);
                Assert.AreSame(mesh, skin.sharedMesh);
            }
            Check(figure.PoseLateralCurl);
            Check(figure.PosePullUp);
        }
    }
}
