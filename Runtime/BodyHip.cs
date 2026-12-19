using System.Collections.Generic;
using UnityEngine;

namespace PapaNov.Humagen
{
    internal sealed partial class BodySurface
    {
        internal readonly List<(int node,Vector3 move,Vector3 normal)> hipFold=new();

        // Lateral width from the greater trochanter to the waist.
        // Keep the rear fold and the anterior contact patch free.
        static float HipWidth(Vector3 p)
        {
            float x=Mathf.Abs(p.x),y=p.y;
            if(y<=.426f || y>=.665f || x<=.053f || x>=.135f)return 0;
            float side=Smooth(.053f,.076f,x)*Smooth(.135f,.112f,x)
                *Smooth(.426f,.476f,y)*Smooth(.665f,.620f,y);
            float width=.0020f+.0044f*Bell(y-.473f,.032f)+.0027f*Bell(y-.621f,.028f);
            float rear=Smooth(-.017f,.002f,p.z)*Smooth(.046f,.014f,p.z)*(1+.42f*Smooth(.015f,-.006f,p.z));
            return Mathf.Sign(p.x)*side*width*rear;
        }

        // Support the trochanter from below, then taper into the lateral
        // thigh. Keep the medial separation on the upper leg, off the knee.
        // The contact shape in a squat already solves its own clearance.
        static Vector3 ThighContour(Vector3 p,float light,float slender,float taper)
        {
            float x=Mathf.Abs(p.x),y=p.y;
            if(y<=.291f || y>=.595f || light+taper<=0)return Vector3.zero;
            float outer=Smooth(.051f,.085f,x)*Smooth(.129f,.108f,x)
                *Smooth(-.047f,-.010f,p.z)*Smooth(.050f,.021f,p.z);
            // Carry the athletic flank down towards the knee without
            // taking depth off the posterior fold or the contact surface.
            float side=taper*outer*Smooth(.057f,.082f,x)*Smooth(.393f,.435f,y)*Smooth(.513f,.444f,y)
                *Smooth(-.026f,-.004f,p.z);
            float inside=Smooth(.038f,.011f,x)*Smooth(.001f,.004f,x);
            float lower=Smooth(.297f,.327f,y)*Smooth(.390f,.348f,y);
            float gap=inside*lower*(.0015f+.00095f*Bell(y-.337f,.023f));
            float slope=.0028f*Bell(y-.438f,.024f)+.00034f*Bell(y-.498f,.024f)
                -.0009f*Bell(y-.393f,.021f);
            float flare=.0023f*Bell(y-.482f,.048f)-.0026f*Bell(y-.548f,.032f);
            float sweep=Smooth(.595f,.570f,y)*Smooth(.345f,.372f,y)
                *Mathf.Lerp(flare,slope,slender);
            // Fair the outer lip into the hamstrings rather than drawing
            // the medial fold all the way across the rear of the thigh.
            float rear=Smooth(-.017f,-.040f,p.z)*Smooth(.041f,.063f,x)*Smooth(.095f,.070f,x);
            float roll=Bell(y-.456f,.021f)*Smooth(.395f,.427f,y)*Smooth(.508f,.480f,y);
            // Restore feminine hip breadth on the medium female build: match a natural
            // pelvis-to-shoulder ratio with a broad, smooth hip curve.
            float middle=light*(1-slender)*Smooth(.372f,.456f,y)*Smooth(.595f,.497f,y);
            float breadth=middle*Smooth(.044f,.095f,x)*Smooth(.132f,.112f,x)
                *(.0018f-.0024f*Bell(y-.498f,.078f)+.0010f*Bell(y-.402f,.028f));
            // Ease both sides of the transition from the lumbar hollow
            // to the thigh. Stay off the medial end of the crease.
            float back=middle*Smooth(-.012f,-.043f,p.z)*Smooth(.008f,.024f,x);
            float profile=back*(.0027f*Bell(y-.511f,.044f)
                -.0033f*Bell(y-.438f,.014f)+.0031f*Bell(y-.455f,.012f)
                -.0016f*Bell(y-.471f,.014f));
            return new Vector3(Mathf.Sign(p.x)*(light*(gap+outer*sweep)-side-breadth),0,
                -.0020f*light*rear*roll+profile);
        }

        // Blend the gluteal crown into the lumbar hollow and carry the
        // lateral curve across the top of the hip flexion patch.
        static Vector3 PelvicContour(Vector3 p)
        {
            float x=Mathf.Abs(p.x),y=p.y;
            if(y<=.371f || y>=.623f || x>=.123f)return Vector3.zero;
            float side=Smooth(.050f,.090f,x)*Smooth(.123f,.109f,x)
                *Smooth(.371f,.445f,y)*Smooth(.623f,.590f,y);
            float thigh=.00205f*Bell(y-.479f,.063f)*Smooth(-.045f,-.016f,p.z);
            float crest=.00104f*Bell(y-.512f,.024f)-.00152f*Bell(y-.539f,.022f)
                +.00094f*Bell(y-.571f,.026f);
            float rear=Smooth(-.008f,-.030f,p.z)*Smooth(.004f,.026f,x)
                *Smooth(.073f,.040f,x)*Smooth(.490f,.510f,y)*Smooth(.620f,.600f,y);
            // Redistribute the existing rings over the turn instead of
            // flattening the projection or moving the crease below it.
            float drop=.0034f*Bell(y-.533f,.020f)-.0012f*Bell(y-.566f,.017f);
            float arc=.00046f*Bell(y-.538f,.020f)
                -.00125f*Bell(y-.572f,.0135f)-.00113f*Bell(y-.587f,.0125f);
            return new Vector3(0,-rear*drop,rear*arc);
        }

        // Bend both thighs in the reference squat, fair the compressed
        // skin there, then bring the position and normal deltas back to
        // the bind frame. Only the two hip rotations drive this correction.
        void HipFold(float slender)
        {
            int count=nodes.Count;
            var posed=new Vector3[count];
            var zone=new float[count];
            var active=new List<int>();
            var faces=new List<Panel>();
            // Use a slightly narrower stance than the clothed squat to
            // cover seated poses and a single raised thigh as well.
            var left=Matrix4x4.Rotate(Quaternion.Euler(-104,-2,-10));
            var right=Matrix4x4.Rotate(Quaternion.Euler(-104,2,10));
            // Match the thigh axes in the reference deep squat.
            Matrix4x4 Flex(int hip,int side)
            {
                float lift=104*Mathf.Deg2Rad,abduction=14*Mathf.Deg2Rad;
                var axis=new Vector3(side*Mathf.Sin(abduction)*Mathf.Cos(lift),
                    -Mathf.Cos(abduction)*Mathf.Cos(lift),Mathf.Sin(lift));
                var thigh=rig.Bind[hip+1]-rig.Bind[hip];
                return Matrix4x4.Rotate(Quaternion.AngleAxis(-side*6,axis)*Quaternion.FromToRotation(thigh,axis));
            }
            var flexL=Flex(11,-1);
            var flexR=Flex(14,1);
            float light=d.Sex*Smooth(26f,22f,d.Mass/(d.Height*d.Height));
            float taper=(1-d.Sex)*(.0095f*Smooth(.57f,.85f,d.Muscle)+.0023f*Smooth(.54f,.70f,d.Frame));
            float waist=rig.HipY+.025f*d.Height;
            Matrix4x4 Bend(int k,out Vector3 pivot,bool deep=false)
            {
                var v=nodes[k];
                int hip=v.p.x<0?11:14;
                pivot=rig.Bind[hip];
                var b=v.weight;
                float w=b.boneIndex0==hip?b.weight0:b.boneIndex1==hip?b.weight1:0;
                var m=deep && v.p.y<waist?(hip==11?flexL:flexR):(hip==11?left:right);
                for(int i=0;i<3;i++)for(int j=0;j<3;j++)
                    m[i,j]=Mathf.Lerp(i==j?1:0,m[i,j],w);
                return m;
            }
            float Separation(Vector3 p)
            {
                float y=(p.y-rig.HipY)/d.Height;
                return Mathf.Sign(p.x)*d.Height*.006f*Smooth(-.081f,-.129f,y)*Smooth(-.238f,-.219f,y)
                    *Smooth(.047f,.015f,Mathf.Abs(p.x)/d.Height);
            }
            for(int k=0;k<count;k++){
                var v=nodes[k];
                if(v.source>=0 || v.part!=Region.Trunk && v.part!=Region.LegL && v.part!=Region.LegR)continue;
                var p=v.p;
                float y=(p.y-rig.HipY)/d.Height;
                if(y<-.28f || y>.13f)continue;
                var m=Bend(k,out var pivot);
                posed[k]=pivot+m.MultiplyVector(p-pivot);
                float falloff=Smooth(-.158f,-.09f,y)*Smooth(.08f,.02f,y);
                float inner=Smooth(.048f,.021f,Mathf.Abs(p.x)/d.Height)*Smooth(-.007f,-.042f,y);
                float front=Smooth(-.015f,.024f,p.z/d.Height);
                zone[k]=falloff*Mathf.Lerp(.12f,1,Mathf.Max(.55f*inner,front));
                // The medial surfaces keep contact past the end of the
                // hip patch. Translate them with their own thigh normals.
                if(y<=-.158f){
                    float separation=Separation(p);
                    var contour=ThighContour(p/d.Height,light,slender,taper)*d.Height;
                    if(separation!=0 || contour!=Vector3.zero){
                        v.p+=contour;
                        nodes[k]=v;
                        hipFold.Add((k,Vector3.right*separation-contour,Vector3.zero));
                    }
                }
                // Relieve the low ridge between the thighs before relaxing
                // it into the undersides of the two raised legs.
                posed[k].y+=.012f*d.Height*inner*falloff*Smooth(0,-.036f,(posed[k].y-pivot.y)/d.Height);
            }
            var degree=new int[count];
            var sum=new Vector3[count];
            foreach(var f in skin){
                if(zone[f.a]+zone[f.b]+zone[f.c]==0)continue;
                degree[f.a]+=2;degree[f.b]+=2;degree[f.c]+=2;
                faces.Add(f);
            }
            for(int i=0;i<count;i++)if(zone[i]>0 && degree[i]>0)active.Add(i);
            void Relax(List<int> indices,List<Panel> patch)
            {
                foreach(int k in indices)sum[k]=Vector3.zero;
                foreach(var f in patch){
                    sum[f.a]+=posed[f.b]+posed[f.c];
                    sum[f.b]+=posed[f.c]+posed[f.a];
                    sum[f.c]+=posed[f.a]+posed[f.b];
                }
                foreach(int k in indices)posed[k]=Vector3.Lerp(posed[k],sum[k]/degree[k],.46f*zone[k]);
            }

            // First relax the crease, then spread its two sides and
            // let the neighbouring rings follow for four more passes.
            for(int pass=0;pass<16;pass++){
                if(pass==12)foreach(int k in active){
                    var v=nodes[k].p;
                    float y=(v.y-rig.HipY)/d.Height;
                    float front=Smooth(-.010f,.030f,v.z/d.Height)*Smooth(-.136f,-.071f,y)*Smooth(.08f,.012f,y);
                    float slide=.008f*d.Height*front*(2*Smooth(-.078f,.003f,y)-1);
                    posed[k]+=new Vector3(0,slide,-slide);
                }
                Relax(active,faces);
            }
            // Relax in the actual contact pose. Retain the previous solution
            // at the waist so the fold cannot affect the upper pelvis.
            for(int k=0;k<count;k++){
                if(degree[k]==0 || nodes[k].p.y>=waist)continue;
                var b=nodes[k].weight;
                if(b.boneIndex0!=11 && b.boneIndex0!=14 && b.boneIndex1!=11 && b.boneIndex1!=14)continue;
                var reverse=Bend(k,out var pivot).inverse;
                var turned=Bend(k,out _,true);
                posed[k]=pivot+turned.MultiplyVector(reverse.MultiplyVector(posed[k]-pivot));
            }
            // Finish the fold locally. Carry the compressed inner thigh
            // away from the midline and round the underside of the seat.
            var fold=new List<int>();
            foreach(int k in active){
                var p=nodes[k].p/d.Height;
                float x=Mathf.Abs(p.x),y=p.y-rig.HipY/d.Height;
                float seat=Smooth(.041f,-.019f,p.z)*Smooth(.001f,.034f,x)
                    *Smooth(-.14f,-.085f,y)*Smooth(.023f,-.035f,y);
                float inner=Smooth(.049f,.021f,x)*Smooth(-.020f,.004f,p.z)
                    *Smooth(-.004f,-.037f,y)*Smooth(-.139f,-.084f,y);
                zone[k]=Mathf.Max(inner,.26f*seat);
                if(zone[k]>0)fold.Add(k);
            }
            var local=new List<Panel>();
            foreach(var f in faces)
                if(zone[f.a]+zone[f.b]+zone[f.c]>0)local.Add(f);
            for(int pass=0;pass<23;pass++)Relax(fold,local);
            foreach(int k in fold){
                var p=nodes[k].p/d.Height;
                float y=p.y-rig.HipY/d.Height;
                float round=Bell(Mathf.Abs(p.x)-.053f,.053f)*Bell(y+.052f,.06f)
                    *Smooth(.007f,-.035f,p.z)*zone[k];
                posed[k].y-=.015f*d.Height*round;
            }
            foreach(int k in active){
                var p=nodes[k].p;
                posed[k].x+=Separation(p);
                sum[k]=Vector3.zero;
            }
            foreach(var f in faces){
                var n=Vector3.Cross(posed[f.b]-posed[f.a],posed[f.c]-posed[f.a]);
                sum[f.a]+=n;sum[f.b]+=n;sum[f.c]+=n;
            }
            float full=d.Sex*Smooth(23f,28f,d.Mass/(d.Height*d.Height));
            foreach(int k in active){
                var inverse=Bend(k,out var pivot,true).inverse;
                var delta=pivot+inverse.MultiplyVector(posed[k]-pivot)-nodes[k].p;
                // The fold is visible in stance and opens in flexion.
                var v=nodes[k];
                var seat=(SeatFold(v.p/d.Height)+ThighContour(v.p/d.Height,light,slender,taper))*d.Height;
                v.p+=seat;
                nodes[k]=v;
                delta-=seat;
                // The lip of the compressed thigh almost touches the pelvis.
                // Ease the change of tangent on either side of that contact
                // in the flexed frame only. Keep the actual surfaces apart.
                var normal=sum[k];
                var p=v.p/d.Height;
                // Let the neutral outer thigh return to the rounded,
                // compressed surface solved above in full flexion.
                if(slender>0)delta.x-=slender*d.Height*HipWidth(p)*Smooth(.562f,.507f,p.y);
                float y=p.y-rig.HipY/d.Height;
                float contact=Smooth(.022f,.053f,Mathf.Abs(p.x))*Smooth(-.012f,.027f,p.z)
                    *Smooth(-.122f,-.081f,y)*Smooth(.015f,-.017f,y);
                if(contact>0){
                    var axis=normal.normalized;
                    float blend=contact*Smooth(-.46f,.28f,axis.y);
                    normal.z*=1-.69f*blend;
                    normal.y*=1-.36f*blend;
                    normal.y+=.16f*normal.magnitude*contact*Smooth(.42f,-.15f,axis.y);
                    // The upper lip of a fuller thigh turns into the fold
                    // over a longer arc in deep flexion.
                    if(full>0){
                        float lip=full*contact*Smooth(.051f,.068f,p.z)*Smooth(-.080f,-.044f,y)
                            *Smooth(.08f,.45f,axis.y)*Smooth(.082f,.067f,Mathf.Abs(p.x));
                        normal.z=Mathf.Lerp(normal.z,.74f*normal.y,.73f*lip);
                    }
                }
                var n=inverse.MultiplyVector(normal).normalized;
                hipFold.Add((k,delta,n));
            }
        }
    }

    public sealed partial class Figure
    {
        float ShapeHip(int side)
        {
            var axis=joint[(int)Hip(side)].localRotation*Vector3.down;
            float bend=Mathf.Atan2(axis.z,-axis.y)*Mathf.Rad2Deg;
            float flex=Smooth(32,104,bend);
            SetShape(side<0?"Left hip flex":"Right hip flex",100*flex);
            return flex;
        }

        internal sealed partial class Tailor
        {
            void HipShapes(Mesh mesh,Vector3[] normals,Vector3[] moved,Vector3[] turned)
            {
                var surface=field.Surface;
                for(int s=-1;s<=1;s+=2){
                    System.Array.Clear(moved,0,moved.Length);
                    System.Array.Clear(turned,0,turned.Length);
                    bool any=false;
                    foreach(var (k,delta,n) in surface.hipFold){
                        if(!remap.TryGetValue(k,out int i))continue;
                        float share=Smooth(-.024f,.024f,s*surface.nodes[k].p.x);
                        if(share<=0)continue;
                        moved[i]=share*delta;
                        turned[i]=n.sqrMagnitude>0?share*(n-normals[i]):Vector3.zero;
                        any=true;
                    }
                    if(!any)continue;
                    foreach(var t in twins){
                        if(t.x>=moved.Length || t.y>=moved.Length)continue;
                        moved[t.x]=moved[t.y];
                        if(turned[t.y].sqrMagnitude>0){
                            float share=Smooth(-.024f,.024f,s*vertices[t.y].x);
                            turned[t.x]=turned[t.y]+(normals[t.y]-normals[t.x])*share;
                        }
                    }
                    mesh.AddBlendShapeFrame(s<0?"Left hip flex":"Right hip flex",100,moved,turned,null);
                }
            }
        }
    }
}
