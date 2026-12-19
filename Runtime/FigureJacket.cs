using System;
using UnityEngine;

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        internal sealed partial class Tailor
        {
            bool Part(GarmentParts part)=>(item.parts&part)!=0;
            GarmentDef Worn(Slot slot){
                foreach(var a in outfit.items)if(a.slot==slot)return a;
                return null;
            }
            // Material pattern, sampled on a cage of registered cross sections.
            // The two armholes each have 20 notches. They are shared by a
            // short sleeve, a full sleeve or the bound edge of the armhole.
            sealed class Bodice
            {
                public readonly Stitch[,] grid=new Stitch[28,32];
                public int start,end,left,right;
                public Stitch At(float row,float column)
                {
                    int i=Mathf.Clamp(Mathf.FloorToInt(row),start,end-1);
                    int j=Mathf.FloorToInt(column),a=j&31,b=(j+1)&31;
                    return Stitch.Between(Stitch.Between(grid[i,a],grid[i,b],column-j),
                        Stitch.Between(grid[i+1,a],grid[i+1,b],column-j),row-i);
                }
            }

            static float Notch(BodySurface.Node v,bool sleeve)
            {
                float x=Mathf.Abs(v.pattern.x),y=v.pattern.y;
                float armhole=sleeve?Smooth(1.27f,1.34f,y):Smooth(1.24f,1.35f,y)*Smooth(.071f,.149f,x);
                return (1-.698f*armhole)*(1-.38f*Smooth(1.442f,1.52f,y));
            }

            // Diagonal drag folds from the side seam, with a compressed
            // return above the waistband. Never displace in World space.
            static float Drape(float x,float y,float back)
            {
                float seam=Smooth(.025f,.136f,Mathf.Abs(x));
                float v=y+.13f*x+.008f*Mathf.Sin(28*x+back);
                float tuck=Bell(y-1.113f,.084f);
                float pull=Bell(y-1.246f,.091f);
                return .0051f*tuck*(Mathf.Sin(v*101+back)+.33f*Mathf.Cos(v*155+1.2f))+
                    .0037f*pull*seam*Mathf.Sin(81*y-48*Mathf.Abs(x)+back);
            }

            // Distribute the ease between stations, leaving the armhole
            // and the waist seam registered to the sleeve and trousers.
            // Stiff front facings bridge the short folds in the knit below.
            void ShapeFront(Bodice cut,bool jacket,bool open,bool vest)
            {
                int first=open?2:0;
                var grid=cut.grid;
                int start=Math.Max(cut.start,7),end=cut.end;
                for(int s=-1;s<=1;s+=2)
                for(int k=first;k<=5;k++){
                    if(k==0 && s<0)continue;
                    int col=8+s*k;
                    float face=1-Smooth(3,6,k);
                    for(int pass=0;pass<3;pass++){
                        var prev=grid[start,col];
                        for(int i=start+1;i<end;i++){
                            if(!outfit.Has(Slot.Jacket) && i>=(vest?16:18)){prev=grid[i,col];continue;}
                            var a=grid[i,col];var b=grid[i+1,col];
                            float f=(a.p.y-prev.p.y)/Mathf.Max(.0001f,b.p.y-prev.p.y);
                            var blend=Stitch.Between(prev,b,f);
                            var p=Vector3.Lerp(a.p,blend.p,.58f*face);
                            var n=Vector3.Lerp(a.n,blend.n,.58f*face).normalized;
                            grid[i,col]=new Stitch(p,n,a.w);
                            prev=a;
                        }
                    }
                    if(open && k==2){
                        // Follow a straight grain to the collarbone, with
                        // a separate narrowing towards the back of the neck.
                        for(int i=start;i<=end;i++){
                            var a=grid[i,col];var p=a.p;
                            float size=rig.HipScale;
                            float chest=Smooth(15,22,i);
                            float gap=.064f*size+.007f*chest+.007f*(1-Smooth(8,13,i));
                            gap=Mathf.Lerp(gap,.032f*rig.Dims.NeckWidth,Smooth(21,26,i));
                            // Keep the turnback narrower than the adjacent
                            // panel when the waist is very narrow.
                            float narrow=Smooth(.662f,.577f,rig.Dims.Waist);
                            gap-=.016f*narrow*(1-Smooth(8,14,i));
                            // Preserve a full strip of fabric between
                            // the facing and the next bodice column.
                            gap=Mathf.Min(gap,Mathf.Abs(grid[i,8+3*s].p.x)-.016f);
                            float delta=gap-Mathf.Abs(grid[i,8+2*s].p.x);
                            float dx=-delta*s;
                            p.x+=dx;
                            p.z+=Mathf.Clamp(-dx*a.n.x,-.004f,.009f);
                            p.z+=.0065f*Bell(i-18,2.45f)*Smooth(.844f,.696f,rig.Dims.Waist);
                            // The turnback must clear the knit placket even
                            // as the belt folds up towards a narrow waist.
                            if(Worn(Slot.Shirt)!=null)
                                p.z+=.004f*Smooth(12,8,i)*Smooth(.93f,.83f,rig.Dims.Waist);
                            grid[i,col]=new Stitch(p,a.n,a.w);
                        }
                    }
                    if(vest && k<=4){
                        // Curve successive cross sections towards the
                        // throat. Every column reaches the bound edge.
                        float drop=2.26f*(1-Smooth(0,4.6f,k));
                        for(int i=end;i>=19;i--)
                            grid[i,col]=cut.At(i-drop*Smooth(18,24,i),col);
                    }
                }
            }

            // Vertical smoothing takes some of the depth out of the bust
            // dart. Keep it centred lower on fuller waists and carry the
            // allowance through all worn layers. Bare foam uses a shallower
            // dart, with more room at its side and a snug return below.
            void EaseBodice(Bodice cut,bool jacket,bool open,bool vest,bool polo)
            {
                float broad=Smooth(.794f,.965f,rig.Dims.Waist);
                bool solo=vest && Worn(Slot.Shirt)==null && !outfit.Has(Slot.Jacket);
                float row=16.65f-1.73f*broad;
                float depth=solo?.0057f+.0036f*broad:jacket || polo?.0117f-.0024f*broad:.0098f;
                float narrow=Smooth(.98f,.85f,rig.ArmGirth);
                for(int i=12;i<=22;i++)for(int k=-6;k<=6;k++){
                    int span=Math.Abs(k);
                    if(open && span<2)continue;
                    int col=8+k;
                    var a=cut.grid[i,col];
                    float dz=depth*rig.Dims.Sex*Bell(i-row,1.72f)*Bell(span-2.75f,1.97f);
                    // Take the dart back in over the bound pocket slit.
                    // Its raised welt needs room under a parted front.
                    if(open)dz*=1-.65f*broad*Smooth(14.75f,12f,i);
                    float side=0;
                    if(solo){
                        side=.008f*rig.Dims.Sex*broad*Bell(i-15.8f,1.91f)*Bell(span-5f,1.48f);
                        dz-=.002f*rig.Dims.Sex*(1-broad)*Bell(i-13.6f,1.05f)*Bell(span-3f,1.5f);
                        dz+=.0018f*narrow*(1-rig.Dims.Sex)*Bell(i-12.7f,1.5f)*Bell(span-3f,1.48f);
                    }
                    // At a narrow armhole the binding can roll onto the knit
                    // when the arm comes forward.
                    else if(vest)dz+=.0024f*narrow*Bell(i-21.5f,1.16f)*Bell(span-5.65f,1.1f);
                    cut.grid[i,col]=new Stitch(a.p+new Vector3(-Math.Sign(k)*side,0,dz+side),a.n,a.w);
                }
            }

            // Independent two-sided front, back, shoulder and lining.
            // Shape the front edge by changing its stations at the waist,
            // bust and throat. The sleeve cap is sewn in before closing.
            void CutPanels(GarmentDef def)
            {
                bool vest=def.slot==Slot.Vest,jacket=def.slot==Slot.Jacket;
                bool open=Part(GarmentParts.Open),polo=Part(GarmentParts.Polo);
                var cut=new Bodice{start=vest?10:jacket?8:3,end=vest?24:jacket?26:25,
                    left=open?10:8,right=open?38:39};
                int[,] indices=new int[28,32];
                var body=field.Surface;
                float waist=body.Torso(cut.start,8).pattern.y;
                block??=new BodiceBlock(this);
                for(int i=cut.start;i<=cut.end;i++){
                    for(int j=cut.left;j<=cut.right;j++){
                        if(i>18 && i<24 && ((j+1)&15)<3)continue;
                        int centre=16-Math.Abs(j-24);
                        int col=j&31;
                        var v=body.Torso(i,col);
                        var q=v.pattern;
                        float y=q.y;
                        var a=block.Draft(i,col,def.slot);
                        if(q.z<0 && i>=17){
                            float ease=(vest?.013f:jacket?.0098f:.0062f)*Smooth(1.03f,1.17f,rig.ArmGirth)*Smooth(.094f,.142f,Mathf.Abs(q.x))*Bell(y-1.37f,.049f);
                            a=a.Raise(ease);
                        }
                        if(i==3 && q.z<-.05f){
                            var hem=a.n;
                            // Turn the folded edge towards the seat. The rear
                            // quarter crosses the curved waist in a stride.
                            float turn=.043f*Smooth(.80f,.67f,rig.Dims.Waist)+
                                .097f*Smooth(.91f,1.02f,rig.Dims.Waist);
                            hem.y-=turn*Smooth(.05f,.081f,-q.z);
                            a=new Stitch(a.p,hem.normalized,a.w);
                        }
                        if(jacket && i==cut.start){
                            // Keep the folded shell clear of the shorts facing
                            // when the waist twists independently of the belt.
                            float rise=.0047f*Smooth(.79f,.68f,rig.Dims.Waist)*Smooth(.05f,.086f,-q.z);
                            a=new Stitch(a.p+Vector3.up*rise,a.n,a.w);
                        }
                        if(polo && i<=7){
                            float tail=Smooth(.16f,.01f,Mathf.Abs(q.x));
                            var p=a.p;
                            p.y+=(.003f-.003f*tail)*(1-Smooth(3,7,i));
                            a=new Stitch(p,a.n,a.w);
                        }
                        if(i==24 && q.z<-.028f){
                            var back=a.p;
                            float full=Smooth(.86f,1f,rig.Dims.Waist)*Smooth(-.028f,-.058f,q.z);
                            back.z-=.0041f*full;
                            back.y-=.0023f*full;
                            a=new Stitch(back,a.n,a.w);
                        }
                        if(i>24 && jacket){
                            // Do not let the raised lapel turn with the jaw.
                            // Its load is borne by the shoulder seam.
                            var throat=a.p;
                            float neck=Smooth(.86f,1f,rig.Dims.Waist)*Smooth(.026f,.064f,q.z)*Smooth(.077f,0,Mathf.Abs(q.x));
                            // Lift the back lip off the short, deep nape.
                            float nape=Smooth(.86f,1f,rig.Dims.Waist)*Smooth(-.022f,-.055f,q.z);
                            throat.y+=.00155f*nape*(i-24)*(i-24);
                            throat.y+=.001f*neck*(i-24);
                            throat.z-=(.0089f+.0012f*(i-25))*nape;
                            throat.z+=.0026f*neck*(i-24);
                            throat.z+=(.0042f+.0035f*(i-25))*Smooth(.86f,1f,rig.Dims.Waist)
                                *Smooth(.017f,.040f,q.z)*Smooth(.087f,.046f,Mathf.Abs(q.x));
                            // A short neck can put the collar return below
                            // its own seam. Leave room for the turned edge
                            // and the small differential rotation at the lip.
                            if(i==cut.end && q.z>0)
                                throat.y=Mathf.Max(throat.y,cut.grid[i-1,col].p.y+.0036f);
                            a=new Stitch(throat,a.n,Pair(J.Chest,J.Neck,(i-24)*.025f));
                        }
                        // On narrow backs the two normals along the spine
                        // converge. Leave room for the return and belt.
                        if(vest && (col==23 || col==25)){
                            float side=col-24;
                            float room=.0016f+Mathf.Max(0,-side*a.n.x)*.0042f;
                            if(a.p.x*side<room)
                                a=new Stitch(new Vector3(side*room,a.p.y,a.p.z),a.n,a.w);
                        }
                        cut.grid[i,col]=a;
                    }
                }
                ShapeFront(cut,jacket,open,vest);
                EaseBodice(cut,jacket,open,vest,polo);
                // A zipped shell covers the shirt from the hem overlap to
                // the nape. With parted facings retain the visible bib,
                // including a full seam allowance behind the zipper tapes.
                bool covered=def.slot==Slot.Shirt && outfit.Has(Slot.Jacket);
                bool exposed=covered && PartedCoat();
                // Carry the turnback to the front armhole notches. The
                // far shoulder is visible past the lapel in oblique views.
                int Bib(int row)=>exposed?(row>=18?6:4):0;
                for(int i=cut.start;i<=cut.end;i++){
                    for(int j=cut.left;j<=cut.right;j++){
                        if(i>18 && i<24 && ((j+1)&15)<3)continue;
                        int centre=16-Math.Abs(j-24),col=j&31;
                        if(covered && i>9 && (Bib(i)==0 || centre>Bib(i)))continue;
                        var v=body.Torso(i,col);
                        var q=v.pattern;
                        float y=q.y;
                        var a=cut.grid[i,col];
                        Color color=vest?Oxide:jacket?Storm:JerseyBlue;
                        if(vest){
                            bool front=q.z>0;
                            if(j==8 || i==cut.start || i==cut.end)color=Binding;
                            if(Part(GarmentParts.Pocket) && front){
                                float across=Mathf.Abs(Mathf.Abs(j-24)-13.05f);
                                float shade=Smooth(2.5f,1.44f,across)*Smooth(11.5f,12.5f,i)*Smooth(17,16,i);
                                color=Shade(color,1-.55f*shade);
                            }
                            if(Part(GarmentParts.Straps) && (i==10 || i==11 || i==12))color=Shade(color,.62f);
                        }
                        if(!jacket && !vest && Worn(Slot.Jacket) is GarmentDef coat &&
                            (coat.parts&GarmentParts.Open)!=0 && q.z>0)
                            color=Shade(color,1-.41f*Smooth(1,2.3f,centre)*Smooth(7,9,i));
                        if(polo && q.z>0 && y>1.349f){
                            float tab=Smooth(.043f,.013f,Mathf.Abs(q.x));
                            color=Shade(color,1-.51f*Mathf.Max(tab,Smooth(1.39f,1.47f,y)));
                        }
                        if(jacket && (j==cut.left || j==cut.right) && open)color=Binding;
                        if(jacket && i>=25)color=Binding;
                        if(!vest && i==cut.start)color=Shade(color,.66f);
                        if(!vest && !jacket && i>=cut.end-1)color=Ink;
                        // Keep embroidered details on one chart. At the actual
                        // shoulder seam the UV direction changes by a quarter turn.
                        int toHole=Math.Min(j&15,16-(j&15));
                        float chartWeight=1-Smooth(16,18,i)*Smooth(26,24,i)*Smooth(4,2,toHole);
                        float edge=open?Math.Min(j-cut.left,cut.right-j)*.025f:.1f;
                        float hem=Mathf.Min(y-waist,body.Torso(cut.end,col).pattern.y-y);
                        var uv=new Vector4((.029f*Mathf.Min(j-8,40-j)),y-waist,edge,hem);
                        float gauge=(vest?.0056f:jacket?.0037f:.0024f)*Notch(v,false);
                        if(i==3)gauge=.0014f;
                        indices[i,col]=StitchPair(a,gauge,color,vest?Textile.Foam:jacket?Textile.Shell:
                            polo?Textile.Pique:Textile.Knit,uv,1,chartWeight);
                    }
                    if(i==cut.start)continue;
                    for(int j=cut.left;j<=cut.right-(open?1:0);j++){
                        if(covered && i>9 && Math.Min(j-8,39-j)>=Bib(i-1))continue;
                        int a=j&31,b=(j+1)&31;
                        if(i>18 && i<=24 && ((j+2)&15)<4)continue;
                        Swatch(indices[i-1,a],indices[i,a],indices[i,b],indices[i-1,b]);
                    }
                }

                // The long coat encloses both arms up to the shoulder seam.
                // Close the lining at each armscye under it.
                if(!covered)
                for(int side=-1;side<=1;side+=2){
                    int[] armhole=new int[20];
                    int Hole(int r,int c)=>indices[r,((side>0?0:16)+side*c)&31];
                    for(int j=0;j<3;j++)armhole[j]=Hole(24,j);
                    for(int j=0;j<6;j++)armhole[j+3]=Hole(23-j,2);
                    for(int j=0;j<4;j++)armhole[j+9]=Hole(18,1-j);
                    for(int j=0;j<6;j++)armhole[j+13]=Hole(19+j,-2);
                    armhole[19]=Hole(24,-1);
                    if(side<0)Array.Reverse(armhole,1,19);
                    SleevePanel(side,armhole,jacket);
                }
                BindEdges();
                if(polo && !outfit.Has(Slot.Jacket))Polo(cut);
                else if(polo && PartedCoat())Placket(cut);
                if(jacket || vest)Fastener(cut,open,vest);
                if(vest)Flotation(cut);
            }

            void SleevePanel(int s,int[] hole,bool jacket)
            {
                bool full=Part(GarmentParts.Long);
                bool binding=item.slot==Slot.Vest;
                bool polo=Part(GarmentParts.Polo);
                int start=binding?19:full?0:polo?10:12;
                var body=field.Surface;
                var baseLayer=Worn(Slot.Shirt);
                int[] prev=null;
                for(int k=start;k<=21;k++){
                    int[] ring=k==21?hole:new int[20];
                    if(k!=21)for(int j=0;j<20;j++){
                        var v=body.ArmNode(s,k,j);
                        float y=v.pattern.y;
                        float angle=Tau*j/20;
                        float along=y-body.ArmNode(s,start,j).pattern.y;
                        float press=Bell(y-1.14f,.072f);
                        float drag=.0036f*Mathf.Sin(angle*4.0f+30*y+.45f*s)+.0021f*Mathf.Cos(7*angle-18*y);
                        float fold=press*.0048f*Mathf.Cos(y*141+2*angle);
                        float allowance=Notch(v,true);
                        float stretch=0;
                        float height=.0138f+.57f*drag+fold;
                        if(polo){
                            // A close rib cuff, then a little fullness just above the welt.
                            height+=.0029f*Bell(along-.048f,.021f)-.002f*(1-Smooth(.019f,.036f,along));
                        }else if(k==12)height+=.001f;
                        if(jacket){
                            float lower=baseLayer==null?0:Smooth(1.112f,1.228f,y);
                            height=lower*height+.0134f+.35f*drag+.47f*fold;
                        }
                        if(binding)height=.019f+(Worn(Slot.Jacket)!=null?.014f:0)+(baseLayer!=null?.0138f+.65f*drag:0);
                        // Roll the armhole binding over the bulky sleeve cap.
                        // Its front and back quarter points fold sharply in a high reach.
                        if(binding && Worn(Slot.Jacket)!=null){
                            height+=.016f*Smooth(1.04f,1.19f,rig.ArmGirth)*Bell(Mathf.Min(j,20-j)-3.75f,1.45f);
                            // A smaller upper arm has a more abrupt sleeve
                            // crown. Roll the facing over the cap, tapering
                            // to zero before the underarm gusset.
                            float crown=Mathf.Cos(angle);
                            height+=.005f*Smooth(1.18f,.99f,rig.ArmGirth)*Smooth(-.6f,.34f,crown)
                                +.004f*Smooth(1.17f,1.06f,rig.ArmGirth)*Smooth(.72f,.95f,crown);
                        }
                        if(binding && Worn(Slot.Jacket)==null){
                            float outer=Smooth(-.37f,.72f,Mathf.Cos(angle));
                            height+=outer*(.014f-.005f*Smooth(1.03f,1.17f,rig.ArmGirth)+.008f*Smooth(1.04f,.86f,rig.ArmGirth));
                            height+=.013f*Smooth(.98f,.85f,rig.ArmGirth)*Bell(j-5,2);
                        }
                        float cuff=1-Smooth(.012f,full?.06f:.033f,along);
                        if(!binding)height-=cuff*(full?.004f:.001f);
                        if(!binding && full){
                            height*=1-.55f*press;
                            // Keep a continuous elbow gusset even at the
                            // bottom of an accordion fold.
                            if(!jacket){
                                height=Mathf.Max(height,.0068f*press);
                                // Take up the inside of the knitted elbow as it bends.
                                float pinch=Smooth(.99f,.86f,rig.ArmGirth)*Smooth(.13f,-.83f,Mathf.Cos(angle));
                                height*=1-0.22f*pinch*press;
                                float longArm=Smooth(1.045f,1.108f,rig.ArmScale)*Smooth(.92f,1.01f,rig.ArmGirth);
                                stretch=longArm*press*Smooth(.38f,-.68f,Mathf.Cos(angle));
                                height*=1-.40f*stretch;
                            }
                        }
                        // The stretch cuff closes down towards the wrist.
                        if(full && k<2){
                            if(jacket)height+=.003f;
                            else height=(k==0?.0062f:.0095f)-.005f*Mathf.Sin(angle)*Mathf.Sin(angle);
                        }
                        if(!binding)height+=.003f*Bell(k-17.2f,1.83f);
                        if(jacket && baseLayer==null)height+=.0022f*Bell(k-18,1.65f)+.0095f*Bell(k-17,2.5f)*Smooth(.98f,.83f,rig.ArmGirth);
                        if(jacket && baseLayer!=null)height-=.007f*Bell(k-14,3.95f);
                        float inside=Smooth(.20f,-.93f,Mathf.Cos(angle))*Smooth(9,14,k);
                        height*=1-(binding?.15f:jacket?.48f:.30f)*inside;
                        // Carry the back gusset through the high bend
                        // rather than folding its lining into the armpit.
                        height+=(binding?.026f:jacket?.023f:.015f)*Smooth(1.04f,1.165f,rig.ArmGirth)*Bell(k-19,1.61f)
                            *Smooth(.02f,-.03f,v.p.z);
                        var a=new Stitch(v.p,v.normal,v.weight).Raise(allowance*height);
                        if(binding && k==19 && Worn(Slot.Jacket)!=null){
                            // Turn the outer edge back along the sewn cap. Carry
                            // its blend with it as the upper arm rotates.
                            var root=body.ArmNode(s,k+1,j);
                            float tuck=.38f*Smooth(.14f,.97f,Mathf.Cos(angle));
                            a=Stitch.Between(a,new Stitch(root.p,root.normal,root.weight).Raise(allowance*height),tuck);
                        }
                        var dye=binding?Oxide:jacket?Storm:JerseyBlue;
                        if(k==start || (full || polo) && k==start+1)dye=jacket?Binding:Ink;
                        if(binding)dye=k==19?Ink:Binding;
                        var uv=new Vector4(Mathf.Min(j,20-j)*.0185f,along,.017f*Mathf.Abs(j-10),along);
                        ring[j]=StitchPair(a,(binding?.0056f:jacket?.0037f-.0009f*press:.0025f-.00135f*stretch)*allowance,dye,
                            binding?Textile.Foam:jacket?Textile.Shell:polo?(k<=start+1?Textile.Rib:Textile.Pique):Textile.Knit,uv,binding?1:full?3:2,binding?0:1-Smooth(17,20,k));
                    }
                    if(prev!=null)for(int j=0;j<20;j++){
                        int n=(j+1)%20;
                        Swatch(prev[j],ring[j],ring[n],prev[n]);
                    }
                    prev=ring;
                }
            }
        }
    }
}
