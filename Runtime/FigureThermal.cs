using System.Collections.Generic;
using UnityEngine;

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        internal sealed partial class Tailor
        {
            // Short-sleeved, ankle-length one-piece. Share the registered
            // stretch pattern and its pose correctors with the diving suit.
            [Garments]
            static IEnumerable<GarmentDef> Thermals()
            {
                yield return new GarmentDef("thermal-base",Slot.Suit,1,PapaNov.Humagen.Fit.Tight,.00155f,.00255f,
                    t=>t.Wetsuit(),new Coverage(Region.Trunk),
                    new Coverage(Region.ArmL,BodyField.T(Region.ArmL,1.24f)),
                    new Coverage(Region.ArmR,BodyField.T(Region.ArmR,1.24f)),
                    new Coverage(Region.LegL,BodyField.T(Region.LegL,.153f)),
                    new Coverage(Region.LegR,BodyField.T(Region.LegR,.153f)),
                    new Coverage(Region.Neck,0,BodyField.T(Region.Neck,1.495f)));
            }

            float ThermalMargin(Vector4 q)
            {
                if(Worn(Slot.Suit)?.id!="thermal-base")return DiveMargin(q);
                // Keep the hem plane normal to the upper arm in bind.
                float neck=1.501f-q.y-.006f*Smooth(-.016f,.059f,q.z);
                return Mathf.Min(.229f-q.w,Mathf.Min(neck,q.y-.153f));
            }
        }
    }
}
