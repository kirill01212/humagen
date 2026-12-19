using System.Collections.Generic;
using UnityEngine;

namespace PapaNov.Humagen
{
    internal sealed partial class ClothMembrane
    {
        // Check the seat after the inner seams have settled. Long triangles
        // can bridge a convex gluteal fold even with all corners outside it.
        // Distribute local pressure over the lining and both facing edges.
        void FitSeat(CharFitSurface body)
        {
            // A loose jacket overlaps the trousers on the outside.
            // Keep its allowance clear while supporting the seat.
            foreach(int i in order){
                var r=rest[i]/height;
                // Preserve the narrow fold at the fork where the two normals oppose.
                hit[i]=Ramp(.59f,.694f,r.y)*Ramp(1.042f,.976f,r.y)*Ramp(.05f,.01f,r.z)
                    *Mathf.Max(Ramp(.008f,.025f,Mathf.Abs(r.x)),Ramp(-.016f,-.031f,r.z));
            }
            for(int pass=0;pass<2;pass++){
                foreach(int i in order){
                    tmp[i]=default;
                    dir[i]=x[i]-Unit(Vector3.Lerp(axis[i],norm[i],stress[i]))*gauge[i];
                }
                foreach(var f in primary){
                    if(hit[f.a]+hit[f.b]+hit[f.c]<=0)continue;
                    float y=(rest[f.a].y+rest[f.b].y+rest[f.c].y)/(3*height);
                    float target=.0024f-(loaded?0:.00075f*Ramp(.906f,.968f,y));
                    var a=dir[f.a];var b=dir[f.b];var c=dir[f.c];
                    var normal=Unit(norm[f.a]+norm[f.b]+norm[f.c]);
                    float relief=0;
                    void Probe(Vector3 q){
                        float distance=body.Distance(q,out var n);
                        if(distance>=target || distance<-.006f || Vector3.Dot(n,normal)<.15f)return;
                        relief=Mathf.Max(relief,target-distance);
                    }
                    Probe(a);Probe(b);Probe(c);Probe((a+b+c)/3);
                    Probe((a+b)/2);Probe((b+c)/2);Probe((c+a)/2);
                    if(relief<=0)continue;
                    tmp[f.a].x=Mathf.Max(tmp[f.a].x,relief);
                    tmp[f.b].x=Mathf.Max(tmp[f.b].x,relief);
                    tmp[f.c].x=Mathf.Max(tmp[f.c].x,relief);
                }
                foreach(int i in order){
                    if(hit[i]<=0)continue;
                    float gap=tmp[i].x;
                    foreach(int j in links[i])gap=Mathf.Max(gap,.46f*tmp[j].x);
                    if(gap<=0)continue;
                    x[i]+=norm[i]*(Mathf.Min(.0028f,gap)*hit[i]);
                }
                Normals(false);
            }
            if(!loaded)return;
            // At the outer seat a long diagonal can graze the hip between
            // its corner and midpoint. Lift only the affected lining span.
            foreach(int i in order){
                dir[i]=x[i]-Unit(Vector3.Lerp(axis[i],norm[i],stress[i]))*gauge[i];
                active[i]=false;
            }
            var lining=new CharFitSurface(dir,panelIndices);
            lining.Intersections(body,(face,_)=>{
                var f=primary[face];
                var r=(rest[f.a]+rest[f.b]+rest[f.c])/(3*height);
                if(r.y<.70f || r.y>.96f || r.z>-.029f || Mathf.Abs(r.x)<.07f)return;
                active[f.a]=active[f.b]=active[f.c]=true;
            });
            foreach(int i in order)if(active[i])x[i]+=.00022f*norm[i];
        }

        // A loaded waistband holds the thigh cloth in place in a deep
        // squat. Where the cargo flap rolls, its skinned lining can turn
        // through the outside at the bound edge. Rotate the wall back
        // behind its own facet while preserving the thickness and cut.
        void TurnCargoRims(Vector3[] posed)
        {
            foreach(var f in faces){
                if(f.a<order.Length || !(edge[f.a] || edge[f.b] || edge[f.c]))continue;
                var r=rest[f.a]/height;
                if(r.y<.64f || r.y>.84f || Mathf.Abs(r.x)<.105f)continue;
                bool stud=false;
                foreach(var b in buttons)if(f.a>=b.first && f.a<b.last)stud=true;
                if(stud)continue;
                var a=posed[start+2*f.a];
                var n=Unit(Vector3.Cross(posed[start+2*f.b]-a,posed[start+2*f.c]-a));
                void Turn(int i){
                    if(!edge[i])return;
                    int k=start+2*i;
                    var wall=posed[k]-posed[k+1];
                    float depth=wall.magnitude;
                    float gap=.1f*depth-Vector3.Dot(wall,n);
                    if(gap>0)posed[k+1]=posed[k]-depth*Unit(wall+gap*n);
                }
                Turn(f.a);Turn(f.b);Turn(f.c);
            }
        }

        // The pocket flap slides relative to the underlying leg when the
        // hip bends. Sew the rigid buttons directly to the nearest facing
        // in the pattern so that their shanks follow the same fold.
        Stitch[] cargoAnchors;
        Vector3[] clipIn,clipOut;
        void SettleCargoButtons(Vector3[] posed)
        {
            if(buttons.Count==0)return;
            if(loaded)TurnCargoRims(posed);
            if(cargoAnchors==null){
                var trim=new List<int>();
                foreach(var f in faces){
                    if(f.a<order.Length)continue;
                    bool hardware=false;
                    foreach(var b in buttons)if(f.a>=b.first && f.a<b.last)hardware=true;
                    if(hardware)continue;
                    trim.Add(f.a);trim.Add(f.b);trim.Add(f.c);
                }
                if(trim.Count==0)return;
                var facing=new CharFitSurface(rest,trim.ToArray());
                cargoAnchors=new Stitch[buttons.Count];
                // A triangle clipped by four half-planes has at most seven corners.
                clipIn=new Vector3[7];clipOut=new Vector3[7];
                for(int j=0;j<buttons.Count;j++){
                    var w=facing.Coordinates(rest[buttons[j].first],out int k);
                    cargoAnchors[j]=new Stitch{a=trim[k],b=trim[k+1],c=trim[k+2],bary=w};
                }
            }
            for(int j=0;j<buttons.Count;j++){
                var b=buttons[j];
                var s=cargoAnchors[j];
                int centre=start+2*b.first;
                int ia=start+2*s.a,ib=start+2*s.b,ic=start+2*s.c;
                Vector3 At(int offset)=>posed[ia+offset]*s.bary.x+posed[ib+offset]*s.bary.y+posed[ic+offset]*s.bary.z;
                var top=At(0);
                var n=Unit(top-At(1));
                var face=Unit(Vector3.Cross(posed[ib]-posed[ia],posed[ic]-posed[ia]));
                n=Unit(Vector3.Lerp(n,face,.85f*Ramp(.14f,.77f,Vector3.Dot(n,face))));
                var origin=posed[centre];
                var rotate=Quaternion.FromToRotation(Unit(origin-posed[centre+1]),n);
                float radius=0,low=0;
                for(int i=centre;i<start+2*b.last;i++)
                {
                    var d=rotate*(posed[i]-origin);
                    float h=Vector3.Dot(d,n);
                    radius=Mathf.Max(radius,(d-h*n).magnitude);
                    low=Mathf.Min(low,h);
                    posed[i]=top+d;
                }
                float lift=CargoSupport(posed,b.first,top,n,radius)-low+.00065f;
                for(int i=centre;i<start+2*b.last;i++)posed[i]+=lift*n;
            }
        }

        // The rim of a tilted flap can slip between two samples of a
        // button ring. Bound the complete footprint by a tangent square,
        // clip nearby fabric triangles to it and seat the underside just
        // above the highest corner of the resulting polygons.
        float CargoSupport(Vector3[] posed,int button,Vector3 top,Vector3 n,float radius)
        {
            var u=Unit(Vector3.Cross(n,Mathf.Abs(n.y)<.9f?Vector3.up:Vector3.right));
            var v=Vector3.Cross(n,u);
            float peak=0;
            // StandOff has already cached this neighbourhood in SetTrim.
            foreach(var f in nearby[button]){
                var a=posed[start+2*f.a]-top;
                if(a.sqrMagnitude>.0064f)continue;
                clipIn[0]=a;clipIn[1]=posed[start+2*f.b]-top;clipIn[2]=posed[start+2*f.c]-top;
                int size=3;
                for(int j=0;j<4 && size>0;j++){
                    var plane=j==0?u:j==1?-u:j==2?v:-v;
                    int count=0;
                    var prev=clipIn[size-1];
                    float last=radius-Vector3.Dot(prev,plane);
                    for(int k=0;k<size;k++){
                        var next=clipIn[k];
                        float d=radius-Vector3.Dot(next,plane);
                        if((last<0)!=(d<0))clipOut[count++]=Vector3.Lerp(prev,next,last/(last-d));
                        if(d>=0)clipOut[count++]=next;
                        prev=next;last=d;
                    }
                    size=count;
                    (clipIn,clipOut)=(clipOut,clipIn);
                }
                for(int k=0;k<size;k++)peak=Mathf.Max(peak,Vector3.Dot(n,clipIn[k]));
            }
            return peak;
        }

        // Bulk in the silhouette is carried by the existing pattern. Keep
        // folds in the grain of the cloth, then pose their displacements
        // before MoveStitches seats the pockets and knee reinforcements.
        Vector3[] cuffReturn;
        void ShapeTrouserLegs(CharFitSurface body)
        {
            cuffReturn??=new Vector3[count];
            System.Array.Clear(cuffReturn,0,count);
            for(int side=-1;side<=1;side+=2){
                var shin=new Frame(pattern,body.points,skinCount,side,height,.238f,.368f);
                var lateral=Unit(Vector3.Cross(shin.y,shin.z));
                var forward=Vector3.Cross(lateral,shin.y);
                float bend=flex[side>0?1:0];
                var thighAxis=new Frame(pattern,body.points,skinCount,side,height,.605f,.726f);
                float flexion=Ramp(.999f,.915f,Vector3.Dot(shin.y,thighAxis.y));

                // Measure the actual cuff. The short cut tucked inside a
                // boot must not blouse at its bottom edge.
                Vector3 lo=Vector3.one*2,hi=-lo;
                foreach(int i in order){
                    var r=rest[i]/height;
                    if(!edge[i] || r.x*side<=0 || r.y>.21f)continue;
                    lo=Vector3.Min(lo,r);hi=Vector3.Max(hi,r);
                }
                var cuff=(lo+hi)*.5f;
                foreach(int i in order){
                    var r=rest[i]/height;
                    if(side*r.x<=0 || r.y>=.927f)continue;
                    float u=side*(r.x-cuff.x),v=r.z-cuff.z,h=r.y;

                    // A relatively straight hem supports a roll on one
                    // side and a longer diagonal on the other. The hem is
                    // cut elliptically, wider across than along the foot.
                    float ankle=Ramp(.391f,.246f,h)*(1-bend*Ramp(.222f,.303f,h));
                    if(ankle>0){
                        float roll=h-.196f+.38f*side*u+.19f*v;
                        float stack=h-.268f-.27f*u+.18f*side*v;
                        float ease=.008f+.0158f*Ramp(.259f,.145f,h);
                        float tuck=.012f*Bulge(roll,.031f)-.004f*Bulge(roll-.044f,.028f)
                                  +.0075f*Bulge(stack,.035f);
                        var radial=lateral*(u*side/.045f)+forward*(v/.055f);
                        radial/=Mathf.Max(.92f,radial.magnitude);
                        var push=radial*tuck+(radial-.34f*forward*Vector3.Dot(forward,radial))*ease;
                        float free=Mathf.Max(Ramp(.156f,.145f,cuff.y),Ramp(.176f,.227f,h));
                        float inner=Ramp(-.018f,-.063f,u)*bend;
                        var swell=push*(ankle*free*(1-.79f*inner)*height);
                        x[i]+=swell;
                        cuffReturn[i]=swell*Ramp(.070f,.012f,h-cuff.y);
                    }

                    // A diagonal ridge below the knee forks toward the two
                    // seams. Pressure behind the joint and tension over the
                    // kneecap flatten this extra volume during flexion.
                    float outside=Ramp(.019f,.070f,side*r.x);
                    float knee=Ramp(.274f,.364f,h)*Ramp(.653f,.536f,h);
                    float room=outside*(1-bend);
                    if(knee*room>0){
                        float lower=h-.396f-.39f*u+.15f*v+.009f*side;
                        float upper=h-.543f+.38f*u+.18f*side*v;
                        float ridge=.009f*Bulge(lower,.040f)-.0035f*Bulge(lower-.049f,.032f)
                                   +.0072f*Bulge(upper,.042f);
                        float pad=Ramp(.018f,.074f,r.z)*Ramp(.374f,.421f,h);
                        x[i]+=axis[i]*((.0051f+ridge)*knee*room*(1-.91f*pad)*height);
                    }

                    // The back of a flexing knee forms a broad upper roll
                    // and a second, shallower tuck on the outside of the
                    // calf. The fold travels towards the hinge as it closes.
                    float rear=Ramp(.042f,-.014f,r.z)*Ramp(.067f,.139f,side*r.x);
                    float fan=rear*Ramp(.297f,.35f,h)*Ramp(.608f,.557f,h);
                    if(fan>0){
                        float upper=h-.537f-.45f*u+.11f*side*v+.021f*bend;
                        float lower=h-.381f+.43f*u-.25f*v-.017f*flexion;
                        float ridge=.015f*Bulge(upper,.035f)+.013f*Bulge(lower,.03f)
                                  -.003f*Bulge(lower-.047f,.024f);
                        var outward=side*lateral;
                        var n=Unit(axis[i]+outward*(.44f+.66f*bend));
                        float push=ridge*fan*(.48f+.70f*flexion)*height;
                        x[i]+=n*Mathf.Max(0,push);
                    }

                    // Broad pulls from the fork across the front thigh.
                    // Leave the side bellows and waistband contacts alone.
                    float thigh=Ramp(.558f,.651f,h)*Ramp(.927f,.85f,h)
                        *Ramp(.046f,.099f,r.z)*Ramp(.158f,.122f,side*r.x);
                    if(thigh*room<=0)continue;
                    float bias=h-.808f-.39f*u+.011f*side;
                    float draw=.007f*Bulge(bias,.028f)+.0044f*Bulge(bias-.067f+.16f*u,.025f)
                              +.005f*Bulge(u+.018f+.27f*(h-.685f),.029f);
                    x[i]+=axis[i]*(draw*thigh*room*height);
                }
            }
        }

        // Turning the edge inwards is limited by the instep. A flexed
        // foot can push on either side of the ring. Release the whole
        // circumference together so that no step forms in the lining.
        void TurnCuffs(CharFitSurface body)
        {
            float left=1,right=1;
            foreach(int i in order){
                var d=cuffReturn[i];
                if(d.sqrMagnitude<1e-9f)continue;
                float available=body.Distance(x[i]-d,out _)-gauge[i];
                float turn=Ramp(-.001f,.002f,available);
                // The other ankle can also flatten the folded edge.
                turn*=Mathf.Lerp(1,Ramp(.003f,.012f,Mathf.Abs(x[i].x)),Mathf.Min(flex[0],flex[1]));
                if(rest[i].x<0)left=Mathf.Min(left,turn);
                else right=Mathf.Min(right,turn);
            }
            foreach(int i in order)cuffReturn[i]*=rest[i].x<0?left:right;
        }

        static float Bulge(float distance,float width)
        {
            float u=distance/width;
            return Mathf.Exp(-u*u);
        }

        int[][] handTris,armTris,legTris;
        CharFitSurface[] activeHand,activeArm;

        // When a squatting figure rests its palms on the outer knees, the
        // loose trouser cloth compresses cleanly against the leg skin instead
        // of letting retained hand skin or the sleeve cuff intersect it.
        void YieldToHands(CharFitSurface body)
        {
            activeHand??=new CharFitSurface[2];
            activeArm??=new CharFitSurface[2];
            activeHand[0]=activeHand[1]=null;
            activeArm[0]=activeArm[1]=null;
            if(flex[0]<=.25f && flex[1]<=.25f)return;
            if(handTris==null){
                var hList=new[]{new List<int>(),new List<int>()};
                var aList=new[]{new List<int>(),new List<int>()};
                var lList=new[]{new List<int>(),new List<int>()};
                var idx=body.indices;
                for(int t=0;t<idx.Length;t+=3){
                    int ia=idx[t],ib=idx[t+1],ic=idx[t+2];
                    var r=(pattern[ia]+pattern[ib]+pattern[ic])/(3*height);
                    if(r.y>1.24f){
                        int s=r.x>0?1:0;
                        float ax=Mathf.Abs(r.x);
                        if(ax>.67f){hList[s].Add(ia);hList[s].Add(ib);hList[s].Add(ic);}
                        else if(ax>.42f){aList[s].Add(ia);aList[s].Add(ib);aList[s].Add(ic);}
                    }else if(r.y<1.05f){
                        if(r.x<.02f){lList[0].Add(ia);lList[0].Add(ib);lList[0].Add(ic);}
                        if(r.x>-.02f){lList[1].Add(ia);lList[1].Add(ib);lList[1].Add(ic);}
                    }
                }
                handTris=new[]{hList[0].ToArray(),hList[1].ToArray()};
                armTris=new[]{aList[0].ToArray(),aList[1].ToArray()};
                legTris=new[]{lList[0].ToArray(),lList[1].ToArray()};
            }
            for(int s=0;s<2;s++){
                if(flex[s]<=.25f || handTris[s].Length==0 || legTris[s].Length==0)continue;
                int sign=s==0?-1:1;
                var lo=Vector3.one*1e6f;var hi=-lo;
                foreach(int v in handTris[s]){var q=body.points[v];lo=Vector3.Min(lo,q);hi=Vector3.Max(hi,q);}
                foreach(int v in armTris[s]){var q=body.points[v];lo=Vector3.Min(lo,q);hi=Vector3.Max(hi,q);}
                lo-=Vector3.one*.045f;hi+=Vector3.one*.045f;
                bool any=false;
                foreach(int i in order){
                    if(rest[i].x*sign<=0)continue;
                    float y=rest[i].y/height;
                    if(y<.20f || y>.88f)continue;
                    var q=x[i];
                    if(q.x>=lo.x&&q.x<=hi.x&&q.y>=lo.y&&q.y<=hi.y&&q.z>=lo.z&&q.z<=hi.z){any=true;break;}
                }
                if(!any)continue;
                var hand=new CharFitSurface(body.points,handTris[s]);
                var arm=armTris[s].Length>0?new CharFitSurface(body.points,armTris[s]):null;
                var leg=new CharFitSurface(body.points,legTris[s]);
                activeHand[s]=hand;activeArm[s]=arm;

                void PressVertex(int i,float need){
                    float ld=leg.Distance(x[i],out var ln);
                    gauge[i]=Mathf.Min(gauge[i],.00036f);
                    float room=Mathf.Max(0,ld-gauge[i]-.00018f);
                    float push=Mathf.Min(need,room);
                    if(push>0)x[i]-=ln*push;
                }
                for(int pass=0;pass<4;pass++){
                    foreach(int i in order){
                        if(rest[i].x*sign<=0)continue;
                        float y=rest[i].y/height;
                        if(y<.20f || y>.88f)continue;
                        var q=x[i];
                        if(q.x<lo.x||q.x>hi.x||q.y<lo.y||q.y>hi.y||q.z<lo.z||q.z>hi.z)continue;
                        float hd=hand.Distance(q,out _);
                        float ad=arm!=null?arm.Distance(q,out _):1f;
                        float need=Mathf.Max(.0024f-hd,.0145f-ad);
                        if(need>0)PressVertex(i,need);
                    }
                    foreach(var f in primary){
                        if(rest[f.a].x*sign<=0)continue;
                        float y=rest[f.a].y/height;
                        if(y<.20f || y>.88f)continue;
                        var c=(x[f.a]+x[f.b]+x[f.c])/3;
                        if(c.x<lo.x||c.x>hi.x||c.y<lo.y||c.y>hi.y||c.z<lo.z||c.z>hi.z)continue;
                        float need=0;
                        void Probe(Vector3 pt){
                            float hd=hand.Distance(pt,out _);
                            float ad=arm!=null?arm.Distance(pt,out _):1f;
                            need=Mathf.Max(need,Mathf.Max(.0023f-hd,.0140f-ad));
                        }
                        Probe(c);Probe((x[f.a]+x[f.b])*.5f);Probe((x[f.b]+x[f.c])*.5f);Probe((x[f.c]+x[f.a])*.5f);
                        if(need<=0)continue;
                        PressVertex(f.a,need);PressVertex(f.b,need);PressVertex(f.c,need);
                    }
                }
            }
        }

        void PressPadsUnderHands(Vector3[] posed)
        {
            if(activeHand==null || (activeHand[0]==null && activeHand[1]==null))return;
            // Collect non-button attachments (knee pads + cargo pockets/flaps).
            var trimVerts=new List<int>();
            var isTrim=new bool[count];
            for(int i=order.Length;i<count;i++){
                bool skip=false;
                foreach(var b in buttons)if(i>=b.first && i<b.last){skip=true;break;}
                if(skip || rest[i].y/height>.86f)continue;
                trimVerts.Add(i);isTrim[i]=true;
            }
            for(int s=0;s<2;s++){
                var hand=activeHand[s];
                if(hand==null)continue;
                var arm=activeArm[s];
                int sign=s==0?-1:1;
                var idx=new List<int>();
                foreach(var f in primary)if(rest[f.a].x*sign>0){
                    idx.Add(f.a);idx.Add(f.b);idx.Add(f.c);
                }
                if(idx.Count==0)continue;
                var shell=new CharFitSurface(x,idx.ToArray());
                foreach(int i in trimVerts){
                    if(rest[i].x*sign<=0){hit[i]=0;continue;}
                    int k=start+2*i;
                    float hd=hand.Distance(posed[k],out _);
                    float ad=arm!=null?arm.Distance(posed[k],out _):1f;
                    hit[i]=Mathf.Max(0,Mathf.Max(.0016f-hd,.0135f-ad));
                }
                for(int pass=0;pass<3;pass++){
                    foreach(int i in trimVerts){
                        if(rest[i].x*sign<=0)continue;
                        float m=hit[i];
                        foreach(int j in links[i])if(isTrim[j])m=Mathf.Max(m,.72f*hit[j]);
                        tmp[i].x=m;
                    }
                    foreach(int i in trimVerts)if(rest[i].x*sign>0)hit[i]=tmp[i].x;
                }
                foreach(int i in trimVerts){
                    if(rest[i].x*sign<=0 || hit[i]<=0)continue;
                    int k=start+2*i;
                    var d=Unit(posed[k]-posed[k+1]);
                    float wall=Mathf.Min((posed[k]-posed[k+1]).magnitude,.00034f);
                    float sd=shell.Distance(posed[k+1],out _);
                    float move=Mathf.Min(hit[i],Mathf.Max(0,sd-.00034f));
                    posed[k+1]-=d*move;
                    posed[k]=posed[k+1]+d*wall;
                }
                // Ensure no compressed trim triangle crosses back into the curved shell.
                for(int pass=0;pass<5;pass++){
                    foreach(int i in trimVerts)if(rest[i].x*sign>0)hit[i]=0;
                    foreach(var f in faces){
                        int a=f.a,b=f.b,c=f.c;
                        if(!isTrim[a] || rest[a].x*sign<=0)continue;
                        var pa=posed[start+2*a+1];var pb=posed[start+2*b+1];var pc=posed[start+2*c+1];
                        void Check(Vector3 q){
                            float d=shell.Distance(q,out _);
                            if(d>=.00038f || d<-.008f)return;
                            float lift=.00038f-d;
                            hit[a]=Mathf.Max(hit[a],lift);hit[b]=Mathf.Max(hit[b],lift);hit[c]=Mathf.Max(hit[c],lift);
                        }
                        Check(pa);Check(pb);Check(pc);Check((pa+pb+pc)/3);
                        Check((pa+pb)*.5f);Check((pb+pc)*.5f);Check((pc+pa)*.5f);
                    }
                    foreach(int i in trimVerts){
                        if(rest[i].x*sign<=0 || hit[i]<=0)continue;
                        int k=start+2*i;
                        var d=Unit(posed[k]-posed[k+1]);
                        var delta=d*hit[i];
                        posed[k]+=delta;posed[k+1]+=delta;
                    }
                }
            }
        }
    }
}
