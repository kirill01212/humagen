using UnityEngine;

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        internal sealed partial class Tailor
        {
            bool PartedCoat()=>(Worn(Slot.Jacket).parts&GarmentParts.Open)!=0;

            void Placket(Bodice cut)
            {
                // The doubled fabric of the placket has a straight grain,
                // even where the underlying panel curves into the chest.
                Stitch Tab(float row,float x,float d){
                    var a=cut.At(row,8);
                    var p=a.p;
                    p.x=x;
                    var left=cut.At(row,7);var right=cut.At(row,9);
                    p.z=Mathf.Max(p.z,Mathf.Lerp(p.z,Mathf.Max(left.p.z,right.p.z),.65f));
                    return new Stitch(p,a.n,a.w).Raise(d);
                }
                Patch(2,7,(u,v)=>Tab(17+7*v,(u-.5f)*.036f,.0077f+.0006f*u),
                    .0034f,Dye(0x283944),Textile.Flap,.036f,.145f);
                foreach(float row in new[]{18.1f,20.1f,22.12f})
                    Stud(Tab(row,0,.0123f),.0057f,.0016f,Mist,Textile.Acetal);
            }

            void Polo(Bodice cut)
            {
                Placket(cut);
                // A crescent stand cut on the bias. The points of the fall
                // open towards the button strip, with a roll over the back.
                Stitch Stand(float u,float v){
                    float angle=Mathf.Lerp(.33f,Tau-.33f,u);
                    float x=Mathf.Sin(angle),z=Mathf.Cos(angle);
                    var seam=cut.At(25,8-angle*(32/Tau));
                    var radial=new Vector3(x,0,z);
                    var top=new Vector3(.069f*rig.Dims.NeckWidth*x,rig.BodyY(1.495f)+.031f-.0025f*z,
                        .0705f*rig.Dims.NeckWidth*z-.0035f);
                    var p=Vector3.Lerp(seam.p,top,v)+radial*(.0048f+.0004f*Mathf.Sin(v*Mathf.PI)-.0013f*(1-v)*Smooth(.70f,.95f,z)*Smooth(.94f,1.08f,rig.Dims.Chest))+Vector3.up*(.004f*(1-v));
                    p.z-=.0021f*Smooth(.89f,1f,rig.Dims.Waist)*v*Smooth(.12f,.67f,z);
                    p.z+=.0019f*Smooth(.89f,1f,rig.Dims.Waist)*v*Smooth(-.25f,-.66f,z)*Bell(Mathf.Abs(p.x)-.056f,.023f);
                    return new Stitch(p,radial,Pair(J.Chest,J.Neck,.18f*v));
                }
                Patch(24,2,Stand,.0033f,Ink,Textile.Rib,.41f,.042f);
                Patch(28,4,(u,v)=>{
                    float t=Mathf.Min(u,1-u),tip=Mathf.Pow(1-Mathf.Clamp01(t/.16f),2);
                    float arc=Mathf.Lerp(.33f,Tau-.33f,u);
                    float a=arc+Mathf.Sign(.5f-u)*(.05f*tip);
                    var edge=cut.At(24.18f-3.95f*tip,8-a*(32/Tau));
                    var crown=Stand(u,1);
                    var normal=Vector3.Slerp(edge.n,crown.n,v);
                    float roll=Mathf.Sin(Mathf.PI*v);
                    float dart=.0067f*Bell(t,.022f)*Bell(v-.25f,.215f)*Smooth(1.04f,.94f,rig.Dims.Chest);
                    float front=Smooth(.15f,.84f,Mathf.Cos(a));
                    float back=Smooth(.06f,-.57f,Mathf.Cos(a));
                    float hem=.0122f+.0035f*front*tip;
                    float top=.0068f+.0064f*back-.0030f*back*Smooth(.89f,1f,rig.Dims.Waist);
                    float body=.0037f-.0096f*tip+dart+.0086f*Mathf.Max(0,Mathf.Cos(a));
                    var p=Vector3.Lerp(edge.p,crown.p,v)+normal*(Mathf.Lerp(hem,top,v)+roll*(body-.0044f*back)-.00365f*back*Bell(v-.533f,.354f));
                    p.z+=.0037f*front*roll*Smooth(.96f,1.09f,rig.Dims.Chest);
                    float turn=Smooth(.012f,.047f,Mathf.Abs(p.x))*front;
                    p.z-=turn*(roll+.34f*v*Smooth(.89f,1f,rig.Dims.Waist))*(.0056f+.0049f*Smooth(.86f,1f,rig.Dims.Waist));
                    p.z+=.00082f*back*Bell(v-.25f,.175f)*Bell(Mathf.Abs(p.x)-.046f,.026f);
                    p.y+=.0017f*back*roll*Smooth(.91f,1f,rig.Dims.Waist);
                    return new Stitch(p,normal,Pair(J.Chest,J.Neck,.18f*v));
                },.0032f,Dye(0x385363),Textile.Rib,.49f,.091f);
            }

            void Fastener(Bodice cut,bool opened,bool vest)
            {
                float start=vest?12:cut.start,end=vest?21:23;
                int units=(int)(end-start);
                if(opened){
                    for(int s=-1;s<=1;s+=2){
                        float col=s<0?cut.left:cut.right;
                        Patch(1,units,(u,v)=>cut.At(Mathf.Lerp(start,end,v),col+(s<0?1-u:-u)*.63f)
                            .Raise(.0048f),.00135f,Ink,Textile.Zip,.017f,.43f);
                    }
                }else{
                    Patch(2,units,(u,v)=>cut.At(Mathf.Lerp(start,end,v),8.48f-.96f*u)
                        .Raise(.0056f+(vest?0:.0019f*Smooth(.99f,.92f,rig.Dims.Chest)*Bell(v-.21f,.135f))),.00135f,Ink,Textile.Zip,.031f,vest?.245f:.43f);
                }
                float r=opened?start+.7f:end-1.95f;
                float c=opened?cut.right-.29f:8;
                Patch(2,2,(u,v)=>cut.At(r+v*.74f,c+.224f-.448f*u).Raise(.0077f),
                    .00128f,Enamel,Textile.Nickel,.016f,.017f);
                Patch(1,2,(u,v)=>cut.At(r-.5f+.78f*v,c+.09f-.18f*u+.132f*(1-v)).Raise(.00975f),
                    .00108f,Brass,Textile.Nickel,.008f,.025f);
                if(vest || outfit.Has(Slot.Vest))return;
                // Bound slits above the lower edge of the shell.
                for(int s=-1;s<=1;s+=2){
                    float col=opened?(s<0?12.2f:3.8f):8-3.3f*s;
                    Patch(2,5,(u,v)=>cut.At(9.31f+4.21f*v,col+.28f-.56f*u+.53f*s*v)
                        .Raise(Worn(Slot.Shirt)==null?.0029f:opened?.00655f:.00442f),.00071f,Binding,Textile.Flap,.016f,.132f);
                }
            }

            void Flotation(Bodice cut)
            {
                bool pockets=Part(GarmentParts.Pocket),straps=Part(GarmentParts.Straps);
                float front=Worn(Slot.Jacket)!=null?.00095f:0;
                for(int s=-1;s<=1;s+=2){
                    // Reflective strips follow the shoulder darts.
                    Patch(2,2,(u,v)=>cut.At(20+2*v,8-s*3+1-2*u)
                        .Raise(.0054f),.0015f,Reflector,Textile.Web,.043f,.047f);
                    if(straps){
                        for(int loop=0;loop<3;loop++){
                            float mid=8-s*((Worn(Slot.Jacket)!=null?2.57f:1.47f)+1.2f*loop);
                            Patch(2,2,(u,v)=>cut.At(17.87f+1.02f*v,mid+.49f-.98f*u)
                                .Raise(.0054f-(front>0?.0008f:0)+.0016f*Mathf.Sin(u*Mathf.PI)),.0016f,Binding,Textile.Web,.031f,.029f);
                        }
                    }
                    if(!pockets)continue;
                    float centre=8-2.91f*s;
                    // The bellows take the load at the side seams. Leave
                    // space under the free lip, and pinch it under the tab.
                    Stitch Pocket(float u,float row,float width,float depth){
                        var a=cut.At(row,centre+(1-2*u)*width);
                        return a.Raise(depth-front*Smooth(.8f,1.65f,width)*.44f);
                    }
                    Patch(6,4,(u,v)=>{
                        float pleat=Smooth(.09f,.19f,Mathf.Abs(u-.5f));
                        float roll=Smooth(0,.15f,Mathf.Min(u,1-u))*Smooth(0,.27f,v);
                        return Pocket(u,12.31f+2.83f*v,1.67f,
                            .0093f+.0017f*roll+.00155f*pleat*roll);
                    },.0028f,Shade(Oxide,.75f),Textile.Flap,.109f,.106f);
                    Patch(6,3,(u,v)=>{
                        float corner=Smooth(.32f,.5f,Mathf.Abs(u-.5f));
                        float lip=.0134f-.002f*Bell(u-.5f,.13f);
                        float row=Mathf.Lerp(15.48f+.17f*corner,16.65f,v);
                        return Pocket(u,row,1.79f-.102f*corner*(1-v),
                            Mathf.Lerp(lip,front>0?.0081f:.0074f,v*v));
                    },.00165f,Shade(Oxide,1.22f),Textile.Flap,.12f,.05f);
                    Patch(2,3,(u,v)=>Pocket(u,14.14f+1.09f*v,.322f,.0151f),
                        .00115f,Binding,Textile.Web,.023f,.046f);
                    Stud(cut.At(14.62f,centre).Raise(.01785f+.00155f*rig.Dims.Sex+.00125f*Smooth(0,.0009f,front)),.0043f,.00083f,Enamel,Textile.Nickel);
                }
                // ID panel on the back.
                Patch(6,1,(u,v)=>cut.At(18.7f+1.3f*v,26.52f-5.04f*u).Raise(.008f),
                    .0016f,Binding,Textile.Web,.156f,.03f);
                if(!straps)return;
                // Wrap a single woven strap around the lower pad and split
                // the buckle into its rim, a recessed tongue and side jaws.
                int[] lower=new int[32],upper=new int[32];
                for(int j=0;j<32;j++){
                    for(int i=0;i<2;i++){
                        float r=10+i;
                        var a=cut.At(r,j).Raise(.0042f+(front>0?.0026f:0)*Smooth(4,6,Mathf.Abs(16-Mathf.Abs(j-24))));
                        (i==0?lower:upper)[j]=StitchPair(a,.0013f,Ink,Textile.Web,
                            new Vector4(.032f*j,i*.041f,.1f,0));
                    }
                }
                for(int j=0;j<32;j++)Swatch(lower[j],upper[j],upper[(j+1)%32],lower[(j+1)%32]);
                BindEdges();
                Patch(4,2,(u,v)=>cut.At(10.04f+1.49f*v,9.16f-2.32f*u).Raise(.0099f-.65f*front),
                    .0014f,Binding,Textile.Acetal,.079f,.046f);
                for(int s=-1;s<=1;s+=2)
                    Patch(1,2,(u,v)=>cut.At(10.14f+1.29f*v,8+s*.869f+.164f-.328f*u)
                        .Raise(.0131f+.0029f*Smooth(.89f,.99f,rig.Dims.Waist)+front*4.3f),.0014f,Ink,Textile.Acetal,.011f,.043f);
                Patch(2,1,(u,v)=>cut.At(10.44f+.72f*v,8.54f-1.08f*u).Raise(.01295f+front*(pockets?4.3f:3.1f)),
                    .0015f,Ink,Textile.Acetal,.038f,.021f);
            }
        }
    }
}
