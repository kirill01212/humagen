using System.Collections.Generic;
using UnityEngine;

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        internal sealed partial class Tailor
        {
            IEnumerable<string> HandContactShapes(Mesh mesh)
            {
                var model=field.HandContact;
                var moved=new Vector3[mesh.vertexCount];
                var normals=new Vector3[mesh.vertexCount];
                // The body includes many skin vertices outside the hand.
                // Match the registered hand chart once and reuse its index
                // for all contact blendshape frames.
                var indices=new[]{new System.Collections.Generic.List<(int mesh,int shape)>(),
                    new System.Collections.Generic.List<(int mesh,int shape)>()};
                for(int i=0;i<detail.Count;i++){
                    if(detail[i].z!=5)continue;
                    int side=anatomy[i].x<0?0:1;
                    int index=model.hands[side].ShapeIndex(anatomy[i]);
                    if(index>=0)indices[side].Add((i,index));
                }
                yield return "Hand vertices";
                for(int side=0;side<2;side++)for(int gesture=0;gesture<3;gesture++){
                    System.Array.Clear(moved,0,moved.Length);
                    System.Array.Clear(normals,0,normals.Length);
                    bool any=false;
                    foreach(var entry in indices[side]){
                        any|=model.hands[side].WebDelta(gesture,entry.shape,out moved[entry.mesh],out normals[entry.mesh]);
                    }
                    if(any)mesh.AddBlendShapeFrame(HandWebNames[side,gesture],100,moved,normals,null);
                    yield return "Hand frames";
                }
                for(int side=0;side<2;side++)for(int finger=1;finger<5;finger++)for(int frame=0;frame<(finger==2||finger==3?3:2);frame++){
                    System.Array.Clear(moved,0,moved.Length);
                    System.Array.Clear(normals,0,normals.Length);
                    bool any=false;
                    foreach(var entry in indices[side]){
                        any|=model.hands[side].BendDelta(finger,frame,entry.shape,out moved[entry.mesh],out normals[entry.mesh]);
                    }
                    float angle=(frame==0?45:frame==1?90:100)-PresetPose(HandPosePreset.Relaxed,finger).intermediate;
                    if(any)mesh.AddBlendShapeFrame(HandBendNames[side,finger-1],angle,moved,normals,null);
                    yield return "Hand frames";
                }
            }

            void HandPanels()
            {
                var source=BodyHuman.Data;
                var map=new int[source.uv.Length];
                var surface=field.Surface;
                FinishRange(vertices.Count,0);
                while(anatomy.Count<vertices.Count)anatomy.Add(Vector4.zero);
                while(cloth.Count<vertices.Count)cloth.Add(Vector4.zero);
                int Corner(int c)
                {
                    int u=source.corners[c];
                    if(map[u]>0)return map[u]-1;
                    int index=vertices.Count;
                    var v=surface.nodes[surface.lookup[source.quads[c]]];
                    var pt=v.pattern;
                    vertices.Add(v.p);regions.Add(Resolved);colors.Add(Skin);
                    weights.Add(v.weight);
                    float mask=Smooth(.88f,.83f,pt.y);
                    anatomy.Add(new Vector4(pt.x,pt.y,pt.z,Mathf.Max(.001f,mask)));
                    cloth.Add(HandRigData.GetFingerCoords(source.quads[c]));
                    if(outfit.Hidden(v.part,BodyField.T(v.part,pt.y)))concealed.Add(index);
                    Vector2 uv=source.uv[u];
                    detail.Add(new Vector4(uv.x,uv.y,5,mask));
                    map[u]=index+1;
                    return index;
                }
                for(int i=0;i<source.quads.Length;i+=4){
                    int k=source.quads[i];
                    if(surface.lookup[k]<0 || surface.lookup[source.quads[i+1]]<0 ||
                        surface.lookup[source.quads[i+2]]<0 || surface.lookup[source.quads[i+3]]<0)continue;
                    var v=surface.nodes[surface.lookup[k]];
                    // The generated head replaces the HM08 head (FigureHeadJoin).
                    if(v.part==Region.Head)continue;
                    int a=Corner(i),b=Corner(i+1),c=Corner(i+2),d=Corner(i+3);
                    triangles.Add(a);triangles.Add(b);triangles.Add(c);
                    triangles.Add(a);triangles.Add(c);triangles.Add(d);
                }
                SmoothGroups();
            }
        }
    }
}
