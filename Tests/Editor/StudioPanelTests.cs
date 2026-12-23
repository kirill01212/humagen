using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PapaNov.Humagen.Tests
{
    // Run the same IMGUI panel as the player, in logical panel coordinates.
    // No hooks in the delivered runtime and no access to the OS clipboard.
    public sealed class StudioPanelTests : EditorWindow
    {
        Action draw;

        void OnGUI() => draw?.Invoke();

        void Send(EventType type, float x, float y) =>
            SendEvent(new Event { type=type, mousePosition=new Vector2(x,y), button=0 });

        void Click(float x, float y)
        {
            Send(EventType.MouseDown,x,y);
            Send(EventType.MouseUp,x,y);
        }

        void Drag(float y, bool high)
        {
            float x = high ? 320 : 30;
            Send(EventType.MouseDown,175,y);
            Send(EventType.MouseDrag,x,y);
            Send(EventType.MouseUp,x,y);
        }

        [Test]
        public static void FaceGroupsScrollDragResetAndUndo()
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var host = new GameObject("Studio controls", typeof(Camera));
            var window = CreateInstance<StudioPanelTests>();
            var studio = host.AddComponent<CharacterStudio>();
            Action Method(string name) =>
                (Action)typeof(CharacterStudio).GetMethod(name,flags).CreateDelegate(typeof(Action),studio);
            T Read<T>(object o, string name) => (T)o.GetType().GetField(name,flags).GetValue(o);
            Figure Model() => Read<Figure[]>(studio, "figures")[0];
            float Breadth() => Model().CurrentFace.faceBreadth;
            void Scroll(float amount)
            {
                window.SendEvent(new Event { type = EventType.ScrollWheel,
                    mousePosition = new Vector2(175,300), delta = new Vector2(0,amount) });
                window.Send(EventType.MouseMove,175,300);
            }
            try
            {
                studio.BackdropShader = Shader.Find("Humagen/Studio Backdrop");
                Method("Start")();
                window.position = new Rect(0,0,350,900);
                window.draw = Method("Panel");
                window.ShowPopup();
                window.Click(175,145);
                var initial = Model();
                var groups = Read<object>(studio, "facePanel");
                Scroll(6);
                Assert.That(Read<Vector2>(groups, "scroll").y, Is.GreaterThan(0));
                Scroll(-30);
                window.Click(175,186);
                window.Click(175,215);
                Assert.That(Read<bool[]>(groups, "open")[0], Is.True);
                window.Send(EventType.MouseDown,175,269);
                window.Send(EventType.MouseDrag,280,269);
                Assert.That(Breadth(), Is.GreaterThan(.5f), "Live figure");
                Assert.That(Read<CharacterPreset[]>(studio, "models")[0].build.Face.faceBreadth, Is.Zero);
                window.Send(EventType.MouseUp,280,269);
                float after = Breadth();
                Assert.That(after, Is.GreaterThan(.5f));
                window.Click(246,243);
                Assert.That(Breadth(), Is.Zero);
                window.Click(65,755);
                Assert.That(Breadth(), Is.EqualTo(after));
                window.Click(155,755);
                Assert.That(Breadth(), Is.Zero);
                var preset = CharacterPreset.Example(0);
                preset.build.Face.faceBreadth = .7f;
                preset.build.Face.earSpread = -.5f;
                preset.build.Face.age = .38f;
                studio.SetPreset(preset);
                window.Click(280,215);
                Assert.That(Breadth(), Is.Zero);
                Assert.That(Model().CurrentFace.earSpread, Is.EqualTo(-.5f));
                window.Click(280,186);
                Assert.That(Model().CurrentFace.earSpread, Is.Zero);
                Assert.That(Model().CurrentFace.age, Is.EqualTo(.38f));
                window.Click(175,215);
                Assert.That(Read<bool[]>(groups, "open")[0], Is.False);
                Assert.That(Model(), Is.SameAs(initial));
                Assert.That(studio.IsFitting, Is.False);
            }
            finally
            {
                window.draw = null;
                window.Close();
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public static void EditThroughMouseEvents()
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var host = new GameObject("Panel test", typeof(Camera));
            var window = CreateInstance<StudioPanelTests>();
            var studio = host.AddComponent<CharacterStudio>();
            Action Method(string name) =>
                (Action)typeof(CharacterStudio).GetMethod(name,flags).CreateDelegate(typeof(Action),studio);
            T Read<T>(string name) => (T)typeof(CharacterStudio).GetField(name,flags).GetValue(studio);
            CharacterPreset Current() => Read<CharacterPreset[]>("models")[0];
            try
            {
                // Same shader whether the kit is in Assets or installed as a package.
                var backdrop = Shader.Find("Humagen/Studio Backdrop");
                Assert.IsNotNull(backdrop, "Studio backdrop shader");
                studio.BackdropShader = backdrop;
                Method("Start")();
                var figures = Read<Figure[]>("figures");
                var updateFit = Method("AdvanceFit");
                // Synchronous Edit Mode tests do not receive the player's Update.
                // Step exactly the same queue, without drawing into the active view.
                double FinishFit()
                {
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    double peak = 0;
                    while (studio.IsFitting)
                    {
                        if (clock.Elapsed.TotalSeconds > 60) Assert.Fail("Studio fit timed out");
                        var start = clock.Elapsed.TotalMilliseconds;
                        updateFit();
                        peak = Math.Max(peak, clock.Elapsed.TotalMilliseconds - start);
                        if (studio.IsFitting) System.Threading.Thread.Sleep(1);
                    }
                    Assert.That(studio.FitFailed, Is.False);
                    return peak;
                }
                window.position = new Rect(0,0,350,900);
                window.draw = Method("Panel");
                window.ShowPopup();
                window.Click(275,145);
                Assert.That(Read<CharacterStudio.Section>("section"),Is.EqualTo(CharacterStudio.Section.Wardrobe));
                var initial = figures[0];
                window.Click(80,390);
                Assert.That(Current().outfit,Is.Empty);
                Assert.That(studio.IsFitting, Is.True);
                updateFit();
                Assert.That(figures[0], Is.SameAs(initial));
                Assert.That(initial.Root.gameObject.activeSelf, Is.True);
                FinishFit();
                var foundation = figures[0];
                Assert.That(foundation, Is.Not.SameAs(initial));
                BaseTests.Coverage(BaseTests.Body(foundation).sharedMesh);
                window.Click(65,755);
                Assert.That(Current().ToJson(),Is.EqualTo(CharacterPreset.Example(0).ToJson()));
                updateFit();
                window.Click(155,755);
                Assert.That(Current().outfit,Is.Empty);
                FinishFit();
                Assert.That(figures[0], Is.SameAs(foundation), "An obsolete Undo result replaced the current fit");
                window.Click(273,552);
                Assert.AreEqual(DetailProfile.Portrait,Current().detail);
                window.Click(146,552);
                Assert.AreEqual(DetailProfile.Scene,Current().detail);
                foreach (bool high in new[] {true,false})
                {
                    window.Click(75,145);
                    for(int row=0;row<6;row++) window.Drag(235+56*row,high);
                    var b = Current().build;
                    float unit = high ? 1 : 0, signed = high ? 1 : -1;
                    Assert.That(b.Height,Is.EqualTo(high ? 1.95f : 1.5f));
                    Assert.That(b.BMI,Is.EqualTo(high ? 36 : 17).Within(.0001));
                    Assert.That(b.Frame,Is.EqualTo(unit));
                    Assert.That(b.Muscle,Is.EqualTo(unit));
                    Assert.That(b.Sex,Is.EqualTo(unit));
                    Assert.That(b.Delta[Measure.Shoulders],Is.EqualTo(signed*.2f));
                    window.Click(175,145);
                    for(int row=0;row<6;row++) window.Drag(235+50*row,high);
                    var f = Current().build.Face;
                    Assert.That(f.age,Is.EqualTo(unit));
                    Assert.That(new[]{f.jaw,f.cheekbones,f.noseWidth,f.eyeSpacing,f.lips},Is.All.EqualTo(signed));
                    window.Drag(643,high);
                    window.Drag(699,high);
                    Assert.That(Read<float[]>("lift")[0],Is.EqualTo(unit));
                    Assert.That(Read<float[]>("yaw")[0],Is.EqualTo(signed*180));
                    FinishFit();
                    Assert.That(figures[0].Rig.Dims.Height, Is.EqualTo(b.Height));
                    Assert.That(figures[0].CurrentFace.jaw, Is.EqualTo(f.jaw));
                    BaseTests.Coverage(BaseTests.Body(figures[0]).sharedMesh);
                }
                string before = Current().ToJson();
                window.Click(250,755);
                Assert.That(Current().ToJson(),Is.Not.EqualTo(before));
                window.Click(60,755);
                Assert.That(Current().ToJson(),Is.EqualTo(before));
                FinishFit();

                var crop = Current();
                crop.build.Face.hair = HairStyle.Crop;
                studio.SetPreset(crop);
                window.Click(175,145);
                var labelStyle = Read<System.Collections.Generic.Dictionary<(int, FontStyle, TextAnchor), GUIStyle>>("styles")
                    [(16, FontStyle.Bold, TextAnchor.MiddleCenter)];
                // Both panel orientations use the same 164-unit name field.
                foreach (string name in Enum.GetNames(typeof(HairStyle)))
                    Assert.That(labelStyle.CalcSize(new GUIContent(name)).x, Is.LessThanOrEqualTo(164), name);
                var hairFigure = figures[0];
                Vector3[] CheckHair(HairStyle style)
                {
                    var expected = crop;
                    expected.build.Face.hair = style;
                    Assert.That(Current().ToJson(), Is.EqualTo(expected.ToJson()));
                    Assert.That(Read<CharacterPreset>("draft").build.Face.hair, Is.EqualTo(style));
                    Assert.That(studio.IsFitting, Is.False);
                    Assert.That(figures[0], Is.SameAs(hairFigure));
                    Assert.That(hairFigure.CurrentFace.hair, Is.EqualTo(style));
                    return hairFigure.Joints[4].Find("Hair").GetComponent<MeshFilter>().sharedMesh.vertices;
                }
                Vector3[] ClickHair(float x, HairStyle style)
                {
                    string saved = Current().ToJson();
                    window.Send(EventType.MouseDown,x,515);
                    Assert.That(Current().ToJson(), Is.EqualTo(saved), "Hair should change on click release");
                    window.Send(EventType.MouseUp,x,515);
                    return CheckHair(style);
                }
                var cropVertices = CheckHair(HairStyle.Crop);
                ClickHair(306, HairStyle.Quiff);
                CollectionAssert.AreEqual(cropVertices, ClickHair(100, HairStyle.Crop));
                var braidVertices = ClickHair(100, HairStyle.TwinBraids);
                CollectionAssert.AreNotEqual(cropVertices, braidVertices);
                string braid = Current().ToJson();
                CollectionAssert.AreEqual(cropVertices, ClickHair(306, HairStyle.Crop));
                window.Click(65,755);
                CollectionAssert.AreEqual(braidVertices, CheckHair(HairStyle.TwinBraids));
                window.Click(155,755);
                CollectionAssert.AreEqual(cropVertices, CheckHair(HairStyle.Crop));
                studio.SetPreset(CharacterPreset.FromJson(braid));
                CollectionAssert.AreEqual(braidVertices, CheckHair(HairStyle.TwinBraids));

                // A new preset and pose in the same frame share one build.
                // Changing the selected slot must not publish into that slot.
                studio.Select(1, CharacterStudio.Framing.Full, CharacterStudio.Section.Body);
                var field = CharacterPreset.Example(1);
                field.Resize(field.build.Height + .01f, field.build.BMI);
                var original = figures[1];
                studio.SetPreset(field);
                studio.SetPose(.65f, 36);
                Assert.That(figures[1], Is.SameAs(original));
                Assert.That(studio.IsFitting, Is.True);
                var shown = figures[0];
                studio.Select(0, CharacterStudio.Framing.Full, CharacterStudio.Section.Body);
                double peak = FinishFit();
                Debug.Log(FormattableString.Invariant($"STUDIO M65 65% peak step {peak:F2} ms"));
                Assert.That(figures[0], Is.SameAs(shown));
                Assert.That(figures[1], Is.Not.SameAs(original));
                Assert.That(figures[1].Rig.Dims.Height, Is.EqualTo(field.build.Height).Within(.00001f));
                Assert.That(figures[1].Root.gameObject.activeSelf, Is.False);
                Assert.That(Quaternion.Angle(figures[1].Root.localRotation, Quaternion.Euler(0,36,0)), Is.LessThan(.1f));
                studio.Select(1, CharacterStudio.Framing.Full, CharacterStudio.Section.Body);
                Assert.That(studio.FitFailed, Is.False);
                Assert.That(figures[1].Root.gameObject.activeSelf, Is.True);
            }
            finally
            {
                window.draw = null;
                window.Close();
                Object.DestroyImmediate(host);
            }
        }
    }
}
