using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace PapaNov.Humagen
{
    internal sealed partial class BodySurface
    {
        // Native MakeHuman CC0 breast targets packed into BreastTargets.bytes:
        // 0 maxcup-minfirm, 1 maxcup-avgfirm, 2 avgcup-minfirm, 3 mincup-minfirm,
        // 4 point-decr, 5 dist-decr, 6 trans-up, 7 trans-down, 8 volume-vert-down, 9 nipple-point-decr.
        sealed class BreastMorphs
        {
            internal readonly short[][] targets;
            internal static readonly BreastMorphs data=new BreastMorphs();

            BreastMorphs()
            {
                var raw=Resources.Load<TextAsset>("Humagen/BreastTargets").bytes;
                int offset=0;
                T[] Read<T>(int n) where T:struct
                {
                    var a=new T[n];
                    var b=MemoryMarshal.AsBytes(a.AsSpan());
                    raw.AsSpan(offset,b.Length).CopyTo(b);
                    offset+=b.Length;
                    return a;
                }
                int count=Read<int>(1)[0];
                targets=new short[count][];
                for(int i=0;i<count;i++){
                    int rows=Read<int>(1)[0];
                    targets[i]=Read<short>(rows*4);
                }
                if(offset!=raw.Length)throw new FormatException("BreastTargets export length");
            }
        }

        Vector3[] oldPectorals,nativeBreast;

        Vector3[] NativeBreastDelta()
        {
            float bmi=d.Mass/(d.Height*d.Height);
            float volume=d.Sex*Smooth(18f,21f,bmi);
            if(volume<=0)return null;
            float full=Smooth(21.5f,30f,bmi);
            // Weights on native MakeHuman CC0 breast targets interpolated from
            // medium build (full=0) to fuller build (F72, full~0.875).
            float[] w={
                Mathf.Lerp(0.00f,0.14f,full),  // 0: maxcup-minfirmness (soft gravity volume, no creases in a squat)
                Mathf.Lerp(0.24f,0.22f,full),  // 1: maxcup-averagefirmness (rounded cup fullness)
                Mathf.Lerp(0.32f,0.16f,full),  // 2: averagecup-minfirmness (natural drape)
                0.00f,                         // 3: mincup-minfirmness
                Mathf.Lerp(0.72f,0.90f,full),  // 4: breast-point-decr (remove conical tip)
                Mathf.Lerp(0.32f,0.42f,full),  // 5: breast-dist-decr (reduce outward splay)
                Mathf.Lerp(1.05f,0.34f,full),  // 6: breast-trans-up (vertical placement)
                0.00f,                         // 7: breast-trans-down
                Mathf.Lerp(0.32f,0.13f,full),  // 8: breast-volume-vert-down (lower-pole fullness)
                Mathf.Lerp(0.18f,0.22f,full)   // 9: nipple-point-decr (soften apex without dimple)
            };
            var morphs=BreastMorphs.data.targets;
            var delta=new Vector3[nodes.Count];
            // 1 HM08 unit = 0.104 m at H=1.64 m; sparse targets store delta*10000.
            float unitScale=0.0000104f*(d.Height/1.64f);
            for(int t=0;t<w.Length;t++){
                float wt=w[t]*unitScale;
                if(wt==0)continue;
                var rows=morphs[t];
                for(int j=0;j<rows.Length;j+=4){
                    int k=native[rows[j]];
                    if(k<0 || k>=delta.Length)continue;
                    delta[k]+=new Vector3(rows[j+1]*wt,rows[j+2]*wt,rows[j+3]*wt);
                }
            }
            for(int k=0;k<nodes.Count;k++){
                var v=nodes[k];
                if(v.source>=0 || v.part!=Region.Trunk){delta[k]=Vector3.zero;continue;}
                var old=oldPectorals!=null?oldPectorals[k]:Vector3.zero;
                var p=(v.p-old)/d.Height;
                float ax=Mathf.Abs(p.x),y=p.y,z=p.z;
                // Stay strictly anterior to LiftedYoke's axillary cavity (z>0.025*H, |x|<0.106*H).
                float mask=volume*Smooth(.025f,.045f,z)*Smooth(.106f,.084f,ax)
                    *Smooth(.625f,.655f,y)*Smooth(.795f,.765f,y)*Smooth(.40f,.08f,Figure.ArmShare(v.weight));
                if(mask<=0){delta[k]=Vector3.zero;continue;}
                delta[k]=mask*(delta[k]-old);
            }
            return delta;
        }

        // Work on the finished yoke so the reference skin used for
        // subdivision and crease tests has exactly the original topology.
        // Locate the back relative to the *local* depth of
        // the trunk. The same depth mask works on a slender or broad chest.
        void UpperBack(bool[] used)
        {
            if(d.Sex<=0)return;
            const float low=1.24f,step=.01f;
            const int count=24;
            var back=new float[count];
            var front=new float[count];
            for(int i=0;i<count;i++){back[i]=float.MaxValue;front[i]=float.MinValue;}
            for(int i=0;i<nodes.Count;i++){
                var v=nodes[i];
                if(!used[i] || v.source>=0 || v.part!=Region.Trunk || Mathf.Abs(v.p.x)>.20f)continue;
                int row=Mathf.RoundToInt((v.pattern.y-low)/step);
                for(int j=Mathf.Max(0,row-1);j<=Mathf.Min(count-1,row+1);j++){
                    back[j]=Mathf.Min(back[j],v.p.z);
                    front[j]=Mathf.Max(front[j],v.p.z);
                }
            }
            float size=d.Sex*Mathf.Sqrt(d.Height/1.66f);
            for(int i=0;i<nodes.Count;i++){
                var v=nodes[i];
                if(!used[i] || v.source>=0 || v.part!=Region.Trunk)continue;
                float y=v.pattern.y;
                float u=(y-low)/step;
                if(u<1 || u>count-3)continue;
                int b=Mathf.FloorToInt(u);
                if(front[b]<=back[b] || front[b+1]<=back[b+1])continue;
                float zb=Mathf.Lerp(back[b],back[b+1],u-b);
                float zf=Mathf.Lerp(front[b],front[b+1],u-b);
                float rear=Smooth(.30f,.10f,(v.p.z-zb)/(zf-zb))*Smooth(.14f,.07f,Mathf.Abs(v.p.x));
                v.p.z-=.007f*size*Bell(y-1.37f,.045f)*Smooth(1.43f,1.38f,y)*rear;
                nodes[i]=v;
            }
        }

        // Use each figure's registered landmark, not a fixed
        // percentage of stature. Distances in this function are metres.
        void Pectorals(int nodeIndex,ref Vector3 p,Vector3 tip,float arm,float full)
        {
            float floor=.012f*rig.FootScale;
            float y=(p.y-floor)/(d.Height-floor);
            float trunk=Smooth(.65f,.20f,arm)*Smooth(.65f,.69f,y)*Smooth(.815f,.78f,y);
            if(trunk<=0)return;
            float x=Mathf.Abs(p.x),s=Mathf.Sign(p.x),sex=d.Sex,scale=d.Height/1.78f;
            float lo=.702f+.026f*Smooth(.04f,.13f,x);
            float pec=Smooth(.016f,.045f,x)*Smooth(.155f,.115f,x)
                *Smooth(lo-.016f,lo+.014f,y)*Smooth(.785f,.745f,y);
            p.z+=(.0055f+.0065f*d.Muscle)*(1-sex)*scale*pec*Smooth(.02f,.075f,p.z)*trunk;
            if(sex<1){
                float apex=Bell(y-.742f,.014f)*Bell(x-.084f,.045f);
                float support=Bell(y-.726f,.017f)*Bell(x-.075f,.054f);
                p.z+=scale*(1-sex)*trunk*Smooth(.065f,.103f,p.z)*(.0018f*support-.0039f*apex);
            }
            if(sex<=0 || y<=.65f || y>=.80f)return;
            // MergeChest. Support the two axillary folds
            // separately, then taper the outside of the breast into them.
            float gain=sex*scale*(1-Smooth(.20f,.65f,arm))*Smooth(.84f,.78f,y);
            float side=Smooth(-.041f,.009f,p.z);
            float axilla=Bell(y-.728f,.028f)*Smooth(.685f,.710f,y)*Smooth(.78f,.748f,y)*Smooth(.07f,.12f,x);
            float folds=Bell(p.z-.04f,.038f)+Bell(p.z+.045f,.038f);
            p.x+=s*.0095f*gain*side*axilla*(.55f+.45f*folds);
            float dx=x-Mathf.Abs(tip.x),dy=p.y-tip.y;
            float r=Mathf.Sqrt(dx*dx+dy*dy);
            float front=Smooth(-.01f,.045f,p.z);
            float edge=Smooth(.008f,.048f,dx)*Bell(y-.734f,.032f)*Smooth(-.05f,.05f,p.z);
            float rear=side*Smooth(.004f,.045f,dx)*Bell(y-.732f,.028f)*Smooth(.01f,-.055f,p.z);
            float pole=Bell(dx,.046f*scale)*Bell(dy+.024f*scale,.022f*scale);
            float slope=Bell(dx,.048f*scale)*Bell(dy-.032f*scale,.026f*scale);
            float baseCurve=Bell(dx,.052f*scale)*Bell(dy+.046f*scale,.016f*scale);
            float mass=full*Bell(dx,.068f*scale)*Bell(dy+.006f*scale,.052f*scale);
            var before=p;
            p.x-=s*gain*(.016f*edge+.0095f*rear+.005f*front*(Bell(r,.058f*scale)*Smooth(.025f,.075f,x)
                -mass*Smooth(.04f,.10f,x)*Smooth(.045f,.015f,dx)));
            p.y-=.004f*gain*front*mass*Smooth(.01f,-.04f,dy);
            p.z+=gain*(.005f*rear+front*(-.0045f*Bell(r,.024f*scale)+.0055f*slope+.0075f*pole+.004f*baseCurve+.026f*mass));
            if(oldPectorals!=null)oldPectorals[nodeIndex]=p-before;
        }

        // Apply the local correction after pose relaxation so shoulder
        // smoothing cannot propagate it above the breast.
        void UpperContours(Vector3 tip,float full,float soft)
        {
            if(d.Sex<=0)return;
            float arm=Smooth(.42f,.92f,d.Sex*Smooth(.15f,.9f,soft));
            if(arm==0 && nativeBreast==null)return;
            for(int k=0;k<nodes.Count;k++){
                var v=nodes[k];
                if(v.source>=0)continue;
                if(v.part==Region.ArmL || v.part==Region.ArmR){
                    float along=(Mathf.Abs(v.p.x)-rig.Bind[8].x)/rig.ArmScale;
                    float shaft=arm*Smooth(.12f,.19f,along)*Smooth(.329f,.212f,along);
                    if(shaft==0)continue;
                    v.p.y+=shaft*(.072f*(v.p.y-rig.ShoulderY-.006f*d.Height)+.0007f*d.Height);
                    v.p.z+=shaft*.051f*(v.p.z+.008f*d.Height);
                    nodes[k]=v;
                    continue;
                }
                if(nativeBreast==null || v.part!=Region.Trunk)continue;
                var move=nativeBreast[k];
                if(move.sqrMagnitude==0)continue;
                v.p+=move;
                nodes[k]=v;
            }
        }

        // Retain the breast root and folds. Carry the lower pole down
        // and let the side round behind the areola towards the ribs.
        Vector3 BreastVolume(Vector3 p,Vector3 centre,float full,float volume)
        {
            float x=Mathf.Abs(p.x),u=x-Mathf.Abs(centre.x),h=p.y-centre.y;
            float mask=volume*Smooth(.066f,.096f,p.z)*Smooth(.004f,.044f,x)
                *Smooth(.065f,.037f,Mathf.Abs(u))*Smooth(.048f,.026f,h)*Smooth(-.081f,-.060f,h);
            if(volume==0)return Vector3.zero;
            if(mask==0 && (x>=.105f*d.Height || p.y<=.663f*d.Height || p.y>=.764f*d.Height))
                return Vector3.zero;
            float pad=Bell(u+.012f,.064f)*Bell(h+.010f,.064f);
            float lower=Bell(u+.006f,.054f)*Bell(h+.029f,.033f);
            float side=Bell(u-.018f,.034f)*Bell(h+.003f,.060f);
            float upper=Bell(u-.003f,.043f)*Bell(h-.029f,.024f);
            float cradle=Bell(u+.012f,.052f)*Bell(h+.053f,.014f);
            float front=Smooth(.107f,.158f,p.z)*Bell(h,.049f);
            float light=1-full;
            // Let the lower pole lead the projection instead of the apex.
            // Ease the weight out at the sternum, axilla and rib cage. Work
            // in the same frame for the skin and the raised-arm normals.
            float cup=Bell(u,.061f)*Bell(h+.010f,.056f);
            float rim=Bell(u-.035f,.036f)*Bell(h-.005f,.048f);
            float cap=Bell(u,.024f)*Bell(h,.021f);
            float gravity=Smooth(.073f,.107f,p.z)*(.0185f-.009f*full);
            float weight=Bell(u,.083f)*Bell(h,.079f);
            var move=mask*new Vector3(
                Mathf.Sign(p.x)*(.003f*light*pad+full*(.008f*side-.013f*front+.0035f*upper+.001f*lower)
                    +(.004f+.004f*full)*rim),
                -(.004f+.010f*full)*Bell(u,.075f)*Bell(h,.073f)-gravity*weight,
                light*.016f*pad+full*(.009f*lower-.005f*cradle+.004f*side+.004f*upper)
                    +(.014f-.009f*full)*cup+.003f*lower+.003f*rim-.0025f*cap);
            if(full>0){
                // Spread the lateral turn above and beneath the pole.
                // Carry the curve into the rib cage across several rings.
                var q=(p+move)/d.Height;
                float lateral=Mathf.Abs(q.x);
                float blend=full*volume*Smooth(.040f,.070f,q.z)*Smooth(.040f,.066f,lateral)
                    *Smooth(.108f,.087f,lateral)*Smooth(.65f,.675f,q.y)*Smooth(.76f,.735f,q.y);
                float high=Bell(q.y-.727f,.011f);
                float low=Bell(q.y-.670f,.012f);
                float arc=.0031f*high+.0029f*low+.0022f*Bell(q.y-.7075f,.011f);
                move+=d.Height*blend*new Vector3(Mathf.Sign(p.x)*arc,
                    .001f*high-.0034f*Bell(q.y-.676f,.014f),.3f*arc);
            }
            // Fair the underside in the space of the finished cup. In a
            // sagittal section the lowest ring should turn continuously
            // from the fold to the front, including when the trunk bends.
            var local=(p+move)/d.Height;
            float depth=local.z;
            float height=local.y;
            float across=Mathf.Abs(local.x);
            float region=volume*Smooth(.043f,.060f,depth)*Smooth(.016f,.040f,across)
                *Smooth(.098f,.072f,across)*Smooth(.65f,.674f,height)*Smooth(.756f,.737f,height);
            float heavy=Smooth(.05f,.85f,full);
            float curve=Bell(height-.705f,.017f)*Bell(depth-.064f,.016f);
            float bottom=Bell(height-.685f,.018f);
            float turn=bottom*Bell(depth-.097f,.009f);
            float cradleLift=.0013f*Bell(depth-.079f,.008f)*Bell(height-.706f,.009f);
            float junction=Bell(depth-.059f,.0085f)*Bell(height-.704f,.013f);
            move.y+=d.Height*region*Mathf.Lerp(cradleLift+.0010f*junction-.0033f*curve,
                .0032f*turn-.0026f*bottom*Bell(depth-.081f,.013f),heavy);
            float soften=Smooth(.068f,.079f,depth)*Bell(height-.716f,.014f);
            move.z+=d.Height*region*Mathf.Lerp(.0017f*Bell(height-.738f,.019f)
                -.0008f*soften-.0004f*curve+.0003f*junction,.0018f*Bell(height-.695f,.019f)-.0024f*turn,heavy);
            // Rebalance the lower and lateral poles in a common, rounded
            // envelope. Preserve the medial root and the upper transition
            // into the axilla. The same displacement enters posed normals.
            local=(p+move)/d.Height;
            var centreline=new Vector3(.052f-.0025f*heavy,.720f-.0126f*heavy,.053f+.019f*heavy);
            var radii=new Vector3(.032f+.0083f*heavy,.025f+.0116f*heavy,.027f+.0083f*heavy);
            var ray=new Vector3(Mathf.Abs(local.x),local.y,local.z)-centreline;
            float radius=new Vector3(ray.x/radii.x,ray.y/radii.y,ray.z/radii.z).magnitude;
            float roll=volume*Smooth(.044f,.066f,local.z)*Smooth(.010f,.032f,across)
                *Smooth(.105f,.080f,across)*Smooth(.663f,.680f,local.y)*Smooth(.764f,.740f,local.y)
                *Smooth(.43f,.73f,radius)*Smooth(1.69f,1.19f,radius);
            if(roll>0){
                ray.x*=Mathf.Sign(p.x)*(.78f-.27f*heavy);
                move+=d.Height*(.78f-.22f*heavy)*roll*(1/radius-1)*ray;
                // Round the lateral ridge where the two arcs meet.
                float ridge=heavy*Bell(local.y-.699f,.0114f)*Bell(Mathf.Abs(local.x)-.087f,.007f);
                move.x-=Mathf.Sign(p.x)*d.Height*.00065f*roll*ridge;
            }
            return move;
        }

        // Fit the lateral contours and spinal groove after the pose
        // corrections so their relaxation cannot reach adjacent regions.
        void TorsoContours(float pectoral,float leanMale,float bmi,float slender)
        {
            float stocky=(1-d.Sex)*Smooth(24f,27.5f,bmi);
            float flank=d.Sex*(1-slender)*Smooth(26f,22f,bmi);
            for(int k=0;k<nodes.Count;k++){
                var v=nodes[k];
                if(v.source>=0)continue;
                var p=v.p/d.Height;
                float x=Mathf.Abs(p.x),y=p.y;
                if(slender>0){
                    v.p.x+=slender*d.Height*HipWidth(p);
                    nodes[k]=v;
                }
                if(flank>0 && y>.371f && y<.623f && x<.123f){
                    v.p+=d.Height*flank*PelvicContour(p);
                    nodes[k]=v;
                }
                // Gently define the waist above the iliac crest so the pelvis-to-waist
                // flare stays smooth without creating a kink in 50-58%H.
                if(flank>0 && y>.530f && y<.630f && x>.043f && x<.123f){
                    float side=Smooth(.043f,.085f,x)*Smooth(.123f,.105f,x);
                    float waist=Smooth(.530f,.595f,y)*Smooth(.630f,.602f,y);
                    v.p.x-=Mathf.Sign(p.x)*d.Height*.0008f*flank*side*waist;
                    nodes[k]=v;
                }
                if(v.part!=Region.Trunk || y<.573f || y>.82f)continue;
                if(stocky>0 && y<.746f && x>.035f){
                    // Let the obliques taper below the lower ribs. Restore
                    // the upper costal arch below the socket.
                    float side=Smooth(.035f,.080f,x)*Smooth(.134f,.110f,x);
                    float waist=Smooth(.585f,.604f,y)*Smooth(.697f,.671f,y);
                    float arch=Bell(y-.714f,.016f)*Smooth(.746f,.727f,y);
                    v.p.x+=Mathf.Sign(p.x)*d.Height*stocky*side*(.0036f*arch-.00458f*waist);
                    nodes[k]=v;
                }
                float dz=0;
                if(p.z<-.008f && x<.030f){
                    float thorax=Smooth(.600f,.715f,y)*Smooth(.820f,.784f,y);
                    float lumbar=(.0013f-.0004f*d.Sex)*Bell(y-.604f,.035f);
                    float depth=(.0017f+lumbar)*Smooth(.573f,.602f,y)*Smooth(.800f,.759f,y)
                        +(.0045f-.0013f*d.Sex)*thorax;
                    depth+=.0050f*leanMale*Bell(y-.596f,.025f)*Smooth(.573f,.591f,y)*Smooth(.666f,.641f,y);
                    dz=-depth*Bell(x,.0115f)*Smooth(.030f,.020f,x)*Smooth(-.008f,-.019f,p.z);
                }else if(p.z>.020f && pectoral>0){
                    float body=Smooth(.020f,.052f,p.z)*Smooth(.006f,.030f,x)
                        *Smooth(.093f,.068f,x)*Smooth(.683f,.722f,y)*Smooth(.805f,.771f,y);
                    // Carry the volume above and below the apex to keep
                    // the rounded silhouette in profile.
                    dz=.0037f*pectoral*body*(1-.31f*Bell(y-.7435f,.019f));
                }
                if(dz==0)continue;
                v.p.z+=dz*d.Height;
                nodes[k]=v;
            }
        }

        // Limit the MergeChest pose corrections to the front of the
        // female chest. Blend back into our own shoulder and abdomen.
        float ChestPatch(float y,float z,float arm)
        {
            if(d.Sex<=0 || arm>=.68f || z<=-.004f)return 0;
            return d.Sex*Smooth(.64f,.69f,y)*Smooth(.825f,.78f,y)*Smooth(-.004f,.021f,z)*Smooth(.68f,.12f,arm);
        }

        // With the arm raised the pectoral lifts the breast, more at the side
        // and at the top than below and at the sternum. Over the areola
        // that gradient read as a slanting oval. Move the skin within a few
        // centimetres of the nipple as one piece with it and spread the
        // stretch over a ring around the breast instead.
        void KeepAreola(Vector3[] delta,Vector3[] posed)
        {
            float H=d.Height;
            float inner=.021f*H,outer=.052f*H;
            for(int side=-1;side<=1;side+=2){
                int tip=native[side>0?NippleRight:NippleLeft];
                var c=nodes[tip].p;var dc=delta[tip];
                for(int k=0;k<nodes.Count;k++){
                    var v=nodes[k];
                    if(v.source>=0 || side*v.p.x<=0 || v.p.z<c.z-.06f*H)continue;
                    if(Figure.ArmShare(v.weight)>.05f)continue;
                    float w=d.Sex*Smooth(outer,inner,(v.p-c).magnitude);
                    if(w<=0)continue;
                    var change=(dc-delta[k])*w;
                    delta[k]+=change;posed[k]+=change;
                }
            }
        }

        // Sink the acromial end towards the clavicle while keeping
        // the shoulder slope high behind it. Never move the seam itself.
        void Girdle(ref Vector3 p,float trained)
        {
            var pivot=rig.Bind[8];
            float x=Mathf.Abs(p.x),y=rig.PatternY(p.y),dx=x-pivot.x;
            float fore=Smooth(-.035f,.02f,p.z-pivot.z);
            float w=Smooth(-.10f,-.02f,dx)*Smooth(.07f,.02f,dx)*Smooth(.005f,.035f,p.y-pivot.y)*fore;
            float trap=Bell(x-.12f,.05f)*Smooth(.06f,.09f,x)*(1-.7f*fore)
                *Smooth(1.40f,1.45f,y)*Smooth(1.525f,1.495f,y);
            p.y+=(1-d.Sex)*(.016f*Mathf.Sqrt(d.Height/1.78f)*trap-Mathf.Lerp(.012f,.006f,trained)*w);
        }
    }
}
