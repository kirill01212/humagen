using System;
using System.Collections.Generic;
using UnityEngine;

namespace PapaNov.Humagen
{
    // The dynamic cuts store opposite vertices of the two walls as pairs.
    // Relax the continuous panel in posed metres, leaving the cut loops and
    // pocket components independent. No position is carried between frames.
    internal sealed partial class ClothMembrane
    {
        struct Face {
            public int a,b,c;
            public float area;
        }
        readonly int start, count,skinCount;
        readonly float height;
        readonly Vector3[] pattern,flat,guide;
        readonly bool suit, coat, loaded;
        readonly int[] order,panelIndices;
        readonly float[] hit;
        readonly bool[] active;
        readonly List<Face> faces=new List<Face>();
        readonly List<Face> primary;
        readonly List<int>[] links;
        readonly bool[] edge;
        readonly Vector3[] x,rest,axis,dir,tmp,norm;
        readonly float[] gauge,sleeveEase;
        float[] stress;
        Vector3[] unrelaxed;
        static float Ramp(float a,float b,float x){
            float t=Mathf.Clamp01((x-a)/(b-a));
            return t*t*(3-2*t);
        }
        static Vector3 Unit(Vector3 n)=>n/Mathf.Max(1e-15f,n.magnitude);

        public ClothMembrane(string name,int first,int length,int[] index,int offset,int size,
            Vector3[] pattern,bool pressed,List<Vector4> chart)
        {
            start=first;count=length/2;
            this.pattern=pattern;
            // The leading stream is the full body, followed by layers
            // below this piece. Both influence the flexion support cloud.
            skinCount=first;
            float high=0;
            for(int i=0;i<skinCount;i++)high=Mathf.Max(high,pattern[i].y);
            height=high/1.51f;
            suit=name=="dive-full" || name=="thermal-base";thermal=name=="thermal-base";
            coat=name=="wood-coat";loaded=pressed;
            if(suit && !thermal)sleeveEase=new float[count];
            x=new Vector3[count];rest=new Vector3[count];axis=new Vector3[count];dir=new Vector3[count];
            tmp=new Vector3[count];norm=new Vector3[count];stress=new float[count];gauge=new float[count];
            links=new List<int>[count];edge=new bool[count];
            var parent=new int[count];
            for(int i=0;i<count;i++){parent[i]=i;rest[i]=pattern[start+2*i];}
            int Root(int i){
                while(i!=parent[i]){parent[i]=parent[parent[i]];i=parent[i];}
                return i;
            }
            void Add(int a,int b){
                int s=Root(a),t=Root(b);
                if(s<t)parent[t]=s;else parent[s]=t;
                var list=links[a]??=new List<int>(6);
                if(!list.Contains(b))list.Add(b);
            }
            for(int i=offset;i<offset+size;i+=3){
                int a=index[i]-first,b=index[i+1]-first,c=index[i+2]-first;
                if(((a|b|c)&1)!=0){
                    if(((a&b&c)&1)==0)edge[a/2]=edge[b/2]=edge[c/2]=true;
                    continue;
                }
                a/=2;b/=2;c/=2;
                Add(a,b);Add(a,c);Add(b,c);Add(b,a);Add(c,a);Add(c,b);
                var area=Vector3.Cross(rest[b]-rest[a],rest[c]-rest[a]).magnitude;
                faces.Add(new Face{a=a,b=b,c=c,area=area});
            }
            // Connected shell generated from the HM08 cloth field comes first.
            var ids=new List<int>();
            for(int i=0;i<count;i++)if(Root(i)==0 && links[i]!=null)ids.Add(i);
            order=ids.ToArray();
            active=new bool[count];
            primary=faces.FindAll(f=>Root(f.a)==0);
            panelIndices=new int[primary.Count*3];
            hit=new float[count];
            int next=0;
            foreach(var f in primary){
                panelIndices[next++]=f.a;
                panelIndices[next++]=f.b;
                panelIndices[next++]=f.c;
            }
            flat=new Vector3[count];guide=new Vector3[count];
            foreach(var f in primary){
                var n=Vector3.Cross(rest[f.b]-rest[f.a],rest[f.c]-rest[f.a]);
                flat[f.a]+=n;flat[f.b]+=n;flat[f.c]+=n;
            }
            foreach(int i in order)flat[i]=Unit(flat[i]);
            if(coat){
                nearby=new List<Face>[count];
                MarkSleeveSeams();
                coatStitch=new Stitch[count];
                BindStitches(order.Length,coatStitch);
                seamPull=new float[count];
                for(int i=order.Length;i<count;i++){
                    var uv=chart[start+2*i];
                    // Upper hinge rows are sewn down. Leave the free lip
                    // and the volume of the pocket below it untouched.
                    if(uv.w==4 && (uv.z==13 || uv.z==15))
                        seamPull[i]=Ramp(.56f,.99f,uv.y);
                    else if(uv.w==5 && uv.z==8)seamPull[i]=.82f;
                }
                for(int i=order.Length;i<count;){
                    int last=i+1;
                    while(last<count && Root(last)==i)last++;
                    if(Mathf.Abs(rest[i].x)<.80f*armSpan)
                        coatFacings.Add((i,last,Mathf.RoundToInt(chart[start+2*i].w)));
                    i=last;
                }
            }
            // Project the cargo and knee pieces once in the bind pose.
            // Preserve independent button and flap offsets in animation.
            if(!coat && !suit){
                stitch=new Stitch[count];
                if(order.Length==0 || order[order.Length-1]!=order.Length-1)
                    throw new InvalidOperationException("Expected continuous trouser panel before attachments");
                BindStitches(order.Length,stitch);
                nearby=new List<Face>[count];
                // All rings of a button follow the stitch at its centre.
                // UV3.w is the material part from WoodlandDetails.Button.
                for(int i=order.Length;i<count;){
                    int last=i+1;
                    while(last<count && Root(last)==i)last++;
                    if(chart[start+2*i].w>6.5f){
                        buttons.Add((i,last));
                        for(int j=i+1;j<last;j++)stitch[j]=stitch[i];
                    }else if(chart[start+2*i].w>=6f){
                        for(int j=i;j<last;j++)pads.Add(j);
                    }else if(last-i==32){
                        // WoodlandDetails builds a belt loop with 3 x 7 cells.
                        for(int j=i;j<last;j++)loops.Add(j);
                    }
                    i=last;
                }
            }
        }

        readonly List<(int first,int last)> buttons=new List<(int,int)>();
        readonly List<Face>[] nearby;
        readonly List<int> loops=new List<int>();
        readonly List<int> pads=new List<int>();

        // Height of the facing along the stitch. Search only the local
        // panel behind a pad, and the pocket and flap behind a fastener.
        float StandOff(Vector3[] posed,int id,int end,Vector3 n)
        {
            var p=posed[start+2*id+1];
            float rise=-.003f;
            // Index the first corner of each facing in 16 cm rest-space
            // cells. Only the centre of a fastener needs a retained copy for
            // the later square-footprint test. Other vertices stream candidates.
            if (facingGrid == null) IndexFacings();
            var keep = !coat && id == end;
            var cache = keep ? (nearby[id] ??= new List<Face>()) : null;
            cache?.Clear();
            Vector3 origin=rest[id];
            int cx=Cell(origin.x),cy=Cell(origin.y),cz=Cell(origin.z);
            bool above=origin.y>.65f*height;
            for(int z=cz-1;z<=cz+1;z++)
            for(int y=cy-1;y<=cy+1;y++)
            for(int x=cx-1;x<=cx+1;x++){
                if(!facingGrid.TryGetValue((x,y,z),out var bucket))continue;
                foreach(var f in bucket){
                    if(f.a>=end)continue;
                    var corner=rest[f.a];
                    if(!above && origin.x*corner.x<=0)continue;
                    if((origin-corner).sqrMagnitude>=.0256f)continue;
                    cache?.Add(f);
                    var a=posed[start+2*f.a]-p;
                    if(a.sqrMagnitude>.0064f)continue;
                    var b=posed[start+2*f.b]-p;
                    var c=posed[start+2*f.c]-p;
                    var normal=Vector3.Cross(b-a,c-a);
                    float den=Vector3.Dot(normal,n);
                    if(Mathf.Abs(den)<=1e-10f)continue;
                    float h=Vector3.Dot(a,normal)/den;
                    if(h<rise || h>.025f)continue;
                    if(Vector3.Dot(Vector3.Cross(a,b),n)*den>=0 && Vector3.Dot(Vector3.Cross(b,c),n)*den>=0
                        && Vector3.Dot(Vector3.Cross(c,a),n)*den>=0)rise=h;
                }
            }
            return rise;
        }

        Dictionary<(int,int,int), List<Face>> facingGrid;
        static int Cell(float x) => Mathf.FloorToInt(x * 6.25f);
        void IndexFacings()
        {
            facingGrid=new Dictionary<(int,int,int), List<Face>>();
            foreach (var f in faces) {
                var r=rest[f.a];
                var key=(Cell(r.x),Cell(r.y),Cell(r.z));
                if (!facingGrid.TryGetValue(key,out var bucket))
                    facingGrid[key]=bucket=new List<Face>();
                bucket.Add(f);
            }
        }
        void SetTrim(Vector3[] posed)
        {
            foreach(var button in buttons){
                int k=start+2*button.first;
                var axis=Unit(posed[k]-posed[k+1]);
                float shift=-.003f;
                for(int i=button.first;i<button.last;i++)
                    shift=Mathf.Max(shift,StandOff(posed,i,button.first,axis));
                var delta=axis*(shift+.0035f);
                for(int i=k;i<start+2*button.last;i++)posed[i]+=delta;
            }
            LiftFacing(posed,loops,.00195f,.67f);
            LiftFacing(posed,pads,.0033f,.68f);
            SettleWoodlandPads(posed);
            PressPadsUnderHands(posed);
        }
        void LiftFacing(Vector3[] posed,List<int> facing,float clearance,float falloff)
        {
            foreach(int i in facing){
                int k=start+2*i;
                var d=Unit(posed[k]-posed[k+1]);
                float lift=StandOff(posed,i,order.Length,d);
                tmp[i]=d*Mathf.Max(0,lift+clearance);
            }
            foreach(int i in facing){
                int k=start+2*i;
                var delta=tmp[i];
                foreach(int j in links[i])
                    if(tmp[j].sqrMagnitude>delta.sqrMagnitude*2)delta=tmp[j]*falloff;
                posed[k]+=delta;posed[k+1]+=delta;
            }
        }

        struct Stitch
        {
            public int a,b,c;
            public Vector3 bary;
            public Vector3 At(Vector3[] p)=>p[a]*bary.x+p[b]*bary.y+p[c]*bary.z;
        }
        readonly Stitch[] stitch;
        void BindStitches(int min,Stitch[] target)
        {
            var indices=panelIndices;
            var membrane=new CharFitSurface(rest,indices);
            for(int i=min;i<count;i++){
                var d=membrane.Coordinates(rest[i],out int id);
                target[i]=new Stitch{a=indices[id],b=indices[id+1],c=indices[id+2],bary=d};
            }
        }
        void MoveStitches(Vector3[] posed)
        {
            foreach(int i in order)tmp[i]=x[i]-posed[start+2*i];
            for(int i=order.Length;i<count;i++){
                var s=stitch[i];
                var move=s.At(tmp);
                if(move.sqrMagnitude<1e-10f)continue;
                int k=start+2*i;
                posed[k]+=move;posed[k+1]+=move;
            }
            // Sew both faces of the reinforcement to the moving panel.
            // Follow its current direction, including around a compressed
            // knee, instead of letting a bind offset turn into the leg.
            foreach(int i in pads){
                var s=stitch[i];
                int k=start+2*i;
                var d=Unit(s.At(norm));
                var point=s.At(x);
                float gap=(rest[i]-s.At(rest)).magnitude;
                var p=point+d*Mathf.Clamp(gap,.004f,.009f);
                var wall=posed[k]-posed[k+1];
                posed[k]=p;
                posed[k+1]=p-d*wall.magnitude;
            }
        }
        public void Shade(Vector3[] poses,Vector3[] before,Vector3[] normals)
        {
            foreach(int i in order){
                int k=start+2*i;
                float amount=Ramp(.001f,.017f,(poses[k]-before[k]).magnitude);
                if(amount<=0)continue;
                var n=norm[i];
                foreach(int j in links[i])n+=norm[j]*.22f;
                n=Unit(n);
                normals[k]=Vector3.Lerp(normals[k],n,amount);
                normals[k+1]=Vector3.Lerp(normals[k+1],-n,amount);
            }
        }

        void Normals(bool measure)
        {
            foreach(int i in order)norm[i]=Vector3.zero;
            foreach(var f in primary){
                var n=Vector3.Cross(x[f.b]-x[f.a],x[f.c]-x[f.a]);
                norm[f.a]+=n;norm[f.b]+=n;norm[f.c]+=n;
                if(!measure)continue;
                var d=(axis[f.a]+axis[f.b]+axis[f.c])/3;
                float compression=Ramp(.68f,.19f,Vector3.Dot(n,d)/Mathf.Max(1e-10f,f.area));
                stress[f.a]=Mathf.Max(stress[f.a],compression);
                stress[f.b]=Mathf.Max(stress[f.b],compression);
                stress[f.c]=Mathf.Max(stress[f.c],compression);
            }
            foreach(int i in order)norm[i]=Unit(norm[i]);
        }

        // Least-squares axes of a short band of the actual skinned mesh.
        // The same estimator works with resized limbs and with pose shapes
        // that change the local axis relative to the skeleton.
        readonly struct Frame
        {
            public readonly Vector3 p,y,z;
            public Frame(Vector3[] pattern,Vector3[] posed,int n,int side,float scale,float y0,float y1){
                Vector3 centre=default,mean=default;
                int hits=0;
                bool Candidate(Vector3 r)=> r.y>y0*scale && r.y<y1*scale &&
                    (y0>.9f || r.x*side>.009f);
                for(int i=0;i<n;i++){
                    var r=pattern[i];
                    if(!Candidate(r))continue;
                    centre+=r;mean+=posed[i];hits++;
                }
                centre/=Math.Max(1,hits);
                p=mean/Math.Max(1,hits);
                var ax=Vector3.zero;var ay=Vector3.zero;var az=Vector3.zero;
                var bx=Vector3.zero;var by=Vector3.zero;var bz=Vector3.zero;
                for(int i=0;i<n;i++){
                    var r=pattern[i];
                    if(!Candidate(r))continue;
                    var d=r-centre;var q=posed[i]-p;
                    ax+=d*d.x;ay+=d*d.y;az+=d*d.z;
                    bx+=q*d.x;by+=q*d.y;bz+=q*d.z;
                }
                var iy=Vector3.Cross(az,ax);var iz=Vector3.Cross(ax,ay);
                y=Unit(bx*iy.x+by*iy.y+bz*iy.z);
                z=Unit(bx*iz.x+by*iz.y+bz*iz.z);
            }
        }

        void Shoulder(Vector3[] posed,int side)
        {
            var upper=new Frame(pattern,posed,skinCount,side,height,1.08f,1.205f);
            var lateral=Unit(Vector3.Cross(upper.y,upper.z))*side;
            Vector3 Ring(float centre){
                Vector3 sum=default;
                int n=0;
                foreach(int i in order){
                    var r=rest[i];
                    if(r.y/height<1.21f || Mathf.Abs(r.x*side/height-centre)>.032f)continue;
                    sum+=x[i];n++;
                }
                return sum/Math.Max(1,n);
            }
            var arm=thermal?Unit(Ring(.30f)-Ring(.217f)):Unit(Ring(.417f)-Ring(.286f));
            float raised=Ramp(.38f,.86f,Vector3.Dot(arm,upper.y));
            if(raised==0)return;
            var u=Unit(arm-lateral);
            // Forward strokes require the full pull to open the armpit.
            // For abduction, start the tension outboard of the fixed collar.
            // Otherwise the first pinned row rises into two peaks.
            float forward=Vector3.Dot(arm,upper.z);
            float spread=suit?Ramp(.18f,.31f,Vector3.Dot(arm,lateral)):0;
            float lift=loaded ? (coat?.013f:.018f+.013f*Ramp(0,.17f,forward)) : .048f-.010f*spread;
            foreach(int i in order){
                var r=rest[i];
                float reach=r.x*side/height,y=r.y/height;
                float strap=Mathf.Lerp(Ramp(.088f,.15f,reach),Ramp(.117f,.17f,reach),spread);
                float w=raised*strap*Ramp(.29f,.189f,reach)*Ramp(1.32f,1.444f,y);
                // The inside sleeve edge turns into the pinned collar.
                // Allow a little extra thickness at the top of a raised arm.
                if(sleeveEase!=null && reach>0){
                    float seam=Ramp(.085f,.11f,reach)*Ramp(.16f,.13f,reach)
                        *Ramp(1.40f,1.44f,y)*Ramp(.055f,.02f,Mathf.Abs(r.z));
                    sleeveEase[i]=.0016f*seam*raised;
                }
                if(spread>0){
                    // Relax the sleeve around the corner from the ribs
                    // to the inside of the lifted upper arm.
                    float baseWeight=thermal?Ramp(1.226f,1.26f,y):Ramp(1.25f,1.29f,y);
                    float curve=Ramp(.126f,.183f,reach)*Ramp(.348f,.252f,reach)
                        *baseWeight*Ramp(1.417f,1.34f,y)*raised*spread;
                    stress[i]=Mathf.Max(stress[i],.40f*curve);
                    // Leave room where the long edges over the back of
                    // the upper arm bridge the convex fold of the armpit.
                    if(sleeveEase!=null && curve>0)sleeveEase[i]+=.00085f*curve*Ramp(.035f,-.045f,r.z);
                }
                if(w<=0)continue;
                stress[i]=Mathf.Max(stress[i],w);
                x[i]+=u*(w*lift);
            }
        }
        // In deep flexion skinning can collapse several rings onto one
        // point on the inner knee. Preserve their order along the local
        // bisector while allowing circumferential shortening.
        readonly Vector3[] hinge=new Vector3[2];
        readonly float[] flex=new float[2];
        void OrderKnee()
        {
            if(coat || flex[0]+flex[1]==0)return;
            foreach(int i in order){
                if(stress[i]==0)continue;
                var p=rest[i];
                float t=p.y/height;
                if(t<.285f || t>.69f || p.z>.070f)continue;
                int h=p.x>0?1:0;
                var up=hinge[h];
                float w=Ramp(.285f,.433f,t)*Ramp(.69f,.55f,t)*flex[h]*Ramp(.07f,.011f,p.z);
                if(w<=0)continue;
                foreach(int j in links[i]){
                    float d=p.y-rest[j].y;
                    if(d<.004f || d<.48f*(p-rest[j]).magnitude)continue;
                    float error=d*.18f-Vector3.Dot(x[i]-x[j],up);
                    if(error<=0)continue;
                    var shift=up*(.34f*w*error);
                    x[i]+=shift;
                    if(stress[j]>0)x[j]-=shift;
                }
            }
        }

        // In a closed bend many body triangles fold into the limb.
        // Span the inside of the joint in bisector coordinates. Each
        // support point contributes a cone instead of an infinite plane.
        void Bend(Vector3[] posed,int side,bool knee,float close=0)
        {
            int n=skinCount;
            float scale=height;
            var upper=knee?new Frame(pattern,posed,n,side,scale,.605f,.726f):new Frame(pattern,posed,n,side,scale,1.012f,1.166f);
            var lower=knee?new Frame(pattern,posed,n,side,scale,.238f,.368f):new Frame(pattern,posed,n,side,scale,.588f,.705f);
            float k=Ramp(.78f,-.06f,Vector3.Dot(upper.y,lower.y));
            int leg=side>0?1:0;
            if(knee)flex[leg]=k;
            if(k<=0)return;
            var y=Unit(lower.y+upper.y);
            if(knee)hinge[leg]=y;
            var z=(lower.z+upper.z)*(knee?-1:1);
            z=Unit(z-y*Vector3.Dot(z,y));
            var u=Vector3.Cross(y,z);
            if(knee){
                foreach(int i in order){
                    var r=rest[i];float t=r.y/scale;
                    if(t<=.298f || t>=.685f || r.x*side<0)continue;
                    float w=Ramp(.298f,.414f,t)*Ramp(.685f,.562f,t)*k*Ramp(.057f,.006f,r.z);
                    var normal=flat[i];
                    guide[i]=(-u*normal.x+y*normal.y-z*normal.z)*w;
                }
            }

            float l=knee?.294f:.625f, h=knee?.705f:1.12f;
            var cloud=new List<Vector3>();
            Vector3 Project(Vector3 a)=>new Vector3(Vector3.Dot(a,u),Vector3.Dot(a,y),Vector3.Dot(a,z));
            for(int i=0;i<n;i++){
                var r=pattern[i];
                if(r.y<(l-.09f)*scale||r.y>(h+.09f)*scale||r.x*side<-.04f)continue;
                cloud.Add(Project(posed[i]));
            }
            foreach(int i in order){
                var r=rest[i];
                float t=r.y/scale;
                if(t<=l || t>=h || r.x*side<0)continue;
                float span=Ramp(l,l+.119f,t)*Ramp(h,h-.114f,t);
                // In a closed squat the front hip panel has to bridge a
                // longer fold. Spread tension back towards the inner seam.
                float front=knee?Ramp(.008f,-.052f,r.z):
                    Mathf.Lerp(Ramp(-.005f,.066f,r.z),Ramp(-.027f,.041f,r.z),close);
                float w=front*span*k*(knee||suit?1:Ramp(.975f,.834f,t));
                if(w<=0)continue;
                var q=x[i];
                float diff=(t-l)/(h-l);
                float offset=Vector3.Dot(Vector3.Lerp(lower.p,upper.p,diff)-q,y);
                q+=y*(w*offset*Mathf.Lerp(.32f,.69f,close));
                var pt=Project(q);
                float depth=0;
                foreach(var a in cloud){
                    float d=a.z-pt.z+.009f;
                    if(d<=depth)continue;
                    float dist=Mathf.Sqrt((a.x-pt.x)*(a.x-pt.x)+(a.y-pt.y)*(a.y-pt.y));
                    depth=Mathf.Max(depth,d-Mathf.Max(0,dist-.009f)*1.9f);
                }
                q+=z*(depth*Mathf.Min(1,w*1.55f));
                x[i]=q;
                stress[i]=Mathf.Max(stress[i],w);
            }
        }
        // Skinning may invert a narrow triangle even when its neighbours
        // have positive thickness. Project the three wall vectors onto
        // the positive half-space of their face, preserving the outer cut.
        Vector3[] wallNormals;
        void RestoreThickness(Vector3[] posed){
            for(int i=0;i<count;i++){
                int k=start+2*i;
                dir[i]=posed[k]-posed[k+1];
                gauge[i]=dir[i].magnitude;
            }
            // On a tight fold a single lining corner can poke through
            // the adjoining face even though the mean gauge is positive.
            // Keep the wall vector inside the cone of its incident faces.
            // A coat pressed under a vest can fold sharply at the armpit in
            // a squat; give the nudges there more passes to converge.
            // Only the lining moves in these iterations. Its support normals are fixed.
            wallNormals??=new Vector3[faces.Count];
            int slot=0;
            foreach(var f in primary)wallNormals[slot++]=Unit(Vector3.Cross(x[f.b]-x[f.a],x[f.c]-x[f.a]));
            int passes=coat && loaded?72:12;
            for(int pass=0;pass<passes;pass++){
                int repairs=0;
                slot=0;
                foreach(var f in primary){
                    var n=wallNormals[slot++];
                    void Orient(int i){
                        float h=.000086f-Vector3.Dot(dir[i],n);
                        if(h<=0)return;
                        dir[i]+=n*h;
                        repairs++;
                    }
                    Orient(f.a);Orient(f.b);Orient(f.c);
                }
                if(repairs==0)break;
            }
            slot=0;
            foreach(var f in faces)
                wallNormals[slot++]=Unit(Vector3.Cross(posed[start+2*f.b]-posed[start+2*f.a],posed[start+2*f.c]-posed[start+2*f.a]));
            for(int pass=0;pass<24;pass++){
                slot=0;
                int changed=0;
                foreach(var f in faces){
                    int a=f.a,b=f.b,c=f.c;
                    var n=wallNormals[slot++];
                    var deficit=.00019f-Vector3.Dot(n,dir[a]+dir[b]+dir[c]);
                    if(deficit<=0)continue;
                    var delta=n*(.41f*deficit);
                    dir[a]+=delta;dir[b]+=delta;dir[c]+=delta;
                    changed++;
                }
                if(changed==0)break;
            }
            if(thermal || !suit && (!coat || !loaded))CompressBacking();
            for(int i=0;i<count;i++){
                int k=start+2*i;
                posed[k+1]=posed[k]-dir[i];
            }
        }

        // An inward fold can still catch the lining on the next panel
        // despite positive thickness at each corner. The jersey, trouser
        // and free jacket lining can compress without moving the outer cut.
        void CompressBacking()
        {
            foreach(int i in order){
                tmp[i]=x[i]-dir[i];
                active[i]=false;
            }
            void Mark(int index){
                var f=primary[index];
                active[f.a]=active[f.b]=active[f.c]=true;
            }
            var inside=new CharFitSurface(tmp,panelIndices);
            int hits=inside.Intersections(inside,(a,b)=>{Mark(a);Mark(b);});
            hits+=inside.Intersections(new CharFitSurface(x,panelIndices),(a,b)=>Mark(a));
            if(hits==0)return;
            foreach(int i in order){
                float scale=active[i]?Mathf.Clamp(.00014f/Mathf.Max(.00001f,dir[i].magnitude),.42f,1):1;
                tmp[i]=dir[i]*scale;
            }
            // Keep a positive mean gauge even on a sliver where the
            // incident face constraints could not all be met at once.
            foreach(var f in primary){
                int a=f.a,b=f.b,c=f.c;
                if(!active[a] && !active[b] && !active[c])continue;
                var n=Unit(Vector3.Cross(x[b]-x[a],x[c]-x[a]));
                if(Vector3.Dot(n,tmp[a]+tmp[b]+tmp[c])>.000035f)continue;
                tmp[a]=dir[a];tmp[b]=dir[b];tmp[c]=dir[c];
            }
            foreach(int i in order)dir[i]=tmp[i];
        }

        // Soft strain limits along each edge, followed by a signed
        // area constraint. The normal comes from the surrounding patch
        // so a single already inverted face cannot supply its own target.
        void LimitStretch(bool updateAxis,int repeats,float minArea)
        {
            foreach(int i in order){
                if(stress[i]==0)continue;
                foreach(int j in links[i]){
                    if(j<i && stress[j]>0)continue;
                    var d=x[i]-x[j];
                    float span=d.magnitude;
                    float limit=(rest[i].y<height*.59f?1.14f:1.44f)*(rest[i]-rest[j]).magnitude+.0015f;
                    if(span<limit)continue;
                    var move=d*((span-limit)/span*.25f);
                    x[i]-=move;
                    if(stress[j]>0)x[j]+=move;
                }
            }
            OrderKnee();
            if(updateAxis){
                foreach(int i in order)dir[i]=norm[i];
                for(int j=0;j<3;j++){
                    foreach(int i in order){
                        if(stress[i]==0)continue;
                        var q=dir[i];
                        foreach(int b in links[i])q+=dir[b];
                        tmp[i]=Unit(q);
                    }
                    foreach(int i in order)if(stress[i]>0)dir[i]=tmp[i];
                }
            }
            for(int iter=0;iter<repeats;iter++)
            foreach(var f in primary){
                int a=f.a,b=f.b,c=f.c;
                if(stress[a]+stress[b]+stress[c]==0)continue;
                var n=Unit(dir[a]+dir[b]+dir[c]+(guide[a]+guide[b]+guide[c])*2.4f);
                ProjectArea(f,n,minArea,.28f,.91f);
            }
        }

        // Gradients of oriented double area on the triangle's tangent
        // plane. The final, low-amplitude pass also frees the waistband
        // on trousers worn outside a jacket.
        void ProjectArea(Face f,Vector3 n,float minArea,float cap,float rate,bool finish=false,bool freeEdge=false)
        {
            int a=f.a,b=f.b,c=f.c;
            bool Mobile(int i)=>freeEdge || (finish ? !edge[i] || stitch!=null && !loaded : stress[i]>0);
            float err=minArea*f.area-Vector3.Dot(n,Vector3.Cross(x[b]-x[a],x[c]-x[a]));
            if(err<=0)return;
            var ga=Vector3.Cross(x[b]-x[c],n);
            var gb=Vector3.Cross(x[c]-x[a],n);
            var gc=Vector3.Cross(x[a]-x[b],n);
            float relax=Mathf.Min(cap,rate*err/(ga.sqrMagnitude+gb.sqrMagnitude+gc.sqrMagnitude+1e-14f));
            if(Mobile(a))x[a]+=ga*relax;
            if(Mobile(b))x[b]+=gb*relax;
            if(Mobile(c))x[c]+=gc*relax;
        }

        // Crossings at sharp bends need more freedom than the strain
        // limiter gives a normal wrinkle. Unlock only that small patch.
        void Untangle(CharFitSurface body)
        {
            var shell=new CharFitSurface(x,panelIndices);
            Array.Clear(hit,0,hit.Length);
            void Mark(Face f){
                hit[f.a]=hit[f.b]=hit[f.c]=1;
            }
            if(shell.Intersections(shell,(a,b)=>{Mark(primary[a]);Mark(primary[b]);})==0)return;
            var old=stress;
            for(int pass=0;pass<3;pass++){
                foreach(int i in order){
                    float m=hit[i];
                    foreach(int j in links[i])m=Mathf.Max(m,hit[j]*.77f);
                    tmp[i].x=m;
                }
                foreach(int i in order)hit[i]=tmp[i].x;
            }
            foreach(int i in order)if(old[i]==0)hit[i]=0;
            stress=hit;
            for(int pass=0;pass<28;pass++){
                foreach(int i in order){
                    if(hit[i]==0)continue;
                    Vector3 d=default;
                    foreach(int j in links[i])d+=x[j]-x[i];
                    var q=x[i]+d*(hit[i]*.86f/links[i].Count);
                    q+=body.Pressure(q,gauge[i]+.00095f,.005f)*.62f;
                    tmp[i]=q;
                }
                foreach(int i in order)if(hit[i]>0)x[i]=tmp[i];
                Normals(false);
                LimitStretch(pass%3==0,3,.15f);
            }
            // Elsewhere use a wider patch than the local limiter. A pair
            // of colliding strips must agree on which side is outside.
            foreach(int i in order)dir[i]=norm[i];
            for(int j=0;j<11;j++){
                foreach(int i in order){
                    var q=dir[i];
                    foreach(int b in links[i])q+=dir[b];
                    tmp[i]=Unit(q);
                }
                foreach(int i in order)dir[i]=tmp[i];
            }
            foreach(int i in order)if(hit[i]>0&&(coat||rest[i].y>.71f*height))
                guide[i]=dir[i]*hit[i];
            stress=old;
            foreach(int i in order)stress[i]=Mathf.Max(stress[i],hit[i]);
        }

        // Enforce orientation again after point contact at compressed
        // knees. Use the local bisector in the collapsed part of a fold.
        void ResolveBends(CharFitSurface body)
        {
            if(!coat&&!suit&&flex[0]+flex[1]<=0)return;
            // A zero guide field makes all three passes no-ops.
            bool guided=false;
            foreach(int i in order)if(guide[i].sqrMagnitude>0){guided=true;break;}
            if(!guided)return;
            for(int iter=0;iter<34;iter++){
                if(iter%3==0){
                    foreach(int i in order)if(stress[i]>0&&guide[i].sqrMagnitude>.0002f){
                        x[i]+=body.Pressure(x[i],gauge[i]+.00118f,.006f)*.75f;
                    }
                    foreach(var f in primary){
                        int a=f.a,b=f.b,c=f.c;
                        if(guide[a].sqrMagnitude+guide[b].sqrMagnitude+guide[c].sqrMagnitude<.001f)continue;
                        var centre=(x[a]+x[b]+x[c])/3;
                        var v=body.Pressure(centre,(gauge[a]+gauge[b]+gauge[c])/3+.0010f,.005f)*.45f;
                        if(stress[a]>0)x[a]+=v;
                        if(stress[b]>0)x[b]+=v;
                        if(stress[c]>0)x[c]+=v;
                    }
                }
                foreach(var f in primary){
                    int a=f.a,b=f.b,c=f.c;
                    var n=guide[a]+guide[b]+guide[c];
                    if(n.sqrMagnitude<.16f || stress[a]+stress[b]+stress[c]==0)continue;
                    ProjectArea(f,Unit(n),.108f,.46f,.97f);
                }
            }
        }

        // Smooth the narrow gusset shared by the two independent legs.
        void SmoothGusset()
        {
            for(int iter=0;iter<2;iter++){
                foreach(int i in order){
                    var r=rest[i];
                    tmp[i]=x[i];
                    if(Mathf.Abs(r.x)>.04f||Mathf.Abs(r.z)>.08f||r.y/height>.96f||r.y/height<.69f)continue;
                    float k=Ramp(.039f,.009f,Mathf.Abs(r.x))*Ramp(.079f,.025f,Mathf.Abs(r.z))
                        *Ramp(.69f,.76f,r.y/height)*Ramp(.96f,.843f,r.y/height);
                    if(!suit)k*=.76f*Ramp(.004f,-.028f,r.z);
                    var q=Vector3.zero;
                    foreach(int j in links[i])q+=x[j];
                    var d=q/links[i].Count-x[i];
                    tmp[i]=x[i]+(d-.7f*norm[i]*Mathf.Min(0,Vector3.Dot(d,norm[i])))*(k*.63f);
                }
                foreach(int i in order)x[i]=tmp[i];
            }
        }

        // Local re-tensioning at the top of the thigh or the armhole.
        // Keep the contact depth by displacing in the tangent plane.
        void FairCut()
        {
            bool Target(int i){
                float y=rest[i].y/height;
                return coat ? y>1.14f || !loaded && y>.98f && Mathf.Abs(rest[i].x)>.10f*height : suit ? y>.71f : y>.672f && rest[i].z>.018f;
            }
            bool any=false;
            foreach(int i in order){
                if(!Target(i))continue;
                var n=Vector3.zero;
                foreach(int j in links[i])n+=norm[j];
                dir[i]=Unit(n);
                any=true;
            }
            if(!any)return;
            for(int step=0;step<12;step++){
                foreach(int i in order){
                    var n=dir[i];
                    foreach(int j in links[i])n+=dir[j];
                    tmp[i]=Unit(n);
                }
                foreach(int i in order)dir[i]=tmp[i];
            }
            foreach(int i in order)tmp[i]=x[i];
            for(int step=0;step<16;step++){
                foreach(var f in primary){
                    int a=f.a,b=f.b,c=f.c;
                    if(Target(a))ProjectArea(f,Unit(dir[a]+dir[b]+dir[c]),suit?.10f:.065f,.29f,.84f,true);
                }
            }
            if(coat&&loaded){
                foreach(int i in order){
                    if(Mathf.Abs(rest[i].x)<.124f*height&&stress[i]==0)x[i]=tmp[i]+Vector3.ClampMagnitude(x[i]-tmp[i],.003f);
                }
            }
            if(!coat&&!suit)
                foreach(int i in order)x[i]=tmp[i]+Vector3.ClampMagnitude(x[i]-tmp[i],(loaded?.0035f:.0052f));
        }

        // Check both legs against the root-local centre plane. A single
        // passing knee during a stride must not draw the two legs together.
        float TightBend()
        {
            float bend=Ramp(.50f,.90f,Mathf.Min(flex[0],flex[1]));
            if(bend<=0)return 0;
            float left=.4f,right=.4f;
            foreach(int i in order){
                float y=rest[i].y/height;
                if(y<=.32f || y>=.58f)continue;
                if(rest[i].x<0)left=Mathf.Min(left,-x[i].x);
                else right=Mathf.Min(right,x[i].x);
            }
            return bend*Ramp(.028f,.004f,Mathf.Max(left,right));
        }

        // The two skin surfaces can overlap here. Give each leg its own
        // half-space, compress the lining, then restore signed area in
        // the tangent plane so the flattened panels cannot fold over.
        void FitInsideLeg(float close)
        {
            foreach(int i in order){
                var p=rest[i];
                float y=p.y/height;
                float w=Ramp(.207f,.243f,y)*Ramp(.84f,.78f,y)*Ramp(.044f,.012f,Mathf.Abs(x[i].x))*close;
                if(w<=0)continue;
                float sign=Mathf.Sign(p.x);
                x[i].x+=sign*w*Mathf.Max(0,.00055f-sign*x[i].x);
                gauge[i]=Mathf.Lerp(gauge[i],Mathf.Min(.00048f,gauge[i]),w);
                stress[i]=Mathf.Max(stress[i],w);
            }

            for(int iter=0;iter<12;iter++){
                foreach(var f in primary){
                    int a=f.a,b=f.b,c=f.c;
                    float y=rest[a].y/height;
                    if(y<.31f || y>.78f)continue;
                    float sign=Mathf.Sign(rest[a].x);
                    if(sign*flat[a].x>-.07f || Mathf.Abs(x[a].x+x[b].x+x[c].x)>3*.012f)continue;
                    ProjectArea(f,Vector3.right*(-sign),.054f,.30f,.82f*close);
                }
            }
        }

        public void Relax(Vector3[] posed,CharFitSurface body,bool compact)
        {
            foreach(int i in order){
                int k=start+2*i;
                x[i]=posed[k];
                var n=x[i]-posed[k+1];
                gauge[i]=n.magnitude;
                axis[i]=Unit(n);
                stress[i]=0;guide[i]=default;
                if(sleeveEase!=null)sleeveEase[i]=0;
            }
            float close=0;
            if(suit){
                Bend(posed,-1,true);Bend(posed,1,true);
                close=TightBend();
                Bend(posed,-1,false,close);Bend(posed,1,false,close);
            }
            else if(!coat){
                for(int side=-1;side<=1;side+=2){
                    Bend(posed,side,true);Bend(posed,side,false);
                }
            }
            if(coat||suit){Shoulder(posed,-1);Shoulder(posed,1);}
            if(coat){
                unrelaxed??=new Vector3[count];
                Array.Copy(x,unrelaxed,count);
            }
            Normals(true);
            foreach(int i in order){
                float weight=coat?Ramp(0,.16f,stress[i]):(stress[i]>.001f?1:0);
                if(weight<1){
                    float gap=body.Distance(x[i],out _)-gauge[i];
                    weight=Mathf.Max(weight,coat?Ramp(.0072f,.0012f,gap):(gap<.0012f?1:0));
                }
                hit[i]=weight;
            }
            foreach(var f in primary){
                int a=f.a,b=f.b,c=f.c;
                float w=Mathf.Max(hit[a],Mathf.Max(hit[b],hit[c]));
                if(w<1){
                    float gap=body.Distance((x[a]+x[b]+x[c])/3,out _)-(gauge[a]+gauge[b]+gauge[c])/3;
                    w=Mathf.Max(w,coat?Ramp(.0063f,.0003f,gap):(gap<.0003f?1:0));
                }
                if(w<=0)continue;
                stress[a]=Mathf.Max(stress[a],.44f*w);
                stress[b]=Mathf.Max(stress[b],.44f*w);
                stress[c]=Mathf.Max(stress[c],.44f*w);
            }
            // Pin cut loops, the belt overlap and the load-bearing
            // section of the shoulder under a plate or flotation block.
            foreach(int i in order){
                float y=rest[i].y/height;
                float reach=Mathf.Abs(rest[i].x);
                // Keep the gusset mobile while the upper arm passes
                // horizontal. Pressure briefly unloads on both sides of
                // this bend, especially on a broad shoulder.
                if(coat && !loaded){
                    float u=reach/height;
                    float gusset=Ramp(.134f,.181f,u)*Ramp(.307f,.244f,u)
                        *Ramp(1.19f,1.267f,y)*Ramp(1.406f,1.34f,y);
                    stress[i]=Mathf.Max(stress[i],.44f*gusset);
                }
                if(edge[i] || coat && y<1.13f)stress[i]=0;
                if(!suit && !coat && y>(rest[i].z>.096f?.974f:.965f))stress[i]=0;
                if(suit && (y<.24f || reach>.54f || y>1.38f && reach<.125f))stress[i]=0;
                if(coat && loaded && Mathf.Abs(rest[i].x)<.142f*height && (y<1.36f || rest[i].z>.057f))stress[i]=0;
            }
            // The scene profile shortens relaxation, retaining the full
            // untangle, pressure, clearance and thickness passes below.
            int rounds=compact?10:23;
            for(int pass=0;pass<rounds;pass++){
                foreach(int i in order){
                    if(stress[i]==0)continue;
                    Vector3 d=default;
                    foreach(int j in links[i])d+=x[j]-x[i];
                    d*=1f/links[i].Count;
                    var n=norm[i];
                    var m=stress[i];
                    float lift=Vector3.Dot(d,n);
                    var q=x[i]+(d-n*Mathf.Min(0,lift)*.33f)*(m*.73f*Ramp(rounds-1,compact?6:16,pass));
                    float t=gauge[i]+.00148f;
                    q+=body.Pressure(q,t,.008f)*.74f;
                    tmp[i]=q;
                }
                foreach(int i in order)if(stress[i]>0)x[i]=tmp[i];
                foreach(var f in primary){
                    int a=f.a,b=f.b,c=f.c;
                    if(stress[a]+stress[b]+stress[c]==0)continue;
                    var centre=(x[a]+x[b]+x[c])/3;
                    float t=(gauge[a]+gauge[b]+gauge[c])/3+.0009f;
                    var v=body.Pressure(centre,t,.004f)*.19f;
                    if(stress[a]>0)x[a]+=v;if(stress[b]>0)x[b]+=v;if(stress[c]>0)x[c]+=v;
                }
                LimitStretch(pass%3==0,2,.11f);
                Normals(false);
            }
            Untangle(body);
            // Final contact pass at face centres and vertices. A triangle
            // stretched around a convex hip can cross the skin even when
            // all three corners have clearance.
            for(int pass=0;pass<5;pass++){
                foreach(var f in primary){
                    int a=f.a,b=f.b,c=f.c;
                    if(stress[a]+stress[b]+stress[c]==0)continue;
                    var centre=(x[a]+x[b]+x[c])/3;
                    float t=(gauge[a]+gauge[b]+gauge[c])/3+.00058f;
                    var v=body.Pressure(centre,t,.009f)*.84f;
                    if(v.sqrMagnitude<1e-12f)continue;
                    if(stress[a]>0)x[a]+=v;
                    if(stress[b]>0)x[b]+=v;
                    if(stress[c]>0)x[c]+=v;
                }
                LimitStretch(pass==0,1,.035f);
                foreach(int i in order)if(stress[i]>0){
                    x[i]+=body.Pressure(x[i],gauge[i]+.00033f,.008f);
                }
            }
            ResolveBends(body);
            // Strain limits move all unpinned vertices, even at very low
            // activation. Fade their correction at the edge of the patch.
            if(coat)foreach(int i in order){
                if(stress[i]<=0 || stress[i]>=.28f)continue;
                var q=Vector3.Lerp(unrelaxed[i],x[i],Ramp(0,.28f,stress[i]));
                x[i]=q+body.Pressure(q,gauge[i]+.00033f,.008f);
            }
            Normals(false);
            if(!coat)SmoothGusset();
            FairCut();
            if(close>0)FitInsideLeg(close);
            Normals(false);
            if(sleeveEase!=null)foreach(int i in order)x[i]+=norm[i]*sleeveEase[i];
            if(!suit)SettleWoodland(body);
            if(thermal)SettleThermal(body);
            if(stitch!=null)MoveStitches(posed);
            foreach(int i in order){
                int k=start+2*i;
                var d=Unit(Vector3.Lerp(axis[i],norm[i],stress[i]));
                posed[k]=x[i];posed[k+1]=x[i]-d*gauge[i];
            }
            if(coat)SettleCoatFacings(posed);
            if(stitch!=null)SetTrim(posed);
            RestoreThickness(posed);
        }
    }
    internal sealed partial class CharFitSurface
    {
        // Signed crossings for the contact envelope only. A separate offline
        // check uses double precision and corrects for the open neck loop.
        int Ray(int id,Vector3 p,Vector3 direction,Vector3 inv,float limit)
        {
            ref var n=ref tree[id];
            float x0=(n.lo.x-p.x)*inv.x,x1=(n.hi.x-p.x)*inv.x;
            float y0=(n.lo.y-p.y)*inv.y,y1=(n.hi.y-p.y)*inv.y;
            float z0=(n.lo.z-p.z)*inv.z,z1=(n.hi.z-p.z)*inv.z;
            float lo=Mathf.Max(0,Mathf.Max(Mathf.Min(x0,x1),Mathf.Max(Mathf.Min(y0,y1),Mathf.Min(z0,z1))));
            float hi=Mathf.Min(limit,Mathf.Min(Mathf.Max(x0,x1),Mathf.Min(Mathf.Max(y0,y1),Mathf.Max(z0,z1))));
            if(lo>hi)return 0;
            if(n.left!=0)return Ray(n.left,p,direction,inv,limit)+Ray(n.right,p,direction,inv,limit);
            int winding=0;
            for(int i=n.start;i<n.end;i++){
                ref var f=ref faces[i];
                var ab=f.b-f.a;var ac=f.c-f.a;
                var h=Vector3.Cross(direction,ac);float det=Vector3.Dot(ab,h);
                if(Mathf.Abs(det)<1e-14f)continue;
                var w=p-f.a;
                float s=Vector3.Dot(w,h)/det;
                if(s<0||s>1)continue;
                var a=Vector3.Cross(w,ab);
                float t=Vector3.Dot(direction,a)/det;
                if(t<0||t+s>1)continue;
                float d=Vector3.Dot(ac,a)/det;
                if(d<=0 || d>limit)continue;
                winding+=det<0?1:-1;
            }
            return winding;
        }
        static Vector3 Inv(Vector3 v)=>new Vector3(1/v.x,1/v.y,1/v.z);
        static readonly Vector3 ray=new Vector3(.85116f,.01082f,.52230f);
        bool Inside(Vector3 p)=>Ray(0,p,ray,Inv(ray),2)>0;
        // Classify a face lazily. Omit buried and opposed patches from
        // the contact envelope, keeping the full skin BVH for sign tests.
        byte[] support;
        void EnvelopeQuery(int id,Vector3 p,ref float best,ref int face){
            ref var node=ref tree[id];
            if(node.left!=0){
                float l=tree[node.left].Distance2(p),r=tree[node.right].Distance2(p);
                int a=node.left,b=node.right;
                if(l>r){(a,b)=(b,a);(l,r)=(r,l);}
                if(l<best)EnvelopeQuery(a,p,ref best,ref face);
                if(r<best)EnvelopeQuery(b,p,ref best,ref face);
                return;
            }
            for(int i=node.start;i<node.end;i++){
                ref var f=ref faces[i];
                if(support[i]==2||f.area==0)continue;
                var q=Closest(f,p);
                float d=(p-q).sqrMagnitude;
                if(d>=best)continue;
                if(support[i]==0){
                    var probe=f.centre+f.n*.005f;
                    support[i]=(byte)(Inside(probe)||Mathf.Abs(Nearest(probe,out _))<.0034f?2:1);
                    if(support[i]==2)continue;
                }
                face=i;best=d;
            }
        }
        public Vector3 Pressure(Vector3 p,float gap,float speed){
            support??=new byte[faces.Length];
            float best=.15f*.15f;int face=-1;
            EnvelopeQuery(0,p,ref best,ref face);
            if(face<0)return default;
            ref var f=ref faces[face];
            var q=Closest(f,p);
            var v=p-q;
            float t=Vector3.Dot(v,f.n);
            float d=Mathf.Sqrt(best);
            if(t>0&&d>=gap)return default;
            if(t<0 && d>gap && !Inside(p))return default;
            var n=d<.00001f?f.n:v*((t>0?1:-1)/d);
            return n*Mathf.Min(speed,t>0?gap-d:gap+d);
        }
        public Vector3 Coordinates(Vector3 p,out int offset){
            Nearest(p,out int id);
            ref var t=ref faces[id];
            offset=3*t.index;
            var x=Closest(t,p);
            float b=Vector3.Dot(Vector3.Cross(t.c-x,t.a-x),t.n)/(.00000001f+2*t.area);
            float c=Vector3.Dot(Vector3.Cross(t.a-x,t.b-x),t.n)/(.00000001f+2*t.area);
            return new Vector3(1-b-c,b,c);
        }
    }
}
