using System;
using System.Collections.Generic;
using UnityEngine;

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        // All patterns are cut in the standing pose. Corresponding rings share
        // vertices across the waist, elbows and knees, even at full extension.
        internal sealed partial class Tailor
        {
            readonly Color Skin;
            static readonly Color Navy=Dye(0x132941), Blue=Dye(0x214966), Petrol=Dye(0x13727c);
            static readonly Color Orange=Dye(0xfb5424), Poppy=Dye(0xcb361b);
            static readonly Color Canvas=Dye(0xb59a73), Hem=Dye(0x7b6549), Rubber=Dye(0x19212b,.26f);
            static readonly Color White=Dye(0xefe9d9), Reflector=Dye(0xd1e2dc,.48f), Metal=Dye(0x65727a,.79f);
            static readonly Color Glass=Dye(0x112c3a,.86f);
            readonly List<Vector3> vertices=new List<Vector3>();
            readonly List<Color32> colors=new List<Color32>();
            readonly List<BoneWeight> weights=new List<BoneWeight>();
            readonly List<int> triangles=new List<int>();
            // UV1.xy holds authored UV or strand coordinates. z identifies
            // the finish, w carries a local mask (wear, root density, etc.).
            readonly List<Vector4> anatomy=new List<Vector4>();
            readonly List<Vector4> detail=new List<Vector4>();
            void FinishRange(int start,float kind,float mask=0)
            {
                while(detail.Count<start)detail.Add(Vector4.zero);
                while(detail.Count<vertices.Count)detail.Add(new Vector4(0,0,kind,mask));
            }
            Func<Vector3,BoneWeight> bind;
            readonly BodyRig rig;
            Region region;
            readonly List<Region> regions=new List<Region>();


            static Color Dye(int rgb,float gloss=.14f)
            {
                return new Color((rgb>>16)/255f,((rgb>>8)&255)/255f,(rgb&255)/255f,gloss);
            }

            static Color Shade(Color dye,float amount)
            {
                return new Color(dye.r*amount,dye.g*amount,dye.b*amount,dye.a);
            }

            static BoneWeight Pair(J a,J b,float t)
            {
                t=Mathf.Clamp01(t);
                if(t>.5f){(a,b)=(b,a);t=1-t;}
                return new BoneWeight { boneIndex0=(int)a, weight0=1-t, boneIndex1=(int)b, weight1=t };
            }

            void Rigid(J bone) => bind=point=>Pair(bone,bone,0);

            static BoneWeight Trunk(Vector3 p)
            {
                return p.y<1.16f ? Pair(J.Pelvis,J.Spine,Smooth(1.005f,1.155f,p.y))
                                 : Pair(J.Spine,J.Chest,Smooth(1.17f,1.355f,p.y));
            }

            // Upload buffers are copied by Mesh. Keep them for subsequent
            // material batches when the same live outfit is recut.
            Vector3[] points,shape,otherShape;
            BoneWeight[] influences;
            Mesh Finish(string name)
            {
                if(points==null || points.Length!=vertices.Count){
                    points=new Vector3[vertices.Count];
                    influences=new BoneWeight[vertices.Count];
                    shape=new Vector3[vertices.Count];
                }
                weights.CopyTo(influences);
                for(int i=0;i<points.Length;i++)points[i]=regions[i]==Resolved?vertices[i]:rig.Map(regions[i],vertices[i]);
                var mesh=new Mesh{name=name};
                if(points.Length>65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(points);
                mesh.SetUVs(0,points); // stable fabric coordinates, independent of the pose
                FinishRange(vertices.Count,0);
                mesh.SetUVs(1,detail);
                if(anatomy.Count>0){
                    while(anatomy.Count<points.Length)anatomy.Add(Vector4.zero);
                    mesh.SetUVs(2,anatomy);
                }
                if(cloth.Count>0){
                    while(cloth.Count<points.Length)cloth.Add(Vector4.zero);
                    mesh.SetUVs(3,cloth);
                }
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles,0);
                mesh.bindposes=rig.Inverse;
                mesh.boneWeights=influences;
                mesh.RecalculateNormals();
                return mesh;
            }

            void Grid(int rows,int columns,bool closed,Func<int,int,Vector3> surface,Color dye,
                      Func<Vector3,Color> pattern=null,bool shortDiagonal=false)
            {
                int start=vertices.Count;
                for(int i=0;i<rows;i++)
                for(int j=0;j<columns;j++)
                {
                    var p=surface(i,j);
                    vertices.Add(p);
                    regions.Add(region);
                    colors.Add(pattern==null?dye:pattern(p));
                    weights.Add(bind(p));
                }
                int count=closed?columns:columns-1;
                for(int i=0;i<rows-1;i++)
                for(int j=0;j<count;j++)
                {
                    int a=start+i*columns+j,b=start+i*columns+(j+1)%columns;
                    // Follow the short edge on steep, curved trim. Surface()
                    // keeps the fixed strip convention for panels with stitches.
                    if(shortDiagonal && (vertices[a]-vertices[b+columns]).sqrMagnitude <
                        (vertices[b]-vertices[a+columns]).sqrMagnitude)
                    {
                        triangles.Add(a);triangles.Add(a+columns);triangles.Add(b+columns);
                        triangles.Add(a);triangles.Add(b+columns);triangles.Add(b);
                    }
                    else
                    {
                        triangles.Add(a);triangles.Add(a+columns);triangles.Add(b);
                        triangles.Add(b);triangles.Add(a+columns);triangles.Add(b+columns);
                    }
                }
            }

            // End a solid with a triangle fan. A tiny final latitude leaves
            // an open ring and pinches triangles at both poles of small details.
            void Seal(int first,int sides,bool top,Vector3? pole=null)
            {
                int middle=vertices.Count;
                var centre=Vector3.zero;
                for(int j=0;j<sides;j++)centre+=vertices[first+j];
                var p=pole??centre/sides;
                vertices.Add(p);weights.Add(bind(p));regions.Add(region);colors.Add(colors[first]);
                for(int j=0;j<sides;j++)
                {
                    int a=first+j,b=first+(j+1)%sides;
                    triangles.Add(top?b:a);triangles.Add(top?a:b);triangles.Add(middle);
                }
            }

            static float Super(float x,float exponent) => Mathf.Sign(x)*Mathf.Pow(Mathf.Abs(x),exponent);

            // Each section is height, half breadth, half depth and fore/aft offset.
            void Loft(Vector3 origin, Color dye, (float y,float x,float depth,float z)[] sections,
                      float exponent=1, int sides=20, Func<Vector3,Vector3> shape=null,
                      Func<Vector3,Color> pattern=null)
            {
                Grid(sections.Length,sides,true,(i,j)=>{
                    var r=sections[i];
                    float a=j*(2*Mathf.PI/sides);
                    var p=new Vector3(r.x*Super(Mathf.Cos(a),exponent),r.y,r.z+r.depth*Super(Mathf.Sin(a),exponent));
                    return origin+(shape==null?p:shape(p));
                },dye,pattern);
            }

            // Use after the last two caps of an isolated, indexed solid.
            // Open sheets, trim, hems and garment openings have boundary edges.
            [System.Diagnostics.Conditional("UNITY_EDITOR")]
            void CheckSolid(int first)
            {
                var edges=new Dictionary<(int,int),int>();
                void Add(int a,int b)
                {
                    edges.TryGetValue((a,b),out int n);
                    edges[(a,b)]=n+1;
                }
                for(int i=triangles.Count-3;i>=0 && triangles[i]>=first;i-=3)
                {
                    int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                    Add(a,b);Add(b,c);Add(c,a);
                }
                foreach(var pair in edges)
                    if(pair.Value!=1 || !edges.ContainsKey((pair.Key.Item2,pair.Key.Item1)))
                        throw new InvalidOperationException("Open or nonmanifold solid in "+(item?.id??"body"));
            }

            void Oval(Vector3 center,Vector3 size,Color dye,Quaternion rotation=default,int sides=12)
            {
                if(rotation.Equals(default(Quaternion)))rotation=Quaternion.identity;
                int first=vertices.Count;
                Grid(5,sides,true,(i,j)=>{
                    float b=(i-2)*Mathf.PI/6, a=j*2*Mathf.PI/sides;
                    float c=Mathf.Cos(b);
                    var p=new Vector3(size.x*c*Mathf.Cos(a),size.y*Mathf.Sin(b),size.z*c*Mathf.Sin(a));
                    return center+rotation*p;
                },dye);
                Seal(first,sides,false,center-rotation*Vector3.up*size.y);
                Seal(first+4*sides,sides,true,center+rotation*Vector3.up*size.y);
                CheckSolid(first);
            }

            void Block(Vector3 at,Vector3 size,Color dye,float yaw=0)
            {
                float x=size.x*.5f,y=size.y*.5f,z=size.z*.5f;
                var rotation=Quaternion.Euler(0,yaw,0);
                int first=vertices.Count;
                Loft(at,dye,new[]{
                    (-y,x*.89f,z*.89f,0f),(-y*.82f,x,z,0f),
                    (y*.82f,x,z,0f),(y,x*.89f,z*.89f,0f)
                },.24f,8,p=>rotation*p);
                float bevel=Mathf.Min(y*.09f,Mathf.Min(x,z)*.33f);
                Seal(first,8,false,at-Vector3.up*(y+bevel));
                Seal(first+24,8,true,at+Vector3.up*(y+bevel));
                CheckSolid(first);
            }

            void Cord(Color dye,float radius,params Vector3[] knots)
            {
                Vector3 side=Mathf.Abs((knots[1]-knots[0]).normalized.y)>.92f?Vector3.forward:Vector3.up;
                Vector3 other=Vector3.zero;
                int first=vertices.Count;
                Grid(knots.Length,6,true,(i,j)=>{
                    if(j==0)
                    {
                        Vector3 tangent=(knots[Mathf.Min(i+1,knots.Length-1)]-knots[Mathf.Max(0,i-1)]).normalized;
                        side=Vector3.ProjectOnPlane(side,tangent).normalized;
                        other=Vector3.Cross(side,tangent);
                    }
                    float a=j*2*Mathf.PI/6;
                    return knots[i]+radius*(Mathf.Cos(a)*side+Mathf.Sin(a)*other);
                },dye);
                int end=knots.Length-1;
                Seal(first,6,false,knots[0]+(knots[0]-knots[1]).normalized*radius*.52f);
                Seal(first+6*end,6,true,knots[end]+(knots[end]-knots[end-1]).normalized*radius*.52f);
                CheckSolid(first);
            }

            // Pull the jersey and the vest in together where a sweep handle
            // comes up beside the ribs. Keep the zipper and buckle centred.
            static Vector3 Tuck(Vector3 p)
            {
                float corner=Smooth(.052f,.129f,Mathf.Abs(p.x))*Smooth(.010f,.121f,p.z);
                float fit=Smooth(.894f,1.023f,p.y)*(1-Smooth(1.244f,1.34f,p.y));
                return new Vector3(-.104f*p.x,0,-.034f)*corner*fit;
            }

            void SeatedShape(Mesh mesh)
            {
                var m=this;
                // The raft's low sweep handles pass across the lap. Shape
                // the back and front of the thigh together under the grip so
                // the lining and the skin stay inside the shorts.
                var lap=shape;
                Array.Clear(lap,0,lap.Length);
                for(int i=0;i<lap.Length;i++)
                {
                    var p=m.vertices[i];
                    if(regions[i]==Resolved)p.y=rig.PatternY(p.y);
                    var bone=(J)m.weights[i].boneIndex0;
                    // Use one continuous field across the hip. The skin,
                    // lining and shell may have different dominant bones.
                    bool trunk=bone==J.Spine || bone==J.Pelvis || bone==J.Chest;
                    if(!trunk && bone!=J.HipL && bone!=J.HipR && bone!=J.KneeL && bone!=J.KneeR)continue;
                    float fold=Smooth(.532f,.618f,p.y)*(1-Smooth(.72f,.918f,p.y));
                    lap[i]=Vector3.back*(fold*(.018f+.18f*p.z));
                    // Sweep handles pass over the quadriceps on recovery.
                    // Compress only the upper face of the lap, through the
                    // skin and both fabric layers, leaving the seat fixed.
                    float lapFront=Smooth(.014f,.078f,p.z)*Smooth(.534f,.61f,p.y)*(1-Smooth(.74f,.853f,p.y));
                    lap[i]+=Vector3.back*(.012f*lapFront);
                    // The knuckles on the recovery stroke also graze the
                    // front of the thigh, just below the waistband.
                    float thighs=Smooth(.069f,.11f,Mathf.Abs(p.x))*Smooth(.052f,.11f,p.z);
                    lap[i]+=Vector3.back*(.019f*Bell(p.y-.975f,.070f)*thighs*(1-Smooth(.91f,1f,rig.Dims.Waist)));
                    if(trunk)lap[i]+=Tuck(p)*(.07f+.72f*Smooth(1.02f,1.19f,rig.LegGirth)*(1-Smooth(1.08f,1.18f,p.y)));
                }
                mesh.AddBlendShapeFrame("Seated canvas",100,lap,null,null);
            }

            // Offset the hem and alternate shallow ridges around the belt. At
            // gameplay distance these catch sunlight without a normal map.
            static Vector3 Jersey(Vector3 p)
            {
                float a=Mathf.Atan2(p.z,p.x);
                float bunch=Smooth(1.036f,1.073f,p.y)*(1-Smooth(1.06f,1.28f,p.y));
                float fold=.024f*Mathf.Sin(7*a+p.y*4)+.014f*Mathf.Sin(11*a-p.y*21);
                float diagonal=.010f*Mathf.Sin(54*p.y+5*a)*Bell(p.y-1.094f,.082f)*Smooth(1.023f,1.05f,p.y);
                p.z+=diagonal*Mathf.Sin(a);
                p.x+=.6f*diagonal*Mathf.Cos(a);
                p.y+=bunch*(.008f*Mathf.Sin(3*a+1.2f)+.005f*Mathf.Sin(5*a+p.y*23));
                p.x*=1+fold*bunch-.064f*Bell(p.y-1.195f,.126f);
                p.z*=1+fold*(.14f+bunch);
                return p;
            }

            // Attach a stitch to a panel in row/column coordinates. Evaluate the
            // very triangle under it so curved trim never cuts across a fold.
            Vector3 Surface(int first,int width,float row,float column,float lift)
            {
                int i=Mathf.FloorToInt(row),j=Mathf.FloorToInt(column);
                float u=row-i,v=column-j;
                int a=first+i*width+(j+width)%width,b=first+i*width+(j+1+width)%width;
                Vector3 across=vertices[b]-vertices[a],along=vertices[a+width]-vertices[a];
                Vector3 n=Vector3.Cross(along,across).normalized;
                if(u+v<=1)return vertices[a]+u*along+v*across+n*lift;
                return vertices[b+width]+(1-u)*(vertices[b]-vertices[b+width])
                    +(1-v)*(vertices[a+width]-vertices[b+width])+n*lift;
            }

            void Shirt()
            {
                bind=Trunk;
                int fabric=vertices.Count;
                Loft(Vector3.zero,Navy,new[]{
                    (.980f,.168f,.117f,-.006f),(.990f,.167f,.117f,-.005f),
                    (1.000f,.166f,.116f,-.004f),(1.015f,.167f,.117f,-.004f),(1.026f,.172f,.123f,-.003f),
                    (1.038f,.175f,.125f,-.006f),(1.051f,.171f,.121f,-.008f),(1.070f,.175f,.126f,-.006f),
                    (1.094f,.172f,.121f,-.005f),(1.108f,.164f,.116f,-.004f),(1.135f,.164f,.119f,-.004f),
                    (1.164f,.159f,.118f,-.004f),(1.196f,.157f,.115f,-.003f),(1.246f,.165f,.120f,-.003f),
                    (1.286f,.172f,.129f,-.004f),(1.324f,.177f,.132f,-.004f),
                    (1.369f,.183f,.135f,-.002f),(1.395f,.190f,.134f,-.002f),(1.430f,.195f,.128f,-.005f),
                    (1.460f,.195f,.117f,-.008f),(1.478f,.189f,.110f,-.009f),
                    (1.495f,.169f,.097f,-.009f),(1.518f,.101f,.083f,-.002f),(1.519f,.078f,.079f,0f)
                },.86f,40,Jersey,p=>{
                    float hem=Smooth(.994f,1.075f,p.y);
                    float side=Smooth(.105f,.162f,Mathf.Abs(p.x));
                    float shoulder=Smooth(1.392f,1.445f,p.y-.10f*Mathf.Abs(p.x));
                    var panel=Color.Lerp(Navy,Blue,shoulder);
                    panel=Color.Lerp(panel,Petrol,side*Smooth(1.29f,1.41f,p.y));
                    return Shade(panel,(.79f+.21f*hem)*(1-side*.13f));
                });
                if(!outfit.Has(Slot.Trousers))Facing(fabric,40,1.000f,Navy);
                // Shoulder yoke, reflective chevrons and the folded stand collar.
                foreach(int s in new[]{-1,1})
                {
                    Grid(2,19,false,(i,j)=>{
                        float f=j/18f;
                        return Surface(fabric,40,17.30f+.29f*i+1.05f*f,30+s*(1+4.14f*f),.0012f);
                    },Reflector);
                    Grid(15,3,false,(i,j)=>Surface(fabric,40,4+i,10-s*(7.50f-.10f*j),j==1?.002f:.0008f),Petrol);
                    Grid(17,3,false,(i,j)=>{
                        float t=i/16f;
                        return Surface(fabric,40,15.6f+5.3f*t,10-s*(.16f+4.9f*t+.065f*j),.0014f);
                    },Blue);
                }
                Loft(new Vector3(0,0,-.004f),Blue,new[]{
                    (1.49f,.104f,.098f,0f),(1.513f,.096f,.093f,0f),
                    (1.540f,.092f,.087f,0f),(1.550f,.090f,.086f,0f),
                    (1.553f,.087f,.083f,0f),(1.550f,.081f,.076f,0f),(1.528f,.074f,.071f,0f)
                },.92f,28,p=>p-Vector3.up*Mathf.Max(0,p.z)*.32f,p=>{
                    float edge=Smooth(1.533f,1.553f,p.y+Mathf.Max(0,p.z)*.32f);
                    return Color.Lerp(Blue,Petrol,edge);
                });
                Grid(9,3,false,(i,j)=>Surface(fabric,40,14+i,10+(j-1)*.19f,j==1?.004f:.001f),Rubber);
                Cord(Rubber,.0056f,new Vector3(0,1.493f,.090f),new Vector3(0,1.515f,.087f),new Vector3(0,1.525f,.081f));
                Block(new Vector3(0,1.475f,.108f),new Vector3(.016f,.014f,.011f),Metal);
                Cord(Orange,.0036f,new Vector3(-.005f,1.475f,.116f),new Vector3(-.006f,1.455f,.127f),
                    new Vector3(-.004f,1.449f,.129f),new Vector3(.004f,1.449f,.129f),
                    new Vector3(.006f,1.455f,.127f),new Vector3(.005f,1.475f,.116f));
                // Orange pull at the nape and embroidered sail mark on the back.
                Block(new Vector3(0,1.495f,-.106f),new Vector3(.026f,.028f,.010f),Orange);
                Mark(new Vector3(0,1.386f,-.142f),1);
            }

            void Mark(Vector3 centre,float scale)
            {
                Vector3 At(float x,float y)=>centre+new Vector3(x,y,0)*scale;
                Grid(2,2,false,(i,j)=>j==0?At(-.030f+i*.029f,-.013f):At(.003f+i*.001f,.027f),White);
                Grid(2,2,false,(i,j)=>j==0?At(.005f+i*.021f,-.013f):At(.007f+i*.001f,.016f),Orange);
                Cord(White,.002f*scale,At(-.029f,-.019f),At(-.006f,-.023f),At(.025f,-.018f));
            }

            void Sleeve(int s)
            {
                region=s>0?Region.ArmR:Region.ArmL;
                J upper=Shoulder(s);
                var origin=new Vector3(s*.205f,0,0);
                // The round cap is centred on the shoulder pivot. Let the inner
                // edge follow the chest but free the whole cuff for high reaches.
                bind=p=>Pair(J.Chest,upper,Smooth(.119f,.202f,Mathf.Abs(p.x)+Mathf.Max(0,1.425f-p.y)));
                Vector3 SleeveForm(Vector3 p)
                {
                    float roll=Smooth(1.29f,1.33f,p.y)*(1-Smooth(1.35f,1.416f,p.y));
                    p.x-=s*Smooth(1.363f,1.504f,p.y)*.023f;
                    p.x+=s*.017f*Smooth(.005f,-.064f,s*p.x)*(1-Smooth(1.30f,1.41f,p.y));
                    p.y+=p.z*.074f+roll*(p.x*.115f*s+.004f*Mathf.Sin(35*p.z));
                    return p;
                }
                int cuff=vertices.Count;
                Loft(origin,Petrol,new[]{
                    (1.28f,.06f,.065f,-.009f),(1.256f,.06f,.065f,-.009f),
                    (1.249f,.062f,.066f,-.009f),(1.249f,.065f,.070f,-.009f),
                    (1.253f,.069f,.073f,-.009f),(1.260f,.070f,.074f,-.009f),
                    (1.272f,.070f,.074f,-.009f),(1.279f,.069f,.073f,-.009f),
                    (1.286f,.067f,.072f,-.008f),(1.302f,.072f,.077f,-.007f),
                    (1.319f,.070f,.074f,-.008f),(1.342f,.074f,.081f,-.009f),
                    (1.384f,.077f,.087f,-.011f),(1.426f,.076f,.086f,-.010f),
                    (1.455f,.071f,.079f,-.011f),(1.482f,.057f,.062f,-.010f),
                    (1.498f,.037f,.043f,-.010f),(1.504f,.001f,.001f,-.010f)
                },.96f,20,SleeveForm,p=>{
                    float y=p.y-.074f*p.z;
                    var dye=Color.Lerp(Navy,Petrol,Smooth(1.275f,1.32f,y));
                    return Shade(dye,(.76f+.24f*Smooth(.16f,.227f,Mathf.Abs(p.x)))*(.67f+.33f*Smooth(1.247f,1.275f,y)));
                });
                Facing(cuff,20,1.25f,Navy);
                Rigid(upper);
                Loft(origin,Orange,new[]{(1.260f,.0709f,.0749f,-.009f),(1.270f,.0709f,.0749f,-.009f)},.96f,20,SleeveForm);
                if(s>0)return;
                // Sew a woven patch to the arm instead of a flat plate.
                Vector3 Patch(int j,float y,float lift)
                {
                    float a=(j-4)*.112f;
                    return origin+SleeveForm(new Vector3(-(.077f+lift)*Mathf.Cos(a),y,-.01f+.087f*Mathf.Sin(a)));
                }
                Grid(7,9,false,(i,j)=>Patch(j,1.354f+.009f*i,.001f),Navy);
                Grid(2,7,false,(i,j)=>Patch(j+1,1.383f+.009f*i,.002f),White);
                Grid(2,6,false,(i,j)=>Patch(j+1,1.369f+.007f*i,.002f),Orange);
            }
        }
    }
}
