using System;
using System.Collections.Generic;
using UnityEngine;

namespace PapaNov.Humagen
{
    internal sealed partial class BodySurface
    {
        // HM08 has very long edges across the top of the shoulders. Refine
        // just the skin. Make one vertex per edge, including where only
        // part of a triangle falls in the patch. Leave both borders fixed.
        void RefineYoke()
        {
            var edge=new Dictionary<(int,int),int>();
            var active=new Dictionary<int,float>();
            var relaxed=new Dictionary<int,Vector3>();
            var posed=new Dictionary<int,Vector3>();
            // A continuous coordinate along the chain (shoulder -1,
            // chest 0, neck 1, skull 2) keeps the two-influence limit.
            var chain=new Dictionary<int,Vector3>();
            static float LinkAt(int bone)=>bone==3?1:bone==4?2:BodyRig.ArmSide(bone)!=0?-1:0;
            float reach=rig.Bind[8].x;
            // On a short neck the shoulder rises inside the smoothing band.
            // Include the next scapular row or the last active edge kinks.
            float bottom=Mathf.Min(rig.ShoulderY-.014f,rig.HeadY-.150f);
            foreach(var f in skin){
                void Select(int i){
                    var v=nodes[i];
                    if(v.p.y<bottom || Mathf.Abs(v.p.x)>reach+.10f || relaxed.ContainsKey(i))return;
                    var p=Hang(i,v.p+down[i],out _);
                    relaxed[i]=v.p;posed[i]=p;
                    var b=v.weight;
                    chain[i]=Vector3.right*(LinkAt(b.boneIndex0)*b.weight0+LinkAt(b.boneIndex1)*b.weight1);
                    float h=p.y-rig.HeadY;
                    float w=Smooth(-.156f,-.105f,h)*Smooth(-.047f,-.074f,h)
                        *Smooth(.092f,.038f,Mathf.Abs(v.p.x)-reach);
                    if(w>0)active.Add(i,w);
                }
                Select(f.a);Select(f.b);Select(f.c);
            }
            // Interpolate the shoulder in both poses independently. Blending
            // the offsets directly would shorten the hanging deltoid.
            int Mid(int a,int b){
                if(!active.TryGetValue(a,out float wa) || !active.TryGetValue(b,out float wb))return -1;
                var key=(Math.Min(a,b),Math.Max(a,b));
                if(edge.TryGetValue(key,out int k))return k;
                k=nodes.Count;edge[key]=k;
                active[k]=.5f*(wa+wb);
                var u=nodes[a];var v=nodes[b];
                u.p=relaxed[k]=.5f*(u.p+v.p);
                posed[k]=.5f*(posed[a]+posed[b]);
                u.pattern=.5f*(u.pattern+v.pattern);u.source=-1;
                chain[k]=.5f*(chain[a]+chain[b]);
                nodes.Add(u);
                return k;
            }
            int faces=skin.Count;
            for(int i=0;i<faces;i++){
                var f=skin[i];
                int a=f.a,b=f.b,c=f.c;
                int x=Mid(a,b),y=Mid(b,c),z=Mid(c,a);
                if(x<0 && y<0 && z<0)continue;
                void Add(int a1,int b1,int c1){
                    var g=f;g.a=a1;g.b=b1;g.c=c1;
                    skin.Add(g);bands.Add(bands[i]);
                }
                // Two marked edges imply three selected corners.
                if(x>=0 && y>=0 && z>=0){
                    Add(b,y,x);Add(c,z,y);Add(x,y,z);
                    f.a=a;f.b=x;f.c=z;
                }else{
                    if(y>=0)(a,b,c,x)=(b,c,a,y);
                    if(z>=0)(a,b,c,x)=(c,a,b,z);
                    Add(x,b,c);
                    f.a=a;f.b=x;f.c=c;
                }
                skin[i]=f;
            }
            var links=new List<(int,int,int)>();
            foreach(var f in skin){
                void Link(int i,int b,int c){
                    if(active.ContainsKey(i) && relaxed.ContainsKey(b) && relaxed.ContainsKey(c))links.Add((i,b,c));
                }
                Link(f.a,f.b,f.c);Link(f.b,f.c,f.a);Link(f.c,f.a,f.b);
            }
            var sum=new Dictionary<int,Vector4>();
            void Fair(Dictionary<int,Vector3> point){
                for(int pass=0;pass<3;pass++){
                    sum.Clear();
                    foreach(var (i,b,c) in links){
                        sum.TryGetValue(i,out var s);
                        Vector4 delta=point[b]+point[c];delta.w=2;
                        sum[i]=s+delta;
                    }
                    foreach(var e in sum){
                        int i=e.Key;
                        point[i]=Vector3.Lerp(point[i],(Vector3)e.Value/e.Value.w,active[i]*.48f);
                    }
                }
            }
            Fair(relaxed);Fair(posed);Fair(chain);
            Array.Resize(ref down,nodes.Count);
            foreach(int i in active.Keys){
                var v=nodes[i];v.p=relaxed[i];
                float t=chain[i].x;
                v.weight=t<0?Pair(2,v.p.x<0?5:8,-t):t<1?Pair(2,3,t):Pair(3,4,t-1);
                nodes[i]=v;
                var delta=posed[i]-Hang(i,v.p,out var blend);
                down[i]=delta.sqrMagnitude>1e-12f?blend.inverse.MultiplyVector(delta):Vector3.zero;
            }
        }
    }
}
