using UnityEngine;

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        static float BlinkAt(int seed,float seconds)
        {
            // Four-second cycles use different phases and speeds. The
            // closed plateau is longer than a 30 Hz capture interval.
            int cycle=Mathf.FloorToInt(seconds*.25f);
            int k=unchecked(seed+cycle*73);
            float elapsed=(seconds-4*cycle-.67f-2.36f*Tailor.Grain(k+23))*(.89f+.23f*Tailor.Grain(k+17));
            return Smooth(0,.079f,elapsed)*(1-Smooth(.128f,.265f,elapsed));
        }
        bool resetTail;
        Vector3 headTailLag;
        void AdvanceFace(float dt)
        {
            faceClock+=dt;
            int seed=headData.spec.seed;
            float beat=faceClock*.73f;
            int step=(int)beat;
            float offset=Mathf.Lerp(Tailor.Grain(seed+step*13),Tailor.Grain(seed+step*13+13),Smooth(.91f,1,beat-step))-.5f;
            float x=Smooth(.38f,.55f,faceClock)*(.49f*offset+.009f*Mathf.Sin(7*faceClock));
            if(headData.spec.hair==HairStyle.Ponytail){
                var anchor=-HeadBone.forward*.139f-HeadBone.up*.058f;
                if(resetTail){tail=anchor;velocityTail=Vector3.zero;resetTail=false;}
                int steps=Mathf.Max(1,Mathf.CeilToInt(dt*90));
                for(int i=0;i<steps;i++){
                    velocityTail+=((anchor-tail)*153-13*velocityTail)*(dt/steps);
                    tail+=velocityTail*(dt/steps);
                }
                // Tangential swing is free. Keep the tie from pushing into the skull.
                var swing=tail-anchor;
                var forward=HeadBone.forward;
                swing-=forward*Mathf.Max(0,Vector3.Dot(swing,forward));
                var clampedSwing=Vector3.ClampMagnitude(swing,.035f);
                // headSkin lives in root space, headHair in HeadBone space.
                lag=root.InverseTransformDirection(clampedSwing);
                headTailLag=HeadBone.InverseTransformDirection(clampedSwing);
            }else{lag=Vector3.zero;headTailLag=Vector3.zero;}
            PoseEyes(faceClock,new Vector3(x,.022f*Mathf.Sin(faceClock*1.13f),2));
        }
        Vector3 EyeCentre(int i)=>headData.centres[i]-Bind[(int)J.Head]-Vector3.forward*.0136f;
        void PoseEyes(float seconds,Vector3 aim)
        {
            target=aim;
            blink=BlinkAt(headData.spec.seed,seconds);
            headSkin.SetBlendShapeWeight(0,blink*100);
            for(int i=0;i<2;i++){
                // Inverse of the optical axis construction in Face.shader.
                Vector3 d=target-EyeCentre(i);
                gaze[i*2]=Mathf.Clamp(d.x/(.424f*d.z),-.71f,.71f);
                gaze[i*2+1]=Mathf.Clamp(d.y/(.424f*d.z),-.35f,.29f);
            }
            var right=root.InverseTransformDirection(HeadBone.right);
            var up=root.InverseTransformDirection(HeadBone.up);
            var centre=root.InverseTransformPoint(HeadBone.position);
            void Send(Material m){
                m.SetVector(HeadCentre,centre);m.SetVector(TailOffset,lag);
                m.SetVector(EyeRight,right);m.SetVector(EyeUp,up);
                m.SetVector(Gaze,gaze);
                m.SetVector(EyeMotion,new Vector4((gaze.x+gaze.z)*.5f,(gaze.y+gaze.w)*.5f,blink,0));
            }
            Send(faceMaterial);
            // The rigid hair mesh lives in HeadBone space: no root-space
            // rotation, no second turn of the normals and tangents.
            if(hairMaterial){
                hairMaterial.SetVector(HeadCentre,Vector3.zero);
                hairMaterial.SetVector(TailOffset,headTailLag);
                hairMaterial.SetVector(EyeRight,Vector3.right);
                hairMaterial.SetVector(EyeUp,Vector3.up);
                hairMaterial.SetVector(Gaze,gaze);
                hairMaterial.SetVector(EyeMotion,new Vector4((gaze.x+gaze.z)*.5f,(gaze.y+gaze.w)*.5f,blink,0));
            }
        }
    }
}
