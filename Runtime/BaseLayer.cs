using System.Collections.Generic;
using UnityEngine;

namespace PapaNov.Humagen
{
    internal sealed partial class BodySurface
    {
        // Offset from the relaxed chest back to the body's own relief.
        // Only nonzero around the nipples. The skin adds it back when no
        // garment covers the chest. Garments are fitted to the relaxed surface.
        internal Vector3[] chestRelief;

        // Tension bridges small features under clothing. Relax the shared
        // surface before fitting outer garments and computing pose shapes.
        // The two charts meet above the thighs, far from the neck and cuffs.
        void FitBaseLayer()
        {
            var left = NippleTip(-1);
            var right = NippleTip(1);
            var tension = new float[nodes.Count];
            var chestShare = new bool[nodes.Count];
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
                chestShare[i] = chest > 0;
            }
            chestRelief = new Vector3[nodes.Count];
            for (int i = 0; i < nodes.Count; i++)
                if (chestShare[i]) chestRelief[i] = nodes[i].p;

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
            for (int i = 0; i < nodes.Count; i++)
                if (chestShare[i]) chestRelief[i] -= nodes[i].p;
        }
    }

    public sealed partial class Figure
    {
        internal sealed partial class Tailor
        {
            // Plain briefs drawn on the body surface, like a print on the skin
            // chart. They follow the body exactly and cannot pass through it,
            // and they are part of the body mesh in every LOD and export.
            // Worn automatically when nothing else covers the crotch.
            [Garments]
            static IEnumerable<GarmentDef> Underwear()
            {
                yield return new GarmentDef(Wardrobe.Outfit.Briefs,Slot.Underwear,1,PapaNov.Humagen.Fit.Tight,0,0,_=>{},
                    new Coverage(Region.Trunk,0,BodyField.T(Region.Trunk,BriefsWaist)),
                    new Coverage(Region.LegL,BodyField.T(Region.LegL,BriefsHem)),
                    new Coverage(Region.LegR,BodyField.T(Region.LegR,BriefsHem))){pattern=true,painted=true};
            }

            const float BriefsWaist=.985f, BriefsBand=.966f, BriefsHem=.80f;
            static readonly Color32 Briefs = new Color32(52, 53, 57, 255);
            static readonly Color32 BriefsTrim = new Color32(34, 35, 38, 255);

            // Level leg hem in rest-pose body coordinates (after Pelvis/SeatFold),
            // sitting just below the gluteal fold at one horizontal height around
            // each thigh, with solid coverage through the crotch.
            // The same rule draws the outline per pixel in the Figure shader (_Briefs).
            bool InBriefs(BodySurface.Node v, out float by)
            {
                by = rig.PatternY(v.p.y);
                return by >= BriefsHem && by <= BriefsWaist;
            }

            // The 1.0 knit colours remain only under a covered chest or crotch,
            // where clothing hides them, so every dressed look renders as in 1.0.
            // Exposed body is skin and briefs. Socks stay under shoes and suits.
            static readonly Color32 KnitTop = new Color32(36, 82, 105, 255);
            static readonly Color32 KnitBelt = new Color32(24, 107, 117, 255);
            static readonly Color32 KnitShorts = new Color32(21, 40, 65, 255);

            // Any garment over the chest keeps the relaxed surface it was fitted to.
            bool BareChest => !outfit.Clothed(Region.Trunk, BodyField.T(Region.Trunk, 1.30f));

            Color32 BaseDye(BodySurface.Node v)
            {
                float y = v.pattern.y;
                // An open jacket shows skin, not the knit.
                bool top = outfit.Clothed(Region.Trunk, BodyField.T(Region.Trunk, 1.30f), true);
                bool briefs = outfit.Has(Slot.Underwear);
                switch (v.part)
                {
                    case Region.Trunk:
                        if (y <= BriefsWaist && !briefs) return KnitShorts;
                        if (briefs && InBriefs(v, out float by)) return by >= BriefsBand ? BriefsTrim : Briefs;
                        if (y <= BriefsWaist) return Skin;
                        if (y <= 1.045f) return briefs ? Skin : KnitShorts;
                        if (!top) break;
                        if (y <= 1.075f) return KnitBelt;
                        if (y <= 1.465f) return KnitTop;
                        break;
                    case Region.ArmL:
                    case Region.ArmR:
                        // Continue the top over the armhole. The shoulder
                        // chart can extend into the chest on narrow builds.
                        if (top && y >= 1.30f) return KnitTop;
                        break;
                    case Region.LegL:
                    case Region.LegR:
                        if (briefs) return InBriefs(v, out _) ? Briefs : Skin;
                        if (y >= .65f) return KnitShorts;
                        break;
                    case Region.FootL:
                    case Region.FootR:
                        if (outfit.Has(Slot.Shoes) || outfit.Has(Slot.Suit)) return Navy;
                        break;
                }
                return Skin;
            }
        }
    }
}
