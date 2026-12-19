using UnityEngine;

namespace PapaNov.Humagen
{
    internal sealed partial class BodySurface
    {
        // Dimensions are tape lengths, not radii. Keep the addresses on
        // HM08's sewing chart while fitting independent breadth and depth.
        // The profile above the axilla blends into a fixed neck loop.
        static Vector2 Section(float tape,float aspect)
        {
            float h=(aspect-1)/(aspect+1);h*=h;
            float depth=tape/(Mathf.PI*(aspect+1)*(1+3*h/(10+Mathf.Sqrt(4-3*h))));
            return new Vector2(depth*aspect,depth);
        }

        void ShapeBody()
        {
            float female=d.Sex;
            float fullness=Smooth(19,35,d.Mass/(d.Height*d.Height));
            float strength=Mathf.Clamp01(.23f+.85f*d.Muscle+.26f*(d.Frame-.5f));
            float tone=(.55f+.63f*strength)*(1-.64f*fullness);
            float lean=1-fullness;
            float floor=.012f*rig.FootScale;
            float h=d.Height-floor;
            float breast=floor+h*Mathf.Lerp(.73489f,.71937f,female);
            float belt=floor+h*Mathf.Lerp(.60161f,.60198f,female);
            float seat=Torso(1,0).p.y;
            float high=Mathf.Clamp((floor+h*.513f-seat)*.63f,-.018f,.004f);
            high-=.015f*fullness;
            seat+=high;
            var pelvis=Section(d.Hips,1.32f+.13f*female-.122f*fullness+.05f*(d.Frame-.5f));
            var middle=Section(d.Waist,1.305f+.07f*lean-.145f*fullness);
            var rib=Section(d.Chest,1.39f-.17f*female-.160f*fullness+.148f*(d.Frame-.5f)+.06f*(strength-.5f));
            var start=new Vector3[handStart];
            for(int k=0;k<handStart;k++)start[k]=nodes[k].p;
            var section=new Vector3[32];
            for(int row=0;row<=25;row++){
                float y=Torso(row,8).p.y+high*(1-Smooth(0,10,row));
                float lower=Smooth(seat,belt,y);
                float upper=Smooth(belt+.012f,breast,y);
                var size=Vector2.Lerp(Vector2.Lerp(pelvis,middle,lower),rib,upper);

                float waist=Bell(y-belt,.097f);
                float gut=Bell(y-belt+.056f,.078f);
                float centre=Mathf.Lerp(-.009f+.008f*fullness,.001f+.014f*fullness+.003f*female,lower);
                centre=Mathf.Lerp(centre,-.009f+.011f*female+.009f*fullness,upper);
                centre+=gut*(.003f+.008f*fullness);
                float balance=Smooth(breast+.018f,rig.ShoulderY+.037f,y);
                float follow=1-Smooth(18,25.5f,row);
                for(int j=0;j<32;j++){
                    float a=Arc(j,32),u=Mathf.Cos(a),v=Mathf.Sin(a);
                    float x=size.x*u*(1+.085f*v*v);
                    float z=size.y*v*(1+.084f*u*u);
                    float side=Mathf.Abs(x),front=Smooth(-.01f,.08f,z),back=Smooth(.002f,-.065f,z);
                    float valley=Bell(x,.021f);
                    float lats=Bell(y-breast+.035f,.123f);
                    // Lower rib arch, broad pectoral masses and obliques.
                    float plane=Bell(side-.078f,.063f);
                    float sternum=Bell(x,.024f);
                    float pad=Bell(y-breast+.006f,.061f+.018f*fullness);
                    float volume=.011f+.016f*strength+.024f*female;
                    z+=front*(volume*pad*(plane-.23f*sternum)
                        +(.005f+.008f*fullness)*gut-.0027f*tone*valley*waist
                        -.012f*tone*Bell(y-breast+.073f-.15f*side,.026f)*plane
                        +.005f*tone*Bell(side-.04f,.031f)*Bell(y-belt-.055f,.115f));
                    // Two erector columns, scapulae, iliac shelf. Let the
                    // spine regain its convexity at the base of the neck.
                    z+=back*((.006f*valley-.003f*Bell(side-.041f,.026f))*tone*Bell(y-belt-.084f,.22f)
                        -(.006f+.006f*strength)*Bell(side-.084f,.047f)*Bell(y-breast-.03f,.088f)
                        -.009f*Bell(side-.070f,.061f)*Bell(y-seat,.08f));
                    x+=Mathf.Sign(x)*(.009f*strength*Bell(side-size.x,.052f)*lats
                        +.005f*fullness*Bell(y-belt+.071f,.034f));
                    section[j]=new Vector3(x,y,z);
                }
                float perimeter=0;
                for(int j=0;j<32;j++)perimeter+=Vector3.Distance(section[j],section[(j+1)&31]);
                float target=Mathf.Lerp(Mathf.Lerp(d.Hips,d.Waist,lower),d.Chest,upper);
                // Leave the high hip and natural waist distinct. The largest
                // abdominal section lies below the umbilical tape.
                target+=.019f*fullness*gut-.013f*female*Bell(y-belt-.034f,.037f);
                target+=(.021f+.016f*female-.006f*fullness)*upper;
                target+=(.022f+.014f*female-.017f*fullness)*(1-lower);
                if(row==0)target*=.985f;
                for(int j=0;j<32;j++){
                    int k=tor[row][j];var n=nodes[k];
                    var q=section[j];
                    q.x*=target/perimeter;
                    q.z=centre+q.z*target/perimeter;
                    float edge=Smooth(.094f,.170f,Mathf.Abs(n.p.x));
                    float rate=Mathf.Lerp(follow,1-Smooth(17.3f,21.6f,row),edge);
                    n.p.x=Mathf.Lerp(n.p.x,q.x,rate);
                    n.p.z=Mathf.Lerp(n.p.z,q.z,follow);
                    // Keep the waistband at the registered height.
                    n.p.y+=high*(1-Smooth(0,10,row));
                    float armpit=Smooth(.094f,.168f,Mathf.Abs(n.p.x))*Bell(row-18.4f,3.9f);
                    // A recessed axillary fold leaves room for the adducted
                    // humerus. Let the crown keep the drop of the deltoid.
                    float pit=Bell(row-17.4f,2.7f)*Smooth(.73f,.99f,Mathf.Abs(Mathf.Cos(Arc(j,32))));
                    n.p.x-=Mathf.Sign(n.p.x)*pit*.011f;
                    n.p.z=Mathf.Lerp(n.p.z,start[k].z,pit*.75f);
                    n.p.y-=armpit*(.004f+.003f*fullness);
                    float ridge=Bell(n.p.y-rig.ShoulderY+.006f-.06f*Mathf.Abs(n.p.x),.026f);
                    n.p.z+=.005f*ridge*tone*Smooth(.012f,.047f,n.p.z)*Smooth(.02f,.077f,Mathf.Abs(n.p.x));
                    float top=balance*Smooth(19,24,row);
                    n.p.y+=top*(.011f*Bell(Mathf.Abs(n.p.x)-.069f,.048f)
                        -.029f*Smooth(.079f,.171f,Mathf.Abs(n.p.x)))*(1-Smooth(24,26,row));
                    nodes[k]=n;
                }
            }

            // Fade changes into the thighs and support a round calf above
            // the ankle. Keep heel/sole geometry, bone pivots and IK intact.
            for(int k=tor.Length*32;k<handStart;k++){
                var n=nodes[k];var p=n.p;
                float s=Mathf.Sign(p.x),y=n.pattern.y;
                if(n.part==Region.LegL || n.part==Region.LegR || n.part==Region.Trunk){
                    float calf=Bell(y-.342f,.132f)*Smooth(.128f,.22f,y);
                    float thigh=Smooth(.465f,.690f,y)*(1-Smooth(.775f,.891f,y));
                    float soft=Mathf.Clamp01((1.17f-d.LegGirth)/.34f);
                    float lift=Smooth(.56f,.79f,y);
                    float blend=Smooth(.749f,.900f,y);
                    float centre=.095f*rig.HipScale;
                    float fill=calf*(.037f+.218f*soft-.093f*fullness)+thigh*(.217f+.115f*soft+.026f*female);
                    p.x+=(p.x-s*centre)*fill*Smooth(0,.05f,Mathf.Abs(p.x));
                    // Carry most upper thigh volume in the quadriceps.
                    // Keep the crease under the seat clear in hip flexion.
                    p.z*=1+fill*(1-.87f*Smooth(.522f,.717f,y)*Smooth(-.002f,-.059f,p.z));
                    float gusset=Smooth(.025f,.093f,Mathf.Abs(n.pattern.x));
                    float seam=Smooth(.813f,.9f,y);
                    float outer=Mathf.Lerp(gusset,1,Mathf.Max(1-Smooth(.49f,.701f,y),seam));
                    float crease=Smooth(.005f,.066f,n.pattern.z)*Smooth(.648f,.751f,y)*(1-Smooth(.778f,.881f,y));
                    p=Vector3.Lerp(n.p,p,outer*(1-.94f*crease));
                    p.y+=lift*high*outer;
                    int side=n.part==Region.LegL?0:1;
                    if(n.part==Region.Trunk){
                        p.z*=1+blend*outer*(pelvis.y/.110f-1);
                    }else if(blend>0){
                        // Match the contour at the yoke, including the rear
                        // projection. Interior leg edges converge at the fork.
                        float u=Mathf.Atan2(n.pattern.z+.0035f,Mathf.Abs(n.pattern.x));
                        float coord=u*16/Mathf.PI;
                        int col=Mathf.FloorToInt(coord);
                        int a=TorsoIndex(0,side==0?16-col:col);
                        int b=TorsoIndex(0,side==0?15-col:col+1);
                        var shift=Vector3.Lerp(nodes[a].p-start[a],nodes[b].p-start[b],coord-col);
                        p+=outer*blend*Vector3.Scale(shift,new Vector3(1,0,1));
                    }
                    n.p=p;nodes[k]=n;
                }
            }
            // Blend the high thigh, yoke and pelvis through their common edges.
            // Unequal row spacing here calls for arc-length weights.
            var sum=new Vector3[handStart];
            var norm=new float[handStart];
            void Near(int a,int b){
                if(a>=handStart || b>=handStart)return;
                var delta=nodes[b].p-nodes[a].p;
                float w=1/Mathf.Max(.008f,delta.magnitude);
                sum[a]+=delta*w;norm[a]+=w;
                sum[b]-=delta*w;norm[b]+=w;
            }
            for(int pass=0;pass<5;pass++){
                for(int i=0;i<trunkEnd;i++){
                    var f=panels[i];
                    if(f.height<.67f || f.height>1.04f)continue;
                    Near(f.a,f.b);Near(f.b,f.c);Near(f.c,f.a);
                }
                for(int k=0;k<handStart;k++){
                    if(norm[k]<=0)continue;
                    var v=nodes[k];
                    var t=Smooth(.682f,.77f,v.pattern.y)*(1-Smooth(.896f,.986f,v.pattern.y));
                    t*=Mathf.Max(Smooth(.029f,.078f,Mathf.Abs(v.pattern.x)),Smooth(.816f,.9f,v.pattern.y));
                    t*=1-.61f*Smooth(.021f,.071f,v.pattern.z);
                    v.p+=.68f*t*sum[k]/norm[k];
                    nodes[k]=v;
                    sum[k]=Vector3.zero;norm[k]=0;
                }
            }
            // Carry the seam displacement into the cap with each meridian
            // of the arm. A tangent-continuous falloff keeps the elbow fixed.
            for(int b=0;b<2;b++)for(int j=0;j<20;j++){
                int c=b==0?(20-j)%20:j;
                int row=c<=2||c==19?24:c<9?26-c:c<13?18:c+6;
                int col=c<=2?c:c<9?2:c<13?10-c:c<19?-2:-1;
                int a=TorsoIndex(row,b==0?16-col:col);
                for(int r=3;r<=20;r++){
                    int k=arms[b,r,j];var n=nodes[k];
                    float t=Smooth(13,21,r);
                    float curve=Mathf.Cos(Arc(j,20)),depth=(b==0?-1:1)*Mathf.Sin(Arc(j,20));
                    float head=Bell(r-18,2.30f)*(1-Smooth(19,21,r));
                    float core=Bell(r-14.35f,3.9f);
                    n.p+=t*(nodes[a].p-start[a]);
                    n.p.y+=head*(.002f+.006f*strength)*(.5f+.5f*curve)+core*(curve*(.009f+.010f*fullness)-.004f)-head*.011f;
                    n.p.z+=depth*(head*(.012f+.009f*strength)+core*(.006f+.006f*strength+.006f*fullness));
                    n.p.y+=Bell(r-16,2.45f)*Smooth(.1f,-.81f,curve)*(.007f+.005f*fullness);
                    n.p.z+=depth*.0015f*Bell(r-5,1.6f);
                    float fold=Smooth(14,19,r)*(1-Smooth(19,21,r))*Smooth(.15f,-.54f,curve);
                    n.p=Vector3.Lerp(n.p,start[k],.48f*fold);
                    nodes[k]=n;
                }
            }
        }
    }
}
