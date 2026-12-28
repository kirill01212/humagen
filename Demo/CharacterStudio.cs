using System;
using System.Collections.Generic;
using UnityEngine;

namespace PapaNov.Humagen
{
    /// <summary>Interactive example. All generated objects belong to this component.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CharacterStudio : MonoBehaviour
    {
        public enum Framing { Lineup, Full, Portrait }
        public enum Section { Body, Face, Wardrobe }
        [SerializeField] Shader backdropShader;
        public Shader BackdropShader { set => backdropShader = value; }
        static readonly Vector4 Centres = new(1.395f, .465f, -.465f, -1.395f);
        readonly string[] profiles = { "F47", "M65", "M70", "F72" };
        static readonly string[] Views = { "Lineup", "Full body", "Portrait" };
        static readonly string[] Tabs = { "Body", "Face", "Outfit" };
        static readonly string[] Hands = { "Relaxed", "Fist", "Grip", "Point" };
        readonly CharacterPreset[] models = new CharacterPreset[4];
        readonly CharacterHistory[] histories = new CharacterHistory[4];
        readonly Figure[] figures = new Figure[4];
        readonly HandPosePreset[] handPose = new HandPosePreset[4];
        readonly float[] yaw = { -12, -4, 7, 14 };
        readonly float[] lift = new float[4];
        // History and JSON track the requested presets. The camera and
        // face-only edits must use the figures that are actually on screen.
        readonly CharacterPreset[] displayed = new CharacterPreset[4];
        readonly float[] displayedLift = new float[4];
        readonly bool[] queued = new bool[4];
        readonly bool[] failed = new bool[4];
        CharacterFit fit;
        int fittingSlot;
        bool superseded;
        float draftLift;

        public enum Motion { Still, Curl, PullUp }
        Motion motion;
        bool paused;
        float phase;

        /// <summary>True while any character in this studio is waiting for a new fit.</summary>
        public bool IsFitting => fit != null || Array.IndexOf(queued, true) >= 0;

        /// <summary>The selected character kept its previous figure after a fit error.</summary>
        public bool FitFailed => failed[selected];
        Camera lens;
        Material backdrop;
        Mesh screen;
        int selected, seed = 439;
        Framing view;
        Section section;
        CharacterPreset draft;
        bool dirty, poseDirty;
        string status;
        float statusUntil;
        float scale, width, pane;
        // Portrait windows such as phone browsers stack the panel below the
        // view. viewHeight is the logical height of the view in that layout.
        bool stacked;
        float viewHeight;
        bool dragging;
        int lastWidth, lastHeight;
        const float Height = 900, PanelWidth = 350;
        const float Inset = 27, Inner = PanelWidth - 2 * Inset;

        CharacterLightingMode sceneLighting;

        void Start()
        {
            // The studio sweep has no scene lights. Keep the portrait preset here.
            sceneLighting = CharacterLighting.Mode;
            CharacterLighting.Mode = CharacterLightingMode.Studio;
            lens = GetComponent<Camera>();
            backdrop = new Material(backdropShader);
            backdrop.SetVector("_Centres", Centres);
            screen = new Mesh { name = "Studio sweep" };
            screen.vertices = new[] {new Vector3(-1,-1),new Vector3(-1,3),new Vector3(3,-1)};
            screen.triangles = new[] { 0,1,2 };
            screen.bounds = new Bounds(Vector3.zero, Vector3.one * 100);
            for (int i=0;i<4;i++)
            {
                displayed[i] = models[i] = CharacterPreset.Example(i);
                histories[i] = new CharacterHistory(models[i]);
                figures[i] = models[i].Create();
                Place(i);
            }
            Select(0, Framing.Lineup, Section.Body);
        }

        void OnDestroy()
        {
            CharacterLighting.Mode = sceneLighting;
            fit?.Dispose();
            foreach (var figure in figures) figure?.Dispose();
            if (screen) Figure.Free(screen);
            if (backdrop) Figure.Free(backdrop);
        }

        void Place(int index)
        {
            var t = figures[index].Root;
            t.name = profiles[index];
            t.SetPositionAndRotation(new Vector3(Centres[index], 0, 0), Quaternion.Euler(0,yaw[index],0));
        }

        void Frame()
        {
            lastWidth = Screen.width;
            lastHeight = Screen.height;
            stacked = lastWidth < lastHeight;
            float aspect;
            if (stacked)
            {
                scale = Mathf.Min(lastWidth / PanelWidth, lastHeight * .68f / Height);
                width = lastWidth / scale;
                pane = width;
                viewHeight = lastHeight / scale - Height;
                float panel = Height * scale / lastHeight;
                aspect = lastWidth / (lastHeight - Height * scale);
                lens.rect = new Rect(0, panel, 1, 1 - panel);
            }
            else
            {
                scale = Mathf.Min(lastHeight / Height, lastWidth / 1210f);
                width = lastWidth / scale;
                pane = width - PanelWidth;
                viewHeight = lastHeight / scale;
                aspect = (lastWidth - PanelWidth * scale) / lastHeight;
                lens.rect = new Rect(0, 0, pane / width, 1);
            }
            bool group = view == Framing.Lineup;
            bool face = view == Framing.Portrait;
            for (int i=0;i<4;i++) figures[i].Root.gameObject.SetActive(group || i == selected);
            float h = displayed[selected].build.Height;
            float span = group ? Mathf.Max(2.42f, 3.82f / aspect) : face ? .55f : h * (1.34f + .23f*displayedLift[selected]);
            float y = group ? .925f : face ? h - .185f : h * (.515f + .13f*displayedLift[selected]);
            if (motion != Motion.Still)
            {
                // Leave room above the hands for the controls and fit the
                // widest pose even in a narrow portrait browser.
                bool pull = motion == Motion.PullUp;
                span = h * Mathf.Max(pull ? 1.88f : 1.67f, 1.36f / aspect);
                y = h * (pull ? .755f : .67f);
            }
            float distance = face ? 1.9f : 6.25f;
            lens.fieldOfView = Mathf.Atan(.5f * span / distance) * Mathf.Rad2Deg * 2;
            transform.SetPositionAndRotation(new Vector3(group ? 0 : Centres[selected], y, distance),
                                             Quaternion.Euler(0,180,0));
            backdrop.SetFloat("_Selected",selected);
            backdrop.SetFloat("_Group", group ? 1 : 0);
        }

        public void Select(int index, Framing framing, Section tab)
        {
            if (index != selected || framing != Framing.Full) StopMotion();
            selected = index;
            draft = models[index];
            draftLift = lift[index];
            view = framing;
            section = tab;
            dirty = poseDirty = false;
            status = null;
            Frame();
        }

        /// <summary>Set a short label for the selected slot in this studio.</summary>
        public void SetLabel(string instanceLabel)
        {
            if (string.IsNullOrWhiteSpace(instanceLabel)) throw new ArgumentException(nameof(instanceLabel));
            figures[selected].Root.name = profiles[selected] = instanceLabel;
        }

        /// <summary>Validate and apply a preset. Wait for IsFitting to clear before reading the result.</summary>
        public void SetPreset(CharacterPreset preset) => Apply(CharacterPreset.FromJson(preset.ToJson()));

        /// <summary>Rotate immediately and schedule any change in arm lift.</summary>
        public void SetPose(float armLift, float rotation)
        {
            if (!float.IsFinite(armLift)) throw new ArgumentOutOfRangeException(nameof(armLift));
            if (!float.IsFinite(rotation)) throw new ArgumentOutOfRangeException(nameof(rotation));
            StopMotion();
            draftLift = Mathf.Clamp01(armLift);
            if (lift[selected] != draftLift)
            {
                lift[selected] = draftLift;
                Request(models[selected]);
            }
            yaw[selected] = Mathf.Clamp(rotation, -180, 180);
            poseDirty = false;
            Place(selected);
            Frame();
        }

        /// <summary>Change detail on the selected model, keeping its measurements and outfit.</summary>
        public void SetDetail(DetailProfile profile)
        {
            var next = models[selected];
            if (next.detail == profile) return;
            next.detail = profile;
            Apply(next);
        }

        void StopMotion()
        {
            if (motion == Motion.Still) return;
            motion = Motion.Still;
            var figure = figures[selected];
            figure.Pose(displayedLift[selected]);
            // A gesture may have been interrupted before it reached its target.
            for (int side = 0; side < 2; side++)
                if (figure.GetHandPose((HandSide)side) != handPose[selected])
                    figure.SetHandPose((HandSide)side, handPose[selected]);
        }

        /// <summary>Play or seek a four-second cycle on the selected figure.
        /// Still restores the fitted stance, arm lift and gesture.</summary>
        public void SetMotion(Motion next, float cycle = 0, bool play = true)
        {
            if ((uint)next > (uint)Motion.PullUp) throw new ArgumentOutOfRangeException(nameof(next));
            if (!float.IsFinite(cycle)) throw new ArgumentOutOfRangeException(nameof(cycle));
            if (next == Motion.Still) StopMotion();
            else
            {
                motion = next;
                view = Framing.Full;
                phase = Mathf.Clamp01(cycle);
                paused = !play;
                SampleMotion();
            }
            Frame();
        }

        void SampleMotion()
        {
            if (motion == Motion.Curl) figures[selected].PoseLateralCurl(phase);
            else if (motion == Motion.PullUp) figures[selected].PosePullUp(phase);
        }

        void Update()
        {
            AdvanceFit();
            if (lastWidth != Screen.width || lastHeight != Screen.height) Frame();
            for (int i = 0; i < figures.Length; i++)
            {
                var figure = figures[i];
                if (!figure.Root.gameObject.activeSelf) continue;
                figure.AnimateFace(Time.deltaTime);
                if (i != selected || motion == Motion.Still) figure.AnimateHands(Time.deltaTime);
                else if (!paused)
                {
                    phase = Mathf.Repeat(phase + Time.deltaTime / 4, 1);
                    SampleMotion();
                }
            }
            Graphics.DrawMesh(screen, Matrix4x4.identity, backdrop, gameObject.layer, lens, 0, null,
                UnityEngine.Rendering.ShadowCastingMode.Off, false);
        }

        void Notice(string text)
        {
            status = text;
            statusUntil = Time.unscaledTime + 3;
        }

        void Request(CharacterPreset next)
        {
            // Keep one in-flight request and at most one pending edit per
            // slot. A new edit can also undo a request before it completes.
            bool immediate = lift[selected] == displayedLift[selected]
                && next.TryUpdateFace(figures[selected], displayed[selected]);
            if (fit != null && selected == fittingSlot) superseded = true;
            failed[selected] = false;
            queued[selected] = !immediate;
            if (immediate) displayed[selected] = next;
        }

        void AdvanceFit()
        {
            if (fit == null)
            {
                fittingSlot = queued[selected] ? selected : Array.IndexOf(queued, true);
                if (fittingSlot < 0) return;
                queued[fittingSlot] = false;
                superseded = false;
            }
            int index = fittingSlot;
            try
            {
                if (superseded)
                {
                    if (fit.IsComputing) return;
                }
                else
                {
                    fit ??= models[index].BeginFit(lift[index]);
                    if (!fit.Step()) return;
                    var previous = figures[index];
                    figures[index] = fit.Take();
                    figures[index].SetHandPose(HandSide.Left, handPose[index]);
                    figures[index].SetHandPose(HandSide.Right, handPose[index]);
                    displayed[index] = models[index];
                    displayedLift[index] = lift[index];
                    Place(index);
                    previous.Root.gameObject.SetActive(false);
                    previous.Dispose();
                    if (index == selected) SampleMotion();
                    Frame();
                }
            }
            catch (Exception error)
            {
                if (!superseded) failed[index] = true;
                Debug.LogException(error, this);
            }
            fit?.Dispose();
            fit = null;
        }

        void Apply(CharacterPreset next, bool remember = true)
        {
            try
            {
                Request(next);
                models[selected] = draft = next;
                if (remember) histories[selected].Push(next);
                Frame();
                status = null;
            }
            catch (Exception e) when (e is ArgumentException || e is FormatException || e is KeyNotFoundException || e is NotSupportedException)
            {
                draft = models[selected];
                Notice("Check preset values and clothing slots.");
            }
        }

        // The demo uses the built-in IMGUI font and draws its controls in a 900-unit canvas.
        static readonly Color Ink = Hex(0x192124), Paper = Hex(0xf4f5f1), Sub = Hex(0xb8c4c5),
            Slate = Hex(0x283236), Field = Hex(0x344246), Line = Hex(0x445255),
            Accent = Hex(0xbfe59d), Dark = Hex(0x121b1b), Muted = Hex(0x526062);
        static Color Hex(int n) => new Color32((byte)(n >> 16), (byte)(n >> 8), (byte)n, 255);
        readonly Dictionary<(int, FontStyle, TextAnchor), GUIStyle> styles = new();
        static void Fill(Rect r, Color color)
        {
            if (QualitySettings.activeColorSpace == ColorSpace.Linear) color = color.linear;
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, 0);
        }
        void Text(Rect r, string value, int size, Color color, bool bold = false,
                  TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            var style = bold ? FontStyle.Bold : FontStyle.Normal;
            if (!styles.TryGetValue((size,style,alignment), out var label))
            {
                label = new GUIStyle(GUI.skin.label) {fontSize=size, fontStyle=style, alignment=alignment,
                    padding=new RectOffset(), clipping=TextClipping.Clip, wordWrap=false};
                styles.Add((size,style,alignment), label);
            }
            label.normal.textColor = color;
            GUI.Label(r, value, label);
        }
        bool Button(Rect r, string title, bool on=false, bool light=false, bool enabled=true)
        {
            bool hover = enabled && r.Contains(Event.current.mousePosition);
            Color bg = light ? (on ? Ink : hover ? Color.white : Paper) :
                               (on ? Accent : hover ? Line : Field);
            Fill(r,bg);
            Text(r,title,15,light ? (on ? Paper : Ink) : (on ? Dark : enabled ? Paper : Hex(0x93a0a2)),
                 on,TextAnchor.MiddleCenter);
            return GUI.Button(r, GUIContent.none, GUIStyle.none) && enabled;
        }
        void Caption(float y,string value) =>
            Text(new Rect(Inset,y,Inner,24),value,13,Sub,true);

        float Slider(float y, string title, float value, float lo, float hi, string display, out bool changed, float left=Inset)
        {
            Text(new Rect(left,y,190,24), title,16,Paper);
            Text(new Rect(left+190,y,Inner-190,24),display,16,Accent,true,TextAnchor.MiddleRight);
            var track = new Rect(left,y+27,Inner,20);
            var a = Event.current;
            int id = GUIUtility.GetControlID(FocusType.Passive,track);
            float next = value;
            if (GUI.enabled && a.type == EventType.MouseDown && a.button == 0 && track.Contains(a.mousePosition))
                GUIUtility.hotControl = id;
            if (GUIUtility.hotControl == id && (a.type == EventType.MouseDown ||
                a.type == EventType.MouseDrag || a.type == EventType.MouseUp))
            {
                next = Mathf.Lerp(lo,hi,(a.mousePosition.x-track.x-6)/(track.width-12));
                if (a.type == EventType.MouseUp) GUIUtility.hotControl = 0;
                a.Use();
            }
            float x = 6 + Mathf.InverseLerp(lo,hi,next)*(Inner-12);
            Fill(new Rect(left,y+35,Inner,3),Line);
            Fill(new Rect(left,y+35,x,3),Accent);
            Fill(new Rect(left+x-6,y+30,12,13),Accent);
            changed = value != next;
            return next;
        }

        void Parameter(float y, string title, ref float value, float lo=0, float hi=1, float left=Inset)
        {
            value = Slider(y,title,value,lo,hi,value.ToString("0.00"),out bool changed, left);
            dirty |= changed;
        }

        void BodyControls()
        {
            ref var b = ref draft.build;
            float bmi = Mathf.Clamp(b.BMI,17,36);
            b.Height = Slider(198,"Height",b.Height,1.5f,1.95f,$"{b.Height*100:0.0} cm",out bool heightChanged);
            bmi = Slider(254,"Body mass index",bmi,17,36,$"{bmi:0.0}",out bool massChanged);
            if (heightChanged || massChanged)
            {
                draft.Resize(b.Height,bmi);
                dirty = true;
            }
            Parameter(310,"Muscle",ref b.Muscle);
            Parameter(366,"Frame",ref b.Frame);
            Parameter(422,"Body blend",ref b.Sex);
            float shoulder = b.Delta[Measure.Shoulders];
            Parameter(478,"Shoulder width",ref shoulder,-.2f,.2f);
            if (shoulder != b.Delta[Measure.Shoulders]) b.Delta[Measure.Shoulders] = shoulder;
        }

        readonly FacePanel facePanel = new();

        void FaceControls()
        {
            float FaceSlider(Rect row, string title, float value, float min)
            {
                Parameter(row.y, title, ref value, min, 1, row.x);
                return value;
            }
            if (facePanel.Draw(new Rect(Inset, 174, Inner + 22, 326), 56, ref draft.build.Face,
                (r, text, on) => Button(r, text, on), FaceSlider))
            {
                dirty = true;
                // Preview on the existing figure. Apply records one history
                // entry on release, also when a body fit is still pending.
                if (GUIUtility.hotControl != 0)
                    draft.TryUpdateFace(figures[selected], displayed[selected]);
            }

            ref var f = ref draft.build.Face;
            Text(new Rect(Inset,500,52,30),"Hair",16,Paper);
            const int count = (int)HairStyle.TwinBraids + 1;
            int hair = (int)f.hair;
            if (Button(new Rect(Inset+56,500,34,30),"<")) hair = (hair + count - 1) % count;
            if (Button(new Rect(Inset+Inner-34,500,34,30),">")) hair = (hair + 1) % count;
            Text(new Rect(Inset+94,500,Inner-132,30),((HairStyle)hair).ToString(),16,Accent,true,TextAnchor.MiddleCenter);
            if (hair != (int)f.hair)
            {
                f.hair = (HairStyle)hair;
                dirty = true;
            }
        }

        void OutfitControls()
        {
            Caption(194,"CLOTHING SET");
            for (int i=0;i<CharacterPreset.Looks.Length;i++)
            {
                var ids = CharacterPreset.Outfit(i);
                bool on = Array.TrueForAll(ids,id=>Array.IndexOf(draft.outfit,id)>=0)
                       && ids.Length == draft.outfit.Length;
                if (Button(new Rect(Inset+(i%2)*151,228+(i/2)*48,145,40),CharacterPreset.Looks[i],on))
                {
                    draft.outfit = ids;
                    dirty = true;
                }
            }
            Caption(420, "GARMENTS");
            int count = draft.outfit.Length;
            if (count == 0) Text(new Rect(Inset,448,Inner,24),"Underwear only",15,Paper);
            int rows = count <= 4 ? 4 : (count + 1) / 2;
            float stride = Mathf.Min(20, 82f / rows);
            for (int i=0; i<count; i++)
            {
                var cell = new Rect(Inset + i/rows*151,448 + (i%rows)*stride, count <= 4 ? Inner : 145,stride);
                Text(cell,draft.outfit[i],rows > 4 ? 12 : 15,Paper);
            }
        }

        void Panel()
        {
            Fill(new Rect(0,0,PanelWidth,Height),Ink);
            Text(new Rect(Inset,23,Inner,23),"CHARACTER EDITOR",14,Accent,true);
            string name = profiles[selected];
            Text(new Rect(Inset,49,96,53),name,name.Length > 3 ? 27 : 37,Paper,true);
            var b = draft.build;
            Text(new Rect(Inset+100,58,Inner-100,40),$"{b.Height*100:0} cm  /  {b.Mass:0.#} kg",
                 17,Sub,false,TextAnchor.MiddleRight);
            for (int i=0;i<3;i++)
                if (Button(new Rect(Inset+i*100,126,96,41),Tabs[i],(int)section==i))
                    Select(selected,view,(Section)i);
            if (section==Section.Body) BodyControls();
            else if (section==Section.Face) FaceControls();
            else OutfitControls();
            Caption(540,"DETAIL");
            if (Button(new Rect(Inset+78,534,104,36),"Scene",draft.detail==DetailProfile.Scene))
                SetDetail(DetailProfile.Scene);
            if (Button(new Rect(Inset+185,534,111,36),"Portrait",draft.detail==DetailProfile.Portrait))
                SetDetail(DetailProfile.Portrait);
            Fill(new Rect(Inset,580,Inner,1),Line);
            if (motion == Motion.Still)
            {
                draftLift = Slider(606,"Arm lift",draftLift,0,1,$"{draftLift*100:0}%",out bool arms);
                poseDirty |= arms;
            }
            else
            {
                phase = Slider(606,"Cycle",phase,0,1,$"{phase*100:0}%",out bool seek);
                if (seek)
                {
                    paused = true;
                    SampleMotion();
                }
            }
            yaw[selected] = Slider(662,"Rotation",yaw[selected],-180,180,$"{yaw[selected]:0}°",out bool turn);
            if (turn) Place(selected);
            if (GUIUtility.hotControl == 0)
            {
                if (dirty) Apply(draft);
                else if (poseDirty) SetPose(draftLift, yaw[selected]);
                dirty = poseDirty = false;
            }
            var history = histories[selected];
            if (Button(new Rect(Inset,735,86,40),"Undo",false,false,history.CanUndo)) Apply(history.Move(-1),false);
            if (Button(new Rect(Inset+91,735,86,40),"Redo",false,false,history.CanRedo)) Apply(history.Move(1),false);
            if (Button(new Rect(Inset+182,735,114,40),"Random",true))
            {
                var next = CharacterPreset.Random(++seed);
                next.detail = models[selected].detail;
                Apply(next);
            }
            if (Button(new Rect(Inset,786,145,40),"Copy JSON"))
            {
                GUIUtility.systemCopyBuffer = models[selected].ToJson();
                Notice("Preset copied.");
            }
            if (Button(new Rect(Inset+151,786,145,40),"Paste JSON"))
            {
                try { Apply(CharacterPreset.FromJson(GUIUtility.systemCopyBuffer)); }
                catch (Exception e) when (e is ArgumentException || e is FormatException || e is KeyNotFoundException || e is NotSupportedException)
                { Notice("Invalid character preset."); }
            }
            if (FitFailed)
            {
                Text(new Rect(Inset,844,210,27),"Fit failed. Previous fit shown.",14,Paper);
                if (Button(new Rect(Inset+216,841,80,33),"Retry")) Request(models[selected]);
            }
            else
            {
                int waiting = fit != null ? fittingSlot : Array.IndexOf(queued, true);
                string hint = waiting >= 0 ? $"Fitting {profiles[waiting]}…" : "Release a slider to refit the clothing.";
                Text(new Rect(Inset,844,Inner,27),Time.unscaledTime < statusUntil && status!=null
                     ? status : hint,14,waiting >= 0 ? Accent : Sub);
            }
        }

        // Drag across the view with a mouse or finger to turn the selected
        // character, the same yaw as the Rotation slider. Buttons drawn
        // earlier consume their own clicks.
        void DragRotate()
        {
            var e = Event.current;
            var area = new Rect(0, 0, pane, viewHeight);
            if (e.type == EventType.MouseDown && e.button == 0 && GUIUtility.hotControl == 0
                && area.Contains(e.mousePosition))
            {
                dragging = true;
                e.Use();
            }
            else if (dragging && e.type == EventType.MouseDrag)
            {
                yaw[selected] = Mathf.Repeat(yaw[selected] + 180 - e.delta.x * .6f, 360) - 180;
                Place(selected);
                e.Use();
            }
            else if (dragging && e.type == EventType.MouseUp)
            {
                dragging = false;
                e.Use();
            }
        }

        void OnGUI()
        {
            if (!backdrop) return;
            var saved = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale,scale,1));
            if (stacked)
            {
                Fill(new Rect(0,viewHeight,width,Height),Ink);
                GUI.BeginGroup(new Rect((width-PanelWidth)*.5f,viewHeight,PanelWidth,Height));
            }
            else
            {
                float offset = (Screen.height / scale - Height)*.5f;
                Fill(new Rect(pane,0,PanelWidth,Screen.height/scale),Ink);
                GUI.BeginGroup(new Rect(pane,offset,PanelWidth,Height));
            }
            Panel();
            GUI.EndGroup();
            Text(new Rect(34,21,280,40),"Humagen",27,Ink,true);
            Text(new Rect(35,60,270,21),"PAPA NOV    /    FITTING STUDIO",13,Muted,true);
            for (int i=0;i<3;i++)
                if (Button(new Rect(pane-341+i*103,30,101,37),Views[i],(int)view==i,true))
                    Select(selected,(Framing)i,section);
            for (int i=0;i<4;i++)
                if (Button(new Rect(pane-341+i*77,74,75,32),Hands[i],motion==Motion.Still && (int)handPose[selected]==i,true))
                {
                    if (motion != Motion.Still) SetMotion(Motion.Still);
                    handPose[selected] = (HandPosePreset)i;
                    figures[selected].TransitionHandPose(HandSide.Left, handPose[selected], .25f);
                    figures[selected].TransitionHandPose(HandSide.Right, handPose[selected], .25f);
                }
            if (Button(new Rect(pane-341,110,75,32),"Still",motion==Motion.Still,true)) SetMotion(Motion.Still);
            if (Button(new Rect(pane-264,110,75,32),"Curl",motion==Motion.Curl,true)) SetMotion(Motion.Curl);
            if (Button(new Rect(pane-187,110,75,32),"Pull-up",motion==Motion.PullUp,true)) SetMotion(Motion.PullUp);
            if (motion != Motion.Still && Button(new Rect(pane-110,110,75,32),paused ? "Play" : "Pause",false,true))
                paused = !paused;
            float bottom = viewHeight - 70;
            for (int i=0;i<4;i++)
            {
                float x = view==Framing.Lineup
                    ? lens.WorldToViewportPoint(figures[i].Root.position).x*pane : pane*.5f + (i-1.5f)*92;
                if (Button(new Rect(x-42,bottom,84,38),profiles[i],selected==i,true))
                    Select(i,view,section);
            }
            DragRotate();
            GUI.matrix = saved;
        }
    }
}
