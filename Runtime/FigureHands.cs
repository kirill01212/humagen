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
        readonly FingerPose[,] handTransStart = new FingerPose[2, 5];
        readonly HandPosePreset[] handTransTarget = new HandPosePreset[2];
        readonly float[] handTransT = new float[2];
        readonly float[] handTransDur = new float[2];
        readonly bool[] handTransActive = new bool[2];
        readonly FingerPose[,] handOverride = new FingerPose[2, 5];
        readonly bool[,] handOverrideOn = new bool[2, 5];
        float handIdleTime;
        static readonly float[] FingerFlexTiltDeg = { 0f, 2f, -2f, -9f, -14f };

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

        static FingerPose PresetPose(HandPosePreset preset,int finger)
        {
            switch(preset){
                case HandPosePreset.Fist:
                    switch(finger){
                        case 0: return new FingerPose(22f, 26f, 20f, -8f, 16f);
                        case 1: return new FingerPose(76f, 84f, 32f, -2f, 0f);
                        case 2: return new FingerPose(78f, 86f, 34f, 0f, 0f);
                        case 3: return new FingerPose(80f, 86f, 36f, 1f, 0f);
                        default: return new FingerPose(80f, 84f, 36f, 2f, 0f);
                    }
                case HandPosePreset.Grip:
                    switch(finger){
                        case 0: return new FingerPose(12f, 18f, 16f, 2f, 16f);
                        case 1: return new FingerPose(36f, 52f, 36f, -1f, 0f);
                        case 2: return new FingerPose(42f, 56f, 38f, 0f, 0f);
                        case 3: return new FingerPose(44f, 58f, 38f, 1f, 0f);
                        default: return new FingerPose(38f, 50f, 34f, 2f, 0f);
                    }
                case HandPosePreset.Point:
                    switch(finger){
                        case 0: return new FingerPose(16f, 26f, 20f, -4f, 14f);
                        case 1: return new FingerPose(2f, 4f, 2f, -1.5f, 0f);
                        case 2: return new FingerPose(78f, 86f, 34f, 0f, 0f);
                        case 3: return new FingerPose(80f, 86f, 36f, 1f, 0f);
                        default: return new FingerPose(80f, 84f, 36f, 2f, 0f);
                    }
                default:
                    switch(finger){
                        case 0: return new FingerPose(2f,7f,6f,0f,0f);
                        case 1: return new FingerPose(11f,15f,9f,-3.5f,0f);
                        case 2: return new FingerPose(15f,20f,11f,0f,0f);
                        case 3: return new FingerPose(19f,23f,12f,2f,0f);
                        default: return new FingerPose(22f,26f,14f,5f,0f);
                    }
            }
        }

        public HandPosePreset GetHandPose(HandSide side)
        {
            return handPreset[(int)side];
        }

        public void SetHandPose(HandSide side,HandPosePreset preset,float blend = 1f)
        {
            int s = (int)side;
            handTransActive[s] = false;
            if(blend >= 1f)
            {
                for(int f = 0; f < 5; f++)
                    handBase[s,f] = PresetPose(preset,f);
            }
            else
            {
                float u = Mathf.Clamp01(blend);
                for(int f = 0; f < 5; f++)
                    handBase[s,f] = FingerPose.Lerp(PresetPose(HandPosePreset.Relaxed,f),PresetPose(preset,f),u);
            }
            handPreset[s] = preset;
            ApplyHandPose(side);
        }

        public void SetHandPose(HandSide side,HandPosePreset from,HandPosePreset to,float t)
        {
            int s = (int)side;
            handTransActive[s] = false;
            float u = Mathf.Clamp01(t);
            for(int f = 0; f < 5; f++)
                handBase[s,f] = FingerPose.Lerp(PresetPose(from,f),PresetPose(to,f),u);
            handPreset[s] = to;
            ApplyHandPose(side);
        }

        public void TransitionHandPose(HandSide side,HandPosePreset target,float duration = 0.25f)
        {
            int s = (int)side;
            if(duration <= 0f)
            {
                handTransActive[s] = false;
                for(int f = 0; f < 5; f++)
                    handBase[s,f] = PresetPose(target,f);
                handPreset[s] = target;
                ApplyHandPose(side);
                return;
            }
            for(int f = 0; f < 5; f++)
                handTransStart[s,f] = handBase[s,f];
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
            handTransActive[s] = false;
            for(int f = 0; f < 5; f++)
            {
                handBase[s,f] = PresetPose(HandPosePreset.Relaxed,f);
                handOverrideOn[s,f] = false;
            }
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
            float dt = deltaTime < 0f ? 0f : deltaTime;
            for(int s = 0; s < 2; s++)
            {
                if(handTransActive[s])
                {
                    handTransT[s] += dt / handTransDur[s];
                    if(handTransT[s] >= 1f)
                    {
                        for(int f = 0; f < 5; f++)
                            handBase[s,f] = PresetPose(handTransTarget[s],f);
                        handPreset[s] = handTransTarget[s];
                        handTransActive[s] = false;
                    }
                    else
                    {
                        float t = handTransT[s];
                        float u = t * t * (3f - 2f * t);
                        for(int f = 0; f < 5; f++)
                            handBase[s,f] = FingerPose.Lerp(handTransStart[s,f],PresetPose(handTransTarget[s],f),u);
                    }
                }
            }
            if(HandIdleMotion)handIdleTime += dt;
            ApplyHandPose(HandSide.Left);
            ApplyHandPose(HandSide.Right);
        }

        internal void ApplyHandPose(HandSide side)
        {
            if(root == null)return;
            int s = (int)side;
            float sideSign = side == HandSide.Left ? -1f : 1f;
            for(int f = 0; f < 5; f++)
            {
                FingerPose pose = handOverrideOn[s,f] ? handOverride[s,f] : handBase[s,f];
                float prox = pose.proximal, inter = pose.intermediate, dist = pose.distal;
                if(HandIdleMotion)
                {
                    float phase = handIdleTime * .9f + f * .7f + s * 1.3f;
                    prox += Mathf.Sin(phase) * 1.3f;
                    inter += Mathf.Sin(phase + .6f) * .9f;
                    dist += Mathf.Sin(phase + 1.1f) * .7f;
                }
                int jointBase = (side == HandSide.Left ? 21 : 36) + f * 3;
                if(f == 0)
                {
                    Vector3 flexAxis = new Vector3(0.876f, -sideSign * 0.315f, sideSign * 0.364f);
                    Vector3 thumbHinge = new Vector3(0.877f, -sideSign * 0.314f, sideSign * 0.363f);
                    Vector3 opposeAxis = new Vector3(-sideSign * 0.43f, -0.70f, 0.56f).normalized;
                    joint[jointBase].localRotation = Quaternion.AngleAxis(-pose.spread, Vector3.right)
                        * Quaternion.AngleAxis(prox, flexAxis)
                        * Quaternion.AngleAxis(-sideSign * pose.twist, opposeAxis);
                    joint[jointBase + 1].localRotation = Quaternion.AngleAxis(inter, thumbHinge);
                    joint[jointBase + 2].localRotation = Quaternion.AngleAxis(dist, thumbHinge);
                }
                else
                {
                    float tiltRad = FingerFlexTiltDeg[f] * Mathf.Deg2Rad;
                    Vector3 flexAxis = new Vector3(0f, Mathf.Sin(tiltRad), Mathf.Cos(tiltRad));
                    joint[jointBase].localRotation = Quaternion.AngleAxis(-sideSign * prox, flexAxis)
                        * Quaternion.AngleAxis(-pose.spread, Vector3.right)
                        * Quaternion.AngleAxis(sideSign * pose.twist, Vector3.down);
                    joint[jointBase + 1].localRotation = Quaternion.AngleAxis(-sideSign * inter, flexAxis);
                    joint[jointBase + 2].localRotation = Quaternion.AngleAxis(-sideSign * dist, flexAxis);
                }
            }
        }
    }
}
