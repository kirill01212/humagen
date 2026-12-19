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
            if(Figure.UseAssetHead){RefineYoke();Proportions();}
            DownNormals();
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
        void DownNormals()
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
        }
    }
}
