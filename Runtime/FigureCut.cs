using System;
using System.Collections.Generic;
using UnityEngine;

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        internal sealed partial class Tailor
        {
            readonly HashSet<int> concealed=new HashSet<int>();
            readonly Dictionary<int,int> remap=new Dictionary<int,int>();
            // The first vertices are the visible HM08 boundary, in body space.
            int seam;
            void Character()
            {
                var d=rig.Dims;
                float tone=Tone(d);
                var surface=field.Surface;
                var table=surface.nodes;
                var skin=surface.Cut(outfit);
                bool bareChest=BareChest;
                // Trim the skin inside the garment return. A shared vertex
                // exactly on a sewing line would carry the covered skin
                // past that line into the adjacent, exposed triangle.
                var trim=new Dictionary<int,BodySurface.Node>();
                bool Hidden(BodySurface.Node v)=>outfit.Hidden(v.part,BodyField.T(v.part,v.pattern.y));
                void Edge(int i,int j)
                {
                    var a=table[i];
                    if(!Hidden(a) || trim.ContainsKey(i))return;
                    var b=table[j];
                    if(Hidden(b))return;
                    if(a.part!=b.part && b.part!=Region.Neck && b.part!=Region.LegL && b.part!=Region.LegR)return;
                    float t=Mathf.Min(.4f,.005f/Mathf.Max(.001f,Mathf.Abs(a.pattern.y-b.pattern.y)));
                    a.p=Vector3.Lerp(a.p,b.p,t);
                    a.pattern=Vector3.Lerp(a.pattern,b.pattern,t);
                    a.part=b.part;
                    trim.Add(i,a);
                }
                for(int j=0;j<skin.Count && outfit.items.Length>0;j++){
                    var f=skin[j];
                    if(f.part==Region.Head || table[f.a].source>=0)continue;
                    if(outfit.Hidden(f.part,BodyField.T(f.part,f.height)))continue;
                    bool overlap=false;
                    foreach(var g in outfit.items)
                        if(g.pattern && g.hides.Length>0 && Return(g.slot,f)){overlap=true;break;}
                    if(!overlap)continue;
                    Edge(f.a,f.b);Edge(f.b,f.c);Edge(f.c,f.a);
                    Edge(f.a,f.c);Edge(f.c,f.b);Edge(f.b,f.a);
                }
                int Point(int k)
                {
                    if(remap.TryGetValue(k,out int index))return index;
                    if(!trim.TryGetValue(k,out var v))v=table[k];
                    var p=v.pattern;
                    var color=BaseDye(v);
                    // Restore the nipples where no garment covers the chest.
                    if(bareChest && k<surface.chestRelief.Length)v.p+=surface.chestRelief[k];
                    // Negative masks select body relief. The positive range is
                    // reserved for the imported face and hand UV charts. The
                    // arm's share of the skinning, times -2, tells the shader
                    // the arm chart (above one half) from the trunk chart, and
                    // lets it fade both towards the seam between them.
                    anatomy.Add(new Vector4(p.x,p.y,p.z,-tone-2*ArmShare(v.weight)));
                    // Body UV1 holds the crease distance and falloff in XY, raised arm occlusion in W.
                    var cavity=surface.raisedCavity;
                    var seat=surface.SeatChart(v.p/d.Height);
                    detail.Add(new Vector4(seat.x,seat.y,0,cavity!=null && k<cavity.Length?cavity[k]:0));
                    index=vertices.Count;remap.Add(k,index);
                    if(outfit.Hidden(v.part,BodyField.T(v.part,p.y)))concealed.Add(index);
                    vertices.Add(v.p);regions.Add(Resolved);colors.Add(color);weights.Add(v.weight);
                    return index;
                }
                for(int j=0;j<BodySurface.ThroatSides;j++)Point(surface.throat[j]);
                seam=BodySurface.ThroatSides;
                for(int j=0;j<skin.Count;j++){
                    var f=skin[j];
                    if(outfit.Hidden(f.part,BodyField.T(f.part,f.height)))continue;
                    triangles.Add(Point(f.a));triangles.Add(Point(f.b));triangles.Add(Point(f.c));
                }
                AppendAnatomy();
            }

            static bool Return(Slot slot,BodySurface.Panel f)
            {
                return slot==Slot.Shirt && (f.part==Region.Trunk && f.height>.984f || f.part==Region.Neck && f.height<1.536f) ||
                    slot==Slot.Trousers && f.part==Region.Trunk && f.height<1.029f ||
                    (slot==Slot.Shirt || slot==Slot.Jacket) && (f.part==Region.ArmL || f.part==Region.ArmR) && f.height>.94f ||
                    slot==Slot.Trousers && (f.part==Region.LegL || f.part==Region.LegR) && f.height>.60f ||
                    slot==Slot.Shoes && (f.part==Region.LegL || f.part==Region.LegR) && f.height<.137f;
            }

            // Use the same triangle winding, weights and edge identities as
            // the underlying body. Lifts are physical metres, after scaling.
            void Conform(GarmentDef def)
            {
                var surface=field.Surface;
                var table=surface.nodes;
                bool hat=def.slot==Slot.Headwear,shoe=def.slot==Slot.Shoes;
                FinishRange(vertices.Count,0);
                remap.Clear();
                int Point(int k)
                {
                    if(remap.TryGetValue(k,out int index))return index;
                    var v=table[k];var q=v.pattern;
                    float y=q.y;
                    float x=Mathf.Abs(q.x);
                    float height=def.ease;
                    Color dye=Blue;

                    switch(def.slot)
                    {
                        case Slot.Trousers:
                            height+=.0022f+.0016f*Mathf.Sin(y*115+q.z*29+q.x*32);
                            height*=Mathf.Lerp(.28f,1,Smooth(.018f,.065f,x)*(1-Smooth(.855f,.946f,y))+Smooth(.855f,.946f,y));
                            height*=Mathf.Lerp(.15f,1,Smooth(.60f,.640f,y));
                            height*=1-.57f*Smooth(-.011f,-.049f,q.z)*(1-Smooth(.654f,.751f,y));
                            height*=1-.71f*Smooth(.63f,.77f,y)*(1-Smooth(.883f,.979f,y))*Smooth(-.015f,.071f,q.z);
                            height*=1-.24f*Smooth(1.04f,1.19f,rig.LegGirth)*Bell(y-.895f,.021f)*Smooth(.084f,.144f,x)*Smooth(-.032f,.039f,q.z);
                            // Ease the waistband into the high hip during flexion.
                            height+=.005f*Bell(y-.936f,.042f)*Smooth(.887f,.931f,y)*Smooth(1.04f,1.19f,rig.LegGirth)*Smooth(-.046f,.006f,q.z);
                            if(outfit.Has(Slot.Shirt))height+=.0135f*Smooth(.964f,1.027f,y);
                            else{
                                // Let the isolated waistband flex over the outside of the hip.
                                height*=1+.028f*Smooth(.103f,.176f,x)*Smooth(.79f,.847f,y)*(1-Smooth(.877f,.922f,y));
                                height+=.0038f*Smooth(.886f,.966f,y);
                                height*=1-.84f*Smooth(1.012f,1.03f,y);
                            }
                            dye=y>.98f?Hem:y<.646f?Shade(Canvas,.68f):Canvas;
                            break;
                        case Slot.Shoes:
                            height*=Mathf.Lerp(1,.19f,Smooth(.096f,.139f,y));
                            // The back of the padded rim folds towards the Achilles when the heel rises.
                            height*=1-.22f*Smooth(.09f,.12f,y)*Smooth(-.014f,-.04f,q.z);
                            height+=Mathf.Lerp(.0031f,.00058f,Smooth(1.02f,1.19f,rig.LegGirth))*Smooth(.084f,.119f,y)*Smooth(-.008f,-.031f,q.z);
                            dye=y<.033f?White:y<.046f?Rubber:y>.103f?Petrol:Navy;
                            break;
                        case Slot.Headwear:
                            height=.0024f+.004f*Smooth(.054f,.018f,x)+.00048f*Smooth(.058f,.074f,x)+.0036f*Smooth(.034f,.068f,q.z)*Smooth(.02f,.046f,x);
                            dye=y<1.730f?Poppy:Orange;
                            break;
                    }
                    if(!hat){
                        // The lining narrows at the ankle and crotch where
                        // the two panels fold directly against one another.
                        float gauge=Mathf.Min(shoe?.0019f:.00155f,.37f*height);
                        float z=shoe?(q.z-.049f)*.41f:q.z;
                        float u=Mathf.Atan2(x-.095f,z);
                        float width=shoe?.053f:.086f;
                        float along=shoe?y:y-.598f;
                        var uv=new Vector4(width*Mathf.Abs(u),along,width*(Mathf.PI-Mathf.Abs(u)),
                            shoe?Mathf.Abs(y-.036f):Mathf.Min(along,Mathf.Abs(1.026f-y)));
                        var top=new Stitch(v.p,v.normal,v.weight).Raise(height);
                        index=StitchPair(top,gauge,dye,shoe?Textile.Sole:Textile.Twill,uv);
                        remap.Add(k,index);
                        return index;
                    }
                    var pt=v.p+v.normal*height;
                    index=vertices.Count;remap.Add(k,index);
                    if(sections!=null)sections[index]=v.part;
                    detail.Add(new Vector4(q.x,q.y,15,q.z));
                    vertices.Add(pt);regions.Add(Resolved);weights.Add(v.weight);colors.Add(dye);
                    return index;
                }
                for(int j=hat?surface.trunkEnd:0;j<surface.panels.Count;j++)
                {
                    if(!hat && j==surface.trunkEnd)j=surface.joinStart;
                    var f=surface.panels[j];
                    if(def.slot==Slot.Headwear){
                        if(f.part!=Region.Head || f.height<1.712f)continue;
                    }else if(!def.Covers(f.part,BodyField.T(f.part,f.height))){
                        if(!Return(def.slot,f))continue;
                    }
                    if(!hat)Slice(Point(f.a),Point(f.b),Point(f.c));
                    else{triangles.Add(Point(f.a));triangles.Add(Point(f.b));triangles.Add(Point(f.c));}
                }
                if(hat)return;
                BindEdges();
                if(!shoe)Waistband();
                for(int s=-1;s<=1;s+=2)FinishLower(s,shoe);
            }

            void Waistband()
            {
                var surface=field.Surface;
                var waist=new Bodice{start=3,end=6};
                for(int i=3;i<=6;i++)
                for(int j=0;j<32;j++){
                    int a=surface.TorsoIndex(i,j),v=remap[a];
                    waist.grid[i,j]=new Stitch(vertices[v],surface.nodes[a].normal,weights[v]);
                }
                foreach(int col in new[]{4,12,20,28}){
                    Patch(1,3,(u,v)=>waist.At(3+3*v,col+.33f-.66f*u)
                        .Raise(.0042f+.0024f*Mathf.Sin(v*Mathf.PI)),
                        .0017f,Shade(Canvas,.82f),Textile.Web,.019f,.039f);
                }
                Patch(4,3,(u,v)=>waist.At(3+3*v,8.92f-1.84f*u).Raise(.006f),
                    .0023f,Enamel,Textile.Acetal,.047f,.036f);
                Patch(2,1,(u,v)=>waist.At(4+v,8.41f-.82f*u).Raise(.0092f),
                    .0016f,Brass,Textile.Nickel,.024f,.012f);
            }

            void FinishLower(int s,bool shoe)
            {
                var surface=field.Surface;
                Stitch At(float row,float col)
                {
                    int k=Mathf.Min((int)row,shoe?7:4),j=Mathf.FloorToInt(col);
                    Stitch Point(int i,int c){
                        int a=surface.Lower(s,shoe,i,c),v=remap[a];
                        return new Stitch(vertices[v],surface.nodes[a].normal,weights[v]);
                    }
                    return Stitch.Between(Stitch.Between(Point(k,j),Point(k,j+1),col-j),
                        Stitch.Between(Point(k+1,j),Point(k+1,j+1),col-j),row-k);
                }
                if(shoe){
                    float toe=s<0?18:6;
                    // The free tongue lies below three runs of flat lacing.
                    Patch(4,4,(u,v)=>At(4+4*v,toe+(1-2*u)*1.72f).Raise(.0055f),
                        .0022f,Binding,Textile.Flap,.05f,.110f);
                    for(int rung=0;rung<3;rung++){
                        float line=4.52f+rung;
                        Patch(4,1,(u,v)=>At(line+.31f*v+.21f*u,toe+2.1f-4.2f*u)
                            .Raise(.0103f),.0019f,Mist,Textile.Lace,.059f,.006f);
                    }
                    return;
                }
                // Concertina pocket with a projecting flap, attached to
                // the outer thigh above the bend of the knee.
                Patch(6,4,(u,v)=>At(4*v,(1-2*u)*2.75f)
                    .Raise(.007f+.0038f*Mathf.Sin(Mathf.PI*u)*Mathf.Sin(Mathf.PI*v)),
                    .0033f,Shade(Canvas,.76f),Textile.Flap,.11f,.096f);
                Patch(6,2,(u,v)=>At(3.89f+1.11f*v-.145f*Mathf.Sin(Mathf.PI*u)*(1-v),
                    (1-2*u)*(2.88f-.34f*Smooth(1.04f,1.18f,rig.LegGirth))).Raise(.0155f-.0065f*v*v),
                    .0018f,Canvas,Textile.Flap,.115f,.037f);
                // The fastener sits on the fold itself. Each arc follows
                // the same two bone weights as its point on the flap.
                Patch(2,2,(u,v)=>{
                    float x=(1-2*u)*(.19f+.088f*Mathf.Sin(Mathf.PI*v));
                    return At(4.19f+.41f*v,x).Raise(.01756f);
                },.00098f,Enamel,Textile.Nickel,.010f,.009f);
            }
        }
    }
}
