using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace PapaNov.Humagen
{
    // The sewing charts index the garment contact areas. The free skin
    // retains the source topology and shares its border with hands and head.
    internal sealed partial class BodySurface
    {
        internal struct Node
        {
            public Vector3 p,normal,pattern;
            public BoneWeight weight;
            public Region part;
            public int source;
        }

        internal struct Panel
        {
            public int a,b,c;
            public Region part;
            public float height;
        }

        internal readonly List<Node> nodes=new List<Node>(14800);
        internal readonly List<Panel> panels=new List<Panel>(26500);
        internal readonly int[] lookup=new int[BodyHuman.Data.male.Length];
        internal readonly int trunkEnd,handStart,joinStart;
        readonly BodyRig rig;
        readonly Dims d;
        readonly BodyHuman human;
        readonly struct Chart
        {
            public readonly int sides;
            public readonly float[] y;
            public readonly float[][] r;
            public Chart(int sides,float[] y){this.y=y;this.sides=sides;r=new float[10][];}
        }
        static readonly Chart[] map=new Chart[3];
        static readonly Vector3[][] bind=new Vector3[2][];
        static readonly byte[] hand;
        static BodySurface()
        {
            var raw=Resources.Load<TextAsset>("Humagen/Pattern").bytes;
            int offset=0;
            T[] Read<T>(int n) where T:struct
            {
                var data=new T[n];var span=MemoryMarshal.AsBytes(data.AsSpan());
                raw.AsSpan(offset,span.Length).CopyTo(span);
                offset+=span.Length;return data;
            }
            for(int i=0;i<3;i++){
                var h=Read<int>(2);map[i]=new Chart(h[1],Read<float>(h[0]));
            }
            for(int i=0;i<2;i++){
                bind[i]=Read<Vector3>(BodyHuman.Data.male.Length);
                for(int j=0;j<5;j++)foreach(var region in map)
                    region.r[i*5+j]=Read<float>(region.y.Length*region.sides);
            }
            hand=Read<byte>(bind[0].Length);
            if(offset!=raw.Length)throw new FormatException("Pattern export length");
        }

        readonly float muscle,fat;
        float Radius(int k,int row,int j)
        {
            var chart=map[k];int idx=row*chart.sides+j;
            float SexRadius(int i)
            {
                float x=chart.r[i][idx];
                // Dims already accounts for overall weight and muscle. Retain
                // the local redistribution around the section from HM08.
                return x+.20f*(Mathf.Abs(muscle)*(chart.r[i+(muscle>0?2:1)][idx]-x)
                    +Mathf.Abs(fat)*(chart.r[i+(fat>0?4:3)][idx]-x));
            }
            return Mathf.Lerp(SexRadius(0),SexRadius(5),d.Sex);
        }
        static float Smooth(float a,float b,float v)=>Figure.Smooth(a,b,v);
        static float Arc(int i,int n)=>i*(2*Mathf.PI/n);
        static BoneWeight Rigid(int k)=>new BoneWeight{boneIndex0=k,weight0=1};
        static BoneWeight Pair(int a,int b,float t)
        {
            t=Mathf.Clamp01(t);
            if(t>.5f){(a,b)=(b,a);t=1-t;}
            return new BoneWeight{boneIndex0=a,boneIndex1=b,weight0=1-t,weight1=t};
        }

        BoneWeight Binding(Region part,Vector3 q)
        {
            float y=q.y;
            switch(part){
                case Region.Head:case Region.Neck:
                    return y<1.552f?Pair(2,3,Smooth(1.496f,1.552f,y)):Pair(3,4,Smooth(1.552f,1.606f,y));
                case Region.Trunk:
                    if(y<.986f)return HipBinding(q);
                    if(y>1.496f)return Pair(2,3,Smooth(1.496f,1.552f,y));
                    // Distribute shortening around the inside of the lumbar
                    // arc. A deep abdomen can fold onto itself if all the
                    // rotation occurs within the middle waistband rows.
                    float belly=Smooth(.85f,.995f,d.Waist)*Smooth(.004f,.082f,q.z);
                    float top=1.16f+.009f*belly;
                    float lo=Mathf.Lerp(Smooth(1.013f,1.158f,y),Mathf.InverseLerp(.986f,top,y),belly);
                    return y<top?Pair(0,1,lo):Pair(1,2,Smooth(1.17f,1.343f,y));
                case Region.ArmL:case Region.ArmR:
                    int a=part==Region.ArmL?5:8;
                    if(y<.814f && q.z<.044f){
                        int finger=a==5?24:39;
                        return y>.775f?Pair(a+2,finger,Smooth(.813f,.786f,y)):
                            Pair(finger,finger+1,Smooth(.775f,.748f,y));
                    }
                    if(y<1)return Pair(a+2,a+1,Smooth(.845f,.958f,y));
                    // Preserve the registered neutral contour while building the
                    // shoulder and hanging-arm shapes. RebindElbows widens these
                    // initial weights after the neutral shapes have been established.
                    float front=Smooth(-.028f,.028f,q.z);
                    float elbowLo=Mathf.Lerp(1.075f,1.050f,front);
                    float elbowHi=Mathf.Lerp(1.205f,1.230f,front);
                    return y<1.24f?Pair(a+1,a,Smooth(elbowLo,elbowHi,y)):Rigid(a);
                default:
                    int h=part==Region.LegL || part==Region.FootL?11:14;
                    if(y<.30f)return Pair(h+2,h+1,Smooth(.050f,.246f,y));
                    if(y<.70f)return Pair(h+1,h,Smooth(.41f,.59f,y));
                    return HipBinding(q);
            }
        }

        BoneWeight HipBinding(Vector3 q)
        {
            float x=Mathf.Abs(q.x);
            // Narrow thighs leave room for a deeper centre gusset. Keep
            // its upper edge on the pelvis during a full hip fold.
            float inner=Smooth(1.145f,1.015f,d.LegGirth)*Smooth(.723f,.79f,q.y)*(1-Smooth(.019f,.044f,x));
            float outer=Smooth(.014f*inner,.066f,x);
            float anterior=Smooth(-.02f,.08f,q.z);
            float side=Smooth(.115f,.164f,x);
            float keep=1-Smooth(.734f-.045f*anterior-.087f*side,.956f+.015f*anterior+.031f*side,q.y);
            float stretch=1-Mathf.InverseLerp(.651f,.981f,q.y);
            keep=Mathf.Lerp(keep,stretch,.58f*anterior);
            // A deep thigh needs a broader transfer of weight on the
            // front of the hip. Otherwise the two rows at the crease
            // exchange places on the way up the ladder.
            float pad=Smooth(1.04f,1.19f,d.LegGirth)*Smooth(.015f,.085f,q.z)*Smooth(.018f,.101f,x);
            keep=Mathf.Lerp(keep,1-Mathf.InverseLerp(.53f,1.03f,q.y),.30f*pad*Smooth(.740f,.817f,q.y)*(1-Smooth(.85f,.96f,q.y)));
            float fork=1-Smooth(.682f,.819f-.044f*inner,q.y);
            return Pair(0,q.x<0?11:14,Mathf.Lerp(fork,keep,outer));
        }

        int Add(Region part,Vector3 q,int source=-1)
        {
            var v=new Node{pattern=q,part=part,p=rig.Map(part,q),weight=Binding(part,q),source=source};
            if(source>=0 && HandRigData.TryGetWeight(source,out var hw))v.weight=hw;
            if(part==Region.ArmL || part==Region.ArmR)v.p=rig.Spread(part,v.p);
            int k=nodes.Count;nodes.Add(v);
            if(source>=0)lookup[source]=k;
            return k;
        }
        void Tri(int a,int b,int c,Region part,float y)
        {
            panels.Add(new Panel{a=a,b=b,c=c,part=part,height=y});
        }
        void Quad(int a,int b,int c,int e,Region part,float y)
        {
            if((nodes[a].p-nodes[c].p).sqrMagnitude<(nodes[b].p-nodes[e].p).sqrMagnitude){
                Tri(a,b,c,part,y);Tri(a,c,e,part,y);
            }else{
                Tri(a,b,e,part,y);Tri(b,c,e,part,y);
            }
        }
        void Join(int[] lo,int[] hi,Region part,float y,int skip=0)
        {
            for(int j=0;j<lo.Length;j++){
                if(skip>0 && (j%16<skip || j%16>=16-skip))continue;
                int k=(j+1)%lo.Length;
                Quad(lo[j],hi[j],hi[k],lo[k],part,y);
            }
        }

        internal BodySurface(BodyRig rig,BodyHuman human)
        {
            this.rig=rig;d=rig.Dims;this.human=human;
            muscle=2*d.Muscle-1;fat=(d.Mass/(d.Height*d.Height)-24)*.09f;
            Array.Fill(lookup,-1);
            Trunk();
            for(int s=-1;s<=1;s+=2){
                Leg(s);Arm(s);
            }
            trunkEnd=panels.Count;
            handStart=nodes.Count;
            Extremities();
            joinStart=panels.Count;
            StitchBorders();
            Neckline();
            Relax();
            ShapeBody();
            ShareThighRoll();
            Register();
            ShapeArm();
            ShapeTorso();
            FitBaseLayer();
            FitCharts();
            var normals=new Vector3[nodes.Count];
            foreach(var f in panels){
                Vector3 q=nodes[f.a].p;
                var cross=Vector3.Cross(nodes[f.b].p-q,nodes[f.c].p-q);
                var n=cross/Mathf.Max(cross.magnitude,1e-12f);
                normals[f.a]+=n;normals[f.b]+=n;normals[f.c]+=n;
            }
            for(int i=0;i<nodes.Count;i++){
                var v=nodes[i];v.normal=normals[i].normalized;nodes[i]=v;
            }
            ArmDown();
            RebindElbows();
        }

        // The neutral studio stance already includes pronation distributed to the
        // forearm. Changing weights in the original T-pose alone would shift the
        // outer contour in Pose(0). Use its relative elbow rotation as the
        // reference of the wider flexion band, without changing the skeleton.
        Quaternion NeutralElbowRotation(int side)
        {
            int a=side<0?5:8;
            var upper=(rig.Bind[a+1]-rig.Bind[a]).normalized;
            var lower=(rig.Bind[a+2]-rig.Bind[a+1]).normalized;
            float elevation=9*Mathf.Deg2Rad;
            var direction=new Vector3(side*Mathf.Sin(elevation),-Mathf.Cos(elevation),.02f).normalized;
            var spread=Quaternion.Euler(0,0,90*side);
            var upperRest=Quaternion.AngleAxis(-side*20,direction)*Quaternion.FromToRotation(upper,direction);
            var elbowRest=Quaternion.AngleAxis(-10,Vector3.Cross(Vector3.forward,upper));
            var noRoll=Quaternion.FromToRotation(spread*upper,upperRest*upper)*spread;
            var upperAligned=Quaternion.Slerp(upperRest,noRoll,.72f);
            var relative=Quaternion.Inverse(upperAligned)*upperRest*elbowRest;
            // DistributeTwist transfers 52% of wrist roll to the forearm.
            var wrist=Quaternion.AngleAxis(-side*40,lower)*Quaternion.Euler(5,0,side*10);
            var t=Vector3.Project(new Vector3(wrist.x,wrist.y,wrist.z),lower);
            var roll=new Quaternion(t.x,t.y,t.z,wrist.w).normalized;
            relative*=Quaternion.Slerp(Quaternion.identity,roll,.52f);
            // The relaxed carrying angle is bounded against the actual upper-arm axis.
            var u=upperAligned*upper;
            var v=upperAligned*relative*lower;
            float lateral=side*Vector3.Cross(u,v).z;
            float carry=Mathf.Lerp(.055f,.183f,d.Sex);
            float turn=Mathf.Clamp(lateral-carry,0,.158f);
            if(turn>0)relative=Quaternion.Inverse(upperAligned)*Quaternion.AngleAxis(-side*turn*Mathf.Rad2Deg,Vector3.forward)*upperAligned*relative;
            return spread*relative*Quaternion.Inverse(spread);
        }

        void RebindElbows()
        {
            for(int side=-1;side<=1;side+=2){
                int a=side<0?5:8;
                var part=side<0?Region.ArmL:Region.ArmR;
                var pivot=rig.Spread(part,rig.Bind[a+1]);
                var turn=Matrix4x4.Rotate(NeutralElbowRotation(side));
                Matrix4x4 Blend(float t)
                {
                    var result=Matrix4x4.identity;
                    for(int i=0;i<3;i++)result.SetColumn(i,Vector4.Lerp(result.GetColumn(i),turn.GetColumn(i),t));
                    return result;
                }
                for(int k=0;k<nodes.Count;k++){
                    var v=nodes[k];
                    const float low=1.14f-.285f*.5f,high=1.14f+.285f*.5f;
                    if(v.part!=part || v.pattern.y<=low || v.pattern.y>=high)continue;
                    var w=v.weight;
                    if(w.boneIndex0!=a && w.boneIndex0!=a+1)continue;
                    if(w.weight1>0 && w.boneIndex1!=a && w.boneIndex1!=a+1)continue;
                    // Transfer weight over the distal humerus and proximal ulna.
                    // A near-linear profile leaves a longer inner fold on short,
                    // full arms and keeps the outside of the joint continuous.
                    float flex=Mathf.InverseLerp(low,high,v.pattern.y);
                    float lowerWeight=1-Mathf.Lerp(flex,Smooth(0,1,flex),.15f);
                    float oldLower=w.boneIndex0==a+1?w.weight0:w.boneIndex1==a+1?w.weight1:0;
                    if(lowerWeight==oldLower)continue;
                    var reference=Blend(lowerWeight).inverse*Blend(oldLower);
                    v.p=pivot+reference.MultiplyVector(v.p-pivot);
                    v.normal=reference.MultiplyVector(v.normal).normalized;
                    v.weight=Pair(a+1,a,1-lowerWeight);
                    nodes[k]=v;
                    // Preserve the target surface as well as the neutral contour.
                    // These deltas and normals are all in the same spread frame.
                    void Delta(Vector3[] data){if(data!=null && k<data.Length)data[k]=reference.MultiplyVector(data[k]);}
                    void Normal(Vector3[] data){if(data!=null && k<data.Length)data[k]=reference.MultiplyVector(data[k]).normalized;}
                    Delta(down);Delta(raised);Delta(forward);
                    Normal(downNormal);Normal(raisedNormal);Normal(forwardNormal);
                }
            }
        }

        // Spread the front crease across a broad thigh. Keep the skin,
        // fabric and lining on the same roll at every depth.
        void ShareThighRoll()
        {
            float breadth=Smooth(1.04f,1.19f,rig.LegGirth);
            if(breadth==0)return;
            for(int i=0;i<handStart;i++){
                var v=nodes[i];
                if(v.part!=Region.LegL && v.part!=Region.LegR && v.part!=Region.Trunk)continue;
                var p=v.p;
                float y=p.y-rig.HipY;
                float rise=Smooth(-.184f,-.121f,y)*Smooth(.009f,-.061f,y);
                float blend=breadth*rise*Smooth(.056f,.126f,p.z)*Smooth(0,.042f,Mathf.Abs(p.x));
                if(blend<=0)continue;
                int hip=p.x<0?11:14;
                var w=v.weight;
                float current=w.boneIndex0==hip?w.weight0:w.boneIndex1==hip?w.weight1:0;
                float roll=Mathf.InverseLerp(.059f,-.249f,y);
                v.weight=Pair(0,hip,Mathf.Lerp(current,roll,(.455f+.08f*Smooth(.13f,.065f,Mathf.Abs(p.x)))*blend));
                nodes[i]=v;
            }
        }

        readonly int[][] tor=new int[28][];
        void Trunk()
        {
            lift=Figure.HeadLift(rig);
            for(int k=0;k<tor.Length;k++){
                float y=k<25?map[0].y[k]:k==25?1.497f:k==26?1.510f:1.522f;
                var ring=tor[k]=new int[32];
                for(int j=0;j<32;j++){
                    float a=Arc(j,32),x=Mathf.Cos(a),z=Mathf.Sin(a);
                    float r=Radius(0,Math.Min(k,24),j);
                    float lateral=Mathf.Lerp(1.0f,.913f,Smooth(1.21f,1.35f,y));
                    float lift=Smooth(1.34f,1.46f,y);
                    float w=Mathf.Lerp(lateral*r,.187f,lift);
                    float depth=Mathf.Lerp(r,.086f,lift);
                    float crown=Smooth(1.444f,1.510f,y);
                    w=Mathf.Lerp(w,.059f,crown);
                    depth=Mathf.Lerp(depth,.061f,crown);
                    var q=new Vector3(w*x,y,depth*z-.0035f);
                    // Form a recessed armscye beneath the shoulder pivot.
                    q.x*=1-.15f*Smooth(1.17f,1.33f,y)*(1-Smooth(1.34f,1.43f,y))*Mathf.Pow(Mathf.Abs(x),6);
                    ring[j]=Add(Region.Trunk,q);
                    if(Figure.UseAssetHead && crown>0){
                        // The collar rows follow the neck under the generated head.
                        var v=nodes[ring[j]];
                        var stock=NeckSection(a,v.p.y-this.lift.y);stock.y=v.p.y;
                        v.p=Vector3.Lerp(v.p,stock,crown);
                        nodes[ring[j]]=v;
                    }
                }
                if(k>0)Join(tor[k-1],ring,Region.Trunk,(y+nodes[tor[k-1][0]].pattern.y)*.5f,k>18&&k<=24?2:0);
            }
        }

        // Stable section names for the pattern maker. Columns run around
        // each cross section, including the three rows of the sleeve cap.
        readonly int[,,] arms=new int[2,21,20];
        internal int TorsoIndex(int k,int j)=>tor[k][j&31];
        internal Node Torso(int k,int j)=>nodes[TorsoIndex(k,j)];
        internal Node ArmNode(int side,int k,int j)
        {
            if(k>=2)return nodes[arms[side<0?0:1,k,(j+20)%20]];
            // Two new stations on the wrist, below the forearm remesh.
            var part=side<0?Region.ArmL:Region.ArmR;
            float a=Arc(j,20);
            float u=Mathf.Cos(a),v=side*Mathf.Sin(a);
            var q=new Vector3(side*(.206f+(.023f+k*.002f)*u),.92f+k*.026f,-.004f+(.033f+.002f*k)*v);
            return new Node{pattern=q,p=rig.Spread(part,rig.Map(part,q)),part=part,
                weight=Pair(side<0?7:10,side<0?6:9,k==0?.88f:.96f),normal=new Vector3(0,u,v)};
        }

        void Arm(int s)
        {
            var part=s<0?Region.ArmL:Region.ArmR;
            int[] last=null;
            var rows=map[2].y;
            int j0=s>0?0:16;
            int Index(int i,int j)=>tor[i][(j0+s*j+32)%32];
            // A shared twenty-edge armscye. Traverse from the crown towards
            // the front seam, through the axilla and back up the rear seam.
            var hole=new int[20];
            for(int j=0;j<3;j++)hole[j]=Index(24,j);
            for(int j=0;j<6;j++)hole[j+3]=Index(23-j,2);
            for(int j=0;j<4;j++)hole[j+9]=Index(18,1-j);
            for(int j=0;j<6;j++)hole[j+13]=Index(19+j,-2);
            hole[19]=Index(24,-1);
            for(int k=2;k<rows.Length;k++){
                float y=rows[k];
                var ring=new int[20];
                for(int j=0;j<20;j++){
                    float a=Arc(j,20),x=Mathf.Cos(a),z=Mathf.Sin(a);
                    float r=Radius(2,k,j);
                    float t=Smooth(1.12f,1.30f,y);
                    float u=Smooth(.91f,.995f,y);
                    float radius=Mathf.Lerp(.022f,r,u)*(1-.135f*Smooth(1.04f,1.26f,y));
                    var q=new Vector3(s*(.205f+(radius*1.06f+.003f*t)*x+.009f*t),y,
                        (radius*1.07f+.003f*t)*z-.001f);
                    q.x+=s*Smooth(1.06f,1.30f,y)*(.013f-.009f*x);
                    ring[j]=Add(part,q);
                }
                if(s<0)Array.Reverse(ring,1,19);
                for(int j=0;j<20;j++)arms[s<0?0:1,k,j]=ring[j];
                if(last!=null)Join(last,ring,part,.5f*(rows[k-1]+y));else cuffs[s<0?0:1]=ring;
                last=ring;
            }
            if(s<0)Array.Reverse(hole,1,19);
            int[] before=last;
            for(int i=1;i<=4;i++){
                var ring=i==4?hole:new int[20];
                float t=i*.25f;
                if(i!=4)for(int j=0;j<20;j++){
                    var a=nodes[last[j]];var b=nodes[hole[j]];
                    var v=a;
                    v.p=Vector3.Lerp(a.p,b.p,t);
                    float outside=Mathf.Cos(Arc(j,20));
                    v.p.y+=(.021f*Smooth(-.7f,1,outside)-.007f*Smooth(.3f,-.75f,outside))*4*t*(1-t);
                    v.p.z+=.016f*s*Mathf.Sin(Arc(j,20))*4*t*(1-t);
                    v.pattern.y=Mathf.Lerp(1.327f,1.44f,t);
                    float side=Smooth(.129f,.307f,Mathf.Abs(v.p.x)*.195f/rig.Bind[8].x);
                    float lower=Smooth(.58f,-.54f,outside);
                    float follow=Mathf.Lerp(1-t,side,.57f);
                    v.weight=Pair(2,s<0?5:8,Mathf.Lerp(follow,Mathf.Pow(1-t,1.45f),lower));
                    ring[j]=nodes.Count;nodes.Add(v);
                }
                if(i<4)for(int j=0;j<20;j++)arms[s<0?0:1,17+i,j]=ring[j];
                Join(before,ring,part,1.327f+.113f*(t-.125f));
                before=ring;
            }
        }

        readonly int[] fork=new int[9];
        readonly int[,,] thigh=new int[2,6,24],boot=new int[2,9,24];
        internal int Lower(int side,bool shoe,int row,int col)=>
            (shoe?boot:thigh)[side<0?0:1,row,(col+24)%24];
        void Leg(int s)
        {
            var part=s<0?Region.LegL:Region.LegR;
            int[] last=Foot(s);
            var rows=map[1].y;
            for(int k=0;k<rows.Length;k++){
                float y=rows[k];
                var ring=new int[24];
                for(int j=0;j<24;j++){
                    float a=Arc(j,24),x=Mathf.Cos(a),z=Mathf.Sin(a);
                    float r=Radius(1,k,j);
                    r*=1-.14f*Smooth(.51f,.674f,y)*(1-Smooth(.74f,.80f,y))*Smooth(.0f,.77f,z);
                    var q=new Vector3(s*(.095f+r*x),y,r*z);
                    float t=Smooth(.48f,.72f,y);
                    q.z*=1-.402f*Smooth(-.01f,-.058f,q.z)*Smooth(.24f,.454f,y)*(1-Smooth(.55f,.76f,y));
                    q.x=s*Mathf.Lerp(s*q.x,.095f+.90f*r*x,t);
                    q.x+=s*.012f*Smooth(.28f,.374f,y)*(1-Smooth(.45f,.54f,y))*Smooth(-.07f,-.75f,x);
                    q.x=s*Mathf.Max(.024f*Smooth(.48f,.68f,y),s*q.x);
                    ring[j]=Add(part,q);
                }
                if(s<0)Array.Reverse(ring,1,23);
                if(k==1 || k==12)calf[s<0?0:1,k==1?0:1]=ring;
                int line=k-rows.Length+6;
                if(line>=0)for(int j=0;j<24;j++)thigh[s<0?0:1,line,j]=ring[j];
                Join(last,ring,part,.5f*((k==0?.12f:rows[k-1])+y));
                last=ring;
            }
            var hip=new int[24];
            for(int j=0;j<24;j++){
                if(j<=8 || j>=16)hip[j]=tor[0][(j<16?j:j-24)+(s<0?16:32) & 31];
                else{
                    int m=s<0?j-8:16-j;
                    float u=m*.25f-1;
                    if(s<0)fork[m]=Add(Region.Trunk,new Vector3(0,.816f+.084f*u*u,.100f*u-.0035f));
                    hip[j]=fork[m];
                }
            }
            if(s<0){
                // Mirror across X. The arc on the torso runs clockwise on
                // both sides in increasing seam order.

                for(int j=0;j<24;j++)if(j<=8 || j>=16)hip[j]=tor[0][(16+j+(j<16?0:8))%32];
            }
            var prev=last;
            for(int k=1;k<=4;k++){
                float t=.25f*k;
                var ring=k==4?hip:new int[24];
                if(k<4)for(int j=0;j<24;j++){
                    Vector3 a=nodes[last[j]].pattern,b=nodes[hip[j]].pattern;
                    var q=Vector3.Lerp(a,b,t);
                    ring[j]=Add(part,q);
                }
                Join(prev,ring,part,.777f+.123f*(t-.125f));
                prev=ring;
            }
        }

        // A sock last smooths over the toes inside the deck shoe.
        int[] Foot(int s)
        {
            var part=s<0?Region.FootL:Region.FootR;
            int[] last=null;
            var profile=new(float y,float x,float z,float centre)[]{
                (.012f,.028f,.090f,.054f),(.016f,.038f,.106f,.055f),(.024f,.043f,.111f,.055f),
                (.035f,.045f,.111f,.055f),(.048f,.044f,.102f,.048f),(.061f,.042f,.085f,.034f),
                (.078f,.038f,.064f,.014f),(.098f,.034f,.045f,.001f),(.118f,.030f,.04f,-.008f)};
            int center=Add(part,new Vector3(s*.095f,.012f,.054f));
            int line=0;
            foreach(var row in profile){
                var ring=new int[24];
                for(int j=0;j<24;j++){
                    float a=Arc(j,24)+(s<0?Mathf.PI:0);
                    ring[j]=Add(part,new Vector3(s*.095f+row.x*Mathf.Cos(a),row.y,row.centre+row.z*Mathf.Sin(a)));
                }
                for(int j=0;j<24;j++)boot[s<0?0:1,line,j]=ring[j];
                line++;
                if(last==null)for(int j=0;j<24;j++)Tri(center,ring[j],ring[(j+1)%24],part,row.y);
                else Join(last,ring,part,row.y);
                last=ring;
            }
            return last;
        }

        readonly int[][] cuffs=new int[2][];
        // Ordered, open edge loops of HM08 at the sleeve and neckline.
        static readonly int[][] Border={
            new[]{3481, 3491, 3490, 3489, 3488, 3492, 3493, 3497, 3802, 3865, 3494, 3495, 3496, 3486, 3485, 3484, 3773, 3483, 3482, 3487},
            new[]{10149, 10159, 10158, 10157, 10156, 10160, 10161, 10165, 10468, 10530, 10162, 10163, 10164, 10154, 10153, 10152, 10440, 10151, 10150, 10155},
            new[]{757, 759, 760, 822, 1503, 1501, 1500, 1499, 1498, 846, 852, 1045, 1017, 858, 7709, 7737, 7563, 7557, 8182, 8183, 8184, 8185, 8187, 7533, 7479, 7478, 7476, 7491, 7489, 7488, 7496, 7631, 7630, 10359, 7512, 7509, 7526, 7510, 7508, 797, 793, 795, 814, 794, 798, 3691, 928, 929, 777, 769, 770, 772}
        };

        void StitchBorders()
        {
            for(int k=0;k<3;k++){
                var source=Border[k];int count=source.Length;
                int[] ring=new int[count];
                float Angle(int i)
                {
                    Vector3 p=nodes[lookup[source[i]]].pattern;
                    return Mathf.Atan2(p.z+(k==2?.0035f:.006f),p.x+(k==0?.205f:k==1?-.205f:0));
                }
                int start=0;
                float target=k==0?Mathf.PI:0;
                for(int j=1;j<count;j++)
                    if(Mathf.Cos(Angle(j)-target)>Mathf.Cos(Angle(start)-target))start=j;
                int step=Mathf.Sin(Angle(1)-Angle(0))>0?1:-1;
                for(int j=0;j<count;j++)ring[j]=lookup[source[(count+start+j*step)%count]];
                if(k<2){
                    Join(ring,cuffs[k],k==0?Region.ArmL:Region.ArmR,.967f);
                    continue;
                }
                if(Figure.UseAssetHead)PlaceHeadBorder();
                var baseRing=new int[32];
                for(int j=0;j<32;j++){
                    float a=Arc(j,32);
                    baseRing[j]=Add(Region.Neck,new Vector3(.056f*Mathf.Cos(a),1.536f,.057f*Mathf.Sin(a)-.002f));
                    if(!Figure.UseAssetHead)continue;
                    // Halfway between the top trunk row and the HM08 loop.
                    var v=nodes[baseRing[j]];
                    var top=NeckSection(a,BorderY);
                    v.p=Vector3.Lerp(nodes[tor[27][j]].p,top,.5f);
                    v.pattern=BodyPattern(v.p);
                    v.weight=Binding(Region.Neck,v.pattern);
                    nodes[baseRing[j]]=v;
                }
                Join(tor[27],baseRing,Region.Neck,1.529f);
                for(int j=0;j<count;j++){
                    int b=(int)Mathf.Round(j*32f/count),e=(int)Mathf.Round((j+1)*32f/count);
                    int lo=baseRing[b%32],hi=baseRing[e%32],a=ring[j],c=ring[(j+1)%count];
                    // Space the imported lower neck loop evenly around the
                    // opening. Its raw vertices bunch up below the ears.
                    if(Figure.UseAssetHead){
                        if(lo==hi)Tri(lo,a,c,Region.Neck,1.548f);
                        else Quad(lo,a,c,hi,Region.Neck,1.548f);
                        continue;
                    }
                    var v=nodes[a];
                    float angle=Arc(j,count);
                    var q=new Vector3(.054f*Mathf.Cos(angle),1.551f,.056f*Mathf.Sin(angle));
                    v.p=rig.Map(Region.Neck,q);v.pattern=q;v.weight=Binding(Region.Neck,q);nodes[a]=v;
                    if(lo==hi)Tri(lo,a,c,Region.Neck,1.548f);
                    else Quad(lo,a,c,hi,Region.Neck,1.548f);
                }
            }
        }

        // Smooth the angle between the registered rings and the dense
        // imported skin. Preserve the mandible, ears and the throat profile.
        void Neckline()
        {
            if(Figure.UseAssetHead)return;
            var edges=new List<(int,int,int)>();
            foreach(var f in panels){
                if(f.part!=Region.Head && f.part!=Region.Neck)continue;
                void AddEdge(int i,int j,int k){
                    var v=nodes[i];
                    if(v.source<0 || v.pattern.y>1.593f || v.pattern.z>.071f)return;
                    edges.Add((i,j,k));
                }
                AddEdge(f.a,f.b,f.c);AddEdge(f.b,f.c,f.a);AddEdge(f.c,f.a,f.b);
            }
            var sum=new Dictionary<int,Vector4>(256);
            for(int pass=0;pass<5;pass++){
                sum.Clear();
                foreach(var (i,j,k) in edges){
                    var p=nodes[j].p+nodes[k].p;
                    sum.TryGetValue(i,out var s);
                    sum[i]=s+new Vector4(p.x,p.y,p.z,2);
                }
                foreach(var point in sum){
                    var n=nodes[point.Key];var s=point.Value;
                    float f=.72f*Smooth(.071f,.04f,n.pattern.z)*Smooth(1.593f,1.568f,n.pattern.y);
                    n.p=Vector3.Lerp(n.p,new Vector3(s.x,s.y,s.z)/s.w,f);
                    nodes[point.Key]=n;
                }
            }
        }

        // Relax the most curved seams before measuring the extrusion normals.
        // The topology stays shared at the fork and at both armscyes.
        void Relax()
        {
            int end=handStart;
            var sum=new Vector3[end];
            var uses=new int[end];
            var follow=new float[end];
            float Thigh(Node n){
                var b=n.weight;
                if(b.boneIndex0==11 || b.boneIndex0==14)return b.weight0;
                return b.boneIndex1==11 || b.boneIndex1==14?b.weight1:0;
            }
            float Influence(Node n){
                var b=n.weight;
                if(b.boneIndex0==5 || b.boneIndex0==8)return b.weight0;
                return b.boneIndex1==5 || b.boneIndex1==8?b.weight1:0;
            }
            for(int step=0;step<5;step++){
                Array.Clear(follow,0,end);
                Array.Clear(sum,0,end);Array.Clear(uses,0,end);
                for(int face=0;face<trunkEnd;face++){
                    var f=panels[face];
                    var a=nodes[f.a].p;var b=nodes[f.b].p;var c=nodes[f.c].p;
                    sum[f.a]+=b+c;sum[f.b]+=a+c;sum[f.c]+=a+b;
                    if(a.y>rig.ChestY){
                        float x=Influence(nodes[f.a]),y=Influence(nodes[f.b]),z=Influence(nodes[f.c]);
                        follow[f.a]+=y+z;follow[f.b]+=x+z;follow[f.c]+=x+y;
                    }
                    if(a.y<rig.HipY*1.16f){
                        float x=Thigh(nodes[f.a]),y=Thigh(nodes[f.b]),z=Thigh(nodes[f.c]);
                        follow[f.a]+=y+z;follow[f.b]+=x+z;follow[f.c]+=x+y;
                    }
                    uses[f.a]+=2;uses[f.b]+=2;uses[f.c]+=2;
                }
                for(int i=0;i<end;i++){
                    var v=nodes[i];var q=v.pattern;
                    if(uses[i]==0 || q.y<.625f || q.y>1.515f)continue;
                    float rate=q.y>1.276f?.66f:q.y<.935f?.43f:.14f;
                    if(q.y>1.30f && q.y<1.493f && Mathf.Abs(q.x)>.088f){
                        v.weight=Pair(2,q.x<0?5:8,Mathf.Lerp(Influence(v),follow[i]/uses[i],.97f));
                    }
                    if((v.part==Region.LegL || v.part==Region.LegR || v.part==Region.Trunk)
                        && q.y>.69f && q.y<.984f && Mathf.Abs(q.x)>.005f){
                        v.weight=Pair(0,q.x<0?11:14,Mathf.Lerp(Thigh(v),follow[i]/uses[i],.95f));
                    }
                    v.p=Vector3.Lerp(v.p,sum[i]/uses[i],rate);nodes[i]=v;
                }
            }
        }

        // Preserve the registered anatomical coordinates (including grip
        // correspondence) while shaping the thenar pad and finger spacing.
        static float Bell(float x,float radius)=>Mathf.Exp(-(x*x)/(radius*radius));

        void PalmVolume(int index)
        {
            var v=nodes[index];var q=v.pattern;
            int src=v.source;
            int finger=0,side=0;Vector4 fc=Vector4.zero;
            bool has=src>=0 && HandRigData.TryGetFinger(src,out finger,out side,out fc);
            Vector3 shaped;
            if(!has || finger==0)
            {
                shaped=HandRigData.ShapePalm(d,q);
            }
            else
            {
                float s=fc.x,dD=fc.z,fM=fc.w;
                HandRigData.GetFingerSkeleton(side,finger,d.Sex,out var mcp,out var pip,out var dip,out var tip,out var dorsal,out var lateral);
                // Palm delta of this finger's MCP basis, applied as a
                // translation so the finger grows out of the palm solidly.
                Vector3 mcpShaped=HandRigData.ShapePalm(d,mcp);
                float lengthScale=HandRigData.FingerLengthScale(d,finger);
                Vector3 centreRaw=HandRigData.CenterOnAxis(mcp,pip,dip,tip,Mathf.Clamp01(s));
                Vector3 centreLen=mcpShaped+(centreRaw-mcp)*lengthScale;
                if(finger==5)centreLen.z+=.0035f*Smooth(.35f,1f,Mathf.Clamp01(s));
                Vector3 off=q-centreRaw;
                float latOff=Vector3.Dot(off,lateral);
                float dorOff=Vector3.Dot(off,dorsal);
                float axialOff=Vector3.Dot(off,(tip-mcp).normalized);
                float soft=HandRigData.Softness(d);
                float slim=Mathf.Lerp(.97f,.91f,d.Sex)+.08f*(soft-.44f)+.06f*(d.Frame-.5f);
                float sc=Mathf.Clamp01(s);
                float taperW=Mathf.Lerp(1f,.88f,Smooth(.15f,.92f,sc));
                float depthT=finger==1?Mathf.Lerp(.98f,.94f,Smooth(.10f,.92f,sc)):Mathf.Lerp(.96f,.91f,Smooth(.10f,.92f,sc));
                float bump=.038f*HandRigData.Bell(sc-.40f,.055f)+.024f*HandRigData.Bell(sc-.72f,.045f)
                    -.030f*HandRigData.Bell(sc-.21f,.05f)-.022f*HandRigData.Bell(sc-.56f,.05f);
                float fade=Smooth(.02f,.14f,s)*fM;
                float wScale=1f+(slim*taperW*(1f+bump)-1f)*fade;
                float dScale=1f+(slim*depthT*(1f+bump)-1f)*fade;
                Vector3 offScaled=lateral*(latOff*wScale)+dorsal*(dorOff*dScale)+((tip-mcp).normalized)*axialOff;
                // Nail plateau and palmar pad on the distal phalanx.
                float dorsalPos=Mathf.Max(0f,dD);
                float palmPos=Mathf.Max(0f,-dD);
                Vector3 nail=dorsal*(-.00030f*dorsalPos*Smooth(.76f,.86f,sc)*(1f-Smooth(.93f,.98f,sc)));
                Vector3 padV=dorsal*(-.00095f*palmPos*HandRigData.Bell(sc-.89f,.085f));
                Vector3 palmPt=HandRigData.ShapePalm(d,q);
                Vector3 fingerPt=centreLen+offScaled+nail+padV;
                shaped=Vector3.Lerp(palmPt,fingerPt,Smooth(0f,.16f,s)*fM);
            }
            v.p=rig.Spread(v.part,rig.Map(v.part,shaped));
            nodes[index]=v;
        }

        void Extremities()
        {
            var quads=BodyHuman.Data.quads;
            // With the generated head these HM08 head panels are not skin.
            // They carry the hat and the stays, rigid like the head itself.
            var headLift=Figure.HeadLift(rig);
            for(int i=0;i<quads.Length;i+=4){
                int a=quads[i],b=quads[i+1],c=quads[i+2],e=quads[i+3];
                bool palm=hand[a]+hand[b]+hand[c]+hand[e]>0;
                if(!palm && (BodyHuman.Data.male[a].y+BodyHuman.Data.male[b].y+BodyHuman.Data.male[c].y+BodyHuman.Data.male[e].y)<27.20f)continue;
                Region part=palm?(bind[0][a].x<0?Region.ArmL:Region.ArmR):Region.Head;
                int Index(int u)
                {
                    if(lookup[u]>=0)return lookup[u];
                    var q=palm?Vector3.Lerp(bind[0][u],bind[1][u],d.Sex):human.p[u];
                    if(!palm && Figure.UseAssetHead){
                        int k=Add(Region.Head,q,u);
                        var h=nodes[k];h.p=q+headLift;
                        // Below the jaw, the generated head's neck (BodyThroat).
                        h.p=Vector3.Lerp(h.p,OnSection(h.p),Smooth(1.60f,1.555f,q.y));
                        nodes[k]=h;
                        return k;
                    }
                    if(!palm && q.y<1.59f){
                        float t=Smooth(1.59f,1.526f,q.y);
                        float scale=Mathf.Lerp(1,Mathf.Clamp(.055f/Mathf.Max(.001f,new Vector2(q.x,q.z).magnitude),.5f,1.22f),t);
                        q.x*=scale;q.z*=scale;
                        q.y=1.556f+(q.y-1.522f)*.50f;
                    }
                    int idx=Add(part,q,u);
                    if(palm)PalmVolume(idx);
                    if(!palm && q.y<1.60f){
                        var v=nodes[idx];
                        v.p=Vector3.Lerp(rig.Map(Region.Neck,q),v.p,Smooth(1.542f,1.594f,q.y));
                        nodes[idx]=v;
                    }
                    return idx;
                }
                int v=Index(a);
                Quad(v,Index(b),Index(c),Index(e),part,nodes[v].pattern.y);
            }
        }
    }
}
