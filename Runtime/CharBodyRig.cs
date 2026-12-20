using UnityEngine;

namespace PapaNov.Humagen
{
    public enum Region { Trunk, Neck, Head, ArmL, ArmR, LegL, LegR, FootL, FootR }

    // Pattern coordinates are the author's neutral pose. Map both the bones
    // and every cut of cloth through the same piecewise change of coordinates.
    // Rotating a joint never introduces a non-uniform Transform scale.
    public sealed class BodyRig
    {
        public readonly Dims Dims;
        public readonly Vector3[] Bind;
        internal readonly Matrix4x4[] Inverse;
        public readonly float FootScale,LegScale,ArmScale,HipScale,ArmGirth,LegGirth;
        internal readonly float ChestY,HeadY,ShoulderY,AnkleY,HipY,LegReach;
        readonly float trunk,ribGrowth,shoulder,neck,waist,chest,armX,headReach;
        internal readonly float NeckSlenderness;
        internal Vector4 BriefsFrame => new Vector4(HipY, 1f / LegScale, 1f / trunk, 1f / HipScale);
        internal static readonly Vector3[] Pattern={
            new Vector3(0,.96f,0),new Vector3(0,1.08f,-.01f),new Vector3(0,1.27f,-.01f),new Vector3(0,1.50f,0),new Vector3(0,1.58f,.01f),
            new Vector3(-.195f,1.44f,-.01f),new Vector3(-.205f,1.14f,-.02f),new Vector3(-.21f,.88f,0),
            new Vector3(.195f,1.44f,-.01f),new Vector3(.205f,1.14f,-.02f),new Vector3(.21f,.88f,0),
            new Vector3(-.092f,.92f,0),new Vector3(-.095f,.50f,.01f),new Vector3(-.095f,.085f,-.01f),
            new Vector3(.092f,.92f,0),new Vector3(.095f,.50f,.01f),new Vector3(.095f,.085f,-.01f),
            new Vector3(-.21f,.797f,0),new Vector3(-.21f,.757f,0),new Vector3(.21f,.797f,0),new Vector3(.21f,.757f,0),
            new Vector3(-.2003f,.8594f,.0193f),new Vector3(-.1863f,.8369f,.0373f),new Vector3(-.1691f,.8099f,.0554f),
            new Vector3(-.2006f,.7886f,.0289f),new Vector3(-.2028f,.7668f,.0308f),new Vector3(-.2022f,.7484f,.0327f),
            new Vector3(-.2020f,.7916f,.0064f),new Vector3(-.2057f,.7609f,.0042f),new Vector3(-.2054f,.7390f,.0024f),
            new Vector3(-.2030f,.7967f,-.0110f),new Vector3(-.2048f,.7709f,-.0153f),new Vector3(-.2049f,.7508f,-.0209f),
            new Vector3(-.2007f,.8056f,-.0269f),new Vector3(-.1969f,.7870f,-.0301f),new Vector3(-.1941f,.7766f,-.0353f),
            new Vector3(.2003f,.8594f,.0193f),new Vector3(.1863f,.8369f,.0373f),new Vector3(.1691f,.8099f,.0554f),
            new Vector3(.2006f,.7886f,.0289f),new Vector3(.2028f,.7668f,.0308f),new Vector3(.2022f,.7484f,.0327f),
            new Vector3(.2020f,.7916f,.0064f),new Vector3(.2057f,.7609f,.0042f),new Vector3(.2054f,.7390f,.0024f),
            new Vector3(.2030f,.7967f,-.0110f),new Vector3(.2048f,.7709f,-.0153f),new Vector3(.2049f,.7508f,-.0209f),
            new Vector3(.2007f,.8056f,-.0269f),new Vector3(.1969f,.7870f,-.0301f),new Vector3(.1941f,.7766f,-.0353f)};

        internal static int ArmSide(int i)=>(i>=5&&i<=7||i==17||i==18||i>=21&&i<=35)?-1:(i>=8&&i<=10||i==19||i==20||i>=36&&i<=50)?1:0;
        internal Vector3 Spread(Region part,Vector3 p)
        {
            int s=part==Region.ArmL?-1:1;
            var shoulder=Bind[s<0?5:8];
            return shoulder+Quaternion.Euler(0,0,90*s)*(p-shoulder);
        }

        // The original pattern measures the distance in units of 80 mm.
        // Grade around a shorter reference span on the female base, retaining
        // some of the individual length variation. Height stays fixed: the
        // upper torso and shoulder girdle take up the difference.
        static float CervicalSpan(Dims d,float slenderness)
        {
            // With less tissue over the clavicle the same skeleton exposes
            // more of the neck. Limit the long, narrow end of the range.
            float male=Mathf.Min(d.NeckLength,1.10f*Mathf.Sqrt(d.Height/1.78f));
            float female=.81f*Mathf.Sqrt(d.Height/1.64f)+.24f*(d.NeckLength-1)
                -.055f*slenderness;
            return Mathf.Lerp(male,female,d.Sex);
        }

        public BodyRig(Dims dims):this(dims,Figure.UseAssetHead){}
        internal static BodyRig Registration(Dims dims)=>new BodyRig(dims,false);

        BodyRig(Dims dims,bool fitNeck)
        {
            // Resolve the input pattern on a copy. Consumers of the live rig
            // (including the mesh exporter) see the actual joint spacing.
            NeckSlenderness=Ramp(.98f,.72f,dims.NeckWidth);
            float patternNeck=dims.NeckLength;
            if(fitNeck)dims.NeckLength=CervicalSpan(dims,NeckSlenderness);
            Dims=dims;
            float scale=dims.Height/1.78f;
            shoulder=dims.Shoulders/.41f;
            waist=dims.Waist/.84f;
            chest=dims.Chest;
            HipScale=dims.Hips/.98f;
            ArmGirth=dims.ArmGirth;
            LegGirth=dims.LegGirth;
            armX=.195f*shoulder+Mathf.Max(0,ArmGirth-1)*.051f;
            neck=dims.NeckLength;
            // The female occiput sits closer to the chart origin. Keep the
            // added forward offset proportional to the fitted span.
            headReach=fitNeck?Mathf.Lerp(.027f*Mathf.Sqrt(neck),.015f*neck,dims.Sex):0;
            ArmScale=scale*dims.ArmLength;
            FootScale=dims.Foot;
            AnkleY=.085f*FootScale;
            HipY=.92f*scale*(dims.LegFraction/.52f);
            LegScale=(HipY-AnkleY)/.835f;
            LegReach=.831f*LegScale;
            HeadY=dims.Height-.20f*dims.HeadSize;
            // Preserve the original pelvis and seat contact. Absorb the change
            // between the lumbar joint (1.08) and the cervical joint (1.50).
            trunk=(HeadY-.08f*patternNeck-HipY)/.58f;
            ribGrowth=.08f*(patternNeck-neck)/.42f;
            ShoulderY=BodyY(1.44f);
            ChestY=BodyY(1.27f);
            Bind=new Vector3[Pattern.Length];
            Inverse=new Matrix4x4[Bind.Length];
            for(int i=0;i<Bind.Length;i++)
            {
                if(i<21){
                var part=i==4?Region.Head:i<=3?Region.Trunk:(i<=7||i==17||i==18)?Region.ArmL:(i<=10||i==19||i==20)?Region.ArmR:i==13?Region.FootL:i==16?Region.FootR:i<13?Region.LegL:Region.LegR;
                Bind[i]=Map(part,Pattern[i]);
                Inverse[i]=Matrix4x4.Translate(-Bind[i]);
                int side=ArmSide(i);
                if(side!=0 && Figure.UseAssetHead){
                    var pivot=Bind[side<0?5:8];
                    Inverse[i]*=Matrix4x4.Translate(pivot)*Matrix4x4.Rotate(Quaternion.Euler(0,0,-90*side))*Matrix4x4.Translate(-pivot);
                }
                continue;
                }
                var fpart=i<36?Region.ArmL:Region.ArmR;
                Bind[i]=Map(fpart,HandRigData.ShapeJointPattern(dims,i));
                Inverse[i]=Matrix4x4.Translate(-Bind[i]);
                int fside=ArmSide(i);
                if(fside!=0 && Figure.UseAssetHead){
                    var pivot=Bind[fside<0?5:8];
                    Inverse[i]*=Matrix4x4.Translate(pivot)*Matrix4x4.Rotate(Quaternion.Euler(0,0,-90*fside))*Matrix4x4.Translate(-pivot);
                }
            }
        }

        static float Ramp(float a,float b,float x)
        {
            float t=Mathf.Clamp01((x-a)/(b-a));
            return t*t*(3-2*t);
        }
        internal float BodyY(float y) => y<.92f ? AnkleY+(y-.085f)*LegScale :
            y<1.50f ? HipY+(y-.92f)*trunk+Mathf.Max(0,y-1.08f)*ribGrowth : HeadY+(y-1.58f)*neck;

        internal float PatternY(float y)
        {
            if(y<HipY)return .085f+(y-AnkleY)/LegScale;
            if(y>=HeadY-.08f*neck)return 1.58f+(y-HeadY)/neck;
            // Invert the same two slopes, with 0.16 m of pattern below L1.
            float growth=y>HipY+.16f*trunk?ribGrowth:0;
            return .92f+(y-HipY+.16f*growth)/(trunk+growth);
        }

        public Vector3 Map(Region part,Vector3 p)
        {
            float y=p.y,s;
            switch(part)
            {
                case Region.Head:
                    // The cervical spine slopes forward from C7 to the base of
                    // the skull. Move the pivot with the entire head.
                    return new Vector3(0,HeadY,.01f+headReach)+(p-Pattern[4])*Dims.HeadSize;
                case Region.Neck:
                    p.x*=Dims.NeckWidth;p.z*=Dims.NeckWidth;p.y=BodyY(y);
                    break;
                case Region.ArmL:case Region.ArmR:
                    s=part==Region.ArmL?-1:1;
                    // Keep the hand, the finger chain and the grip in metres.
                    float girth=Mathf.Lerp(Dims.Hand,ArmGirth,Ramp(.88f,1.05f,y));
                    float axis=.21f-.015f*Ramp(.88f,1.44f,y);
                    p.x=s*(armX+axis-.195f)+(p.x-s*axis)*girth;
                    p.y=ShoulderY+(Mathf.Max(y,.88f)-1.44f)*ArmScale+Mathf.Min(0,y-.88f)*Dims.Hand;
                    p.z*=girth;
                    break;
                case Region.FootL:case Region.FootR:
                    s=part==Region.FootL?-1:1;
                    p.x=s*.095f*HipScale+(p.x-s*.095f)*FootScale;
                    p.z*=FootScale;p.y*=FootScale;
                    break;
                case Region.LegL:case Region.LegR:
                    s=part==Region.LegL?-1:1;
                    float w=Mathf.Lerp(FootScale,LegGirth,Ramp(.12f,.34f,y));
                    // Ease the inside seam into the pelvic frame before the
                    // crotch. Both legs must map x=0 to the same seam for
                    // every ratio of thigh girth to hip spacing.
                    float medial=Ramp(.60f,.75f,y)*(1-Ramp(.012f,.080f,Mathf.Abs(p.x)));
                    float join=Mathf.Lerp(medial,1,Ramp(.76f,.904f,y));
                    p.x=Mathf.Lerp(s*.094f*HipScale+(p.x-s*.094f)*w,p.x*HipScale,join);
                    p.z*=Mathf.Lerp(w,HipScale,join);
                    p.y=BodyY(y);
                    break;
                default:
                    float belt=Ramp(.93f,1.116f,y),rib=Ramp(1.154f,1.39f,y);
                    float radius=Mathf.Lerp(Mathf.Lerp(HipScale,waist,belt),chest,rib);
                    float collar=Ramp(1.465f,1.54f,y);
                    p.x*=Mathf.Lerp(Mathf.Lerp(radius,shoulder,Ramp(1.316f,1.442f,y)),Dims.NeckWidth,collar);
                    p.z*=Mathf.Lerp(radius,Dims.NeckWidth,collar);
                    p.y=BodyY(y);
                    break;
            }
            return BodyField.Contour(Dims,part,y,p);
        }
    }
}
