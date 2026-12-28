using System.Collections.Generic;
using UnityEngine;

namespace PapaNov.Humagen
{
    internal sealed partial class ClothMembrane
    {
        // The cuff and pocket are fitted separately to the original sleeve.
        // Keep the seam allowances occupied by these pieces flat. Distances
        // and fold lines are measured once, before changing the pose.
        float[] sleeveRoom;
        float armSpan;

        void MarkSleeveSeams()
        {
            sleeveRoom=new float[count];
            foreach(int i in order)armSpan=Mathf.Max(armSpan,Mathf.Abs(rest[i].x));
            if(armSpan<=0)return;
            foreach(int i in order){
                var r=rest[i];
                float u=Mathf.Abs(r.x)/armSpan;
                if(u<=.32f || r.y<height*1.26f || edge[i])continue;
                float gap2=.044f*.044f;
                for(int j=order.Length;j<count;j++){
                    if(Mathf.Abs(r.x-rest[j].x)>.044f)continue;
                    gap2=Mathf.Min(gap2,(r-rest[j]).sqrMagnitude);
                }
                sleeveRoom[i]=Ramp(.019f,.044f,Mathf.Sqrt(gap2))
                    *Ramp(.32f,.40f,u)*Ramp(.035f,.057f,armSpan-Mathf.Abs(r.x))
                    *Ramp(-.80f,-.16f,flat[i].y);
            }
        }

        readonly List<(int first,int last,int kind)> coatFacings=new List<(int,int,int)>();

        bool ChestTrim(int i)=>Mathf.Abs(rest[i].x)<.3f*armSpan;
        readonly Stitch[] coatStitch;
        readonly float[] seamPull;

        // The elbow and shoulder correctives reach the cloth through the
        // body chart. Each pocket and its flap must clear that posed surface.
        void SettleCoatFacings(Vector3[] posed)
        {
            // A raised arm can pull the pockets away from the bust.
            // Blend back to their stitched anchors when the vertical
            // drift exceeds the free allowance. Smooth displacements,
            // preserving the original pleats and the rigid buttons.
            float lift=0;
            if(!loaded)foreach(var (first,last,_) in coatFacings){
                if(ChestTrim(first)){
                    for(int i=first;i<last;i++){
                        int k=start+2*i;
                        var anchor=coatStitch[i];
                        var n=Unit(posed[k]-posed[k+1]);
                        tmp[i]=anchor.At(x)+n*(rest[i]-anchor.At(rest)).magnitude-posed[k];
                        lift=Mathf.Max(lift,Mathf.Abs(tmp[i].y));
                    }
                }
            }
            lift=Ramp(.010f,.046f,lift);
            BeginFacings();
            foreach(var (first,last,kind) in coatFacings){
                IndexBelow(posed,first);
                bool chest=!loaded && ChestTrim(first);
                // WoodlandDetails records the part in UV3.w.
                bool button=kind==7;
                if(chest && lift>0){
                    for(int pass=0;pass<5;pass++){
                        for(int i=first;i<last;i++){
                            Vector3 sum=default;
                            foreach(int j in links[i])sum+=tmp[j];
                            dir[i]=Vector3.Lerp(tmp[i],sum/links[i].Count,.65f);
                        }
                        for(int i=first;i<last;i++)tmp[i]=dir[i];
                    }
                    for(int i=first;i<last;i++){
                        int k=start+2*i;
                        var d=(button?tmp[first]:tmp[i])*lift;
                        posed[k]+=d;posed[k+1]+=d;
                    }
                }
                float gap=chest ? .0033f+.0031f*lift : .00225f;
                if(chest && kind==4)gap+=.00175f*lift; // flap or placket
                if(chest && kind==5)gap+=.00040f*lift; // name tape
                for(int i=first;i<last;i++){
                    int k=start+2*i;
                    axis[i]=Unit(posed[k]-posed[k+1]);
                    float pull=seamPull[i];
                    if(pull>0){
                        var stitch=coatStitch[i];
                        var anchor=stitch.At(x);
                        var delta=anchor+Unit(stitch.At(norm))*.0043f-posed[k];
                        // Move along the panel normal. A tangential pull from a
                        // neighbouring stitch can make a folded lip turn inside out.
                        var shift=axis[i]*(Mathf.Clamp(Vector3.Dot(delta,axis[i]),-.008f,.002f)*pull);
                        posed[k]+=shift;posed[k+1]+=shift;
                    }
                    float allowance=Mathf.Lerp(gap,.0019f,pull);
                    hit[i]=Mathf.Max(0,CoatOffset(posed,i,axis[i])+allowance);
                }
                for(int pass=0;pass<3;pass++){
                    for(int i=first;i<last;i++){
                        float sum=0;
                        foreach(int j in links[i])sum+=hit[j];
                        tmp[i].x=Mathf.Lerp(Mathf.Max(hit[i],sum/links[i].Count),hit[i],.67f*seamPull[i]);
                    }
                    for(int i=first;i<last;i++)hit[i]=tmp[i].x;
                }
                for(int i=first;i<last;i++){
                    int k=start+2*i;
                    var move=axis[i]*hit[i];
                    posed[k]+=move;posed[k+1]+=move;
                }
            }
            if(!loaded)ClearSleeveOfPockets(posed);
        }

        // When a forearm swings across the chest its lining can yield
        // slightly at the standing lip of the pocket. Spread the relief
        // across two rings instead of pinching just the touching edge.
        int[] pocketFaces;
        void ClearSleeveOfPockets(Vector3[] posed)
        {
            if(pocketFaces==null){
                var trim=new List<int>();
                foreach(var f in faces)if(f.a>=order.Length && ChestTrim(f.a)){
                    trim.Add(f.a);trim.Add(f.b);trim.Add(f.c);
                }
                pocketFaces=trim.ToArray();
            }
            if(pocketFaces.Length==0)return;
            for(int i=order.Length;i<count;i++)x[i]=posed[start+2*i];
            var panel=new CharFitSurface(x,panelIndices);
            var facing=new CharFitSurface(x,pocketFaces);
            foreach(int i in order)hit[i]=0;
            if(panel.Intersections(facing,(a,b)=>{
                var f=primary[a];
                if(Mathf.Abs(rest[f.a].x)>.39f*armSpan)
                    hit[f.a]=hit[f.b]=hit[f.c]=1;
            })==0)return;
            for(int pass=0;pass<2;pass++){
                foreach(int i in order){
                    float w=hit[i];
                    foreach(int j in links[i])w=Mathf.Max(w,.58f*hit[j]);
                    tmp[i].x=w;
                }
                foreach(int i in order)hit[i]=tmp[i].x;
            }
            foreach(int i in order)if(hit[i]>0){
                int k=start+2*i;
                var d=Unit(posed[k+1]-posed[k])*(.00222f*hit[i]);
                posed[k]+=d;posed[k+1]+=d;x[i]+=d;
            }
            Normals(false);
        }

        // A free sleeve can roll the lining through the outside at a
        // short diagonal. Let the side seam yield, sharing the local
        // movement with two neighbouring rings of the unbelted coat.
        void OpenLooseGusset()
        {
            foreach(int i in order){
                tmp[i]=x[i]-Unit(Vector3.Lerp(axis[i],norm[i],stress[i]))*gauge[i];
                hit[i]=0;
                active[i]=false;
            }
            var lining=new CharFitSurface(tmp,panelIndices);
            var shell=new CharFitSurface(x,panelIndices);
            void Contact(int a,int b){
                var f=primary[a];var g=primary[b];
                var p=rest[f.a]/height;var q=rest[g.a]/height;
                if(p.y<1.15f || p.y>1.43f || Mathf.Abs(p.x)<.14f)return;
                if(Mathf.Abs(p.x-q.x)>.085f){
                    var side=Mathf.Abs(p.x)>Mathf.Abs(q.x)?g:f;
                    hit[side.a]=hit[side.b]=hit[side.c]=1;
                }else if(Mathf.Abs(p.x)<.26f){
                    active[f.a]=active[f.b]=active[f.c]=true;
                    active[g.a]=active[g.b]=active[g.c]=true;
                }
            }
            shell.Intersections(shell,Contact);
            lining.Intersections(shell,Contact);
            for(int pass=0;pass<2;pass++){
                foreach(int i in order){
                    float w=hit[i];
                    foreach(int j in links[i])w=Mathf.Max(w,.62f*hit[j]);
                    tmp[i].x=w;
                }
                foreach(int i in order)hit[i]=tmp[i].x;
            }
            foreach(int i in order){
                if(hit[i]>0)x[i].x-=Mathf.Sign(rest[i].x)*.0021f*hit[i];
                if(!active[i])continue;
                Vector3 sum=default;
                foreach(int j in links[i])sum+=x[j];
                tmp[i]=Vector3.Lerp(x[i],sum/links[i].Count,.105f);
            }
            foreach(int i in order)if(active[i])x[i]=tmp[i];
        }

        // At a forward reach the trapped sleeve lies outside the breast
        // panel. Roll both surfaces over the rib cage, then separate the
        // sleeve from the jacket without flattening the breast panel.
        void ClearLoadedSleeves(CharFitSurface body)
        {
            bool pressed=false;
            foreach(var f in primary){
                int a=f.a,b=f.b,c=f.c;
                float u=Mathf.Abs(rest[a].x)/armSpan;
                if(u<.32f || u>.65f || flat[a].y>-.3f)continue;
                float depth=-body.Distance((x[a]+x[b]+x[c])/3,out var n);
                if(depth<.0034f || depth>.012f || Vector3.Dot(axis[a],n)<.35f ||
                    n.x*Mathf.Sign(rest[a].x)>-.45f)continue;
                pressed=true;
                break;
            }
            if(!pressed)return;
            var tris=new List<int>();
            for(int j=0;j<body.indices.Length;j+=3){
                int a=body.indices[j],b=body.indices[j+1],c=body.indices[j+2];
                var r=(pattern[a]+pattern[b]+pattern[c])/(3*height);
                if(r.z<.05f || Mathf.Abs(r.x)>.159f || r.y<1.14f || r.y>1.42f)continue;
                tris.Add(a);tris.Add(b);tris.Add(c);
            }
            if(tris.Count==0)return;
            var chest=new CharFitSurface(body.points,tris.ToArray());
            void Back(){
                foreach(int i in order)
                    tmp[i]=x[i]-Unit(Vector3.Lerp(axis[i],norm[i],stress[i]))*gauge[i];
            }
            Back();
            if(new CharFitSurface(tmp,panelIndices).Intersections(chest)==0)return;
            // Use X as the separation direction between the layers.
            // The clearance along X varies linearly in the YZ plane
            // where the projections of two triangles overlap.
            // The minimum is at a projected corner or an edge crossing.
            const float compressed=.00019f;
            List<Face> panel=new List<Face>(),arm=new List<Face>();
            foreach(var f in primary){
                float q=Mathf.Abs(rest[f.a].x)/armSpan;
                if(q>.34f && q<.66f && flat[f.a].y<.14f)arm.Add(f);
                if(q<.31f && rest[f.a].z>.003f && rest[f.a].y>height*1.06f && Mathf.Abs(rest[f.a].x)>.107f)panel.Add(f);
            }
            var limits=new List<(Face a,Face b,Vector3 u,Vector3 v,bool skin,float side)>();
            void Limit(Face a, Face b,bool skin){
                var point=skin?body.points:x;
                float side=Mathf.Sign(x[b.a].x);
                if(point[a.a].x*side<.104f ||
                    skin && Vector3.Cross(point[a.b]-point[a.a],point[a.c]-point[a.a]).x*side<=0)return;
                Vector3 l=Vector3.Min(point[a.a],Vector3.Min(point[a.b],point[a.c]));
                Vector3 h=Vector3.Max(point[a.a],Vector3.Max(point[a.b],point[a.c]));
                Vector3 m=Vector3.Min(x[b.a],Vector3.Min(x[b.b],x[b.c]));
                Vector3 n=Vector3.Max(x[b.a],Vector3.Max(x[b.b],x[b.c]));
                if(l.y>n.y||l.z>n.z||m.y>h.y||m.z>h.z||l.x>n.x+.012f||m.x>h.x+.012f)return;
                void Put(Vector3 u,Vector3 v){
                    float low=point[a.a].x*u.x+point[a.b].x*u.y+point[a.c].x*u.z;
                    float high=x[b.a].x*v.x+x[b.b].x*v.y+x[b.c].x*v.z;
                    if(Mathf.Abs(low-high)>.012f)return;
                    limits.Add((a,b,u,v,skin,side));
                }
                float Cross(Vector3 w,Vector3 z)=>w.y*z.z-w.z*z.y;
                Vector3 Bary(Vector3 pos,Vector3 p,Vector3 q,Vector3 r){
                    Vector3 e=q-p,f=r-p,g=pos-p;
                    float d=Cross(e,f);
                    if(Mathf.Abs(d)<1e-12f)return -Vector3.one;
                    float s=Cross(g,f)/d,t=Cross(e,g)/d;
                    return new Vector3(1-s-t,s,t);
                }
                int Id(Face f,int j)=>j==0?f.a:j==1?f.b:f.c;
                Vector3 Basis(int j)=>j==0?Vector3.right:j==1?Vector3.up:Vector3.forward;
                for(int j=0;j<3;j++){
                    int k=(j+1)%3;
                    var p=point[Id(a,j)];var e=point[Id(a,k)]-p;
                    var v=Bary(p,x[b.a],x[b.b],x[b.c]);
                    if(v.x>=0&&v.y>=0&&v.z>=0)Put(Basis(j),v);
                    var u=Bary(x[Id(b,j)],point[a.a],point[a.b],point[a.c]);
                    if(u.x>=0&&u.y>=0&&u.z>=0)Put(u,Basis(j));
                    for(int r=0;r<3;r++){
                        int t=(r+1)%3;
                        var q=x[Id(b,r)];var w=x[Id(b,t)]-q;
                        float d=Cross(e,w);
                        if(Mathf.Abs(d)<1e-12f)continue;
                        float g=Cross(q-p,w)/d,z=Cross(q-p,e)/d;
                        if(g>0&&g<1&&z>0&&z<1)Put(Vector3.Lerp(Basis(j),Basis(k),g),Vector3.Lerp(Basis(r),Basis(t),z));
                    }
                }
            }
            // Apply pressure at sleeve seams and face centres, keeping the
            // breast panel outside the body and inside the sleeve. When a
            // fold doubles back, smooth it and rebuild its projection.
            for(int round=0;round<4;round++){
                limits.Clear();
                foreach(var f in panel){
                    foreach(var g in arm)Limit(f,g,false);
                    for(int j=0;j<tris.Count;j+=3)Limit(new Face{a=tris[j],b=tris[j+1],c=tris[j+2]},f,true);
                }
                for(int pass=0;pass<32;pass++){
                    if(pass<26)foreach(var f in arm){
                        void Slide(int a,int b,int c){
                            float d=-body.Distance((x[a]+x[b]+x[c])/3,out var n);
                            if(d<.0033f || d>.014f || n.x*Mathf.Sign(rest[a].x)>-.38f)return;
                            float delta=Mathf.Sign(rest[a].x)*Mathf.Min(.002f,d-.0033f);
                            x[a].x-=delta;
                            if(a!=b){x[b].x-=delta;x[c].x-=delta;}
                            gauge[a]=gauge[b]=gauge[c]=compressed;
                        }
                        Slide(f.a,f.b,f.c);Slide(f.a,f.a,f.a);
                    }
                    foreach(var (a,b,u,v,skin,side) in limits){
                        var p=skin?body.points:x;
                        float lo=p[a.a].x*u.x+p[a.b].x*u.y+p[a.c].x*u.z;
                        float hi=x[b.a].x*v.x+x[b.b].x*v.y+x[b.c].x*v.z;
                        float d=(skin ? .00032f : .00015f)+(lo-hi)*side;
                        if(d<=0)continue;
                        float push=side*d/(v.sqrMagnitude+(skin?0:u.sqrMagnitude));
                        x[b.a].x+=v.x*push;x[b.b].x+=v.y*push;x[b.c].x+=v.z*push;
                        gauge[b.a]=gauge[b.b]=gauge[b.c]=compressed;
                        if(!skin){
                            x[a.a].x-=u.x*push;x[a.b].x-=u.y*push;x[a.c].x-=u.z*push;
                            gauge[a.a]=gauge[a.b]=gauge[a.c]=compressed;
                        }
                    }
                }
                Normals(false);
                Back();
                var shell=new CharFitSurface(x,panelIndices);
                var lining=new CharFitSurface(tmp,panelIndices);
                foreach(int i in order)active[i]=false;
                bool folded=false;
                void Fold(int i,int j){
                    var a=primary[i];var b=primary[j];
                    if(Mathf.Min(Mathf.Abs(rest[a.a].x),Mathf.Abs(rest[b.a].x))<.33f*armSpan)return;
                    active[a.a]=active[a.b]=active[a.c]=active[b.a]=active[b.b]=active[b.c]=true;
                    folded=true;
                }
                shell.Intersections(shell,Fold);
                lining.Intersections(shell,Fold);
                lining.Intersections(lining,Fold);
                if(!folded)break;
                foreach(int i in order)if(active[i]){
                    Vector3 sum=default;
                    foreach(int j in links[i])sum+=x[j];
                    tmp[i]=Vector3.Lerp(x[i],sum/links[i].Count,.34f);
                    gauge[i]=Mathf.Min(gauge[i],compressed);
                }
                foreach(int i in order)if(active[i])x[i]=tmp[i];
            }
            Normals(false);
        }

        // The collar is rolled up from the clipped neck. Transferring
        // a shoulder corrective at a narrow cut can put the top edge
        // below the facing. Ease that edge along its own contour.
        void EaseCollar()
        {
            foreach(int i in order)hit[i]=edge[i] && Mathf.Abs(rest[i].x)<.15f &&
                rest[i].y>1.38f*height ? 1:0;
            for(int layer=1;layer<=2;layer++){
                foreach(int i in order)if(hit[i]==layer)
                    foreach(int j in links[i])if(hit[j]==0)hit[j]=layer+1;
            }
            for(int pass=0;pass<9;pass++){
                foreach(int i in order)if(hit[i]>0){
                    Vector3 p=default;
                    int n=0;
                    foreach(int j in links[i])if(hit[j]==hit[i]){p+=x[j];n++;}
                    tmp[i]=n==2?Vector3.Lerp(x[i],p*.5f,.72f-.15f*hit[i]):x[i];
                }
                foreach(int i in order)if(hit[i]>0)x[i]=tmp[i];
            }
        }

        int[] sleeveFaces;
        // At rest a bare jacket blouses over the belt. Press this
        // allowance against each flank as the sleeve closes on it.
        void PressSideSeam(CharFitSurface body)
        {
            if(sleeveFaces==null){
                var faces=new List<int>();
                foreach(var f in primary)if(Mathf.Abs(rest[f.a].x)>.42f*armSpan){
                    faces.Add(f.a);faces.Add(f.b);faces.Add(f.c);
                }
                sleeveFaces=faces.ToArray();
            }
            var sleeves=new CharFitSurface(x,sleeveFaces);
            foreach(int i in order){
                var r=rest[i]/height;
                float u=Mathf.Abs(r.x);
                float w=Ramp(.08f,.124f,u)*Ramp(.28f,.21f,u)*
                    Ramp(.94f,1.022f,r.y)*Ramp(1.30f,1.214f,r.y);
                if(w<=0)continue;
                float d=sleeves.Distance(x[i],out var n);
                float side=Mathf.Sign(r.x);
                float close=Ramp(-.12f,-.56f,side*n.x);
                float push=close*w*Mathf.Clamp(.0065f-d,0,.022f);
                if(push<=0)continue;
                float room=body.Distance(x[i],out var skin)-gauge[i];
                if(side*skin.x>.25f)push=Mathf.Min(push,Mathf.Max(0,room+.0007f));
                x[i].x-=side*push;
            }
            Normals(false);
        }

        // The raised inner sleeve can touch the fixed chest in a
        // forward swing. Only press opposed panels, never a folded
        // triangle on a single face of the armpit.
        bool SeparateGusset(CharFitSurface body,bool residual=false)
        {
            var surface=new CharFitSurface(x,panelIndices);
            System.Array.Clear(active,0,active.Length);
            void Mark(Face f){
                active[f.a]=active[f.b]=active[f.c]=true;
            }
            bool found=false;
            surface.Intersections(surface,(a,b)=>{
                var left=primary[a];var right=primary[b];
                if(Vector3.Dot(axis[left.a],axis[right.a])>-.55f)return;
                float m=Mathf.Abs(rest[left.a].x)/armSpan;
                float n=Mathf.Abs(rest[right.a].x)/armSpan;
                if(Mathf.Max(m,n)<.35f || Mathf.Min(m,n)>.33f)return;
                Mark(left);Mark(right);found=true;
            });
            if(!found)return false;
            // At mid-swing the arm can close against the ribs. Limit
            // subsequent compression on the side facing the nearest
            // skin and let the opposite panel retreat from the pinch.
            foreach(int i in order)if(active[i]){
                gauge[i]=Mathf.Min(gauge[i],.00043f);
                // Give the shirt side only the slack available over the
                // bust. The remaining displacement goes into the sleeve.
                bool rib=Mathf.Abs(rest[i].x)<.33f*armSpan;
                float d=!loaded?.00128f:rib?.00030f:.00226f;
                if(residual){
                    float gap=body.Distance(x[i],out var n)-gauge[i];
                    if(!loaded)d=Vector3.Dot(axis[i],n)<-.25f ? .00088f : Mathf.Clamp(gap+.0011f,0,.00088f);
                    else d=rib?Mathf.Clamp(gap-.0003f,0,.0006f):.00136f;
                }
                x[i]-=axis[i]*d;
            }
            return true;
        }

        void OpenFold(CharFitSurface body)
        {
            var shell=new CharFitSurface(x,panelIndices);
            System.Array.Clear(active,0,active.Length);
            void Mark(Face f){
                var r=rest[f.a]/height;
                if(Mathf.Abs(r.x)<.145f || Mathf.Abs(r.x)>.33f || r.y<1.22f || r.y>(loaded?1.4f:1.47f))return;
                active[f.a]=active[f.b]=active[f.c]=true;
            }
            if(shell.Intersections(shell,(a,b)=>{Mark(primary[a]);Mark(primary[b]);})==0)return;
            foreach(int i in order){
                hit[i]=active[i]?1:0;
                foreach(int j in links[i])if(active[j])hit[i]=Mathf.Max(hit[i],.43f);
            }
            for(int pass=0;pass<18;pass++){
                foreach(int i in order)if(hit[i]>0){
                    Vector3 sum=default;
                    foreach(int j in links[i])sum+=x[j];
                    var q=Vector3.Lerp(x[i],sum/links[i].Count,hit[i]*.66f);
                    tmp[i]=q+body.Pressure(q,.0016f,.009f)*.7f;
                    gauge[i]=Mathf.Min(gauge[i],.00038f);
                }
                foreach(int i in order)if(hit[i]>0)x[i]=tmp[i];
            }
        }

        // Across the upper chest a long diagonal can touch the body
        // between samples. Move both walls of the offending panel.
        void EaseUpperChest(CharFitSurface body)
        {
            for(int pass=0;pass<5;pass++){
                foreach(int i in order){
                    tmp[i]=x[i]-Unit(Vector3.Lerp(axis[i],norm[i],stress[i]))*gauge[i];
                    hit[i]=0;
                }
                bool found=false;
                var lining=new CharFitSurface(tmp,panelIndices);
                lining.Intersections(body,(id,other)=>{
                    var f=primary[id];
                    var r=(rest[f.a]+rest[f.b]+rest[f.c])/(3*height);
                    // The rear edge of the collar slides over the trapezius
                    // when the arm rises from the steering position.
                    float u=Mathf.Abs(r.x);
                    bool nape=r.z<-.014f && r.z>-.054f && u<.139f && r.y>1.425f && r.y<1.49f;
                    if(!nape && (r.y<1.15f || r.y>1.424f || u>.20f || r.z<.038f))return;
                    found=true;
                    hit[f.a]=hit[f.b]=hit[f.c]=1;
                });
                if(!found)break;
                foreach(int i in order)if(hit[i]>0)x[i]+=norm[i]*.00056f;
                Normals(false);
            }
        }

        // When the arm rises the side seam is pulled taut across the
        // armpit. Bridge short hollows between two neighbouring courses,
        // allowing the fabric to bend away from its grain across the arm.
        void TensionGusset(CharFitSurface body,int side,Vector3 arm)
        {
            var chest=new Frame(pattern,body.points,skinCount,side,height,1.08f,1.205f);
            var lateral=Unit(Vector3.Cross(chest.y,chest.z))*side;
            float lift=Ramp(.49f,.82f,Vector3.Dot(arm,chest.y))*Ramp(.10f,.31f,Vector3.Dot(arm,lateral));
            if(lift<=0)return;
            var seam=new List<int>();
            foreach(int i in order){
                var r=rest[i]/height;
                float u=r.x*side;
                if(u<.075f || u>.40f || r.y<1.125f || Mathf.Abs(r.z)>.088f)continue;
                float alignment=Vector3.Dot(norm[i],lateral);
                if(alignment<.30f)continue;
                hit[i]=lift*Ramp(.108f,.137f,u)*Ramp(.31f,.24f,u)*Ramp(1.18f,1.225f,r.y)*
                    Ramp(1.402f,1.34f,r.y)*Ramp(.085f,.042f,Mathf.Abs(r.z))*Ramp(.4f,.8f,alignment);
                tmp[i]=new Vector3(Vector3.Dot(x[i],lateral),Vector3.Dot(x[i],chest.y),Vector3.Dot(x[i],chest.z))/height;
                seam.Add(i);
            }
            var above=new List<(float span,float rise,float w)>();
            var below=new List<(float span,float rise,float w)>();
            foreach(int i in seam)if(hit[i]>0){
                above.Clear();below.Clear();
                float rise=0;
                foreach(int j in seam){
                    var v=tmp[j]-tmp[i];
                    float span=Mathf.Abs(v.y);
                    if(span<=0 || span>=.066f)continue;
                    // Prefer directions close to the vertical grain.
                    var points=v.y>0?above:below;
                    points.Add((span,v.x-v.z*v.z,Ramp(0,.015f,span)*Ramp(.066f,.05f,span)));
                }
                foreach(var a in below)foreach(var b in above){
                    float bridge=Mathf.Lerp(a.rise,b.rise,a.span/(a.span+b.span));
                    rise=Mathf.Max(rise,bridge*a.w*b.w);
                }
                x[i]+=lateral*(Mathf.Min(.0045f,rise*.86f)*height*hit[i]);
            }
        }

        void ShapeSleeves(CharFitSurface body)
        {
            if(armSpan<=0)return;
            for(int side=-1;side<=1;side+=2){
                // Estimate the current bend from three cross sections.
                // Include the compressed underside in the axis estimate.
                Vector3 Centre(float station){
                    Vector3 sum=default;
                    float total=0;
                    foreach(int i in order){
                        var r=rest[i];
                        float w=Ramp(.071f,.026f,Mathf.Abs(r.x*side/armSpan-station));
                        sum+=w*x[i];total+=w;
                    }
                    return sum/Mathf.Max(1,total);
                }
                var elbow=Centre(.68f);
                var upper=Unit(elbow-Centre(.455f));
                var lower=Unit(Centre(.927f)-elbow);
                if(loaded)TensionGusset(body,side,upper);
                float elbowAngle=Vector3.Dot(upper,lower);
                float bend=Ramp(.984f,.21f,elbowAngle);
                float flexion=Ramp(.958f,.72f,elbowAngle);
                foreach(int i in order){
                    if(side*rest[i].x<0)continue;
                    // The inner upper arm closes against the chest and
                    // the side straps. Press only the spare ease against
                    // the arm, stopping short of the underlying surface.
                    if(loaded && flat[i].y<-.47f){
                        float u=Mathf.Abs(rest[i].x)/armSpan;
                        float weight=Ramp(.365f,.445f,u)*Ramp(.756f,.659f,u)*Ramp(-.47f,-.86f,flat[i].y);
                        if(weight>0){
                            float slack=body.Distance(x[i],out var normal)-gauge[i]-.0012f;
                            float contact=Ramp(.33f,.75f,Vector3.Dot(axis[i],normal));
                            x[i]-=axis[i]*(weight*contact*Mathf.Clamp(slack,0,.0045f));
                        }
                    }
                    if(sleeveRoom[i]<=0)continue;
                    // Millimetres from the closed wrist on the nominal cut.
                    float s=730*(1-Mathf.Abs(rest[i].x)/armSpan);
                    float outer=flat[i].y, front=flat[i].z;
                    float Crest(float d,float width)=>Mathf.Exp(-d*d/(width*width));

                    // Two asymmetric stacks above the wrist tab. Their
                    // crests approach at the outside seam, then fan out.
                    float roll=s-70+12*side*front-7*outer;
                    float tuck=s-136-16*side*front+14*outer;
                    float gather=5.6f*Crest(s-104,81)+8.9f*Crest(roll,26)
                        +6.8f*Crest(tuck,26)-2.2f*Crest(roll-32,19);

                    // A bent elbow stretches the back and gathers spare
                    // cloth either side of the closing inner joint.
                    float inner=Ramp(-.54f,.65f,front);
                    float bias=side*8+19*outer+10*front;
                    float crook=5*Crest(s-236,88)+6.6f*Crest(s-204+bias,26)
                        +7.1f*Crest(s-268-.72f*bias,28)-3.4f*Crest(s-236+.28f*bias,20);
                    crook*=1+bend*(.78f*inner-.69f);
                    // A pair of diagonal pleats gathers the front of the
                    // elbow before the joint closes. Preserve the taut rear
                    // and leave the inner cuff free to brush past the vest.
                    float fan=Ramp(-.79f,.23f,front)*Ramp(-.42f,.47f,outer);
                    float rollIn=s-191+28*outer+7*side+16*front+9*flexion;
                    float rollOut=s-270-24*outer-9*side+19*front-10*flexion;
                    float ridge=10.5f*Crest(rollIn,25)+7*Crest(rollOut,28)
                              -4.8f*Crest((rollIn+rollOut)*.5f,18);
                    crook+=ridge*fan*(.48f+.85f*flexion);

                    // Pull from the chest towards the bottom of the
                    // sleeve pocket. The cap stays flush under straps.
                    float pull=s-386-33*outer+side*9*front;
                    float shoulder=3*Crest(s-382,62)+6*Crest(pull,22)
                        +4*Crest(pull-46+18*outer,18);
                    float d=(gather+crook+shoulder)*.001f*height*sleeveRoom[i];
                    if(d<=0)continue;
                    var n=Unit(norm[i]+axis[i]);
                    // Collapse turned-in folds and stop before the far
                    // side of the elbow in a tight bend.
                    d*=1-.96f*inner*Ramp(.30f,.90f,bend)*Crest(s-236,52);
                    d*=Ramp(.20f,.84f,Vector3.Dot(axis[i],norm[i]));
                    float gap=body.Distance(x[i]+n*d,out _)-gauge[i];
                    x[i]+=n*(d*Ramp(.001f,.005f,gap));
                }
            }
            if(loaded){
                if(SeparateGusset(body))SeparateGusset(body,true);
                OpenFold(body);
                Normals(false);
                EaseUpperChest(body);
                // Keep the inside of the upper arm close to its own
                // skin before taking up compression across both walls.
                foreach(int i in order){
                    float u=Mathf.Abs(rest[i].x)/armSpan;
                    if(u<.38f || u>.61f || flat[i].y>-.4f)continue;
                    float d=body.Distance(x[i],out var n)-gauge[i];
                    if(d<-.002f && Vector3.Dot(n,axis[i])>.45f)x[i]+=n*Mathf.Min(.0029f,-.0017f-d);
                }
                for(int pass=0;pass<4;pass++)if(!SeparateGusset(body,true))break;
            }else{
                PressSideSeam(body);
                if(SeparateGusset(body))SeparateGusset(body,true);
                OpenFold(body);
            }
            EaseCollar();
            Normals(false);
            FairSleeveHem(body);
        }
        // Relieve the intersecting triangle of the sleeve wall along
        // the local body normal. A large triangle can cross the body even
        // when all three vertex distances to the skin are positive.
        void SettleSleeveContact(CharFitSurface body)
        {
            if(armSpan<=0)return;
            float Zone(int i)=>Ramp(.19f,.31f,Mathf.Abs(rest[i].x)/armSpan)
                *Ramp(1.14f,1.27f,rest[i].y/height);
            Vector3 Normal(int i)=>Unit(Vector3.Lerp(axis[i],norm[i],stress[i]));
            // The earlier bending guide is scratch storage after the cloth
            // relaxation passes. Reuse it for the local pressure correction.
            var correction=guide;
            for(int pass=0;pass<7;pass++){
                foreach(int i in order){
                    tmp[i]=x[i]-Normal(i)*gauge[i];
                    correction[i]=Vector3.zero;
                }
                int contacts=0;
                void Mark(int id,int other)
                {
                    var f=primary[id];
                    int k=other*3;
                    var a=body.points[body.indices[k]];
                    var n=Unit(Vector3.Cross(body.points[body.indices[k+1]]-a,body.points[body.indices[k+2]]-a));
                    var facing=Unit(norm[f.a]+norm[f.b]+norm[f.c]);
                    if(Vector3.Dot(facing,n)<.20f || Zone(f.a)+Zone(f.b)+Zone(f.c)==0)return;
                    contacts++;
                    // The skin triangle's own normal supplies a separation
                    // direction even if the closest point is on another face.
                    void Lift(int i){
                        float penetration=.00025f-Vector3.Dot(tmp[i]-a,n);
                        Vector3 shift=n*(Mathf.Clamp(penetration,.0001f,.0008f)*Zone(i));
                        if(shift.sqrMagnitude>correction[i].sqrMagnitude)correction[i]=shift;
                    }
                    Lift(f.a);Lift(f.b);Lift(f.c);
                }
                new CharFitSurface(x,panelIndices).Intersections(body,Mark);
                new CharFitSurface(tmp,panelIndices).Intersections(body,Mark);
                if(contacts==0)break;
                float movement=0;
                foreach(int i in order){
                    var d=correction[i];
                    // Resolve the stronger local contact first, then test
                    // its neighbours again against the actual surface.
                    // This prevents lifting a whole ring for one contact.
                    foreach(int j in links[i])if(correction[j].sqrMagnitude>d.sqrMagnitude*4){
                        d=Vector3.zero;
                        break;
                    }
                    x[i]+=d;movement=Mathf.Max(movement,d.magnitude);
                }
                Normals(false);
                if(movement==0)break;
            }
        }

        // The last rings and their welded sleeve edge share the same fabric.
        // Reconcile their material edge lengths after the folds and contact
        // passes, which can otherwise pull short diagonals apart at the hem.
        void FairSleeveHem(CharFitSurface body)
        {
            float Zone(int i)=>Ramp(.80f,.91f,Mathf.Abs(rest[i].x)/armSpan)*Ramp(1.24f,1.30f,rest[i].y/height);
            for(int pass=0;pass<6;pass++){
                foreach(int i in order){
                    float zone=Zone(i);tmp[i]=x[i];if(zone<=0)continue;
                    Vector3 move=default;float total=0;
                    foreach(int j in links[i]){
                        float material=Vector3.Distance(rest[i],rest[j]);
                        if(material<.001f || Mathf.Sign(rest[i].x)!=Mathf.Sign(rest[j].x))continue;
                        var d=x[j]-x[i];float span=d.magnitude;if(span<1e-6f)continue;
                        float target=Mathf.Clamp(span,.85f*material,1.17f*material);
                        if(target==span)continue;
                        float w=.5f+.5f*Zone(j);
                        move+=d*((span-target)/span*w);total+=w;
                    }
                    if(total==0)continue;
                    var n=Unit(Vector3.Lerp(axis[i],norm[i],stress[i]));
                    var tangent=Vector3.ProjectOnPlane(move/total,n)*(.7f*zone);
                    var q=x[i]+Vector3.ClampMagnitude(tangent,.0016f);
                    var push=body.Pressure(q-n*gauge[i],.00045f,.0025f);
                    if(Vector3.Dot(push,n)>0)q+=push;
                    tmp[i]=q;
                }
                foreach(int i in order)if(Zone(i)>0)x[i]=tmp[i];
                Normals(false);
            }
        }

    }
}
