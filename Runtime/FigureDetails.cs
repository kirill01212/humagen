using UnityEngine;

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {


        // Posterior pelvic tilt shares deep hip flexion with the lower
        // spine. Keep the solved wrists, ankles and knee directions in place.
        void PelvicTilt()
        {
            var pelvis=joint[0];
            float Flex(int i)
            {
                var axis=pelvis.InverseTransformDirection(joint[i+1].position-joint[i].position);
                return Mathf.Atan2(axis.z,-axis.y)*Mathf.Rad2Deg;
            }
            float left=Flex(11),right=Flex(14);
            float angle=Mathf.Max(left,right);
            if(angle<42)return;
            float lean=Smooth(72,112,right)-Smooth(72,112,left);
            float soft=Smooth(1.05f,1.19f,Rig.LegGirth);
            var q=Quaternion.Euler(-Mathf.Lerp(8,6,soft)*Smooth(42,116,angle),6*lean,Mathf.Lerp(14,9,soft)*lean);
            pelvis.localRotation*=q;
            var inverse=Quaternion.Inverse(q);
            void Preserve(int i){
                var child=joint[i];
                child.localPosition=inverse*child.localPosition;
                child.localRotation=inverse*child.localRotation;
            }
            Preserve(1);Preserve(11);Preserve(14);
        }

        // Share axial rotation between the shoulder and the forearm.
        // A roll about the humerus preserves both ends of the upper arm.
        void DistributeTwist(int s)
        {
            int i=(int)Shoulder(s);
            var a=joint[i];var b=joint[i+1];
            var arm=Rig.Bind[i+1]-Rig.Bind[i];
            var bind=Quaternion.Euler(0,0,s*90)*arm;
            var q=Quaternion.FromToRotation(bind,a.localRotation*arm)*Quaternion.Euler(0,0,s*90);
            var keep=b.rotation;
            float fold=Quaternion.Angle(b.localRotation,Quaternion.identity);
            float straight=1-Smooth(53,99,fold);
            // Large axial rotations pinch the upper arm where the shoulder
            // shares weights with the chest. Transfer roll to the forearm
            // without moving the elbow or changing the solved wrist frame.
            float rise=Vector3.Angle(a.localRotation*arm,Vector3.down);
            float transfer=Mathf.Max(.72f*straight,.83f*Smooth(60,117,rise));
            transfer=Mathf.Max(transfer,.72f);
            a.localRotation=Quaternion.Slerp(a.localRotation,q,transfer);
            b.rotation=keep;

            // Pronation follows the radius. Roll the forearm around its
            // own axis, preserving both contact and wrist orientation.
            var hand=joint[i+2];
            var target=hand.rotation;
            var axis=(Rig.Bind[i+2]-Rig.Bind[i+1]).normalized;
            var rot=hand.localRotation;
            var twist=Vector3.Project(new Vector3(rot.x,rot.y,rot.z),axis);
            var roll=new Quaternion(twist.x,twist.y,twist.z,rot.w).normalized;
            b.localRotation*=Quaternion.Slerp(Quaternion.identity,roll,.717f);
            if(fold>92){
                var hinge=Quaternion.FromToRotation(axis,b.localRotation*axis);
                b.localRotation=Quaternion.Slerp(b.localRotation,hinge,.85f*Smooth(92,117,fold));
            }
            hand.rotation=target;
        }

        // Finish the fit after pose blending. A free hand passing a cargo
        // pocket needs clearance for the rolled hem and the curled fingertips.
        // Rotate the whole chain to keep the wrist closed and its length fixed.
        void FitOutfit(float dt)
        {

            {
                var belt=joint[(int)J.Pelvis];
                for(int s=-1;s<=1;s+=2)
                {
                    var shoulder=joint[(int)Shoulder(s)];
                    var tips=joint[(int)(s<0?J.MiddleDistalL:J.MiddleDistalR)];
                    var wrist=joint[(int)Wrist(s)];
                    var thigh=joint[(int)Hip(s)];
                    float shoulderY=belt.InverseTransformPoint(shoulder.position).y;
                    float Clearance(Vector3 point)
                    {
                        var p=belt.InverseTransformPoint(point);
                        float waist=(1-Smooth(.080f,.264f,Mathf.Abs(p.z)))*(1-Smooth(.12f,.23f,Mathf.Abs(p.y)));
                        float beltGap=waist*Mathf.Max(0,.228f*Rig.HipScale-s*p.x);
                        // The pocket travels with the thigh when the knee rises.
                        var q=thigh.InverseTransformPoint(point);
                        float pocket=(1-Smooth(.058f,.156f,Mathf.Abs(q.z)))*Smooth(.025f,-.054f,q.y);
                        float pocketGap=pocket*Mathf.Max(0,.125f*Rig.LegGirth-s*q.x);
                        return Mathf.Max(beltGap,pocketGap)/Mathf.Max(.32f,shoulderY-p.y);
                    }
                    float radians=Mathf.Max(Clearance(wrist.position),Clearance(tips.TransformPoint(0,-.032f,0)));
                    radians=Mathf.Max(radians,Clearance(wrist.TransformPoint(-s*.045f,-.055f,.046f)));
                    // Keep a common resting stance. The elbow follows
                    // the shoulder breadth and the depth of the rib cage.
                    if(UseAssetHead){
                        float bulk=Smooth(.968f,1.025f,Rig.ArmGirth);
                        radians+=Mathf.Lerp(.044f,.109f,bulk)*(1-.57f*Smooth(1.04f,1.18f,Rig.ArmGirth));
                    }
                    if(radians>0)
                        shoulder.rotation=Quaternion.AngleAxis(s*Mathf.Min(.30f,radians)*Mathf.Rad2Deg,belt.forward)*shoulder.rotation;
                }
            }
            if(UseAssetHead){PelvicTilt();DistributeTwist(-1);DistributeTwist(1);ShapeHands();ShapeShoulders();PoseCloth(dt);}
        }

        // The grasp is authoritative. Compress the padding underneath the
        // forearm as it passes the waist or the shoulder during a stroke.
        void FitVest()
        {
            if(!Kit.shapes[Wardrobe.VestGroup].ContainsKey("Shoulder -1"))return;
            for(int side=0;side<2;side++)
            {
                int s=side==0?-1:1;
                var wrist=joint[(int)Wrist(s)];
                var a=joint[(int)Shoulder(s)+1].position;
                var v=wrist.TransformPoint(0,-.022f,0)-a;
                float Pressure(J bone,Vector3 restPoint,float radius)
                {
                    var centre=joint[(int)bone].TransformPoint(Rig.Map(Region.Trunk,restPoint)-Rig.Bind[(int)bone]);
                    float t=Mathf.Clamp01(Vector3.Dot(centre-a,v)/v.sqrMagnitude);
                    return 100*Smooth(radius*Rig.ArmGirth,.049f*Rig.ArmGirth,Vector3.Distance(a+t*v,centre));
                }
                SetShape(side==0?"Shoulder -1":"Shoulder 1",Pressure(J.Chest,new Vector3(s*.097f,1.410f,.142f),.129f),Wardrobe.VestGroup);
                SetShape(side==0?"Waist -1":"Waist 1",Pressure(J.Spine,new Vector3(s*.147f,1.151f,.074f),.122f),Wardrobe.VestGroup);
            }
        }

        sealed partial class Tailor
        {
            // A single pair of shorts. The last ring on each leg meets its
            // counterpart along the inseam. The remaining arcs form the waist.
            void Shorts()
            {
                var leg=new (float y,float x,float depth,float z)[]{
                    (.661f,.077f,.084f,.010f),(.628f,.077f,.086f,.010f),
                    (.6228f,.079f,.089f,.010f),(.626f,.083f,.092f,.010f),
                    (.641f,.084f,.093f,.009f),(.650f,.084f,.093f,.009f),
                    (.655f,.082f,.091f,.009f),(.672f,.081f,.090f,.009f),
                    (.709f,.085f,.095f,.007f),(.736f,.088f,.102f,.004f),
                    (.759f,.085f,.101f,.003f),(.789f,.087f,.108f,-.004f)
                };
                const int sides=24;
                var arc=new int[32];
                int fork=0;
                for(int s=1;s>=-1;s-=2)
                {
                    region=s>0?Region.LegR:Region.LegL;
                    J hip=s>0?J.HipR:J.HipL;
                    bind=p=>Pair(hip,J.Pelvis,Mathf.Lerp(Smooth(.765f,.825f,p.y),Smooth(.807f,.966f,p.y),
                        Smooth(0,.064f,Mathf.Abs(p.x))));
                    int cloth=vertices.Count,begin=triangles.Count;
                    Grid(leg.Length+3,sides,true,(i,j)=>{
                        var r=leg[Mathf.Min(i,leg.Length-1)];
                        float a=(j-12)*Mathf.PI/12;
                        float fold=.0031f*Mathf.Sin(6*a+r.y*30+s)*Smooth(.63f,.70f,r.y);
                        float x=(r.x+fold)*Super(Mathf.Cos(a),.9f);
                        float z=s*(r.depth+fold)*Super(Mathf.Sin(a),.9f);
                        var p=new Vector3(s*(.094f+x),r.y-.08f*z+fold,r.z+z);
                        if(i<leg.Length)return p;
                        float b=(j-12)*Mathf.PI/16;
                        float u=s*(j<=4?-j:24-j)*.25f;
                        var q=j<=4||j>=20
                            ?new Vector3(0,.805f+.099f*u*u,-.014f+.127f*u)
                            :new Vector3(s*.182f*Super(Mathf.Cos(b),.82f),.904f,-.014f+s*.127f*Super(Mathf.Sin(b),.82f));
                        // Spread the two inside gussets before joining them at the fork.
                        if(j<=4 || j>=20)p.x+=s*.005f*(1-u*u);
                        float t=(i-leg.Length+1)/3f;
                        p=Vector3.Lerp(p,q,t);
                        p.z-=.009f*t*(1-t)*4*Smooth(.045f,.101f,-p.z);
                        return p;
                    },Canvas,p=>Shade(Canvas,(.72f+.28f*Smooth(.015f,.080f,Mathf.Abs(p.x)))
                        *(.72f+.28f*Smooth(.628f,.656f,p.y+.08f*p.z))));
                    int last=vertices.Count-sides;
                    if(s>0)fork=last;
                    else for(int k=begin;k<triangles.Count;k++)
                    {
                        int j=triangles[k]-last;
                        if(j>=0&&(j<=4||j>=20))triangles[k]=fork+(sides-j)%sides;
                    }
                    for(int j=0;j<16;j++)arc[j+(s>0?0:16)]=j==0&&s<0?fork+20:last+4+j;
                    Facing(cloth,sides,.63f,Hem,false,s>0?Mathf.PI:0);
                    // The pleated pocket and its flap use the same cloth coordinates.
                    Rigid(hip);
                    Grid(6,7,false,(i,j)=>{
                        float edge=Mathf.Min(i,Mathf.Min(j,6-j));
                        float row=6.35f+i*.82f+.44f*Smooth(2,3,Mathf.Abs(j-3));
                        return Surface(cloth,sides,row,9.45f+.85f*j,.001f+.008f*Smooth(0,1,edge));
                    },Shade(Canvas,.87f));
                    Grid(4,7,false,(i,j)=>Surface(cloth,sides,9.2f+.60f*i+.24f*Mathf.Abs(j-3),
                        9.45f+.85f*j,i==3?.001f:.014f),Shade(Canvas,1.05f));
                    Grid(3,3,false,(i,j)=>Surface(cloth,sides,8.92f+.46f*i,11.68f+.32f*j,.016f),s>0?Orange:Hem);
                }
                region=Region.Trunk;
                Rigid(J.Pelvis);
                int waist=vertices.Count;
                Loft(Vector3.zero,Canvas,new[]{
                    (.931f,.183f,.128f,-.010f),(.951f,.181f,.126f,-.009f),(.965f,.179f,.125f,-.007f),
                    (.988f,.180f,.129f,-.007f),(1.024f,.184f,.134f,-.004f)
                },.82f,32);
                for(int j=0;j<32;j++)
                {
                    int a=waist+(j+24)%32,b=waist+(j+25)%32,l=arc[j],r=arc[(j+1)%32];
                    triangles.Add(l);triangles.Add(a);triangles.Add(r);
                    triangles.Add(r);triangles.Add(a);triangles.Add(b);
                }
                if(!outfit.Has(Slot.Shirt))Facing(waist+4*32,32,1.022f,Hem,true);
                Loft(Vector3.zero,Hem,new[]{(.961f,.180f,.127f,-.007f),(.967f,.182f,.129f,-.007f),
                    (.991f,.180f,.128f,-.007f),(1.009f,.185f,.135f,-.006f)},.8f,32);
                Block(new Vector3(0,.978f,.122f),new Vector3(.055f,.031f,.012f),Metal);
            }

            void Trainer(int s)
            {
                region=s>0?Region.FootR:Region.FootL;
                J foot=s<0?J.AnkleL:J.AnkleR,knee=s<0?J.KneeL:J.KneeR;
                var ankle=new Vector3(s*.095f,0,-.01f);
                bind=p=>Pair(foot,knee,Smooth(.087f,.143f,p.y));
                Loft(ankle,Navy,new[]{
                    (.104f,.040f,.047f,0f),(.107f,.038f,.046f,0f),(.110f,.038f,.046f,.001f),
                    (.126f,.039f,.045f,.001f),(.137f,.039f,.044f,.001f),(.141f,.040f,.045f,.001f),
                    (.149f,.040f,.045f,.001f),(.152f,.037f,.043f,.001f),(.150f,.035f,.041f,0f)
                },1,16,pattern:p=>Color.Lerp(Navy,Petrol,Smooth(.136f,.143f,p.y)));
                Rigid(foot);
                var last=ankle+Vector3.forward*.064f;
                Vector3 ShoeForm(Vector3 p)
                {
                    p.x*=.83f+.19f*Smooth(-.067f,.046f,p.z);
                    p.x-=s*.009f*Smooth(.040f,.15f,p.z);
                    p.y+=.013f*Smooth(.081f,.132f,p.z);
                    return p;
                }
                int sole=vertices.Count;
                Loft(last,Rubber,new[]{
                    (0f,.054f,.122f,0f),(.006f,.059f,.129f,0f),(.014f,.059f,.13f,0f)
                },.65f,24,ShoeForm);
                Seal(sole,24,false,last);
                Loft(last,White,new[]{
                    (.012f,.059f,.130f,0f),(.017f,.06f,.132f,0f),(.033f,.059f,.130f,0f),
                    (.037f,.057f,.127f,0f)
                },.65f,24,ShoeForm);
                // The padded rim bends with the sock. The toe box and sole stay on the foot.
                bind=p=>Pair(foot,knee,Smooth(.087f,.143f,p.y)*(1-Smooth(.02f,.09f,p.z)));
                int upper=vertices.Count;
                Loft(last,Navy,new[]{
                    (.030f,.057f,.127f,0f),(.05f,.057f,.125f,0f),(.063f,.056f,.115f,-.008f),
                    (.073f,.053f,.094f,-.025f),(.084f,.051f,.081f,-.038f),(.096f,.050f,.072f,-.047f),
                    (.107f,.048f,.065f,-.055f),(.116f,.048f,.060f,-.06f),(.120f,.047f,.056f,-.062f),
                    (.120f,.038f,.044f,-.062f),(.111f,.036f,.043f,-.062f)
                },.72f,24,ShoeForm,p=>Color.Lerp(Navy,Blue,Smooth(.01f,.08f,p.z)));
                Grid(8,5,false,(i,j)=>Surface(upper,24,1+i,17.2f+j*.4f,.002f),Orange);
                for(int k=0;k<4;k++)
                {
                    var lace=new Vector3[7];
                    for(int j=0;j<7;j++)lace[j]=Surface(upper,24,3.05f+k-.15f*Mathf.Abs(j-3),4.1f+.63f*j,.0017f);
                    Cord(Reflector,.0029f,lace);
                }
                Grid(3,9,false,(i,j)=>Surface(upper,24,2f+.34f*i+.13f*(j-4)*(j-4),
                    s>0?j-4:16-j,.002f),Petrol);
            }

            void LifeJacket()
            {
                var m=this;bind=Trunk;
                // Low side panels leave room for the sleeves. Turn the top and
                // bottom edges back towards the shirt to close the lining.
                m.Loft(Vector3.zero,Poppy,new[]{
                    (1.112f,.172f,.133f,0f),(1.104f,.176f,.137f,0f),
                    (1.112f,.178f,.141f,0f),(1.154f,.176f,.141f,0f),
                    (1.249f,.177f,.146f,0f),(1.292f,.181f,.149f,0f),
                    (1.348f,.182f,.148f,0f),(1.364f,.172f,.138f,0f),(1.364f,.168f,.134f,0f)
                },.82f,28,p=>{
                    p.y-=.119f*Mathf.InverseLerp(1.108f,1.364f,p.y)*Smooth(.051f,.153f,Mathf.Abs(p.x));
                    p.x*=.95f;
                    return p;
                },p=>Shade(Poppy,.73f+.27f*Smooth(1.108f,1.16f,p.y)));
                m.Block(new Vector3(0,1.234f,.145f),new Vector3(.035f,.235f,.016f),Rubber);
                m.Block(new Vector3(0,1.232f,.154f),new Vector3(.008f,.225f,.004f),Metal);
                for(int s=-1;s<=1;s+=2)m.FloatPanel(s);
                m.Webbing(1.144f,.172f);
                m.Webbing(1.228f,.179f);
                m.Block(new Vector3(0,1.382f,-.144f),new Vector3(.125f,.092f,.024f),Poppy);
                m.Block(new Vector3(0,1.342f,-.161f),new Vector3(.116f,.075f,.032f),Navy);
                m.Mark(new Vector3(0,1.343f,-.178f),1.16f);
                }

            void FloatPanel(int s)
            {
                // Centreline from sternum to back, with a narrower, padded
                // shoulder bridge. The radius turns with the centreline.
                var path=new (float y,float z,float mid,float width,float radius,float angle)[]{
                    (1.105f,.130f,.082f,.058f,.011f,0f),
                    (1.113f,.135f,.082f,.067f,.020f,0f),
                    (1.132f,.139f,.083f,.071f,.026f,0f),
                    (1.175f,.139f,.084f,.072f,.026f,0f),
                    (1.210f,.144f,.085f,.072f,.028f,0f),
                    (1.265f,.144f,.083f,.070f,.026f,0f),
                    (1.297f,.146f,.077f,.064f,.028f,3f),
                    (1.339f,.145f,.078f,.061f,.031f,6f),
                    (1.386f,.143f,.086f,.052f,.031f,10f),
                    (1.427f,.135f,.100f,.043f,.031f,17f),
                    (1.462f,.116f,.107f,.039f,.030f,32f),
                    (1.496f,.082f,.109f,.036f,.027f,54f),
                    (1.515f,.040f,.111f,.036f,.026f,74f),
                    (1.519f,-.008f,.112f,.036f,.026f,92f),
                    (1.511f,-.060f,.111f,.036f,.026f,110f),
                    (1.492f,-.098f,.107f,.037f,.028f,130f),
                    (1.454f,-.130f,.088f,.053f,.029f,149f),
                    (1.417f,-.143f,.071f,.070f,.029f,168f),
                    (1.373f,-.146f,.071f,.070f,.029f,176f),
                    (1.328f,-.145f,.072f,.070f,.027f,180f),
                    (1.286f,-.144f,.075f,.073f,.027f,180f),
                    (1.251f,-.144f,.077f,.075f,.026f,180f),
                    (1.202f,-.143f,.079f,.076f,.029f,180f),
                    (1.161f,-.139f,.078f,.074f,.026f,180f),
                    (1.129f,-.138f,.078f,.073f,.026f,180f),
                    (1.111f,-.134f,.078f,.068f,.020f,180f),
                    (1.105f,-.130f,.078f,.058f,.011f,180f)
                };
                int panel=vertices.Count;
                Grid(path.Length,16,true,(i,j)=>{
                    var r=path[i];
                    float a=j*Mathf.PI/8,u=r.angle*Mathf.Deg2Rad;
                    float x=s*r.mid+r.width*Super(Mathf.Cos(a),.55f);
                    // The lining bridges the jersey folds. Keep the outside
                    // curved and taper padding towards the neck.
                    float offset=Super(Mathf.Sin(a),.53f);
                    float d=r.radius*(offset<0?Mathf.Lerp(1,.43f,Smooth(1.107f,1.142f,r.y)):1)*offset;
                    x-=s*.019f*Smooth(.089f,.15f,Mathf.Abs(x))*Smooth(1.318f,1.397f,r.y);
                    float fraction=Mathf.Abs(x)/.156f;
                    float turn=Mathf.Lerp(.038f,.046f,Smooth(1.245f,1.34f,r.y))*Mathf.Lerp(.55f*fraction,Mathf.Pow(fraction,3.15f),Smooth(1.104f,1.137f,r.y));
                    // Retain the flotation face and reflector positions.
                    // Only the inside of the pad recedes from the wearer.
                    float lining=.005f*Smooth(0,-1,offset)*Smooth(1.11f,1.15f,r.y);
                    return new Vector3(x,r.y+(d+lining)*Mathf.Sin(u),r.z+(d-turn+lining)*Mathf.Cos(u));
                },Orange,p=>Color.Lerp(Poppy,Orange,Smooth(.106f,.157f,Mathf.Abs(p.z))+.85f*Smooth(1.413f,1.51f,p.y)));
                Seal(panel,16,false);
                Seal(panel+(path.Length-1)*16,16,true);
                CheckSolid(panel);
                // Reflective shoulder patches with dark woven borders.
                foreach(int start in new[]{8,16})
                {
                    int trim=vertices.Count;
                    Grid(7,9,false,(i,j)=>{
                        float row=i<3?.076f*i:i>3?2-.076f*(6-i):1;
                        float column=j<3?2.54f+.16f*j:j>5?5.46f-.16f*(8-j):j;
                        return Surface(panel,16,start+row,column,.0026f);
                    },Navy);
                    for(int i=2;i<=4;i++)
                    for(int j=2;j<=6;j++)colors[trim+9*i+j]=Reflector;
                }
            }

            void Webbing(float y,float depth)
            {
                Loft(Vector3.zero,Rubber,new[]{
                    (y-.0195f,.174f,depth-.015f,0f),(y-.017f,.183f,depth,0f),
                    (y-.014f,.184f,depth+.001f,0f),(y+.014f,.184f,depth+.001f,0f),
                    (y+.017f,.183f,depth,0f),(y+.0195f,.174f,depth-.015f,0f)
                },.58f,32,p=>new Vector3(.947f*p.x,p.y,p.z));
                Block(new Vector3(0,y,depth+.006f),new Vector3(.086f,.050f,.019f),Navy);
                Block(new Vector3(-.020f,y,depth+.017f),new Vector3(.026f,.028f,.007f),Metal);
                Block(new Vector3(.012f,y,depth+.017f),new Vector3(.033f,.036f,.013f),Rubber);
                Block(new Vector3(.017f,y,depth+.024f),new Vector3(.009f,.022f,.004f),Poppy);
            }
        }
    }
}
