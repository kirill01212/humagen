using UnityEngine;

namespace PapaNov.Humagen
{
    public enum HandSide { Left = 0, Right = 1 }
    public enum FingerId { Thumb = 0, Index = 1, Middle = 2, Ring = 3, Little = 4 }
    public enum HandPosePreset { Relaxed = 0, Fist = 1, Grip = 2, Point = 3 }

    public struct FingerPose
    {
        public float proximal;
        public float intermediate;
        public float distal;
        public float spread;
        public float twist;

        public FingerPose(float proximal, float intermediate, float distal, float spread = 0f, float twist = 0f)
        {
            this.proximal = proximal;
            this.intermediate = intermediate;
            this.distal = distal;
            this.spread = spread;
            this.twist = twist;
        }

        public static FingerPose FromCurl(float curl, float spread = 0f)
        {
            float c = Mathf.Clamp(curl, -0.25f, 1.25f);
            return new FingerPose(c * 80f, c * 92f, c * 58f, spread, 0f);
        }

        public static FingerPose Lerp(FingerPose a, FingerPose b, float t)
        {
            float u = Mathf.Clamp01(t);
            return new FingerPose(
                Mathf.Lerp(a.proximal, b.proximal, u),
                Mathf.Lerp(a.intermediate, b.intermediate, u),
                Mathf.Lerp(a.distal, b.distal, u),
                Mathf.Lerp(a.spread, b.spread, u),
                Mathf.Lerp(a.twist, b.twist, u));
        }
    }

    public sealed partial class Figure
    {
        readonly FingerPose[,] handBase = DefaultBasePoses();
        readonly HandPosePreset[] handPreset = new HandPosePreset[2];
        readonly float[,] handTilt = new float[2,5];
        readonly Quaternion[,] handThumb = new Quaternion[2,3];
        readonly Vector3[] handWeb = new Vector3[2];
        readonly float[] handSeparation = new float[2];
        readonly bool[] handThumbRelaxed = new bool[2];
        readonly bool[] handAtEndpoint = new bool[2];
        readonly HandPosePreset[] handThumbPath = new HandPosePreset[2];
        readonly float[] handThumbRelease = new float[2];
        readonly HandPosePreset[] handTransTarget = new HandPosePreset[2];
        readonly float[] handTransT = new float[2];
        readonly float[] handTransDur = new float[2];
        readonly bool[] handTransActive = new bool[2];
        // A transition between solved gestures is a reversible geometric
        // curve. Keep its original endpoints and phase when it is retargeted
        // to either of them while in flight.
        readonly bool[] handRouteValid = new bool[2];
        readonly bool[] handRouteSourceEndpoint = new bool[2];
        readonly HandPosePreset[] handRouteFrom = new HandPosePreset[2];
        readonly HandPosePreset[] handRouteTo = new HandPosePreset[2];
        readonly float[] handRoutePhase = new float[2];
        readonly float[] handRouteSegmentStart = new float[2];
        readonly float[] handRouteSegmentEnd = new float[2];
        readonly float[] handRouteSegmentSeparation = new float[2];
        readonly bool[] handRoutePending = new bool[2];
        readonly HandPosePreset[] handRoutePendingTarget = new HandPosePreset[2];
        readonly float[] handRoutePendingDuration = new float[2];
        readonly FingerPose[,] handOverride = new FingerPose[2, 5];
        // Do not retain the figure itself in a shared contact model.
        readonly object handCommandOwner=new object();
        readonly bool[,] handOverrideOn = new bool[2, 5];
        float handIdleTime;
        internal static readonly float[] FingerFlexTiltDeg = { 0f, 2f, -2f, -9f, -14f };
        bool handContactReady;
        internal static readonly string[,] HandWebNames = {{"Left fist web","Left point web","Left grip web"},{"Right fist web","Right point web","Right grip web"}};
        internal static readonly string[,] HandBendNames = {{"Left index PIP","Left middle PIP","Left ring PIP","Left little PIP"},{"Right index PIP","Right middle PIP","Right ring PIP","Right little PIP"}};

        /// <summary>Add a gentle idle micro-motion (~1-2 degrees) when true.</summary>
        public bool HandIdleMotion { get; set; }

        static FingerPose[,] DefaultBasePoses()
        {
            var a = new FingerPose[2, 5];
            for (int s = 0; s < 2; s++)
                for (int f = 0; f < 5; f++)
                    a[s,f] = PresetPose(HandPosePreset.Relaxed, f);
            return a;
        }

        internal static FingerPose PresetPose(HandPosePreset preset,int finger)
        {
            switch(preset){
                case HandPosePreset.Fist:
                    switch(finger){
                        case 0: return new FingerPose(26f, 34f, 24f, -6f, 22f);
                        case 1: return new FingerPose(76f, 84f, 32f, -2f, 0f);
                        case 2: return new FingerPose(78f, 86f, 34f, 0f, 0f);
                        case 3: return new FingerPose(80f, 86f, 36f, 1f, 0f);
                        default: return new FingerPose(80f, 84f, 36f, 2f, 0f);
                    }
                case HandPosePreset.Grip:
                    switch(finger){
                        case 0: return new FingerPose(20f, 26f, 18f, -3f, 20f);
                        case 1: return new FingerPose(46f, 64f, 42f, -1.5f, 0f);
                        case 2: return new FingerPose(52f, 68f, 44f, 0f, 0f);
                        case 3: return new FingerPose(54f, 70f, 44f, 1f, 0f);
                        default: return new FingerPose(48f, 62f, 40f, 2f, 0f);
                    }
                case HandPosePreset.Point:
                    switch(finger){
                        case 0: return new FingerPose(22f, 30f, 22f, -7f, 20f);
                        case 1: return new FingerPose(2f, 4f, 2f, -1.5f, 0f);
                        case 2: return new FingerPose(78f, 86f, 34f, 0f, 0f);
                        case 3: return new FingerPose(80f, 86f, 36f, 1f, 0f);
                        default: return new FingerPose(80f, 84f, 36f, 2f, 0f);
                    }
                default:
                    switch(finger){
                        case 0: return new FingerPose(2f, 7f, 6f, 0f, 0f);
                        case 1: return new FingerPose(11f, 15f, 9f, -3.5f, 0f);
                        case 2: return new FingerPose(15f, 20f, 11f, 0f, 0f);
                        case 3: return new FingerPose(19f, 23f, 12f, 2f, 0f);
                        default: return new FingerPose(22f, 26f, 14f, 5f, 0f);
                    }
            }
        }

        public HandPosePreset GetHandPose(HandSide side)
        {
            return handPreset[(int)side];
        }

        public void SetHandPose(HandSide side,HandPosePreset preset,float blend = 1f)
        {
            SetHandPose(side,HandPosePreset.Relaxed,preset,blend);
        }

        public void SetHandPose(HandSide side,HandPosePreset from,HandPosePreset to,float t)
        {
            int s = (int)side;
            EnsureHandContacts();
            handTransActive[s] = false;
            handRouteValid[s] = false;
            handRoutePending[s] = false;
            handMotion[s].Reset();
            var model=Field.HandContact.hands[s];
            var start=model.poses[PresetIndex(from)];
            var target=model.poses[PresetIndex(to)];
            if(t<=0 || from==to)SetSolvedPose(s,start,from);
            else if(t>=1)SetSolvedPose(s,target,to);
            else{
                handMotion[s].curve.Begin(model,from,to);
                handRouteValid[s]=true;
                handRouteSourceEndpoint[s]=true;
                handRouteFrom[s]=from;
                handRouteTo[s]=to;
                handRoutePhase[s]=Mathf.Clamp01(t);
                BlendHand(s,handRoutePhase[s]);
            }
            handAtEndpoint[s]=from==to||t<=0||t>=1;
            handPreset[s] = to;
            ApplyHandPose(side);
        }

        public void TransitionHandPose(HandSide side,HandPosePreset target,float duration = 0.25f)
        {
            int s = (int)side;
            EnsureHandContacts();
            handRoutePending[s]=false;
            handMotion[s].active=false;
            if(duration <= 0f)
            {
                handTransActive[s] = false;
                SetSolvedPose(s,Field.HandContact.hands[s].poses[PresetIndex(target)],target);
                handPreset[s] = target;
                ApplyHandPose(side);
                return;
            }
            if(!handTransActive[s] && handAtEndpoint[s] && handThumbPath[s]==target)return;
            var routeModel=Field.HandContact.hands[s];
            if(handRouteValid[s]&&!handAtEndpoint[s]){
                var from=handRouteFrom[s];var to=handRouteTo[s];
                bool source=handRouteSourceEndpoint[s];
                bool endpoint=target==to||source&&target==from;
                bool safe=endpoint||routeModel.CanRetarget(handCommandOwner,handBase,handTilt,s,handWeb[s],handSeparation[s],
                    handThumbPath[s],handThumbRelease[s],target);
                if(endpoint||!safe){
                    var via=target;
                    float firstDuration=duration;
                    if(!endpoint){
                        // The direct mixed curve has insufficient clearance.
                        // Use the shorter of the known safe endpoint paths.
                        float back=source?routeModel.RouteLength(from,to,handRoutePhase[s],0):float.PositiveInfinity;
                        float forward=routeModel.RouteLength(from,to,handRoutePhase[s],1);
                        float nextBack=source?routeModel.RouteLength(from,target,0,1):float.PositiveInfinity;
                        float nextForward=routeModel.RouteLength(to,target,0,1);
                        bool useBack=back+nextBack<=forward+nextForward;
                        via=useBack?from:to;
                        float first=useBack?back:forward,second=useBack?nextBack:nextForward;
                        float share=Mathf.Clamp(first/Mathf.Max(.00001f,first+second),.02f,.98f);
                        firstDuration=duration*share;
                        handRoutePending[s]=true;
                        handRoutePendingTarget[s]=target;
                        handRoutePendingDuration[s]=duration-firstDuration;
                    }
                    handRouteSegmentStart[s]=handRoutePhase[s];
                    handRouteSegmentEnd[s]=source&&via==from?0f:1f;
                    handRouteSegmentSeparation[s]=handSeparation[s];
                    if(!endpoint)
                        handMotion[s].Plan(routeModel,handRoutePhase[s],handRouteSegmentEnd[s],
                            handSeparation[s],via,target,duration);
                    handTransTarget[s]=via;
                    handTransT[s]=0;
                    handTransDur[s]=firstDuration;
                    handTransActive[s]=true;
                    return;
                }
            }
            handMotion[s].Begin(handRouteValid[s] && !handAtEndpoint[s],handRoutePhase[s],handSeparation[s]);
            handRouteSourceEndpoint[s]=handAtEndpoint[s];
            handRouteValid[s]=true;
            handRouteFrom[s]=handThumbPath[s];
            handRouteTo[s]=target;
            handRoutePhase[s]=0;
            handRouteSegmentStart[s]=0;
            handRouteSegmentEnd[s]=1;
            var curve=handMotion[s].curve;
            curve.from=handThumbPath[s];
            curve.to=target;
            curve.source=handAtEndpoint[s];
            for(int f=0;f<5;f++){
                curve.fingers[f]=handBase[s,f];
                curve.tilt[f]=handTilt[s,f];
            }
            curve.fingers[4].spread+=handSeparation[s];
            curve.separation=handSeparation[s];
            curve.web=handWeb[s];
            curve.release=handThumbRelease[s];
            handTransTarget[s] = target;
            handTransT[s] = 0f;
            handTransDur[s] = duration;
            handTransActive[s] = true;
        }

        public void SetFingerCurl(HandSide side,FingerId finger,float curl,float spread = 0f)
        {
            int s = (int)side;
            int f = (int)finger;
            FingerPose pose;
            if(f == 0)
            {
                float c = Mathf.Clamp(curl,-0.25f,1.25f);
                pose = new FingerPose(c * 32f,c * 48f,c * 38f,spread,c * 16f);
            }
            else
            {
                pose = FingerPose.FromCurl(curl,spread);
            }
            handOverride[s,f] = pose;
            handOverrideOn[s,f] = true;
            ApplyHandPose(side);
        }

        public void SetFingerPose(HandSide side,FingerId finger,FingerPose pose)
        {
            int s = (int)side;
            int f = (int)finger;
            handOverride[s,f] = pose;
            handOverrideOn[s,f] = true;
            ApplyHandPose(side);
        }

        public void ClearFingerOverride(HandSide side,FingerId finger)
        {
            int s = (int)side;
            int f = (int)finger;
            handOverrideOn[s,f] = false;
            ApplyHandPose(side);
        }

        public void ClearFingerOverrides(HandSide side)
        {
            int s = (int)side;
            for(int f = 0; f < 5; f++)
                handOverrideOn[s,f] = false;
            ApplyHandPose(side);
        }

        public void ResetHandPose(HandSide side)
        {
            int s = (int)side;
            EnsureHandContacts();
            handTransActive[s] = false;
            for(int f = 0; f < 5; f++)handOverrideOn[s,f] = false;
            SetSolvedPose(s,Field.HandContact.hands[s].poses[0],HandPosePreset.Relaxed);
            handPreset[s] = HandPosePreset.Relaxed;
            ApplyHandPose(side);
        }

        public void ResetHands()
        {
            ResetHandPose(HandSide.Left);
            ResetHandPose(HandSide.Right);
        }

        public void AnimateHands(float deltaTime)
        {
            EnsureHandContacts();
            float dt = deltaTime < 0f ? 0f : deltaTime;
            for(int s=0;s<2;s++)AdvanceHandTransition(s,dt);
            if(HandIdleMotion)handIdleTime += dt;
            ApplyHandPose(HandSide.Left);
            ApplyHandPose(HandSide.Right);
        }

        void AdvanceHandTransition(int s,float dt)
        {
            if(!handTransActive[s])return;
            var motion=handMotion[s];
            // A manual finger can be supplied between the command and its
            // first tick. Keep that authored interaction on the original
            // split clock. Never change clocks in the middle of a stroke.
            if(motion.active && handTransT[s]==0){
                // Do not commit a return direction on a zero-time sample.
                // A finger override may still select the original route.
                if(dt==0)return;
                for(int f=0;f<5;f++)if(handOverrideOn[s,f])motion.active=false;
            }
            if(motion.active){
                AdvanceCompound(s,dt);
                return;
            }
            handTransT[s]+=dt/handTransDur[s];
            if(handTransT[s]>=1){
                float remaining=(handTransT[s]-1)*handTransDur[s];
                bool pending=handRoutePending[s];
                var next=handRoutePendingTarget[s];
                float duration=handRoutePendingDuration[s];
                SetSolvedPose(s,Field.HandContact.hands[s].poses[PresetIndex(handTransTarget[s])],handTransTarget[s]);
                handPreset[s]=handTransTarget[s];
                handTransActive[s]=false;
                if(pending){
                    TransitionHandPose((HandSide)s,next,duration);
                    AdvanceHandTransition(s,remaining);
                }
                return;
            }
            float t=handTransT[s];
            float u=t*t*(3-2*t);
            SampleHandSegment(s,u);
        }

        void SampleHandSegment(int s,float u)
        {
            handRoutePhase[s]=Mathf.Lerp(handRouteSegmentStart[s],handRouteSegmentEnd[s],u);
            BlendHand(s,handRoutePhase[s]);
            if(handRouteSegmentStart[s]>0||handRouteSegmentEnd[s]<1)
                HandCurve.ReleaseLittle(Field.HandContact.hands[s],u,handRouteSegmentSeparation[s],
                    ref handBase[s,4],ref handSeparation[s]);
        }

        internal static int PresetIndex(HandPosePreset preset)=>(int)preset>=0&&(int)preset<=3?(int)preset:0;

        void EnsureHandContacts()
        {
            if(handContactReady)return;
            var model=Field.HandContact;
            for(int s=0;s<2;s++)SetSolvedPose(s,model.hands[s].poses[0],HandPosePreset.Relaxed);
            handContactReady=true;
        }

        void SetSolvedPose(int s,HandContact.Gesture pose,HandPosePreset preset)
        {
            for(int f=0;f<5;f++){handBase[s,f]=pose.fingers[f];handTilt[s,f]=pose.tilt[f];}
            for(int k=0;k<3;k++)handThumb[s,k]=pose.thumb[k];
            handWeb[s]=pose.web;
            handSeparation[s]=0;
            handThumbRelaxed[s]=PresetIndex(preset)==0;
            handThumbPath[s]=preset;
            handThumbRelease[s]=0;
            handAtEndpoint[s]=true;
            handRouteValid[s]=false;
            handRoutePending[s]=false;
            handMotion[s].Reset();
        }

        void BlendHand(int s,float t)
        {
            if(t<=0 && !handMotion[s].active)return;
            var motion=handMotion[s];
            var pose=motion.sample;
            motion.curve.Sample(Field.HandContact.hands[s],t,pose,out handSeparation[s],
                out handThumbPath[s],out handThumbRelease[s]);
            for(int f=0;f<5;f++){
                handBase[s,f]=pose.fingers[f];
                handTilt[s,f]=pose.tilt[f];
            }
            for(int k=0;k<3;k++)handThumb[s,k]=pose.thumb[k];
            handWeb[s]=pose.web;
            handThumbRelaxed[s]=false;
            handAtEndpoint[s]=false;
        }

        // This rotation path also serves the unmodified explicit pose API.
        internal static Quaternion FingerRotation(float sideSign,int f,FingerPose pose,float tilt,int k)
        {
            if(f==0){
                var flexAxis=new Vector3(.876f,-sideSign*.315f,sideSign*.364f);
                var hinge=new Vector3(.877f,-sideSign*.314f,sideSign*.363f);
                if(k==1)return Quaternion.AngleAxis(pose.intermediate,hinge);
                if(k==2)return Quaternion.AngleAxis(pose.distal,hinge);
                var oppose=new Vector3(-sideSign*.43f,-.70f,.56f).normalized;
                return Quaternion.AngleAxis(-pose.spread,Vector3.right)*Quaternion.AngleAxis(pose.proximal,flexAxis)*Quaternion.AngleAxis(-sideSign*pose.twist,oppose);
            }
            float rad=tilt*Mathf.Deg2Rad;
            var axis=new Vector3(0,Mathf.Sin(rad),Mathf.Cos(rad));
            if(k==1)return Quaternion.AngleAxis(-sideSign*pose.intermediate,axis);
            if(k==2)return Quaternion.AngleAxis(-sideSign*pose.distal,axis);
            return Quaternion.AngleAxis(-sideSign*pose.proximal,axis)*Quaternion.AngleAxis(-pose.spread,Vector3.right)*Quaternion.AngleAxis(sideSign*pose.twist,Vector3.down);
        }

        internal void ApplyHandPose(HandSide side)
        {
            if(root == null)return;
            EnsureHandContacts();
            int s = (int)side;
            float sideSign = side == HandSide.Left ? -1f : 1f;
            float webWeight=1;
            for(int f = 0; f < 5; f++)
            {
                bool manual=handOverrideOn[s,f];
                FingerPose pose = manual ? handOverride[s,f] : handBase[s,f];
                float tilt=manual?FingerFlexTiltDeg[f]:handTilt[s,f];
                if(f==1&&!manual)Field.HandContact.hands[s].SeatIndex(ref pose,ref tilt);
                FingerPose original=pose;
                if(HandIdleMotion)
                {
                    float phase = handIdleTime * .9f + f * .7f + s * 1.3f;
                    pose.proximal += Mathf.Sin(phase) * 1.3f;
                    pose.intermediate += Mathf.Sin(phase + .6f) * .9f;
                    pose.distal += Mathf.Sin(phase + 1.1f) * .7f;
                }
                int jointBase = (side == HandSide.Left ? 21 : 36) + f * 3;
                for(int k=0;k<3;k++){
                    Quaternion rotation;
                    if(f==0&&!manual&&!handThumbRelaxed[s]){
                        var model=Field.HandContact.hands[s];
                        rotation=k==0?handThumb[s,k]:Quaternion.Inverse(handThumb[s,k-1])*handThumb[s,k];
                        rotation=model.Mirror(rotation);
                        if(HandIdleMotion)rotation*=Quaternion.Inverse(FingerRotation(sideSign,f,original,tilt,k))*FingerRotation(sideSign,f,pose,tilt,k);
                    }else rotation=FingerRotation(sideSign,f,pose,tilt,k);
                    joint[jointBase+k].localRotation=rotation;
                }
                if(f>0&&Kit!=null){
                    float neutral=PresetPose(HandPosePreset.Relaxed,f).intermediate;
                    float maximum=!manual&&(f==2||f==3)?100:90;
                    SetShape(HandBendNames[s,f-1],Mathf.Clamp(pose.intermediate-neutral,0,maximum-neutral));
                    if(manual)webWeight=Mathf.Min(webWeight,1-Smooth(5,25,Mathf.Abs(pose.proximal-handBase[s,f].proximal)));
                }
            }
            if(Kit!=null){
                SetShape(HandWebNames[s,0],100*webWeight*handWeb[s].x);
                SetShape(HandWebNames[s,1],100*webWeight*handWeb[s].y);
                SetShape(HandWebNames[s,2],100*webWeight*handWeb[s].z);
                GetArmCorrectives().RememberHandApiPose(s);
            }
        }
    }
}
