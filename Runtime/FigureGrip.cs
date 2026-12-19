using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        // The HM08 wrist crease to middle fingertip spans 165 mm
        // before grading. Keep individual variation within a small band.
        static float ExtraReach(Dims d)=>Mathf.Clamp(.109f*d.Height/(.165f*d.Hand)-1,.03f,.26f);

        // Free hands use the same axes as the two-bone grip. A flexion
        // supplied about X would otherwise shear the fingers across the palm.
        void ShapeHands()
        {
            for(int i=0;i<2;i++){
                int k=(int)J.FingersL+2*i;
                var r=joint[k].localRotation;
                {
                    int s=i==0?-1:1;
                    float angle=Quaternion.Angle(r,Quaternion.identity);
                    // A transverse curl is a pose request, not a splay.
                    // Preserve authored grips around the local flexion axis.
                    var wrist=joint[(int)Wrist(s)];
                    var chest=joint[(int)J.Chest];
                    float elevation=Vector3.Dot(chest.up,wrist.position-chest.position)/Rig.Dims.Height;
                    float raised=Smooth(.10f,.20f,elevation);
                    float facing=Smooth(.40f,.90f,Mathf.Abs(Vector3.Dot(wrist.right,chest.forward)));
                    float loose=Mathf.Lerp(.28f,.12f,facing);
                    float rear=Smooth(-.014f,-.060f,Vector3.Dot(chest.forward,wrist.position-chest.position)/Rig.Dims.Height);
                    loose+=rear*.094f;
                    if(Mathf.Abs(r.x)>.0001f && Mathf.Abs(r.x)>Mathf.Abs(r.z)){
                        float carry=Smooth(19,26,angle)*raised;
                        Curl(s,Mathf.Lerp(.305f-.065f*raised,.31f+.06f*Smooth(30,50,angle),carry));
                    }
                    else if(angle<74*loose)Curl(s,loose);
                    r=joint[k].localRotation;
                }
                float grip=Mathf.Clamp01(Quaternion.Angle(r,Quaternion.identity)/74f);
                SetShape(i==0?"Left grip":"Right grip",grip*100);
                // Rotating about a pivot displaced by d adds (I-R)d.
                // Match the two pivots to the longer fingers without
                // changing bind transforms, skin weights or a closed grip.
                float extra=ExtraReach(Rig.Dims)*Mathf.Clamp01(4*(1-grip));
                for(int m=k;m<=k+1;m++){
                    int parent=m==k?(int)Wrist(i==0?-1:1):k;
                    var span=Rig.Bind[m]-Rig.Bind[parent];
                    joint[m].localPosition=span+extra*(span-joint[m].localRotation*span);
                }
            }
        }

        // Resolve the hands after the elbow volumes and the carrying angle.
        void RestWrists()
        {
            var a=joint[(int)J.WristL].position;
            var b=joint[(int)J.WristR].position;
            var mid=joint[0].InverseTransformPoint((a+b)*.5f)/Rig.Dims.Height;
            float clasp=Smooth(.085f,.033f,(a-b).magnitude/Rig.Dims.Height)
                *Smooth(-.025f,-.056f,mid.z)*Smooth(.145f,.085f,mid.y);
            RestWrist(-1,clasp);
            RestWrist(1,clasp);
        }

        // Preserve the elbow and both bone lengths. In a low reach it
        // is the forearm that places the palm near the outer thigh.
        void SupportPalm(Transform wrist,int side,float walking,float seated)
        {
            float weight=Mathf.Max(walking,seated);
            if(weight<=0)return;
            var d=Rig.Dims;
            float load=Smooth(18,28,d.Mass/(d.Height*d.Height));
            float offset=Mathf.Lerp(.53f+.055f*d.Muscle,.54f-.041f*load,d.Sex);
            var aim=Vector3.Lerp(new Vector3(side*.006f,-1,-.01f),
                new Vector3(-side*offset,-1,1.42f),seated);
            var axis=Vector3.Lerp(new Vector3(side*.079f,-1,-.065f),
                new Vector3(-side*.35f,-1,1.14f),seated);
            var palm=new Vector3(-side,-Mathf.Lerp(.08f,.51f,seated),0);
            var target=Quaternion.LookRotation(side*Vector3.Cross(palm,axis),-axis);
            var forearm=wrist.parent;
            var delta=Quaternion.FromToRotation(wrist.position-forearm.position,root.TransformDirection(aim));
            var from=wrist.rotation;
            forearm.rotation=Quaternion.Slerp(Quaternion.identity,delta,weight)*forearm.rotation;
            wrist.rotation=Quaternion.Slerp(from,root.rotation*target,weight);
        }

        void RestWrist(int side,float clasp)
        {
            var wrist=joint[(int)Wrist(side)];
            var along=wrist.position-wrist.parent.position;
            // Limit swing without cancelling pronation.
            var align=Quaternion.FromToRotation(-wrist.up,along);
            float excess=Quaternion.Angle(align,Quaternion.identity)-9;
            if(excess>0)
                wrist.rotation=Quaternion.RotateTowards(Quaternion.identity,align,excess)*wrist.rotation;

            // Relax the palm into the forward swing of the forearm.
            var chest=joint[(int)J.Chest];
            float forward=Vector3.Dot(chest.forward,along.normalized);
            float low=Vector3.Dot(chest.up,wrist.position-chest.position)/Rig.Dims.Height;
            float swing=Smooth(.52f,.87f,forward)*Smooth(-.04f,-.12f,low);
            if(swing>0){
                wrist.rotation=Quaternion.AngleAxis(11*swing,chest.right)*wrist.rotation;
                wrist.rotation=Quaternion.AngleAxis(side*22*swing,wrist.up)*wrist.rotation;
            }

            // In a low, two-handed reach the palms turn towards the
            // knees. Ease this out as the arms rise or the torso extends.
            float ahead=Vector3.Dot(chest.forward,wrist.position-chest.position)/Rig.Dims.Height;
            float reachDown=Smooth(.984f,.929f,Vector3.Dot(chest.up,root.up))
                *Smooth(.10f,.21f,ahead)*Smooth(.045f,-.04f,low);
            if(reachDown>0)wrist.rotation=Quaternion.AngleAxis(-side*34*reachDown,wrist.up)*wrist.rotation;

            // The forward swing turns down only as the opposite leg
            // advances. A folded thigh has a different point of support.
            var thigh=joint[(int)(side<0?J.HipL:J.HipR)];
            var knee=joint[(int)(side<0?J.KneeL:J.KneeR)];
            float stride=Vector3.Dot(knee.position-thigh.position,root.forward)/Rig.Dims.Height;
            float seated=reachDown*Smooth(.125f,.19f,stride);
            float walking=Smooth(-.018f,-.062f,stride)*Smooth(.71f,.86f,forward)
                *Smooth(-.045f,-.092f,low)*Smooth(.10f,.155f,ahead);
            SupportPalm(wrist,side,walking,seated);

            // A hand trailing the hip follows the outside of the thigh.
            float trailing=Smooth(.4f,.07f,Mathf.Abs(forward))*Smooth(-.08f,-.16f,low)
                *Smooth(.76f,.94f,Mathf.Abs(Vector3.Dot(wrist.right,chest.right)));
            if(trailing>0)wrist.rotation=Quaternion.AngleAxis(-side*18*trailing,wrist.up)*wrist.rotation;

            // When pressing overhead, align the palms
            // with the bar by rolling about the metacarpal axis.
            float above=Vector3.Dot(joint[0].up,along.normalized);
            float overhead=Smooth(.17f,.25f,low)*Smooth(.04f,.21f,forward);
            float press=Smooth(.68f,.89f,above);
            if(overhead>0){
                float roll=Mathf.Lerp(23,46,press);
                wrist.rotation=Quaternion.AngleAxis(side*overhead*roll,wrist.up)*wrist.rotation;
                wrist.rotation=Quaternion.AngleAxis(side*overhead*press*10,chest.forward)*wrist.rotation;
            }

            // On the way behind the body, follow the tangent of the back
            // instead of continuing the forearm through the flank or head.
            var pelvis=joint[0];
            float height=Rig.Dims.Height;
            var p=pelvis.InverseTransformPoint(wrist.position)/height;
            float inward=-side*Vector3.Dot(pelvis.right,along.normalized);
            float back=Smooth(.005f,-.019f,p.z)*Smooth(.155f,.124f,Mathf.Abs(p.x))
                *Smooth(.34f,.64f,inward);
            if(back<=0)return;
            float hip=Smooth(.2f,.11f,p.y);
            var turn=new Vector3(0,-side*19,11.5f*(1-hip));
            if(hip>0){
                // Keep the back of the resting hand against the crest,
                // without shifting the elbow or lengthening the forearm.
                float support=hip*(1-clasp);
                var offset=new Vector3(0,0,-.0075f);
                var reach=along+pelvis.TransformDirection(offset)*(height*back*support);
                wrist.position=wrist.parent.position+along.magnitude*reach.normalized;
                turn=Vector3.Lerp(turn,new Vector3(14,-side*20,0),support);
            }
            if(clasp>0){
                // Stagger overlapping wrists behind the waist. The outer
                // hand passes over the inner one. Preserve elbow and reach.
                var offset=new Vector3(0,-side,side-1)*.016f;
                var reach=along+pelvis.TransformDirection(offset)*(height*back*clasp);
                wrist.position=wrist.parent.position+along.magnitude*reach.normalized;
                turn=Vector3.Lerp(turn,new Vector3(0,-side*19,8),clasp);
            }
            wrist.rotation=Quaternion.AngleAxis(back*turn.magnitude,pelvis.TransformDirection(turn))*wrist.rotation;
            if(side>0 && clasp>0){
                // Keep the palm against the opposite forearm as the
                // fingers wrap. The outer wrist remains free to pass.
                float contact=back*clasp;
                var offset=pelvis.TransformDirection(new Vector3(0,.01917f,.00283f));
                var reach=wrist.position-wrist.parent.position+height*contact*offset;
                wrist.position=wrist.parent.position+along.magnitude*reach.normalized;
                var arc=pelvis.TransformDirection(new Vector3(6.27f,19.36f,5.73f));
                wrist.rotation=Quaternion.AngleAxis(contact*arc.magnitude,arc)*wrist.rotation;
            }
            if(side<0 && clasp>0){
                // Set the outer palm obliquely over the inner hand. Allow
                // the curled pads to follow the crossing of the wrists.
                var arc=pelvis.TransformDirection(new Vector3(-10,-15,0));
                float cross=back*clasp;
                wrist.rotation=Quaternion.AngleAxis(33*cross,wrist.up)*wrist.rotation;
                wrist.rotation=Quaternion.AngleAxis(cross*arc.magnitude,arc)*wrist.rotation;
            }
        }

        internal sealed partial class Tailor
        {
            // Across the metacarpals, tapering towards the fingertips.
            Vector3 FreeHandOffset(Vector3 q,Vector3 p)
            {
                if(q.y>=.855f)return Vector3.zero;
                var d=rig.Dims;
                float z=p.z;
                float side=Mathf.Sign(q.x);
                var shoulder=rig.Bind[(int)Shoulder(side<0?-1:1)];
                float wrist=Mathf.Abs(shoulder.x)+shoulder.y-rig.Bind[(int)Wrist(side<0?-1:1)].y;
                float along=Mathf.Max(0,Mathf.Abs(p.x)-wrist);
                // Grade by stature but retain part of the individual hand
                // size. Blend in distal to the cuff, with no seam offset.
                float extra=ExtraReach(d);
                float length=side*along*extra*Smooth(.855f,.822f,q.y);
                float pad=Smooth(.855f,.813f,q.y)*Smooth(.746f,.795f,q.y);
                float palm=z*(.19f+.095f*d.Sex)*pad*(1-.88f*Smooth(.034f,.052f,q.z));
                // Bring the digits together beyond the web without
                // thinning their pads. Follow the four HM08 finger axes.
                palm+=d.Hand*(.0045f+.002f*d.Sex)*Smooth(.04f,.06f,q.z)*Smooth(.851f,.816f,q.y);
                float draw=Smooth(.792f,.737f,q.y)*Smooth(.046f,.036f,q.z);

                float axis=q.z>.018f?.033f:q.z>-.011f?.001f:q.z>-.033f?-.025f:-.039f;
                float tip=q.z>-.033f?Smooth(.766f,.738f,q.y):Smooth(.775f,.761f,q.y);
                float cushion=(q.z-axis)*tip*.23f*rig.Dims.Hand;
                palm+=draw*(cushion-.165f*z);
                // Widen through the metacarpals. Keep the pads full and
                // take width out of the three spaces between the fingers.
                float u=(along+Mathf.Abs(length))/d.Height;
                float lateral=(z+palm)/d.Height;
                float fan=Smooth(.060f,.082f,u);
                float palmGain=(.095f+.095f*d.Sex)*Smooth(.001f,.032f,u);
                float scale=Mathf.Lerp(1.46f,1,d.Sex);
                float s=lateral/scale;
                float index=Mathf.Lerp(.0101f,.0064f,fan);
                float outer=Mathf.Lerp(-.0124f,-.0105f,fan);
                float web=.00545f*Smooth(index-.0035f,index+.0035f,s)
                    -.00295f*Smooth(.00045f,-.0042f,s)
                    -.00475f*Smooth(outer+.0036f,outer-.0036f,s);
                float fingers=(.46f+.285f*d.Sex)*s-web;
                palm+=d.Height*Mathf.Lerp(lateral*palmGain,scale*fingers,fan);
                return new Vector3(length,0,palm);
            }

            // Grip.bytes is generated offline from MakeHuman CC0 data in the
            // same space as the arm bind pose. Handle duplicated UV and
            // smoothing vertices by looking up the common surface node.
            static class Grip
            {
                public static readonly int[] nodes;
                public static readonly Vector3[] offsets;
                static Grip()
                {
                    using var stream=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Humagen/Grip").bytes));
                    nodes=new int[stream.ReadInt32()];
                    for(int i=0;i<nodes.Length;i++)nodes[i]=stream.ReadUInt16();
                    offsets=new Vector3[8*nodes.Length];
                    for(int i=0;i<offsets.Length;i++)
                        offsets[i]=new Vector3(stream.ReadInt16(),stream.ReadInt16(),stream.ReadInt16())*.000001f;
                }
            }

            void Knuckles(Mesh mesh)
            {
                int count=Grip.nodes.Length;
                var ids=new Dictionary<Vector3,int>(count);
                var surface=field.Surface;
                for(int i=0;i<count;i++){
                    int k=surface.lookup[Grip.nodes[i]];
                    ids[surface.nodes[k].pattern]=i;
                }
                var bySide=new[]{new List<(int,int)>(count),new List<(int,int)>(count)};
                for(int i=0;i<anatomy.Count;i++){
                    Vector3 q=anatomy[i];
                    if(q.y<.6f || q.y>.87f || !ids.TryGetValue(q,out int j))continue;
                    bySide[q.x<0?0:1].Add((i,j));
                }
                var d=rig.Dims;
                float scale=1+ExtraReach(d);
                for(int side=0;side<2;side++){
                    Array.Clear(shape,0,shape.Length);
                    for(int f=0;f<4;f++){
                        foreach(var (v,node) in bySide[side]){
                            int j=node+count*f;
                            shape[v]=Vector3.Lerp(Grip.offsets[j],Grip.offsets[j+4*count],d.Sex)*d.Hand;
                            // Take the free-palm breadth back out as the grip closes.
                            int k=surface.lookup[Grip.nodes[node]];
                            var delta=FreeHandOffset(anatomy[v],surface.nodes[k].p);
                            if(f==3)shape[v].x-=delta.x;
                            else {
                                shape[v].x*=scale;
                                shape[v].y*=scale;
                            }
                            shape[v].z-=Smooth(1,4,f+1)*delta.z;
                            if(f==2){
                                // Oppose the thumb as the fingers close. Leave
                                // the calibrated handle contact at 100% intact.
                                var q=anatomy[v];
                                // Crowd the pads along the handle as the fingers
                                // curl, without moving the roots or the thumb.
                                float close=Smooth(.794f,.752f,q.y)*Smooth(.056f,.045f,q.z);
                                float gather=.0042f*Smooth(.009f,.026f,q.z)
                                    -.0032f*Smooth(-.007f,-.021f,q.z);
                                float travel=d.Height*Mathf.Lerp(.65f,.18f,d.Sex);
                                shape[v].z-=travel*close*gather;
                                float pad=Smooth(.028f,.070f,q.z)*Smooth(.216f,.178f,Mathf.Abs(q.x));
                                shape[v]+=new Vector3(-Mathf.Sign(q.x)*.004f,-.008f,-.016f)*(travel*pad);
                            }
                        }
                        mesh.AddBlendShapeFrame(side==0?"Left grip":"Right grip",25*(f+1),shape,null,null);
                    }
                }
            }
        }
    }
}
