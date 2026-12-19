using UnityEngine;

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        static readonly int LimbLift=Shader.PropertyToID("_LimbLift");
        Vector4 lastLimbLift;

        // Drive the hanging-arm correctives (BodySurface.ArmDown) from the
        // posed upper arm: full when it hangs as in the idle stance, then
        // transfer to the rising girdle above shoulder height.
        void ShapeShoulders()
        {
            var elevation=Vector4.zero;
            var chest=joint[(int)J.Chest];
            var d=Rig.Dims;
            float full=Smooth(21.5f,29,d.Mass/(d.Height*d.Height));
            for(int i=0;i<2;i++){
                int s=i==0?-1:1;
                elevation[2+i]=ShapeHip(s);
                int a=(int)Shoulder(s);
                var shoulder=joint[a];
                var arm=chest.InverseTransformDirection(joint[a+1].position-shoulder.position).normalized;
                float drop=90-Vector3.Angle(arm,Vector3.down);
                float reach=Smooth(65,133,90-drop);
                float forward=Smooth(.36f,.985f,arm.z);
                reach*=1-forward;
                elevation[i]=reach;
                SetShape(i==0?"Left arm forward":"Right arm forward",100*forward);
                var offset=Rig.Bind[a]-Rig.Bind[(int)J.Chest];
                float lift=BodySurface.ShoulderLift(Rig);
                float slide=0;
                float swing=0;
                {
                    float close=Smooth(.145f+full*(.18f-.11f*d.Sex),.016f,s*arm.x);
                    float narrow=.0059f*(1-d.Sex)*(1-full);
                    slide=Mathf.Lerp(-narrow,.012f+.007f*full,close)*Smooth(53,15,90-drop);
                    // For a hanging female arm keep the shoulder at its
                    // socket. Obtain clearance by swinging the humerus.
                    float hanging=d.Sex*Smooth(38,21,90-drop);
                    slide*=1-hanging;
                    float clearance=.105f+.11f*full;
                    swing=hanging*Mathf.Clamp(clearance-s*arm.x,0,.18f);
                }
                shoulder.localPosition=offset+new Vector3(s*(slide-.005f*reach)*d.Height,lift*reach,0);
                if(swing>0)shoulder.rotation=Quaternion.AngleAxis(s*swing*Mathf.Rad2Deg,chest.forward)*shoulder.rotation;
                if(drop>45)ClearFlank(s,shoulder,Smooth(45,65,drop));
                ShapeElbow(s);
                SetShape(i==0?"Left arm up":"Right arm up",100*reach);
                // The longer forefoot must roll off the ground in a step.
                float pitch=-Vector3.Dot(root.up,joint[(int)Ankle(s)].forward);
                SetShape(i==0?"Left toe roll":"Right toe roll",100*Smooth(.055f,.78f,pitch));
                SetShape(i==0?"Left arm down":"Right arm down",Mathf.Clamp01(drop/81f)*(1-forward)*100);
            }
            RestWrists();
            if(elevation.Equals(lastLimbLift))return;
            lastLimbLift=elevation;
            clothing.SetVector(LimbLift,elevation);
        }

        // The moving wrist can pass the hip even when the elbow clears
        // the ribs. Use the free arm chain only, never a solved hand.
        void ClearFlank(int side,Transform shoulder,float weight)
        {
            var pelvis=joint[(int)J.Pelvis];
            int a=(int)Shoulder(side);
            // Limit the carrying angle of a relaxed arm. Measure the
            // lateral component relative to the humerus, not the torso:
            // abduction at the shoulder must not bend the elbow.
            var middle=joint[a+1];
            var humerus=pelvis.InverseTransformDirection(middle.position-shoulder.position).normalized;
            var forearm=pelvis.InverseTransformDirection(joint[a+2].position-middle.position).normalized;
            float lateral=side*Vector3.Cross(humerus,forearm).z;
            float carry=Mathf.Lerp(.055f,.183f,Rig.Dims.Sex);
            float relax=Smooth(-.55f,-.84f,forearm.y)*Smooth(.72f,.92f,Vector3.Dot(humerus,forearm));
            if(lateral>carry && relax>0){
                float turnIn=weight*relax*Mathf.Min(.158f,lateral-carry);
                middle.rotation=Quaternion.AngleAxis(-side*turnIn*Mathf.Rad2Deg,pelvis.forward)*middle.rotation;
            }
            var elbow=pelvis.InverseTransformPoint(joint[a+1].position);
            var wrist=pelvis.InverseTransformPoint(joint[a+2].position);
            float top=pelvis.InverseTransformPoint(shoulder.position).y;
            float turn=0;
            void Clearance(Vector3 p,float width,float radius)
            {
                float depth=.125f*Rig.HipScale+radius;
                float z=p.z/depth;
                float edge=(width+radius)*Mathf.Sqrt(Mathf.Max(0,1-z*z));
                turn=Mathf.Max(turn,(edge-side*p.x)/Mathf.Max(.18f,top-p.y));
            }
            Clearance(wrist,.18f*Rig.HipScale,.041f*Rig.ArmGirth);
            Clearance(Vector3.Lerp(elbow,wrist,.4f),.181f*Rig.HipScale,.050f*Rig.ArmGirth);
            if(turn>0)shoulder.rotation=Quaternion.AngleAxis(weight*side*Mathf.Min(.16f,turn)*Mathf.Rad2Deg,pelvis.forward)*shoulder.rotation;
        }

        // Muscle relief scale of the skin: the trained show it,
        // fat hides it.
        internal static float Tone(Dims d)=>
            (.35f+.65f*d.Muscle)*(1-.64f*Smooth(19,35,d.Mass/(d.Height*d.Height)));

        internal static float ArmShare(BoneWeight w)=>
            (BodyRig.ArmSide(w.boneIndex0)!=0?w.weight0:0)+(BodyRig.ArmSide(w.boneIndex1)!=0?w.weight1:0);

        internal sealed partial class Tailor
        {
            // The imported wrist and the generated forearm have different
            // UVs but share a physical border. Keep both UV sets and use one
            // shading normal on each matching pair, before pose deltas.
            void SmoothCuffs(Mesh mesh,Vector3[] points,Vector3[] normals)
            {
                var border=new System.Collections.Generic.Dictionary<Vector3,int>();
                foreach(var pair in remap){
                    int i=pair.Value;
                    if(Mathf.Abs(points[i].x)>.31f*rig.Dims.Height)
                        border[points[i]]=i;
                }
                if(border.Count==0)return;
                for(int i=0;i<points.Length;i++){
                    if(detail[i].z!=5 || !border.TryGetValue(points[i],out int k))continue;
                    normals[i]=normals[k]=(normals[i]+normals[k]).normalized;
                    twins.Add(new Vector2Int(i,k));
                }
                mesh.SetNormals(normals);
            }

            void ShoulderShapes(Mesh mesh)
            {
                var surface=field.Surface;
                if(surface.down==null || remap.Count==0)return;
                var points=mesh.vertices;var normals=mesh.normals;
                if(rig.Dims.Sex>0)SmoothCuffs(mesh,points,normals);
                var moved=new Vector3[points.Length];var turned=new Vector3[points.Length];
                if(rig.Dims.Sex>0 && !outfit.Has(Slot.Shoes))
                    ToeShapes(mesh,points,normals,moved,turned);
                HipShapes(mesh,normals,moved,turned);
                ElbowShapes(mesh,points,normals,moved,turned);
                AddSides(surface.down,surface.downNormal,"Left arm down","Right arm down");
                AddSides(surface.raised,surface.raisedNormal,"Left arm up","Right arm up");
                AddSides(surface.forward,surface.forwardNormal,"Left arm forward","Right arm forward");

                void AddSides(Vector3[] delta,Vector3[] target,string left,string right)
                {
                    for(int side=0;side<2;side++){
                        System.Array.Clear(moved,0,moved.Length);System.Array.Clear(turned,0,turned.Length);
                        bool any=false;
                        foreach(var kv in remap){
                            // Leave the neck seam to the head's ring normals.
                            if(kv.Value<seam || (side==0)!=(points[kv.Value].x<0))continue;
                            moved[kv.Value]=delta[kv.Key];
                            var n=target[kv.Key];
                            if(n.sqrMagnitude>0)turned[kv.Value]=n-normals[kv.Value];
                            any|=moved[kv.Value].sqrMagnitude>0;
                        }
                        // Vertices split along a crease follow their source.
                        foreach(var t in twins){
                            if(t.y>=points.Length || t.x>=points.Length)continue;
                            moved[t.x]=moved[t.y];
                            if(turned[t.y].sqrMagnitude>0)turned[t.x]=turned[t.y]+normals[t.y]-normals[t.x];
                        }
                        if(!any)continue;
                        mesh.AddBlendShapeFrame(side==0?left:right,100,moved,turned,null);
                    }
                }
            }

            // Flex around the metatarsal heads at toe-off. A broad transition
            // across the ball avoids hinging a single row of the foot mesh.
            void ToeShapes(Mesh mesh,Vector3[] points,Vector3[] normals,Vector3[] moved,Vector3[] turned)
            {
                float h=rig.Dims.Height;
                var turn=Quaternion.Euler(-28*rig.Dims.Sex,0,0);
                for(int side=0;side<2;side++){
                    System.Array.Clear(moved,0,moved.Length);
                    System.Array.Clear(turned,0,turned.Length);
                    bool any=false;
                    foreach(var kv in remap){
                        int i=kv.Value;
                        var p=points[i]/h;
                        if(p.y>.065f || p.z<.048f || (side==0)!=(p.x<0))continue;
                        var offset=new Vector3(0,p.y-.016f,p.z-.062f);
                        float flex=Smooth(.048f,.079f,p.z);
                        moved[i]=(turn*offset-offset)*(h*flex);
                        turned[i]=(turn*normals[i]-normals[i])*flex;
                        any=true;
                    }
                    foreach(var pair in twins){
                        if(pair.x>=points.Length || pair.y>=points.Length)continue;
                        moved[pair.x]=moved[pair.y];
                        if(moved[pair.y].sqrMagnitude>0)
                            turned[pair.x]=(turn*normals[pair.x]-normals[pair.x])*Smooth(.048f,.079f,points[pair.x].z/h);
                    }
                    if(any)mesh.AddBlendShapeFrame(side==0?"Left toe roll":"Right toe roll",100,moved,turned,null);
                }
            }
        }
    }
}
