using UnityEngine;

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        internal sealed partial class Tailor
        {
            void HandPanels()
            {
                var source=BodyHuman.Data;
                int first=vertices.Count;
                var map=new int[source.uv.Length];
                var surface=field.Surface;
                FinishRange(vertices.Count,0);
                while(anatomy.Count<vertices.Count)anatomy.Add(Vector4.zero);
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
                    anatomy.Add(new Vector4(pt.x,pt.y,pt.z,mask));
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
                // Keep the original nail creases and the same set of UV twins.
                for(int i=first;i<vertices.Count;i++){
                    if(detail[i].z!=5 || anatomy[i].y>=.855f)continue;
                    var point=vertices[i];
                    point+=FreeHandOffset(anatomy[i],point);
                    vertices[i]=point;
                }
            }
        }
    }
}
