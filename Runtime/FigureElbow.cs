using UnityEngine;

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        // Under linear skinning the radius in the plane of flexion is
        // multiplied by cos(bend / 2) at equal bone weights. Follow the
        // outside of that bend even when the arm twists above the head.
        static readonly string[,] ElbowNames={
            {"Left elbow medial","Left elbow back","Left elbow lateral"},
            {"Right elbow medial","Right elbow back","Right elbow lateral"}
        };
        static readonly string[] WristTwistNames={"Left wrist twist","Right wrist twist"};
        static readonly string[] WristBendNames={"Left wrist bend","Right wrist bend"};

        internal static readonly string[,] ForearmNames={
            {"Left forearm transverse","Left forearm depth","Left forearm shear",
             "Left forearm outer transverse","Left forearm outer depth","Left forearm outer shear"},
            {"Right forearm transverse","Right forearm depth","Right forearm shear",
             "Right forearm outer transverse","Right forearm outer depth","Right forearm outer shear"}
        };

        // Use the same transverse plane in the elbow's local frame and in the
        // spread mesh. The longitudinal component must not lengthen the arm.
        internal static void ForearmBasis(Vector3 shaft,out Vector3 x,out Vector3 y)
        {
            x=Vector3.ProjectOnPlane(Vector3.right,shaft).normalized;
            y=Vector3.Cross(shaft,x);
        }

        internal sealed partial class Tailor
        {
            // Same oblique crease as Fold, in the spread arm.
            float ElbowDepth(Vector3 d)=>(d.z+.30f*d.y)/rig.ArmGirth;

            // How far the hinge lies behind the centre of the fitted section.
            // A joint already full on the outside needs no extra tip. Penalise
            // distance along the shaft so a muscle belly cannot set the radius.
            float ElbowSupport(Vector3 centre)
            {
                float front=0,back=0;
                foreach(var entry in remap){
                    var d=points[entry.Value]-centre;
                    float t=d.x/rig.ArmScale;
                    if(Mathf.Abs(t)>.09f)continue;
                    float r=ElbowDepth(d);
                    float penalty=t*t/.060f;
                    front=Mathf.Max(front,r-penalty);
                    back=Mathf.Max(back,-r-penalty);
                }
                return Smooth(0,.45f,(front-back)/Mathf.Max(.001f,front+back));
            }

            void ForearmShapes(Mesh mesh)
            {
                // Bound the patch on both sides, clear of the shoulder and wrist.
                const float upperFraction=.32f,forearmSpan=.110f;
                var normals=mesh.normals;
                var turned=new Vector3[points.Length];
                for(int i=0;i<2;i++){
                    int elbow=i==0?6:9;
                    var part=i==0?Region.ArmL:Region.ArmR;
                    var centre=rig.Spread(part,rig.Bind[elbow]);
                    var spread=Quaternion.Euler(0,0,i==0?-90:90);
                    var bone=rig.Bind[elbow+1]-rig.Bind[elbow];
                    var shaft=spread*bone.normalized;
                    ForearmBasis(bone.normalized,out var x,out var y);
                    float support=ElbowSupport(centre);
                    var upper=centre-rig.Bind[elbow-1];
                    var proximal=-upper/upper.sqrMagnitude;
                    int side=i==0?-1:1;
                    x=spread*x;
                    y=spread*y;
                    for(int channel=0;channel<ForearmNames.GetLength(1);channel++){
                        int mode=channel%3;
                        // The three symmetric components of a radial stretch.
                        Vector3 Component(Vector3 v)
                        {
                            float a=Vector3.Dot(v,x),b=Vector3.Dot(v,y);
                            return mode==0?x*a:mode==1?y*b:x*b+y*a;
                        }
                        // The two diagonal weights sum to the free part of the bend.
                        // Subtract the projected stretch from that trace to
                        // distribute a wider, softer bulge across the flanks.
                        Vector3 Joint(Vector3 d,Vector3 forearm,out float coverage)
                        {
                            float t=side*d.x/rig.ArmScale;
                            float fade=Smooth(upperFraction,.205f,Vector3.Dot(d,proximal))*Smooth(forearmSpan,.075f,t);
                            float inner=Smooth(-.026f,.026f,ElbowDepth(d));
                            // The pad above the crease rolls towards the forearm.
                            // Replace the existing forearm stretch on this side
                            // to avoid a second ridge just beyond the joint.
                            coverage=fade*inner;
                            float Bell(float x,float radius)=>Mathf.Exp(-x*x/(radius*radius));
                            float span=Bell(t,.067f);
                            float lift=Mathf.Lerp(.58f*support*span,.74f*Bell(t+.017f*support,.052f),inner);
                            float width=.30f*Bell(t,.080f);
                            var radial=new Vector3(0,d.y,d.z);
                            var offset=(lift-width)*Component(radial)-inner*forearm;
                            if(mode!=2){
                                offset+=width*radial;
                                // Spread the inner fold along both shafts as
                                // its restored radius takes up space between them.
                                offset.x+=(.50f*d.x+side*.024f*support*rig.ArmGirth)*inner*span;
                            }
                            return fade*offset;
                        }
                        System.Array.Clear(shape,0,shape.Length);
                        System.Array.Clear(turned,0,turned.Length);
                        bool any=false;
                        foreach(var entry in remap){
                            int k=entry.Value;
                            if(k<seam)continue;
                            var w=influences[k];
                            if(w.weight1<=0)continue;
                            bool lower=w.boneIndex0==elbow && w.boneIndex1==elbow-1;
                            if(!lower && (channel>=3 || w.boneIndex1!=elbow || w.boneIndex0!=elbow-1))continue;
                            // Squared radius loss under linear blending is proportional
                            // to 4*w0*w1. Use a bounded first-order correction
                            // that fades out at the crease and the rigid shaft.
                            const float start=.55f,end=.85f;
                            float t=Mathf.InverseLerp(start,end,lower?w.weight0:w.weight1);
                            float mix=2*w.weight0*w.weight1;
                            var d=points[k]-centre;
                            if(channel>=3){
                                // In a closed fold, support the free extensor side
                                // only. Use radial direction, independent of girth.
                                float a=Vector3.Dot(d,x),b=Vector3.Dot(d,y);
                                float radius=Mathf.Sqrt(a*a+b*b);
                                mix*=1.5f*Smooth(0,.6f*radius,-b);
                            }
                            float gain=mix*(t*t*(3-2*t));
                            bool joint=channel<3 && Vector3.Dot(d,proximal)<upperFraction && side*d.x<forearmSpan*rig.ArmScale;
                            if(gain<=0 && !joint)continue;
                            var radial=Component(d);
                            shape[k]=gain*radial;
                            // Linear skinning contracts the normal as well. Restore
                            // its radial component and account for the slope of the
                            // fade, estimating the weight span by the shaft length.
                            var n=normals[k];
                            float slope=mix*6*t*(1-t)/((end-start)*bone.magnitude);
                            var change=gain*Component(n)-shaft*(slope*Vector3.Dot(n,radial));
                            if(joint){
                                var forearm=shape[k];
                                shape[k]+=Joint(d,forearm,out float coverage);
                                change*=1-coverage;
                                // First-order inverse transpose of the added
                                // deformation, evaluated only at mesh creation.
                                float Slope(Vector3 axis)
                                {
                                    var h=.0005f*axis;
                                    return Vector3.Dot(n,Joint(d+h,forearm,out _)-Joint(d-h,forearm,out _))/.001f;
                                }
                                change-=new Vector3(Slope(Vector3.right),Slope(Vector3.up),Slope(Vector3.forward));
                            }
                            turned[k]=Vector3.ProjectOnPlane(change,n);
                            any=true;
                        }
                        if(!any)continue;
                        foreach(var pair in twins){
                            if(pair.x>=points.Length || pair.y>=points.Length)continue;
                            shape[pair.x]=shape[pair.y];
                            turned[pair.x]=turned[pair.y];
                        }
                        mesh.AddBlendShapeFrame(ForearmNames[i,channel],100,shape,turned,null);
                    }
                }
            }

            void ElbowShapes(Mesh mesh,Vector3[] points,Vector3[] normals,Vector3[] moved,Vector3[] turned)
            {
                for(int i=0;i<2;i++){
                    int side=i==0?-1:1;
                    var centre=rig.Spread(i==0?Region.ArmL:Region.ArmR,rig.Bind[i==0?6:9]);
                    for(int j=0;j<3;j++){
                        var axis=j==1?Vector3.back:j==0?Vector3.down:Vector3.up;
                        float span=j==1?.058f*rig.ArmScale:.078f*rig.ArmScale;
                        System.Array.Clear(moved,0,moved.Length);
                        System.Array.Clear(turned,0,turned.Length);
                        bool any=false;
                        foreach(var kv in remap){
                            int k=kv.Value;
                            if(k<seam)continue;
                            var d=points[k]-centre;
                            float t=d.x/span;
                            if(Mathf.Abs(t)>=1.7f)continue;
                            float proj=Vector3.Dot(d,axis);
                            float lobe=Smooth(-.018f,.025f,proj);
                            float h=.020f*rig.ArmGirth*lobe*Mathf.Exp(-t*t)*Smooth(1.7f,1.15f,Mathf.Abs(t));
                            // Distinct bony olecranon crest on posterior flexion.
                            if(j==1){
                                float crest=Smooth(.004f,.028f,proj)*Mathf.Exp(-(t*1.65f)*(t*1.65f));
                                h+=.0075f*rig.ArmGirth*crest;
                            }
                            if(h<=0)continue;
                            moved[k]=axis*h;
                            turned[k]=Vector3.right*(2*t*h/span*Vector3.Dot(normals[k],axis));
                            any=true;
                        }
                        if(!any)continue;
                        foreach(var pair in twins){
                            if(pair.x>=points.Length || pair.y>=points.Length)continue;
                            moved[pair.x]=moved[pair.y];
                            turned[pair.x]=turned[pair.y];
                        }
                        mesh.AddBlendShapeFrame(ElbowNames[i,j],100,moved,turned,null);
                    }
                }
            }

            // Anti-candy-wrapper twist and wrist-flexion volume preservation.
            // Works under both Pose/FitOutfit and external Humanoid Animator
            // without changing bone rotations.
            void WristShapes(Mesh mesh,Vector3[] points,Vector3[] normals,Vector3[] moved,Vector3[] turned)
            {
                var bw=influences;
                for(int i=0;i<2;i++){
                    int side=i==0?-1:1;
                    int elBone=i==0?6:9;
                    int wrBone=i==0?7:10;
                    var part=i==0?Region.ArmL:Region.ArmR;
                    var elPos=rig.Spread(part,rig.Bind[elBone]);
                    var wrPos=rig.Spread(part,rig.Bind[wrBone]);
                    var axis=(wrPos-elPos).normalized;
                    for(int mode=0;mode<2;mode++){
                        System.Array.Clear(moved,0,moved.Length);
                        System.Array.Clear(turned,0,turned.Length);
                        bool any=false;
                        float gain=mode==0?.24f:.15f;
                        for(int k=seam;k<points.Length;k++){
                            var w=bw[k];
                            float wEl=w.boneIndex0==elBone?w.weight0:w.boneIndex1==elBone?w.weight1:0f;
                            float wWr=w.boneIndex0==wrBone?w.weight0:w.boneIndex1==wrBone?w.weight1:0f;
                            float mix=4f*wEl*wWr;
                            if(mix<=.02f)continue;
                            if(mode==1){
                                // Concentrate bend volume preservation near the wrist crease.
                                float distFromWrist=Mathf.Abs(Vector3.Dot(points[k]-wrPos,axis));
                                mix*=Smooth(.065f*rig.ArmScale,.012f*rig.ArmScale,distFromWrist);
                                if(mix<=.02f)continue;
                            }
                            var d=points[k]-elPos;
                            var radial=d-axis*Vector3.Dot(d,axis);
                            if(radial.sqrMagnitude<1e-8f)continue;
                            moved[k]=radial*(gain*mix);
                            any=true;
                        }
                        if(!any)continue;
                        foreach(var pair in twins){
                            if(pair.x>=points.Length || pair.y>=points.Length)continue;
                            if(moved[pair.y].sqrMagnitude>moved[pair.x].sqrMagnitude)moved[pair.x]=moved[pair.y];
                            else moved[pair.y]=moved[pair.x];
                        }
                        mesh.AddBlendShapeFrame(mode==0?WristTwistNames[i]:WristBendNames[i],100,moved,null,null);
                    }
                }
            }
        }
    }
}
