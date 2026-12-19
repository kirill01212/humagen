using UnityEngine;

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        internal sealed partial class Tailor
        {
            // A half pattern has three independent grading axes. A size
            // step adds 60 mm at the chest, 70 at the waist and 40 at
            // the seat. Use the actual shoulder pitch for the yoke.
            readonly struct Grade
            {
                internal readonly float chest,waist,hip,drop;
                internal Grade(Dims d){
                    chest=(d.Chest-.94f)/.060f;
                    waist=(d.Waist-.77f)/.070f;
                    hip=(d.Hips-.98f)/.040f;
                    drop=Mathf.Clamp01(.4f+.18f*(chest-waist)+.084f*(hip-waist));
                }
            }

            // Half breadth and front/back balance on a transverse line.
            // The front is measured at the bust points, not on the sternum.
            readonly struct Line
            {
                internal readonly float width,front,back,y;
                internal Line(BodySurface body,int row){
                    y=body.Torso(row,8).p.y;
                    width=body.Torso(row,0).p.x;
                    front=body.Torso(row,8).p.z;
                    back=body.Torso(row,24).p.z;
                    for(int j=1;j<=4;j++){
                        front=Mathf.Max(front,body.Torso(row,8+j).p.z);
                        back=Mathf.Min(back,body.Torso(row,24+j).p.z);
                    }
                }
                internal Line(Line a,Line b,float h){
                    y=h;
                    float t=Mathf.InverseLerp(a.y,b.y,h);
                    width=Mathf.Lerp(a.width,b.width,t);
                    front=Mathf.Lerp(a.front,b.front,t);
                    back=Mathf.Lerp(a.back,b.back,t);
                }
            }

            // The seam allowances and layer stack are solved before any
            // hidden panels are culled. A removed lining still occupies space.
            sealed class BodiceBlock
            {
                readonly Line[] lines=new Line[24];
                readonly Line hem,bust,waist;
                readonly Grade size;
                readonly float girth,girthDrop,sex;
                readonly bool knit,polo,shell,open,padded;
                readonly BodySurface body;
                public BodiceBlock(Tailor t){
                    body=t.field.Surface;
                    var shirt=t.Worn(Slot.Shirt);
                    knit=shirt!=null;
                    polo=knit && (shirt.parts&GarmentParts.Polo)!=0;
                    shell=t.outfit.Has(Slot.Jacket);
                    open=shell && t.PartedCoat();
                    padded=t.outfit.Has(Slot.Vest);
                    size=new Grade(t.rig.Dims);
                    sex=t.rig.Dims.Sex;girth=t.rig.ArmGirth;girthDrop=t.rig.Dims.Chest-t.rig.Dims.Waist;
                    for(int i=3;i<24;i++)lines[i]=new Line(body,i);
                    hem=lines[8];waist=lines[10];bust=lines[16];
                }

                internal Stitch Draft(int i,int col,Slot layer){
                    var v=body.Torso(i,col);
                    bool coat=layer==Slot.Jacket,foam=layer==Slot.Vest;
                    float a=Tau*col/32,side=Mathf.Cos(a),face=Mathf.Sin(a);
                    float x=Mathf.Abs(side),z=Mathf.Abs(face);
                    var p=v.pattern;
                    float room=Notch(v,false);
                    float y=p.y;
                    float pleat=Drape(p.x,y,face<0?2.17f:0);
                    float shirt=(polo?.0119f:.0144f);
                    float gap=shirt;
                    if(coat || foam){
                        gap=knit?shirt:0;
                        if(shell)gap+=knit?.0108f:.0145f;
                        if(foam)gap+=knit || shell?.0142f:.0137f;
                    }
                    float fold=pleat*(foam?.11f:coat?.54f:1);
                    float edge=Smooth(.985f,1.025f,y);
                    float tuck=.0024f+.0046f*Smooth(.988f,1.008f,y);
                    float allowance=Mathf.Lerp(tuck,gap+fold,edge);
                    if(knit && polo && face>0 && (coat || foam)){
                        float tab=1-Smooth(.013f,.061f,Mathf.Abs(p.x));
                        allowance+=.010f*Smooth(1.303f,1.357f,y)*tab;
                        if(foam && !shell)allowance+=.014f*Smooth(1.34f,1.421f,y)*(1-Smooth(.09f,.155f,Mathf.Abs(p.x)));
                    }
                    if(foam){
                        // Keep room for the separate zip and slider. Foam
                        // compresses under the pocket bag and at the arm.
                        float across=Mathf.Abs(Mathf.DeltaAngle(90,a*Mathf.Rad2Deg))/11.25f;
                        if(shell)allowance+=.0055f*Bell(across-(open?2.4f:0),1.10f);
                        if(face>0)allowance+=.0042f*Bell(y-1.346f,.048f)*(1-Smooth(.066f,.124f,Mathf.Abs(p.x)))
                            -.0043f*Bell(y-1.24f,.079f);
                    }
                    if(polo && face>0 && layer==Slot.Shirt)
                        allowance-=.0030f*Smooth(1.245f,1.327f,y)*(1-Smooth(.018f,.083f,Mathf.Abs(p.x)));
                    if(knit && face>0){
                        // Bridge the bust apex on a narrow, high-drop block.
                        allowance+=(polo?.010f:.005f)*Smooth(.235f,.30f,girthDrop)*Bell(y-1.256f,.063f)*Bell(Mathf.Abs(p.x)-.052f,.059f);
                        allowance+=.0036f*Bell(y-1.26f,.041f)*Bell(Mathf.Abs(p.x)-.036f,.045f);
                        // Deep athletic drop with a projecting bust. Pivot the
                        // front dart out at the apex, retaining waist ease.
                        if(layer==Slot.Shirt)allowance+=.007f*sex*Smooth(.116f,.16f,girthDrop)*Smooth(.96f,1.09f,girth)
                            *Bell(y-1.29f,.073f)*Bell(Mathf.Abs(p.x)-.063f,.055f);
                        if(polo)allowance+=.0065f*Smooth(1.04f,1.17f,girth)*Bell(y-1.297f,.074f)*Bell(Mathf.Abs(p.x)-.067f,.049f);
                        if(open)allowance+=.0032f*Bell(y-1.42f,.067f);
                    }
                    float pit=Smooth(1.183f,1.307f,y)*Smooth(.79f,1,x);
                    allowance*=1-pit*(padded?.38f:.21f);
                    if(foam){
                        // Taper the bag allowance under the inner end
                        // of the flap on a full high bust.
                        if(knit && !shell && face>0)allowance-=.0040f*sex*Smooth(.123f,.186f,girthDrop)*Smooth(1.06f,1.165f,girth)
                            *Bell(i-15.95f,1.02f)*Bell(Mathf.Abs(p.x)-.044f,.044f);
                        if(knit && !shell)allowance-=.0012f*Bell(y-1.238f,.048f)*Smooth(.012f,.064f,p.z);
                        if(!knit && !shell && face>0){
                            float bust=Bell(y-1.252f,.050f)*Bell(Mathf.Abs(p.x)-.092f,.049f);
                            allowance-=(.0046f+.0008f*sex)*bust*(1-Smooth(1.04f,1.17f,girth));
                            allowance+=.0045f*Smooth(.98f,.85f,girth)*Bell(y-1.14f,.044f)*Smooth(.06f,.112f,Mathf.Abs(p.x));
                        }
                        if(!knit && !shell && face>0)
                            allowance+=.0075f*Smooth(.98f,.85f,girth)*Bell(y-1.36f,.041f)*Smooth(.082f,.123f,Mathf.Abs(p.x));
                        allowance+=pit*(shell?.0056f:.0005f);
                        if(!shell && !knit && face<0)
                            allowance+=.004f*Bell(y-1.34f,.047f)*Smooth(.70f,.90f,x);
                        if(!shell && !knit)allowance-=.00135f*Bell(y-1.237f,.071f)*Bell(Mathf.Abs(p.x)-.091f,.041f);
                        if(knit && polo && face>0)allowance+=.006f*Bell(y-1.35f,.041f)*Bell(p.x,.043f);
                        if(!knit && !shell && face>0){
                            float dart=.0148f*Bell(y-1.264f,.044f)-.0024f*Bell(y-1.182f,.043f);
                            allowance+=dart*Smooth(.24f,.30f,girthDrop)*Bell(Mathf.Abs(p.x)-.055f,.057f);
                        }
                        if(!knit && !shell)allowance+=.0042f*Bell(y-1.265f,.04f)*Bell(Mathf.Abs(p.x)-.061f,.038f);
                        if(!shell && !knit)allowance-=.0042f*Bell(y-1.18f,.071f)*Smooth(.03f,.09f,p.z);
                    }
                    // Collar, armhole and waistband are attachment points.
                    if(coat && !knit)allowance+=.005f*Smooth(.98f,.83f,girth)*Bell(i-20,1.9f)*Smooth(.079f,.13f,Mathf.Abs(p.x));
                    if(coat && !knit){
                        // A deep drop from chest to waist requires the
                        // outer shell to carry its own unlined bust dart.
                        float drop=Smooth(.26f,.306f,girthDrop);
                        if(face>0)allowance+=.0088f*drop*Bell(y-1.258f,.067f)*Bell(Mathf.Abs(p.x)-.061f,.069f);
                        allowance+=.0098f*drop*Bell(i-20.5f,2.1f)*Smooth(.085f,.138f,Mathf.Abs(p.x));
                    }
                    // Keep the bust dart full where the side seam
                    // turns into the front armhole.
                    if(face>0){
                        float dart=Bell(y-1.325f,.066f)*Bell(Mathf.Abs(p.x)-.105f,.048f);
                        if(!knit)allowance+=.008f*Smooth(1.03f,1.17f,girth)*Bell(y-1.310f,.063f)*Bell(Mathf.Abs(p.x)-.071f,.043f);
                        allowance+=.0081f*dart*sex*Smooth(.104f,.151f,girthDrop);
                        if(foam && !shell)allowance-=.0038f*Smooth(.86f,.97f,.77f+.07f*size.waist)*Bell(y-1.338f,.061f)*Bell(Mathf.Abs(p.x)-.074f,.060f);
                        if(foam && !shell)allowance-=.0041f*Smooth(.865f,.98f,.77f+.07f*size.waist)
                            *Smooth(.125f,.066f,Mathf.Abs(p.x))*Smooth(14,11,i);
                    }
                    if(face<0){
                        float rear=sex*Smooth(.895f,1.02f,.77f+.07f*size.waist)*Smooth(1.13f,1.02f,girth);
                        allowance+=.015f*rear*Smooth(.075f,.123f,Mathf.Abs(p.x))*Bell(y-1.335f,.062f);
                    }
                    var seam=new Stitch(v.p,v.normal,v.weight).Raise(allowance*room);
                    if(i<6 || i>=20)return seam;
                    var line=lines[i];
                    var balance=new Line(hem,bust,line.y);
                    var fall=new Line(waist,bust,line.y);
                    float stiff=foam?.94f:coat?.85f:polo?.48f:.69f;
                    float control=Smooth(5,9,i)*(1-Smooth(15,20,i));
                    float waistSuppression=Mathf.Lerp(.004f,.014f,size.drop)*stiff;
                    float w=Mathf.Max(line.width,Mathf.Lerp(balance.width,fall.width,.36f));
                    float radius=Mathf.Min(w+waistSuppression*Bell(i-10.6f,2.35f),line.width+.012f);
                    radius+=allowance+(coat?.004f:foam?.003f:0);
                    // Bridge both lumbar and sternum hollows. Limit the
                    // unsupported span over a pronounced sway back.
                    float f=Mathf.Max(line.front,Mathf.Lerp(balance.front,bust.front,stiff*.44f));
                    float b=Mathf.Min(line.back,Mathf.Lerp(balance.back,bust.back,stiff*.50f));
                    float centre=(f+b)*.5f;
                    float depth=(f-b)*.5f+allowance;
                    float pitch=coat || foam?.065f:.08f;
                    var point=new Vector3(side*radius*(1+pitch*z*z),v.p.y,centre+face*depth*(1+pitch*x*x));
                    // A broad tangent at either centre line prevents the
                    // fastener from diving into the chest or the spine.
                    float flat=Smooth(.76f,1,z);
                    point.z+=face*flat*x*x*.23f*depth;
                    var radial=new Vector3(side*depth,0,face*radius).normalized;
                    float dist=Vector3.Dot(point-v.p,radial);
                    float min=allowance*room-.001f;
                    float max=Mathf.Max(min,gap+(foam?.006f:coat?.005f:.008f));
                    point+=radial*(Mathf.Clamp(dist,min,max)-dist);
                    // Release front and back independently into the dart.
                    float blend=control*(1-pit*.84f);
                    if(foam && !knit && !shell)blend*=1-.52f*Smooth(.025f,.075f,p.z);
                    if(polo && layer==Slot.Shirt && face>0)blend*=1-Smooth(13,17,i)*(1-Smooth(.02f,.09f,Mathf.Abs(p.x)));
                    var n=Vector3.Lerp(seam.n,radial,.76f*blend).normalized;
                    var fitted=Vector3.Lerp(seam.p,point,blend);
                    if(face<0){
                        // Carry the back from the shoulder blades to the belt.
                        // Distribute the lumbar hollow between knit and shell,
                        // with a smaller allowance on a straight trunk.
                        float hollow=Mathf.Clamp(waist.back-bust.back,0,.034f);
                        float hang=Smooth(.45f,.94f,-face)*Smooth(5,9,i)*(1-Smooth(11,17,i));
                        float give=layer==Slot.Shirt?.26f:knit?.61f:foam && !shell?.10f:.36f;
                        if(coat && !knit)give-=.07f*Smooth(.24f,.30f,girthDrop);
                        fitted.z-=hang*hollow*give;
                    }
                    return new Stitch(fitted,n,v.weight);
                }
            }
            BodiceBlock block;
        }
    }
}
