using System;
using System.Collections.Generic;
using UnityEngine;

namespace PapaNov.Humagen
{
    internal sealed partial class ClothMembrane
    {
        // The excess over the kneecap is taken up by the bend, after
        // solving contact on the inside. Never draw in the crotch, the
        // inseam or the edge of a folded knee. Stitches follow afterwards.
        void SettleWoodland(CharFitSurface body)
        {
            if(coat){
                ShapeSleeves(body);
                if(loaded){
                    PressWoodlandHem(body);
                    ClearLoadedSleeves(body);
                }
                else{
                    RoundWoodlandGusset(body);
                    ReleaseWoodlandFolds(1);
                    // Ease the lining off the outer bust before the
                    // sleeve closes across the front in a deep bend.
                    foreach(int i in order){
                        var r=rest[i]/height;
                        if(r.y<1.105f || r.y>1.36f || Mathf.Abs(r.x)>.206f || r.z<.077f)continue;
                        float gap=body.Distance(x[i],out var n)-gauge[i];
                        if(gap<-.002f && Vector3.Dot(n,norm[i])>.43f)x[i]+=n*Mathf.Min(.003f,-.001f-gap);
                    }
                    // The arm can press a broad triangle into the ribs
                    // between the seams. Share the relief at its centre.
                    foreach(var f in primary){
                        var r=(rest[f.a]+rest[f.b]+rest[f.c])/(3*height);
                        if(r.y<1.12f || r.y>1.36f || Mathf.Abs(r.x)>.216f || r.z<.075f)continue;
                        var p=(x[f.a]+x[f.b]+x[f.c])/3;
                        float gap=body.Distance(p,out var n);
                        if(gap>=-.0026f || Vector3.Dot(n,norm[f.a])<.35f)continue;
                        var shift=n*Mathf.Min(.0030f,-.0022f-gap);
                        x[f.a]+=shift;x[f.b]+=shift;x[f.c]+=shift;
                    }
                    OpenLooseGusset();
                    // The free hem rides over the outside seam of a widely
                    // flexed leg. Keep the front placket at its own height.
                    var left=new Frame(pattern,body.points,skinCount,-1,height,.20f,.315f);
                    var right=new Frame(pattern,body.points,skinCount,1,height,.20f,.315f);
                    float spread=Ramp(.211f,.29f,(right.p-left.p).magnitude);
                    if(spread>0)foreach(int i in order){
                        var r=rest[i];
                        float w=spread*Ramp(1.032f,.968f,r.y/height)*Ramp(.116f,.162f,Mathf.Abs(r.x))
                            *Ramp(.12f,.061f,Mathf.Abs(r.z));
                        x[i].x+=Mathf.Sign(r.x)*w*.0036f;
                    }
                    // The open jacket lies outside the waistband. Keep enough
                    // ease for the centre fastening and the back of the belt.
                    foreach(int i in order){
                        var r=rest[i]/height;
                        float hem=Ramp(1.09f,.99f,r.y);
                        x[i].y+=.014f*spread*hem*Ramp(.065f,.103f,r.z)*Ramp(.105f,.055f,Mathf.Abs(r.x));
                        x[i].z-=.0024f*hem*Ramp(-.042f,-.085f,r.z);
                    }
                    Normals(false);
                }
                SettleSleeveContact(body);
                return;
            }
            // Both thighs pressing into the abdomen draw the free waistband
            // up and out of the closing hip fold. A vest holds the belt down.
            float squat=loaded?0:Mathf.Min(flex[0],flex[1]);
            foreach(int i in order){
                var r=rest[i];
                float bend=flex[r.x>0?1:0];
                float h=r.y/height;
                if(squat>0){
                    float side=Mathf.Abs(r.x);
                    float rise=Ramp(.009f,.066f,side)*Ramp(.168f,.126f,side)
                        *Ramp(.818f,.911f,h)*Ramp(1.063f,.979f,h)*Ramp(.025f,.077f,r.z);
                    x[i]+=new Vector3(0,.0067f,.00066f)*(squat*rise);
                    // The rolled lip of a free waistband compresses
                    // where it turns over the overlapping front fold.
                    float edgePressure=squat*Ramp(.972f,1.004f,h)
                        *Ramp(.018f,.06f,side)*Ramp(.158f,.101f,side)*Ramp(.06f,.12f,r.z);
                    gauge[i]=Mathf.Lerp(gauge[i],Mathf.Min(gauge[i],.00066f),edgePressure);
                }
                float w=bend*Ramp(.184f,.334f,h)*Ramp(.682f,.516f,h)
                    *Ramp(.046f,.094f,Mathf.Abs(r.x))*Ramp(-.026f,.037f,r.z);
                if(w<=0)continue;
                float room=body.Distance(x[i],out var n)-gauge[i]-.008f;
                if(room<=0)continue;
                float alignment=Ramp(.25f,.75f,Vector3.Dot(n,norm[i]));
                x[i]-=norm[i]*(w*alignment*Mathf.Min(.012f,room*.73f));
            }
            ShapeTrouserLegs(body);
            SettleInseams();
            FitSeat(body);
            // Keep the opposing panels on their own sides of a standing
            // inseam. The shared central loop remains at the saddle.
            if(innerContact==0)foreach(int i in order){
                var r=rest[i];
                float y=r.y/height;
                if(y<.40f || y>.91f || Mathf.Abs(r.x)>.060f)continue;
                float s=Mathf.Sign(r.x);
                // In the narrow fork the sign of the bind coordinate
                // can flip. Trust the facing there, but leave the broad
                // back panel on its own side as it turns around the seat.
                bool fork=Mathf.Abs(r.x)<.006f && Mathf.Abs(r.z)<.050f && y<.84f;
                if(Mathf.Abs(r.x)<.018f && Mathf.Abs(flat[i].x)>(fork?.13f:.47f))
                    s=-Mathf.Sign(flat[i].x);
                else if(Mathf.Abs(r.x)<.0001f)continue;
                float space=.0021f*Ramp(.40f,.48f,y)*Ramp(.91f,.84f,y);
                x[i].x+=s*Mathf.Max(0,space-s*x[i].x);
            }
            TurnCuffs(body);
            Normals(false);
            YieldToHands(body);
            Normals(false);
        }

        // In a closed squat the two inside seams share a contact plane.
        // Only engage it when both lower legs close together and their
        // axes are level, so a running stride is still free to cross.
        void SettleInseams()
        {
            innerContact=0;
            float bent=Mathf.Min(flex[0],flex[1]);
            if(bent<=0)return;
            Vector3 Band(float s,float h=.254f){
                Vector3 mid=default; int n=0;
                foreach(int i in order){
                    var r=rest[i];
                    if(r.x*s<=0 || Mathf.Abs(r.y/height-h)>.069f)continue;
                    mid+=x[i];n++;
                }
                return mid/Math.Max(n,1);
            }
            Vector3 a=Band(-1),b=Band(1);
            float press=bent*Ramp(.162f,.113f,(b-a).magnitude)
                *Ramp(.072f,.026f,Mathf.Abs(b.y-a.y))*Ramp(.074f,.025f,Mathf.Abs(b.z-a.z));
            innerContact=press;
            if(press<=0)return;
            var centre=(a+b)*.5f;
            var across=Vector3.right;
            var along=Unit(centre-.5f*(Band(1,.135f)+Band(-1,.135f)));

            foreach(int i in order){
                var r=rest[i];
                float h=r.y/height;
                // Release the saddle towards the floor and compress the
                // layers of the seam allowance where the two thighs touch.
                float fork=press*Ramp(.066f,.017f,Mathf.Abs(r.x))*Ramp(.692f,.77f,h)
                    *Ramp(.908f,.846f,h)*Ramp(.065f,.031f,r.z);
                x[i].y-=.0061f*fork;
                gauge[i]=Mathf.Lerp(gauge[i],Mathf.Min(gauge[i],.00045f),fork);
                if(!loaded){
                    float waist=press*Ramp(.102f,.04f,Mathf.Abs(r.x))*Ramp(.892f,.987f,h)*Ramp(.065f,.109f,r.z);
                    x[i]+=waist*new Vector3(0,.002f,.00172f);
                }
                else{
                    float waist=press*Ramp(.168f,.09f,Mathf.Abs(r.x))*Ramp(.027f,.071f,r.z)*Ramp(.865f,.956f,h);
                    x[i]+=waist*new Vector3(Mathf.Sign(r.x)*.00135f,.00145f,.00262f);
                    x[i].z+=.0013f*press*Ramp(.764f,.802f,h)*Ramp(.868f,.809f,h)*Ramp(.056f,.088f,r.z);
                }
                float seat=press*Ramp(.12f,.044f,Mathf.Abs(r.x))*Ramp(.691f,.764f,h)*Ramp(.954f,.82f,h);
                gauge[i]=Mathf.Lerp(gauge[i],Mathf.Min(gauge[i],.0004f),seat);
                float w=press*Ramp(.825f,.726f,h);
                if(w<=0)continue;
                var axis=across*Mathf.Sign(r.x);
                float d=Vector3.Dot(x[i]-centre,axis);
                float joint=Ramp(.332f,.427f,h)*Ramp(.634f,.536f,h);
                float pad=joint*Ramp(.029f,.061f,r.z);
                // Soft lower bound on separation, including a seat for
                // the reinforcement. Raise the inner cuff along the shin
                // to clear the opposite ankle without lifting the outside.
                float drop=.00052f+.0041f*pad-d;
                float shift=.5f*(Mathf.Sqrt(drop*drop+.00000025f)+drop);
                float hingePressure=joint*Ramp(.026f,.010f,d)*Ramp(.056f,.026f,r.z);
                shift-=.48f*hingePressure*Mathf.Max(0,d-.001f);
                float inner=Ramp(.039f,.003f,d);
                float lift=.0135f*Ramp(.246f,.146f,h)*inner*Ramp(-.057f,-.027f,r.z);

                const float gaugeTarget=.00042f;
                gauge[i]=Mathf.Lerp(gauge[i],Mathf.Min(gauge[i],gaugeTarget),w*Ramp(.019f,.006f,d));
                x[i]+=w*(axis*shift+along*lift);
            }
            // A sliding ankle can invert a short triangle at the
            // inner cuff as the two shins close. Unroll the medial
            // strip in the shared contact plane before the lining.
            for(int pass=0;pass<8;pass++){
                foreach(var f in primary){
                    var r=rest[f.a];
                    if(r.y>.35f*height || Mathf.Abs(x[f.a].x-centre.x)>.012f)continue;
                    float side=Mathf.Sign(r.x);
                    if(side*flat[f.a].x>-.52f)continue;
                    ProjectArea(f,-side*across,.094f,.18f,.96f*press,freeEdge:true);
                }
            }
            ReleaseWoodlandFolds(press);
        }

        // Work on triangles that actually crossed. Preserve their chart
        // orientation along the side of the hem or the inside of the knee.
        void ReleaseWoodlandFolds(float amount)
        {
            var surface=new CharFitSurface(x,panelIndices);
            Array.Clear(active,0,active.Length);
            void Mark(Face f){
                active[f.a]=active[f.b]=active[f.c]=true;
            }
            void Contact(int a,int b){Mark(primary[a]);Mark(primary[b]);}
            int hits=surface.Intersections(surface,Contact);
            // Two sides of the narrow axillary fold can still meet at
            // the lining even when the visible shell has just cleared.
            if(coat){
                foreach(int i in order)
                    tmp[i]=x[i]-Unit(Vector3.Lerp(axis[i],norm[i],stress[i]))*(gauge[i]+.00052f);
                var lining=new CharFitSurface(tmp,panelIndices);
                void Gusset(int a,int b){
                    var r=rest[primary[a].a]/height;
                    if(r.y<1.21f || r.y>1.41f || Mathf.Abs(r.x)<.14f || Mathf.Abs(r.x)>.32f)return;
                    Contact(a,b);hits++;
                }
                lining.Intersections(lining,Gusset);
                lining.Intersections(surface,Gusset);
            }
            if(hits==0)return;
            if(!coat){
                for(int pass=0;pass<3;pass++){
                    foreach(int i in order){
                        tmp[i]=x[i];
                        if(!active[i])continue;
                        var r=rest[i];
                        float h=r.y/height;
                        if(h>.555f || h<.32f){
                            if(h<.70f||h>.85f||Mathf.Abs(r.x)>.012f||r.z>.014f)continue;
                        }
                        Vector3 avg=default;
                        foreach(int j in links[i])avg+=x[j];
                        tmp[i]=Vector3.Lerp(x[i],avg/links[i].Count,(h>.6f?.131f*Ramp(-.022f,-.004f,r.z):.31f)*amount);
                        gauge[i]=Mathf.Lerp(gauge[i],Mathf.Min(gauge[i],.0004f),amount);
                    }
                    foreach(int i in order)if(active[i])x[i]=tmp[i];
                }
            }
            if(coat){
                // Splay only the panel that caught on the waist. Spread
                // tension to four neighbouring rings to avoid a sharp ridge.
                foreach(int i in order)hit[i]=active[i]?1:0;
                for(int step=0;step<4;step++){
                    foreach(int i in order){
                        float w=hit[i];
                        foreach(int j in links[i])w=Mathf.Max(w,.72f*hit[j]);
                        tmp[i].x=w;
                    }
                    foreach(int i in order)hit[i]=tmp[i].x;
                }
                foreach(int i in order){
                    if(hit[i]==0)continue;
                    var r=rest[i];
                    // When the sleeve folds onto the side panel there is
                    // very little ease on the arm. Split the correction
                    // across the opposing sides of the gusset.
                    float arm=Ramp(.237f,.339f,Mathf.Abs(r.x))*.0052f;
                    float lip=Ramp(.212f,.237f,Mathf.Abs(r.x)/height);
                    float relief=Mathf.Lerp(-.0024f,.00048f,lip)*Ramp(-.079f,-.021f,r.z/height);
                    float shift=Mathf.Lerp(arm,relief,Ramp(1.20f,1.28f,r.y/height));
                    x[i].x+=Mathf.Sign(r.x)*shift*hit[i];
                }
            }
            for(int pass=0;pass<10;pass++){
                foreach(var f in primary){
                    if(!active[f.a]&&!active[f.b]&&!active[f.c])continue;
                    var r=rest[f.a];
                    float h=r.y/height;
                    float side=Mathf.Sign(r.x);
                    if(coat){
                        if(h>1.151f||side*flat[f.a].x<.13f)continue;
                        ProjectArea(f,side*Vector3.right,.114f,.31f,.87f,true);
                    }else{
                        if(h<.245f || h>.825f||side*flat[f.a].x>-.085f)continue;
                        float width=Mathf.Abs((x[f.a].x+x[f.b].x+x[f.c].x)/3);
                        if(width>.017f)continue;
                        ProjectArea(f,-side*Vector3.right,.05f,.25f,.82f*amount,true);
                    }
                }
            }
            if(coat)Normals(false);
        }

        // When a high thigh presses the front of a tucked jacket under
        // both belts, the inner wall yields before the load-bearing face.
        void PressWoodlandHem(CharFitSurface body)
        {
            var left=new Frame(pattern,body.points,skinCount,-1,height,.20f,.315f);
            var right=new Frame(pattern,body.points,skinCount,1,height,.20f,.315f);
            float close=Ramp(.159f,.11f,(right.p-left.p).magnitude);
            if(close<=0)return;
            float BendWeight(int side){
                var thigh=new Frame(pattern,body.points,skinCount,side,height,.605f,.726f);
                var shin=new Frame(pattern,body.points,skinCount,side,height,.238f,.368f);
                return Ramp(.78f,-.06f,Vector3.Dot(thigh.y,shin.y));
            }
            close*=Mathf.Min(BendWeight(-1),BendWeight(1));
            if(close<=0)return;
            foreach(int i in order){
                var r=rest[i];
                float press=close*Ramp(.139f,.065f,Mathf.Abs(r.x))*Ramp(.031f,.087f,r.z)
                    *Ramp(1.19f,1.088f,r.y/height);
                gauge[i]=Mathf.Lerp(gauge[i],Mathf.Min(gauge[i],.00035f),press);
                x[i]+=new Vector3(Mathf.Sign(r.x)*.00076f,.00031f,.00141f)*press;
            }
            Normals(false);
        }

        // StandOff controls the vertices of each reinforcement. A convex
        // fold can still emerge between them. Check the lining, mid-edges
        // and facet centres against the corresponding trouser leg only.
        float innerContact;
        void SettleWoodlandPads(Vector3[] posed)
        {
            // Turn the allowance back to the ankle under the roll.
            if(cuffReturn!=null)foreach(int i in order)posed[start+2*i+1]-=cuffReturn[i];
            SettleCargoButtons(posed);
            if(innerContact<=0)return;
            Array.Clear(active,0,active.Length);
            // The metal waist stud is rigid. Seat it above the belt fold,
            // including any panels rising towards it from below.
            for(int pass=0;pass<3;pass++){
                float rise=0;
                bool Stud(int i)=>Mathf.Abs(rest[i].x)<.022f && rest[i].z>.052f && rest[i].y>.82f*height;
                for(int i=order.Length;i<count;i++){
                    if(!Stud(i))continue;
                    rise=Mathf.Max(rise,StandOff(posed,i,order.Length,Vector3.forward)+.0033f);
                }
                if(rise<=0)break;
                for(int i=order.Length;i<count;i++){
                    if(!Stud(i))continue;
                    int k=start+2*i;
                    posed[k].z+=rise*innerContact;posed[k+1].z+=rise*innerContact;
                }
            }
            // The two reinforcements should stop short of the plane
            // shared by the inside seams, even at the turned edge.
            foreach(int i in pads){
                active[i]=true;
                int k=start+2*i;
                float side=Mathf.Sign(rest[i].x);
                float d=Mathf.Min(side*posed[k].x,side*posed[k+1].x);
                float lift=Mathf.Max(0,.00064f-d)*innerContact;
                posed[k].x+=side*lift;posed[k+1].x+=side*lift;
            }
            for(int side=-1;side<=1;side+=2){
                var idx=new List<int>();
                foreach(var f in primary)if(rest[f.a].x*side>0){
                    idx.Add(f.a);idx.Add(f.b);idx.Add(f.c);
                }
                if(idx.Count==0)continue;
                var shell=new CharFitSurface(x,idx.ToArray());
                foreach(int i in pads){
                    int k=start+2*i;
                    axis[i]=Unit(posed[k]-posed[k+1]);
                }
                for(int pass=0;pass<7;pass++){
                    foreach(int i in pads)hit[i]=0;
                    foreach(var f in faces){
                        int a=f.a,b=f.b,c=f.c;
                        if(!active[a]||rest[a].x*side<0)continue;
                        var pa=posed[start+2*a+1];var pb=posed[start+2*b+1];var pc=posed[start+2*c+1];
                        void Check(Vector3 q){
                            float d=shell.Distance(q,out var n);
                            if(d>=.0025f||d<-.009f||Vector3.Dot(n,axis[a])<-.15f)return;
                            float push=Mathf.Min(.0023f,(.0025f-d)*.79f);
                            hit[a]=Mathf.Max(push,hit[a]);hit[b]=Mathf.Max(push,hit[b]);hit[c]=Mathf.Max(push,hit[c]);
                        }
                        Check(pa);Check(pb);Check(pc);Check((pa+pb+pc)/3);
                        Check((pa+pb)/2);Check((pb+pc)/2);Check((pc+pa)/2);
                    }
                    foreach(int i in pads){
                        if(rest[i].x*side<0)continue;
                        float lift=hit[i];
                        foreach(int j in links[i])lift=Mathf.Max(lift,hit[j]*.47f);
                        if(lift<=0)continue;
                        int k=start+2*i;
                        var delta=axis[i]*(lift*innerContact);
                        if((posed[k].x+delta.x)*side<.0013f)delta.x=side*Mathf.Max(0,.0013f-side*posed[k].x);
                        posed[k]+=delta;posed[k+1]+=delta;
                    }
                }
            }
        }

        // Round the turn from the side seam to an overhead sleeve, allowing
        // the cloth to bridge the shallow depression above the armpit without
        // pulling the tension line into the underlying deltoid.
        void RoundWoodlandGusset(CharFitSurface body)
        {
            Vector3 Centre(float width,float rise){
                Vector3 sum=default;
                int n=0;
                foreach(int i in order){
                    var r=rest[i]/height;
                    if(Mathf.Abs(r.x-width)>.047f||Mathf.Abs(r.y-rise)>.089f)continue;
                    sum+=x[i];n++;
                }
                return sum/Math.Max(n,1);
            }
            var up=Unit(Centre(0,1.36f)-Centre(0,1.103f));
            float Lift(int s)=>Ramp(.43f,.84f,Vector3.Dot(up,Unit(Centre(s*.429f,1.38f)-Centre(s*.31f,1.38f))));
            float left=Lift(-1),right=Lift(1);
            if(left+right==0)return;
            foreach(int i in order){
                var r=rest[i]/height;
                float u=Mathf.Abs(r.x);
                float side=r.x<0?left:right;
                hit[i]=side*Ramp(.147f,.199f,u)*Ramp(.329f,.264f,u)
                    *Ramp(1.207f,1.276f,r.y)*Ramp(1.402f,1.345f,r.y)
                    *Ramp(.081f,.04f,Mathf.Abs(r.z))*Ramp(.048f,.007f,r.z);
            }
            for(int pass=0;pass<5;pass++){
                foreach(int i in order){
                    if(hit[i]==0)continue;
                    Vector3 centre=default;
                    foreach(int j in links[i])centre+=x[j]-x[i];
                    float d=Vector3.Dot(centre/links[i].Count,norm[i]);
                    float gap=body.Distance(x[i],out _)-gauge[i];
                    float q=Mathf.Max(.0048f-gap,d*.33f+.00115f);
                    tmp[i]=x[i]+norm[i]*(Mathf.Clamp(q,-.00045f,.0014f)*hit[i]);
                }
                foreach(int i in order)if(hit[i]>0)x[i]=tmp[i];
                Normals(false);
            }
        }
    }

    public sealed partial class Figure
    {
        bool woodlandBound;
        void BindWoodlandMaps()
        {
            if(woodlandBound)return;
            foreach(string name in new[]{"UniformNormal","UniformDye"}){
                var texture=Resources.Load<Texture2D>("Humagen/Woodland/"+name);
                if(!texture)throw new InvalidOperationException("Missing uniform atlas "+name);
                clothing.SetTexture("_"+name,texture);
            }
            woodlandBound=true;
        }

        internal sealed partial class Tailor
        {
            [Garments]
            static IEnumerable<GarmentDef> WoodlandKit()
            {
                yield return new GarmentDef("wood-coat",Slot.Jacket,2,PapaNov.Humagen.Fit.Loose,.029f,.00084f,
                    t=>t.WoodlandCut(true),new Coverage(Region.Trunk,BodyField.T(Region.Trunk,.932f)),
                    new Coverage(Region.ArmL,BodyField.T(Region.ArmL,.915f)),
                    new Coverage(Region.ArmR,BodyField.T(Region.ArmR,.915f)),
                    new Coverage(Region.Neck,0,BodyField.T(Region.Neck,1.505f))){
                    parts=GarmentParts.Long|GarmentParts.Pocket};
                yield return new GarmentDef("wood-pants",Slot.Trousers,2,PapaNov.Humagen.Fit.Loose,.016f,.00084f,
                    t=>t.WoodlandCut(false),new Coverage(Region.Trunk,0,BodyField.T(Region.Trunk,1.044f)),
                    new Coverage(Region.LegL,BodyField.T(Region.LegL,.133f)),
                    new Coverage(Region.LegR,BodyField.T(Region.LegR,.133f))){parts=GarmentParts.Pocket};
            }

            bool SingleWoodland=>outfit.items.Length==1;
            bool WoodlandPressed=>outfit.Has(Slot.Armor)||outfit.Has(Slot.Vest);
            bool WoodlandTucked=>WoodlandPressed&&Worn(Slot.Trousers)?.id=="wood-pants"
                &&Worn(Slot.Jacket)?.id=="wood-coat";

            const float WoodlandWrist=.539f;
            // A cuff rides up the forearm as the sleeve is pulled overhead.
            // Apply the same shortening to the last mesh loop and the six
            // sewn-on rings, including the barycentric tab/button anchors.
            Vector3 WoodlandCuffPull(float x)
            {
                float reach=(Mathf.Abs(x)-rig.Bind[8].x)/rig.ArmScale;
                return Vector3.left*(Mathf.Sign(x)*.016f*rig.ArmScale*Smooth(.326f,.492f,reach));
            }
            float WoodlandStation(Vector3 q)=>.2f+(Mathf.Abs(q.x)-rig.Bind[8].x)/rig.ArmScale;
            // Graded coordinates of the spread pattern. Keep the two
            // walls identical so that the print also wraps the edge.
            Color WoodlandCoatChart(Vector3 q)=>new Color(
                Mathf.Clamp01(.5f+2*(q.y-rig.ShoulderY)),Mathf.Clamp01(WoodlandStation(q)),
                rig.PatternY(q.y)-.9f,.14f);
            // The free waistband can rise above the hip fold. Under a
            // carrier its top edge must fit below the lower chest strap.
            // A foam belt bears directly on the jacket, below the carrier belt.
            bool WoodlandPlate=>outfit.Has(Slot.Armor);
            float WoodlandWaist=>WoodlandTucked?(WoodlandPlate?1.052f:1.044f):Worn(Slot.Jacket)?.id=="wood-coat"?1.056f:1.123f;

            // Distances are measured in the actual spread pose. The spread
            // deltoid can be higher than the neckline on a stocky character.
            float WoodlandEdge(Vector3 p,bool coat,bool stand=false)
            {
                if(!coat){
                    float ankle=outfit.Has(Slot.Shoes)&&outfit.tuck==PapaNov.Humagen.Tuck.InsideBoot?.166f:.133f;
                    return Mathf.Min(p.y-rig.BodyY(ankle),rig.BodyY(WoodlandWaist)-p.y);
                }
                float x=Mathf.Abs(p.x);
                float cuff=rig.Bind[8].x+WoodlandWrist*rig.ArmScale-x;
                float neck=rig.BodyY(1.496f)-p.y-.017f*Smooth(.003f,.050f,p.z)
                    +.21f*Smooth(.092f,.142f,x/rig.Dims.NeckWidth);
                // Without a layered support the nape can double back over
                // the trapezius. Move the stand seam off that local crest
                // while retaining the rolled top edge and front notch.
                if(stand && SingleWoodland)neck+=.014f*Smooth(-.019f,-.061f,p.z)
                    *Smooth(.015f,.082f,x/rig.Dims.NeckWidth);
                // Leave 11–19 mm inside either belt. The lower foam
                // belt still needs the same clearance to a raised thigh.
                float height=WoodlandTucked?1.033f:1.012f;
                float tail=p.y-rig.BodyY(height)+.013f*Smooth(-.025f,-.111f,p.z);
                return Mathf.Min(cuff,Mathf.Min(neck,tail));
            }
            float WoodlandMargin(Vector3 p)
            {
                bool coat=Worn(Slot.Jacket)?.id=="wood-coat";
                bool pants=Worn(Slot.Trousers)?.id=="wood-pants";
                // The belt join is internal when the suit is complete.
                if(coat&&pants&&p.y>rig.BodyY(.937f)&&p.y<rig.BodyY(1.059f))return .05f;
                float top=coat?WoodlandEdge(p,true):-1;
                if(coat&&!pants)top=Mathf.Min(top,p.y-rig.BodyY(1.012f)-.059f*Smooth(.001f,.068f,p.z));
                return Mathf.Max(top,pants?WoodlandEdge(p,false):-1);
            }

            // Cut ease is radial, i.e. 29 mm adds about 18 cm around the
            // chest. The cap, gussets and inside seams yield first. Free
            // cloth hangs between tension points, in particular at the waist.
            float WoodlandEase(Vector3 p,Vector3 n,float margin,bool coat,out float freedom)
            {
                float x=Mathf.Abs(p.x),y=rig.PatternY(p.y),z=p.z;
                float slope=Mathf.Sign(p.x);
                float depth;
                if(coat){
                    float reach=(x-rig.Bind[8].x)/rig.ArmScale;
                    float arm=Smooth(-.045f,.048f,reach)*Smooth(1.22f,1.335f,y);
                    float cap=Smooth(1.31f,1.445f,y)*Smooth(.10f,.018f,reach);
                    float pit=Smooth(1.20f,1.35f,y)*Smooth(.116f,.022f,Mathf.Abs(reach))
                        *Smooth(.094f,.029f,Mathf.Abs(z));
                    float back=Smooth(0,-.048f,z);
                    float drape=item.ease+.016f*Bell(y-1.132f,.127f)-.005f*back;
                    drape+=.0055f*Bell(y-.99f,.085f);
                    drape+=Drape(p.x,y,back)*1.34f+.0027f*Mathf.Sin(78*p.x+27*z+6*y);
                    float throat=Smooth(1.416f,1.494f,y)*Smooth(.132f,.069f,x);
                    float body=Mathf.Lerp(drape,.009f,cap);
                    body=Mathf.Lerp(body,.013f+.006f*Bell(margin-.012f,.014f),throat);
                    // Ease into the hem binding. A short drawcord in the
                    // back gathers the surplus, leaving the belly free.
                    float draw=Smooth(1.136f,1.015f,y)*Mathf.Lerp(.56f,1,Smooth(.048f,-.045f,z));
                    body=Mathf.Lerp(body,.013f+.002f*Mathf.Cos(124*p.x),draw);
                    float squeeze=WoodlandPressed?Smooth(WoodlandTucked?.91f:1.018f,WoodlandTucked?.956f:1.06f,y):0;
                    body=Mathf.Lerp(body,.00325f,squeeze);
                    float elbow=Bell(reach-.307f,.091f);
                    float gather=Bell(reach-.436f,.046f);
                    float v=reach+.27f*z+.24f*(p.y-rig.ShoulderY)+.006f*slope;
                    // A close upper arm and an articulated elbow. The
                    // forearm only blouses just above the buttoned band.
                    float biceps=Smooth(.002f,.061f,reach)*Smooth(.288f,.193f,reach);
                    float sleeve=.0126f-.0057f*biceps-.0031f*elbow+.0043f*gather+.0016f*Mathf.Sin(77*z+reach*14+slope)
                        +(.0021f*elbow+.0043f*gather)*(Mathf.Sin(109*v)+.42f*Mathf.Sin(153*v+51*z));
                    sleeve=Mathf.Lerp(sleeve,.0095f,Smooth(.434f,.478f,reach));
                    float inside=Smooth(.11f,-.72f,n.y)*Smooth(.32f,.084f,reach);
                    sleeve=Mathf.Lerp(sleeve,.0042f,inside);
                    depth=Mathf.Lerp(body,sleeve,arm);
                    depth=Mathf.Lerp(depth,WoodlandPressed?.0032f:.0042f,pit);
                    freedom=(1-pit)*Mathf.Lerp((1-draw*.8f)*(1-squeeze)*(1-cap*.89f),1-inside,arm);
                }else{
                    float leg=Smooth(.90f,.66f,y);
                    float waist=Smooth(.942f,1.004f,y);
                    float crotch=Smooth(.066f,.013f,x)*Smooth(.95f,.825f,y);
                    float pinch=Smooth(.57f,.678f,y)*Smooth(.938f,.824f,y)*Smooth(.018f,.087f,z);
                    float ankle=Smooth(.184f,.158f,y);
                    float fold=y+.33f*z+.22f*p.x+.006f*slope;
                    float knee=Bell(y-.502f,.088f),stack=Bell(y-.222f,.071f);
                    float thigh=Smooth(.537f,.704f,y)*Smooth(.955f,.819f,y);
                    float outer=Smooth(.07f,.165f,x/rig.HipScale);
                    float full=Smooth(.965f,1.061f,rig.HipScale);
                    depth=item.ease+.0008f*leg+.003f*stack+.005f*knee
                        +(.0028f*knee+.0049f*stack)*Mathf.Sin(fold*103+Mathf.Sin(48*x))
                        +.0021f*leg*Mathf.Cos(87*p.x+38*z+11*y);
                    // The side cargo already adds bulk. Following the
                    // straight trouser block, keep 8–11 mm on the thigh
                    // and drop a curtain towards the reinforced knee.
                    depth=Mathf.Lerp(depth,.0105f-.0031f*outer*full,thigh);
                    depth=Mathf.Lerp(depth,.0062f,thigh*Smooth(.077f,.025f,x));
                    depth=Mathf.Lerp(depth,.012f,ankle);
                    depth=Mathf.Lerp(depth,.006f,pinch);
                    depth=Mathf.Lerp(depth,WoodlandTucked?.012f:.0075f,waist);
                    depth=Mathf.Lerp(depth,.00265f,crotch);
                    freedom=(1-crotch)*(1-pinch)*(1-waist)*(1-.65f*thigh*outer);
                }
                // Keep room for the neoprene when worn as a base layer.
                return depth+(outfit.Has(Slot.Suit)?.007f:0);
            }

            // Move both walls of the fold by the same amount. At flexion
            // release the front of the knee and take up the cloth behind it.
            readonly List<(int k,Vector3 d,bool arm)> woodlandFolds=new List<(int,Vector3,bool)>();
            readonly List<(int k,Vector3 d)> woodlandHip=new List<(int,Vector3)>();
            readonly List<(int k,Vector3 d)> woodlandLift=new List<(int,Vector3)>();
            readonly List<(int k,Vector3 d)> woodlandDrop=new List<(int,Vector3)>();
            void WoodlandShapes(Mesh mesh)
            {
                if(woodlandDrop.Count>0)
                for(int side=-1;side<=1;side+=2){
                    Array.Clear(shape,0,shape.Length);
                    foreach(var f in woodlandDrop)if(side*vertices[f.k].x>0)shape[f.k]=shape[f.k+1]=f.d;
                    mesh.AddBlendShapeFrame(side<0?"Woodland.Drop.L":"Woodland.Drop.R",100,shape,null,null);
                }
                if(woodlandLift.Count>0)
                for(int side=-1;side<=1;side+=2){
                    Array.Clear(shape,0,shape.Length);
                    foreach(var f in woodlandLift)if(side*vertices[f.k].x>0)shape[f.k]=shape[f.k+1]=f.d;
                    mesh.AddBlendShapeFrame(side<0?"Woodland.Lift.L":"Woodland.Lift.R",100,shape,null,null);
                }
                if(woodlandHip.Count>0)
                for(int side=-1;side<=1;side+=2){
                    Array.Clear(shape,0,shape.Length);
                    foreach(var f in woodlandHip){
                        float influence=Smooth(-.044f,.044f,side*vertices[f.k].x);
                        shape[f.k]=shape[f.k+1]=influence*f.d;
                    }
                    mesh.AddBlendShapeFrame(side<0?"Woodland.Hip.L":"Woodland.Hip.R",100,shape,null,null);
                }
                if(woodlandFolds.Count==0)return;
                for(int side=-1;side<=1;side+=2)
                foreach(bool arm in new[]{false,true}){
                    Array.Clear(shape,0,shape.Length);
                    bool any=false;
                    foreach(var f in woodlandFolds){
                        if(f.arm!=arm||vertices[f.k].x*side<=0)continue;
                        shape[f.k]=shape[f.k+1]=f.d;
                        any=true;
                    }
                    if(any)mesh.AddBlendShapeFrame((arm?"Woodland.Elbow.":"Woodland.Knee.")+(side<0?"L":"R"),100,shape,null,null);
                }
            }

            void WoodlandCut(bool coat)
            {
                var surface=field.Surface;
                var faces=surface.Cut(outfit);
                var nodes=surface.nodes;
                int count=nodes.Count;
                var links=new List<int>[count];
                var normal=new Vector3[count];
                var tmp=new Vector3[count];
                var shell=new Vector3[count];
                var margin=new float[count];
                var loose=new float[count];
                var ease=new float[count];
                void Add(int a,int b,int c,Vector3 n){
                    (links[a]??=new List<int>(10)).Add(b);
                    links[a].Add(c);
                    normal[a]+=n;
                }
                foreach(var f in faces){
                    var a=nodes[f.a].p;
                    var n=Vector3.Cross(nodes[f.b].p-a,nodes[f.c].p-a);
                    Add(f.a,f.b,f.c,n);Add(f.b,f.c,f.a,n);Add(f.c,f.a,f.b,n);
                }
                for(int i=0;i<count;i++){
                    if(links[i]==null)continue;
                    normal[i]/=Mathf.Max(1e-14f,normal[i].magnitude);
                    margin[i]=WoodlandEdge(nodes[i].p,coat,stand:true);
                }
                // A local high point on the trapezius can cross the
                // neckline in isolation. Keep that triangle fan intact:
                // otherwise the collar sprouts an extra narrow tube.
                if(coat)for(int i=0;i<count;i++){
                    if(links[i]==null || margin[i]>=0 || Mathf.Abs(nodes[i].p.x)>.145f ||
                        nodes[i].p.y<rig.BodyY(1.403f))continue;
                    float closest=float.PositiveInfinity;
                    foreach(int j in links[i])closest=Mathf.Min(closest,margin[j]);
                    if(closest>0)margin[i]=closest;
                }
                // Diffuse directions before inflating. In concave regions
                // unfiltered normals cross before the seam allowance is met.
                var original=(Vector3[])normal.Clone();
                for(int pass=0;pass<9;pass++){
                    for(int i=0;i<count;i++){
                        var adj=links[i];if(adj==null)continue;
                        Vector3 mean=default;
                        foreach(int j in adj)mean+=normal[j];
                        tmp[i]=(normal[i]*.58f+mean/adj.Count).normalized;
                    }
                    (normal,tmp)=(tmp,normal);
                }
                for(int i=0;i<count;i++){
                    if(links[i]==null)continue;
                    var p=nodes[i].p;
                    // Side normals converge into the centre back fold.
                    // Fan them out over the seat before adding ease, so
                    // neighbouring columns cannot swap sides at the hem.
                    float station=rig.PatternY(p.y);
                    float seat=Smooth(.064f,.019f,Mathf.Abs(p.x))*Smooth(-.047f,-.079f,p.z)
                        *Smooth(.72f,.857f,station)*Smooth(1.124f,.992f,station);
                    normal[i]=Vector3.Lerp(normal[i],Vector3.back,seat).normalized;
                    float d=WoodlandEase(p,normal[i],margin[i],coat,out loose[i]);
                    // Keep the local expansion below the radius of tight bends.
                    float flat=Smooth(.53f,.963f,Vector3.Dot(normal[i],original[i]));
                    float y=rig.PatternY(p.y);
                    if(coat&&y<1.264f)flat=1;
                    flat=Mathf.Max(flat,seat);
                    ease[i]=Mathf.Lerp(Mathf.Min(d,.0038f),d,flat);
                    shell[i]=p+normal[i]*ease[i];
                }

                // The body and edge weights are constant across all 18 passes.
                // Pack links in traversal order to keep the original sum order.
                var spans=new (int index,float weight,float limit)[faces.Count*6];
                var offsets=new int[count+1];
                var sums=new float[count];
                int cursor=0;
                for(int i=0;i<count;i++){
                    offsets[i]=cursor;
                    if(links[i]==null || margin[i]<-.08f)continue;
                    var p=nodes[i].p;
                    foreach(int j in links[i]){
                        var ab=nodes[j].p-p;
                        float span=ab.magnitude;
                        float w=1+.94f*Smooth(.84f,.14f,Mathf.Abs(ab.y)/Mathf.Max(1e-6f,span));
                        spans[cursor++]=(j,w,span*1.26f+.001f);
                        sums[i]+=w;
                    }
                }
                offsets[count]=cursor;
                for(int pass=0;pass<18;pass++){
                    for(int i=0;i<count;i++){
                        int endEdge=offsets[i+1];
                        int firstEdge=offsets[i];
                        var origin=shell[i];
                        if(firstEdge==endEdge){tmp[i]=origin;continue;}
                        float ax=0,ay=0,az=0,lx=0,ly=0,lz=0;
                        for(int k=firstEdge;k<endEdge;k++){
                            ref readonly var edge=ref spans[k];
                            var point=shell[edge.index];
                            float dx=point.x-origin.x,dy=point.y-origin.y,dz=point.z-origin.z;
                            ax+=edge.weight*dx;ay+=edge.weight*dy;az+=edge.weight*dz;
                            float d2=dx*dx+dy*dy+dz*dz;
                            if(d2<=edge.limit*edge.limit)continue;
                            float t=1-edge.limit/Mathf.Sqrt(d2);
                            lx+=t*dx;ly+=t*dy;lz+=t*dz;
                        }
                        var mean=new Vector3(ax,ay,az);
                        var limit=new Vector3(lx,ly,lz);
                        var delta=.56f*mean/sums[i]+.28f*limit/(endEdge-firstEdge);
                        var p=nodes[i].p;var n=normal[i];
                        float shift=Vector3.Dot(origin-p+delta,n);
                        float room=ease[i], weight=loose[i];
                        float lower=room*(1-.22f*weight);
                        float lift=Mathf.Clamp(shift,lower,room+.0014f+.023f*weight);
                        tmp[i]=p+lift*n;
                    }
                    (shell,tmp)=(tmp,shell);
                }

                // On a hanging trouser leg the grain runs downwards, so a
                // narrow section below the thigh does not pinch in again at
                // the knee. Propagate support along each side separately.
                if(!coat){
                    var falling=new List<int>();
                    for(int i=0;i<count;i++){
                        if(links[i]==null)continue;
                        float y=rig.PatternY(nodes[i].p.y);
                        if(y>.18f&&y<.85f)falling.Add(i);
                    }
                    falling.Sort((a,b)=>nodes[b].p.y.CompareTo(nodes[a].p.y));
                    foreach(int i in falling){
                        var p=nodes[i].p;
                        float y=rig.PatternY(p.y);
                        var across=new Vector3(normal[i].x,0,normal[i].z);
                        if(across.sqrMagnitude<.52f)continue;
                        across.Normalize();
                        float outside=Smooth(.042f,.107f,Mathf.Abs(p.x)/rig.HipScale);
                        float w=outside*Smooth(.85f,.60f,y)*Smooth(.18f,.31f,y);
                        float taper=Mathf.Lerp(.122f,.081f,Smooth(.33f,.57f,y));
                        float rise=0;
                        foreach(int j in links[i]){
                            var above=nodes[j].p;
                            if(above.x*p.x<0||above.y<p.y+.001f)continue;
                            rise=Mathf.Max(rise,Vector3.Dot(across,shell[j]-shell[i])-taper*(above.y-p.y));
                        }
                        float slack=ease[i]+.019f-(shell[i]-p).magnitude;
                        shell[i]+=across*(w*Mathf.Clamp(rise,0,Mathf.Max(0,slack)));
                    }
                    // At the fork two adjacent columns of the morphed
                    // chart may trade places. Straighten just the 12 mm
                    // centre seam, retaining longitudinal tension and
                    // dropping the seam allowance away from the saddle.
                    var centreLine=(Vector3[])shell.Clone();
                    for(int pass=0;pass<2;pass++){
                        for(int i=0;i<count;i++){
                            var adj=links[i];if(adj==null)continue;
                            var p=centreLine[i];
                            tmp[i]=shell[i];
                            if(Mathf.Abs(p.x)>=.006f)continue;
                            float y=rig.PatternY(p.y);
                            float w=Smooth(.006f,.00204f,Mathf.Abs(p.x))*Smooth(.65f,.782f,y)
                                *Smooth(1.04f,.885f,y)*Smooth(.089f,.042f,p.z);
                            if(w<=0)continue;
                            float sum=0;
                            foreach(int j in adj)sum+=shell[j].x;
                            tmp[i].x+=.69f*w*(sum/adj.Count-shell[i].x);
                            if(pass==1)tmp[i]+=new Vector3(0,normal[i].y,normal[i].z)*(.0017f*w);
                        }
                        (shell,tmp)=(tmp,shell);
                    }
                }

                // Fair the unsupported fabric from the chest to the hem.
                // Use the displaced neighbours rather than the local body
                // normal as a guide so the button stand bridges hollows.
                if(coat&&!WoodlandPressed){
                    for(int pass=0;pass<11;pass++){
                        for(int i=0;i<count;i++){
                            var adj=links[i];
                            if(adj==null)continue;
                            var p=nodes[i].p;
                            float y=rig.PatternY(p.y);
                            float w=Smooth(.915f,1.006f,y)*Smooth(1.411f,1.265f,y)
                                *Smooth(.031f,-.025f,Mathf.Abs(p.x)-rig.Bind[8].x);
                            var value=tmp[i]=shell[i];
                            if(w<=0)continue;
                            Vector3 mean=default;
                            float total=0;
                            foreach(int j in adj){
                                var e=nodes[j].p-p;
                                float weight=1+1.6f*Smooth(.2f,.85f,Mathf.Abs(e.y)/Mathf.Max(.001f,e.magnitude));
                                mean+=weight*(shell[j]-value);total+=weight;
                            }
                            float step=Vector3.Dot(mean/total,normal[i]);
                            float current=Vector3.Dot(value-p,normal[i]);
                            float limit=WoodlandEase(p,normal[i],margin[i],true,out _);
                            float freeSpan=Mathf.Lerp(.004f,.039f,loose[i]);
                            tmp[i]+=w*normal[i]*Mathf.Clamp(step*.74f,.75f*limit-current,freeSpan+limit-current);
                        }
                        (shell,tmp)=(tmp,shell);
                    }
                }
                int first=triangles.Count;
                var made=new Dictionary<(int,int),int>();
                var drop=new Dictionary<int,Vector3>();
                int Point(int a,int b){
                    if(a>b)(a,b)=(b,a);
                    if(made.TryGetValue((a,b),out int k))return k;
                    float t=a==b?0:Mathf.InverseLerp(margin[a],margin[b],0);
                    var s=Stitch.Between(new Stitch(shell[a],normal[a],nodes[a].weight),
                        new Stitch(shell[b],normal[b],nodes[b].weight),t);
                    float edge=a==b?margin[a]:0;
                    float fold=Smooth(.011f,.002f,edge);
                    float free=Mathf.Lerp(loose[a],loose[b],t);
                    var q=s.p;
                    float gauge=item.thickness+.00135f*fold;
                    float station=coat?WoodlandStation(q)-.5f:rig.PatternY(q.y)-.50f;
                    var dye=coat?WoodlandCoatChart(q):new Color(
                        .5f+q.x/rig.HipScale,(station+.4f)/1.04f,free,.14f);
                    k=StitchPair(s.Raise(fold*.0017f),gauge,dye,Textile.Woodland,
                        new Vector4(q.x,q.y,q.z,(coat?1:2)+edge),dark:1);
                    made.Add((a,b),k);
                    int id=t<.5f?a:b;
                    // The hip fold is solved on the skin, including the pinched
                    // area between thigh and abdomen. Let the waistband slide
                    // across it using its own lift and the posed support below.
                    if(coat && q.y>rig.BodyY(1.19f) && remap.TryGetValue(id,out int source)){
                        twins.Add(new Vector2Int(k,source));twins.Add(new Vector2Int(k+1,source));
                        if(source>=seam&&surface.down!=null)drop.Add(k,surface.down[id]);
                    }
                    var skin=Vector3.Lerp(nodes[a].p,nodes[b].p,t);
                    float y=rig.PatternY(skin.y);
                    float offset=Vector3.Dot(vertices[k]-skin,s.n);
                    if(coat){
                        // As the arm passes the ear the top of the sleeve
                        // rolls towards the elbow. A lateral extension in
                        // the bind frame becomes lift on the raised arm.
                        float reach=(Mathf.Abs(skin.x)-rig.Bind[8].x)/rig.ArmScale;
                        float cap=Smooth(-.106f,-.029f,reach)*Smooth(.151f,.060f,reach)
                            *Smooth(1.262f,1.376f,y)*ArmShare(s.w);
                        // The raised deltoid also rolls the forward cap
                        // towards the neck. Allow extra room on that arc
                        // without lifting the neighbouring collar stand.
                        float shoulder=Mathf.Abs(q.x)-rig.Bind[8].x;
                        float arc=Smooth(-.073f,-.030f,shoulder)*Smooth(.093f,.037f,shoulder)
                            *Smooth(-.09f,-.01f,q.y-rig.ShoulderY)*Smooth(-.039f,.031f,q.z);
                        var raised=WoodlandCuffPull(q.x);
                        if(cap>0||arc>0){
                            float tuck=Mathf.Min(0,.00194f-offset);
                            var delta=s.n*tuck+Vector3.right*(Mathf.Sign(skin.x)*.014f*Smooth(-.035f,.041f,skin.z));
                            var roll=new Vector3(-.001f*Mathf.Sign(skin.x),.005f,.0045f);
                            raised+=delta*cap+roll*arc;
                        }
                        // In abduction the lower armhole tensions the free
                        // side seam across the concavity below the pectoral.
                        // A cummerbund fixes that seam to the torso instead.
                        if(!WoodlandPressed){
                            float side=Smooth(-.102f,-.047f,reach)*Smooth(.06f,.016f,reach)
                                *Smooth(.098f,.028f,Mathf.Abs(q.z))*Bell(y-1.288f,.087f)
                                *Smooth(1.355f,1.269f,y);
                            raised.x+=Mathf.Sign(q.x)*side*.014f;
                            // Round the transition into the inside sleeve.
                            // This axis becomes lateral as the arm rises.
                            float gusset=Smooth(.026f,.063f,reach)*Smooth(.167f,.090f,reach)
                                *Smooth(-.124f,-.063f,q.y-rig.ShoulderY)*Smooth(-.22f,-.76f,s.n.y);
                            raised.y-=.008f*gusset;
                        }
                        if(raised.sqrMagnitude>1e-12f)woodlandLift.Add((k,raised));
                    }
                    if(Mathf.Abs(station)<(coat?.116f:.271f)){
                        float inside=Smooth(-.025f,.032f,coat?q.z:-q.z);
                        float across=coat?q.y:q.x;
                        float wave=Mathf.Cos(132*station+39*across+19*q.z+Mathf.Sin(across*68));
                        // Narrow ridges gather surplus on the compressed
                        // half, broad creases run across the opposite face.
                        float ridge=.5f+.5f*wave;
                        float d=Bell(station,.079f)*Mathf.Lerp(.0017f+.0015f*wave,-.004f+.009f*ridge*ridge,inside)*free;
                        // In a deep bend the rear of the trouser leg is
                        // flattened between calf and thigh. Leave the front
                        // free to extend around the patella.
                        if(!coat){
                            float medial=Smooth(.084f,.036f,Mathf.Abs(skin.x)/rig.HipScale);
                            float press=Smooth(.266f,.334f,y)*Smooth(.761f,.666f,y)
                                *Smooth(.018f+.016f*medial,-.015f+.007f*medial,skin.z);
                            float room=.00101f+.000075f*wave+(outfit.Has(Slot.Suit)?.0047f:0);
                            d=Mathf.Lerp(d,Mathf.Min(0,room-offset),press);
                        }
                        woodlandFolds.Add((k,s.n*d,coat));
                    }
                    if(y>.61f&&y<1.19f){
                        // On the front hip flexion closes the gap between
                        // abdomen and thigh. Collapse the free span, never
                        // reverse the order of the waistband and the jacket.
                        float seat=Smooth(.627f,.739f,y)*Smooth(1.17f,1.026f,y);
                        float front=Smooth(-.006f,.042f,skin.z);
                        float side=Smooth(.14f,.188f,Mathf.Abs(skin.x)/rig.HipScale);
                        float pressure=seat*Mathf.Max(front,.94f*side);
                        bool inside=coat==WoodlandTucked;
                        float room=(inside?.00122f:.00369f)+.00135f*fold;
                        if(outfit.Has(Slot.Suit))room+=.0048f;
                        var push=s.n*(pressure*Mathf.Min(0,room-offset));
                        if(!coat){
                            float x=Mathf.Abs(skin.x)/rig.HipScale;
                            float whisker=Bell(y-.792f-.47f*x,.069f)*Smooth(.018f,.096f,x)
                                *Smooth(.21f,.146f,x)*Smooth(.012f,.059f,skin.z);
                            float crest=.5f+.5f*Mathf.Cos(138*y-52*x+Mathf.Sin(x*62));
                            push+=s.n*(whisker*crest*crest*.0026f);
                        }
                        // Take up the waistband together with the tucked
                        // jacket so neither front is trapped in the hip fold.
                        if(WoodlandTucked){
                            float bulk=Smooth(.001f,.013f,rig.Dims.Belly);
                            // The bend is tangential near the centre only.
                            // Keep the crotch fixed and give the high hip
                            // room across the grain as its girth increases.
                            float x=Mathf.Abs(skin.x);
                            float band=.073f+.036f*bulk;
                            float ride=(.0205f+.003f*Smooth(.5f,.85f,rig.Dims.Muscle)+.023f*bulk)
                                *front*Smooth(.95f,1.021f,y)*Smooth(1.188f,1.058f,y)*Smooth(band+.087f,band,x);
                            push+=(Vector3.up+Vector3.forward*(.13f*(1-bulk)))*ride;
                            // Roll the side of the waistband over the
                            // tucked edge on flexion, including the lining.
                            if(!coat){
                                float facing=.0017f+.0008f*bulk+(.0025f+.0042f*bulk)*Smooth(.085f,.131f,x);
                                push+=s.n*(facing*front*Smooth(.931f,.966f,y)*Smooth(1.082f,1.043f,y));
                            }
                            float give=front*Smooth(.918f,.948f,y)*Smooth(1.009f,.964f,y)*Smooth(.088f,.134f,x);
                            push.x+=Mathf.Sign(skin.x)*(.0035f+.006f*bulk)*give;
                        }else if(!WoodlandPressed){
                            float slide=Smooth(1.183f,1.018f,y)*front*Smooth(.856f,1.012f,y);
                            if(coat){
                                // The free hem must clear the rising thigh. Also
                                // lift the placket and its seam in a deep bend.
                                float lift=.041f+.037f*Smooth(.014f,.074f,Mathf.Abs(skin.x));
                                push+=(Vector3.up+.16f*s.n)*(lift*slide);
                            }
                            else if(Worn(Slot.Jacket)?.id=="wood-coat")push+=Vector3.up*(.007f*slide);
                        }
                        if(push.sqrMagnitude>1e-12f)woodlandHip.Add((k,push));
                    }
                    return k;
                }
                var polygon=new int[4];
                int length=0;
                void Clip(int a,int b){
                    if(margin[a]>=0)polygon[length++]=Point(a,a);
                    if(margin[a]*margin[b]<0)polygon[length++]=Point(a,b);
                }
                foreach(var f in faces){
                    length=0;
                    Clip(f.a,f.b);Clip(f.b,f.c);Clip(f.c,f.a);
                    for(int j=2;j<length;j++)Slice(polygon[0],polygon[j-1],polygon[j]);
                }
                if(coat)WoodlandCuffs();
                int end=triangles.Count;
                if(coat)WoodlandCollar();
                BindEdges();
                WoodlandDetails(coat,first,end,drop);
            }

            // The linked garment mesh ends at the last complete forearm
            // loop, several cm short of the wrist. Continue that actual
            // loop around the wrist, as in the extended sleeve pattern.
            readonly Vector3[] woodlandCuffAxis=new Vector3[2];
            void WoodlandCuffs()
            {
                for(int side=-1;side<=1;side+=2){
                    float arm=rig.Bind[8].x,reach=rig.ArmScale;
                    float end=arm+WoodlandWrist*reach;
                    var rim=new List<(int a,int b)>();
                    Vector3 start=default;
                    foreach(var (a,b) in outline.Keys){
                        if(side*vertices[a].x<arm+.401f*reach||side*vertices[b].x<arm+.401f*reach)continue;
                        rim.Add((a,b));start+=vertices[a];
                    }
                    if(rim.Count==0)continue;
                    start/=rim.Count;
                    if(end-side*start.x<.012f)continue;
                    var sample=new List<Vector3>();
                    Vector3 centre=default;
                    foreach(var node in field.Surface.nodes){
                        if(node.part!=(side<0?Region.ArmL:Region.ArmR))continue;
                        if(Mathf.Abs(side*node.p.x-end)>.018f)continue;
                        sample.Add(node.p);centre+=node.p;
                    }
                    centre=sample.Count>0?centre/sample.Count:start;
                    centre.x=side*end;
                    woodlandCuffAxis[side<0?0:1]=centre;
                    const int rings=6;
                    var arcs=new Dictionary<int,int>();
                    foreach(var (i,_) in rim){
                        var p=vertices[i];
                        var axis=p-start;axis.x=0;
                        float radius=axis.magnitude;
                        var n=axis.normalized;
                        float support=.023f*rig.ArmGirth;
                        foreach(var v in sample)support=Mathf.Max(support,Vector3.Dot(n,v-centre));
                        float target=Mathf.Max(.8f*radius,support+.008f+(outfit.Has(Slot.Suit)?.0065f:0));
                        var uv=cloth[i];
                        uv.w=1+end-side*p.x;
                        cloth[i]=cloth[i+1]=uv;
                        arcs.Add(i,vertices.Count);
                        for(int j=1;j<=rings;j++){
                            float t=(float)j/rings;
                            float gather=.0011f*Bell(t-.21f,.18f)+.0014f*Bell(t-.98f,.11f);
                            var q=Vector3.Lerp(p,centre+n*target,t)+gather*n;
                            int k=StitchPair(new Stitch(q,n,weights[i]),.0018f,
                                WoodlandCoatChart(q),Textile.Woodland,
                                new Vector4(q.x,q.y,q.z,1+end-side*q.x),dark:1);
                            woodlandLift.Add((k,WoodlandCuffPull(q.x)));
                            twins.Add(new Vector2Int(k,i));twins.Add(new Vector2Int(k+1,i));
                        }
                    }
                    foreach(var (a,b) in rim){
                        int ka=arcs[a],kb=arcs[b];
                        Swatch(b,a,ka,kb);
                        for(int j=1;j<rings;j++,ka+=2,kb+=2)Swatch(kb,ka,ka+2,kb+2);
                    }
                }
            }

            // Build the stand from the actual clipped throat loop, with
            // shared sides and a rolled top edge. Maintain clearance for
            // neck motion and give the front a low, notched closure.
            void WoodlandCollar()
            {
                var rim=new List<(int a,int b)>();
                foreach(var edge in outline.Keys){
                    var p=vertices[edge.Item1];
                    if(Mathf.Abs(p.x)<.145f&&p.y>rig.BodyY(1.403f))rim.Add(edge);
                }
                var band=new Dictionary<int,int>();
                int Raise(int i){
                    if(band.TryGetValue(i,out int k))return k;
                    var p=vertices[i];
                    var radial=new Vector3(p.x,0,p.z+.004f);
                    float front=Smooth(.013f,.067f,p.z);
                    float notch=front*Smooth(.024f,0,Mathf.Abs(p.x));
                    float h=rig.BodyY(1.521f)-.018f*front-.009f*notch;
                    float radius=Mathf.Max(.080f*rig.Dims.NeckWidth+.005f,radial.magnitude*.966f);
                    var normal=radial.normalized;
                    var q=normal*radius;
                    q.z-=.004f;
                    q.y=Mathf.Max(h,p.y+.012f);
                    var w=weights[i];
                    var uv=cloth[i];uv.w=1.031f;
                    cloth[i]=cloth[i+1]=uv;
                    for(int j=1;j<=4;j++){
                        float t=j*.25f;
                        // Rise clear of the shoulder before rolling out.
                        // A linear radial step can invert the short faces
                        // spanning the back neck on a broad trapezius.
                        var pt=Vector3.Lerp(p,q,Smooth(0,1,t))+normal*(.0021f*t*Mathf.Sin(t*Mathf.PI));
                        pt.y=Mathf.Lerp(p.y,q.y,t);
                        int v=StitchPair(new Stitch(pt,normal,w),.0024f,WoodlandCoatChart(pt),Textile.Woodland,
                            new Vector4(pt.x,pt.y,pt.z,1+.031f*(1-t)),dark:1);
                        if(j==1)band.Add(i,k=v);
                        twins.Add(new Vector2Int(v,i));twins.Add(new Vector2Int(v+1,i));
                    }
                    return k;
                }
                foreach(var (a,b) in rim){
                    int left=Raise(b),right=Raise(a);
                    Swatch(b,a,right,left);
                    for(int j=0;j<3;j++,left+=2,right+=2)Swatch(left,right,right+2,left+2);
                }
            }

            // Every accessory is drafted against the final outside surface.
            // Bucket triangles along each limb, then ray the new seam lines
            // into those triangles. Barycentric skinning keeps the pleats
            // and their bindings moving with the fabric below.
            // Rectangles match UniformRect in FigureWoodland.cginc.
            enum UniformCut { LegL, LegR, Cargo, Cover, KneeL, KneeR, Loop, Tab,
                Name, SleeveL, SleeveR, Jacket, Upper, Lip, Breast, Flap, Placket, Yoke }

            void WoodlandDetails(bool coat,int first,int end,Dictionary<int,Vector3> drop)
            {
                var bins=new Dictionary<int,List<int>>();
                int Cell(float value)=>Mathf.FloorToInt(value*64);
                for(int i=first;i<end;i+=6){
                    var a=vertices[triangles[i]];var b=vertices[triangles[i+1]];var c=vertices[triangles[i+2]];
                    var lo=Vector3.Min(a,Vector3.Min(b,c));var hi=Vector3.Max(a,Vector3.Max(b,c));
                    void Span(float x,float y,int offset){
                        for(int j=Cell(x);j<=Cell(y);j++){
                            if(!bins.TryGetValue(j+offset,out var bucket))bins.Add(j+offset,bucket=new List<int>());
                            bucket.Add(i);
                        }
                    }
                    Span(lo.y,hi.y,0);
                    if(coat)Span(lo.x,hi.x,1000);
                }

                var motion=new Dictionary<int,Vector3>();
                foreach(var f in woodlandFolds)motion.Add(f.k,f.d);
                var hip=new Dictionary<int,Vector3>();
                foreach(var f in woodlandHip)hip.Add(f.k,f.d);
                var lift=new Dictionary<int,Vector3>();
                foreach(var f in woodlandLift)lift.Add(f.k,f.d);
                var bone=new float[rig.Bind.Length];
                // Region 0 torso, ±1 thigh, ±2 arm. Distances along an arm
                // increase towards the shoulder, in the same winding as a leg.
                (Stitch stitch,Vector3 flex,Vector3 seat,Vector3 up,Vector3 down) Project(int limb,float height,float angle){
                    bool sleeve=Math.Abs(limb)==2;
                    int side=Math.Sign(limb);
                    float x=sleeve?side*(rig.Bind[8].x-height):limb*.095f*rig.HipScale;
                    float y=sleeve?rig.ShoulderY+.009f:height;
                    var centre=new Vector3(x,y,sleeve?-.012f:0);
                    if(sleeve){
                        var wrist=woodlandCuffAxis[side<0?0:1];
                        if(wrist!=Vector3.zero)centre=Vector3.Lerp(centre,new Vector3(x,wrist.y,wrist.z),
                            Smooth(.36f,.494f,-height/rig.ArmScale));
                    }
                    var dir=(sleeve?Vector3.up*side:Vector3.right)*Mathf.Sin(angle)+Vector3.forward*Mathf.Cos(angle);
                    int key=sleeve?1000+Cell(x):Cell(y);
                    if(!bins.TryGetValue(key,out var candidates))return default;
                    float best=float.PositiveInfinity;
                    int hit=-1;float u=0,v=0;
                    foreach(int i in candidates){
                        var a=vertices[triangles[i]];
                        var ab=vertices[triangles[i+1]]-a;
                        var ac=vertices[triangles[i+2]]-a;
                        var h=Vector3.Cross(dir,ac);
                        float det=Vector3.Dot(ab,h);
                        if(det>=-1e-12f)continue;
                        var ap=centre-a;
                        float b=Vector3.Dot(ap,h)/det;
                        if(b<-.00003f||b>1.00003f)continue;
                        var q=Vector3.Cross(ap,ab);
                        float c=Vector3.Dot(dir,q)/det;
                        if(c<-.00003f||b+c>1.00003f)continue;
                        float t=Vector3.Dot(ac,q)/det;
                        if(t<=0||t>=best)continue;
                        best=t;hit=i;u=b;v=c;
                    }
                    if(hit<0)return default;
                    int ia=triangles[hit],ib=triangles[hit+1],ic=triangles[hit+2];
                    Array.Clear(bone,0,bone.Length);
                    Vector3 n=default,flex=default,seat=default,raise=default,lower=default;
                    void Sample(int k,float w){
                        var b=weights[k];bone[b.boneIndex0]+=w*b.weight0;bone[b.boneIndex1]+=w*b.weight1;
                        n+=w*(vertices[k]-vertices[k+1]).normalized;
                        if(motion.TryGetValue(k,out var d))flex+=d*w;
                        if(hip.TryGetValue(k,out var press))seat+=press*w;
                        if(lift.TryGetValue(k,out var roll))raise+=roll*w;
                        if(drop.TryGetValue(k,out var fall))lower+=fall*w;
                    }
                    Sample(ia,1-u-v);Sample(ib,u);Sample(ic,v);
                    int m=0,r=1;
                    if(bone[r]>bone[m])(m,r)=(r,m);
                    for(int j=2;j<bone.Length;j++){
                        if(bone[j]>bone[m]){r=m;m=j;}
                        else if(bone[j]>bone[r])r=j;
                    }
                    var wgt=Pair((J)m,(J)r,bone[r]/(bone[m]+bone[r]));
                    return (new Stitch(centre+best*dir,Vector3.Lerp(dir,n.normalized,.42f).normalized,wgt),
                        flex,seat,raise,lower);
                }

                // Carry every correction with the same barycentric anchor.
                // A nearest-vertex shoulder twin would introduce a step
                // across each crossed triangle when the arm comes down.
                void Attach(int k,Vector3 flex,Vector3 seat,Vector3 up,Vector3 down){
                    if(flex.sqrMagnitude>1e-12f)woodlandFolds.Add((k,flex,coat));
                    if(seat.sqrMagnitude>1e-12f)woodlandHip.Add((k,seat));
                    if(up.sqrMagnitude>1e-12f)woodlandLift.Add((k,up));
                    if(down.sqrMagnitude>1e-12f)woodlandDrop.Add((k,down));
                }

                // UV3.xy spans one cut. UV3.w identifies the trim to the
                // contact solver, independently of the subdivision count.
                void Panel(int limb,int nx,int ny,UniformCut cut,float gauge,int kind,
                    Func<float,float,(float h,float angle,float lift)> pattern,Color tint){
                    int stride=nx+1;
                    var samples=new (Stitch s,Vector3 d,Vector3 seat,Vector3 up,Vector3 down)[stride*(ny+1)];
                    for(int i=0;i<=ny;i++)
                    for(int j=0;j<=nx;j++){
                        var p=pattern((float)j/nx,(float)i/ny);
                        var sample=Project(limb,p.h,p.angle);
                        if(sample.stitch.n==Vector3.zero)return;
                        samples[i*stride+j]=(sample.stitch.Raise(p.lift),sample.flex,sample.seat,sample.up,sample.down);
                    }
                    for(int i=0;i<=ny;i++)
                    for(int j=0;j<=nx;j++){
                        var point=samples[i*stride+j];
                        float u=(float)j/nx,v=(float)i/ny;
                        int k=StitchPair(point.s,gauge,tint,Textile.Woodland,
                            new Vector4(u,v,(int)cut,kind));
                        Attach(k,point.d,point.seat,point.up,point.down);
                        if(i>0&&j>0)Swatch(k-2-2*stride,k-2*stride,k,k-2);
                    }
                    BindEdges();
                }

                // Moulded four-hole button on a short shank. All rings move
                // with one anchor, independently from the bending flap.
                void Button((Stitch stitch,Vector3 flex,Vector3 seat,Vector3 up,Vector3 down) p,float radius,float standOff){
                    var s=p.stitch;if(s.n==Vector3.zero)return;
                    var right=Vector3.Cross(Mathf.Abs(s.n.y)>.9f?Vector3.forward:Vector3.up,s.n).normalized;
                    var up=Vector3.Cross(s.n,right);
                    const int count=16;
                    int Ring(float r,float h){
                        int start=vertices.Count;
                        for(int i=0;i<(r>0?count:1);i++){
                            float a=Tau*i/count;
                            float u=Mathf.Cos(a)*r,v=Mathf.Sin(a)*r;
                            var pos=s.p+s.n*(standOff+h)+right*u+up*v;
                            int k=StitchPair(new Stitch(pos,s.n,s.w),.0012f,White,Textile.Woodland,
                                new Vector4(u,v,radius,7));
                            Attach(k,p.flex,p.seat,p.up,p.down);
                        }
                        return start;
                    }
                    int centre=Ring(0,.0018f),inner=Ring(.62f*radius,.0016f);
                    int lip=Ring(.82f*radius,.0023f),outer=Ring(radius,.00135f);
                    for(int i=0;i<count;i++){
                        int a=2*i,b=2*((i+1)%count);
                        Slice(centre,inner+a,inner+b);
                        Swatch(inner+a,lip+a,lip+b,inner+b);
                        Swatch(lip+a,outer+a,outer+b,lip+b);
                    }
                    BindEdges();
                }

                void Pocket(int limb,float top,float angle,float radius,float width,float height,float slant){
                    bool arm=Math.Abs(limb)==2,cargo=Math.Abs(limb)==1;
                    float flap=arm?.031f:cargo?.047f:.039f;
                    float volume=cargo?.005f:arm?.0018f:.0065f;
                    // A free chest pocket needs space for the pleat where
                    // its lower corners bridge the convex front panel.
                    float rise=limb==0 ? .006f : .003f;
                    float line=top-.52f*flap;
                    float length=height-.52f*flap;
                    float span=.5f*width/radius;
                    // A second, folded allowance around the corners of
                    // the cargo pocket keeps the bellows off the thigh.
                    float Corner(float s)=>cargo?.0013f*Smooth(.55f,.93f,Mathf.Abs(s)):0;
                    Panel(limb,20,15,arm?UniformCut.Upper:cargo?UniformCut.Cargo:UniformCut.Breast,.0012f,3,(u,v)=>{
                        float s=2*u-1;
                        float a=angle+s*span*(1-.155f*Smooth(.13f,0,v));
                        float h=line+length*(v-1)+slant*s;
                        float bellows=Smooth(1,.64f,Mathf.Abs(s))*(.76f+.24f*Mathf.Sin(3.14159f*v));
                        float pleat=(arm?.0018f:cargo?.0021f:.0032f)*Bell(Mathf.Abs(s)-.22f,.102f);
                        return (h,a,rise+Corner(s)+(volume*bellows+pleat)*Smooth(0,.23f,v));
                    },Shade(White,.86f));
                    Panel(limb,20,8,arm?UniformCut.Lip:cargo?UniformCut.Cover:UniformCut.Flap,.0019f,4,(u,v)=>{
                        float s=2*u-1;
                        float cut=Smooth(.82f,1,Mathf.Abs(s))*Smooth(.31f,0,v);
                        float h=top+slant*s-(1-v)*(flap+.009f*(1-Mathf.Abs(s)))+.002f*cut;
                        float a=angle+s*(span+.003f/radius)*(1-.052f*Smooth(.35f,0,v)-.035f*cut);
                        float binding=arm?.00116f*Smooth(.55f,.865f,v):Corner(s);
                        return (h,a,rise+binding+(volume+.0057f)*(1-Smooth(.51f,1,v))+.0012f);
                    },White);
                    if(!arm){
                        foreach(float s in new[]{-.55f,.55f}){
                            var p=Project(limb,top+slant*s-.030f,angle+s*span);
                            Button(p,.0064f,rise+volume+(cargo?.01545f:.01196f));
                        }
                    }
                }

                if(coat){
                    if(!WoodlandPressed){
                        float radius=Mathf.Clamp(.145f*rig.Dims.Chest+.016f,.122f,.21f);
                        // Keep a clear line beside the centre placket. On a
                        // fuller torso reserve more room for the upper arm
                        // swinging forward beside the outside flap corner.
                        float ease=Smooth(.001f,.013f,rig.Dims.Belly);
                        float shoulderRoom=Smooth(.025f,.048f,rig.Dims.Bust)*ease;
                        float width=Mathf.Min(.105f-.029f*ease-.0118f*shoulderRoom,radius*.691f);
                        float compactChest=Smooth(.875f,.785f,rig.Dims.Chest);
                        float angle=.531f-.115f*ease-.040f*shoulderRoom+.033f*compactChest;
                        // A loose front can fold sharply under the bust.
                        // Keep the bottom seam above that fold, grading
                        // its depth with the available chest width.
                        float pocketHeight=Mathf.Lerp(.114f,.094f,shoulderRoom);
                        float breast=rig.BodyY(1.333f);
                        if(!SingleWoodland)width-=.009f*shoulderRoom;
                        for(int s=-1;s<=1;s+=2){
                            Pocket(0,breast,angle*s,radius,width,pocketHeight,.013f*s);
                            // Name tape with a short reinforced end.
                            Panel(0,10,3,UniformCut.Name,.0015f,5,(u,v)=>(
                                breast+.018f+v*.022f+s*(u-.5f)*.032f,
                                angle*s+(u-.5f)*width/radius,.0038f),Shade(White,.92f));
                        }
                        float start=rig.BodyY(SingleWoodland?1.025f:1.045f),height=rig.BodyY(1.448f)-start;
                        Panel(0,4,47,UniformCut.Placket,.002f,4,(u,v)=>(
                            start+v*height,(u-.46f)*.038f/radius,.004f+.0024f*u),White);
                        // Leave the lower vent free to bend over a thigh.
                        for(int j=1;j<6;j++){
                            var p=Project(0,start+.053f+j*(height-.093f)/5,0);
                            Button(p,.0075f,.0098f);
                        }
                    }
                    for(int s=-1;s<=1;s+=2){
                        float r=.049f*rig.ArmGirth+.019f;
                        // Leave a clear seam between the arm pocket and shoulder on narrow frames.
                        float narrow=Smooth(.204f,.172f,rig.Dims.Shoulders/rig.Dims.Height);
                        Pocket(2*s,-(.108f+.044f*narrow)*rig.ArmScale,1.27f*s,r,.088f-.012f*narrow,.125f-.034f*narrow,-.007f*s);
                        // Adjustable wrist tab, facing outwards on the sleeve.
                        float h=-WoodlandWrist*rig.ArmScale+.020f;
                        float radius=.025f*rig.ArmGirth+.012f;
                        Panel(2*s,16,4,UniformCut.Tab,.0017f,4,(u,v)=>(
                            h+.025f*(v-.5f),1.73f*s+(u-.5f)*.075f/radius,.0031f+.0004f*Mathf.Sin(Mathf.PI*u)),White);
                        Button(Project(2*s,h,s*(1.73f-.0255f/radius)),.0058f,.0045f);
                    }
                }else{
                    bool covered=Worn(Slot.Jacket)?.id=="wood-coat"&&!WoodlandTucked;
                    if(!covered){
                        float length=WoodlandTucked?.032f:.043f;
                        float y=rig.BodyY(WoodlandWaist)-length-.005f;
                        float firstLoop=WoodlandTucked?1.19f:.64f+.45f*Smooth(.001f,.013f,rig.Dims.Belly);
                        foreach(float a in new[]{-firstLoop,firstLoop,-1.62f,1.62f,-2.68f,2.68f})
                            Panel(0,3,7,UniformCut.Loop,.0019f,4,(u,v)=>(
                                y+v*length,a+(u-.5f)*.123f,.0032f+.0039f*Mathf.Sin(v*Mathf.PI)),White);
                        var buckle=Project(0,y+.5f*length,0);
                        if(buckle.stitch.n!=Vector3.zero){
                            int firstStud=vertices.Count;
                            Stud(buckle.stitch.Raise(WoodlandTucked?.006f:.0072f),.0075f,.0028f,Brass,Textile.Nickel);
                            if(buckle.seat.sqrMagnitude>1e-12f)
                                for(int k=firstStud;k<vertices.Count;k+=2)woodlandHip.Add((k,buckle.seat));
                        }
                    }
                    for(int s=-1;s<=1;s+=2){
                        float radius=.077f*rig.LegGirth+.017f;
                        // Drape an unbelted cargo pocket farther down
                        // the thigh to clear the fold as the hip closes.
                        bool loose=SingleWoodland || !WoodlandPressed && Worn(Slot.Jacket)?.id=="wood-coat";
                        float top=rig.BodyY(loose?.748f:.799f);
                        float available=top-rig.BodyY(.5f)-.088f;
                        Pocket(s,top,1.48f*s,radius,.143f,Mathf.Clamp(available,.110f,.167f),-.009f*s);
                        // Knee reinforcement with two shaping darts.
                        float y=rig.BodyY(.5f);
                        Panel(s,14,14,s<0?UniformCut.KneeL:UniformCut.KneeR,.00092f,6,(u,v)=>{
                            float a=(u-.5f)*1.62f;
                            // Leave the medial edge clear of the compressed
                            // fold when the knee turns towards the other leg.
                            if(a*s<0)a*=SingleWoodland ? .84f : .88f;
                            float edge=Smooth(.30f,.5f,Mathf.Abs(v-.5f));
                            float dart=Bell(Mathf.Abs(v-.5f)-.174f,.038f)*Smooth(.02f,.74f,Mathf.Abs(a));
                            return (y+(v-.5f)*.159f,a*(1-.23f*edge),.00512f+.002f*dart);
                        },White);
                    }
                }
            }
        }
    }
}
