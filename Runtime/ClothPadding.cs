using System;
using System.Collections.Generic;
using UnityEngine;

namespace PapaNov.Humagen
{
    // A flexible backing between the rigid insert and the garment below.
    // The inner wall of each panel can rebound. Yokes and their hardware
    // conform to the resulting surface as one articulated assembly.
    internal sealed class ClothPadding
    {
        readonly int[] points;
        readonly bool[] foamBack;
        readonly List<int>[] links;
        readonly Vector3[] move,temp;
        readonly float[] room;
        readonly bool jacket,fieldRig,seatPad,bareCarrier,overCoat;
        readonly List<int> rear=new List<int>();
        readonly List<int> front=new List<int>();
        readonly List<int> bareCells=new List<int>();
        readonly List<(int tag,int first,int last)> cells=new List<(int,int,int)>();
        internal const int CellWidth=20,PlateAcross=22,PlateDown=28;

        public ClothPadding(int[] lining,bool[] foamBack,int[] triangles,int offset,int length,
            List<Vector4> detail=null,int start=0,int count=0,bool jacket=false,
            bool fieldRig=false,bool thermal=false,bool bareCarrier=false,bool armored=false,bool bareFoam=false)
        {
            points=lining;
            this.foamBack=foamBack;
            this.jacket=jacket;
            this.bareCarrier=bareCarrier;
            overCoat=jacket && armored;
            this.fieldRig=fieldRig;
            // On bare shoulders the underlying triangle support does not
            // include the full deltoid sweep. Keep the original ease there.
            seatPad=fieldRig && (jacket || thermal);
            if(detail!=null)RegisterStraps(detail,start,count);
            move=new Vector3[lining.Length];
            temp=new Vector3[lining.Length];
            room=new float[lining.Length];
            var map=new Dictionary<int,int>();
            links=new List<int>[lining.Length];
            for(int i=0;i<lining.Length;i++){
                map.Add(lining[i],i);links[i]=new List<int>(6);
                if(detail==null)continue;
                int panel=Mathf.RoundToInt(-detail[lining[i]].x);
                if(panel>100)panel-=100;
                // Front plate or the two bottom buoyancy cells.
                if(panel==1 || panel==4)front.Add(lining[i]);
                else if(bareFoam)bareCells.Add(lining[i]);
                if(panel==2 && (overCoat || bareCarrier))rear.Add(lining[i]);
                int j=cells.Count-1;
                if(j<0 || cells[j].tag!=panel)cells.Add((panel,lining[i],lining[i]));
                else cells[j]=(panel,cells[j].first,lining[i]);
            }
            void Link(int i,int j){
                links[i].Add(j);links[j].Add(i);
            }
            for(int i=offset;i<offset+length;i+=3){
                if(!map.TryGetValue(triangles[i],out int a) ||
                   !map.TryGetValue(triangles[i+1],out int b) ||
                   !map.TryGetValue(triangles[i+2],out int c))continue;
                Link(a,b);Link(b,c);Link(c,a);
            }
        }

        // Project the load of a strap along the chest, so the shoulder
        // underneath carries it. A single height field moves both walls,
        // the adjustment loops and the reflective or resin hardware.
        readonly List<(int first,int limit,int side)> straps=new List<(int,int,int)>();
        // Positive UV1.x marks strap fittings. It leaves all panel IDs
        // available for the negative-valued load bearing surfaces.
        internal const int Across=8,Down=64,Attachment=-1;
        const int Lanes=Across+1,Rows=Down+1;
        void RegisterStraps(List<Vector4> detail,int start,int count)
        {
            for(int k=start;k<start+count;k+=2){
                var tag=Mathf.RoundToInt(-detail[k].x);
                if(tag<21 || tag>22)continue;
                int stop=k+2*Rows*Lanes;
                while(stop<start+count && detail[stop].x==-Attachment)stop+=2;
                if(stop<=k+2*Rows*Lanes || (!fieldRig && stop<k+4*Rows*Lanes))throw new InvalidOperationException("Incomplete yoke hardware");
                straps.Add((k,stop,tag==21?-1:1));
                k=stop-2;
            }
        }

        void Shoulder(Vector3[] v,CharFitSurface support,bool stacked,Vector3[] normals,Vector2 swing,float overhead)
        {
            foreach(var (start,limit,sign) in straps){
                float swingSide=sign<0?swing.x:swing.y;
                // At rest a thick coat leaves the front run of webbing
                // bridging the hollow below the shoulder. Let it settle
                // while the arm is down, then pay out on forward swing.
                float settle=overCoat ? 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.01f,.20f,swingSide)):0;
                float seat=seatPad?1-swingSide:0;
                Vector3 At(int r,int i)=>v[start+2*(r*Lanes+i)+1];
                var centre=(At(0,4)+At(Rows-1,4))*.5f;
                var front=(At(0,4)-At(Rows-1,4)).normalized;
                var up=Vector3.ProjectOnPlane(At(Rows/2,4)-centre,front).normalized;
                var side=Vector3.Cross(up,front).normalized;
                if(Vector3.Dot(side,At(32,8)-At(32,0))<0)side=-side;
                float X(Vector3 p)=>Mathf.Atan2(Vector3.Dot(p-centre,front),Vector3.Dot(p-centre,up));
                Vector3 Out(Vector3 p)=>Vector3.ProjectOnPlane(p-centre,side).normalized;
                float Y(Vector3 p)=>Vector3.Dot(p-centre,side);

                // Index by local sagittal station rather than proximity to
                // the nearest strap vertex: the face and its hardware must
                // follow the same continuous displacement.
                var station=new float[Rows];
                var left=new float[Rows];
                var right=new float[Rows];
                for(int r=0;r<Rows;r++){
                    station[r]=X(At(r,4));
                    left[r]=Y(At(r,0));right[r]=Y(At(r,Lanes-1));
                }
                int low=0,high=Rows-1;
                while(low<30 && station[low+1]>station[low])low++;
                while(high>34 && station[high-1]<station[high])high--;
                float End(float x)=>Mathf.Min(station[low]-x,x-station[high]);
                if(jacket || seat>0){
                    // The coat collar stands proud of the neck. Lay the
                    // strap slightly wider over it, keeping the same bolts
                    // on the front and rear bags. Both yokes use this turn.
                    float offset=jacket?Mathf.Lerp(.0105f,.021f,seat):.016f*seat;
                    if(overCoat && !seatPad)offset+=.005f*settle;
                    for(int k=start;k<limit;k++){
                        float x=X(v[k]);
                        float t=Mathf.InverseLerp(.50f,1.12f,End(x));
                        float turn=offset*Mathf.SmoothStep(0,1,t);
                        // The longer flotation yoke must follow the plate
                        // strap along its rear slope, not just at the top.
                        if(stacked && settle>0 && x<0)
                            turn+=.0055f*settle*4*t*(1-t);
                        v[k]+=side*(sign*turn);
                    }
                    for(int r=0;r<Rows;r++){
                        left[r]=Y(At(r,0));right[r]=Y(At(r,Lanes-1));
                    }
                }
                var sag=new float[Rows,Lanes];var tmp=new float[Rows,Lanes];
                float reach=overCoat?swingSide:0;
                float raised=overCoat?overhead:0;
                float play=stacked?Mathf.Lerp(.0033f,.0076f,reach):
                    Mathf.Lerp(overCoat?.0062f:.0048f,.00165f,seat);
                play=Mathf.Lerp(play,stacked?.0033f:.0022f,settle);
                float travel=.029f+.013f*seat+.038f*raised+(stacked?.020f:.048f)*settle;
                // Cast from outside the raised shoulder. Start above the
                // fittings of the lower strap even during overhead reach.
                float clearance=Mathf.Lerp(stacked?.018f:.016f,stacked?.042f:.033f,reach);
                if(bareCarrier){
                    clearance=.047f;
                    play=Mathf.Lerp(.0048f,.010f,swingSide);
                }
                // Overhead, the crown can travel farther along the sloped
                // shoulder. Blend in one more relaxation step continuously.
                float[,] prior=null;
                for(int pass=0;pass<(raised>0?5:4);pass++){
                    if(pass==4 && raised<1)prior=(float[,])sag.Clone();
                    for(int r=low;r<=high;r++){
                        float end=End(station[r]);
                        float fade=Mathf.SmoothStep(0,1,stacked?
                            Mathf.InverseLerp(.025f,.30f,end):Mathf.InverseLerp(.325f+.035f*seat,.93f-.14f*seat,end));
                        for(int i=0;i<Lanes;i++){
                            if(pass==0)sag[r,i]=-clearance*fade;
                            var q=At(r,i); var p=q-sag[r,i]*Out(q);
                            float d=support.Toward(p).magnitude;
                            float crown=raised*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.72f,1.05f,end));
                            float ease=Mathf.Lerp(play,stacked?.0046f:.0041f,crown);
                            sag[r,i]=Mathf.Clamp(sag[r,i]+(d-ease)*.88f,-clearance*fade,fade*travel);
                        }
                    }
                    for(int smooth=0;smooth<(stacked?6:10);smooth++){
                        for(int r=low;r<=high;r++)for(int i=0;i<Lanes;i++){
                            float x=sag[r,i];
                            float a=(sag[Math.Max(low,r-1),i]+sag[Math.Min(high,r+1),i])*.5f;
                            float b=(sag[r,Math.Max(i-1,0)]+sag[r,Math.Min(i+1,Lanes-1)])*.5f;
                            tmp[r,i]=Mathf.Min(x,.3f*x+.38f*a+.32f*b);
                        }
                        (sag,tmp)=(tmp,sag);
                    }
                }
                if(prior!=null){
                    for(int r=low;r<=high;r++)for(int i=0;i<Lanes;i++)
                        sag[r,i]=Mathf.Lerp(prior[r,i],sag[r,i],raised);
                }
                float Along(int r,float y){
                    float t=Mathf.InverseLerp(left[r],right[r],y);
                    float c=Mathf.Acos(1-2*t)*(Lanes-1)/Mathf.PI;
                    int i=Math.Min(Lanes-2,(int)c);
                    return Mathf.Lerp(sag[r,i],sag[r,i+1],c-i);
                }
                float Pull(float x,float y,float lift,bool face){
                    int r=low,end=high;
                    while(end>r+1){
                        int middle=(r+end)/2;
                        if(station[middle]>=x)r=middle;else end=middle;
                    }
                    float t=Mathf.InverseLerp(station[r],station[end],x);
                    float pull=Mathf.Lerp(Along(r,y),Along(end,y),t);
                    // Hardware does not sink into the tape when its path
                    // shortens. Taper that allowance out at the sewn ends.
                    float bias=Mathf.SmoothStep(0,1,stacked?
                        Mathf.InverseLerp(.06f,.28f,End(x)):Mathf.InverseLerp(.30f,.60f,End(x)));
                    // The facing of a padded strap bridges the hollow
                    // between the top buckle and the deltoid. The lining
                    // stays seated on the coat as the foam relaxes.
                    if(fieldRig && overCoat && x>0 && settle>0){
                        float a=End(x);
                        float span=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.36f,.76f,a))
                            *Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.42f,.82f,a));
                        if(!face)span*=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.82f,.55f,a));
                        pull-=settle*span*Mathf.Clamp(pull*.69f,0,.015f);
                    }
                    return pull-lift*bias;
                }
                for(int k=start;k<limit;k++){
                    float x=X(v[k]),y=Y(v[k]);
                    bool pad=k-start<2*Rows*Lanes;
                    float lift=pad?0:fieldRig?.00065f:k-start<4*Rows*Lanes?.00095f:.0025f;
                    if(stacked && overCoat && !pad){
                        // Lift the facing tape clear of the leading edge where
                        // the strap wraps over the buoyancy panel.
                        if(x>0)lift+=.0014f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.92f,.55f,End(x)));
                        // A forward stroke twists the tape under its keeper.
                        if(k-start>=4*Rows*Lanes)
                            lift+=.0009f*reach*(1-raised)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.58f,.28f,Mathf.Abs(x)));
                    }
                    bool face=!pad || (k-start)%2==0;
                    float pull=Pull(x,y,lift,face);
                    var outwards=Out(v[k]);
                    v[k]-=outwards*pull;
                    if(pad && seat>0 && (k-start)%2==1){
                        // The spacer expands under the crown where the rigid
                        // webbing bridges a hollow. Preserve the plate overlap.
                        float span=seat*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.71f,1.15f,End(x)));
                        span*=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.012f,.009f,sign*y));
                        float free=support.Toward(v[k]).magnitude;
                        v[k]-=outwards*(span*Mathf.Clamp(free-.00165f,0,.0045f));
                        // A wedge of spacer mesh supports the transition from
                        // the front bag to the shoulder outside the plate.
                        float edge=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.002f,.012f,sign*y));
                        float rise=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.16f,.36f,End(x)));
                        float fall=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.85f,.59f,End(x)));
                        if(jacket && x>0)v[k]-=seat*edge*rise*fall*Mathf.Clamp(free-.003f,0,.022f)*
                            (.92f*front+.35f*up);
                    }
                    // Let the carrier lining fill the last few millimetres
                    // under a stiff tape without moving the fittings above.
                    if(pad && overCoat && !stacked && (k-start)%2==1){
                        var to=support.Toward(v[k]);
                        float span=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.42f,.82f,End(x)));
                        // Under load the spacer conforms across the full shoulder.
                        // Across the roll, follow the deltoid as it turns up.
                        float lane=sign*((k-start)/2%Lanes-Across/2);
                        // The inner edge glides past the standing collar.
                        float collar=Mathf.InverseLerp(-2,-4,lane)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.35f,.15f,Mathf.Abs(x)));
                        float fill=Mathf.Max(settle,raised*(1-.7f*collar));
                        float turn=raised*Mathf.InverseLerp(0,4,lane)*.42f;
                        var axis=Vector3.Lerp(-outwards,to.normalized,turn).normalized;
                        v[k]+=axis*(span*fill*Mathf.Clamp(to.magnitude-.0044f+.0009f*raised,0,.0048f+.007f*raised));
                    }
                    if(normals==null)continue;

                    // In cylindrical coordinates r' = r - pull(angle, side).
                    // Transform the cut normal by the inverse transpose,
                    // retaining the rolled edges of the original fittings.
                    var tangent=front*Vector3.Dot(outwards,up)-up*Vector3.Dot(outwards,front);
                    float radius=Mathf.Max(.01f,Vector3.Dot(v[k]-centre,outwards));
                    const float angle=.055f,width=.0055f;
                    float ax=(Pull(x+angle,y,lift,face)-Pull(x-angle,y,lift,face))/(2*angle);
                    float ay=(Pull(x,y+width,lift,face)-Pull(x,y-width,lift,face))/(2*width);
                    Vector3 n=normals[k];
                    float radial=Vector3.Dot(n,outwards);
                    normals[k]=(n+side*(ay*radial)
                        +tangent*((ax*radial+pull*Vector3.Dot(n,tangent))/radius)).normalized;
                }
            }
        }

        public void Settle(Vector3[] v,CharFitSurface support,bool onCarrier,Vector3[] normals,Vector2 swing,float overhead)
        {
            if(bareCarrier){
                // A bare carrier rests on the lining itself. Compress its
                // spacer over the torso but keep the armhole relief intact.
                Compress(v,support,front,.041f,.0056f);
                Compress(v,support,rear,.038f,.0056f);
                Shoulder(v,support,onCarrier,normals,swing,overhead);
                return;
            }
            float motion=Mathf.Max(swing.x,swing.y);
            bool spacer=overCoat && !onCarrier;
            float reserve=onCarrier?.0028f:spacer?.0045f:.0051f;
            for(int i=0;i<points.Length;i++){
                int k=points[i];
                var p=v[k];
                // The broad, comparatively flat back of the foam can
                // compress further over a carrier, including between the
                // ends of the webbing. Leave skin more clearance.
                var to=support.Toward(p);
                float distance=to.magnitude;
                float slack=Mathf.Min(spacer?.041f:.014f,Mathf.Max(0,distance-(onCarrier?.0024f:.0034f)));
                room[i]=slack;
                float length=Mathf.Min(slack,Mathf.Max(0,distance-reserve));
                var d=(p-v[k-1]).normalized;
                float follow=onCarrier?.51f:.68f;
                // Across deep recesses, favour the panel normal. A
                // nearest-point pull alone can turn the binding inside out.
                if(spacer && k>=front[0] && k<=front[front.Count-1]){
                    int index=(k-front[0])/2;
                    int row=index/(PlateAcross+1),col=index%(PlateAcross+1);
                    float corner=Mathf.InverseLerp(6,2,row)*Mathf.InverseLerp(5,1,Math.Min(col,PlateAcross-col));
                    float side=Mathf.InverseLerp(4,0,Math.Min(col,PlateAcross-col));
                    room[i]=Mathf.Min(slack,Mathf.Lerp(.041f,.026f,Mathf.Max(corner,.42f*motion*side)));
                    length=Mathf.Min(room[i],length);
                    follow=Mathf.Lerp(follow,.40f,Mathf.InverseLerp(.014f,.032f,length));
                }
                move[i]=Vector3.Lerp(d,to.normalized,follow).normalized*length;
            }
            SmoothAndApply(v,onCarrier?1:2,onCarrier?.33f:.55f);
            if(onCarrier){
                Loft(v,support);
                FairEdges(v);
            }
            else{
                Compress(v,support,front,spacer?.067f:.018f,spacer?.0045f+.0021f*motion:.0033f);
                if(spacer){
                    Compress(v,support,rear,.038f,.0036f);
                    SpaceRearLining(v);
                    SetFrontEdge(v,support,motion);
                }
            }
            // The flotation vest has three cells on each of its four wings.
            if(cells.Count==12){
                if(bareCells.Count>0)Compress(v,support,bareCells,.032f,.0048f);
                BindFoamEdges(v,onCarrier);
            }
            Shoulder(v,support,onCarrier,normals,swing,overhead);
        }

        // Settle the backing of a plate over the convex chest. The
        // spacer can follow the hollow between the bust points at rest,
        // then recover its travel when the sleeve swings through.
        void SetFrontEdge(Vector3[] v,CharFitSurface support,float motion)
        {
            const int cols=PlateAcross+1;
            foreach(int k in front){
                int col=(k-front[0])/2%cols;
                float edge=Mathf.InverseLerp(4,0,Math.Min(col,PlateAcross-col));
                float fill=(1-.60f*motion)*Mathf.InverseLerp(.027f,.041f,(v[k]-v[k-1]).magnitude);
                if(fill==0)continue;
                var to=support.Toward(v[k]);
                v[k]+=to.normalized*fill*Mathf.Clamp(to.magnitude-.0040f,0,.0065f);
                v[k]+=(v[k-1]-v[k]).normalized*(edge*edge*.00165f*fill);
            }
            // Bridge narrow ridges where adjacent stitches land on
            // opposite slopes of a fold. A straight triangle between
            // those points could otherwise cut through the fabric.
            for(int i=0;i<=PlateDown;i++){
                for(int j=2;j<cols-2;j++){
                    int k=front[i*cols+j];
                    var across=v[k+1]-v[k-3];
                    float tilt=Mathf.Abs(Vector3.Dot((v[k+2]-v[k-2]).normalized,across.normalized));
                    float sharp=Mathf.InverseLerp(.90f,.57f,tilt)*Mathf.InverseLerp(.018f,.035f,(v[k-1]-v[k]).magnitude);
                    v[k]+=(v[k-1]-v[k]).normalized*(sharp*Mathf.InverseLerp(0,.055f,motion)*.0095f);
                }
            }
            // A long diagonal can cross a convex fold even with ample
            // clearance at both stitches. Test the span before fairing
            // the edges. Compress the flexible spacer along its own axis.
            for(int i=0;i<PlateDown;i++){
                for(int j=0;j<PlateAcross;j++){
                    int a=front[i*cols+j], b=front[(i+1)*cols+j+1];
                    var da=v[a-1]-v[a];
                    var db=v[b-1]-v[b];
                    float slope=Mathf.InverseLerp(.004f,.009f,Mathf.Abs(da.magnitude-db.magnitude));
                    if(slope==0)continue;
                    float gap=support.Distance((v[a]+v[b])*.5f,out var normal);
                    if(gap>=.0012f)continue;
                    var axis=(da+db).normalized;
                    float travel=slope*Mathf.Min(.0035f,(.0012f-gap)/Mathf.Max(.4f,Vector3.Dot(normal,axis)));
                    v[a]+=da.normalized*Mathf.Clamp(da.magnitude-.002f,0,travel);
                    v[b]+=db.normalized*Mathf.Clamp(db.magnitude-.002f,0,travel);
                }
            }
            // Distribute compression across the bottom bevel. Each
            // stitch stays below the previous row in the panel frame.
            for(int i=0;i<7;i++){
                for(int j=1;j<cols-1;j++){
                    int k=front[i*cols+j];
                    var delta=(v[k-2]+v[k+2])*.5f-v[k];
                    v[k]+=delta*Mathf.InverseLerp(6,2,i)*.45f;
                }
            }
            for(int j=0;j<cols;j++){
                int last=front[cols*10+j];
                var up=(v[front[cols*22+j]-1]-v[front[j]-1]).normalized;
                for(int i=9;i>=0;i--){
                    int k=front[i*cols+j];
                    float step=Vector3.Dot(v[last-1]-v[k-1],up);
                    float gap=Vector3.Dot(v[last]-v[k],up);
                    v[k]-=up*Mathf.Max(0,Mathf.Max(.0006f,.65f*step)-gap);
                    last=k;
                }
            }
            // Below a full bust the coat follows the ribs and leaves a narrow
            // hollow under the rigid plate. The stitches clear it, but a cell
            // between them can bridge the crease. Probe each cell and let the
            // spacer swell into the hollow; the plate itself stays put.
            var swell=new Dictionary<int,Vector3>();
            for(int pass=0;pass<2;pass++){
                swell.Clear();
                for(int i=0;i<PlateDown;i++){
                    for(int j=0;j<PlateAcross;j++){
                        int a=front[i*cols+j],b=front[i*cols+j+1],c=front[(i+1)*cols+j],d=front[(i+1)*cols+j+1];
                        Vector3 best=Vector3.zero;
                        void Probe(Vector3 q){
                            var to=support.Toward(q);
                            float excess=to.magnitude-.0078f;
                            if(excess>best.magnitude)best=to.normalized*Mathf.Min(excess,.0040f);
                        }
                        Probe((v[a]+v[b]+v[c]+v[d])*.25f);
                        Probe((v[a]+v[b])*.5f);Probe((v[c]+v[d])*.5f);
                        Probe((v[a]+v[c])*.5f);Probe((v[b]+v[d])*.5f);
                        if(best==Vector3.zero)continue;
                        best*=1-.5f*motion;
                        // The bound edges and the two outer columns keep their
                        // bevel; only interior stitches swell into the hollow.
                        void Take(int k,int row,int col){
                            if(row==0 || row==PlateDown || col<2 || col>PlateAcross-2)return;
                            if(!swell.TryGetValue(k,out var o) || o.sqrMagnitude<best.sqrMagnitude)swell[k]=best;
                        }
                        Take(a,i,j);Take(b,i,j+1);Take(c,i+1,j);Take(d,i+1,j+1);
                    }
                }
                // A stitch that already sits close to the coat keeps its
                // clearance; only the bridging part of the cell moves.
                foreach(var e in swell){
                    float clear=support.Toward(v[e.Key]).magnitude-.0040f;
                    float len=Mathf.Min(e.Value.magnitude,Mathf.Max(0,clear));
                    if(len>0)v[e.Key]+=e.Value.normalized*len;
                }
            }
            // Pull the two outermost stitches past the lining.
            for(int i=0;i<=PlateDown;i++){
                int row=i*cols;
                var across=(v[front[row+PlateAcross]-1]-v[front[row]-1]).normalized;
                for(int j=1;j>=0;j--){
                    void SetWidth(int a,int b,Vector3 axis){
                        float width=Vector3.Dot(v[a-1]-v[b-1],axis);
                        float gap=Vector3.Dot(v[a]-v[b],axis);
                        v[a]+=axis*Mathf.Max(0,.62f*width-gap);
                    }
                    SetWidth(front[row+j],front[row+j+1],-across);
                    SetWidth(front[row+PlateAcross-j],front[row+PlateAcross-j-1],across);
                }
            }
        }

        // Keep the short bevel rows in order even when the soft liner
        // compresses sharply near the outer corners of the rigid plate.
        void SpaceRearLining(Vector3[] v)
        {
            const int cols=PlateAcross+1,rows=PlateDown+1;
            var panel=rear;
            if(panel.Count!=cols*rows)throw new InvalidOperationException("Incomplete rear plate lining");
            Vector3 across=(v[panel[cols-1]-1]-v[panel[0]-1]).normalized;
            Vector3 up=(v[panel[panel.Count-cols/2-1]-1]-v[panel[cols/2]-1]).normalized;
            void Space(int i,int j,Vector3 axis){
                int k=panel[i],l=panel[j];
                float step=Vector3.Dot(v[k-1]-v[l-1],axis);
                float gap=Vector3.Dot(v[k]-v[l],axis);
                v[k]+=axis*Mathf.Max(0,.35f*step-gap);
            }
            for(int row=0;row<rows;row++){
                int mid=row*cols+cols/2;
                for(int i=1;i<=cols/2;i++){
                    Space(mid-i,mid-i+1,-across);
                    Space(mid+i,mid+i-1,across);
                }
            }
            for(int col=0;col<cols;col++){
                int mid=cols*(rows/2)+col;
                for(int j=cols;j<=cols*(rows/2);j+=cols){
                    Space(mid-j,mid-j+cols,-up);
                    Space(mid+j,mid+j-cols,up);
                }
            }
        }

        // The rolled binding has rows only fractions of a millimetre
        // apart. A small lateral slide over a rib can reverse a triangle
        // at the lip. Keep a fraction of its face area projected along
        // the thickness of the foam. Both diagonal splits have to work.
        void BindFoamEdges(Vector3[] v,bool onCarrier)
        {
            const int stride=2*(CellWidth+1);
            void Open(int a,int b,int c){
                var axis=((v[a]-v[a-1])+(v[b]-v[b-1])+(v[c]-v[c-1])).normalized;
                float outer=Vector3.Dot(axis,Vector3.Cross(v[b-1]-v[a-1],v[c-1]-v[a-1]));
                if(outer<0){axis=-axis;outer=-outer;}
                float deficit=.30f*outer-Vector3.Dot(axis,Vector3.Cross(v[b]-v[a],v[c]-v[a]));
                if(deficit<=0)return;
                // Minimum displacement along the three area gradients.
                // Their sum is zero, keeping the seam centre in place.
                var da=Vector3.Cross(v[b]-v[c],axis);
                var db=Vector3.Cross(v[c]-v[a],axis);
                var dc=Vector3.Cross(v[a]-v[b],axis);
                float scale=deficit/Mathf.Max(1e-12f,da.sqrMagnitude+db.sqrMagnitude+dc.sqrMagnitude);
                v[a]+=da*scale;v[b]+=db*scale;v[c]+=dc*scale;
            }
            foreach(var (tag,first,last) in cells){
                int rows=(last-first)/stride;
                // The quilted back wraps over the carrier rim. Its finer
                // bevel extends below the two narrow rows at the binding.
                int bevel=onCarrier && (tag==9 || tag==12)?8:2;
                for(int pass=0;pass<3;pass++)
                for(int i=0;i<rows;i++)for(int j=0;j<CellWidth;j++){
                    if(i>=2 && i<rows-bevel && j>=2 && j<CellWidth-2)continue;
                    int a=first+i*stride+j*2,b=a+2,c=b+stride,d=a+stride;
                    Open(a,b,c);Open(a,c,d);Open(a,b,d);Open(b,c,d);
                }
            }
        }

        // At a compression ridge a lining sample can pass its neighbour
        // and fold through the binding. Preserve a fraction of the face's
        // row spacing along the upper back and the two front cut-outs.
        void FairEdges(Vector3[] v)
        {
            if(straps.Count==0)return;
            int start=straps[0].first;
            var side=(v[start+2*Across]-v[start]).normalized;
            var up=Vector3.Cross(v[start+Lanes]-v[start+2*Lanes*Down+Lanes],side).normalized;
            const int stride=2*(CellWidth+1);
            void Space(int i,int prev,Vector3 axis,float fraction){
                float step=Vector3.Dot(v[i-1]-v[prev-1],axis);
                float gap=Vector3.Dot(v[i]-v[prev],axis);
                v[i]+=axis*Mathf.Max(0,fraction*step-gap);
            }
            foreach(var (tag,first,last) in cells){
                if(tag%3!=0)continue;
                int rows=(last-first)/stride;
                for(int r=rows*3/4;r<=rows;r++){
                    int k=first+r*stride;
                    if(tag>6){
                        for(int j=0;j<=CellWidth;j++,k+=2)Space(k,k-stride,up,.31f);
                    }else{
                        var axis=tag==3?side:-side;
                        for(int j=8;j>=0;j--)Space(k+2*j,k+2*j+2,axis,.47f);
                    }
                }
            }
        }

        // A forward pelvic tilt can push the belly or upper thigh past the
        // resting lining. Advance from the face of the bag towards the body
        // so a folded layer cannot be mistaken for free space. Only shorten
        // the flexible inner spacer and retain at least 2 mm of wall.
        void Compress(Vector3[] v,CharFitSurface support,List<int> cushion,float travelLimit,float margin)
        {
            foreach(int k in cushion){
                Vector3 outwards=v[k-1]-v[k];
                float travel=Mathf.Min(travelLimit,outwards.magnitude-.002f);
                if(travel<=0)continue;
                float gapLimit=margin;
                // The centre placket is proud of the coat during the stride.
                if(overCoat && cushion==front){
                    int col=(k-cushion[0])/2%(PlateAcross+1);
                    gapLimit+=.0026f*Mathf.InverseLerp(3,0,Math.Abs(col-PlateAcross/2));
                }
                outwards.Normalize();
                for(int step=0;step<7 && travel>0;step++){
                    float gap=support.Toward(v[k]+outwards*travel).magnitude;
                    if(gap<=gapLimit)break;
                    travel=Mathf.Max(0,travel-(gap-gapLimit));
                }
                v[k]+=outwards*travel;
            }
        }

        // At a webbing edge the nearest supporting face can switch sharply
        // between adjacent vertices. Use their shared compression direction
        // so foam can settle into the recess without a split in the lining.
        void Loft(Vector3[] v,CharFitSurface support)
        {
            for(int i=0;i<points.Length;i++){
                // The front already rides on broad pouches. Keep its
                // tighter armhole folds clear during overhead motion.
                if(!foamBack[i]){
                    room[i]=0;
                    move[i]=Vector3.zero;
                    continue;
                }
                var to=support.Toward(v[points[i]]);
                float t=Mathf.InverseLerp(.0028f,.006f,to.magnitude);
                var axis=(v[points[i]]-v[points[i]-1]).normalized;
                move[i]=(to.normalized+1.1f*axis)*(.0017f*t*t*(3-2*t));
                room[i]=Mathf.Max(0,to.magnitude-.0021f);
            }
            SmoothAndApply(v,3,.7f);
        }

        void SmoothAndApply(Vector3[] v,int passes,float weight)
        {
            for(int pass=0;pass<passes;pass++){
                for(int i=0;i<points.Length;i++){
                    var neighbours=links[i];
                    var sum=Vector3.zero;
                    foreach(int b in neighbours)sum+=move[b];
                    temp[i]=Vector3.ClampMagnitude(Vector3.Lerp(move[i],sum/Math.Max(1,neighbours.Count),weight),room[i]);
                }
                Array.Copy(temp,move,move.Length);
            }
            for(int i=0;i<points.Length;i++)v[points[i]]+=move[i];
        }
    }

    internal sealed partial class CharFitSurface
    {
        public Vector3 Toward(Vector3 p){
            Nearest(p,out int i);
            return Closest(faces[i],p)-p;
        }
    }
}
