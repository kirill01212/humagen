using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace PapaNov.Humagen
{
    // The pattern's vertical coordinate is independent of stature. t runs
    // from 0 at the lower end to 1 at the upper end of a region. Angle 0
    // points right, pi/2 forward. P and N are in the resolved bind pose.
    public sealed class BodyField
    {
        public readonly BodyRig Rig;
        BodySurface surface;
        internal BodySurface Surface=>surface??=new BodySurface(Rig,Human);
        HandContact handContact;
        Task<HandContact> pendingHands;

        // The hand chart is immutable once the body surface has been built.
        // Only solve CPU geometry here. Publishing the result and uploading
        // the correction frames are both owned by the constructing thread.
        internal Task BeginHandContact(CancellationToken cancel=default)
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            if(handContact==null && pendingHands==null){
                var source=Surface;
                pendingHands=Task.Run(()=>SolveHands(source,cancel),cancel);
            }
#endif
            return pendingHands;
        }

        HandContact SolveHands(BodySurface source,CancellationToken cancel=default)
        {
            var right=new HandContact.Side(Rig,source,1);
            foreach(var step in right.Solve())cancel.ThrowIfCancellationRequested();
            return new HandContact(Rig,right);
        }

        // Threadless refits drive the same solver from Step. Never expose a
        // partially solved side, even if the request is dropped between slices.
        internal IEnumerable<string> HandContactStages()
        {
            var right=new HandContact.Side(Rig,Surface,1);
            foreach(var step in right.Solve())yield return step;
            handContact=new HandContact(Rig,right);
        }

        internal HandContact HandContact
        {
            get
            {
                if(handContact!=null)return handContact;
                if(pendingHands==null)return handContact=SolveHands(Surface);
                try{return handContact=pendingHands.GetAwaiter().GetResult();}
                finally{pendingHands=null;}
            }
        }

        internal void FinishHandContact()
        {
            if(pendingHands!=null)_=HandContact;
        }

        BodyHuman human;
        internal BodyHuman Human=>human??=new BodyHuman(Rig.Dims);
        public BodyField(BodyRig rig){Rig=rig;}

        // Equipment swaps and extra views commonly reconstruct the same
        // actor. Keep a single, bounded entry of CPU data with no renderers
        // or live meshes. Explicit construction always builds a fresh field.
        static string lastKey;
        static BodyField last;
        internal Figure.Tailor.SkinBlock bare,underHat;
        internal static BodyField For(BodyRig rig,string key)
        {
            var f=new BodyField(rig);
            if(!Figure.UseAssetHead)return f;
            if(key==lastKey){
                f.surface=last.surface;f.human=last.human;
                f.bare=last.bare;f.underHat=last.underHat;
                f.handContact=last.handContact;
            }
            last=f;lastKey=key;
            return f;
        }

        static float Bell(float d,float width) { d/=width;return Mathf.Exp(-d*d); }
        internal static Vector3 Contour(in Dims d,Region part,float y,Vector3 p)
        {
            if(part==Region.Trunk)
            {
                float front=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.012f,.119f,p.z));
                float bust=d.Bust*Bell(y-1.335f,.082f)*(.53f+.47f*Bell(Mathf.Abs(p.x)-.072f,.058f));
                float abdomen=d.Belly*Bell(y-1.094f,.123f);
                p.z+=front*(bust+abdomen);
                p.y-=d.ShoulderSlope*Mathf.InverseLerp(.064f,.196f,Mathf.Abs(p.x))*Mathf.InverseLerp(1.345f,1.48f,y);
            }
            if(part==Region.Trunk || part==Region.LegL || part==Region.LegR)
            {
                float rear=Mathf.InverseLerp(-.01f,-.11f,p.z);
                float pad=Bell(y-.918f,.134f);
                p.z-=d.SeatPad*.56f*pad*rear;
                p.z*=1-.085f*d.Sex*pad*rear;
            }
            return p;
        }

        // Rest sections shared by bare skin, the clearance field and offsets.
        // Each row stores y, half-width, half-depth and centre z.
        internal static readonly (float y,float x,float depth,float z)[] Torso={
            (.825f,.101f,.064f,-.015f),(.866f,.153f,.098f,-.013f),(.904f,.166f,.112f,-.012f),
            (.93f,.168f,.115f,-.01f),(.962f,.164f,.113f,-.009f),(.99f,.157f,.107f,-.006f),
            (1.025f,.153f,.107f,-.005f),(1.065f,.145f,.104f,-.005f),(1.111f,.14f,.102f,-.004f),
            (1.158f,.137f,.101f,-.005f),(1.20f,.136f,.10f,-.005f),(1.244f,.141f,.103f,-.005f),
            (1.29f,.153f,.113f,-.005f),(1.326f,.159f,.118f,-.004f),(1.369f,.166f,.12f,-.004f),
            (1.396f,.172f,.119f,-.005f),(1.425f,.187f,.112f,-.006f),(1.46f,.192f,.102f,-.008f),
            (1.479f,.174f,.093f,-.007f),(1.495f,.134f,.084f,-.006f),(1.511f,.071f,.069f,-.004f)
        };
        internal static readonly (float y,float x,float depth,float z)[] Foot={
            (0f,.038f,.098f,.046f),(.009f,.043f,.103f,.04f),(.029f,.046f,.101f,.039f),
            (.046f,.047f,.095f,.036f),(.062f,.042f,.072f,.016f),(.08f,.038f,.052f,.002f),
            (.10f,.034f,.043f,-.006f),(.12f,.028f,.036f,-.009f),(.145f,.026f,.032f,-.009f)
        };
        internal static readonly (float y,float x,float depth,float z)[] Scalp={
            (1.565f,.019f,.027f,.062f),(1.587f,.062f,.060f,.043f),(1.612f,.071f,.079f,.027f),
            (1.649f,.077f,.092f,.012f),(1.68f,.081f,.097f,.006f),(1.72f,.083f,.098f,.008f),
            (1.741f,.079f,.091f,.006f),(1.766f,.068f,.078f,.002f),(1.787f,.043f,.052f,-.003f),
            (1.795f,.001f,.001f,-.001f)
        };
        internal static readonly (float y,float x,float depth,float z)[] Arm={
            (.790f,.001f,.012f,.002f),(.796f,.012f,.034f,.003f),
            (.805f,.016f,.040f,.001f),(.819f,.0175f,.040f,.001f),
            (.838f,.021f,.038f,.002f),(.854f,.024f,.035f,.002f),
            (.871f,.024f,.031f,.001f),(.882f,.025f,.032f,0f),
            (.896f,.027f,.033f,0f),(.915f,.028f,.035f,-.001f),
            (.948f,.031f,.038f,-.003f),(.990f,.037f,.043f,-.005f),
            (1.035f,.045f,.050f,-.008f),(1.072f,.049f,.052f,-.014f),
            (1.101f,.046f,.050f,-.018f),(1.119f,.043f,.049f,-.020f),
            (1.137f,.041f,.048f,-.021f),(1.151f,.043f,.046f,-.020f),
            (1.175f,.044f,.048f,-.013f),(1.208f,.051f,.057f,-.007f),
            (1.247f,.055f,.060f,-.006f),(1.295f,.055f,.058f,-.008f),
            (1.332f,.058f,.063f,-.008f),(1.372f,.06f,.067f,-.009f),(1.413f,.063f,.071f,-.01f),
            (1.445f,.061f,.067f,-.01f),(1.469f,.053f,.06f,-.01f),(1.48f,.038f,.043f,-.01f),(1.486f,.014f,.016f,-.01f)
        };
        internal static readonly (float y,float x,float depth,float z)[] Leg={
            (.113f,.025f,.030f,-.009f),(.144f,.031f,.037f,-.009f),
            (.183f,.033f,.042f,-.008f),(.25f,.040f,.054f,-.014f),(.316f,.054f,.067f,-.016f),
            (.365f,.059f,.068f,-.010f),(.399f,.055f,.058f,-.001f),(.443f,.047f,.048f,.005f),
            (.472f,.048f,.048f,.011f),(.491f,.052f,.052f,.013f),(.51f,.054f,.054f,.013f),
            (.525f,.054f,.054f,.012f),(.543f,.052f,.055f,.010f),(.571f,.057f,.062f,.012f),
            (.622f,.065f,.071f,.013f),(.670f,.070f,.077f,.011f),(.7f,.072f,.078f,.006f),
            (.726f,.073f,.083f,.004f),(.733f,.074f,.084f,.004f),(.739f,.074f,.085f,.004f),(.78f,.078f,.09f,0f),(.813f,.08f,.096f,-.006f),
            (.858f,.083f,.102f,-.009f),(.91f,.082f,.103f,-.012f),(.944f,.071f,.095f,-.012f)
        };
        internal static readonly (float y,float x,float depth,float z)[] Neck={
            (1.47f,.083f,.082f,-.005f),(1.51f,.071f,.074f,-.004f),
            (1.544f,.063f,.067f,.0f),(1.573f,.058f,.061f,.005f),
            (1.609f,.057f,.063f,.003f),(1.65f,.055f,.061f,.004f)
        };
        internal static (float y,float x,float depth,float z)[] Rows(Region r) => r switch {
            Region.ArmL or Region.ArmR=>Arm, Region.LegL or Region.LegR=>Leg, Region.FootL or Region.FootR=>Foot,
            Region.Neck=>Neck, Region.Head=>Scalp, _=>Torso
        };
        public static float T(Region r,float y)
        {
            var rows=Rows(r);
            return Mathf.InverseLerp(rows[0].y,rows[rows.Length-1].y,y);
        }
        public static float Y(Region r,float t)
        {
            var rows=Rows(r);
            return Mathf.Lerp(rows[0].y,rows[rows.Length-1].y,t);
        }
        static float Super(float c,float n)=>Mathf.Sign(c)*Mathf.Pow(Mathf.Abs(c),n);
        internal static Vector3 Pattern(Region r,float t,float a)
        {
            var rows=Rows(r);
            float y=Y(r,t);
            int j=1;
            while(j<rows.Length-1 && rows[j].y<y)j++;
            var lo=rows[j-1];var hi=rows[j];
            float u=Mathf.InverseLerp(lo.y,hi.y,y);
            float exp=r==Region.Trunk?.88f:rows==Arm?.92f:rows==Foot?.75f:1;
            float x=Mathf.Lerp(lo.x,hi.x,u)*Super(Mathf.Cos(a),exp);
            float z=Mathf.Lerp(lo.z,hi.z,u)+Mathf.Lerp(lo.depth,hi.depth,u)*Super(Mathf.Sin(a),exp);
            int s=r==Region.LegL||r==Region.ArmL||r==Region.FootL?-1:1;
            if(rows==Leg)
            {
                x+=s*(.094f+.005f*Mathf.Sin(15*y));
                z+=.006f*Bell(y-.50f,.027f)*Figure.Smooth(.02f,.065f,z);
            }
            if(rows==Foot)
            {
                x+=s*.095f;
                // The toes curl up with the toe box, unlike the heel and ball.
                y+=.015f*Figure.Smooth(.081f,.147f,z)*(1-Figure.Smooth(.006f,.050f,y));
            }
            if(rows==Arm)
            {
                float palm=1-Figure.Smooth(.808f,.868f,y);
                x+=s*(.0048f*palm-.005f*Figure.Smooth(.96f,1.14f,y));
                x+=s*.003f*Bell(y-1.041f,.05f);
                x+=s*.015f*Figure.Smooth(.004f,-.047f,s*x)*Figure.Smooth(1.12f,1.24f,y);
                x+=s*(.21f-.031f*Figure.Smooth(1.36f,1.49f,y));
                z-=.006f*Bell(y-1.137f,.020f)*Figure.Smooth(0,-.045f,z);
                y+=palm*z*.055f;
            }
            if(r==Region.Neck)
                z+=.0038f*Bell(Mathf.Abs(x)-.032f-(y-1.537f)*.26f,.011f)*Figure.Smooth(.008f,.032f,z);
            return new Vector3(x,y,z);
        }

        public Vector3 P(Region r,float t,float angle)=>Figure.UseAssetHead?Surface.Sample(r,t,angle,out _,out _):Rig.Map(r,Pattern(r,t,angle));
        public Vector3 N(Region r,float t,float angle)
        {
            if(Figure.UseAssetHead){Surface.Sample(r,t,angle,out var normal,out _);return normal;}
            var up=P(r,t+.002f,angle)-P(r,t-.002f,angle);
            var tangent=P(r,t,angle+.01f)-P(r,t,angle-.01f);
            return Vector3.Cross(up.normalized,tangent.normalized).normalized;
        }
    }
}
