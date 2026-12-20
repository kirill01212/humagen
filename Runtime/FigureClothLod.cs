using System;
using System.Collections.Generic;
using UnityEngine;

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        internal sealed partial class Tailor
        {
            const float PanelErrorScale = 2.1f;

            // Work on the stitching pattern, not a finished skinned mesh.
            // A contraction takes its lining vertex with it. This leaves a
            // closed rim, and retains authored UVs and the two joint weights.
            sealed class Decimator
            {
                struct Corner
                {
                    internal int a,b,c;
                }
                readonly List<int>[] fan;
                readonly List<Corner> faces=new List<Corner>();
                readonly Vector3[] p,n;
                readonly float[] limit;
                readonly bool[] locked;
                readonly float[] error;
                readonly int[] rimA,rimB,parent;
                readonly bool[] border;
                readonly List<(float cost,int src,int dst)> choices=new List<(float,int,int)>();
                internal int[] Map=>parent;
                internal int Count;

                public Decimator(Tailor cut,Wardrobe.Piece piece,float errorScale)
                {
                    int len=piece.count/2;
                    limit=new float[len];locked=new bool[len];error=new float[len];
                    p=new Vector3[len];n=new Vector3[len];
                    border=new bool[len];
                    rimA=new int[len];rimB=new int[len];parent=new int[len];
                    fan=new List<int>[len];
                    for(int i=0;i<len;i++){
                        parent[i]=i;
                        fan[i]=new List<int>(8);
                        p[i]=piece.rest[i*2];
                        var band=cut.detail[piece.vertex+i*2];
                        float y=cut.rig.PatternY(p[i].y);
                        n[i]=(p[i]-piece.rest[i*2+1]).normalized;
                        float gauge=Vector3.Distance(p[i],piece.rest[i*2+1]);
                        bool rim=piece.def.slot==Slot.Shoes?p[i].y>.103f:piece.def.slot==Slot.Trousers && y<.65f;
                        locked[i]=rim && gauge<.0013f;
                        limit[i]=rim?.00045f:band.x==0?.00145f:band.x>1?.0042f:Mathf.Min(.0035f,gauge*1.12f);
                        if(band.x>0 && (y>1.286f && band.x==1 || band.x>1 && Mathf.Abs(p[i].x)<cut.rig.Bind[8].x+.125f)){
                            limit[i]=.0005f;
                            if(band.x==1)locked[i]=true;
                        }
                        if(band.x==1 && Mathf.Abs(p[i].x)<.125f && p[i].z>0)limit[i]=.00074f;
                        if(band.z==30)limit[i]=Mathf.Min(limit[i],gauge*1.18f);
                        if(band.z==30 && Mathf.Abs(p[i].x)<.055f && y>.66f && y<.88f)limit[i]=.0004f;
                        if(band.z==22 && p[i].z>0 && Mathf.Abs(p[i].x)<.078f)limit[i]=.00036f;
                        if(band.z==30 && Mathf.Abs(p[i].x)>.107f && y>.69f && y<.82f)limit[i]=.00064f;
                        // A flat panel at rest folds over the front of the
                        // thigh when climbing. Preserve the hip weight rows.
                        if(band.z==30 && p[i].z>.035f && y>.63f && y<.91f)locked[i]=true;
                        if(band.z==31 && !rim)limit[i]=.0025f;
                        if(band.z==24 || band.z==27 || band.z==26)locked[i]=true;
                        if(band.z==29 || band.z==25)limit[i]=.00069f;
                        if(band.x==3){
                            float along=cut.cloth[piece.vertex+2*i].y;
                            if(along<.059f || Mathf.Abs(along-.22f)<.105f)locked[i]=true;
                        }
                        if(band.x==1 && y>1.12f && Mathf.Abs(p[i].x)>.16f)limit[i]=.00051f;
                        // On the last passes a chord across the sleeve can
                        // cut into the forearm when the elbow bends.
                        if(piece.def.slot==Slot.Jacket && errorScale>=PanelErrorScale &&
                           (band.x==2 || band.x==3 || errorScale>PanelErrorScale))locked[i]=true;
                        if(errorScale>1 && !rim)limit[i]=Mathf.Min(limit[i]*errorScale,.0042f);
                    }
                    var t=cut.triangles;
                    for(int j=piece.index;j<piece.index+piece.indices;j+=3){
                        int a=t[j]-piece.vertex,b=t[j+1]-piece.vertex,c=t[j+2]-piece.vertex;
                        if(((a|b|c)&1)==0){
                            a/=2;b/=2;c/=2;
                            fan[a].Add(faces.Count);fan[b].Add(faces.Count);fan[c].Add(faces.Count);
                            faces.Add(new Corner{a=a,b=b,c=c});
                        }else if((a^b)==1 && (a&1)==0){
                            border[a/2]=border[c/2]=true;
                            rimB[a/2]=c/2;rimA[c/2]=a/2;
                        }
                    }
                    Count=len;
                }

                // Resolve UV/smoothing splits to their common anatomical
                // node while testing the vertex links. Keep the two rows at
                // each garment boundary and the parting of the fingers.
                internal Decimator(Tailor cut,int body,int end,out int[] source,out List<int> corners)
                {
                    var weld=new Dictionary<Vector3,int>();
                    source=new int[body];Array.Fill(source,-1);
                    corners=new List<int>();
                    for(int i=0;i<body;i++){
                        int b=cut.weights[i].boneIndex0;
                        if(b<6 || b==8)continue;
                        var pos=cut.vertices[i];
                        if(!weld.TryGetValue(pos,out int v)){
                            weld.Add(pos,v=corners.Count);corners.Add(i);
                        }
                        source[i]=v;
                    }
                    int len=weld.Count;
                    curl=new Vector3[len,4];
                    limit=new float[len];locked=new bool[len];error=new float[len];
                    p=new Vector3[len];n=new Vector3[len];border=new bool[len];
                    rimA=new int[len];rimB=new int[len];parent=new int[len];
                    fan=new List<int>[len];
                    for(int i=0;i<len;i++){
                        int k=corners[i];
                        parent[i]=i;fan[i]=new List<int>(8);
                        p[i]=cut.vertices[k];int b=cut.weights[k].boneIndex0;
                        bool hand=b==7||b==10||b>=17;
                        limit[i]=hand?.0015f:.0042f;
                        if(b>=17)locked[i]=true;
                        if(!hand){
                            float y=cut.rig.PatternY(p[i].y);
                            if(b>=11 && (y>.564f || y<.174f && cut.outfit.Has(Slot.Shoes)))locked[i]=true;
                            if(b>=11 && y<.174f)limit[i]=.0016f;
                        }
                    }
                    for(int j=0;j<end;j+=3){
                        int a=source[cut.triangles[j]],b=source[cut.triangles[j+1]],c=source[cut.triangles[j+2]];
                        if(a<0||b<0||c<0){
                            if(a>=0)locked[a]=true;
                            if(b>=0)locked[b]=true;
                            if(c>=0)locked[c]=true;
                            continue;
                        }
                        fan[a].Add(faces.Count);fan[b].Add(faces.Count);fan[c].Add(faces.Count);
                        faces.Add(new Corner{a=a,b=b,c=c});
                        var norm=Vector3.Cross(p[b]-p[a],p[c]-p[a]);
                        n[a]+=norm;n[b]+=norm;n[c]+=norm;
                    }
                    for(int i=0;i<len;i++){
                        n[i]/=Mathf.Max(n[i].magnitude,1e-15f);
                        if(fan[i].Count<4)locked[i]=true;
                    }
                    Count=len;
                }

                // The curl correctives are fitted in the full finger mesh.
                // A new diagonal may span two phalanges and stretch more
                // than either old edge. Test that diagonal at each key.
                readonly Vector3[,] curl;
                bool Stretch(int a,int b)
                {
                    if(curl==null || curl[a,0].x==0 || curl[b,0].x==0)return false;
                    float span=(p[a]-p[b]).sqrMagnitude*1.147f;
                    for(int i=0;i<4;i++)
                        if((curl[a,i]-curl[b,i]).sqrMagnitude>span)return true;
                    return false;
                }

                void GripKeys(Tailor cut,List<int> corners)
                {
                    int count=Grip.nodes.Length;
                    var ids=new Dictionary<Vector3,int>(count);
                    var surface=cut.field.Surface;
                    for(int i=0;i<count;i++){
                        int k=surface.lookup[Grip.nodes[i]];
                        ids[surface.nodes[k].pattern]=i;
                    }
                    var d=cut.rig.Dims;
                    for(int i=0;i<corners.Count;i++){
                        int k=corners[i];
                        Vector3 q=cut.anatomy[k];
                        if(!ids.TryGetValue(q,out int j))continue;
                        int s=q.x>0?1:-1,finger=s<0?17:19;
                        var w=cut.weights[k];
                        var basePoint=cut.rig.Bind[finger];
                        var tip=cut.rig.Bind[finger+1];
                        for(int frame=0;frame<4;frame++){
                            float turn=-s*(frame+1)*.25f;
                            int off=j+count*frame;
                            var delta=Vector3.Lerp(Grip.offsets[off],Grip.offsets[off+4*count],d.Sex)*d.Hand;
                            var x=cut.rig.Inverse[finger].MultiplyPoint3x4(p[i]+delta)+basePoint;
                            var a=Quaternion.AngleAxis(turn*74,Vector3.forward);
                            var b=Quaternion.AngleAxis(turn*81,Vector3.forward);
                            Vector3 Bone(int index){
                                if(index<finger)return x;
                                var u=index==finger?x:tip+b*(x-tip);
                                return basePoint+a*(u-basePoint);
                            }
                            curl[i,frame]=Vector3.Lerp(Bone(w.boneIndex0),Bone(w.boneIndex1),w.weight1);
                        }
                    }
                }

                // Edge normal displacement and change in shade at a fold
                // matter more than distance along an almost planar patch.
                float Cost(int a,int b)
                {
                    if(locked[a])return float.MaxValue;
                    if(border[a] && (!border[b] || rimA[a]!=b && rimB[a]!=b))return float.MaxValue;
                    var d=p[b]-p[a];
                    float h=Vector3.Dot(d,n[a]);
                    float e=Vector3.Dot(d,n[b]);
                    float err=.0011f*d.sqrMagnitude+h*h+e*e;
                    if(border[a]){
                        var tangent=p[rimB[a]]-p[rimA[a]];
                        var f=Vector3.Cross(tangent,d);
                        float tip=f.sqrMagnitude/Mathf.Max(tangent.sqrMagnitude,1e-10f);
                        if(tip>1.8e-6f)return float.MaxValue;
                        err+=1.5f*tip;
                    }
                    return err/(limit[a]*limit[a]);
                }

                bool Contract(int a,int b)
                {
                    int shared=0;
                    float worst=0;
                    if(border[a] && (rimA[rimA[a]]==rimB[a] || rimB[rimB[a]]==rimA[a]))return false;
                    foreach(int id in fan[a]){
                        var f=faces[id];
                        int v=f.a==a?f.b:f.b==a?f.c:f.a;
                        int w=f.a==a?f.c:f.b==a?f.a:f.b;
                        if(v==b || w==b){shared++;continue;}
                        if(Stretch(v,b)||Stretch(w,b))return false;
                        // At a curled joint the inner surface can change
                        // winding even if both replacement edges fit.
                        if(curl!=null && curl[a,0].x!=0 && curl[b,0].x!=0){
                            for(int j=0;j<4;j++){
                                var edge=curl[w,j]-curl[v,j];
                                var from=Vector3.Cross(edge,curl[a,j]-curl[v,j]);
                                var to=Vector3.Cross(edge,curl[b,j]-curl[v,j]);
                                if(Vector3.Dot(from,to)<.74f*Mathf.Sqrt(from.sqrMagnitude*to.sqrMagnitude))return false;
                            }
                        }
                        var prev=Vector3.Cross(p[v]-p[a],p[w]-p[a]);
                        var next=Vector3.Cross(p[v]-p[b],p[w]-p[b]);
                        float area=next.sqrMagnitude;
                        // Keep elbow diagonals within two sleeve stations.
                        // Adjacent strips of the lining otherwise swing
                        // through the face when the elbow closes.
                        if(curl==null && Mathf.Abs(p[b].x)>.30f &&
                            Mathf.Max(Mathf.Abs(p[v].x-p[b].x),Mathf.Abs(p[w].x-p[b].x))>.061f)return false;
                        if(area<2e-15f || Vector3.Dot(prev,next)<.80f*Mathf.Sqrt(area*prev.sqrMagnitude))return false;
                        float len=Mathf.Sqrt(area);
                        if(Vector3.Dot(next,n[v]+n[w]+n[b])<(curl==null?2.08f:2.31f)*len)return false;
                        if(curl!=null && len<.08f*(p[v]-p[w]).sqrMagnitude)return false;
                        float displacement=Mathf.Abs(Vector3.Dot(next,p[a]-p[b]))/len;
                        worst=Mathf.Max(worst,displacement);
                    }
                    if(worst+error[a]>limit[a])return false;
                    if(shared!=(border[a]?1:2))return false;
                    // The link of the edge must be exactly the intersection
                    // of the two vertex links. No duplicate or pinched faces.
                    int common=0;
                    foreach(int id in fan[a]){
                        var f=faces[id];
                        int v=f.a==a?f.b:f.b==a?f.c:f.a;
                        if(v==b)continue;
                        foreach(int other in fan[b]){
                            var q=faces[other];
                            if(q.a==v||q.b==v||q.c==v){common++;break;}
                        }
                    }
                    if(common>shared)return false;
                    if(border[a]){
                        rimB[rimA[a]]=rimB[a];
                        rimA[rimB[a]]=rimA[a];
                    }
                    foreach(int id in fan[a]){
                        var f=faces[id];
                        if(f.a==b||f.b==b||f.c==b){
                            if(f.a!=a)fan[f.a].Remove(id);
                            if(f.b!=a)fan[f.b].Remove(id);
                            if(f.c!=a)fan[f.c].Remove(id);
                            continue;
                        }
                        if(f.a==a)f.a=b;
                        if(f.b==a)f.b=b;
                        if(f.c==a)f.c=b;
                        faces[id]=f;
                        fan[b].Add(id);
                    }
                    error[b]=Mathf.Max(error[b],.55f*(worst+error[a]));
                    fan[a].Clear();parent[a]=b;Count--;
                    return true;
                }

                internal void Reduce(int goal)
                {
                    while(Count>goal){
                        choices.Clear();
                        for(int i=0;i<p.Length;i++){
                            if(parent[i]!=i)continue;

                            foreach(int id in fan[i]){
                                var f=faces[id];
                                int b=f.a==i?f.b:f.b==i?f.c:f.a;
                                float cost=Cost(i,b);
                                if(cost<float.MaxValue)choices.Add((cost,i,b));
                            }

                        }
                        choices.Sort();
                        int prev=Count;
                        foreach(var e in choices){
                            if(parent[e.src]!=e.src || parent[e.dst]!=e.dst)continue;
                            if(Cost(e.src,e.dst)==float.MaxValue)continue;
                            if(Contract(e.src,e.dst) && Count<=Mathf.Max(goal,prev*3/4))break;
                        }
                        if(prev==Count)break;
                    }
                    for(int i=0;i<parent.Length;i++){
                        int k=i;
                        while(parent[k]!=k)k=parent[k];
                        parent[i]=k;
                    }
                }
            }

            int ReduceLimbs(Wardrobe.Kit kit,int excess)
            {
                var parts=kit.pieces;
                int body=parts.Count>0 && parts[0].group==0?parts[0].vertex:vertices.Count;
                int end=parts.Count>0 && parts[0].group==0?parts[0].index:triangles.Count;
                while(anatomy.Count<body)anatomy.Add(Vector4.zero);
                var simple=new Decimator(this,body,end,out var source,out var corners);
                simple.Reduce(Math.Max((int)(.21f*simple.Count),simple.Count-excess/2));
                var parent=simple.Map;
                int cursor=0;
                int Remap(int k){
                    int a=source[k];
                    return a<0 || parent[a]==a?k:corners[parent[a]];
                }
                for(int i=0;i<end;i+=3){
                    int a=Remap(triangles[i]),b=Remap(triangles[i+1]),c=Remap(triangles[i+2]);
                    if(a==b||b==c||a==c)continue;
                    if(source[a]>=0 && (source[a]==source[b] || source[a]==source[c]) ||
                       source[b]>=0 && source[b]==source[c])continue;
                    triangles[cursor++]=a;triangles[cursor++]=b;triangles[cursor++]=c;
                }
                int removed=end-cursor;
                triangles.RemoveRange(cursor,removed);
                var used=new bool[body];
                for(int j=0;j<cursor;j++)used[triangles[j]]=true;
                for(int j=0;j<seam;j++)used[j]=true;
                int write=0;
                while(cloth.Count<body)cloth.Add(Vector4.zero);
                for(int j=0;j<body;j++)if(used[j]){
                    vertices[write]=vertices[j];weights[write]=weights[j];colors[write]=colors[j];
                    regions[write]=regions[j];detail[write]=detail[j];anatomy[write]=anatomy[j];
                    if(cloth.Count>=body)cloth[write]=cloth[j];
                    source[j]=write++;
                }
                int drop=body-write;
                if(drop!=0){
                    for(int j=0;j<triangles.Count;j++){
                        int x=triangles[j];
                        triangles[j]=x<body?source[x]:x-drop;
                    }
                    vertices.RemoveRange(write,drop);weights.RemoveRange(write,drop);
                    colors.RemoveRange(write,drop);regions.RemoveRange(write,drop);
                    detail.RemoveRange(write,drop);anatomy.RemoveRange(write,drop);
                    if(cloth.Count>=body)cloth.RemoveRange(write,drop);
                    if(firstPanel<int.MaxValue)firstPanel-=drop;
                }
                for(int j=0;j<parts.Count;j++){
                    var cut=parts[j];
                    if(cut.group==0){cut.index-=removed;cut.vertex-=drop;parts[j]=cut;}
                }
                return removed/3;
            }

            static void FitBudget(Tailor[] groups,Wardrobe.Kit kit)
            {
                var parts=kit.pieces;
                int total=0,cloth=0;
                foreach(var m in groups)total+=m.triangles.Count/3;
                foreach(var part in parts)if(part.def.slot!=Slot.Headwear)cloth+=part.indices/3;
                if(total<=52000)return;
                total-=groups[0].ReduceLimbs(kit,total-51500);
                if(total<=52000 || cloth==0)return;
                float ratio=Mathf.Clamp01(1-(total-51280f)/cloth);
                foreach(var m in groups)m.Compact(parts,ratio);
                // Protected seams can exhaust a panel's edge candidates.
                // Recompute errors on the remaining graph before taking
                // extra triangles from the other panels.
                int count=0;
                foreach(var m in groups)count+=m.triangles.Count/3;
                if(count>2*26118){
                    // The remaining error budget depends on the number of protected edges.
                    // Lock flags, gauge pairs and the outer rims still apply.
                    float pressure=Mathf.Clamp01((count-2*26118)/900f);
                    float target=Mathf.Lerp(51400,49900,pressure);
                    float reserve=Mathf.Clamp01(1-(count-target)/cloth);
                    foreach(var m in groups)m.Compact(parts,reserve,1+1.1f*pressure);
                    // Recount after each pass. Protected seams and elbow
                    // rows may have exhausted their local edge candidates.
                    // Only residual excess can use a wider tolerance on the
                    // surviving panels. The 4.2 mm cap and rim locks remain.
                    for(int pass=0;pass<3;pass++){
                        count=0;
                        foreach(var m in groups)count+=m.triangles.Count/3;
                        if(count<=2*26118)break;
                        int remaining=0;
                        foreach(var part in parts)if(part.def.slot!=Slot.Headwear)remaining+=part.indices/3;
                        float goal=pass==0?51000f:51700f;
                        float scale=Mathf.Clamp01(1-(count-goal)/Mathf.Max(1,remaining));
                        float tolerance=pass==0?PanelErrorScale:pass==1?2.55f:3.3f;
                        foreach(var m in groups)m.Compact(parts,scale,tolerance);
                    }
                }
            }

            void Compact(List<Wardrobe.Piece> parts,float ratio,float errorScale=1)
            {
                int write=-1,cursor=-1;
                for(int i=0;i<parts.Count;i++){
                    var piece=parts[i];if(piece.group!=batch)continue;
                    if(write<0){write=piece.vertex;cursor=piece.index;}
                    int first=write,face=cursor;
                    void Move(int k){
                        vertices[write]=vertices[k];weights[write]=weights[k];colors[write]=colors[k];
                        regions[write]=regions[k];detail[write]=detail[k];
                        if(k<cloth.Count)cloth[write]=cloth[k];
                        write++;
                    }
                    bool paired=piece.def.slot!=Slot.Headwear;
                    var map=new int[piece.count];
                    if(paired){
                        var simplify=new Decimator(this,piece,errorScale);
                        // Preserve the transition to the thigh under a deep
                        // bend. Take the rest from the other unlocked panels.
                        float keep=piece.def.slot==Slot.Trousers && errorScale>PanelErrorScale
                            ? Mathf.Max(ratio,.97f) : ratio;
                        simplify.Reduce(Math.Max(3,Mathf.FloorToInt(piece.count*.5f*keep)));
                        var root=simplify.Map;
                        for(int k=0;k<root.Length;k++)if(root[k]==k){
                            map[2*k]=write;
                            map[2*k+1]=write+1;
                            Move(piece.vertex+2*k);Move(piece.vertex+2*k+1);
                        }
                        for(int k=0;k<root.Length;k++)if(root[k]!=k){
                            map[2*k]=map[2*root[k]];
                            map[2*k+1]=map[2*root[k]+1];
                        }
                    }else for(int k=0;k<map.Length;k++){map[k]=write;Move(piece.vertex+k);}
                    int Index(int j)=>map[triangles[piece.index+j]-piece.vertex];
                    for(int j=0;j<piece.indices;j+=3){
                        int a=Index(j),b=Index(j+1),c=Index(j+2);
                        if(a==b||b==c||a==c)continue;
                        triangles[cursor++]=a;triangles[cursor++]=b;triangles[cursor++]=c;
                    }
                    piece.vertex=first;piece.index=face;piece.count=write-first;piece.indices=cursor-face;
                    if(paired){
                        piece.rest=new Vector3[piece.count];
                        vertices.CopyTo(first,piece.rest,0,piece.count);
                    }
                    parts[i]=piece;
                }
                if(write<0)return;
                void Trim<T>(List<T> data){if(data.Count>write)data.RemoveRange(write,data.Count-write);}
                Trim(vertices);Trim(weights);Trim(colors);Trim(regions);Trim(detail);Trim(cloth);
                triangles.RemoveRange(cursor,triangles.Count-cursor);
            }
        }
    }
}
