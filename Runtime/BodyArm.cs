using UnityEngine;

namespace PapaNov.Humagen
{
    internal sealed partial class BodySurface
    {
        // The free upper arm of the skin. The registered forms
        // leave it half as deep again as it is wide, which reads as a pillow
        // once the arm hangs. A living arm is nearly round below the axilla:
        // biceps in front, triceps behind. Only the deltoid keeps its depth,
        // in a V that narrows to its insertion on the humerus.
        // Works in the spread rest pose: the lateral side of the arm faces +y,
        // the front +z. Sections are binned on the arm's pattern height.
        void ShapeArm()
        {
            const float insertion=1.305f,crown=1.43f,low=1.06f,step=.01f;
            float fullness=Smooth(19,35,d.Mass/(d.Height*d.Height));
            float strength=Mathf.Clamp01(.23f+.85f*d.Muscle+.26f*(d.Frame-.5f));
            var asset=Anatomy.data;
            int bins=Mathf.RoundToInt((crown-low)/step)+1;
            for(int side=-1;side<=1;side+=2){
                var part=side<0?Region.ArmL:Region.ArmR;
                var members=new System.Collections.Generic.List<int>();
                var seen=new System.Collections.Generic.HashSet<int>();
                for(int i=0;i<asset.count;i++){
                    int k=native[asset.source[i]];
                    if(nodes[k].part==part && seen.Add(k))members.Add(k);
                }
                // Rings of the mesh lie a few bins apart, so each bin reads a
                // window wide enough to hold a whole ring, and the profiles
                // are smoothed along the arm before they shape it.
                var centre=new Vector2[bins];var width=new float[bins];var depth=new float[bins];var k0=new float[bins];
                var found=new bool[bins];
                for(int b=0;b<bins;b++){
                    float y=low+b*step;
                    float y0=float.MaxValue,y1=float.MinValue,z0=float.MaxValue,z1=float.MinValue;
                    foreach(int k in members){
                        var v=nodes[k];
                        if(Mathf.Abs(v.pattern.y-y)>.016f)continue;
                        y0=Mathf.Min(y0,v.p.y);y1=Mathf.Max(y1,v.p.y);
                        z0=Mathf.Min(z0,v.p.z);z1=Mathf.Max(z1,v.p.z);
                    }
                    if(y1<y0)continue;
                    found[b]=true;
                    centre[b]=new Vector2(.5f*(y0+y1),.5f*(z0+z1));
                    width[b]=y1-y0;depth[b]=Mathf.Max(z1-z0,1e-4f);
                }
                for(int b=0;b<bins;b++)if(!found[b]){
                    int n=b;while(n<bins && !found[n])n++;
                    int m=b;while(m>=0 && !found[m])m--;
                    int src=n<bins?n:m;if(src<0)break;
                    centre[b]=centre[src];width[b]=width[src];depth[b]=depth[src];
                }
                for(int pass=0;pass<3;pass++){
                    var c2=(Vector2[])centre.Clone();var w2=(float[])width.Clone();var d2=(float[])depth.Clone();
                    for(int b=0;b<bins;b++){
                        Vector2 cs=Vector2.zero;float ws=0,ds=0,ts=0;
                        for(int o=-2;o<=2;o++){
                            int j=Mathf.Clamp(b+o,0,bins-1);float t=3-Mathf.Abs(o);
                            cs+=t*c2[j];ws+=t*w2[j];ds+=t*d2[j];ts+=t;
                        }
                        centre[b]=cs/ts;width[b]=ws/ts;depth[b]=ds/ts;
                    }
                }
                for(int b=0;b<bins;b++){
                    float y=low+b*step;
                    // Depth over width: 1.0 above the elbow, 1.12 at mid
                    // arm, 1.18 under the deltoid. Fat fills the back.
                    float ratio=Mathf.Lerp(1.0f,1.12f,Smooth(1.14f,1.25f,y))+.06f*Smooth(1.25f,1.35f,y)
                        +.04f*strength+.10f*fullness;
                    float k1=Mathf.Min(1,ratio*width[b]/depth[b]);
                    k0[b]=Mathf.Lerp(1,k1,(1-Smooth(1.37f,1.425f,y))*Smooth(low,low+.05f,y));
                }
                foreach(int k in members){
                    var v=nodes[k];
                    float y=v.pattern.y;
                    if(y<low || y>crown)continue;
                    float t=(y-low)/step;
                    int b=Mathf.Min(bins-2,Mathf.FloorToInt(t));t-=b;
                    var c=Vector2.Lerp(centre[b],centre[b+1],t);
                    float scale=Mathf.Lerp(k0[b],k0[b+1],t);
                    float half=.5f*Mathf.Lerp(width[b],width[b+1],t);
                    float lateral=v.p.y-c.x,front=v.p.z-c.y;
                    float angle=Mathf.Abs(Mathf.Atan2(front,lateral))*Mathf.Rad2Deg;
                    float f=Mathf.Clamp01((y-insertion)/(crown-insertion));
                    float border=Mathf.Lerp(12,100,Mathf.Pow(f,.8f));
                    float rise=Smooth(insertion-.01f,insertion+.05f,y);
                    // The deltoid keeps most of its depth over the V.
                    float cover=Smooth(border+22,border-8,angle)*rise;
                    v.p.z=c.y+front*Mathf.Lerp(scale,1,.8f*cover);
                    // A firmer lateral head over the insertion on a strong arm.
                    v.p.y+=(.0025f+.004f*strength-.002f*fullness)*cover*Smooth(0,.35f,f)*(1-Smooth(.75f,1,f))
                        *Mathf.Max(0,lateral)/Mathf.Max(half,1e-4f);
                    nodes[k]=v;
                }
            }
        }

        // Corrective for the hanging arm. The rest pose is a T;
        // linear skinning swings everything weighted to the humerus about the
        // shoulder joint, so the trapezius and acromion, which lie medial to
        // the joint, rise as the arm drops: the shoulder reads as a pad and
        // swallows the neck. In a body the girdle sinks with the arm. For the
        // hanging arm, place each upper vertex as if only its lateral part
        // followed the humerus. Stored as a rest-space delta per node and
        // blended in by the arm's elevation (Figure.ShapeShoulders).
        internal Vector3[] down;
        internal static Quaternion Hanging(int side)=>
            Quaternion.Euler(4,-4*side,9*side)*Quaternion.Euler(0,0,-90*side);
        void ArmDown()
        {
            down=new Vector3[nodes.Count];
            var asset=Anatomy.data;
            for(int side=-1;side<=1;side+=2){
                int bone=side<0?5:8;
                var pivot=rig.Bind[bone];
                var turn=Matrix4x4.Rotate(Hanging(side));
                Matrix4x4 Blend(float t){
                    var m=Matrix4x4.identity;
                    for(int r=0;r<3;r++)for(int c=0;c<3;c++)m[r,c]=(r==c?1-t:0)+t*turn[r,c];
                    return m;
                }
                for(int i=0;i<asset.count;i++){
                    int k=native[asset.source[i]];
                    var v=nodes[k];
                    var bw=v.weight;
                    float w=bw.boneIndex0==bone?bw.weight0:bw.boneIndex1==bone?bw.weight1:0;
                    if(w<=0 || side*v.p.x<=0)continue;
                    // Only the girdle: the humerus against the chest or neck.
                    int other=bw.boneIndex0==bone?bw.boneIndex1:bw.boneIndex0;
                    if(w<1 && other!=2 && other!=3)continue;
                    var dv=v.p-pivot;
                    float lateral=side*dv.x;
                    // Medial of the acromion the girdle stays put; below the
                    // joint the axilla keeps its own weights.
                    float keep=Smooth(-.115f,-.005f,lateral);
                    keep=Mathf.Lerp(1,keep,Smooth(-.035f,.005f,dv.y));
                    var target=Blend(w*keep).MultiplyVector(dv);
                    // The hanging deltoid is no deeper than the chest beside it.
                    float cap=Smooth(-.03f,.01f,side*target.x)*Smooth(-.10f,-.04f,target.y)*Smooth(.07f,.03f,target.y)
                        *Smooth(.02f,.05f,Mathf.Abs(target.z));
                    target.z*=1-.14f*cap;
                    if(keep>=1 && cap<=0)continue;
                    var rest=Blend(w).inverse.MultiplyVector(target);
                    down[k]=rest-dv;
                }
            }
            Axilla();
            if(Figure.UseAssetHead){RefineYoke();Proportions();RefineArmContour();}
            FinishShoulderTargets();
        }

        // Measure the rib wall on the spread body, excluding arm-weighted skin.
        internal float FlankWidth()
        {
            float flank=0;
            foreach(var node in nodes){
                float down=(rig.ShoulderY-node.p.y)/rig.ArmScale;
                if(down>.18f && down<.40f && Figure.ArmShare(node.weight)==0)
                    flank=Mathf.Max(flank,Mathf.Abs(node.p.x));
            }
            return flank;
        }

        // The amount of room for the fold between the ribs and the socket,
        // expressed as a fraction of the upper arm radius.
        internal float AxillaClearance()=>Smooth(0,.040f*rig.ArmGirth,rig.Bind[8].x-FlankWidth());

        // Post-shoulder arm refinement strictly on arm-weighted vertices
        // (ArmShare > 0). Runs after Axilla/RefineYoke/RelaxShoulder(Hang) so
        // non-arm trunk vertices >6cm from the arm stay 0.000mm unchanged,
        // while eliminating the anterior shoulder step, separating muscular vs
        // full/soft arms, and giving long thin forearms natural teardrop taper.
        void RefineArmContour()
        {
            float bmi=d.Mass/(d.Height*d.Height);
            float fatIdx=Smooth(21f,34f,bmi-3.5f*(d.Muscle-.45f));
            float muscIdx=Smooth(.40f,.92f,d.Muscle)*(1f-.55f*Smooth(27f,35f,bmi));
            // 1. Sculpt upper arm and forearm strictly in arm-length-normalized pattern y
            //    on free arm vertices (ArmL/ArmR, ArmShare > 0.5).
            const float low=0.895f,high=1.39f,step=.01f;
            int bins=Mathf.RoundToInt((high-low)/step)+1;
            var used=new bool[nodes.Count];
            foreach(var f in skin){used[f.a]=used[f.b]=used[f.c]=true;}
            for(int side=-1;side<=1;side+=2){
                var part=side<0?Region.ArmL:Region.ArmR;
                var members=new System.Collections.Generic.List<int>();
                for(int k=0;k<nodes.Count;k++){
                    var v=nodes[k];
                    if(!used[k] || v.source>=0 || v.part!=part)continue;
                    if(Figure.ArmShare(v.weight)<.5f)continue;
                    members.Add(k);
                }
                if(members.Count==0)continue;
                var centre=new Vector2[bins];var width=new float[bins];var depth=new float[bins];
                var found=new bool[bins];
                for(int b=0;b<bins;b++){
                    float y=low+b*step;
                    float y0=float.MaxValue,y1=float.MinValue,z0=float.MaxValue,z1=float.MinValue;
                    foreach(int k in members){
                        var v=nodes[k];
                        if(Mathf.Abs(v.pattern.y-y)>.016f)continue;
                        y0=Mathf.Min(y0,v.p.y);y1=Mathf.Max(y1,v.p.y);
                        z0=Mathf.Min(z0,v.p.z);z1=Mathf.Max(z1,v.p.z);
                    }
                    if(y1<y0)continue;
                    found[b]=true;
                    centre[b]=new Vector2(.5f*(y0+y1),.5f*(z0+z1));
                    width[b]=y1-y0;depth[b]=Mathf.Max(z1-z0,1e-4f);
                }
                for(int b=0;b<bins;b++)if(!found[b]){
                    int n=b;while(n<bins && !found[n])n++;
                    int m=b;while(m>=0 && !found[m])m--;
                    int src=n<bins?n:m;if(src<0)break;
                    centre[b]=centre[src];width[b]=width[src];depth[b]=depth[src];
                }
                for(int pass=0;pass<3;pass++){
                    var c2=(Vector2[])centre.Clone();var w2=(float[])width.Clone();var d2=(float[])depth.Clone();
                    for(int b=0;b<bins;b++){
                        Vector2 cs=Vector2.zero;float ws=0,ds=0,ts=0;
                        for(int o=-2;o<=2;o++){
                            int j=Mathf.Clamp(b+o,0,bins-1);float t=3-Mathf.Abs(o);
                            cs+=t*c2[j];ws+=t*w2[j];ds+=t*d2[j];ts+=t;
                        }
                        centre[b]=cs/ts;width[b]=ws/ts;depth[b]=ds/ts;
                    }
                }
                foreach(int k in members){
                    var v=nodes[k];
                    float y=v.pattern.y;
                    if(y<low || y>high)continue;
                    float t=(y-low)/step;
                    int b=Mathf.Min(bins-2,Mathf.FloorToInt(t));t-=b;
                    var c=Vector2.Lerp(centre[b],centre[b+1],t);
                    float half=.5f*Mathf.Lerp(width[b],width[b+1],t);
                    float halfD=.5f*Mathf.Lerp(depth[b],depth[b+1],t);
                    float lateral=v.p.y-c.x,front=v.p.z-c.y;
                    float latN=lateral/Mathf.Max(half,1e-4f);
                    float frontN=front/Mathf.Max(halfD,1e-4f);

                    float env=Smooth(low,low+.035f,y)*Smooth(high,high-.055f,y);
                    float deltCap=Bell(y-1.355f,.045f)*Smooth(1.29f,1.34f,y)*Smooth(-.2f,.8f,latN);
                    float deltInsert=Bell(y-1.300f,.032f)*Smooth(.15f,.75f,latN);
                    float biceps=Bell(y-1.235f,.055f)*Smooth(.05f,.85f,frontN);
                    float triceps=Bell(y-1.255f,.058f)*Smooth(.05f,.85f,-frontN);
                    float softUpper=Bell(y-1.260f,.085f);
                    float elbowZone=Bell(y-1.140f,.048f);
                    // Broad, graceful teardrop forearm swell (y~1.062, width 0.072) — never pointy.
                    float foreBelly=Bell(y-1.062f,.072f)*Smooth(.915f,1.01f,y)*Smooth(1.165f,1.095f,y);
                    float brachio=foreBelly*Smooth(-.2f,.8f,frontN)*Smooth(-.3f,.7f,latN);
                    float distalTaper=Bell(y-.940f,.045f)*Smooth(.898f,.925f,y)*Smooth(1.035f,.970f,y);
                    float leanFemaleElbow=d.Sex*(1f-.75f*fatIdx)*elbowZone;

                    float latScale=1f+env*(
                        muscIdx*(.045f*deltCap-.016f*deltInsert+.034f*biceps+.028f*triceps+.028f*foreBelly+.014f*brachio-.024f*distalTaper)
                        +fatIdx*(.028f*softUpper+.020f*elbowZone+.010f*foreBelly)
                        +(1f-fatIdx)*(.038f*foreBelly+.014f*brachio-.018f*distalTaper)
                        +.095f*leanFemaleElbow);

                    float frontScale=1f+env*(
                        muscIdx*(.032f*deltCap+.060f*biceps+.052f*triceps+.028f*foreBelly+.012f*brachio-.020f*distalTaper)
                        +fatIdx*(.052f*softUpper*Smooth(-.1f,.8f,-frontN)+.022f*softUpper+.018f*elbowZone+.012f*foreBelly)
                        +(1f-fatIdx)*(.036f*foreBelly+.012f*brachio-.015f*distalTaper)
                        +.080f*leanFemaleElbow);

                    v.p.y=c.x+lateral*latScale;
                    v.p.z=c.y+front*frontScale;
                    nodes[k]=v;
                }
            }

            // 2. Smooth the hanging shoulder/deltoid transition directly in the
            //    hanging pose on arm-weighted vertices only (ArmShare > 0.02),
            //    keeping all trunk vertices (ArmShare == 0) pinned identically.
            var posed=new Vector3[nodes.Count];
            var zone=new float[nodes.Count];
            var active=new System.Collections.Generic.List<int>();
            for(int k=0;k<nodes.Count;k++){
                var v=nodes[k];
                float aw=Figure.ArmShare(v.weight);
                posed[k]=aw>0?Hang(k,v.p+down[k],out _):v.p+down[k];
                if(!used[k] || v.source>=0 || aw<=.02f)continue;
                int side=v.p.x<0?-1:1;
                var pivot=rig.Bind[side<0?5:8];
                float dx=side*(posed[k].x-pivot.x);
                float dy=posed[k].y-pivot.y;
                float z=Smooth(.02f,.22f,aw)
                    *Smooth(-.055f,.015f,dx)*Smooth(.13f,.055f,dx)
                    *Smooth(-.14f,-.05f,dy)*Smooth(.085f,.035f,dy);
                if(z>0){zone[k]=z;active.Add(k);}
            }
            if(active.Count==0)return;
            var links=new System.Collections.Generic.Dictionary<int,System.Collections.Generic.List<int>>();
            void Link(int a,int b){
                if(zone[a]<=0)return;
                if(!links.TryGetValue(a,out var l))links[a]=l=new System.Collections.Generic.List<int>(8);
                if(!l.Contains(b))l.Add(b);
            }
            foreach(var f in skin){
                Link(f.a,f.b);Link(f.a,f.c);Link(f.b,f.a);Link(f.b,f.c);Link(f.c,f.a);Link(f.c,f.b);
            }
            var startPos=(Vector3[])posed.Clone();
            var next=new Vector3[active.Count];
            for(int pass=0;pass<6;pass++){
                for(int i=0;i<active.Count;i++){
                    int k=active[i];
                    if(!links.TryGetValue(k,out var l) || l.Count==0){next[i]=posed[k];continue;}
                    var c=Vector3.zero;
                    foreach(int j in l)c+=posed[j];
                    c/=l.Count;
                    next[i]=Vector3.Lerp(posed[k],c,.42f*zone[k]);
                }
                for(int i=0;i<active.Count;i++)posed[active[i]]=next[i];
            }
            float opening=AxillaClearance();
            foreach(int k in active){
                var delta=posed[k]-startPos[k];
                // Round the turn from the axillary roof onto the inner arm.
                // Limit it to an open hollow in the hanging pose. Pin the
                // rib wall, the outside of the arm and the shaft below it.
                int side=nodes[k].p.x<0?-1:1;
                float g=rig.ArmGirth;
                var p=(posed[k]-rig.Bind[side<0?5:8])/g;
                float inset=-side*p.x;
                float pocket=Smooth(.008f,.018f,inset)*Smooth(.065f,.046f,inset)
                    *Smooth(-.074f,-.105f,p.y)*Smooth(-.177f,-.135f,p.y)
                    *Smooth(.100f,.060f,Mathf.Abs(p.z));
                float share=Figure.ArmShare(nodes[k].weight);
                float roll=Smooth(.52f,.82f,share);
                float fold=Smooth(.08f,.25f,share)*Smooth(.70f,.31f,share);
                // The anterior fold rises onto the chest. The posterior
                // fold hangs lower and turns farther round the upper arm.
                float front=Smooth(.004f,.021f,p.z);
                float back=Smooth(-.006f,-.028f,p.z)*Smooth(.06f,.52f,share);
                float drape=Smooth(1,.94f,share)*(.003f*roll+.006f*back);
                float outward=.0045f*roll*Smooth(.016f,.026f,inset)
                    +.0036f*fold*(1-front)*Smooth(.046f,.015f,Mathf.Abs(p.z));
                float lift=.003f*fold*front-drape;
                delta+=g*opening*pocket*new Vector3(side*outward,lift,0);
                if(delta.sqrMagnitude<1e-12f)continue;
                Hang(k,nodes[k].p+down[k],out var blend);
                down[k]+=blend.inverse.MultiplyVector(delta);
            }
        }

        // Posed position and blended skinning matrix of a skin node in the
        // hanging stance. Near the shoulder the arm chain turns as one.
        Vector3 Hang(int k,Vector3 r,out Matrix4x4 m)
        {
            var v=nodes[k];
            var mm=Matrix4x4.zero;var p=Vector3.zero;
            void Add(int bone,float w){
                if(w<=0)return;
                int arm=BodyRig.ArmSide(bone);
                if(arm!=0){
                    var t=Matrix4x4.Rotate(Hanging(arm));var pivot=rig.Bind[arm<0?5:8];
                    p+=w*(pivot+t.MultiplyVector(r-pivot));
                    for(int a=0;a<3;a++)for(int b=0;b<3;b++)mm[a,b]+=w*t[a,b];
                }else{
                    p+=w*r;
                    for(int a=0;a<3;a++)mm[a,a]+=w;
                }
            }
            Add(v.weight.boneIndex0,v.weight.weight0);Add(v.weight.boneIndex1,v.weight.weight1);
            mm[3,3]=1;m=mm;
            return p;
        }

        // The skin of the axilla folds over itself when the arm drops from the
        // T: the folds poke out between the arm and the chest as a light flap.
        // Relax that skin in the hanging pose, then carry it back to rest.
        void Axilla()
        {
            var asset=Anatomy.data;
            var zone=new float[nodes.Count];
            var posed=new Vector3[nodes.Count];
            var blend=new Matrix4x4[nodes.Count];
            var members=new System.Collections.Generic.List<int>();
            for(int i=0;i<asset.count;i++){
                int k=native[asset.source[i]];
                var v=nodes[k];
                int side=v.p.x<0?-1:1;
                var pivot=rig.Bind[side<0?5:8];
                posed[k]=Hang(k,v.p+down[k],out blend[k]);
                float y=posed[k].y-pivot.y,lateral=side*(posed[k].x-pivot.x);
                // Continue the front axillary fold into the female chest.
                float low=Mathf.Lerp(-.135f,-.20f,d.Sex*Smooth(-.01f,.04f,v.p.z));
                zone[k]=Smooth(low,-.095f,y)*Smooth(.012f,-.025f,y)*Smooth(-.10f,-.06f,lateral)*Smooth(.035f,.005f,lateral);
                if(zone[k]>0)members.Add(k);
            }
            if(members.Count==0)return;
            var links=new System.Collections.Generic.Dictionary<int,System.Collections.Generic.List<int>>();
            void Link(int a,int b){
                if(zone[a]<=0)return;
                if(!links.TryGetValue(a,out var l))links[a]=l=new System.Collections.Generic.List<int>(8);
                if(!l.Contains(b))l.Add(b);
            }
            foreach(var f in skin){
                Link(f.a,f.b);Link(f.a,f.c);Link(f.b,f.a);Link(f.b,f.c);Link(f.c,f.a);Link(f.c,f.b);
            }
            var next=new Vector3[members.Count];
            for(int pass=0;pass<14;pass++){
                for(int i=0;i<members.Count;i++){
                    int k=members[i];var c=Vector3.zero;
                    if(!links.TryGetValue(k,out var l) || l.Count==0){next[i]=posed[k];continue;}
                    foreach(int j in l)c+=posed[j];
                    c/=l.Count;
                    next[i]=Vector3.Lerp(posed[k],c,.55f*zone[k]);
                }
                for(int i=0;i<members.Count;i++)posed[members[i]]=next[i];
            }
            foreach(int k in members){
                var v=nodes[k];
                int side=v.p.x<0?-1:1;
                var pivot=rig.Bind[side<0?5:8];
                // Rest point that the hanging pose carries to the relaxed one.
                Hang(k,pivot,out var m);
                var origin=Hang(k,Vector3.zero,out _);
                // p = origin + M r for the blended affine map; invert it.
                down[k]=m.inverse.MultiplyVector(posed[k]-origin)-v.p;
            }
        }

        // Skinning turns a normal with the blended matrix, not its inverse
        // transpose. Give each moved vertex the rest normal that the hanging
        // pose turns into the normal of the corrected, posed surface.
        internal Vector3[] downNormal;
        void FinishShoulderTargets()
        {
            downNormal=new Vector3[nodes.Count];
            var posed=new Vector3[nodes.Count];
            var blend=new Matrix4x4[nodes.Count];
            var touched=new bool[nodes.Count];
            for(int k=0;k<nodes.Count;k++){
                var v=nodes[k];
                if(Figure.ArmShare(v.weight)>0)posed[k]=Hang(k,v.p+down[k],out blend[k]);
                else{posed[k]=v.p+down[k];blend[k]=Matrix4x4.identity;}
            }
            var sum=new Vector3[nodes.Count];
            foreach(var f in skin){
                bool moved=down[f.a].sqrMagnitude>0 || down[f.b].sqrMagnitude>0 || down[f.c].sqrMagnitude>0;
                if(moved)touched[f.a]=touched[f.b]=touched[f.c]=true;
                var n=Vector3.Cross(posed[f.b]-posed[f.a],posed[f.c]-posed[f.a]);
                sum[f.a]+=n;sum[f.b]+=n;sum[f.c]+=n;
            }
            for(int k=0;k<nodes.Count;k++){
                if(!touched[k] || sum[k].sqrMagnitude==0)continue;
                downNormal[k]=blend[k].inverse.MultiplyVector(sum[k].normalized).normalized;
            }
            if(!Figure.UseAssetHead)return;
            // Keep the hanging, raised and forward targets fixed when
            // redistributing the residual turn in the spread surface.
            // Run last so even round-off in the spread offsets cannot
            // propagate through the hanging pose's neighbour iterations.
            var rest=posed;
            var used=touched;
            System.Array.Clear(used,0,used.Length);
            foreach(var f in skin)used[f.a]=used[f.b]=used[f.c]=true;
            var armNodes=new System.Collections.Generic.List<int>();
            for(int i=0;i<nodes.Count;i++){
                rest[i]=nodes[i].p;
                if(used[i] && nodes[i].source<0 && Figure.ArmShare(nodes[i].weight)>0)armNodes.Add(i);
            }
            FairPosteriorShoulder(rest,armNodes,sum,(i,shift)=>{
                var v=nodes[i];
                v.p+=shift;
                nodes[i]=v;
                down[i]-=shift;
                raised[i]-=shift;
                forward[i]-=shift;
            });
        }
    }
}
