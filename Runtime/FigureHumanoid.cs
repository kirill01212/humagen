#if HUMAGEN_ANIMATION
using UnityEngine;

namespace PapaNov.Humagen
{
    // Unity Humanoid description of the procedural rig. The meshes are bound
    // with both arms spread, so the bind pose of every generated character is
    // a T-pose: shoulders rotated 90 degrees about the forward axis, every
    // other joint at its rest orientation.
    public sealed partial class Figure
    {
        /// <summary>Unity Humanoid bone for each rig joint.</summary>
        public static readonly string[] HumanBones =
        {
            "Hips", "Spine", "Chest", "Neck", "Head",
            "LeftUpperArm", "LeftLowerArm", "LeftHand", "RightUpperArm", "RightLowerArm", "RightHand",
            "LeftUpperLeg", "LeftLowerLeg", "LeftFoot", "RightUpperLeg", "RightLowerLeg", "RightFoot",
            null, null, null, null,
            "Left Thumb Proximal", "Left Thumb Intermediate", "Left Thumb Distal",
            "Left Index Proximal", "Left Index Intermediate", "Left Index Distal",
            "Left Middle Proximal", "Left Middle Intermediate", "Left Middle Distal",
            "Left Ring Proximal", "Left Ring Intermediate", "Left Ring Distal",
            "Left Little Proximal", "Left Little Intermediate", "Left Little Distal",
            "Right Thumb Proximal", "Right Thumb Intermediate", "Right Thumb Distal",
            "Right Index Proximal", "Right Index Intermediate", "Right Index Distal",
            "Right Middle Proximal", "Right Middle Intermediate", "Right Middle Distal",
            "Right Ring Proximal", "Right Ring Intermediate", "Right Ring Distal",
            "Right Little Proximal", "Right Little Intermediate", "Right Little Distal"
        };

        Avatar avatar;

        /// <summary>The 51 rig joints in a fixed order: pelvis..right foot (0..16), 1.2.0 compatibility anchors FingersL, TipsL, FingersR, TipsR (17..20, unmapped with zero skin weights), 15 left finger joints (21..35) and 15 right finger joints (36..50).</summary>
        public Transform[] Joints => (Transform[])joint.Clone();

        static Quaternion BindRotation(int i) =>
            i == (int)J.ShoulderL ? Quaternion.Euler(0, 0, -90) :
            i == (int)J.ShoulderR ? Quaternion.Euler(0, 0, 90) : Quaternion.identity;

        Vector3 BindOffset(int i) => Rig.Bind[i] - (Parent[i] < 0 ? Vector3.zero : Rig.Bind[Parent[i]]);

        /// <summary>Place every joint in the bind pose. Arms are horizontal and the palms face down.
        /// Call <see cref="Pose"/> to return to the fitted standing pose.</summary>
        public void ApplyBindPose()
        {
            EndArmMotion();
            for (int i = 0; i < joint.Length; i++)
            {
                joint[i].localPosition = BindOffset(i);
                joint[i].localRotation = BindRotation(i);
                joint[i].localScale = Vector3.one;
            }
            var renderers = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var renderer = renderers[i];
                if (!renderer) continue;
                var mesh = renderer.sharedMesh;
                if (!mesh) continue;
                for (int b = 0; b < mesh.blendShapeCount; b++)
                    renderer.SetBlendShapeWeight(b, 0f);
            }
        }

        /// <summary>Humanoid mapping and T-pose for this character. Pass a name per joint
        /// to describe a renamed copy, for example a reimported FBX hierarchy.</summary>
        public HumanDescription DescribeHuman(string rootName = null, string[] jointNames = null)
        {
            var human = new System.Collections.Generic.List<HumanBone>();
            var skeleton = new SkeletonBone[joint.Length + 1];
            skeleton[0] = new SkeletonBone {
                name = rootName ?? root.name, position = Vector3.zero,
                rotation = Quaternion.identity, scale = Vector3.one
            };
            for (int i = 0; i < joint.Length; i++)
            {
                string name = jointNames != null ? jointNames[i] : joint[i].name;
                skeleton[i + 1] = new SkeletonBone {
                    name = name, position = BindOffset(i), rotation = BindRotation(i), scale = Vector3.one
                };
                if (HumanBones[i] == null) continue;
                var bone = new HumanBone { boneName = name, humanName = HumanBones[i] };
                bone.limit.useDefaultValues = true;
                human.Add(bone);
            }
            return new HumanDescription {
                human = human.ToArray(), skeleton = skeleton,
                upperArmTwist = .5f, lowerArmTwist = .5f, upperLegTwist = .5f, lowerLegTwist = .5f,
                armStretch = .05f, legStretch = .05f, feetSpacing = 0, hasTranslationDoF = false
            };
        }

        /// <summary>Build, or return the cached, Humanoid Avatar for this character.
        /// The figure owns the avatar and destroys it in <see cref="Dispose"/>.</summary>
        public Avatar BuildAvatar()
        {
            if (avatar) return avatar;
            var created = AvatarBuilder.BuildHumanAvatar(root.gameObject, DescribeHuman());
            if (!created || !created.isValid || !created.isHuman)
            {
                if (created) Free(created);
                throw new System.InvalidOperationException("Unity rejected the Humanoid description of " + root.name);
            }
            created.name = root.name + " Avatar";
            return avatar = created;
        }

        ArmAnimatorBridge animatorBridge;

        /// <summary>Add or reuse an Animator on the character root with the Humanoid Avatar.
        /// Mecanim then drives the mapped joints. Arm corrective blend shapes update
        /// automatically in LateUpdate without modifying joint rotations.</summary>
        public Animator AddAnimator(RuntimeAnimatorController controller = null)
        {
            var animator = root.GetComponent<Animator>();
            if (!animator) animator = root.gameObject.AddComponent<Animator>();
            animator.avatar = BuildAvatar();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (controller) animator.runtimeAnimatorController = controller;
            if (!animatorBridge) animatorBridge = root.GetComponent<ArmAnimatorBridge>();
            if (!animatorBridge) animatorBridge = root.gameObject.AddComponent<ArmAnimatorBridge>();
            animatorBridge.Configure(animator, GetArmCorrectives());
            return animator;
        }

        void ReleaseHumanoid()
        {
            if (animatorBridge)
            {
                animatorBridge.Release();
                animatorBridge = null;
            }
            if (!avatar) return;
            if (root && root.TryGetComponent<Animator>(out var animator) && animator.avatar == avatar)
                animator.avatar = null;
            Free(avatar);
            avatar = null;
        }
    }
}
#else
namespace PapaNov.Humagen
{
    public sealed partial class Figure
    {
        void ReleaseHumanoid() { }
    }
}
#endif
