using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        // As an arm swings ahead or overhead the deltoid rotates into the
        // strap. Reserve space before the leading edge reaches the pad.
        static float Overhead(Vector3 axis)=>Smooth(.1f,.65f,axis.y)*Smooth(.5f,.20f,Abs(axis.z));

        static Vector2 ArmSwing(Transform[] bones,out float overhead)
        {
            float Swing(int side,out float lift){
                int k=(int)Shoulder(side);
                var axis=bones[(int)J.Chest].InverseTransformDirection(
                    (bones[k+1].position-bones[k].position).normalized);
                lift=Overhead(axis);
                return Max(Smooth(.20f,.53f,Abs(axis.z)),Smooth(-.74f,-.31f,axis.y));
            }
            var swing=new Vector2(Swing(-1,out float left),Swing(1,out float right));
            // Both shoulders lift the chest panel together. A unilateral
            // swimming stroke instead tensions the strap on the other side.
            overhead=Min(left,right);
            return swing;
        }

        void OffshorePose(float hipLeft,float hipRight,float bend)
        {
            if(!Kit.outfit.Has(Slot.Armor) && !Kit.outfit.Has(Slot.Vest))return;
            ArmSwing(joint,out var overhead);
            float pinch=Smooth(88,116,Mathf.Max(hipLeft,hipRight)+.65f*Mathf.Max(0,bend));
            float tuck=Smooth(89,101,Mathf.Min(hipLeft,hipRight))*Smooth(10,20,bend);
            for(int group=0;group<Wardrobe.Groups;group++){
                if(!Kit.meshes[group])continue;
                SetShape("Offshore.Bend",100*pinch,group);
                SetShape("Offshore.Tuck",100*tuck,group);
                for(int s=-1;s<=1;s+=2){
                    int arm=(int)Shoulder(s);
                    var direction=joint[(int)J.Chest].InverseTransformDirection(
                        (joint[arm+1].position-joint[arm].position).normalized);
                    float roll=Smooth(.45f,.83f,direction.y)*Smooth(.40f,.17f,direction.x*s);
                    // Roll webbing off a rising wetsuit shoulder as the arm
                    // passes horizontal, before it reaches the vertical pose.
                    if(group==Wardrobe.VestGroup && !Kit.outfit.Has(Slot.Armor) && Kit.outfit.Has(Slot.Suit))
                        roll=Max(roll,Smooth(.16f,.66f,direction.y));
                    // The shoulder girdle now rises with the arm. Slide the
                    // webbing inboard of the deltoid before it reaches the pad.
                    if(Kit.outfit.Has(Slot.Armor) && Kit.outfit.Has(Slot.Jacket)){
                        float rise=joint[arm].localPosition.y-(Rig.Bind[arm].y-Rig.Bind[(int)J.Chest].y);
                        roll=Max(roll,Clamp01(rise/BodySurface.ShoulderLift(Rig)));
                        SetShape(s<0?"Offshore.Reach.L":"Offshore.Reach.R",100*roll*overhead,group);
                    }
                    SetShape(s<0?"Offshore.Roll.L":"Offshore.Roll.R",100*roll,group);
                    SetShape(s<0?"Offshore.Drop.L":"Offshore.Drop.R",100*Smooth(-.13f,-.88f,direction.y)*Smooth(.26f,.105f,Abs(direction.z)),group);
                }
            }
        }

        internal sealed partial class Tailor
        {
            static float ChestFullness(BodyRig rig)
            {
                var d=rig.Dims;
                return d.Sex*Smooth(19f,27f,d.Mass/(d.Height*d.Height));
            }

            void OffshoreShapes(Mesh mesh,int group)
            {
                bool plate=outfit.Has(Slot.Armor);
                bool pfd=Worn(Slot.Vest)?.id=="orange-pfd";
                if(!(group==0?plate:pfd))return;
                // Calibrated on the skinned thigh crest in the 104-degree
                // crouch. Share the displacement field across the stack:
                // the webbing, pockets and buckles ride with the lower edge.
                float rise=plate && pfd?.065f:pfd?.048f:.032f;
                bool fatigues=Worn(Slot.Trousers)?.id=="wood-pants";
                bool overCoat=plate && outfit.Has(Slot.Jacket);
                float full=overCoat?ChestFullness(rig):0;
                if(fatigues)rise+=.012f;
                float low=rig.BodyY(1.068f);
                Array.Clear(shape,0,shape.Length);
                for(int i=firstPanel;i<detail.Count;i++){
                    if(detail[i].z!=(int)Textile.Equipment || detail[i].y!=0)continue;
                    var p=vertices[i];
                    float pressure=Smooth(low+.224f,low+.005f,p.y)*Smooth(-.05f,.098f,p.z);
                    float flare=Sign(p.x)*.006f*Smooth(.09f,.14f,Abs(p.x));
                    // The tucked jacket rides above the belt in a seated
                    // bend. The front cell tilts and the wings spread on it.
                    float tip=fatigues?.0066f:0;
                    float tilt=0,release=0;
                    if(fatigues && overCoat){
                        // The rigid stack tips forward over the abdomen. Let
                        // the bottom belt travel less than the two panels.
                        if(pfd && plate)
                            release=.0065f*Lerp(.45f,1f,full)*Smooth(low+.100f,low-.018f,p.y)*Smooth(.089f,.157f,p.z);
                        tilt=.010f*full*Smooth(-.04f,.107f,p.z)*Smooth(low+.30f,low+.089f,p.y);
                    }
                    if(fatigues)flare*=2;
                    shape[i]=shape[i+1]=new Vector3(flare,rise,rise*.055f+tip)*pressure+new Vector3(0,-release,tilt);
                    if(pfd && !plate && group==Wardrobe.VestGroup){
                        int block=RoundToInt(-detail[i].x);
                        if(block>100)block-=100;
                        if(block==7 || block==10){
                            // Roll the loose lower corners of the back
                            // cover into the hip. Leave the fitted wall in
                            // place as the foam compresses over the bend.
                            float turn=Smooth(.023f,0,cloth[i].y)*Smooth(.068f,.124f,Abs(p.x));
                            shape[i].x-=Sign(p.x)*.016f*turn;
                        }
                    }
                }
                mesh.AddBlendShapeFrame("Offshore.Bend",100,shape,null,null);
                // In a deep bilateral crouch the jacket clears the front
                // edge. Its soft spacer can expand back towards the abdomen,
                // independently of the rigid plate and attached hardware.
                if(fatigues && (group==0 || !plate)){
                    Array.Clear(shape,0,shape.Length);
                    bool Front(int i){
                        if(detail[i].z!=(int)Textile.Equipment || detail[i].y!=0)return false;
                        int panel=RoundToInt(-detail[i].x);
                        if(panel>100)panel-=100;
                        return panel>0 && panel<=(group==0?1:6);
                    }
                    float bottom=float.PositiveInfinity;
                    for(int i=firstPanel;i<detail.Count;i++)if(Front(i))bottom=Min(bottom,vertices[i].y);
                    for(int i=firstPanel;i<detail.Count;i++){
                        if(!Front(i))continue;
                        var p=vertices[i];
                        float edge=Smooth(.155f,.072f,p.y-bottom)*Smooth(.04f,.094f,p.z);
                        float side=Smooth(.064f,.110f,Abs(p.x));
                        // Let the hem spread over a bulky coat as the hips fold.
                        shape[i+1]=new Vector3(-Sign(p.x)*side*(overCoat?-.0011f:.0025f),0,-.0056f)*edge;
                    }
                    mesh.AddBlendShapeFrame("Offshore.Tuck",100,shape,null,null);
                }
                for(int s=-1;s<=1;s+=2){
                    Array.Clear(shape,0,shape.Length);
                    var reachDelta=overCoat?new Vector3[shape.Length]:null;
                    for(int i=firstPanel;i<detail.Count;i++){
                        if(detail[i].z!=(int)Textile.Equipment || detail[i].y!=0)continue;
                        var p=vertices[i];
                        float high=Smooth(rig.ShoulderY-.034f,rig.ShoulderY+.019f,p.y);
                        float outer=Smooth(.075f,.122f,s*p.x);
                        float clearance=group==Wardrobe.VestGroup && plate?.003f:0;
                        float lift=.009f*outer;
                        float bust=0;
                        if(overCoat){
                            float reach=rig.ShoulderY-p.y;
                            bust=.004f*rig.Dims.Sex*Smooth(.03f,.084f,p.z)
                                *Smooth(-.05f,.060f,reach)*Smooth(.33f,.22f,reach)
                                *Smooth(-.039f,.039f,s*p.x);
                        }
                        // Hardware on the strap shares the shoulder rise.
                        // The plate face stays attached to the chest.
                        float tag=detail[i].x;
                        if(overCoat && (tag>0 || tag<=-21 && tag>=-22)){
                            high=Smooth(rig.ShoulderY-.084f,rig.ShoulderY+.044f,p.y);
                            lift+=BodySurface.ShoulderLift(rig)*Smooth(.048f,.111f,s*p.x);
                        }
                        float edge=high*Smooth(.03f,.07f,s*p.x);
                        shape[i]=shape[i+1]=new Vector3(-.025f*s*outer,lift+clearance,0)*high*Smooth(.03f,.07f,s*p.x)+Vector3.forward*bust;
                        if(overCoat){
                            // In abduction the strap turns with the shoulder.
                            // Relax part of the lift and inward roll together.
                            reachDelta[i]=reachDelta[i+1]=new Vector3(.007f*s*outer,-.30f*(lift-.009f*outer),0)*edge;
                        }
                    }
                    mesh.AddBlendShapeFrame(s<0?"Offshore.Roll.L":"Offshore.Roll.R",100,shape,null,null);
                    if(overCoat)mesh.AddBlendShapeFrame(s<0?"Offshore.Reach.L":"Offshore.Reach.R",100,reachDelta,null,null);
                    // As a hanging arm retracts the outer shoulder blade the
                    // loaded pad settles slightly against the upper back.
                    Array.Clear(shape,0,shape.Length);
                    for(int i=firstPanel;i<detail.Count;i++){
                        if(detail[i].z!=(int)Textile.Equipment || detail[i].y!=0)continue;
                        var p=vertices[i];
                        float high=Smooth(1.26f,1.34f,rig.PatternY(p.y))*Smooth(1.48f,1.43f,rig.PatternY(p.y));
                        float side=Smooth(.046f,.073f,s*p.x);
                        shape[i]=shape[i+1]=Vector3.forward*(.00155f*high*side*Smooth(-.036f,-.070f,p.z));
                    }
                    mesh.AddBlendShapeFrame(s<0?"Offshore.Drop.L":"Offshore.Drop.R",100,shape,null,null);
                }
            }

            [Garments]
            static IEnumerable<GarmentDef> Offshore()
            {
                var chest=new Coverage(Region.Trunk,BodyField.T(Region.Trunk,1.095f));
                yield return new GarmentDef("plate-carrier",Slot.Armor,4,PapaNov.Humagen.Fit.Tight,.004f,.025f,
                    t=>new OffshoreCut(t,false).Sew(),chest);
                yield return new GarmentDef("orange-pfd",Slot.Vest,5,PapaNov.Humagen.Fit.Loose,.004f,.023f,
                    t=>new OffshoreCut(t,true).Sew(),chest);
            }

            // The inner support functions are measured on the actual cut,
            // including flaps, seams, loops and the upper edge of a lower pad.
            // All dimensions below are metres in bind space.
            sealed partial class OffshoreCut
            {
                enum Finish { Cordura, Foam, Tape, Resin, Silver, Pad, Patch, Hook, Zip, Bag, Signal, Rubber,
                    Quilt, Cord, Polymer, Fastener, ReflectiveBand, Field }
                readonly Tailor t;
                readonly BodyRig rig;
                readonly bool foam,stack,compressed;
                readonly bool bareCarrier,bareFoam,overCoat;
                readonly float pocketEase,fullness;
                readonly float bottom,top,half,curve,loft,strapX,compression;
                // A stacked yoke bears on the rounded top of the plate bag.
                // Shorten just the upper cells, leaving the belts and the
                // two hinges at the same waist stations.
                float BindingY=>stack?top-.007f:top;
                readonly List<Vector3> sample=new List<Vector3>();
                static readonly Color olive=Dye(0x716b4f),sand=Dye(0x938768),earth=Dye(0x534d39),
                    black=Dye(0x192027),grey=Dye(0x364049),clay=Dye(0xbe3918),orange=Dye(0xff5616),
                    flame=Dye(0xff7123),lime=Dye(0xe8e84c),resin=Dye(0x24282b,.34f);
                const int Rows=86,Fans=19;
                const float Step=.006f;
                readonly float[,] hull=new float[2+Fans,Rows];
                readonly Vector2[] rays=new Vector2[Fans];
                readonly List<Vector3>[] slices=new List<Vector3>[Rows];
                const int Columns=34;
                readonly float[,,] inset=new float[2,Rows,Columns];

                public OffshoreCut(Tailor tailor,bool flotation)
                {
                    t=tailor;rig=t.rig;foam=flotation;
                    overCoat=t.outfit.Has(Slot.Armor) && t.outfit.Has(Slot.Jacket);
                    fullness=overCoat?ChestFullness(rig):0;
                    bareCarrier=!foam && t.outfit.items.Length==1;
                    bareFoam=foam && t.outfit.items.Length==1;
                    pocketEase=bareCarrier?Smooth(.008f,.033f,rig.Dims.Belly):0;
                    stack=foam && t.outfit.Has(Slot.Armor);
                    compressed=!foam && t.Worn(Slot.Vest)?.id=="orange-pfd";
                    float grade=rig.Dims.Chest+.72f*(rig.ShoulderY-rig.HipY-.52f);
                    int size=grade<.9f?-1:grade>1.036f?1:0;
                    half=(foam?.139f:.1205f)+.011f*size+(stack?.009f:0);
                    top=rig.BodyY(foam?1.421f:1.408f);
                    // When the carrier is underneath, seat the bottom foam
                    // cell on the plate bag instead of hanging it past the bag.
                    float plateFloor=Max(rig.BodyY(1.09f),rig.BodyY(1.408f)-.318f-.018f*size);
                    bottom=stack?plateFloor+.005f:foam?Max(rig.BodyY(1.068f),top-.355f-.018f*size):plateFloor;
                    curve=stack?.51f:foam?1.97f:1.13f;
                    loft=foam?.023f:.025f;
                    // The two covers share a low-profile spacer in the
                    // stacked rig. Pull in the outside and everything sewn
                    // to it, keeping the fitted inner wall on the same cut.
                    compression=stack?.006f:compressed?.0045f:0;
                    strapX=Max(.090f+.006f*size,.066f*rig.Dims.NeckWidth+.025f);
                    if(t.outfit.Has(Slot.Jacket))strapX+=.008f;

                    void Add(Vector3 p,bool rigid){
                        // Exclude arms of the spread pose from the trunk hull.
                        if(p.y<bottom-.055f || (!rigid && p.y>rig.BodyY(1.54f)))return;
                        // Below the spread arms, a broad rib cage or waist may
                        // extend beyond the shoulder joint. Include the whole belt.
                        float y=rig.PatternY(p.y);
                        float limit=1.2f+.68f*Smooth(1.30f,1.19f,y)-.35f*Smooth(1.25f,1.36f,y);
                        if(!rigid && Abs(p.x)>rig.Bind[8].x*limit)return;
                        sample.Add(p);
                    }
                    var s=t.field.Surface;
                    var seen=new bool[s.nodes.Count];
                    void Node(int k){if(!seen[k])Add(s.nodes[k].p,false);seen[k]=true;}
                    foreach(var face in s.Cut(t.outfit)){Node(face.a);Node(face.b);Node(face.c);}
                    foreach(var cut in t.cuts){
                        if(cut.group!=0 || cut.def.layer>=t.item.layer || cut.rest==null)continue;
                        foreach(var p in cut.rest)Add(p,cut.def.slot==Slot.Armor);
                    }
                    for(int i=0;i<Fans;i++){
                        float a=(i/(float)(Fans-1)-.5f)*2.69f;
                        rays[i]=new Vector2(Cos(a),Sin(a));
                    }
                    for(int i=0;i<Rows;i++)slices[i]=new List<Vector3>();
                    foreach(var point in sample){
                        var p=new Vector3(Abs(point.x),point.y,point.z);
                        int k=RoundToInt((p.y-bottom)/Step);
                        // The hull is symmetric, but the actual contact point
                        // need not be: bags and pull loops may be asymmetric.
                        if(k>=0 && k<Rows)slices[k].Add(point);
                        for(int j=Max(k-2,0);j<=Min(k+2,Rows-1);j++){
                            float penalty=Max(0,Abs(p.y-bottom-Step*j)-.004f)*.36f;
                            // A mild transverse crown allows the outer ends to
                            // roll in without cutting through the bust points.
                            if(p.x<half+.01f){
                                float offset=p.x*p.x*curve-penalty;
                                hull[0,j]=Max(hull[0,j],p.z+offset);
                                hull[1,j]=Max(hull[1,j],-p.z+offset);
                            }
                            for(int i=0;i<Fans;i++)
                                hull[2+i,j]=Max(hull[2+i,j],p.x*rays[i].x+p.z*rays[i].y-penalty);
                        }
                    }
                    // Limit slope, then bridge hollows without moving any
                    // sample inwards. This filters a pocket's sharp edge.
                    for(int i=0;i<Fans+2;i++){
                        float bound=Step*(i==0?.29f+.245f*pocketEase:i==1?.40f:.68f);
                        // Allow the front to follow the hollow under the
                        // bust when no shirt is supporting the plate.
                        if(bareCarrier && i==0)bound=Lerp(bound,Step*.74f,rig.Dims.Sex);
                        for(int j=1;j<Rows;j++)hull[i,j]=Max(hull[i,j],hull[i,j-1]-bound);
                        for(int j=Rows-2;j>=0;j--)hull[i,j]=Max(hull[i,j],hull[i,j+1]-bound);
                        for(int pass=0;pass<10;pass++){
                            float prev=hull[i,0];
                            for(int j=1;j<Rows-1;j++){
                                float c=hull[i,j];
                                hull[i,j]=Max(c,.39f*c+.305f*(prev+hull[i,j+1]));
                                prev=c;
                            }
                        }
                    }
                    Cushion();
                }

                // A plate is carried by a padded cover. Its exterior spans the
                // shoulder blades and bust as one piece. Roll the sides in,
                // then fill free space under the bag with spacer knit. Both
                // surfaces are governed by the same sampled clearance field.
                void Cushion()
                {
                    var support=new float[2,Rows,Columns];
                    foreach(var p in sample){
                        int r=RoundToInt((p.y-bottom)/Step),c=RoundToInt(Abs(p.x)/Step);
                        int f=p.z>0?0:1;
                        for(int i=Max(0,r-7);i<=Min(Rows-1,r+7);i++){
                            float dy=p.y-bottom-i*Step;
                            for(int j=Max(0,c-7);j<=Min(Columns-1,c+7);j++){
                                float dx=Abs(p.x)-j*Step;
                                // A parabolic foot bridges the gaps between
                                // sparse vertices and smooths minor seams.
                                float foot=stack?95:f==1?60:55;
                                float height=Abs(p.z)-foot*dx*dx-(stack?84:40)*dy*dy;
                                support[f,i,j]=Max(support[f,i,j],height);
                            }
                        }
                    }
                    for(int f=0;f<2;f++)
                    for(int i=0;i<Rows;i++)
                    for(int j=0;j<Columns;j++){
                        float x=j*Step,y=bottom+i*Step;
                        float raw=hull[f,i]-curve*x*x+(f==0?.0038f:.0025f);
                        float reserve=stack?.0058f:foam?.0064f:.0055f;
                        if(f==0 && !stack)reserve+=.0029f*Smooth(.126f,0,y-bottom)*Smooth(.112f,.058f,x);
                        if(f==1)reserve-=.0006f+.0019f*Smooth(.036f,.001f,x)*Smooth(top-.078f,top,y);
                        if(!stack){
                            float width=Smooth(.063f,.094f,x);
                            float n=(y-bottom)/(top-bottom);
                            float hollow=Smooth(.3f,.46f,n)*Smooth(.65f,.53f,n);
                            if(f==0)reserve-=.0019f*width*hollow;
                            if(f==0 && overCoat)reserve+=.003f*rig.Dims.Sex;
                            if(f==1)reserve+=.0016f*Smooth(top-.043f,top-.13f,y);
                            else if(foam)reserve+=.0022f*Smooth(top-.06f,top,y)*Smooth(.072f,.10f,x);
                            else reserve+=.0020f*Smooth(.068f,.091f,x)*Smooth(top-.083f,top-.14f,y);
                        }
                        float cap=foam?.055f:.047f;
                        inset[f,i,j]=Clamp(raw-support[f,i,j]-reserve,0,cap);
                    }
                    // Smooth only towards the outside. A neighbour carrying a
                    // seam can lift its surroundings but can never sink.
                    for(int pass=0;pass<3;pass++)
                    for(int f=0;f<2;f++)
                    for(int i=0;i<Rows-1;i++)
                    for(int j=0;j<Columns-1;j++){
                        float a=inset[f,i,j];
                        float avg=.25f*(inset[f,Max(0,i-1),j]+inset[f,i+1,j]
                            +inset[f,i,Abs(j-1)]+inset[f,i,j+1]);
                        inset[f,i,j]=Min(a,Lerp(a,avg,.72f));
                    }
                }
                float Pad(int f,float x,float y){
                    int b=f>0?0:1;
                    float a=Clamp(Abs(x)/Step,0,Columns-1),v=Clamp((y-bottom)/Step,0,Rows-1);
                    int j=Min(Columns-2,FloorToInt(a)),i=Min(Rows-2,FloorToInt(v));
                    return Lerp(Lerp(inset[b,i,j],inset[b,i,j+1],a-j),
                        Lerp(inset[b,i+1,j],inset[b,i+1,j+1],a-j),v-i);
                }
                float Roll(float x)=>Lerp(foam?.055f:.125f,foam?.19f:.38f,Smooth(.37f,.94f,Abs(x)/half));
                float H(int i,float y){
                    float s=Clamp((y-bottom)/Step,0,Rows-1);
                    int j=Min(Rows-2,FloorToInt(s));
                    return Lerp(hull[i,j],hull[i,j+1],s-j);
                }
                BoneWeight Follow(float h){
                    // Keep attachment rows on the same spinal arc as their
                    // support. Both faces and the edge of a pad use one weight.
                    float y=rig.PatternY(h);
                    return y<1.16f?Pair(J.Pelvis,J.Spine,Smooth(1.013f,1.158f,y)):
                        Pair(J.Spine,J.Chest,Smooth(1.17f,1.343f,y));
                }
                float FaceZ(int f,float x,float y)=>H(f>0?0:1,y)-curve*x*x+(f>0?.0038f:.0025f)-Roll(x)*Pad(f,x,y);
                // Grade only the flanks below the armholes. The same curve
                // rolls in the plate end, its attachments and the waist wing.
                float Grade(float x,float y){
                    float trim=foam?(stack?.034f:Lerp(.028f,.018f,Smooth(.128f,.139f,half))):Lerp(.014f,.0075f,Smooth(.1095f,.1205f,half));
                    float waist=1-Smooth(.48f,.69f,(y-bottom)/(top-bottom));
                    return x-Sign(x)*trim*waist*Smooth(.43f,1,Abs(x)/half);
                }
                // Wrap the lining around the sides while keeping volume
                // in the outer shell. Keep buckles on the straight centre run.
                float Ease(float y){
                    float radius=stack?.14f:foam?Lerp(.37f,.13f,Smooth(.128f,.139f,half)):.08f;
                    return radius*(1-Smooth(.48f,.69f,(y-bottom)/(top-bottom)));
                }
                float Spread(float x,float y)=>x+Sign(x)*Max(0,Abs(x)-.056f)*Ease(y);
                float Tuck(float x,float y)=>Abs(x)<=.056f?x:Sign(x)*(.056f+(Abs(x)-.056f)/(1+Ease(y)));
                Stitch FaceAt(int f,float x,float y,float depth){
                    // Keep the pouches and their hardware below the bust
                    // break. Grade their PALS rows with them and ease the
                    // webbing over the rolled corners of the plate.
                    if(bareCarrier && f>0 && depth>loft){
                        float panel=(y-bottom)/(top-bottom);
                        float fit=rig.Dims.Sex*Smooth(0,.39f,panel)*Smooth(.82f,.5f,panel);
                        y-=.031f*fit;
                        depth+=.0021f*fit*Smooth(.60f,.88f,Abs(x)/half);
                    }
                    x=Grade(x,y);
                    float z=FaceZ(f,x,y)+depth-compression;
                    // Leave the webbing proud of the lower plate bevel.
                    if(f>0 && !foam && !compressed && depth>.026f)
                        z+=.001f*fullness*Smooth(.21f,.14f,y-bottom);
                    return new Stitch(new Vector3(Spread(x,y),y,z*f),Vector3.forward*f,Follow(y));
                }

                // Every grid is an independent closed solid. UV3.zw measure
                // distance to the patch boundaries in the warp and weft.
                void Grid(int nx,int ny,float w,float h,Finish material,Color dye,float gauge,
                         Func<float,float,Stitch> at,float bevel=0,int block=0,int island=-1)
                {
                    var chart=Island(island);
                    float finish=chart==null?(float)material:(float)Finish.Field+chart.finish;
                    int stride=2*(nx+1);
                    var a=at(.5f,.5f);
                    bool forward=Vector3.Dot(Vector3.Cross(at(.6f,.5f).p-a.p,at(.5f,.6f).p-a.p),a.n)>0;
                    // Put clearance probes on actual load-bearing points. Use a
                    // separate probe for each quadrant of a broad plate.
                    bool panel=block>0 && block<=12;
                    int zones=!panel?0:foam?1:4;
                    var support=new int[zones];
                    var distance=new float[zones];
                    for(int i=0;i<zones;i++){support[i]=-1;distance[i]=float.PositiveInfinity;}
                    for(int i=0;i<=ny;i++)for(int j=0;j<=nx;j++){
                        float u=(float)j/nx,v=(float)i/ny;
                        // Dense rows at the edge make a rolled flange instead
                        // of a sharp 90-degree corner after smoothing normals.
                        if(bevel>0){
                            u=.5f-.5f*Cos(PI*u);
                            v=.5f-.5f*Cos(PI*v);
                        }
                        float x=w*Min(u,1-u),y=h*Min(v,1-v);
                        float turn=bevel>0?bevel*(1-Smooth(0,1.9f*bevel,Min(x,y))):0;
                        if(island==(int)RigPart.Pad){
                            float crown=Smooth(.25f,.45f,Min(v,1-v));
                            turn+=crown*(.00145f+.0037f*(1-Smooth(0,.010f,x)));
                        }
                        var p=at(u,v);
                        // A shallower back roll keeps the lower edge from
                        // turning into the lumbar hollow on a bare torso.
                        if(bareCarrier && block==2)turn*=.16f;
                        if(overCoat && !foam && block==1)
                            turn*=1-fullness*.5f*Smooth(.055f,0,p.p.y-bottom);
                        float thickness=gauge;
                        // A side belt is pressed flat between the raised
                        // sleeve and the load. Only thin its sewn layers.
                        if(overCoat && Abs(p.n.x)>.99f && !panel && block==0){
                            thickness*=compressed?.42f:.60f;
                            turn*=.52f;
                        }
                        if(panel){
                            thickness-=compression;
                            float outside=Tuck(p.p.x,p.p.y);
                            float rise=top-p.p.y;
                            float trim=Smooth(.019f,.063f,rise)*Smooth(.15f,.072f,rise);
                            float side=Smooth(.059f,.113f,Abs(outside));
                            float inside=outside-Sign(outside)*(stack?0:.012f)*trim*side;
                            int f=p.n.z>0?1:-1;
                            thickness+=curve*(inside*inside-outside*outside)
                                +Pad(f,inside,p.p.y)-Roll(outside)*Pad(f,outside,p.p.y);
                            if(!stack && f>0){
                                // Bevel the inside of the armhole through the
                                // swing of the clavicle on a forward stride.
                                if(foam){
                                    // The rotated shoulder of the neoprene yoke
                                    // needs a shallow relief below the binding.
                                    if(t.outfit.Has(Slot.Jacket))
                                        thickness-=.0022f*Smooth(.042f,.009f,rise)*Smooth(.072f,.098f,Abs(outside));
                                    if(t.outfit.Has(Slot.Suit))
                                        thickness-=.0016f*Smooth(.055f,.024f,rise)*Smooth(.064f,.091f,Abs(outside));
                                    float span=Smooth(.349f,.394f,rig.Dims.Shoulders);
                                    thickness-=.0055f*span*Smooth(.057f,.019f,rise)*Smooth(.083f,.105f,Abs(outside));
                                }
                                if(t.outfit.Has(Slot.Jacket)){
                                    float belt=Smooth(.040f,.008f,p.p.y-bottom);
                                    thickness-=(foam?.004f:.002f+.0018f*Smooth(.069f,.029f,Abs(inside)))*belt;
                                    thickness-=.0024f*Smooth(.070f,.087f,Abs(inside))*Smooth(.085f,.145f,p.p.y-bottom)
                                        *Smooth(.230f,.169f,p.p.y-bottom);
                                }
                            }
                            // Unload the rear corner beside the moving
                            // scapula while retaining the centre spacer.
                            if(f<0 && !foam && !compressed)
                                thickness-=.0030f*trim*Smooth(.072f,.101f,Abs(outside));
                            if(bareFoam){
                                float belt=Smooth(.091f,.021f,p.p.y-bottom);
                                thickness=Max(.010f,thickness-.0066f*belt);
                            }
                            if(bareCarrier){
                                // Bevel the lining around the moving scapula
                                // and chest. Leave the centre bearing strip.
                                float relief=Smooth(.024f,.082f,Abs(inside))*Smooth(.06f,.14f,p.p.y-bottom);
                                float bevelDepth=f>0?.017f+.007f*rig.Dims.Sex:.017f;
                                thickness=Max(.009f,thickness-bevelDepth*relief);
                            }
                            Vector3 delta=thickness*p.n+Vector3.right*(p.p.x-inside);
                            p=new Stitch(p.p,delta.normalized,p.w);
                            thickness=delta.magnitude;
                        }
                        if(material==Finish.Quilt){
                            // Stitched hinges squeeze only the outer side.
                            float channel=Abs(Repeat(v*h+.023f,.046f)-.023f);
                            turn+=.004f*(1-Smooth(.0008f,.008f,channel));
                        }
                        int k=t.StitchPair(p.Raise(-turn),thickness-turn,Shade(dye,1-.11f*turn/Max(.0001f,bevel)),
                            Textile.Equipment,chart?.Chart(u,v)??new Vector4(u*w,v*h,x,y),-block,finish,.56f);
                        if(panel && Min(x,y)>.009f){
                            var q=t.vertices[k+1];
                            float dz=float.PositiveInfinity;
                            int row=RoundToInt((q.y-bottom)/Step);
                            for(int l=Max(0,row-4);l<=Min(Rows-1,row+4);l++)
                            foreach(var b in slices[l]){
                                float gap=q.x-b.x;
                                if(Abs(gap)>.022f || Abs(q.y-b.y)>.022f)continue;
                                dz=Min(dz,gap*gap+(q.y-b.y)*(q.y-b.y)+(q.z-b.z)*(q.z-b.z));
                            }
                            int zone=foam?0:(u<.5f?0:1)+(v<.5f?0:2);
                            if(dz<distance[zone]){distance[zone]=dz;support[zone]=k;}
                        }
                        if(i==0 || j==0)continue;
                        if(forward)t.Swatch(k-stride-2,k-stride,k,k-2);
                        else t.Swatch(k-stride-2,k-2,k,k-stride);
                    }
                    t.BindEdges();
                    foreach(int k in support)if(k>=0)for(int i=k;i<=k+1;i++){
                        var d=t.detail[i];d.x=-block-100;t.detail[i]=d;
                    }
                }

                void Tile(int f,float cx,float cy,float w,float h,float depth,float gauge,
                          Finish material,Color dye,int nx=6,int ny=4,float bevel=.0007f)
                {
                    Grid(nx,ny,w,h,material,dye,gauge,(u,v)=>{
                        float r=Min(.005f,.2f*Min(w,h));
                        float trim=r*(1-Smooth(0,r,h*Min(v,1-v)));
                        return FaceAt(f,cx+(w-2*trim)*(u-.5f),cy+h*(v-.5f),depth);
                    },Min(bevel,.45f*gauge));
                }

                void Carrier(int f)
                {
                    float h=top-bottom;
                    bool exposed=!compressed;
                    Grid(ClothPadding.PlateAcross,ClothPadding.PlateDown,2*half,h,Finish.Cordura,olive,loft,(u,v)=>{
                        float trim=.012f*(1-Smooth(0,.017f,v*h))+.047f*Max(0,1-(1-v)*h/.085f);
                        return FaceAt(f,(2*u-1)*(half-trim),bottom+h*v,loft);
                    },f<0 && !compressed?.0034f:.005f,f>0?1:2,exposed?(f>0?0:(int)RigPart.Back):-1);

                    if(exposed){SewFace(f);return;}

                    // A continuous PALS strip has a raised loop between
                    // stitch groups and no breaks in its edge binding.
                    for(int i=0;i<5;i++){
                        float cy=bottom+.026f+i*.050f;
                        if(cy>top-(f==1?.107f:.076f))break;
                        float width=2*(half-.009f-Max(0,cy-top+.088f)*.64f);
                        Grid(44,6,width,.025f,Finish.Tape,i%2==0?sand:Dye(0x897d5e),.0023f,(u,v)=>{
                            float x=(u-.5f)*width;
                            float loop=Sin(PI*x/.038f);
                            return FaceAt(f,x,cy+(v-.5f)*.025f,loft+(f>0 && overCoat?.00355f:.0031f)+.0021f*loop*loop);
                        },.0008f);
                    }
                    if(f>0){
                        // Keep the stowed pattern under flotation. Its load
                        // envelope is part of the lower foam panel fit.
                        float admin=Min(.141f,2*(strapX-.032f));
                        float center=top-.058f;
                        Tile(f,0,center,admin,.067f,.031f,.0049f,Finish.Hook,Dye(0x3a3b2b),24,12);
                        Tile(f,0,center+.0385f,admin*.84f,.009f,.032f,.0032f,Finish.Tape,earth,14);
                        Tile(f,-.32f*admin,center+.034f,.009f,.013f,.0353f,.0024f,Finish.Fastener,Dye(0x80847a));
                        Tile(f,0,center,.071f,.036f,.0341f,.0024f,Finish.Patch,Dye(0x76735a),12);
                        for(int i=-1;i<=1;i++){
                            float w=Min(.068f,(2*half-.026f)/3),x=i*(w+.004f);
                            float d=.018f;
                            float lip=bottom+Min(.138f,h*.429f),outer=.031f+d;
                            Grid(16,18,w,.118f,Finish.Bag,i==0?sand:Dye(0x857654),d-.001f,(u,v)=>{
                                float tuck=.0018f*Sin(v*PI*4+u*3)*Sin(PI*v);
                                float px=x+(u-.5f)*(w-.009f*(1-Smooth(0,.13f,v)));
                                return FaceAt(f,px,lip+(v-1)*.118f,outer+tuck);
                            },.005f);
                            Tile(f,x,lip+.0085f,w*.77f,.0164f,outer-.004f,d*.72f,Finish.Polymer,Dye(0x282b29),12,6);
                            Tile(f,x,lip+.0212f,w*.84f,.008f,outer-.002f,d*.89f,Finish.Resin,Dye(0x323738),10);
                            Tile(f,x,lip-.006f,w+.001f,.013f,outer+.0028f,.0018f,Finish.Tape,earth,12);
                            for(int j=0;j<2;j++)
                                Tile(f,x,lip-.041f-.040f*j,w-.004f,.024f,outer+.0045f,.0019f,Finish.Tape,olive,12);
                            // Trap the shock cord under the closed flap.
                            Grid(14,18,w*.93f,.066f,Finish.Cordura,earth,.002f,(u,v)=>{
                                float edge=.066f*v-.009f;
                                float z=Lerp(outer+.006f,.0334f,Smooth(.019f,.057f,edge));
                                return FaceAt(f,x+(u-.5f)*w*.93f,lip+edge,z);
                            },.0008f);
                        }
                    }else{
                        Tile(f,0,top-.044f,.100f,.055f,.033f,.0028f,Finish.Hook,earth,10);
                        float reach=Min(.0595f,strapX-.033f);
                        Tile(f,0,top-.044f,2*reach,.023f,compressed?.0373f:.044f,compressed?.003f:.006f,Finish.Tape,sand,10);
                        for(int s=-1;s<2;s+=2)
                            Tile(f,(reach-.0095f)*s,top-.051f,.019f,.042f,compressed?.0406f:.0476f,.0024f,Finish.Tape,olive);
                    }
                }

                // The buoyancy panels articulate at the two waist tapes.
                void FloatPanels(int f)
                {
                    float h=top-bottom;
                    for(int s=-1;s<=1;s+=2){
                        for(int i=0;i<3;i++){
                            float y0=bottom+h*(i==0?0:i==1?.177f:.425f);
                            float y1=i==2?BindingY:bottom+h*(i==0?.169f:.417f);
                            float w=half-.005f;
                            bool quilt=f<0 && i==2;
                            Grid(ClothPadding.CellWidth,quilt?68:i==2?28:10,w,y1-y0,quilt?Finish.Quilt:Finish.Foam,
                                i==0?clay:i==1?orange:flame,loft,(u,v)=>{
                                float y=Lerp(y0,y1,v);
                                float notch=Smooth(BindingY-.075f,BindingY,y);
                                float inside=f>0?.006f+.055f*notch:.001f+.026f*notch;
                                float trim=stack?.040f:.031f;
                                float outside=half-trim*Smooth(top-.191f,top-.119f,y)
                                    +(trim-(stack?.032f:.024f))*notch-.006f*(1-Smooth(0,.014f,Min(y-y0,y1-y)));
                                return FaceAt(f,s*Lerp(inside,outside,u),y,loft);
                            },.0045f,(f>0?1:7)+(s>0?3:0)+i);
                        }
                        float patchX=s*(half-(stack?.077f:.067f));
                        // Leave room for the whistle mouthpiece above the
                        // upper belt even on a short, stacked flotation pad.
                        float patchY=Max(top-.084f,bottom+h*.421f+.114f);
                        if(f==1){
                            Tile(f,patchX,patchY,.060f,.045f,stack?.0258f:.0273f,.0022f,Finish.Silver,Reflector,12,10);
                            Tile(f,patchX,patchY-.057f,.059f,.047f,.0268f,.0027f,Finish.Pad,clay,10,8);
                            if(s>0)Tile(f,patchX,patchY-.057f,.046f,.032f,.0297f,.0017f,Finish.Patch,black);
                            else{
                                // A 16 x 48 x 12 mm two-chamber whistle in
                                // a keeper, with a short doubled lanyard.
                                float wx=patchX-.009f,wy=patchY-.061f;
                                Tile(f,wx,wy,.016f,.048f,.0392f,.0111f,Finish.Signal,Dye(0xffcb19),8,12);
                                Tile(f,wx,wy-.029f,.012f,.009f,.038f,.009f,Finish.Signal,lime);
                                Tile(f,wx,wy-.008f,.023f,.012f,.0416f,.0016f,Finish.Tape,black);
                                Tile(f,patchX+.016f,wy+.021f,.011f,.013f,.031f,.003f,Finish.Tape,black);
                                for(int leg=0;leg<2;leg++){
                                    Grid(5,20,.0028f,.041f,Finish.Cord,leg==0?black:Dye(0x414145),.0028f,(u,v)=>{
                                        float px=Lerp(wx,patchX+.016f,v),py=wy+.020f-.0035f*leg;
                                        float sag=(leg==0?.014f:.008f)*Sin(PI*v);
                                        return FaceAt(1,px,py+sag+.0028f*(u-.5f),.035f+.0078f*(1-Smooth(.38f,.92f,v)));
                                    },.0008f);
                                }
                            }
                        }
                    }
                    if(f>0){
                        float zipHeight=h-.055f;
                        Tile(f,0,bottom+zipHeight*.5f,.014f,zipHeight,.024f,.003f,Finish.Zip,black,4,23);
                        Tile(f,0,bottom+zipHeight-.019f,.011f,.036f,.028f,.003f,Finish.Resin,resin);
                    }else{
                        // Upper back treatment: one 42 mm return strip
                        // spanning both foam wings with two rows of stitching.
                        float bandY=top-.093f;
                        float span=half-(stack?.046f:.039f);
                        Tile(f,0,bandY,span*2,.042f,.0254f,.0018f,Finish.ReflectiveBand,Reflector,36,10);
                        Grid(8,14,.024f,.055f,Finish.Tape,black,.0032f,(u,v)=>
                            FaceAt(f,.024f*(u-.5f),top-.064f+v*.055f,.027f+.006f*Sin(v*PI)),.001f);
                    }
                }

                Stitch Wing(int s,float u,float y,float depth)
                {
                    // Intersection of transverse support planes. The anchor at
                    // each end keeps the band taut even behind a full front.
                    // Lower the free span under the arm. A fuller chest
                    // leaves a shorter run for the forward end of the belt.
                    float under=overCoat?Smooth(0,.17f,Min(u,1-u)):0;
                    float band=Max(under,fullness*Smooth(.4f,.19f,u));
                    float close=band*Lerp(stack?.64f:.55f,.74f,fullness*Smooth(.45f,.28f,u));
                    y-=close*Max(0,y-bottom-(compressed?.023f:.015f));
                    float edge=Grade(half,y);
                    float za=FaceZ(1,edge,y)+loft-compression-.009f;
                    float zb=-FaceZ(-1,edge,y)-loft+compression+.009f;
                    float z=Lerp(za,zb,u),x=.40f;
                    for(int i=0;i<Fans;i++){
                        var n=rays[i];
                        float d=Max(H(2+i,y)+.0034f,n.x*Spread(edge,y)+n.y*(n.y>0?za:zb));
                        x=Min(x,(d-n.y*z)/n.x);
                    }
                    // A closed belt can seat into the padded carrier
                    // sleeve under the elbow. Keep its anchor tabs fixed.
                    if(!foam && !compressed)x-=.00185f*Smooth(.10f,.38f,Min(u,1-u));
                    if(stack)x-=.0021f*Smooth(.06f,.34f,Min(u,1-u));
                    if(overCoat){
                        // Leave room for the inner shirt at the waist, press
                        // both belts together at the ribs and tuck their ends
                        // under the front and rear panels.
                        float press=band*Smooth(.021f,.060f,y-bottom);
                        x-=(stack?0:compressed?.001f:.0042f)*press;
                        if(stack || compressed){
                            float front=Smooth(.045f,.094f,z)*Smooth(0,.06f,u);
                            float seat=Smooth(.050f,.017f,y-bottom)*Smooth(.080f,.013f,Abs(z));
                            x-=fullness*((stack?.0078f:.0050f)*front+(stack?.0008f:.0040f)*seat);
                            if(compressed){
                                x+=fullness*.0027f*Smooth(.045f,.003f,u);
                                x-=fullness*.0014f*Smooth(.0f,.12f,u)*Smooth(.8f,.69f,u)*Smooth(.040f,.015f,y-bottom);
                                x+=fullness*.0012f*Smooth(.017f,.025f,z)*Smooth(.060f,.038f,z);
                            }
                            if(stack){
                                // Taper the lower return into the side belt.
                                x-=fullness*.0034f*Smooth(.020f,.049f,z)*Smooth(.098f,.070f,z);
                                x+=fullness*.0041f*Smooth(.28f,.45f,u)*Smooth(.86f,.67f,u);
                                x-=fullness*.0016f*Smooth(.28f,.34f,u)*Smooth(.49f,.40f,u)*Smooth(.02f,.037f,y-bottom);
                                x-=fullness*.0055f*Smooth(.67f,.82f,u)*Smooth(1,.90f,u);
                            }
                        }else x-=fullness*.008f*Smooth(.33f,.15f,u)*Smooth(0,.085f,u);
                        depth*=stack?.62f:compressed?.68f:.70f;
                    }
                    if(foam && !stack && t.outfit.Has(Slot.Suit)){
                        // A deep waist loads the middle of the foam side
                        // rail against the suit. Keep the end tabs anchored.
                        float ease=Smooth(2.08f,2.56f,rig.Dims.Waist/rig.Dims.Shoulders);
                        x+=.0032f*ease*Smooth(.10f,.36f,Min(u,1-u));
                    }
                    if(bareFoam){
                        // A stroke expands the upper rib cage into the thin
                        // mesh between the buoyancy cells. Add ease along the
                        // high rail, tapering to zero at the sewn ends.
                        float rib=Smooth(.22f,.39f,(y-bottom)/(top-bottom));
                        x+=.0086f*rib*Smooth(0,.085f,u)*Smooth(.72f,.28f,u);
                    }
                    return new Stitch(new Vector3(s*(x+depth),y,z),Vector3.right*s,Follow(y));
                }

                void Cummerbund(int s)
                {
                    float h=top-bottom;
                    float low=bottom+(foam?.023f:.029f);
                    float high=bottom+h*(foam?.50f:.485f-.082f*pocketEase);
                    // Drop all three side rails together so the top keeper
                    // clears the breast during a running arm swing.
                    if(bareCarrier){
                        low-=.016f*rig.Dims.Sex;
                        high-=.019f*rig.Dims.Sex;
                    }
                    float w=FaceZ(1,half,low)+FaceZ(-1,half,low)+.05f;
                    // Carry the load on three open rails. A full mesh skirt
                    // backs the belts when flotation is fitted.
                    // A common sampling pitch keeps the raised webbing
                    // on the backing even around a sharp flank.
                    bool freeWing=foam && !stack;
                    int pitch=t.outfit.compact?32:64;
                    if(foam || compressed){
                        Grid(freeWing?pitch:28,12,w,high-low,Finish.Pad,foam?black:earth,.004f,(u,v)=>{
                            float scallop=Sin(PI*u);
                            float y=Lerp(low,high-.024f*scallop,v);
                            return Wing(s,u,y,.0042f);
                        },.0014f);
                    }
                    // Under flotation, tuck the rails and buckle into the
                    // carrier sleeve instead of pushing a second belt out.
                    if(compressed)return;
                    for(int i=0;i<(foam?2:3);i++){
                        float cy=foam?bottom+h*(i==0?.173f:.421f):Lerp(low+.016f,high-.022f,i*.5f);
                        float tape=foam?.033f:.025f;
                        Grid(freeWing?pitch:32,4,w,tape,Finish.Tape,foam?grey:sand,foam?.0025f:.0021f,(u,v)=>{
                            float y=cy+(v-.5f)*tape;
                            float corrugation=Sin(PI*u*RoundToInt(w/.038f));
                            return Wing(s,u,y,(freeWing?.0090f:.0078f)+.0013f*corrugation*corrugation);
                        },.0008f,0,RigIsland(RigPart.Rail));
                    }
                    if(!foam){
                        for(int i=1;i<=4;i++){
                            // Keep the last keeper ahead of the rearward crease.
                            float station=i==4?.834f:.20f*i;
                            Grid(4,10,.015f,high-low,Finish.Tape,earth,.0024f,
                                (u,v)=>Wing(s,station+(u-.5f)*.015f/w,Lerp(low,high,v),(i==4 || bareCarrier && i==1)?.01365f:.0125f),.001f,0,RigIsland(RigPart.Rib));
                        }
                        // The lower hinge sits ahead of the second keeper.
                        float hinge=bareCarrier?Lerp(.34f,.315f,rig.Dims.Sex):.34f;
                        Grid(5,10,.026f,high-low-.012f,Finish.Resin,resin,.0022f,
                            (u,v)=>Wing(s,hinge+.026f/w*(u-.5f),Lerp(low+.006f,high-.006f,v),overCoat?.0178f:.0158f),.001f,0,RigIsland(RigPart.Hinge));
                        if(!compressed){
                            // Stash a narrow utility pouch ahead of the arm
                            // sweep. Its gusset follows the front PALS anchor.
                            // A full torso leaves a shorter run below the
                            // elbow. Lower the pocket with its flap and snap.
                            float cy=(low+high)*.5f-.031f*pocketEase;
                            if(bareCarrier)cy+=.014f*rig.Dims.Sex*pocketEase;
                            float width=Min(.052f,.19f*w);
                            void Side(float y,float height,float span,float depth,float gauge,Color color,Finish mat,RigPart cloth){
                                Grid(height<.02f?5:9,height<.02f?5:height>.08f?24:12,span,height,mat,color,gauge,(u,v)=>{
                                    float gusset=span-Min(.006f,.10f*height)*(1-Smooth(0,.12f,Min(v,1-v)));
                                    return Wing(s,.12f+.035f*pocketEase+(u-.5f)*gusset/w,
                                        y+(1-.28f*pocketEase)*height*(v-.5f),depth+.001f*pocketEase);
                                },Min(.003f,.12f*gauge),0,RigIsland(cloth));
                            }
                            Side(cy,.105f,width,.024f,overCoat?.0060f:.0075f,olive,Finish.Bag,RigPart.Bag);
                            Side(cy+.029f,.048f,width,.0285f,.0023f,sand,Finish.Cordura,RigPart.Flap);
                            Side(cy+.012f,.047f,.017f,.0316f,.0020f,earth,Finish.Tape,RigPart.Latch);
                            Side(cy,.009f,.012f,.03485f,.00205f,resin,Finish.Resin,RigPart.Button);
                        }
                    }
                }

                // Cut the three slots out of a single flange so the viewer
                // can see the threaded tape through the fastener.
                void Catch(float cy)
                {
                    float[] x={-.046f,-.041f,-.031f,-.026f,-.018f,-.013f,.020f,.026f,.041f,.046f};
                    float[] y={-.021f,-.017f,-.013f,0,.013f,.017f,.021f};
                    int[,] ids=new int[x.Length,y.Length];
                    int At(int i,int j){
                        if(ids[i,j]!=0)return ids[i,j];
                        float u=x[i],v=y[j];
                        float px=u*(1-.077f*Smooth(.017f,.021f,Abs(v)));
                        float edge=Min(.046f-Abs(u),.021f-Abs(v));
                        int k=t.StitchPair(FaceAt(1,px,cy+v,.040f),.009f,resin,Textile.Equipment,
                            new Vector4(.046f+u,.021f+v,edge,edge),0,(float)Finish.Resin);
                        return ids[i,j]=k;
                    }
                    for(int j=0;j<y.Length-1;j++)for(int i=0;i<x.Length-1;i++){
                        if((i==1 || i==3 || i==7) && j>0 && j<5)continue;
                        t.Swatch(At(i,j),At(i+1,j),At(i+1,j+1),At(i,j+1));
                    }
                    t.BindEdges();
                    float cap=stack && overCoat?.0017f:0;
                    Tile(1,.004f,cy,.033f,.037f,.045f+cap,.0049f,Finish.Resin,grey);
                    foreach(int s in new[]{-1,1}){
                        Tile(1,-.009f,cy+s*.017f,.019f,.008f,.0476f+cap,.0018f,Finish.Rubber,black);
                        Tile(1,.057f*s,cy,.009f,.041f,.0348f,.0041f,Finish.Resin,black);
                    }
                    // The bare vest follows the waist curve more
                    // closely. Give the short rubber tab 0.5 mm clearance
                    // above the coarser buckle face before bending.
                    float tab=bareFoam ? .0467f : .0464f;
                    Tile(1,.004f,cy,.021f,.007f,tab+1.78f*cap,.0012f,Finish.Rubber,black);
                }

                void Lifelines()
                {
                    for(int row=0;row<2;row++){
                        float cy=bottom+(top-bottom)*(row==0?.173f:.421f);
                        foreach(int f in new[]{-1,1}){
                            Grid(28,6,half*2,.033f,Finish.Tape,black,.0032f,(u,v)=>{
                                float x=half*(u*2-1),y=cy+.033f*(v-.5f);
                                float turn=Smooth(half-.008f,half,Abs(x));
                                return FaceAt(f,x+Sign(x)*.0061f*turn,y,.0288f-.005f*turn);
                            },.0012f);
                        }
                        Catch(cy);
                        Tile(1,-.085f,cy,.043f,.033f,.0315f,.002f,Finish.Tape,grey);
                        Tile(1,-.098f,cy,.011f,.038f,.0342f,.002f,Finish.Tape,black);
                    }
                }

                void Yoke(int s)
                {
                    bool fieldRig=!foam && !compressed;
                    // Over the coat the strap runs 8 mm farther out. Give
                    // the clamped adjuster and centre keeper relief on the
                    // inside only. The outer profile bears the flotation pad.
                    bool relieve=compressed && t.outfit.Has(Slot.Jacket);
                    float width=stack?.044f:foam?.049f:.044f;
                    float baseY=BindingY+(stack?.0005f:foam?-.034f:-.045f);
                    float gauge=stack?.008f:foam?.011f:.009f;
                    // A sagittal strip of the support hull lifted across the
                    // shoulder. Its endpoints use the actual top of each bag.
                    const int N=88;
                    var span=new float[N+1];
                    var normal=new Vector2[N+1];
                    for(int i=0;i<=N;i++){
                        float a=PI*i/N;
                        var n=normal[i]=new Vector2(Cos(a),Sin(a));
                        float d=0;
                        foreach(var p in sample){
                            if(p.y<baseY-.01f || Abs(Abs(p.x)-strapX)>width*.5f+.003f)continue;
                            d=Max(d,n.x*p.z+n.y*(p.y-baseY));
                        }
                        int f=n.x>0?1:-1;
                        // Over armour, trap the shoulder tape in the *inner*
                        // seam of the buoyancy cell. Routing over the outside
                        // of a second foam pad tents the entire shoulder.
                        float seam=stack?.001f:loft-compression-.002f;
                        for(int j=0;j<=5;j++){
                            float y=Lerp(baseY,BindingY,.2f*j);
                            d=Max(d,Abs(n.x)*(FaceZ(f,strapX-.5f*width,y)+seam)+n.y*(y-baseY));
                        }
                        float collar=!foam && t.outfit.Has(Slot.Jacket)?.0019f*Smooth(0,-.43f,n.x):0;
                        span[i]=d+.0021f+((stack?.0003f:.0054f)+collar)*Sin(a);
                    }
                    Vector3[] path=new Vector3[N+1];
                    var lengths=new float[N+1];
                    for(int j=0;j<=N;j++){
                        float r=1f;
                        for(int i=0;i<=N;i++){
                            float den=Vector2.Dot(normal[j],normal[i]);
                            if(den>.01f)r=Min(r,span[i]/den);
                        }
                        path[j]=new Vector3(s*strapX,baseY+normal[j].y*r,normal[j].x*r);
                    }
                    // Smooth the crease where two taut runs cross a shoulder.
                    // The upper yoke already inherits this softened profile.
                    if(!stack){
                        var tmp=new Vector3[N+1];
                        for(int pass=0;pass<4;pass++){
                            for(int i=2;i<=N-2;i++)tmp[i]=.5f*path[i]+.25f*(path[i-2]+path[i+2]);
                            for(int i=2;i<=N-2;i++)path[i]=tmp[i];
                        }
                    }
                    for(int j=1;j<=N;j++){
                        lengths[j]=lengths[j-1]+Vector3.Distance(path[j-1],path[j]);
                    }
                    float length=lengths[N];
                    Stitch Along(float x,float dist,float depth){
                        int i=0;
                        while(i<N-1 && lengths[i+1]<dist)i++;
                        float v=InverseLerp(lengths[i],lengths[i+1],dist);
                        var p=Vector3.Lerp(path[i],path[i+1],v);
                        float a=PI*(i+v)/N;
                        float fade=Smooth(0,.094f,Min(dist,length-dist));
                        p.x+=x-s*(1-fade)*(stack?.001f:foam?.005f:.007f);
                        if(!stack){
                            // Turn the sewn end over the transverse curve of
                            // the cover. Refer to each yarn's actual contact
                            // position instead of a flat plate-wide tangent.
                            int f=p.z>0?1:-1;
                            float z=FaceZ(f,Abs(p.x),Min(top,p.y))+loft-compression+.0016f;
                            p.z=f*Lerp(Abs(p.z),z,Smooth(top+.029f,top+.003f,p.y));
                        }
                        // Graded shoulder pitch rolls the outer edge down
                        // instead of letting the tape bridge the acromion.
                        p.y-=(stack?.28f:.39f)*Max(0,s*x)*fade*Sin(PI*dist/length);
                        float crown=stack?Smooth(.081f,.033f,Abs(p.z-.027f)):Smooth(.067f,.015f,Abs(p.z));
                        p.y-=(stack?.0028f:.006f)*Smooth(-.017f,.001f,s*x)*crown;
                        // Clear the base of the neck as the idle pose
                        // retracts the shoulder blade below a bare strap.
                        if(foam && !stack)p.y+=.0018f*Smooth(0,-.018f,s*x)*crown;
                        var n=new Vector3(0,Sin(a),Cos(a));
                        return new Stitch(p+n*depth,n,Pair(J.Chest,J.Spine,0));
                    }
                    Grid(ClothPadding.Across,ClothPadding.Down,width,length,foam?Finish.Foam:Finish.Cordura,foam?orange:olive,gauge,
                        (u,v)=>Along((u-.5f)*width,v*length,gauge),fieldRig?.00135f:.0025f,s<0?21:22,RigIsland(RigPart.Pad));
                    // The exposed pad and its face tape are one quilted
                    // surface. Separate straps remain on flotation assemblies.
                    if(!fieldRig){
                        float stop=stack?.004f:0;
                        Grid(ClothPadding.Across,ClothPadding.Down,.033f,length,Finish.Tape,foam?black:earth,.0022f,
                            (u,v)=>Along((u-.5f)*.033f,Lerp(stop,length-stop,v),gauge+.0027f),.0008f,ClothPadding.Attachment);
                    }
                    if(foam){
                        Grid(8,16,.045f,.071f,Finish.Silver,Reflector,.0022f,
                            (u,v)=>Along((u-.5f)*.045f,.041f+.071f*v,gauge+.0062f),.0008f,ClothPadding.Attachment);
                    }else{
                        Grid(6,6,.042f,.041f,Finish.Resin,resin,.006f,
                            (u,v)=>Along((u-.5f)*.042f,.022f+.041f*v,gauge+(fieldRig?.0076f:.010f)),compressed?.0016f:.0010f,ClothPadding.Attachment,compressed?-1:1);
                        Grid(6,4,.033f,.020f,Finish.Resin,earth,relieve?.00142f:.002f,
                            (u,v)=>Along((u-.5f)*.033f,.034f+.020f*v,gauge+(fieldRig?.0112f:.0126f)),.0008f,ClothPadding.Attachment,compressed?-1:2);
                    }
                    // On the laminated pad the two keepers and their
                    // stitching share its relief, even over a sharp bend.
                    if(fieldRig)return;
                    const float centreKeeper=.48f;
                    foreach(float k in new[]{.34f,centreKeeper,.76f}){
                        float keeper=relieve && k==centreKeeper?.0013f:.0017f;
                        Grid(6,4,width,.021f,Finish.Tape,foam?black:sand,keeper,
                            (u,v)=>Along((u-.5f)*width,length*k+.021f*v,gauge+(foam && !stack?.0061f:.0051f)),.0007f,ClothPadding.Attachment);
                    }
                }

                public void Sew()
                {
                    for(int side=-1;side<=1;side+=2){
                        if(foam)FloatPanels(side);else Carrier(side);
                        Cummerbund(side);
                        Yoke(side);
                    }
                    if(foam)Lifelines();
                }
            }
        }
    }
}
