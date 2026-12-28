using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace PapaNov.Humagen
{
    internal sealed partial class BodySurface
    {
        // The four forms share the HM08 vertex ids and edge flow. The
        // imported head and the grip keep their own vertices and UV charts.
        sealed class Anatomy
        {
            internal readonly int count;
            internal readonly ushort[] source,pairs;
            internal readonly byte[] zone;
            internal readonly ushort[][] rings=new ushort[12][];
            internal readonly float[] influence;
            internal readonly Vector3[][] pose=new Vector3[4][];
            internal readonly float[][] follow=new float[4][],thigh=new float[4][];
            internal static readonly Anatomy data=new Anatomy();

            Anatomy()
            {
                var raw=Resources.Load<TextAsset>("Humagen/Physique").bytes;
                int offset=0;
                T[] Read<T>(int n) where T:struct
                {
                    var array=new T[n];
                    var bytes=MemoryMarshal.AsBytes(array.AsSpan());
                    raw.AsSpan(offset,bytes.Length).CopyTo(bytes);
                    offset+=bytes.Length;
                    return array;
                }
                var header=Read<int>(3);
                count=header[0];
                source=Read<ushort>(count+header[1]);
                pairs=Read<ushort>(header[2]*2);
                influence=Read<float>(header[2]);
                for(int i=0;i<4;i++){
                    pose[i]=Read<Vector3>(source.Length);
                    follow[i]=Read<float>(count);
                    thigh[i]=Read<float>(count);
                }
                zone=Read<byte>(BodyHuman.Data.quads.Length/4);
                for(int i=0;i<rings.Length;i++)rings[i]=Read<ushort>(Read<ushort>(1)[0]);
                if(offset!=raw.Length)throw new FormatException("Physique export length");
            }
        }

        // Retarget each profile before interpolating it. An interpolated
        // shoulder, knee or wrist stays centred on the live rig even if
        // the player changes only leg length or arm circumference.
        readonly struct Grade
        {
            readonly BodyRig source,target;
            readonly float hip,belt,ribs,shoulder,upper,lower,limb,foot,neck,hand;
            internal Grade(BodyRig from,BodyRig to)
            {
                source=from;target=to;
                hip=to.HipScale/from.HipScale;
                belt=to.Dims.Waist/from.Dims.Waist;
                ribs=to.Dims.Chest/from.Dims.Chest;
                shoulder=to.Bind[8].x/from.Bind[8].x;
                upper=to.ArmGirth/from.ArmGirth;
                lower=to.LegGirth/from.LegGirth;
                limb=to.ArmScale/from.ArmScale;
                foot=to.FootScale/from.FootScale;
                neck=to.Dims.NeckWidth/from.Dims.NeckWidth;
                hand=to.Dims.Hand/from.Dims.Hand;
            }
            internal Vector3 Fit(Vector3 p,float humerus)
            {
                float side=p.x<0?-1:1;
                var a=source.Bind[8];var b=target.Bind[8];
                float y=source.PatternY(p.y);
                float girth=Mathf.Lerp(foot,lower,Smooth(.12f,.27f,y));
                float across=Mathf.Lerp(hip,belt,Smooth(.92f,1.08f,y));
                across=Mathf.Lerp(across,ribs,Smooth(1.13f,1.32f,y));
                float scale=Mathf.Lerp(across,shoulder,Smooth(1.32f,1.44f,y));
                float high=Smooth(1.48f,1.55f,y);
                float leg=1-Smooth(.66f,.921f,y);
                var mapped=new Vector3(
                    Mathf.Lerp(p.x*Mathf.Lerp(scale,neck,high),
                        side*target.Bind[14].x+(p.x-side*source.Bind[14].x)*girth,leg),
                    Mathf.Lerp(target.BodyY(y),p.y*foot,1-Smooth(.09f,.23f,y)),
                    p.z*Mathf.Lerp(Mathf.Lerp(across,neck,high),girth,leg));
                if(humerus<=0)return mapped;
                // Blend radial scaling smoothly from ArmGirth on the upper/mid
                // forearm into Dims.Hand at the wrist, matching BodyRig.Map so
                // independent ArmGirth and Hand sliders never step at the cuff.
                float armY=1.44f-(Mathf.Abs(p.x)-a.x)/source.ArmScale;
                float radial=Mathf.Lerp(hand,upper,Smooth(.88f,1.08f,armY));
                var arm=new Vector3(side*b.x+(p.x-side*a.x)*limb,b.y+(p.y-a.y)*radial,p.z*radial);
                return Vector3.Lerp(mapped,arm,humerus);
            }
        }

        // Physique was exported in the original pattern space. Only the
        // destination of Grade should contain the cervical correction.
        static readonly BodyRig[] forms={
            BodyRig.Registration(Build.Resolve(CharBuilds.Get(1))),BodyRig.Registration(Build.Resolve(CharBuilds.Get(2))),
            BodyRig.Registration(Build.Resolve(CharBuilds.Get(3))),BodyRig.Registration(Build.Resolve(CharBuilds.Get(4)))};
        int[] native;
        readonly List<Panel> skin=new List<Panel>(11800);

        void Register()
        {
            var asset=Anatomy.data;
            float bmi=d.Mass/(d.Height*d.Height);
            float lean=Mathf.InverseLerp(80/1.78f/1.78f,70/1.94f/1.94f,bmi);
            float slim=Mathf.InverseLerp(82/1.56f/1.56f,58/1.64f/1.64f,bmi);
            var blends=new[]{(1-d.Sex)*(1-lean),(1-d.Sex)*lean,d.Sex*(1-slim),d.Sex*slim};
            var offset=new Vector3[asset.source.Length-asset.count];
            native=(int[])lookup.Clone();
            var fitted=new Vector3[asset.source.Length];
            var arm=new float[asset.count];var thigh=new float[asset.count];
            for(int k=0;k<4;k++){
                if(blends[k]==0)continue;
                var grade=new Grade(forms[k],rig);
                for(int i=0;i<fitted.Length;i++){
                    float w=i<asset.count?asset.follow[k][i]:
                        nodes[lookup[asset.source[i]]].part==Region.Head?0:1;
                    var p=asset.pose[k][i];
                    fitted[i]+=grade.Fit(p,w)*blends[k];
                    if(i<arm.Length){
                        arm[i]+=w*blends[k];thigh[i]+=asset.thigh[k][i]*blends[k];
                    }
                }
            }
            for(int i=0;i<offset.Length;i++){
                int j=i+asset.count;
                offset[i]=nodes[lookup[asset.source[j]]].p-fitted[j];
            }
            for(int i=0;i<asset.count;i++)native[asset.source[i]]=i;
            // Distribute the residual at the neck and radius over a band
            // of neighbouring vertices using the original mesh Laplacian.
            for(int i=0;i<asset.influence.Length;i++)
                fitted[native[asset.pairs[2*i]]]+=offset[asset.pairs[2*i+1]]*asset.influence[i];

            for(int i=0;i<asset.count;i++){
                int id=asset.source[i];
                var p=fitted[i];
                bool left=p.x<0;
                var q=p;q.y=rig.PatternY(p.y);
                q.x/=rig.HipScale;
                Region r=q.y<.124f?(left?Region.FootL:Region.FootR):
                    q.y<.90f?(left?Region.LegL:Region.LegR):q.y>1.504f?Region.Neck:Region.Trunk;
                // Trace shoulder weights in the registration below the rib cage
                // would bind a few hip vertices to the chest during a squat.
                float w=q.y<1.10f?0:arm[i];
                int bone=left?5:8;
                if(w>.5f){
                    r=left?Region.ArmL:Region.ArmR;
                    q.y=1.44f-(Mathf.Abs(p.x)-rig.Bind[8].x)/rig.ArmScale;
                    q.x=(left?-1:1)*(.195f+(p.y-rig.ShoulderY)/rig.ArmGirth);
                    q.z/=rig.ArmGirth;
                }
                var bind=w>.001f && w<.999f?Pair(2,bone,w):Binding(r,q);
                if(w==0 && q.y>.63f && q.y<1.01f){
                    int hip=left?11:14;
                    float driver=bind.boneIndex0==hip?bind.weight0:bind.boneIndex1==hip?bind.weight1:0;
                    float follow=Mathf.Lerp(driver,thigh[i],.89f*Smooth(.63f,.716f,q.y)*Smooth(1.01f,.947f,q.y));
                    float high=Smooth(.055f,.097f,Mathf.Abs(q.x))*Smooth(.702f,.773f,q.y)*Smooth(.991f,.915f,q.y);
                    follow=Mathf.Lerp(follow,driver,high);
                    bind=Pair(0,hip,follow*Mathf.Lerp(1,Smooth(.001f,.025f,Mathf.Abs(q.x)),Smooth(.712f,.847f,q.y)));
                }
                // The medial calf widens outwards below the knee. Leave
                // space for the posterior thigh in a full knee bend.
                if(r==Region.LegL || r==Region.LegR){
                    float pad=Smooth(1.018f,1.18f,d.LegGirth)*Smooth(.120f,.045f,Mathf.Abs(q.x))
                        *Bell(q.y-.390f,.093f);
                    p.z+=.016f*pad*Smooth(.004f,-.033f,p.z);
                    p.x+=(left?-.018f:.018f)*pad;
                }
                native[id]=nodes.Count;
                nodes.Add(new Node{part=r,p=p,pattern=q,weight=bind,source=-1});
            }
            var faces=BodyHuman.Data.quads;
            int start=panels.Count;
            for(int k=0;k<faces.Length;k+=4){
                int i=faces[k],j=faces[k+1],u=faces[k+2],v=faces[k+3];
                if(asset.zone[k/4]==255)continue;
                // Under the generated head the skin ends at the HM08 loop.
                if(Figure.UseAssetHead && (AboveLoop(native[i])||AboveLoop(native[j])||AboveLoop(native[u])||AboveLoop(native[v])))continue;
                bands.Add(asset.zone[k/4]);bands.Add(asset.zone[k/4]);
                int a=native[i],b=native[j],c=native[u],e=native[v];
                var first=nodes[a].part==Region.Head?nodes[c]:nodes[a];
                float height=(nodes[a].pattern.y+nodes[b].pattern.y+nodes[c].pattern.y+nodes[e].pattern.y)*.25f;
                var region=first.part==Region.Head?Region.Neck:first.part;
                // At an elbow in the HM08 boundary three corners may lie
                // along one section. Connect the middle one to the interior
                // so neither triangle can collapse into a horizontal sliver.
                bool A=nodes[a].part==Region.Head,B=nodes[b].part==Region.Head;
                bool C=nodes[c].part==Region.Head,E=nodes[e].part==Region.Head;
                if(Figure.UseAssetHead && A!=C && B==E){
                    Tri(a,b,c,region,height);Tri(a,c,e,region,height);
                }else if(Figure.UseAssetHead && B!=E && A==C){
                    Tri(a,b,e,region,height);Tri(b,c,e,region,height);
                }else Quad(a,b,c,e,region,height);
            }
            for(int j=start;j<panels.Count;j++)skin.Add(panels[j]);
            panels.RemoveRange(start,panels.Count-start);
            Throat();
            ThroatBridge();
        }

        // The head edge is fixed. Fair only the lower side of the
        // join so the two registration frames have a common tangent.
        void Throat()
        {
            if(Figure.UseAssetHead){HeadThroat();return;}
            var blend=new Dictionary<int,float>();
            var linked=new List<(int,int,int)>();
            foreach(var f in skin){
                void Link(int i,int b,int c){
                    var v=nodes[i];
                    if(v.source>=0 || v.pattern.y<1.452f)return;
                    var p=v.p;
                    var axis=new Vector3(p.x,0,p.z+.004f);
                    float r=axis.magnitude;
                    if(r>.128f || r<.01f)return;
                    if(!blend.ContainsKey(i)){
                        float amount=Smooth(1.452f,1.521f,v.pattern.y)*Smooth(.128f,.067f,r);
                        blend.Add(i,amount);
                        float taper=Smooth(1.468f,1.538f,v.pattern.y)*Smooth(.12f,.06f,r);
                        v.p+=axis*((.058f*d.NeckWidth/r-1)*taper);
                        nodes[i]=v;
                    }
                    linked.Add((i,b,c));
                }
                if(f.height<1.42f)continue;
                Link(f.a,f.b,f.c);Link(f.b,f.c,f.a);Link(f.c,f.a,f.b);
            }
            var sum=new Dictionary<int,Vector4>();
            for(int j=0;j<6;j++){
                sum.Clear();
                foreach(var (a,b,c) in linked){
                    sum.TryGetValue(a,out var p);
                    Vector4 delta=nodes[b].p+nodes[c].p;
                    delta.w=2;sum[a]=p+delta;
                }
                foreach(var entry in sum){
                    int i=entry.Key;
                    var v=nodes[i];
                    v.p=Vector3.Lerp(v.p,(Vector3)entry.Value/entry.Value.w,.53f*blend[i]);
                    nodes[i]=v;
                }
            }
        }

        // Only contact bands switch to the coarser, sewn fit. Boundaries
        // are actual edge loops on the source body, shared by all sizes.
        readonly int[,][] calf=new int[2,2][];
        readonly List<byte> bands=new List<byte>(11800);

        internal List<Panel> Cut(Wardrobe.Outfit outfit)
        {
            bool upper=false,shorts=false,shoes=false;
            int sleeve=16;
            foreach(var g in outfit.items){
                if(!g.pattern)continue;
                switch(g.slot){
                    case Slot.Shirt:case Slot.Jacket:
                        upper=true;
                        sleeve=Math.Min(sleeve,(g.parts&GarmentParts.Long)!=0?0:
                            (g.parts&GarmentParts.Polo)!=0?8:11);
                        break;
                    case Slot.Vest:upper=true;break;
                    case Slot.Trousers:shorts=true;break;
                    case Slot.Shoes:shoes=true;break;
                }
            }
            if(!upper && !shorts && !shoes)return skin;
            var compressed=new[]{shoes,false,shorts,upper,upper&&sleeve==0,
                upper&&sleeve<=8,upper&&sleeve<=11,upper||shorts};
            var result=new List<Panel>(9000);
            for(int j=0;j<skin.Count;j++)
                if(!compressed[bands[j]])result.Add(skin[j]);

            float cuff=map[2].y[sleeve];
            for(int i=0;i<panels.Count;i++){
                if(i==trunkEnd)i=joinStart;
                var f=panels[i];
                float y=f.height;
                bool include=f.part switch{
                    Region.Neck=>upper,
                    Region.Trunk=>upper && y>.966f || shorts && y<1.078f,
                    Region.FootL or Region.FootR=>shoes,
                    Region.LegL or Region.LegR=>shorts && y>.54f || shoes && y<.17f,
                    _=>upper && y>cuff
                };
                if(include)result.Add(f);
            }
            if(upper!=shorts)Stitch(upper?4:5,tor[upper?2:9],upper,Region.Trunk);
            for(int side=0;side<=1;side++){
                var leg=side==0?Region.LegL:Region.LegR;
                if(shoes)Stitch(side,calf[side,0],false,leg);
                if(shorts)Stitch(2+side,calf[side,1],true,leg);
                if(upper && sleeve!=0){
                    var ring=new int[20];
                    for(int j=0;j<20;j++)ring[j]=arms[side,sleeve,j];
                    Stitch((sleeve==8?6:sleeve==11?8:10)+side,ring,true,side==0?Region.ArmL:Region.ArmR);
                }
            }
            return result;

            // Both contours run in the winding of the lower panel's
            // upper edge. Minimise seam length over the entire strip.
            void Stitch(int id,int[] pattern,bool upperEdge,Region part)
            {
                var src=Anatomy.data.rings[id];
                int n=src.Length,m=pattern.Length;
                int start=0;
                float best=float.PositiveInfinity;
                for(int i=0;i<n;i++){
                    float distance=(nodes[native[src[i]]].p-nodes[pattern[0]].p).sqrMagnitude;
                    if(distance<best){best=distance;start=i;}
                }
                int Body(int i)=>native[src[(i+start)%n]];
                void Bridge(int a,int b,int c){
                    result.Add(new Panel{a=a,b=upperEdge?b:c,c=upperEdge?c:b,part=part,
                        height=(nodes[a].pattern.y+nodes[b].pattern.y+nodes[c].pattern.y)/3});
                }
                // A locally short diagonal can consume the whole contour
                // opposite a sparse row near the elbow. Find the minimum
                // cost monotone path on the product of the two loops.
                int stride=m+1;
                var cost=new float[(n+1)*stride];
                for(int i=n;i>=0;i--)
                for(int j=m;j>=0;j--){
                    if(i==n && j==m)continue;
                    int at=i*stride+j;
                    float a=i<n?cost[at+stride]:float.PositiveInfinity;
                    float b=j<m?cost[at+1]:float.PositiveInfinity;
                    var delta=nodes[Body(i)].p-nodes[pattern[j%m]].p;
                    cost[at]=Mathf.Min(a,b)+delta.sqrMagnitude;
                }
                int lo=0,hi=0;
                while(lo<n || hi<m){
                    int a=Body(lo),b=pattern[hi%m],at=lo*stride+hi;
                    if(lo<n && (hi==m || cost[at+stride]<cost[at+1])){
                        Bridge(a,b,Body(++lo));
                    }else{
                        Bridge(a,b,pattern[++hi%m]);
                    }
                }
            }
        }
    }
}
