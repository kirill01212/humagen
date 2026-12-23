using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace PapaNov.Humagen.Editor
{
    /// <summary>Edit a CharacterPreset in isolation without entering Play mode.</summary>
    public sealed class HumagenWindow : EditorWindow
    {
        const int Header = 62, Footer = 68, ControlsHeight = 678;
        static readonly string[] Examples = { "F47", "M65", "M70", "F72" };
        static readonly string[] Sections = { "Body", "Face", "Outfit" };
        static readonly string[] Detail = { "Scene", "Portrait" };
        static readonly string[] Framing = { "Full body", "Close-up" };
        static readonly Color Ink = Hex(0x192124), Paper = Hex(0xf4f5f1), Muted = Hex(0xb8c4c5),
            Slate = Hex(0x283236), Field = Hex(0x344246), Line = Hex(0x516165),
            Accent = Hex(0xbfe59d), Dark = Hex(0x121b1b), Warning = Hex(0xffcc8c);

        // The serialized values participate in Unity Undo. Dragging updates a
        // temporary copy. Only releasing the handle writes one undo record.
        [SerializeField] string presetJson;
        [SerializeField] float armLift, rotation = -12;
        [NonSerialized] CharacterPreset draft;
        [NonSerialized] CharacterPreview preview;
        [NonSerialized] float lift, yaw;
        [NonSerialized] bool pending;
        [NonSerialized] string previewJson;
        [NonSerialized] string message, previewError;
        [NonSerialized] bool warning;
        [NonSerialized] double expiration;
        [NonSerialized] Vector2 scroll;
        [NonSerialized] int section, view;
        [NonSerialized] int seed = 439;
        readonly Dictionary<(int, bool, TextAnchor), GUIStyle> labels = new();
        readonly string[] initial = new string[Examples.Length];

        [MenuItem("Window/Humagen")]
        static void Open()
        {
            bool existing = HasOpenInstances<HumagenWindow>();
            var window = GetWindow<HumagenWindow>();
            if (existing) return;
            var desktop = EditorGUIUtility.GetMainWindowPosition();
            var size = Vector2.Min(new Vector2(1120, 776), desktop.size * .9f);
            window.position = new Rect(desktop.center - .5f * size, size);
        }

        void OnEnable()
        {
            titleContent = new GUIContent("Humagen");
            minSize = new Vector2(720, 525);
            wantsMouseMove = true;
            for (int i = 0; i < initial.Length; ++i) initial[i] = CharacterPreset.Example(i).ToJson();
            if (string.IsNullOrEmpty(presetJson)) presetJson = initial[0];
            Restore();
            Undo.undoRedoPerformed += Restore;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update += AdvancePreview;
        }

        void OnDisable()
        {
            Undo.undoRedoPerformed -= Restore;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.update -= AdvancePreview;
            Release();
        }

        void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode) Release();
            if (state == PlayModeStateChange.EnteredEditMode) Restore();
        }

        void Release()
        {
            preview?.Dispose();
            preview = null;
        }

        void AdvancePreview()
        {
            if (preview == null || !preview.IsFitting || EditorApplication.isPlayingOrWillChangePlaymode) return;
            try
            {
                if (preview.Advance(presetJson, armLift)) Repaint();
            }
            catch (Exception problem)
            {
                previewError = problem.Message;
                Debug.LogException(problem);
                Repaint();
            }
        }

        void Restore()
        {
            draft = CharacterPreset.FromJson(presetJson);
            lift = armLift;
            yaw = rotation;
            previewJson = null;
            pending = false;
            previewError = message = null;
            Repaint();
        }

        void Commit(string action)
        {
            var json = draft.ToJson();
            previewJson = null;
            pending = false;
            if (presetJson == json && armLift == lift && rotation == yaw) return;
            Undo.RecordObject(this, action);
            presetJson = json;
            armLift = lift;
            rotation = yaw;
            Restore();
        }

        void Notice(string text, bool error = false)
        {
            warning = error;
            message = text;
            expiration = EditorApplication.timeSinceStartup + (error ? 8 : 3);
            Repaint();
        }

        void OnInspectorUpdate()
        {
            if (message == null || EditorApplication.timeSinceStartup < expiration) return;
            message = null;
            Repaint();
        }

        void Save(string path)
        {
            if (!string.Equals(Path.GetExtension(path), ".json", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Choose a .json file.");
            File.WriteAllText(path, presetJson);
            string file = Path.GetFullPath(path).Replace('\\', '/');
            if (file.StartsWith(Application.dataPath + "/", StringComparison.Ordinal))
                AssetDatabase.ImportAsset("Assets" + file.Substring(Application.dataPath.Length));
            Notice("Preset saved.");
        }

        void Load(string path)
        {
            if (new FileInfo(path).Length > 1024 * 1024)
                throw new ArgumentException("Choose a preset smaller than 1 MB.");
            draft = CharacterPreset.FromJson(File.ReadAllText(path));
            Commit("Load character preset");
            Notice("Preset loaded.");
        }

        void ChooseFile(bool save)
        {
            string path = save ? EditorUtility.SaveFilePanel("Save character preset", "", "Character.json", "json")
                               : EditorUtility.OpenFilePanel("Load character preset", "", "json");
            if (string.IsNullOrEmpty(path)) return;
            try
            {
                if (save) Save(path);
                else Load(path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException ||
                                      e is ArgumentException || e is FormatException || e is KeyNotFoundException ||
                                      e is NotSupportedException)
            {
                Restore();
                Notice(save ? "Could not save. Check file permissions." : "Cannot read this preset. Check the JSON and outfit.", true);
            }
        }

        static Color Hex(int n) => new Color32((byte)(n >> 16), (byte)(n >> 8), (byte)n, 255);
        static void Fill(Rect r, Color color) =>
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, 0);

        void Text(Rect rect, string text, Color color, int size = 14, bool bold = false,
                  TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            if (!labels.TryGetValue((size, bold, anchor), out var style))
            {
                labels[(size, bold, anchor)] = style = new GUIStyle(GUI.skin.label) {
                    fontSize = size, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                    alignment = anchor, padding = new RectOffset(), clipping = TextClipping.Clip, wordWrap = false
                };
            }
            style.normal.textColor = color;
            GUI.Label(rect, text, style);
        }

        bool Button(Rect rect, string title, bool selected = false, bool light = false)
        {
            bool hover = rect.Contains(Event.current.mousePosition);
            Color bg = light ? selected ? Ink : hover ? Color.white : Paper
                             : selected ? Accent : hover ? Line : Field;
            Color fg = light ? selected ? Paper : Ink : selected ? Dark : Paper;
            Fill(rect, bg);
            Text(rect, title, fg, 14, selected, TextAnchor.MiddleCenter);
            EditorGUIUtility.AddCursorRect(rect, MouseCursor.Link);
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        int Segments(Rect row, string[] choices, int current, bool light = false)
        {
            float step = (row.width + 3) / choices.Length;
            for (int i = 0; i < choices.Length; i++)
                if (Button(new Rect(row.x + i * step, row.y, step - 3, row.height), choices[i], current == i, light))
                    current = i;
            return current;
        }

        float Slider(Rect row, string title, float value, float lo = 0, float hi = 1, string unit = "")
        {
            var track = new Rect(row.x, row.y + 22, row.width, 22);
            int id = GUIUtility.GetControlID(FocusType.Keyboard, track);
            var e = Event.current;
            var type = e.GetTypeForControl(id);
            bool hover = GUI.enabled && track.Contains(e.mousePosition);
            EditorGUIUtility.AddCursorRect(track, MouseCursor.SlideArrow);
            if (type == EventType.MouseDown && e.button == 0 && hover)
                GUIUtility.hotControl = GUIUtility.keyboardControl = id;
            float next = value;
            if (GUIUtility.hotControl == id && (type == EventType.MouseDown ||
                type == EventType.MouseDrag || type == EventType.MouseUp))
            {
                next = Mathf.Lerp(lo, hi, (e.mousePosition.x - track.x - 6) / (track.width - 12));
                if (type == EventType.MouseUp) GUIUtility.hotControl = 0;
                e.Use();
            }
            bool focus = GUIUtility.keyboardControl == id;
            if (focus && type == EventType.KeyDown && (e.keyCode == KeyCode.LeftArrow || e.keyCode == KeyCode.RightArrow))
            {
                float step = (hi - lo) * (e.shift ? .1f : .01f);
                next = Mathf.Clamp(value + (e.keyCode == KeyCode.LeftArrow ? -step : step), lo, hi);
                e.Use();
            }
            if (next != value) pending = true;
            string number = unit switch
            {
                "cm" => $"{next * 100:0.0} cm",
                "%" => $"{next * 100:0}%",
                "°" => $"{next:0}°",
                _ => next.ToString("0.00")
            };
            Text(new Rect(row.x, row.y, row.width - 90, 22), title, Paper);
            Text(new Rect(row.xMax - 90, row.y, 90, 22), number, Accent, 14, true, TextAnchor.MiddleRight);
            float x = 6 + Mathf.InverseLerp(lo, hi, next) * (track.width - 12);
            Fill(new Rect(track.x, track.y + 9, track.width, 3), Line);
            Fill(new Rect(track.x, track.y + 9, x, 3), Accent);
            Fill(new Rect(track.x + x - 6, track.y + 4, 12, 13), focus || hover ? Color.white : Accent);
            return next;
        }

        void Body(Rect row)
        {
            ref var b = ref draft.build;
            var h = Slider(row, "Height", b.Height, 1.5f, 1.95f, "cm");
            row.y += 50;
            var bmi = Slider(row, "Body mass index", b.BMI, 17, 36);
            if (b.Height != h || b.BMI != bmi) draft.Resize(h, bmi);
            row.y += 50;
            b.Muscle = Slider(row, "Muscle", b.Muscle);
            row.y += 50;
            b.Frame = Slider(row, "Frame", b.Frame);
            row.y += 50;
            b.Sex = Slider(row, "Body blend", b.Sex);
            row.y += 50;
            var width = Slider(row, "Shoulder width", b.Delta[Measure.Shoulders], -.2f, .2f);
            if (width != b.Delta[Measure.Shoulders]) b.Delta[Measure.Shoulders] = width;
        }

        readonly FacePanel facePanel = new();

        void Face(Rect row)
        {
            var view = new Rect(row.x, row.y - 18, row.width + 22, 294);
            if (facePanel.Draw(view, 50, ref draft.build.Face,
                (r, text, on) => Button(r, text, on),
                (r, label, value, min) => Slider(r, label, value, min)))
            {
                pending = true;
                // Keep the serialized preset unchanged until the drag ends.
                if (GUIUtility.hotControl != 0)
                {
                    previewJson = draft.ToJson();
                    Repaint();
                }
            }

            ref var f = ref draft.build.Face;
            row.y += 274;
            row.height = 30;
            Text(new Rect(row.x, row.y, 52, row.height), "Hair", Paper);
            const int count = (int)HairStyle.TwinBraids + 1;
            int hair = (int)f.hair;
            if (Button(new Rect(row.x + 56, row.y, 34, row.height), "<")) hair = (hair + count - 1) % count;
            if (Button(new Rect(row.xMax - 34, row.y, 34, row.height), ">")) hair = (hair + 1) % count;
            Text(new Rect(row.x + 94, row.y, row.width - 132, row.height), ((HairStyle)hair).ToString(),
                Accent, 14, true, TextAnchor.MiddleCenter);
            if (hair != (int)f.hair)
            {
                f.hair = (HairStyle)hair;
                pending = true;
            }
        }

        int CurrentOutfit()
        {
            var items = draft.outfit;
            for (int i = 0; i < CharacterPreset.Looks.Length; i++)
            {
                var set = CharacterPreset.Outfit(i);
                if (set.Length == items.Length && Array.TrueForAll(set, id => Array.IndexOf(items, id) >= 0))
                    return i;
            }
            return -1;
        }

        void Outfit(Rect row, int current)
        {
            float step = (row.width + 6) * .5f;
            for (int i = 0; i < CharacterPreset.Looks.Length; i++)
            {
                var r = new Rect(row.x + i % 2 * step, row.y + i / 2 * 43, step - 6, 36);
                if (!Button(r, CharacterPreset.Looks[i], current == i)) continue;
                draft.outfit = CharacterPreset.Outfit(i);
                Commit("Change character outfit");
            }
            row.y += 182;
            row.height = 22;
            Text(row, "GARMENTS", Muted, 12, true);
            row.y += 24;
            if (draft.outfit.Length == 0) Text(row, "Underwear only", Paper);
            for (int i = 0; i < draft.outfit.Length; i++)
            {
                Text(row, draft.outfit[i], Paper);
                row.y += 22;
            }
        }

        void Panel(Rect area)
        {
            float extra = section == 2 ? Mathf.Max(0, draft.outfit.Length - 4) * 22 : 0;
            float height = ControlsHeight + extra;
            bool scrollable = height > area.height;
            float width = area.width - (scrollable ? 18 : 0);
            var content = new Rect(0, 0, width, height);
            Fill(area, Ink);
            if (scrollable) scroll = GUI.BeginScrollView(area, scroll, content);
            try
            {
                float x = (scrollable ? 0 : area.x) + 24;
                float top = scrollable ? 0 : area.y;
                float w = width - 48;
                int outfit = CurrentOutfit();
                void Summary(int column, string caption, string value)
                {
                    float left = x + w * column / 3;
                    Text(new Rect(left, top + 16, w / 3, 20), caption, Muted, 12, true);
                    Text(new Rect(left, top + 35, w / 3, 26), value, Paper, 17, true);
                }
                Summary(0, "HEIGHT", $"{draft.build.Height * 100:0} cm");
                Summary(1, "MASS", $"{draft.build.Mass:0.#} kg");
                Summary(2, "OUTFIT", outfit < 0 ? "Custom" : CharacterPreset.Looks[outfit]);
                section = Segments(new Rect(x, top + 79, w, 36), Sections, section);
                var row = new Rect(x, top + 133, w, 44);
                if (section == 0) Body(row);
                else if (section == 1) Face(row);
                else Outfit(row, outfit);

                float y = top + 442 + extra;
                Fill(new Rect(x, y, w, 1), Line);
                Text(new Rect(x, y + 14, w, 22), "POSE", Muted, 12, true);
                Text(new Rect(x, y + 14, w, 22), "Preview only", Muted, 12, false, TextAnchor.MiddleRight);
                lift = Slider(new Rect(x, y + 39, w, 44), "Arm lift", lift, 0, 1, "%");
                yaw = Slider(new Rect(x, y + 89, w, 44), "Rotation", yaw, -180, 180, "°");
                Text(new Rect(x, y + 149, w, 22), "DETAIL PROFILE", Muted, 12, true);
                var detail = (DetailProfile)Segments(new Rect(x, y + 176, w, 36), Detail, (int)draft.detail);
                if (detail != draft.detail)
                {
                    draft.detail = detail;
                    Commit("Change character detail");
                }
            }
            finally { if (scrollable) GUI.EndScrollView(); }
        }

        void DrawHeader(float width)
        {
            Fill(new Rect(0, 0, width, Header), Dark);
            for (int i = 0; i < 3; i++)
            {
                float h = 12 + i * 7;
                Fill(new Rect(23 + 8 * i, (Header - h) * .5f, 5, h), Accent);
            }
            bool export = width >= 400;
            if (width >= (export ? 600 : 470)) Text(new Rect(57, 0, 165, Header), "Humagen", Paper, 22, true);
            if (width >= (export ? 700 : 550)) Text(new Rect(224, 0, 95, Header), "EDIT MODE", Accent, 12, true);
            if (export && Button(new Rect(width - 372, 13, 112, 36), "Export")) ExportMenu();
            if (Button(new Rect(width - 254, 13, 112, 36), "Load JSON")) ChooseFile(false);
            if (Button(new Rect(width - 136, 13, 112, 36), "Save JSON", true)) ChooseFile(true);
        }

        void ExportMenu()
        {
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("Prefab…"), false, () => Export(false));
            menu.AddItem(new GUIContent("Prefab (readable meshes)…"), false, () => Export(false, true));
            if (CharacterExport.FbxAvailable) menu.AddItem(new GUIContent("FBX…"), false, () => Export(true));
            else menu.AddDisabledItem(new GUIContent("FBX… (install com.unity.formats.fbx)"));
            menu.ShowAsContext();
        }

        void Export(bool fbx)
        {
            Export(fbx, false);
        }

        void Export(bool fbx, bool keepMeshesReadable)
        {
            string path = EditorUtility.SaveFilePanelInProject(fbx ? "Export character FBX" : "Export character prefab",
                "Character", fbx ? "fbx" : "prefab", "Choose a location inside Assets.");
            if (string.IsNullOrEmpty(path)) return;
            try
            {
                var preset = CharacterPreset.FromJson(presetJson);
                var asset = fbx ? CharacterExport.ExportFbx(preset, path) : CharacterExport.ExportPrefab(preset, path, 0, keepMeshesReadable);
                EditorGUIUtility.PingObject(asset);
                Notice(fbx ? "FBX exported as Humanoid." : "Prefab exported.");
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException ||
                                      e is ArgumentException || e is InvalidOperationException)
            {
                Debug.LogException(e);
                Notice("Export failed. See the Console.", true);
            }
        }

        void Presets(Rect area)
        {
            Fill(area, Slate);
            float width = Mathf.Min(area.width - 32, 472);
            float random = Mathf.Min(width * .26f, 108);
            float x = area.center.x - width * .5f;
            float y = area.y + 16;
            float step = (width - random - 8) / Examples.Length;
            for (int i = 0; i < Examples.Length; i++)
            {
                if (!Button(new Rect(x + step * i, y, step - 4, 36), Examples[i], presetJson == initial[i])) continue;
                draft = CharacterPreset.FromJson(initial[i]);
                Commit("Use character example");
            }
            if (Button(new Rect(x + width - random, y, random, 36), "Random"))
            {
                var next = CharacterPreset.Random(++seed);
                next.detail = draft.detail;
                draft = next;
                Commit("Randomize character");
            }
        }

        void Stage(Rect rect)
        {
            var e = Event.current;
            var viewport = rect;
            bool compact = rect.width < 530;
            if (compact)
            {
                Fill(new Rect(rect.x, rect.y, rect.width, 48), Slate);
                viewport.yMin += 48;
            }
            if (e.type == EventType.Repaint && previewError == null)
            {
                try
                {
                    preview ??= new CharacterPreview();
                    var texture = preview.Render(viewport, previewJson ?? presetJson, armLift, yaw, view == 1);
                    EditorGUI.DrawPreviewTexture(viewport, texture, null, ScaleMode.StretchToFill);
                }
                catch (Exception problem)
                {
                    Release();
                    previewError = problem.Message;
                    Debug.LogException(problem);
                }
            }
            if (previewError != null)
            {
                if (e.type == EventType.Repaint && preview != null && preview.LastFrame)
                    EditorGUI.DrawPreviewTexture(viewport, preview.LastFrame, null, ScaleMode.StretchToFill);
                EditorGUI.HelpBox(new Rect(rect.x + 16, rect.y + 72, rect.width - 32, 108),
                    "Preview unavailable. " + previewError, MessageType.Error);
                if (Button(new Rect(rect.center.x - 55, rect.y + 190, 110, 32), "Retry"))
                    previewError = null;
                return;
            }
            float toggleWidth = Mathf.Min(190, rect.width - 32);
            view = Segments(new Rect(rect.x + 16, rect.y + (compact ? 8 : 16), toggleWidth, 32), Framing, view, true);
            int id = GUIUtility.GetControlID(FocusType.Passive, rect);
            var type = e.GetTypeForControl(id);
            if (type == EventType.MouseDown && rect.Contains(e.mousePosition) && e.button == 0)
            {
                GUIUtility.hotControl = id;
                e.Use();
            }
            if (GUIUtility.hotControl != id) return;
            if (type == EventType.MouseDrag)
            {
                yaw = Mathf.Repeat(yaw - e.delta.x * .65f + 180, 360) - 180;
                pending = true;
                e.Use();
            }
            else if (type == EventType.MouseUp)
            {
                GUIUtility.hotControl = 0;
                e.Use();
            }
        }

        void OnGUI()
        {
            float w = position.width, h = position.height;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUI.HelpBox(new Rect(12, 12, w - 24, 60), "Return to Edit Mode to edit a preset.", MessageType.Info);
                return;
            }
            // A docked window can be narrower than its minimum floating size.
            // Keep the controls reachable even in a single narrow inspector tab.
            bool stacked = w < 660;
            float width = stacked ? w : Mathf.Clamp(w * .34f, 336, 396);
            float previewHeight = stacked ? Mathf.Clamp(h * .32f, 120, 300) : h - Header - Footer;
            var stage = new Rect(0, Header, stacked ? w : w - width, previewHeight);
            var strip = new Rect(0, stage.yMax, stage.width, Footer);
            var controls = new Rect(w - width, stacked ? strip.yMax : Header, width, h - (stacked ? strip.yMax : Header));
            if (w < 312 || controls.height < 90)
            {
                EditorGUI.HelpBox(new Rect(8, 8, w - 16, 72), "Enlarge the window to edit a character.", MessageType.Info);
                return;
            }

            DrawHeader(w);
            Stage(stage);
            Presets(strip);
            Panel(controls);
            if (pending && GUIUtility.hotControl == 0) Commit("Edit character");
            bool fitting = preview != null && preview.IsFitting;
            if (message != null || fitting)
            {
                var box = new Rect(12, stage.yMax - 46, stage.width - 24, 34);
                Fill(box, Slate);
                Text(box, message ?? "Fitting character…", message != null && warning ? Warning : Accent,
                    13, true, TextAnchor.MiddleCenter);
            }
            if (Event.current.type == EventType.MouseMove || Event.current.type == EventType.Used)
                Repaint();
        }
    }
}
