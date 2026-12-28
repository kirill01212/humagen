using System;
using UnityEngine;

namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        LateralCurl lateralCurl;
        bool pulling;
        HandPosePreset leftBeforeMotion, rightBeforeMotion;

        // Both cycles own the arm and finger poses. Keep the last selected
        // gestures for the return to a standing pose or a change of wardrobe.
        void BeginArmMotion(float lift)
        {
            Pose(lift);
            leftBeforeMotion = GetHandPose(HandSide.Left);
            rightBeforeMotion = GetHandPose(HandSide.Right);
        }

        void EndArmMotion()
        {
            if (lateralCurl == null && !pulling) return;
            lateralCurl?.Dispose();
            lateralCurl = null;
            pulling = false;
            SetHandPose(HandSide.Left, leftBeforeMotion);
            SetHandPose(HandSide.Right, rightBeforeMotion);
        }

        /// <summary>Sample a palms-up lateral curl. Phase 0 extends the arms,
        /// 0.5 touches the shoulders, 1 returns to extension. First use fits
        /// a private mesh. Sample repeatedly without calling Pose in between.
        /// Pose restores the regular mesh and previous hand presets.</summary>
        public void PoseLateralCurl(float phase)
        {
            if (!float.IsFinite(phase)) throw new ArgumentOutOfRangeException(nameof(phase));
            if (lateralCurl == null)
            {
                BeginArmMotion(.5f);
                lateralCurl = new LateralCurl(this, joint, layers[0]);
            }
            lateralCurl.Apply(phase);
        }

        /// <summary>Sample a procedural wide-grip pull-up. Phase 0 is a hang,
        /// 0.5 the top, 1 the next hang. The pelvis travels under stationary
        /// hands in figure space. The character root stays in place.
        /// Call Pose to return to standing.</summary>
        public void PosePullUp(float phase)
        {
            if (!float.IsFinite(phase)) throw new ArgumentOutOfRangeException(nameof(phase));
            if (!pulling)
            {
                BeginArmMotion(1);
                SetHandPose(HandSide.Left, HandPosePreset.Grip);
                SetHandPose(HandSide.Right, HandPosePreset.Grip);
                pulling = true;
            }

            float t = .5f - .5f * Mathf.Cos(Tau * phase);
            var bind = Rig.Bind;
            float upper = Vector3.Distance(bind[5], bind[6]);
            float lower = Vector3.Distance(bind[6], bind[7]);
            float length = upper + lower;
            float lift = BodySurface.ShoulderLift(Rig);
            float rise = (.86f * length + lift) * t;
            joint[0].localPosition = bind[0] + rise * Vector3.up;
            for (int side = -1; side <= 1; side += 2)
            {
                int a = (int)Shoulder(side);
                var socket = joint[a];
                var elbow = joint[a + 1];
                var hand = joint[a + 2];
                // Start each sample from the same socket. Let the supported
                // shoulder solver finish the slide around the fixed elbow.
                socket.localPosition = bind[a] - bind[(int)J.Chest] + Vector3.up * (lift * (1 - t));
                var target = new Vector3(side * .34f * length, .90f * length + (lift * t - rise), .23f * length);
                float reach = target.magnitude;
                var axis = target / reach;
                float along = (upper * upper - lower * lower + reach * reach) / (2 * reach);
                float outwards = Mathf.Sqrt(Mathf.Max(0, upper * upper - along * along));
                var pole = Vector3.ProjectOnPlane(new Vector3(side, -.7f, -.35f), axis).normalized;
                var arm = along * axis + outwards * pole;
                var forearm = target - arm;
                // Aim the inner elbow towards the bend. Roll the forearm into
                // an overhand grip with the thumb toward the centre of the bar.
                var facing = Vector3.ProjectOnPlane(forearm, arm).normalized;
                var grip = Quaternion.LookRotation(-side * Vector3.right, Vector3.down);
                var turn = Quaternion.LookRotation(facing, -arm);
                socket.localRotation = Quaternion.FromToRotation(turn * elbow.localPosition, arm) * turn;
                elbow.localRotation = Quaternion.Inverse(socket.localRotation)
                    * Quaternion.FromToRotation(grip * hand.localPosition, forearm) * grip;
                hand.localRotation = Quaternion.Inverse(socket.localRotation * elbow.localRotation) * grip;
            }
            SolveSupportedArms();
        }
    }
}
