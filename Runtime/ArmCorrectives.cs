using System;
using UnityEngine;

namespace PapaNov.Humagen
{
    /// <summary>Evaluate the pose-dependent shape weights of a Humagen skeleton.
    /// The serialized data belongs to the rig and can be reused by a saved prefab,
    /// independently of the procedural Figure that created it.</summary>
    [Serializable]
    internal sealed class ArmCorrectives
    {
        [SerializeField] Transform root;
        [SerializeField] Transform[] joints;
        [SerializeField] SkinnedMeshRenderer[] layers;
        [SerializeField] Vector3 leftWristAxis;
        [SerializeField] Vector3 rightWristAxis;
        [SerializeField] float shoulderRestY, stature;
        [SerializeField] Vector2 shoulderRestXZ;

        [SerializeField] float sideClearance, upperLength, armGirth;

        // A live Figure owns its material. A serialized prefab instead uses
        // per-renderer property blocks so it never modifies a shared asset.
        [NonSerialized] Material ownedMaterial;
        [NonSerialized] MaterialPropertyBlock propertyBlock;
        [NonSerialized] Vector4 lastLimbLift;
        [NonSerialized] Mesh indexedMesh;
        [NonSerialized] int[,] shapeIndices;
        [NonSerialized] Quaternion[,] apiHandRotations;
        [NonSerialized] float[,] apiHandWeights;
        [NonSerialized] int apiHandPoseMask;
        static readonly int LimbLift = Shader.PropertyToID("_LimbLift");

        enum Shape
        {
            Hip, Forward, Up, Down, ElbowMedial, ElbowBack, ElbowLateral,
            WristTwist, WristBend, ToeRoll, ClothBend, ClothLift, WoodlandLift,
            WoodlandDrop, WoodlandElbow, DeepFlex, BackSpread, Deltoid, SideContact, LoadedCap,
            RaisedArc, ShoulderReach, ContactPivot, ShoulderSweep, ScapularRise, FlexedCrown, GirdleSlide, UpperBack, DeltoidRoll, GirdleSlope, ArmFlex,
            ObliqueRaise, ObliqueFlex, ScapularSet, ScapularGlide, SocketArc, CrestRelease, CrestTurn, DeltoidArch, UpperFullness, ShoulderCarry, RaisedAxilla, ElevatedFold, OverheadFold, FoldForward,
            ElbowPad, ElbowRoll, FlexedReach, ForearmTransverse, ForearmDepth, ForearmShear,
            ForearmOuterTransverse, ForearmOuterDepth, ForearmOuterShear,
            IndexPip, MiddlePip, RingPip, LittlePip,
            FistWeb, PointWeb, GripWeb, Count
        }
        const int HandJointCount = 15;
        const int HandShapeCount = (int)Shape.Count - (int)Shape.IndexPip;
        static readonly string[,] ShapeNames = {
            { "Left hip flex", "Left arm forward", "Left arm up", "Left arm down",
              "Left elbow medial", "Left elbow back", "Left elbow lateral", "Left wrist twist",
              "Left wrist bend", "Left toe roll", "Cloth.Bend.L", "Cloth.Lift.L", "Woodland.Lift.L",
              "Woodland.Drop.L", "Woodland.Elbow.L", "Left deep flex", "Left back spread", "Left arm up contour", "Left arm contact", "Left loaded cap",
              "Left arm up arc", "Left shoulder reach", "Left contact pivot", "Left shoulder sweep", "Left arm up rise", "Left flexed crown", "Left arm up slide", "Left arm up ribs", "Left arm up roll", "Left girdle slope", "Left arm flex", "Left oblique raise", "Left oblique flex", "Left scapular set", "Left scapular glide", "Left socket arc",
              "Left crest release", "Left crest turn", "Left deltoid arch", "Left upper fullness", "Left shoulder carry", "Left raised axilla", "Left elevated fold", "Left overhead fold", "Left fold forward", "Left elbow pad", "Left elbow roll", "Left flexed reach" },
            { "Right hip flex", "Right arm forward", "Right arm up", "Right arm down",
              "Right elbow medial", "Right elbow back", "Right elbow lateral", "Right wrist twist",
              "Right wrist bend", "Right toe roll", "Cloth.Bend.R", "Cloth.Lift.R", "Woodland.Lift.R",
              "Woodland.Drop.R", "Woodland.Elbow.R", "Right deep flex", "Right back spread", "Right arm up contour", "Right arm contact", "Right loaded cap",
              "Right arm up arc", "Right shoulder reach", "Right contact pivot", "Right shoulder sweep", "Right arm up rise", "Right flexed crown", "Right arm up slide", "Right arm up ribs", "Right arm up roll", "Right girdle slope", "Right arm flex", "Right oblique raise", "Right oblique flex", "Right scapular set", "Right scapular glide", "Right socket arc",
              "Right crest release", "Right crest turn", "Right deltoid arch", "Right upper fullness", "Right shoulder carry", "Right raised axilla", "Right elevated fold", "Right overhead fold", "Right fold forward", "Right elbow pad", "Right elbow roll", "Right flexed reach" }
        };

        // Use the same neutral and gesture angles as the hand API. In the
        // three non-index fingers, the least-closed finger limits a shared
        // web shape; a single bent finger does not imply a whole-hand grip.
        static readonly float GripClosure = PresetClosure(HandPosePreset.Grip);

        internal ArmCorrectives(Transform root, Transform[] joints, SkinnedMeshRenderer[] layers,
            Vector3 leftWristAxis, Vector3 rightWristAxis, Material ownedMaterial, BodyRig rig, BodyField field)
        {
            this.root = root;
            this.joints = joints;
            this.layers = layers;
            this.leftWristAxis = leftWristAxis;
            this.rightWristAxis = rightWristAxis;
            this.ownedMaterial = ownedMaterial;
            shoulderRestY = rig.Bind[5].y - rig.Bind[2].y;
            var socket = rig.Bind[8] - rig.Bind[2];
            shoulderRestXZ = new Vector2(socket.x, socket.z);
            stature = rig.Dims.Height;
            ConfigureShoulder(rig, field);
        }

        void ConfigureShoulder(BodyRig rig, BodyField field)
        {
            if (armGirth > 0) return;
            if (layers == null || layers.Length == 0 || !layers[0] || !layers[0].sharedMesh
                || layers[0].sharedMesh.GetBlendShapeIndex("Right arm contact") < 0) return;
            upperLength = rig.Bind[8].y - rig.Bind[9].y;
            armGirth = rig.ArmGirth;
            sideClearance = field.Surface.FlankWidth() + .050f * armGirth;
        }

        // Studio fitting replaces a translated shoulder with its automatic
        // clearance position. Keep the incoming height for the skin only,
        // and only for as long as that exact fitted pose is still installed.
        struct FittedSocket
        {
            bool driven;
            Vector3 installed;
            Quaternion rotation;
            float authoredY;

            internal void Record(Transform joint, Vector3 input, Vector3 rest)
            {
                if (!driven || !input.Equals(installed)) authoredY = input.y;
                driven = !input.Equals(rest);
                installed = joint.localPosition;
                rotation = joint.localRotation;
            }

            internal float Height(Transform joint)
            {
                var p = joint.localPosition;
                if (driven && installed.Equals(p) && rotation.Equals(joint.localRotation)) return authoredY;
                driven = false;
                return p.y;
            }
        }

        [NonSerialized] FittedSocket leftSocket, rightSocket;

        internal void RecordFit(int side, Transform joint, Vector3 input, Vector3 rest)
        {
            if (side == 0) leftSocket.Record(joint, input, rest);
            else rightSocket.Record(joint, input, rest);
        }

        // A wardrobe change keeps this skeleton, the fitted sockets and the
        // API samples (stored by finger and gesture, never by mesh index).
        internal void Rebind(BodyRig rig, BodyField field)
        {
            ConfigureShoulder(rig, field);
            Prepare(keepHandPose: true);
        }

        bool Prepare(bool keepHandPose = false)
        {
            if (!root || joints == null || layers == null || !layers[0]) return false;
            var mesh = layers[0].sharedMesh;
            if (!mesh) return false;
            if (shapeIndices != null && indexedMesh == mesh) return true;
            shapeIndices ??= new int[2, (int)Shape.Count];
            for (int side = 0; side < 2; side++)
            {
                for (int shape = 0; shape < (int)Shape.ForearmTransverse; shape++)
                    shapeIndices[side, shape] = mesh.GetBlendShapeIndex(ShapeNames[side, shape]);
                for (int component = 0; component < Figure.ForearmNames.GetLength(1); component++)
                    shapeIndices[side, (int)Shape.ForearmTransverse + component] =
                        mesh.GetBlendShapeIndex(Figure.ForearmNames[side, component]);
                for (int f = 0; f < 4; f++)
                    shapeIndices[side, (int)Shape.IndexPip + f] = mesh.GetBlendShapeIndex(Figure.HandBendNames[side, f]);
                for (int g = 0; g < 3; g++)
                    shapeIndices[side, (int)Shape.FistWeb + g] = mesh.GetBlendShapeIndex(Figure.HandWebNames[side, g]);
            }
            indexedMesh = mesh;
            if (!keepHandPose) apiHandPoseMask = 0;
            return true;
        }

        void Set(int side, Shape shape, float weight)
        {
            int index = shapeIndices[side, (int)shape];
            if (index >= 0) layers[0].SetBlendShapeWeight(index, weight);
        }

        // The construction poses and live animation use the same shoulder signals.
        // Fitting may replace the incoming socket, so preserve both heights.
        internal struct ShoulderWeights
        {
            internal float Reach, Drop;
            internal float Forward;
            internal float Up;
            internal float Deltoid;
            internal float BackSpread;
            internal float Down;
            internal float RaisedArc;
            internal float ShoulderReach;
            internal float ShoulderSweep;
            internal float ScapularRise;
            internal float GirdleSlope;
            internal float LoadedCap;
            internal float FlexedCrown;
            internal float DeltoidRoll;
            internal float GirdleSlide;
            internal float UpperBack;
            internal float SideContact;
            internal float ContactPivot;

            internal float Get(int index) => (Shape)index switch
            {
                Shape.Forward => Forward,
                Shape.Up => Up,
                Shape.Deltoid => Deltoid,
                Shape.BackSpread => BackSpread,
                Shape.Down => Down,
                Shape.RaisedArc => RaisedArc,
                Shape.ShoulderReach => ShoulderReach,
                Shape.ShoulderSweep => ShoulderSweep,
                Shape.ScapularRise => ScapularRise,
                Shape.GirdleSlope => GirdleSlope,
                Shape.LoadedCap => LoadedCap,
                Shape.FlexedCrown => FlexedCrown,
                Shape.DeltoidRoll => DeltoidRoll,
                Shape.GirdleSlide => GirdleSlide,
                Shape.UpperBack => UpperBack,
                Shape.SideContact => SideContact,
                Shape.ContactPivot => ContactPivot,
                _ => 0
            };
        }

        internal static int ShoulderChannels => (int)Shape.GirdleSlope;
        internal static string BridgeName(int side, bool high) =>
            ShapeNames[side, (int)(high ? Shape.ObliqueRaise : Shape.ObliqueFlex)];
        internal static string ScapulaName(int side, bool elevated) =>
            ShapeNames[side, (int)(elevated ? Shape.ScapularGlide : Shape.ScapularSet)];
        internal static string AxillaName(int side) => ShapeNames[side, (int)Shape.RaisedAxilla];
        internal static string FoldName(int side, bool high) =>
            ShapeNames[side, (int)(high ? Shape.OverheadFold : Shape.ElevatedFold)];
        internal static string FoldForwardName(int side) => ShapeNames[side, (int)Shape.FoldForward];
        internal static string ForwardName(int side) => ShapeNames[side, (int)Shape.Forward];
        internal static readonly Vector3 FoldDirection = new Vector3(.42f, .74f, .54f).normalized;
        static float ForwardWeight(float z) => Figure.Smooth(.22f, .95f, z);
        internal static string ChannelName(int side, int index) => ShapeNames[side, index];

        // A lateral track offset does not create room inside the
        // anterior fold. Estimate that room from the fitted shoulder span.
        internal static float SocketRoom(float span, float height) =>
            height > 0 ? Figure.Smooth(.10f, .112f, span / height) : 0;

        // Lateral component of the chest-relative humerus direction.
        internal static float ScapularClearance(float lateral) => Figure.Smooth(.35f, .65f, lateral);

        internal static ShoulderWeights EvaluateShoulder(int side, Vector3 arm, float flex, float socketX,
            float slide, float inputSlide, float stature, float armGirth, float sideClearance, float upperLength)
        {
            var result = new ShoulderWeights();
            float drop = 90 - Vector3.Angle(arm, Vector3.down);
            float forward = ForwardWeight(arm.z);
            float reach = Figure.Smooth(65, 133, 90 - drop) * (1f - .65f * forward);
            result.Forward = 100 * forward;
            result.Up = 100 * reach;
            result.Reach = reach;
            result.Drop = drop;
            // With the hand overhead, the shoulder can move down relative
            // to the chest while elevation stays nearly constant.
            float descent = stature > 0 ? Figure.Smooth(.032f, -.009f, inputSlide) : 0;
            // First follow the rising socket. At full elevation the arm
            // still needs support while the shoulder moves back down.
            float support = Mathf.Max(Figure.Smooth(0, .022f, slide), Figure.Smooth(.80f, .94f, arm.y));
            result.Deltoid = 100 * support * Figure.Smooth(.54f, .81f, arm.y)
                * Figure.Smooth(.78f, .42f, Mathf.Abs(arm.z));
            result.BackSpread = 100 * descent * Figure.Smooth(.68f, .94f, arm.y);
            result.Down = Mathf.Clamp01(drop / 81f) * (1 - forward) * 100;
            if (armGirth > 0)
            {
                // Keep the arc coupled to the actual socket, including
                // when fitting has substituted its own shoulder height.
                float arc = Mathf.Lerp(.64f, 1, Figure.Smooth(.031f, -.009f, slide));
                result.RaisedArc = 100 * arc * Figure.Smooth(.75f, .955f, arm.y);
                result.ShoulderReach = 100 * Figure.Smooth(.54f, .89f, arm.z);
                float lateral = side == 0 ? -arm.x : arm.x;
                // The medial fold opens as the arm swings forward.
                // With the arm overhead, leave space for the humerus
                // when the socket is brought close to the head.
                float overhead = Figure.Smooth(.58f, .85f, arm.y) * Figure.Smooth(.20f, .35f, arm.z);
                result.ShoulderSweep = 100 * Figure.Smooth(.095f, .225f, arm.z)
                    * Figure.Smooth(.18f, .23f, lateral + .065f * overhead);
                // Reserve the extra lift for terminal elevation. Earlier
                // in the stroke the rear edge still slides under the cap.
                result.ScapularRise = 100 * Figure.Smooth(.016f, .034f, slide)
                    * Figure.Smooth(.64f, .95f, arm.y) * Figure.Smooth(.18f, .245f, lateral)
                    * Figure.Smooth(.197f, .065f, arm.z);
                // The upper back also follows an elevated socket when the
                // arm is oblique, outside the terminal overhead correction.
                float follow = Figure.Smooth(.003f, .028f, slide) * Figure.Smooth(-.12f, .78f, arm.y)
                    * ScapularClearance(lateral) * Figure.Smooth(.065f, .30f, arm.z);
                result.ScapularRise += (100 - result.ScapularRise) * .48f * follow;
                result.GirdleSlope = 100 * Mathf.Clamp01(slide / .027f);
                // Predict the medial radius crossing the rib wall, in
                // chest space, as the extended arm swings past the side.
                float alignment = Mathf.Cos(flex * Mathf.Deg2Rad);
                float load = Figure.Smooth(.54f, .83f, lateral) * Figure.Smooth(.45f, -.32f, alignment)
                    * Figure.Smooth(.74f, .36f, Mathf.Abs(arm.z));
                result.LoadedCap = 100 * load;
                // A humerus moving forward and down rolls the posterior
                // deltoid under the socket. Support the cap progressively
                // through the oblique range, sharing the lateral response.
                float oblique = Figure.Smooth(.08f, .42f, arm.z) * Figure.Smooth(.96f, .73f, arm.z)
                    * Figure.Smooth(.20f, .55f, lateral) * Figure.Smooth(.61f, -.32f, arm.y);
                float crown = oblique * Figure.Smooth(.90f, .02f, alignment);
                result.FlexedCrown = 100 * crown * (1 - load);
                // With a straight overhead arm the rear cap follows the
                // socket down relative to the rib cage as the trunk rises.
                float straightReach = Figure.Smooth(.895f, .96f, arm.y) * Figure.Smooth(.86f, .95f, alignment)
                    * Figure.Smooth(.195f, .115f, Mathf.Abs(arm.z));
                float glide = Figure.Smooth(.032f, -.009f, slide);
                // The outside of the raised arm needs support even
                // with the socket high. Add the rest as it descends.
                // Ease both ends of the combined reach so a partly
                // raised, oblique arm takes up the roll gradually.
                float roll = Figure.Smooth(0, 1, straightReach);
                result.DeltoidRoll = 100 * roll * Mathf.Lerp(.8f, 1, glide);
                result.GirdleSlide = 100 * straightReach * glide;
                // Under an extended arm the upper flank opens sooner
                // than the full slide. Blend into the existing support
                // as the socket descends, with no dependence on velocity.
                float suspension = Figure.Smooth(-.006f, .034f, slide);
                float square = suspension * suspension;
                float upper = (1 - square * square) * (1 - glide);
                result.UpperBack = 100 * straightReach * upper;
                float room = Mathf.Abs(socketX) + upperLength * lateral;
                float pressure = Mathf.Clamp01(.60f * (sideClearance - room) / (Figure.SideTravel * armGirth));
                float near = Figure.Smooth(.22f, .17f, lateral) * Figure.Smooth(.020f, .115f, arm.z)
                    * Figure.Smooth(-.45f, -.86f, arm.y) * Figure.Smooth(.82f, .97f, alignment);
                result.SideContact = 100 * pressure * near;
                result.ContactPivot = 100 * pressure * near * Figure.Smooth(.25f, .90f, arm.z);
            }
            return result;
        }

        void ShapeUpperArm(int side, Transform shoulder, Vector3 arm, float lateral, float flex)
        {
            // Unwind the hanging section as the upper arm opens away
            // from the ribs. Both endpoints are measured at construction.
            Set(side, Shape.CrestTurn, 100 * Figure.Smooth(-.90f, -.46f, arm.y));

            // As the humerus closes on the head the fitted upper-arm
            // surface takes over from the resting acromial section.
            Set(side, Shape.CrestRelease, 100 * Figure.Smooth(.08f, .60f, arm.y));

            // Transport the cap over the acromion as the arm rolls
            // forward. The outer surface in the spread mesh is the
            // signed X axis of the humerus in its local bind frame.
            var outward = shoulder.localRotation * (side == 0 ? Vector3.left : Vector3.right);
            float roll = Figure.Smooth(.30f, .88f, outward.y);
            float spread = Figure.Smooth(.14f, .57f, lateral);
            float across = Figure.Smooth(.24f, .68f, arm.z)
                * Figure.Smooth(-.40f, .14f, arm.y) * Figure.Smooth(.68f, .15f, arm.y);
            float loaded = Figure.Smooth(-.02f, -.52f, arm.y) * Figure.Smooth(28, 92, flex)
                * Figure.Smooth(-.88f, -.64f, arm.y);
            Set(side, Shape.DeltoidArch, 100 * spread * (roll * across + .46f * loaded));
            // Flexion shortens the muscle belly above the tendon.
            // Allow it to fill out well before terminal flexion.
            float bend = Figure.Smooth(16, 76, flex);
            float freeArm = Figure.Smooth(-.96f, -.56f, arm.y);
            Set(side, Shape.UpperFullness, 100 * bend * freeArm * (.30f + .70f * spread));

            // Where the upper arm slopes down, carry the flexed section
            // over the shaft. Use inclination, never angular velocity.
            // Forward reach shares the load over a wider range of inclination.
            float incline = Mathf.Lerp(-.47f, -.17f, Figure.Smooth(.25f, .72f, lateral));
            float carry = Figure.Smooth(.10f, incline, arm.y) * Figure.Smooth(-.86f, -.44f, arm.y);
            Set(side, Shape.ShoulderCarry, 100 * bend * spread * carry);
        }

        internal void Refresh(bool externalAnimation)
        {
            if (!Prepare()) return;
            var elevation = Vector4.zero;
            var chest = joints[2];
            for (int side = 0; side < 2; side++)
            {
                int a = side == 0 ? 5 : 8;
                int h = side == 0 ? 11 : 14;
                var shoulder = joints[a];
                var elbow = joints[a + 1];
                var wrist = joints[a + 2];
                var hipAxis = joints[h].localRotation * Vector3.down;
                float hipFlex = Figure.Smooth(32, 104, Mathf.Atan2(hipAxis.z, -hipAxis.y) * Mathf.Rad2Deg);
                elevation[2 + side] = hipFlex;
                Set(side, Shape.Hip, 100 * hipFlex);

                var arm = chest.InverseTransformDirection(elbow.position - shoulder.position).normalized;
                float slide = stature > 0 ? (shoulder.localPosition.y - shoulderRestY) / stature : 0;
                float inputY = side == 0 ? leftSocket.Height(shoulder) : rightSocket.Height(shoulder);
                float pad = ShapeElbowAndWrist(side, shoulder, elbow, wrist);

                float pitch = -Vector3.Dot(root.up, joints[h + 2].forward);
                Set(side, Shape.ToeRoll, 100 * Figure.Smooth(.055f, .78f, pitch));
                float flex = Vector3.Angle(elbow.position - shoulder.position, wrist.position - elbow.position);
                float inputSlide = stature > 0 ? (inputY - shoulderRestY) / stature : 0;
                var signal = EvaluateShoulder(side, arm, flex, shoulder.localPosition.x,
                    slide, inputSlide, stature, armGirth, sideClearance, upperLength);
                float drop = signal.Drop;
                elevation[side] = signal.Reach;
                Set(side, Shape.Forward, signal.Forward);
                Set(side, Shape.Up, signal.Up);
                // Keep the medial clearance of the closed overhead pose.
                // As the arm opens, transfer the cap support onto the shaft.
                float lateral = side == 0 ? -arm.x : arm.x;
                float transfer = 0;
                if (shapeIndices[side, (int)Shape.RaisedAxilla] >= 0 && armGirth > 0)
                {
                    float spread = Figure.Smooth(.11f, .29f, lateral);
                    transfer = signal.Deltoid * spread * Figure.Smooth(.55f, .78f, arm.y);
                    // On a narrow girdle the humerus is still over the ribs
                    // as it swings forward. Follow the reach through the
                    // oblique part of the lift after the cap unloads.
                    float pressure = Figure.Smooth(.01f * armGirth, .05f * armGirth, sideClearance - shoulderRestXZ.x);
                    float follow = signal.Reach * pressure * spread * Figure.Smooth(.23f, .59f, arm.y)
                        * Figure.Smooth(.15f, .42f, arm.z);
                    Set(side, Shape.RaisedAxilla, Mathf.Max(transfer, 100 * follow));
                }
                // The chest fold compresses as the arm rolls forward
                // and up. Leave the hanging and closed overhead poses free.
                float fold = Figure.Smooth(.09f, .30f, lateral) * Figure.Smooth(.085f, .28f, arm.y)
                    * Figure.Smooth(.12f, .31f, arm.z) * Figure.Smooth(.94f, .74f, arm.z);
                // As the arm approaches vertical, the humerus itself
                // supports the outer crest. Keep the fold, but move its
                // support in towards the collar instead of stacking it.
                float high = Figure.Smooth(.68f, .87f, arm.y);
                Set(side, Shape.ElevatedFold, 100 * fold * (1 - high));
                Set(side, Shape.OverheadFold, 100 * fold * high);
                // Beyond the fitted direction the old forward normals
                // turn back into the crease, beneath the new surface.
                float excess = Mathf.Max(0, signal.Forward - 100 * ForwardWeight(FoldDirection.z));
                Set(side, Shape.FoldForward, fold * excess);
                Set(side, Shape.Deltoid, signal.Deltoid - transfer);
                Set(side, Shape.BackSpread, signal.BackSpread);
                Set(side, Shape.Down, signal.Down);
                ShapeUpperArm(side, shoulder, arm, lateral, flex);
                if (armGirth > 0)
                {
                    // In the oblique plane the posterior shoulder spans both
                    // the moving scapula and the rotating upper arm. Transfer
                    // the load continuously as the humerus crosses horizontal.
                    float oblique = Figure.Smooth(.15f, .49f, arm.z) * Figure.Smooth(.26f, .58f, lateral);
                    float raised = Figure.Smooth(-.23f, .40f, arm.y);
                    Set(side, Shape.ObliqueRaise, oblique * raised * Mathf.Lerp(52, 100, signal.GirdleSlope * .01f));
                    Set(side, Shape.ObliqueFlex, 100 * oblique * (1 - raised) * Figure.Smooth(20, 80, flex));
                    // Elevation opens the posterior fold even if the shoulder
                    // translates very little. The socket leads the lower blade
                    // as it rotates up the rib cage. Keep each side independent.
                    float open = Figure.Smooth(-.87f, -.42f, arm.y) * Figure.Smooth(.10f, .47f, lateral);
                    float glide = .58f * Figure.Smooth(-.32f, .74f, arm.y)
                        + .42f * Figure.Smooth(-.003f, .030f, slide);
                    Set(side, Shape.ScapularSet, 100 * open * (1 - glide));
                    Set(side, Shape.ScapularGlide, 100 * open * glide);
                    // The anterior fold spans the chest and moving socket.
                    // Respond to the actual horizontal translation, including
                    // when the shoulder track is authored directly.
                    var socket = shoulder.localPosition;
                    float advance = socket.z - shoulderRestXZ.y;
                    float inward = shoulderRestXZ.x - Mathf.Abs(socket.x);
                    float arc = shoulderRestXZ.x > 0
                        ? Figure.Smooth(0, .093f * shoulderRestXZ.x, .72f * advance + .28f * inward) : 0;
                    Set(side, Shape.SocketArc, 100 * arc * SocketRoom(shoulderRestXZ.x, stature)
                        * Figure.Smooth(.12f, .44f, arm.z)
                        * Figure.Smooth(.44f, .15f, arm.y) * ScapularClearance(lateral));
                    Set(side, Shape.RaisedArc, signal.RaisedArc);
                    Set(side, Shape.ShoulderReach, signal.ShoulderReach);
                    // Let the reach yield as the flexors take up tension.
                    // In a closed bend the inner pad already draws the
                    // opposite edge in, so it shares this correction.
                    float relief = Figure.Smooth(28, 45, flex) * (1 - .40f * pad);
                    Set(side, Shape.FlexedReach, signal.ShoulderReach * relief);
                    Set(side, Shape.ShoulderSweep, signal.ShoulderSweep);
                    Set(side, Shape.ScapularRise, signal.ScapularRise);
                    Set(side, Shape.GirdleSlope, signal.GirdleSlope);
                    Set(side, Shape.LoadedCap, signal.LoadedCap);
                    Set(side, Shape.FlexedCrown, signal.FlexedCrown);
                    Set(side, Shape.DeltoidRoll, signal.DeltoidRoll);
                    Set(side, Shape.GirdleSlide, signal.GirdleSlide);
                    Set(side, Shape.UpperBack, signal.UpperBack);
                    Set(side, Shape.SideContact, signal.SideContact);
                    Set(side, Shape.ContactPivot, signal.ContactPivot);
                }
                float bendW = 100 * Figure.Smooth(15, 118, flex);
                float liftW = 100 * Figure.Smooth(-.13f, .86f, arm.y);
                Set(side, Shape.ClothBend, bendW);
                Set(side, Shape.ClothLift, liftW);
                Set(side, Shape.WoodlandLift, liftW);
                Set(side, Shape.WoodlandDrop, 100 * Mathf.Clamp01(-Mathf.Asin(Mathf.Clamp(arm.y, -1, 1)) * Mathf.Rad2Deg / 81f));
                Set(side, Shape.WoodlandElbow, bendW);
                // The procedural hand API already computes the precise shape
                // weights for its contact-resolved poses and transitions.
                // External animation supplies only joint rotations.
                if (externalAnimation && !RestoreApiHandPose(side)) ShapeHand(side);
            }
            SetLimbLift(elevation);
        }

        // A live Figure may use its explicit hand API while Animator drives
        // the body. Remember the precise contact-solved weights from that API
        // together with every local phalanx rotation. None is serialized into
        // an exported character, which has no live Figure or active API state.
        internal void RememberHandApiPose(int side)
        {
            if (!Prepare()) return;
            apiHandRotations ??= new Quaternion[2, HandJointCount];
            apiHandWeights ??= new float[2, HandShapeCount];
            int first = side == 0 ? 21 : 36;
            for (int i = 0; i < HandJointCount; i++)
                apiHandRotations[side, i] = joints[first + i].localRotation;
            for (int i = 0; i < HandShapeCount; i++)
            {
                int index = shapeIndices[side, (int)Shape.IndexPip + i];
                apiHandWeights[side, i] = index >= 0 ? layers[0].GetBlendShapeWeight(index) : 0f;
            }
            apiHandPoseMask |= 1 << side;
        }

        bool RestoreApiHandPose(int side)
        {
            if ((apiHandPoseMask & (1 << side)) == 0) return false;
            int first = side == 0 ? 21 : 36;
            for (int i = 0; i < HandJointCount; i++)
            {
                var actual = joints[first + i].localRotation;
                var saved = apiHandRotations[side, i];
                // Unity may renormalize a rotation when it is assigned again.
                // Allow component round-off, including either quaternion sign,
                // while detecting actual motion from the external controller.
                if (actual.Equals(saved)) continue;
                float sign = Quaternion.Dot(actual, saved) < 0f ? -1f : 1f;
                float x = actual.x - sign * saved.x;
                float y = actual.y - sign * saved.y;
                float z = actual.z - sign * saved.z;
                float w = actual.w - sign * saved.w;
                if (x*x + y*y + z*z + w*w > 1e-12f)
                    return false;
            }
            for (int i = 0; i < HandShapeCount; i++)
                Set(side, (Shape)((int)Shape.IndexPip + i), apiHandWeights[side, i]);
            return true;
        }

        static float SignedFlexion(Quaternion rotation, Vector3 axis)
        {
            // Twist around the flexion axis, with opposite signs for the two
            // hands. This keeps extension negative and excludes rotation
            // orthogonal to the flexion axis.
            float sine = Vector3.Dot(new Vector3(rotation.x, rotation.y, rotation.z), axis);
            return Mathf.DeltaAngle(0, 2f * Mathf.Atan2(sine, rotation.w) * Mathf.Rad2Deg);
        }

        static float FingerClosure(int finger, float proximal, float intermediate)
        {
            var neutral = Figure.PresetPose(HandPosePreset.Relaxed, finger);
            var fist = Figure.PresetPose(HandPosePreset.Fist, finger);
            return .5f * (Mathf.InverseLerp(neutral.proximal, fist.proximal, proximal) +
                Mathf.InverseLerp(neutral.intermediate, fist.intermediate, intermediate));
        }

        static float PresetClosure(HandPosePreset preset)
        {
            float result = 1f;
            for (int f = 2; f < 5; f++)
            {
                var pose = Figure.PresetPose(preset, f);
                result = Mathf.Min(result, FingerClosure(f, pose.proximal, pose.intermediate));
            }
            return result;
        }

        void ShapeHand(int side)
        {
            int first = side == 0 ? 21 : 36;
            float sign = side == 0 ? 1f : -1f;
            float closed = 1f;
            float index = 0f;
            for (int f = 1; f < 5; f++)
            {
                int baseJoint = first + 3 * f;
                float tilt = Figure.FingerFlexTiltDeg[f] * Mathf.Deg2Rad;
                var axis = sign * new Vector3(0, Mathf.Sin(tilt), Mathf.Cos(tilt));
                float mcp = SignedFlexion(joints[baseJoint].localRotation, axis);
                float pip = SignedFlexion(joints[baseJoint + 1].localRotation, axis);
                float neutral = Figure.PresetPose(HandPosePreset.Relaxed, f).intermediate;
                // PIP blend-shape frames use degrees above the relaxed angle,
                // not the 0..100 convention of the shoulder/web shapes.
                Set(side, (Shape)((int)Shape.IndexPip + f - 1), Mathf.Clamp(pip - neutral, 0, 90 - neutral));

                float closure = FingerClosure(f, mcp, pip);
                if (f == 1) index = closure;
                else closed = Mathf.Min(closed, closure);
            }

            // These are corrective mixtures, not imposed hand poses. The
            // web follows the degree of MCP/PIP closure; an extended index
            // on a closed hand shifts the correction toward the pointing web.
            float point = closed > 0f ? 1f - Figure.Smooth(0, 1, index / closed) : 0f;
            float fist = Figure.Smooth(GripClosure, 1, closed);
            float grip = Figure.Smooth(0, GripClosure, closed) * (1f - fist);
            Set(side, Shape.FistWeb, 100f * (1f - point) * fist);
            Set(side, Shape.PointWeb, 100f * point * Figure.Smooth(0, 1, closed));
            Set(side, Shape.GripWeb, 100f * (1f - point) * grip);
        }

        void SetLimbLift(Vector4 elevation)
        {
            if (ownedMaterial)
            {
                if (elevation.Equals(lastLimbLift)) return;
                lastLimbLift = elevation;
                ownedMaterial.SetVector(LimbLift, elevation);
                return;
            }
            propertyBlock ??= new MaterialPropertyBlock();
            foreach (var renderer in layers)
            {
                if (!renderer || !renderer.enabled) continue;
                renderer.GetPropertyBlock(propertyBlock);
                propertyBlock.SetVector(LimbLift, elevation);
                renderer.SetPropertyBlock(propertyBlock);
            }
        }

        // After the procedural shoulder solver adjusts the skeleton for body
        // clearance, only the elbow/wrist weights are recalculated from it.
        internal void RefreshElbowsAndWrists()
        {
            if (!Prepare()) return;
            ShapeElbowAndWrist(0, joints[5], joints[6], joints[7]);
            ShapeElbowAndWrist(1, joints[8], joints[9], joints[10]);
        }

        float ShapeElbowAndWrist(int side, Transform upper, Transform elbow, Transform wrist)
        {
            Vector3 u = (elbow.position - upper.position).normalized;
            Vector3 v = (wrist.position - elbow.position).normalized;
            float alignment = Vector3.Dot(u, v);
            float bend = Figure.Smooth(.92f, -.72f, alignment);
            var outer = u - v;
            // Transpose of the half-weight skin matrix in the spread frame.
            var local = upper.InverseTransformDirection(outer) + elbow.InverseTransformDirection(outer);
            var dir = new Vector2((side == 0 ? -1 : 1) * local.x, local.z).normalized;
            // The triceps profile follows actual flexion. Fade it out on
            // side bends and hyperextension, without normalizing a tiny axis.
            float flexion = Figure.Smooth(.94f, -.28f, alignment) * Figure.Smooth(0, .85f, -local.z);
            Set(side, Shape.ArmFlex, 100 * flexion);
            Set(side, Shape.ElbowMedial, 100 * bend * Mathf.Max(-dir.x, 0));
            Set(side, Shape.ElbowBack, 100 * bend * Mathf.Max(-dir.y, 0));
            Set(side, Shape.ElbowLateral, 100 * bend * Mathf.Max(dir.x, 0));
            float angle = Vector3.Angle(u, v);
            // Restore the oblique inner crease before the extensor side
            // reaches full flexion. Yield again when the two pads meet.
            float pad = Figure.Smooth(.94f, .28f, alignment) * Figure.Smooth(.28f, .67f, -dir.y);
            pad *= 100 * Figure.Smooth(142, 116, angle);
            Set(side, Shape.ElbowPad, pad);
            Set(side, Shape.ElbowRoll, pad * Figure.Smooth(65, 108, angle));
            float fold = Figure.Smooth(94, 138, angle);
            Set(side, Shape.DeepFlex, 100 * fold * Figure.Smooth(.43f, .95f, -dir.y));

            // The relative rotation contracts radii perpendicular to its axis.
            // Project onto that direction in the forearm section, including
            // oblique bends. The outer product is invariant under q -> -q.
            var axis = side == 0 ? leftWristAxis : rightWristAxis;
            Figure.ForearmBasis(axis, out var x, out var y);
            var q = elbow.localRotation;
            var radial = Vector3.Cross(axis, new Vector3(q.x, q.y, q.z));
            float a = Vector3.Dot(radial, x), b = Vector3.Dot(radial, y);
            float scale = 100 * bend / Mathf.Max(.01f, a * a + b * b);
            // Transfer support to the outside as the existing fold closes.
            float outside = scale * fold * fold;
            float free = scale - outside;
            Set(side, Shape.ForearmTransverse, free * a * a);
            Set(side, Shape.ForearmDepth, free * b * b);
            Set(side, Shape.ForearmShear, free * a * b);
            Set(side, Shape.ForearmOuterTransverse, outside * a * a);
            Set(side, Shape.ForearmOuterDepth, outside * b * b);
            Set(side, Shape.ForearmOuterShear, outside * a * b);

            // The shape covers vertices mixed between elbow and wrist. Only
            // their relative orientation causes volume loss at this joint.
            var rot = wrist.localRotation;
            var twistVec = Vector3.Project(new Vector3(rot.x, rot.y, rot.z), axis);
            var twist = new Quaternion(twistVec.x, twistVec.y, twistVec.z, rot.w);
            float mag = Mathf.Sqrt(twist.x * twist.x + twist.y * twist.y + twist.z * twist.z + twist.w * twist.w);
            if (mag > 1e-6f) { twist.x /= mag; twist.y /= mag; twist.z /= mag; twist.w /= mag; }
            else twist = Quaternion.identity;
            var swing = rot * Quaternion.Inverse(twist);
            float twistDeg = Quaternion.Angle(Quaternion.identity, twist);
            float swingDeg = Quaternion.Angle(Quaternion.identity, swing);
            Set(side, Shape.WristTwist, 100 * Figure.Smooth(15f, 82f, twistDeg));
            Set(side, Shape.WristBend, 100 * Figure.Smooth(14f, 65f, swingDeg));
            return .01f * pad;
        }
    }
}
