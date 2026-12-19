using UnityEngine;

namespace PapaNov.Humagen
{
    internal sealed partial class BodySurface
    {
        // Tension bridges small features under the knit. Relax the shared
        // surface before fitting outer garments and computing pose shapes.
        // The two charts meet above the thighs, far from the neck and cuffs.
        void FitBaseLayer()
        {
            var left = NippleTip(-1);
            var right = NippleTip(1);
            var tension = new float[nodes.Count];
            for (int i = 0; i < nodes.Count; i++)
            {
                var v = nodes[i];
                if (v.part != Region.Trunk && v.part != Region.LegL && v.part != Region.LegR)
                    continue;

                var centre = v.p.x < 0 ? left : right;
                float chest = Smooth(.045f, .016f, Vector3.Distance(v.p, centre));
                float gusset = Smooth(.065f, .018f, Mathf.Abs(v.pattern.x))
                    * Smooth(.73f, .81f, v.pattern.y) * Smooth(1.00f, .93f, v.pattern.y);
                tension[i] = .56f * chest + .16f * gusset;
            }

            var sum = new Vector4[nodes.Count];
            void Gather(int i, int j, int k)
            {
                if (tension[i] == 0) return;
                var p = nodes[j].p + nodes[k].p;
                sum[i] += new Vector4(p.x, p.y, p.z, 2);
            }
            for (int pass = 0; pass < 6; pass++)
            {
                foreach (var f in skin)
                {
                    Gather(f.a, f.b, f.c);
                    Gather(f.b, f.c, f.a);
                    Gather(f.c, f.a, f.b);
                }
                for (int i = 0; i < nodes.Count; i++)
                {
                    if (sum[i].w == 0) continue;
                    var v = nodes[i];
                    v.p = Vector3.Lerp(v.p, (Vector3)sum[i] / sum[i].w, tension[i]);
                    nodes[i] = v;
                    sum[i] = Vector4.zero;
                }
            }
        }
    }

    public sealed partial class Figure
    {
        internal sealed partial class Tailor
        {
            // The fabric is the body surface itself. There is no removable
            // renderer, garment ID, or underlying skin triangle in this area.
            // Opaque vertex alpha survives mesh copies and skinning. The
            // Figure shader decodes it as knit on the body chart only.
            static readonly Color32 KnitTop = new Color32(36, 82, 105, 255);
            static readonly Color32 KnitBelt = new Color32(24, 107, 117, 255);
            static readonly Color32 KnitShorts = new Color32(21, 40, 65, 255);

            Color32 BaseDye(BodySurface.Node v)
            {
                float y = v.pattern.y;
                switch (v.part)
                {
                    case Region.Trunk:
                        if (y <= 1.045f) return KnitShorts;
                        if (y <= 1.075f) return KnitBelt;
                        if (y <= 1.465f) return KnitTop;
                        break;
                    case Region.ArmL:
                    case Region.ArmR:
                        // Continue the top over the armhole. The shoulder
                        // chart can extend into the chest on narrow builds.
                        if (y >= 1.30f) return KnitTop;
                        break;
                    case Region.LegL:
                    case Region.LegR:
                        if (y >= .65f) return KnitShorts;
                        break;
                    case Region.FootL:
                    case Region.FootR:
                        return Navy;
                }
                return Skin;
            }
        }
    }
}
