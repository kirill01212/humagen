using UnityEngine;

namespace PapaNov.Humagen
{
    // Keep both panels in sync and clip the scrolling rows above Pose / Detail.
    // The host draws the same text, buttons and sliders it uses in other tabs.
    internal sealed class FacePanel
    {
        internal delegate bool Button(Rect r, string text, bool selected);
        internal delegate float Slider(Rect r, string label, float value, float min);

        readonly bool[] open = new bool[FaceSpec.Groups.Length];
        bool quick = true;
        Vector2 scroll;

        static int Count(ref FaceSpec face, FaceSpec.Control[] controls)
        {
            int count = 0;
            foreach (var axis in controls)
                if (axis.read(ref face) != 0) ++count;
            return count;
        }

        static void Zero(ref FaceSpec face, FaceSpec.Control[] controls)
        {
            foreach (var axis in controls) axis.read(ref face) = 0;
        }

        internal bool Draw(Rect view, float step, ref FaceSpec face, Button button, Slider slider)
        {
            float headerHeight = step == 50 ? 29 : 32;
            float first = step == 50 ? 26 : 28;
            // Reserve the fixed hair selector below the scroll view.
            float quickStep = step == 50 ? 45 : 50;
            float height = first + (quick ? 6 * quickStep : 0);
            for (int i = 0; i < open.Length; ++i)
                height += headerHeight + (open[i] ? FaceSpec.Groups[i].controls.Length * step : 0);

            bool changed = false;
            float width = view.width - 22;
            var content = new Rect(0, 0, width, height);
            // Consume the wheel in this viewport before the editor's outer
            // panel can handle it. Use the same speed in logical UI units.
            var e = Event.current;
            if (e.type == EventType.ScrollWheel && view.Contains(e.mousePosition))
            {
                if (GUIUtility.hotControl == 0) scroll.y += e.delta.y * 20;
                e.Use();
            }
            scroll.y = Mathf.Clamp(scroll.y, 0, Mathf.Max(0, height - view.height));
            bool enabled = GUI.enabled;
            // The product sliders use direct hit tests. Prevent off-screen rows
            // from capturing a press in the next section, but keep an active drag.
            if (Event.current.type == EventType.MouseDown && !view.Contains(Event.current.mousePosition))
                GUI.enabled = false;
            scroll = GUI.BeginScrollView(view, scroll, content);
            try
            {
                int total = 0, active = 0;
                foreach (var group in FaceSpec.Groups)
                {
                    total += group.controls.Length;
                    active += Count(ref face, group.controls);
                }
                if (button(new Rect(0, 3, width - 120, first - 4),
                    quick ? "−  Quick controls" : "+  Quick controls", false))
                    quick = !quick;
                if (button(new Rect(width - 116, 3, 116, first - 4), $"Zero all  {active}/{total}", false)
                    && active > 0)
                {
                    foreach (var group in FaceSpec.Groups) Zero(ref face, group.controls);
                    changed = true;
                }
                void Edit(Rect r, string label, ref float value, float min)
                {
                    float next = slider(r, label, value, min);
                    changed |= value != next;
                    value = next;
                }
                var row = new Rect(0, first, width, step - 6);
                if (quick)
                {
                    Edit(row, "Age", ref face.age, 0);
                    row.y += quickStep;
                    Edit(row, "Jaw width", ref face.jaw, -1);
                    row.y += quickStep;
                    Edit(row, "Cheekbones", ref face.cheekbones, -1);
                    row.y += quickStep;
                    Edit(row, "Nose width", ref face.noseWidth, -1);
                    row.y += quickStep;
                    Edit(row, "Eye spacing", ref face.eyeSpacing, -1);
                    row.y += quickStep;
                    Edit(row, "Lip volume", ref face.lips, -1);
                    row.y += quickStep;
                }
                for (int i = 0; i < open.Length; ++i)
                {
                    var group = FaceSpec.Groups[i];
                    var header = new Rect(0, row.y + 1, width - 80, headerHeight - 4);
                    int count = Count(ref face, group.controls);
                    string title = $"{group.title}  {count}/{group.controls.Length}";
                    if (button(header, (open[i] ? "−  " : "+  ") + title, open[i]))
                        open[i] = !open[i];
                    if (button(new Rect(width - 76, header.y, 76, header.height), "Zero all", false) && count > 0)
                    {
                        Zero(ref face, group.controls);
                        changed = true;
                    }
                    row.y += headerHeight;
                    if (!open[i]) continue;
                    foreach (var axis in group.controls)
                    {
                        ref float value = ref axis.read(ref face);
                        Edit(row, axis.label, ref value, -1);
                        if (button(new Rect(width - 92, row.y + 1, 30, 20), "0", false) && value != 0)
                        {
                            changed = true;
                            value = 0;
                        }
                        row.y += step;
                    }
                }
            }
            finally
            {
                GUI.EndScrollView();
                GUI.enabled = enabled;
            }
            return changed;
        }
    }
}
