using UnityEngine;

namespace PapaNov.Humagen
{
    internal sealed partial class ClothMembrane
    {
        readonly bool thermal;

        // A forward swing can press the sleeve through the side panel.
        // Identify those panels by their separation in the spread pattern,
        // then distribute each correction over a small patch. Work in
        // actor space so turning in the scene preserves the separation.
        void EaseSleeve()
        {
            for(int pass=0;pass<8;pass++){
                var cloth=new CharFitSurface(x,panelIndices);
                foreach(int i in order)hit[i]=0;
                bool found=false;
                void Raise(Face f,float t){
                    if(Mathf.Abs(t)>Mathf.Abs(hit[f.a]))hit[f.a]=t;
                    if(Mathf.Abs(t)>Mathf.Abs(hit[f.b]))hit[f.b]=t;
                    if(Mathf.Abs(t)>Mathf.Abs(hit[f.c]))hit[f.c]=t;
                }
                cloth.Intersections(cloth,(i,j)=>{
                    var a=primary[i];var b=primary[j];
                    var ra=(rest[a.a]+rest[a.b]+rest[a.c])/3;
                    var rb=(rest[b.a]+rest[b.b]+rest[b.c])/3;
                    if(ra.x*rb.x<0 || Mathf.Min(ra.y,rb.y)<1.075f*height || Mathf.Abs(ra.x-rb.x)<.041f*height)return;
                    if(Mathf.Abs(ra.x)>Mathf.Abs(rb.x))(a,b)=(b,a);
                    float sign=Mathf.Sign(ra.x);
                    Raise(a,-sign*.00160f);Raise(b,sign*.00160f);
                    found=true;
                });
                if(!found)break;
                for(int k=0;k<3;k++){
                    foreach(int i in order){
                        float t=hit[i];
                        foreach(int j in links[i])if(Mathf.Abs(hit[j])*.46f>Mathf.Abs(t))t=.46f*hit[j];
                        tmp[i].x=t;
                    }
                    foreach(int i in order)hit[i]=tmp[i].x;
                }
                foreach(int i in order)if(hit[i]!=0)x[i].x+=hit[i];
            }
        }

        // The backing at the seat and extremities yields under load.
        // Keep the face of the jersey fixed while thinning its lining.
        void SettleThermal(CharFitSurface body)
        {
            foreach(int i in order){
                float y=rest[i].y/height,x0=Mathf.Abs(rest[i].x)/height;
                float panel=Ramp(1.085f,1.21f,y)*Ramp(.32f,.252f,x0);
                panel*=1-Ramp(.11f,.149f,x0)*Ramp(1.405f,1.29f,y)*Ramp(1.09f,1.22f,y);
                gauge[i]=Mathf.Min(gauge[i],Mathf.Lerp(.00105f,.00255f,panel));
                // Include the turn of the collar where it meets the neck.
                active[i]=(x0>.282f && y>1.17f) || (x0<.14f && y>1.375f);
            }
            // A short sleeve can meet a convex elbow during a stroke.
            // Probe cuff edges at quarter intervals as well as their endpoints.
            Vector3 Lift(Vector3 point,float gap){
                float depth=gap-body.Distance(point,out var n);
                return depth<=0?default:Mathf.Min(.002f,depth)*n;
            }
            for(int pass=0;pass<3;pass++){
                foreach(int i in order){
                    if(!active[i])continue;
                    x[i]+=Lift(x[i],gauge[i]+.00108f);
                    foreach(int j in links[i]){
                        if(j<=i)continue;
                        for(int k=1;k<=3;k++){
                            float t=k*.25f;
                            var q=Lift(Vector3.Lerp(x[i],x[j],t),Mathf.Lerp(gauge[i],gauge[j],t)+.00110f);
                            x[i]+=q;x[j]+=q;
                        }
                    }
                }
                foreach(var f in primary){
                    int a=f.a,b=f.b,c=f.c;
                    if(!active[a])continue;
                    var d=Lift((x[a]+x[b]+x[c])/3,(gauge[a]+gauge[b]+gauge[c])/3+.00105f);
                    if(d.sqrMagnitude==0)continue;
                    x[a]+=d;x[b]+=d;x[c]+=d;
                }
            }
            EaseSleeve();
            Normals(false);
        }
    }
}
