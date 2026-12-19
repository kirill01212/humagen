using UnityEngine;

namespace PapaNov.Humagen
{
    public sealed partial class Figure : System.IDisposable
    {
        static J Shoulder(int side) => side < 0 ? J.ShoulderL : J.ShoulderR;
        static J Hip(int side) => side < 0 ? J.HipL : J.HipR;
        static J Wrist(int side) => side < 0 ? J.WristL : J.WristR;
        static J Ankle(int side) => side < 0 ? J.AnkleL : J.AnkleR;

        // Bend the digits on the same local axes as the relaxed hand morph.
        void Curl(int side, float amount)
        {
            var first = (int)(side < 0 ? J.FingersL : J.FingersR);
            joint[first].localRotation = Quaternion.AngleAxis(-side * amount * 74, Vector3.forward);
            joint[first+1].localRotation = Quaternion.AngleAxis(-side * amount * 81, Vector3.forward);
        }

        /// <summary>Refit in a standing pose, from relaxed arms (0) to overhead (1).</summary>
        public void Pose(float armLift = 0)
        {
            PreparePose(armLift);
            FitDrape();
            FinishPose();
        }

        void PreparePose(float armLift)
        {
            for (int i = 0; i < joint.Length; i++)
            {
                joint[i].localPosition = Rig.Bind[i] - (Parent[i] < 0 ? Vector3.zero : Rig.Bind[Parent[i]]);
                joint[i].localRotation = Quaternion.identity;
            }
            // A narrow shoulder leaves less room for a padded sleeve between
            // the flank and the wrist, and for the cuff alongside the ear.
            bool jacket = Kit.outfit.Has(Slot.Jacket);
            float narrow = jacket ? Smooth(.204f,.172f,Rig.Dims.Shoulders/Rig.Dims.Height) : 0;
            float rest = jacket ? 15 + 5*narrow : 9;
            // A narrow girdle over a broad waist needs room for the
            // inside of the jersey sleeve at rest, even without a jacket.
            foreach (var piece in Kit.outfit.items)
                if (piece.id == "thermal-base")
                    rest = Mathf.Max(rest, 9 + 10*Smooth(2.16f,2.78f,Rig.Dims.Waist/Rig.Dims.Shoulders));
            if (jacket && Kit.outfit.Has(Slot.Armor))
                rest = Mathf.Max(rest, 15 + 7*Smooth(2.03f,2.52f,Rig.Dims.Waist/Rig.Dims.Shoulders));
            float elevation = Mathf.Lerp(rest,158 - 11*narrow,armLift);
            for (int side = -1; side <= 1; side += 2)
            {
                int arm = (int)Shoulder(side);
                float lift = elevation * Mathf.Deg2Rad;
                var direction = new Vector3(side * Mathf.Sin(lift), -Mathf.Cos(lift), .02f).normalized;
                var upper = (Rig.Bind[arm+1] - Rig.Bind[arm]).normalized;
                var lower = (Rig.Bind[arm+2] - Rig.Bind[arm+1]).normalized;
                joint[arm].localRotation = Quaternion.AngleAxis(-side * 20, direction)
                    * Quaternion.FromToRotation(upper, direction);
                joint[arm+1].localRotation = Quaternion.AngleAxis(-10, Vector3.Cross(Vector3.forward, upper));
                joint[arm+2].localRotation = Quaternion.AngleAxis(-side * 40, lower)
                    * Quaternion.Euler(5, 0, side * 10);
                joint[(int)J.FingersL + (side + 1)].localRotation = Quaternion.Euler(-side * 16, 0, 0);
                joint[(int)J.TipsL + (side + 1)].localRotation = Quaternion.Euler(-side * 14, 0, 0);
                joint[(int)Hip(side)].localRotation = Quaternion.Euler(0, side * 4, side * 3);
                joint[(int)Ankle(side)].localRotation = Quaternion.Euler(0, side * 8, -side * 3);
            }
            FitOutfit(1f / 60);
        }

        void FinishPose()
        {
            if (vest && vest.enabled) FitVest();
            AdvanceFace(0);
        }

        public void AnimateFace(float seconds) => AdvanceFace(Mathf.Clamp(seconds, 0, .1f));
    }
}
