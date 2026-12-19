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

        void ShapeElbow(int side)
        {
            int a=(int)Shoulder(side);
            var upper=joint[a];
            var elbow=joint[a+1];
            Vector3 u=(elbow.position-upper.position).normalized;
            Vector3 v=(joint[a+2].position-elbow.position).normalized;
            float bend=Smooth(.78f,-.65f,Vector3.Dot(u,v));
            var outer=u-v;
            // Transpose of the half-weight skin matrix in the spread frame.
            var local=upper.InverseTransformDirection(outer)+elbow.InverseTransformDirection(outer);
            var dir=new Vector2(side*local.x,local.z).normalized;
            int row=side<0?0:1;
            SetShape(ElbowNames[row,0],100*bend*Mathf.Max(-dir.x,0));
            SetShape(ElbowNames[row,1],100*bend*Mathf.Max(-dir.y,0));
            SetShape(ElbowNames[row,2],100*bend*Mathf.Max(dir.x,0));
        }

        internal sealed partial class Tailor
        {
            void ElbowShapes(Mesh mesh,Vector3[] points,Vector3[] normals,Vector3[] moved,Vector3[] turned)
            {
                for(int i=0;i<2;i++){
                    int side=i==0?-1:1;
                    var centre=rig.Spread(i==0?Region.ArmL:Region.ArmR,rig.Bind[i==0?6:9]);
                    for(int j=0;j<3;j++){
                        var axis=j==1?Vector3.back:j==0?Vector3.down:Vector3.up;
                        System.Array.Clear(moved,0,moved.Length);
                        System.Array.Clear(turned,0,turned.Length);
                        bool any=false;
                        foreach(var kv in remap){
                            int k=kv.Value;
                            if(k<seam)continue;
                            var d=points[k]-centre;
                            float t=d.x/(.083f*rig.ArmScale);
                            if(Mathf.Abs(t)>=1.7f)continue;
                            float lobe=Smooth(-.02f,.027f,Vector3.Dot(d,axis));
                            float h=.021f*rig.ArmGirth*lobe*Mathf.Exp(-t*t)*Smooth(1.7f,1.15f,Mathf.Abs(t));
                            if(h<=0)continue;
                            moved[k]=axis*h;
                            turned[k]=Vector3.right*(2*t*h/(.083f*rig.ArmScale)*Vector3.Dot(normals[k],axis));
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
        }
    }
}
