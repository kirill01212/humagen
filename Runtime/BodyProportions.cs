using UnityEngine;

namespace PapaNov.Humagen
{
    internal sealed partial class BodySurface
    {
        // Corrections in fractions of stature. Work after the yoke has been
        // subdivided so its edge selection and the sewn charts stay fixed.
        // Only the registered free skin and its interpolated edges participate.
        internal Vector3[] raised,raisedNormal,forward,forwardNormal;
        internal float[] raisedCavity;
        // Split hard edges on the same reference surface for every pose.
        // Stretching the heel or a toe must not create new smoothing groups.
        internal Vector3[] splitReference;
        internal static float ShoulderLift(BodyRig rig)=>
            Mathf.Clamp(.831f-rig.ShoulderY/rig.Dims.Height,.025f,.035f)*rig.Dims.Height;

        // The ankle pivots about the talus. Add the two malleoli at different
        // levels and lose the extra width before the calf reaches full girth.
        void LowerLeg(ref Vector3 p,float soft,float leanMale)
        {
            float h=d.Height,s=p.x<0?-1:1;
            float y=p.y;
            float lateral=Mathf.Abs(p.x)-rig.Bind[16].x/h;
            float ankle=Bell(y-.071f,.026f);
            float bone=Bell(y-(lateral>0?.061f:.075f),.012f);
            float low=Bell(y-.142f,.036f);
            float knee=Smooth(.236f,.281f,y)*Smooth(.349f,.301f,y)*(1-d.Sex);
            float gain=((.17f+.099f*d.Sex)*ankle+.045f*bone)*Smooth(.035f,.058f,y)
                -(.157f-.035f*d.Sex)*low+.128f*knee;
            // Ease the outer ankle into the Achilles on both sides of the malleolus.
            if(d.Sex>0 && lateral>0 && y>.045f && y<.082f && p.z<.007f){
                float roll=Bell(y-.066f,.010f)-1.35f*Bell(y-.052f,.007f);
                gain+=.064f*d.Sex*roll*Smooth(.005f,.016f,lateral)*Smooth(.007f,.001f,p.z);
            }
            // Trim the lower calf, keeping the malleoli and Achilles fixed.
            if(d.Sex<1)
                gain-=.035f*(1-d.Sex)*Bell(y-.143f,.038f)*Smooth(.085f,.12f,y)*Smooth(.218f,.173f,y);
            // Taper the lower calf above the Achilles. Bring the lateral
            // and medial contours forward while keeping the shin axis
            // and the posterior contact surface in full flexion.
            if(leanMale>0 && y>.094f && y<.211f && p.z>-.034f){
                float side=leanMale*Smooth(-.034f,-.016f,p.z);
                float lower=Smooth(.094f,.117f,y)*Smooth(.211f,.179f,y);
                float taper=.023f*Bell(y-.131f,.014f)-.019f*Bell(y-.159f,.013f);
                float shin=Smooth(-.007f,0,p.z)*Bell(y-.125f,.017f);
                gain+=side*(lower*(taper-.060f*shin)-.120f*Bell(y-.102f,.014f)*Smooth(.094f,.101f,y));
                p.z+=.0054f*side*lower*Bell(y-.145f,.046f)*Smooth(.004f,.016f,Mathf.Abs(lateral));
            }
            p.x+=s*lateral*gain;
            p.z+=(p.z+.006f)*(.15f*ankle-.096f*low)*Smooth(.034f,.069f,y);
            p.z+=.014f*d.Sex*Smooth(.11f,.195f,y)*Smooth(.285f,.217f,y)*Smooth(.008f,-.045f,p.z);
            p.z+=.0024f*knee*(1-soft)*Smooth(.02f,.04f,p.z)*Bell(lateral,.016f);
            // Lengthen the forefoot and heel around the same ankle joint.
            float toe=Smooth(.0f,.041f,p.z);
            float heel=Smooth(.004f,-.028f,p.z);
            p.z+=d.Sex*(.0122f*toe-.0102f*heel)*Smooth(.084f,.029f,y);
        }

        // The inside of a bent knee must turn over a longer interval than
        // the patella. Keep the existing two bones and the front of the leg.
        void FlexionWeights(ref Node v)
        {
            float y=v.pattern.y;
            int hip=v.part==Region.LegL?11:14;
            if(y>.30f && y<.70f){
                float rear=Smooth(.036f,-.016f,v.pattern.z);
                float thigh=Mathf.Lerp(Smooth(.41f,.59f,y),Smooth(.301f,.699f,y),rear);
                v.weight=Pair(hip+1,hip,thigh);
            }else if(y>.7f && y<.9f){
                float front=Smooth(.004f,.07f,v.pattern.z)*Smooth(.016f,.062f,Mathf.Abs(v.pattern.x));
                float blend=Smooth(.70f,.78f,y)*Smooth(.90f,.854f,y)*front;
                var w=v.weight;
                float thigh=w.boneIndex0==hip?w.weight0:w.boneIndex1==hip?w.weight1:0;
                if(blend>0)v.weight=Pair(0,hip,Mathf.Lerp(thigh,Mathf.InverseLerp(.98f,.61f,y),.53f*blend));
            }
        }

        void Pelvis(ref Vector3 p,float soft)
        {
            float x=Mathf.Abs(p.x),y=p.y,s=p.x<0?-1:1;
            float rear=Smooth(-.019f,-.045f,p.z)*Smooth(.002f,.03f,x);
            float seat=rear*Bell(y-.491f,.049f);
            p.y+=.016f*(1-d.Sex)*seat;
            p.z+=.0046f*d.Sex*rear*Bell(y-.475f+.14f*x,.012f)*Smooth(.093f,.047f,x);
            p.z-=.0025f*d.Sex*Smooth(-.016f,-.041f,p.z)*Bell(x,.012f)*Bell(y-.505f,.041f);
            p.x-=s*.0036f*(1-d.Sex)*Smooth(.052f,.103f,x)*Bell(y-.441f,.045f);
            p.z+=(soft*.005f+d.Sex*.0015f)*Smooth(.018f,.061f,p.z)*Bell(y-.574f,.053f)*Smooth(.49f,.544f,y);
        }

        // A fuller seat hangs lower. Retain the longer transition on
        // the lightest builds and the weight at the bottom on full ones.
        float SeatLift()
        {
            float bmi=d.Mass/(d.Height*d.Height);
            return Smooth(18f,21f,bmi)*Smooth(28f,22f,bmi);
        }

        // Keep the gluteal fold short of the trochanter. The upper lip
        // overhangs the root of the hamstrings in the extended leg.
        internal Vector2 SeatChart(Vector3 p,bool tint=true)
        {
            float x=Mathf.Abs(p.x),y=p.y;
            if(x>.12f || y<.38f || y>.54f || p.z>0)return Vector2.zero;
            float span=Smooth(.001f,.014f,x)*Smooth(.055f+.035f*d.Sex,.019f+.037f*d.Sex,x);
            // End the crease on the medial half of a lighter female seat.
            if(d.Sex>0){
                float bmi=d.Mass/(d.Height*d.Height);
                float taper=d.Sex*Smooth(26,22,bmi);
                span*=1-taper*Smooth(.039f,.083f,x);
                // End the painted occlusion inside the fold. Geometry has
                // its own extent so the side contour stays continuous.
                if(tint)span*=1-taper*Smooth(18,21,bmi)*Smooth(.028f,.055f,x);
            }
            float rear=Smooth(-.012f,-.029f,p.z);
            float width=x-Mathf.Lerp(.029f,.039f,d.Sex);
            float lift=d.Sex>0?d.Sex*SeatLift():0;
            float fold=rig.HipY/d.Height-.041f+.0087f*(1-d.Sex)+.005f*lift
                +Mathf.Lerp(15f,6.2f,d.Sex)*width*width;
            float offset=y-fold;
            float zone=span*rear*Smooth(.041f,.026f,Mathf.Abs(offset));
            return new Vector2(offset,zone);
        }

        Vector3 SeatFold(Vector3 p)
        {
            var chart=SeatChart(p,tint:false);
            float x=Mathf.Abs(p.x),y=p.y-rig.HipY/d.Height;
            const float strength=1f; // Common scale for the depth of the bend.
            if(d.Sex>0){
                // Spread the upper pole up to the iliac crest. The walking
                // thigh still needs a round transition below the fold.
                float load=SeatLift();
                float cap=Smooth(.007f,.030f,x)*Smooth(.082f,.052f,x)*Smooth(-.020f,-.041f,p.z)
                    *Smooth(.098f,.051f,y)*Smooth(-.011f,.016f,y);
                float dome=(.0155f-.0105f*load)*cap*Bell(y-.054f,.039f);
                float returnToThigh=load*Smooth(-.018f,-.036f,p.z)*Smooth(.015f,.030f,x)
                    *Smooth(.080f,.058f,x)*Bell(y+.046f,.018f)*Smooth(-.080f,-.060f,y);
                float zone=chart.y*Smooth(.017f,.031f,x)*Smooth(-.030f,-.040f,p.z)*Smooth(-.075f,-.059f,y);
                float tuck=Bell(chart.x-.004f,.019f);
                float roll=Bell(chart.x-.020f,.013f);
                float outer=Bell(x-.049f,.012f)*Bell(chart.x+.010f,.014f);
                float gain=zone*(1.26f-.29f*load)*strength;
                return new Vector3(0,-.0010f*gain*roll,
                    gain*(.0093f*tuck+.0058f*outer-.0012f*roll)-dome-.0032f*returnToThigh);
            }
            // The posterior thigh recedes over a wider arc than the
            // visible crease. Model the turn independently of its shade.
            // Stop at the inner thigh. The medial part of the gluteus
            // still needs to turn over the top of the hamstrings.
            if(p.z>=-.012f || y<-.095f || y>.076f)return Vector3.zero;
            // Keep the existing contact surface over the trochanter.
            // Below it the hamstrings extend further laterally.
            float edge=.059f+.009f*Smooth(.034f,.003f,y)+.018f*Smooth(0,-.040f,y);
            float patch=Smooth(edge,edge-.020f,x);
            Vector3 side=Vector3.zero;
            if(patch<1 && x<.071f){
                float offset=y+.0326f-3*(x-.039f)*(x-.039f);
                float weight=Smooth(.071f,.018f,x)*Smooth(.041f,.026f,Mathf.Abs(offset))
                    *Smooth(-.029f,-.037f,p.z);
                float rim=Bell(offset-.014f,.011f);
                side=weight*new Vector3(0,-.0022f*rim,.0023f*Bell(offset,.010f)-.002f*rim);
            }
            if(patch==0)return side;
            float inner=Smooth(-.045f,-.035f,p.z)*Smooth(.043f,.032f,x);
            float rear=Smooth(-.018f,-.046f,p.z)*Smooth(-.007f,.016f,x)*(1-inner)
                *Smooth(-.095f,-.071f,y)*Smooth(.076f,.042f,y);
            float fullness=Bell(x-.033f,.032f)*Bell(y-.017f,.032f);
            float high=Bell(y+.042f,.034f);
            float trained=Smooth(.48f,.85f,d.Muscle);
            float lip=chart.y*Bell(chart.x-.016f,.012f);
            float hollow=Bell(y+.032f,.025f)*Smooth(-.011f,.024f,x);
            var bend=rear*new Vector3(0,(.003f+.005f*trained)*high-.0015f*lip,
                strength*((.006f+.0063f*trained)*hollow-.0015f*lip-.006f*fullness)
                +.0118f*trained*Bell(y-.003f,.058f));
            return Vector3.Lerp(side,bend,patch);
        }

        // Continue the flank from the waist to the axilla without a
        // second waist between the lowest ribs and the iliac crest.
        void RibCage(ref Vector3 p,float soft,float trained,float arm)
        {
            float x=Mathf.Abs(p.x),s=Mathf.Sign(p.x),y=p.y;
            float flank=Smooth(.014f,.068f,x)*Smooth(.118f,.083f,x)*Smooth(.74f,.14f,arm);
            float ribs=Smooth(.602f,.681f,y)*Smooth(.757f,.709f,y);
            float male=(.0073f-.007f*soft-.002f*trained)*Bell(y-.589f,.031f)
                +(.006f*trained+.015f*soft)*ribs+.0033f*Bell(y-.66f,.041f)-.0026f*Bell(y-.628f,.012f);
            if(d.Sex<1){
                // The lower costal margin flows into the obliques. Spread
                // fullness down towards the belt on the heavier builds.
                float stocky=Smooth(.24f,.74f,soft);
                float tuck=Bell(y-.628f,.016f);
                float lean=.0014f*Bell(y-.683f,.024f)-.0007f*Bell(y-.644f,.011f);
                float waist=.0070f*Bell(y-.572f,.027f)-.0077f*Bell(y-.667f,.034f);
                male+=(.0011f*tuck-.0013f*Bell(y-.657f,.029f)
                    -(.00155f+.00055f*stocky)*Bell(y-.611f,.012f)
                    +lean*(1-stocky)*(1-trained)+stocky*waist)
                    *Mathf.Lerp(Smooth(.604f,.615f,y),Smooth(.52f,.565f,y),stocky)*Smooth(.743f,.694f,y);
            }
            float edge=(.0064f+.001f*d.Sex-.0045f*soft)*Bell(y-.712f,.042f)
                *Smooth(-.031f,-.002f,p.z);
            // With the female folds already shaped in Pectorals, retain
            // only the shallow transition over the ribs (see MergeChest).
            if(d.Sex>0)edge=Mathf.Lerp(edge,.3f*(.0106f-.005f*soft)*Bell(y-.708f,.031f),
                d.Sex*Smooth(-.024f,.012f,p.z)*Smooth(.645f,.684f,y));
            float female=-soft*.0033f*Bell(y-.628f,.041f);
            p.x+=s*flank*(Mathf.Lerp(male,female,d.Sex)+edge);
        }

        // Work around the spread elbow, so bulking the extensors never
        // changes the wrist or the positions of the fingers.
        void Forearm(ref Vector3 p,float soft,float trained)
        {
            float along=(Mathf.Abs(p.x)*d.Height-rig.Bind[8].x)/rig.ArmScale;
            float elbow=Smooth(.207f,.3f,along)*Smooth(.554f,.338f,along);
            float sleeve=Smooth(.047f,.132f,along)*Smooth(.31f,.234f,along);
            // The forearm tapers over its full length. Avoid a second bulge
            // at the distal end of the elbow weight band.
            float gain=(1-d.Sex)*.05f*Bell(along-.356f,.053f)+d.Sex*((.48f-.115f*soft)*elbow+.026f*soft*sleeve
                +.115f*Bell(along-.434f,.082f));
            // Add fullness below the deltoid and carry it to the elbow.
            // Offset the centre slightly so the inner arm clears the ribs.
            float full=d.Sex*Smooth(.15f,.9f,soft);
            if(full>0){
                float shaft=Smooth(.10f,.19f,along)*Smooth(.329f,.212f,along);
                gain+=full*(.214f*shaft+.060f*Bell(along-.274f,.044f)-.026f*sleeve-.030f*elbow);
                gain-=.047f*Smooth(.42f,.92f,full)*elbow;
                p.y+=.0012f*full*shaft;
            }
            // Continue the taper into the imported wrist. The last
            // procedural ring used to bulge before meeting the cuff.
            if(d.Sex>0 && along>.32f && along<.51f){
                float taper=Smooth(.32f,.43f,along)*Smooth(.51f,.463f,along);
                gain-=.119f*d.Sex*taper;
                // Fill the dip between the elbow extensors and the wrist.
                float ridge=Bell(along-.40f,.031f)*Smooth(.32f,.38f,along)*Smooth(.48f,.42f,along);
                p.z+=.0031f*d.Sex*ridge*Smooth(-.005f,.007f,p.z);
            }
            p.y+=(p.y-rig.ShoulderY/d.Height-.006f)*gain;
            p.z+=(p.z+.008f)*gain*.71f;
            float arm=trained*(1-d.Sex)*sleeve;
            p.z+=arm*(.0035f*Smooth(.0f,.02f,p.z)-.003f*Smooth(-.005f,-.03f,p.z));
        }

        void HangingContour(int k,Vector3 p,float y,float z,float arm,float trained,float along)
        {
            float height=d.Height,sex=d.Sex,s=Mathf.Sign(p.x);
            float shoulder=rig.ShoulderY/height;
            var hang=Hang(k,p*height+down[k],out var blend)/height;
            float a=Mathf.Abs(hang.x),b=hang.y;
            // In the hanging frame narrow the lateral head, then
            // carry the axis shift down past the elbow. Losing it
            // above the elbow made the arm bend against the ribs.
            float cap=Smooth(.041f,.137f,a)*Smooth(.49f,.635f,b);
            float lateral=Smooth(.077f,.144f,a);
            float bulkShift=(1-sex)*(1-.48f*trained);
            float head=Bell(b-.756f,.051f);
            float shift=(.0175f*cap+.0063f*lateral*head)*bulkShift+.0048f*sex*cap;
            // Keep the round head of the deltoid, reduce the
            // medial drift between its insertion and the elbow.
            float dome=Bell(b-.794f,.035f)*lateral;
            float axis=Smooth(.793f,.632f,b)*arm;
            shift-=Mathf.Lerp(.0095f,.005f,sex)*dome;
            shift+=axis*(.010f*bulkShift+.002f*sex);
            shift-=(.0043f-.0035f*sex)*Bell(b-.737f,.038f)*arm*Smooth(.126f,.072f,a);
            shift*=Smooth(.30f,.205f,along)*Smooth(shoulder+.066f,shoulder+.033f,y);
            float rear=Smooth(-.009f,-.044f,z);
            float scapula=Bell(a-.094f,.022f)*Bell(b-.784f,.044f)*rear;
            float fold=Smooth(.054f,.073f,a)*Smooth(.107f,.086f,a)*Bell(b-.744f,.029f);
            float blade=Smooth(.051f,.070f,a)*Smooth(.108f,.091f,a)*Bell(b-.779f,.041f)*rear;
            // Fill the posterior fold below the deltoid without drawing
            // the whole upper arm inward or moving the pectoral surface.
            shift+=.005f*sex*fold*(arm-Smooth(-.004f,-.035f,z)*(1-arm));
            shift*=1-.45f*rear*Smooth(.10f,.065f,a);
            // The arm-down shift starts at 64% of stature. A hard start
            // there used to pull the lowest rib inside the waist.
            if(sex<1)shift*=Mathf.Lerp(Smooth(.64f,.691f,y),1,Mathf.Max(sex,arm));
            var deltaDown=new Vector3(-s*shift,.004f*dome,
                -(.008f-.0055f*sex)*scapula-.005f*(1-sex)*blade);
            float breast=ChestPatch(y,z,arm);
            if(breast>0){
                float trim=Mathf.Lerp(Smooth(.055f,.157f,a)*Smooth(.48f,.729f,b),
                    Smooth(.049f,.14f,a)*Smooth(.48f,.711f,b),.60f);
                deltaDown=Vector3.Lerp(deltaDown,new Vector3(-s*.005f*trim,0,0),breast);
            }
            down[k]+=blend.inverse.MultiplyVector(deltaDown*height);
        }

        Vector3 Overhead(float x,float y,float z,float arm,float s)
        {
            float height=d.Height,sex=d.Sex,shoulder=rig.ShoulderY/height;
            // Elevated humerus. The joint supplies the rigid lift,
            // the pectoral and scapular insertions slide up the ribs.
            // Store the residual in the spread frame of the mesh.
            float chest=Smooth(.62f,.746f,y)*Smooth(shoulder+.032f,shoulder-.033f,y)*Smooth(.01f,.065f,x);
            float fold=Smooth(.03f,.105f,x)*Smooth(.19f,.116f,x)*Bell(y-shoulder+.046f,.055f);
            float lift=.014f*chest*(1-arm)+.033f*fold*Smooth(shoulder+.02f,shoulder-.028f,y);
            float inward=.010f*fold;
            float bridge=Smooth(.036f,.093f,x)*Smooth(.174f,.11f,x)
                *Smooth(shoulder-.046f,shoulder+.006f,y)*Smooth(shoulder+.063f,shoulder+.024f,y);
            var delta=new Vector3(-s*inward,lift+.029f*bridge,0);
            // The front of the chest moves as a unit at the
            // clavicle. Slide the insertion laterally with the arm
            // without stretching the central patch into an oval.
            float front=Smooth(-.005f,.055f,z*height);
            float slide=front*Smooth(.004f,.018f,x)*Smooth(.11f,.062f,x)*(1-arm)*Smooth(.821f,.769f,y);
            if(slide>0){
                float liftY=Smooth(.657f,.717f,y)*Smooth(.84f,.788f,y);
                var pec=new Vector3(s*.0039f*Smooth(.022f,.056f,x)*liftY,
                    (.0258f+.0034f*sex)*liftY,
                    -.0028f*sex*Bell(y-.745f,.038f)*Smooth(.014f,.042f,x)*Smooth(.079f,.051f,x));
                delta=Vector3.Lerp(delta,pec,slide);
                delta.z-=.0047f*slide*Bell(x-.068f,.021f)*Bell(y-.753f,.056f);
            }
            float breast=ChestPatch(y,z,arm);
            if(breast>0){
                float rise=Smooth(.022f,.118f,x)*Smooth(.19f,.11f,x)
                    *Smooth(shoulder-.046f,shoulder+.006f,y)*Smooth(shoulder+.063f,shoulder+.024f,y);
                var lifted=new Vector3(-s*.012f*fold,.023f*chest*(1-arm)
                    +.038f*fold*Smooth(shoulder+.02f,shoulder-.028f,y)+.029f*rise,0);
                delta=Vector3.Lerp(delta,lifted,breast);
            }
            return Quaternion.AngleAxis(-s*46*arm,Vector3.forward)*delta*height;
        }

        void Proportions()
        {
            var used=new bool[nodes.Count];
            foreach(var f in skin)used[f.a]=used[f.b]=used[f.c]=true;
            raised=new Vector3[nodes.Count];
            forward=new Vector3[nodes.Count];
            splitReference=new Vector3[nodes.Count];
            for(int k=0;k<nodes.Count;k++)splitReference[k]=nodes[k].p;
            var tip=NippleTip(1);
            UpperBack(used);
            float height=d.Height,sex=d.Sex;
            float bmi=d.Mass/(height*height);
            oldPectorals=sex*Smooth(18f,21f,bmi)>0?new Vector3[nodes.Count]:null;
            nativeBreast=null;
            float full=Smooth(21.5f,30f,bmi);
            float soft=Smooth(20,29,bmi-4*(d.Muscle-.38f));
            float trained=Smooth(.48f,.89f,d.Muscle);
            float shoulder=rig.ShoulderY/height;
            float leanMale=(1-sex)*Smooth(22.5f,20.6f,bmi);
            float span=rig.Bind[8].x/height;
            float capLoad=(1-sex)*Mathf.Max(Smooth(.14f,.96f,trained),Smooth(.28f,.72f,soft));
            for(int k=0;k<nodes.Count;k++){
                var v=nodes[k];
                if(!used[k] || v.source>=0 || v.part==Region.Head || v.part==Region.Neck)continue;
                float arm=Figure.ArmShare(v.weight);
                // Finish the spine-to-rib transition before the first
                // shoulder weights. Otherwise an almost stationary axilla
                // pulls against the twisting spine in the adjacent row.
                if(v.part==Region.Trunk && v.pattern.y>1.165f && v.pattern.y<1.345f && arm==0)
                    v.weight=Pair(1,2,Smooth(1.165f,1.255f,v.pattern.y));
                var point=v.p;
                Pectorals(k,ref point,tip,arm,full);
                if(point.y>rig.ShoulderY)Girdle(ref point,trained);
                var p=point/height;
                float x=Mathf.Abs(p.x),y=p.y,z=p.z;
                float s=p.x<0?-1:1;
                float side=Smooth(.012f,.068f,x);
                float outer=Smooth(.04f,.095f,x);
                // Spread the lower ribs sideways. The widest change lies
                // over the iliac crest and fades before the greater trochanter.
                float belt=(.0098f*Smooth(.525f,.594f,y)*Smooth(.74f,.68f,y)
                    +.0087f*Bell(y-.589f,.033f))*Smooth(.51f,.56f,y);
                p.x+=s*side*sex*(1-soft)*belt;
                // Take width off the lateral quadrant, keeping the adductors
                // and the knee fixed. The anterior taper follows the same arc.
                float thigh=sex*Smooth(.282f,.404f,y)*Smooth(.491f,.399f,y);
                p.x-=s*outer*.0137f*thigh;
                p.z-=.017f*thigh*Smooth(-.012f,.042f,z)*Smooth(.008f,.04f,x);
                if(y<.37f)LowerLeg(ref p,soft,leanMale);
                if(v.part==Region.LegL || v.part==Region.LegR)
                    FlexionWeights(ref v);
                if(y>.32f && y<.69f)Pelvis(ref p,soft);
                if(y>.49f && y<.85f && x<.14f)RibCage(ref p,soft,trained,arm);
                if(y>.64f){
                    Forearm(ref p,soft,trained);
                    float along=x-span;
                    float under=Smooth(-.028f,.05f,along)*Smooth(.179f,.119f,along);
                    float bulk=(1-sex)*(1-.39f*trained);
                    // In the T pose +y is lateral. Trim the upper arm around
                    // its axis and retain the two heads in front and behind.
                    p.y-=(y-shoulder)*under*bulk*.235f;
                    p.z-=(z+.005f)*under*bulk*.17f;
                    if(x>.031f && along<.298f)
                        HangingContour(k,p,y,z,arm,trained,along);
                    raised[k]=Overhead(x,y,z,arm,s);
                }
                if(p!=v.p/height)v.p=p*height;
                nodes[k]=v;
            }
            nativeBreast=NativeBreastDelta();
            RelaxShoulder(down,Swing.Hang);
            raisedNormal=RelaxShoulder(raised,Swing.Raise,capLoad);
            forwardNormal=RelaxShoulder(forward,Swing.Reach);
            // Fit the cap after relaxing the raised pose, so the downward
            // slope of the resting shoulder doesn't kink the elevated arm.
            if(capLoad>0){
                for(int k=0;k<nodes.Count;k++){
                    var v=nodes[k];
                    if(!used[k] || v.source>=0 || v.part==Region.Head || v.part==Region.Neck)continue;
                    float x=Mathf.Abs(v.p.x)/height,y=v.p.y/height-shoulder;
                    // Retain the posterior head as it rounds out towards
                    // the scapula when reaching forward.
                    float cap=capLoad*Smooth(.05f,.126f,x)*Smooth(.224f,.157f,x)
                        *Smooth(-.006f,.028f,y)*Smooth(-.057f,-.043f,v.p.z/height);
                    if(cap==0)continue;
                    var trim=new Vector3(0,-.0085f*height,-(v.p.z+.005f*height)*.04f)*cap;
                    // Round the lateral head over the humerus. Retain the
                    // volume at the shoulder joint, taper towards insertion.
                    float sweep=Smooth(.117f,.166f,x)*Smooth(.223f,.193f,x)*Smooth(.005f,.025f,y);
                    float shaft=Smooth(.150f,.191f,x)*Smooth(.224f,.194f,x)*Smooth(.004f,.025f,y)
                        *Smooth(-.055f,-.036f,v.p.z/height);
                    float arch=Bell(x-.098f,.024f)*Smooth(.050f,.072f,x)*Smooth(-.002f,.015f,y)
                        *Bell(v.p.z/height+.014f,.036f);
                    var roll=Vector3.up*(height*(.0081f*arch*trained*capLoad
                        -.0068f*cap*sweep-.0039f*shaft*capLoad));
                    trim+=roll;
                    forward[k]-=roll;
                    v.p+=trim;
                    nodes[k]=v;
                    raised[k]-=trim;
                }
            }
            UpperContours(tip,full,soft);
            float slender=sex*Smooth(20.5f,18f,bmi);
            HipFold(slender);
            TorsoContours((1-sex)*Smooth(.18f,.96f,trained),leanMale,bmi,slender);
            RedistributeMass(bmi,slender);
        }

        // Conserve the volume under each connected surface patch. With
        // its boundary fixed, the swept volume is the change of integral
        // z dx dy. After tangential transport this is linear in depth.
        // Solve the one remaining coefficient in closed form at build time.
        void RedistributeMass(float bmi,float slender)
        {
            // Female breast shape comes from native MakeHuman CC0 targets rather
            // than procedural BustTransfer. Keep SeatTransfer for the medium female pelvis.
            float seat=d.Sex*(1-slender)*Smooth(26,22,bmi);
            if(seat<=0)return;
            var change=new Vector3[nodes.Count];
            var reserve=new float[nodes.Count];
            var zone=new int[nodes.Count];
            var error=new double[5];
            var area=new double[5];
            for(int k=0;k<nodes.Count;k++){
                var v=nodes[k];
                if(v.source>=0)continue;
                var p=v.p/d.Height;
                float x=Mathf.Abs(p.x),y=p.y;
                if(x>=.12f || x<.002f)continue;
                if(y>.38f && y<.616f && p.z<-.005f)
                    SeatTransfer(p,seat,out change[k],out reserve[k]);
                if(reserve[k]!=0 || change[k].sqrMagnitude>0)
                    zone[k]=3+(p.x>0?1:0);
            }
            foreach(var f in skin){
                int a=f.a,b=f.b,c=f.c;
                int id=Mathf.Max(zone[a],Mathf.Max(zone[b],zone[c]));
                if(id==0)continue;
                var u=nodes[a].p/d.Height;
                var v=nodes[b].p/d.Height;
                var w=nodes[c].p/d.Height;
                double old=Footprint(u,v,w)*(u.z+v.z+w.z);
                u+=change[a];v+=change[b];w+=change[c];
                double weight=Footprint(u,v,w);
                error[id]+=weight*(u.z+v.z+w.z)-old;
                area[id]+=weight*(reserve[a]+reserve[b]+reserve[c]);
            }
            for(int k=0;k<nodes.Count;k++){
                int id=zone[k];
                if(id==0 || System.Math.Abs(area[id])<1e-10)continue;
                var v=nodes[k];
                change[k].z-=reserve[k]*(float)(error[id]/area[id]);
                // The arm-up shape already lifts this tissue. Ease out
                // the transfer with shoulder elevation so the lower rim
                // stays on the rib cage and follows its raised normals.
                if(id<=2)raised[k]-=d.Height*change[k];
                v.p+=d.Height*change[k];
                nodes[k]=v;
            }

            static double Footprint(Vector3 a,Vector3 b,Vector3 c)
                =>(double)(b.x-a.x)*(c.y-a.y)-(double)(b.y-a.y)*(c.x-a.x);
        }

        static void BustTransfer(Vector3 p,float full,float gain,out Vector3 move,out float reserve)
        {
            float x=Mathf.Abs(p.x),y=p.y,z=p.z;
            float weight=gain*Smooth(.010f,.031f,x)*Smooth(.106f,.085f,x)
                *Smooth(.039f,.061f,z)*Smooth(.665f,.687f,y)*Smooth(.780f,.753f,y);
            // Move the leading pole upwards in the lighter build. For a
            // fuller breast move tissue from the point into the lower root.
            float lip=Bell(y-.706f,.010f)*Bell(z-.069f,.009f);
            float pole=Bell(x-.077f,.029f)*Bell(y-.700f,.017f);
            float rim=Bell(y-.690f,.023f)*Bell(z-.073f,.021f);
            float side=Smooth(.049f,.079f,x);
            float root=Bell(y-.681f,.0165f)*Bell(z-.076f,.0155f);
            float tip=Bell(y-.700f,.020f)*Smooth(.086f,.104f,z);
            float dx=full*side*(.00498f*Bell(z-.058f,.016f)*Bell(y-.690f,.025f)
                -.00250f*Bell(y-.690f,.0215f)-.00320f*Bell(y-.730f,.020f)
                -.00038f*pole-.00109f*Bell(y-.678f,.0118f));
            float dy=Mathf.Lerp(.00946f*Bell(y-.720f,.048f)+.00204f*lip+.00161f*Smooth(.064f,.080f,z),
                .00053f*rim+.00121f*pole-.00236f*Smooth(.066f,.094f,z)*Bell(y-.700f,.034f),full);
            float dz=Mathf.Lerp(-.00168f*Bell(y-.740f,.022f)-.00317f*Bell(y-.710f,.0135f)
                -.00208f*Bell(y-.728f,.014f)-.00230f*lip,
                .00423f*Bell(y-.730f,.021f)+.00100f*rim+.00017f*pole-.00518f*tip+.00251f*root
                +.00435f*Bell(y-.700f,.014f)*Smooth(.077f,.099f,z)*Smooth(.05f,.078f,x),full);
            move=weight*new Vector3(Mathf.Sign(p.x)*dx,dy,dz);
            reserve=weight*Bell(x-.051f,.041f)*Bell(y-.722f,.042f);
        }

        static void SeatTransfer(Vector3 p,float gain,out Vector3 move,out float reserve)
        {
            float x=Mathf.Abs(p.x),y=p.y;
            float weight=gain*Smooth(.006f,.028f,x)*Smooth(.105f,.077f,x)
                *Smooth(-.010f,-.033f,p.z)*Smooth(.391f,.425f,y)*Smooth(.610f,.581f,y);
            float outer=Smooth(.050f,.073f,x);
            float lip=Bell(y-.446f,.019f);
            float thigh=Bell(y-.464f,.024f);
            // Fill the outer notch, keeping the fold under the medial
            // mass. Carry the crown towards the lumbar transition.
            float dx=.00027f*outer*lip;
            float dy=.00081f*thigh+.00017f*Bell(y-.530f,.025f)-.00244f*Bell(y-.563f,.019f);
            float dz=(1-outer)*(.00298f*thigh+.00300f*Bell(y-.438f,.016f))-.00256f*lip*outer
                -.00272f*Bell(y-.490f,.016f)-.00190f*Bell(y-.515f,.016f)-.00111f*Bell(y-.532f,.015f)
                -.00116f*Bell(y-.550f,.014f)-.00236f*Bell(y-.571f,.017f)
                -.00162f*Bell(y-.444f,.0142f)*Bell(x-.0575f,.0117f)
                -.00115f*Bell(y-.467f,.0157f)*Bell(x-.059f,.012f)
                +.00362f*Bell(y-.488f,.0145f)*Bell(x-.039f,.017f);
            move=weight*new Vector3(Mathf.Sign(p.x)*dx,dy,dz);
            reserve=weight*(.14f+outer)*Bell(y-.510f,.052f);
        }

        // Work on the arm-up shape in its posed frame. The hollow lies
        // between the pectoral and latissimus insertions. Store its local
        // occlusion with the shape to fade it with the same arm's weight.
        Vector3 LiftedYoke(Vector3 p,out float shade)
        {
            shade=0;
            float h=d.Height,x=Mathf.Abs(p.x)/h,y=p.y/h,z=p.z/h;
            if(x<.036f || x>.144f || y<.775f || y>.891f)return Vector3.zero;
            float dx=x-(rig.Bind[8].x/h-.005f),dy=y-(rig.ShoulderY+ShoulderLift(rig))/h;
            // Rise smoothly from the cervical hollow to the deltoid.
            float crest=Smooth(.039f,.063f,x)*Smooth(.096f-.012f*d.Sex,.078f-.013f*d.Sex,x)
                *Smooth(-.003f,.012f,dy)*Smooth(.054f,.033f,dy)
                *Smooth(.022f,.001f,z);
            float rise=(.0044f+.0053f*(1-.85f*d.Sex)*Bell(x-.079f,.012f))*crest;
            // Feather the lateral edge of the clavicular rise.
            if(d.Sex<1){
                rise-=.0018f*(1-d.Sex)*crest*Bell(x-.079f,.009f);
                float bridge=Bell(x-.084f,.017f)*Bell(dy-.020f,.016f)*Bell(z,.027f);
                rise+=.0041f*(1-d.Sex)*bridge*Smooth(.001f,.012f,dy)*Smooth(.052f,.032f,dy);
            }
            float window=Smooth(.075f,.087f,x)*Smooth(.135f,.117f,x)
                *Smooth(-.054f,-.040f,dy)*Smooth(.009f,-.008f,dy);
            // Along and across the oblique groove, relative to the socket.
            float v=dy+.021f,u=dx+.0095f-.50f*v;
            float floor=(1-.54f*d.Sex)*Bell(v,.016f)*Smooth(-.018f,.005f,dx)*Bell(z+.007f,.027f)*window;
            float wall=Bell(v,.020f)*window;
            float groove=Bell(u,.0088f);
            float front=Smooth(-.005f,.027f,z);
            float rear=Smooth(-.003f,-.037f,z);
            // Pull the floor in and up, retaining the lips on either side.
            float drape=front*(.005f*Bell(u+.012f,.010f)+.005f*Bell(u-.013f,.010f)-.018f*groove
                -.009f*d.Sex*Bell(u,.012f)*Smooth(.078f,.085f,x))
                -rear*(.0035f*Bell(u+.015f,.012f)-.009f*groove);
            // The raised latissimus forms a short rear lip below the arm.
            // Pull in the side wall of the socket separately from the front.
            float socket=Smooth(-.040f,-.028f,dy);
            float side=Bell(z+.020f,.023f)*window*socket;
            float notch=side*Bell(dx-.007f,.021f)*Bell(v,.020f);
            float lip=side*Bell(dx,.020f)*Bell(v+.018f,.012f);
            float lateral=(.0046f+.0038f*d.Sex)*notch-.0022f*lip;
            drape-=(.0034f-.0015f*d.Sex)*front*groove*socket;
            float occlusion=Mathf.Lerp(.95f*Bell(u,.0105f)+.026f,
                1.025f*Bell(u,.012f)+.034f,socket);
            // Fade the shadow across the anterior fold without
            // changing the depth of the socket or its silhouette.
            float fade=Smooth(.003f,.013f,Mathf.Abs(u))*Smooth(-.016f,.010f,z);
            shade=wall*occlusion*Bell(z-.012f,.053f)*(1-d.Sex*socket*(.07f+.26f*fade));
            return h*new Vector3(-Mathf.Sign(p.x)*(.007f*floor+lateral),rise+.0065f*floor+.0040f*notch,wall*drape);
        }

        enum Swing { Hang, Raise, Reach }

        // Linear blending compresses the upper arm against the thorax.
        // Fair the short edges of the axilla in three reference poses
        // and invert the same two-bone matrix for positions and normals.
        Vector3[] RelaxShoulder(Vector3[] delta,Swing pose,float capLoad=0)
        {
            int count=nodes.Count;
            var posed=new Vector3[count];
            var inverse=new Vector2[count];
            var zone=new float[count];
            var sum=new Vector3[count];
            var degree=new int[count];
            bool up=pose==Swing.Raise,reach=pose==Swing.Reach;
            var rotation=reach?Quaternion.Euler(-90,-4,10)*Quaternion.Euler(0,0,-90)
                :Quaternion.AngleAxis(up?46:-89,Vector3.forward);
            rotation.ToAngleAxis(out float angle,out var axis);
            float cos=Mathf.Cos(angle*Mathf.Deg2Rad),sin=Mathf.Sin(angle*Mathf.Deg2Rad);
            // The weighted rotation leaves the component along the axis
            // unchanged. In its perpendicular plane the two coefficients
            // (c,s) invert to (c,-s)/(c*c+s*s). Mirror in the sagittal plane.
            Vector3 Rotate(Vector3 p,Vector2 a,bool left)
            {
                if(left)p.x=-p.x;
                var along=axis*Vector3.Dot(p,axis);
                var q=along+a.x*(p-along)+a.y*Vector3.Cross(axis,p);
                if(left)q.x=-q.x;
                return q;
            }
            Vector3 Unpose(int i,Vector3 p)=>Rotate(p,inverse[i],nodes[i].p.x<0);
            for(int k=0;k<count;k++){
                var v=nodes[k];
                var p=v.p;
                if(p.y<rig.ShoulderY-.22f*d.Height || Mathf.Abs(p.x)>.26f*d.Height)continue;
                float w=Figure.ArmShare(v.weight);
                bool l=p.x<0;
                var pivot=rig.Bind[l?5:8];
                var turn=new Vector2(Mathf.Lerp(1,cos,w),w*sin);
                inverse[k]=new Vector2(turn.x,-turn.y)/turn.sqrMagnitude;
                var shift=up?new Vector3((l?1:-1)*.005f*d.Height,ShoulderLift(rig),0):Vector3.zero;
                posed[k]=pivot+Rotate(p+delta[k]-pivot,turn,l)+w*shift;
                float x=Mathf.Abs(p.x)/d.Height,y=(p.y-pivot.y)/d.Height;
                if(v.source<0 && v.part!=Region.Neck && v.part!=Region.Head)
                    zone[k]=reach?Smooth(.014f,.062f,x)*Smooth(.224f,.154f,x)*Smooth(-.096f,-.039f,y)*Smooth(.061f,.035f,y)
                        :up?Smooth(.021f,.061f,x)*Smooth(.222f,.136f,x)*Smooth(-.126f,-.059f,y)*Smooth(.061f,.035f,y)
                        :Smooth(.041f,.09f,x)*Smooth(.204f,.148f,x)*Smooth(-.104f,-.057f,y)*Mathf.Lerp(.98f,.26f,Smooth(-.026f,.022f,y))*Smooth(.061f,.037f,y);
                if(up)
                    zone[k]*=1-.85f*Smooth(.018f,.046f,p.z/d.Height)*Smooth(.076f,.040f,x)*Smooth(-.004f,-.048f,y);
                float breast=ChestPatch(p.y/d.Height,p.z/d.Height,w);
                if(!reach && zone[k]>0 && breast>0){
                    float donor=up?Smooth(.024f,.074f,x)*Smooth(.19f,.131f,x)*Smooth(-.126f,-.059f,y)*Smooth(.061f,.035f,y)
                        :Smooth(.048f,.094f,x)*Smooth(.18f,.134f,x)*Smooth(-.089f,-.04f,y)*Smooth(.009f,-.019f,y);
                    zone[k]=Mathf.Lerp(zone[k],donor*(up?12f/14:8f/12),breast);
                }
            }
            var links=new System.Collections.Generic.List<(int,int,int)>();
            void Link(int i,int j,int k){
                if(zone[i]<=0)return;
                links.Add((i,j,k));degree[i]+=2;
            }
            foreach(var f in skin){
                Link(f.a,f.b,f.c);Link(f.b,f.c,f.a);Link(f.c,f.a,f.b);
            }
            var active=new System.Collections.Generic.List<int>();
            for(int i=0;i<count;i++)if(degree[i]>0)active.Add(i);
            var start=(Vector3[])posed.Clone();
            for(int pass=0;pass<(reach?20:up?14:12);pass++){
                foreach(int i in active)sum[i]=Vector3.zero;
                foreach(var (i,j,k) in links)sum[i]+=posed[j]+posed[k];
                foreach(int i in active)
                    posed[i]=Vector3.Lerp(posed[i],sum[i]/degree[i],zone[i]*.51f);
            }
            foreach(int i in active)
                delta[i]+=Unpose(i,posed[i]-start[i]);
            if(pose==Swing.Hang){
                // Taper the inferior angle into the ribs, keeping the arm
                // and the spine out of this adjustment after relaxation.
                if(d.Sex>0)foreach(int i in active){
                    var p=posed[i]/d.Height;
                    float x=Mathf.Abs(p.x);
                    float span=Smooth(.036f,.061f,x)*Smooth(.091f,.076f,x);
                    float back=Smooth(-.028f,-.040f,p.z)*Smooth(.34f,.12f,Figure.ArmShare(nodes[i].weight));
                    float tilt=p.y-.720f-.19f*(x-.06f);
                    float slope=Bell(tilt,.016f)-.30f*Bell(tilt-.026f,.016f);
                    float depth=.0047f*d.Height*d.Sex*back*span*slope*Smooth(.05f,.032f,Mathf.Abs(tilt));
                    delta[i]+=Unpose(i,new Vector3(-Mathf.Sign(p.x)*depth*.78f,0,depth));
                }
                return null;
            }
            if(up && d.Sex>0)KeepAreola(delta,posed);
            if(up){
                System.Array.Copy(posed,start,count);
                float stocky=(1-d.Sex)*Smooth(24f,27.5f,d.Mass/(d.Height*d.Height));
                raisedCavity=zone;
                System.Array.Clear(raisedCavity,0,count);
                foreach(int i in active){
                    var move=LiftedYoke(posed[i],out raisedCavity[i]);
                    // Carry the raised socket in along the slope in its
                    // posed frame. Keep the hollow under the arm intact.
                    if(capLoad>0){
                        var p=posed[i]/d.Height;
                        float x=Mathf.Abs(p.x);
                        float arc=Smooth(.036f,.097f,x)*Smooth(.166f,.122f,x)
                            *Smooth(.794f,.832f,p.y)*Smooth(.909f,.872f,p.y);
                        move.x-=Mathf.Sign(p.x)*.0045f*d.Height*arc*capLoad;
                    }
                    if(stocky>0){
                        // Carry the slope of the trapezius into the elevated
                        // deltoid. Work across the ridge in the raised pose.
                        var q=(posed[i]+move)/d.Height;
                        float x=Mathf.Abs(q.x);
                        float top=Smooth(.838f,.851f,q.y)*Smooth(.883f,.866f,q.y)
                            *Smooth(.037f,.013f,Mathf.Abs(q.z))*Smooth(.054f,.062f,x)*Smooth(.096f,.083f,x);
                        float roll=.0009f*Bell(x-.079f,.009f)-.00135f*Bell(x-.0665f,.0075f);
                        move.y+=d.Height*stocky*top*roll;
                    }
                    posed[i]+=move;
                    delta[i]+=Unpose(i,move);
                }
            }
            // Bring the medial trapezius up with the elevated arm. The
            // upper neck and seam remain stationary. End the rise before
            // the compressed joint so the deltoid keeps its own tangent.
            if(up && d.Sex<1){
                float lift=(1-d.Sex)*d.Height*.004f;
                for(int i=0;i<count;i++){
                    var p=nodes[i].p/d.Height;
                    float x=Mathf.Abs(p.x);
                    if(nodes[i].source>=0 || x<=.030f || x>=.074f || p.y<.794f || p.y>.858f)continue;
                    float rise=Smooth(.030f,.046f,x)*Bell(x-.046f,.0105f)*Smooth(.074f,.066f,x)
                        *Smooth(.794f,.836f,p.y)*Smooth(.858f,.844f,p.y)
                        *Smooth(.044f,.015f,Mathf.Abs(p.z));
                    var move=Vector3.up*(lift*rise);
                    posed[i]+=move;
                    delta[i]+=Unpose(i,move);
                }
            }
            // Light the finished breast in each pose. Its native MakeHuman CC0
            // morph delta is applied after relaxation, outside the shoulder solver.
            if(nativeBreast!=null){
                for(int i=0;i<count;i++){
                    var move=nativeBreast[i];
                    if(move.sqrMagnitude==0)continue;
                    posed[i]+=move;
                    if(up)start[i]+=move;
                }
            }
            var normals=new Vector3[count];
            System.Array.Clear(sum,0,count);
            foreach(var f in skin){
                var n=Vector3.Cross(posed[f.b]-posed[f.a],posed[f.c]-posed[f.a]);
                // Preserve the original normal on the stationary side of
                // the patch. A triangle can straddle the edge of the fold.
                if(up){
                    bool a=posed[f.a].Equals(start[f.a]),b=posed[f.b].Equals(start[f.b]),c=posed[f.c].Equals(start[f.c]);
                    if(a!=b || b!=c){
                        var old=Vector3.Cross(start[f.b]-start[f.a],start[f.c]-start[f.a]);
                        sum[f.a]+=a?old:n;sum[f.b]+=b?old:n;sum[f.c]+=c?old:n;
                        continue;
                    }
                }
                sum[f.a]+=n;sum[f.b]+=n;sum[f.c]+=n;
            }
            for(int i=0;i<count;i++){
                if(delta[i].sqrMagnitude<=1e-12f)continue;
                var normal=sum[i];
                if(up && d.Sex>0){
                    // Preserve the lower breast contour while easing its
                    // change of tangent where it joins the rib cage.
                    var p=nodes[i].p/d.Height;
                    float rim=Smooth(.019f,.045f,p.z)*Bell(p.y-.705f,.017f)
                        *Smooth(.018f,.042f,Mathf.Abs(p.x))*Smooth(.083f,.064f,Mathf.Abs(p.x));
                    normal.y*=1-.79f*d.Sex*rim*Smooth(-.14f,-.55f,normal.normalized.y);
                }
                normals[i]=Unpose(i,normal).normalized;
            }
            return normals;
        }
    }
}
