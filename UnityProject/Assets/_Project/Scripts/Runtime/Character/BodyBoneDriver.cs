using System.Collections.Generic;
using BDSMGame.Core.Animation;
using UnityEngine;

namespace BDSMGame.Runtime.Character
{
    public sealed class BodyBoneDriver : MonoBehaviour
    {
        [SerializeField] private Transform headBone;
        [SerializeField] private Transform torsoBone;
        [SerializeField] private Transform chestLeftBone;
        [SerializeField] private Transform chestRightBone;
        [SerializeField] private Transform waistBone;
        [SerializeField] private Transform armLeftBone;
        [SerializeField] private Transform armRightBone;
        [SerializeField] private Transform legLeftBone;
        [SerializeField] private Transform legRightBone;
        [SerializeField] private Transform ikAnchorHandL;
        [SerializeField] private Transform ikAnchorHandR;
        [SerializeField] private Transform maskEdgeGrabAnchorL;
        [SerializeField] private Transform maskEdgeGrabAnchorR;

        public Transform HeadBone => headBone;
        public Transform TorsoBone => torsoBone;
        public Transform ChestLeftBone => chestLeftBone;
        public Transform ChestRightBone => chestRightBone;
        public Transform WaistBone => waistBone;
        public Transform ArmLeftBone => armLeftBone;
        public Transform ArmRightBone => armRightBone;
        public Transform LegLeftBone => legLeftBone;
        public Transform LegRightBone => legRightBone;
        public Transform IkAnchorHandL => ikAnchorHandL;
        public Transform IkAnchorHandR => ikAnchorHandR;
        public Transform MaskEdgeGrabAnchorL => maskEdgeGrabAnchorL;
        public Transform MaskEdgeGrabAnchorR => maskEdgeGrabAnchorR;

        private struct BindPose
        {
            public bool Valid;
            public Vector3 LocalPosition;
            public Quaternion LocalRotation;
        }

        private BindPose headBind;
        private BindPose torsoBind;
        private BindPose chestLeftBind;
        private BindPose chestRightBind;
        private BindPose waistBind;
        private BindPose armLeftBind;
        private BindPose armRightBind;
        private BindPose legLeftBind;
        private BindPose legRightBind;
        private bool bindPoseCaptured;

        private void Awake()
        {
            CaptureBindPose();
        }

        public void ResolveBones()
        {
            Transform[] all = GetComponentsInChildren<Transform>(true);
            var lookup = new Dictionary<string, Transform>(all.Length);
            for (int i = 0; i < all.Length; i++)
            {
                if (!lookup.ContainsKey(all[i].name))
                {
                    lookup[all[i].name] = all[i];
                }
            }

            headBone = Resolve(headBone, lookup, "Head");
            torsoBone = Resolve(torsoBone, lookup, "Torso");
            chestLeftBone = Resolve(chestLeftBone, lookup, "BreastLeft", "ChestLeft");
            chestRightBone = Resolve(chestRightBone, lookup, "BreastRight", "ChestRight");
            waistBone = Resolve(waistBone, lookup, "Waist");
            armLeftBone = Resolve(armLeftBone, lookup, "ArmLeft");
            armRightBone = Resolve(armRightBone, lookup, "ArmRight");
            legLeftBone = Resolve(legLeftBone, lookup, "LegLeft");
            legRightBone = Resolve(legRightBone, lookup, "LegRight");
            ikAnchorHandL = Resolve(ikAnchorHandL, lookup, "IkAnchor_HandL");
            ikAnchorHandR = Resolve(ikAnchorHandR, lookup, "IkAnchor_HandR");
            maskEdgeGrabAnchorL = Resolve(maskEdgeGrabAnchorL, lookup, "MaskEdgeGrabAnchorL");
            maskEdgeGrabAnchorR = Resolve(maskEdgeGrabAnchorR, lookup, "MaskEdgeGrabAnchorR");
        }

        public void CaptureBindPose()
        {
            ResolveBones();
            headBind = Capture(headBone);
            torsoBind = Capture(torsoBone);
            chestLeftBind = Capture(chestLeftBone);
            chestRightBind = Capture(chestRightBone);
            waistBind = Capture(waistBone);
            armLeftBind = Capture(armLeftBone);
            armRightBind = Capture(armRightBone);
            legLeftBind = Capture(legLeftBone);
            legRightBind = Capture(legRightBone);
            bindPoseCaptured = true;
        }

        public void Apply(in ProceduralMotionOutput output, bool armsRestrained)
        {
            if (output.HasAnyNaN())
            {
                return;
            }

            if (!bindPoseCaptured)
            {
                CaptureBindPose();
            }

            float droop = output.UnconsciousDroopWeight;
            Vector2 tremor = output.MicroTremorOffset;

            if (waistBind.Valid)
            {
                Vector3 pos = waistBind.LocalPosition;
                pos.x += output.BeggingHipSway + output.TorsoStruggleOffset.x * 0.35f + tremor.x * 0.3f;
                pos.y += output.TorsoStruggleOffset.y * 0.35f - droop * 0.08f + tremor.y * 0.3f;
                float rotZ = output.BeggingHipSway * -45f + output.ClimaxArchAmount * 3f;
                waistBone.localPosition = pos;
                waistBone.localRotation = waistBind.LocalRotation * Quaternion.Euler(0f, 0f, rotZ);
            }

            if (torsoBind.Valid)
            {
                Vector3 pos = torsoBind.LocalPosition;
                pos.x += output.TorsoStruggleOffset.x + tremor.x * 0.5f;
                pos.y += output.ChestBreathOffset * 0.5f + output.TorsoStruggleOffset.y + tremor.y * 0.5f
                    - output.GagHunchAmount * 0.06f + output.ClimaxArchAmount * 0.07f - droop * 0.14f;
                float rotZ = -output.TorsoStruggleOffset.x * 45f;
                torsoBone.localPosition = pos;
                torsoBone.localRotation = torsoBind.LocalRotation * Quaternion.Euler(0f, 0f, rotZ);
            }

            ApplyChest(chestLeftBone, chestLeftBind, output, isLeft: true);
            ApplyChest(chestRightBone, chestRightBind, output, isLeft: false);

            if (headBind.Valid)
            {
                Vector3 pos = headBind.LocalPosition;
                pos.x += tremor.x;
                pos.y += output.ChestBreathOffset * 0.25f + tremor.y
                    - output.GagHunchAmount * 0.08f - droop * 0.16f;
                float rotZ = output.HeadShakeAngle - droop * 16f - output.GagHunchAmount * 8f + output.ClimaxArchAmount * 6f;
                headBone.localPosition = pos;
                headBone.localRotation = headBind.LocalRotation * Quaternion.Euler(0f, 0f, rotZ);
            }

            ApplyArm(armLeftBone, armLeftBind, ikAnchorHandL, maskEdgeGrabAnchorL, output, armsRestrained, isLeft: true);
            ApplyArm(armRightBone, armRightBind, ikAnchorHandR, maskEdgeGrabAnchorR, output, armsRestrained, isLeft: false);

            ApplyLeg(legLeftBone, legLeftBind, output, isLeft: true);
            ApplyLeg(legRightBone, legRightBind, output, isLeft: false);
        }

        private void ApplyChest(Transform bone, in BindPose bind, in ProceduralMotionOutput output, bool isLeft)
        {
            if (!bind.Valid)
            {
                return;
            }

            Vector3 pos = bind.LocalPosition;
            pos.x += (isLeft ? -1f : 1f) * output.ChestBreathOffset * 0.18f + output.MicroTremorOffset.x * 0.6f;
            pos.y += output.ChestBreathOffset + output.MicroTremorOffset.y * 0.6f
                + output.ClimaxArchAmount * 0.035f - output.UnconsciousDroopWeight * 0.04f;
            bone.localPosition = pos;
            bone.localRotation = bind.LocalRotation;
        }

        private void ApplyArm(
            Transform bone,
            in BindPose bind,
            Transform ikAnchor,
            Transform maskAnchor,
            in ProceduralMotionOutput output,
            bool armsRestrained,
            bool isLeft)
        {
            if (!bind.Valid)
            {
                return;
            }

            Vector3 pos = bind.LocalPosition + new Vector3(output.MicroTremorOffset.x * 0.4f, output.MicroTremorOffset.y * 0.4f, 0f);
            float rotDelta = 0f;

            if (!armsRestrained && output.ArmMaskPullWeight > 0f)
            {
                Transform target = maskAnchor != null ? maskAnchor : headBone;
                if (target != null && bone.parent != null)
                {
                    Vector3 targetLocal = bone.parent.InverseTransformPoint(target.position);
                    targetLocal.z = bind.LocalPosition.z;
                    float pull = Mathf.Clamp01(output.ArmMaskPullWeight);
                    pos = Vector3.Lerp(pos, targetLocal, pull * 0.55f);
                    // Rotate arm inward toward mask/face
                    rotDelta = (isLeft ? -1f : 1f) * 32f * pull;
                }
            }
            else if (armsRestrained && ikAnchor != null && bone.parent != null && output.RestraintChainTension > 0f)
            {
                Vector3 anchorLocal = bone.parent.InverseTransformPoint(ikAnchor.position);
                anchorLocal.z = bind.LocalPosition.z;
                pos = Vector3.Lerp(pos, anchorLocal, output.RestraintChainTension * 0.18f);
                pos.y -= output.UnconsciousDroopWeight * 0.03f;
            }
            else
            {
                pos.y -= output.UnconsciousDroopWeight * 0.12f;
                rotDelta = (isLeft ? 1f : -1f) * output.UnconsciousDroopWeight * 10f;
            }

            bone.localPosition = pos;
            bone.localRotation = bind.LocalRotation * Quaternion.Euler(0f, 0f, rotDelta);
        }

        private void ApplyLeg(Transform bone, in BindPose bind, in ProceduralMotionOutput output, bool isLeft)
        {
            if (!bind.Valid)
            {
                return;
            }

            Vector3 pos = bind.LocalPosition;
            pos.x += output.BeggingHipSway * 0.25f + output.MicroTremorOffset.x * 0.35f;
            pos.y += output.MicroTremorOffset.y * 0.35f - output.UnconsciousDroopWeight * 0.05f;
            float rotDelta = (isLeft ? 1f : -1f) * output.ClimaxArchAmount * 4f;
            bone.localPosition = pos;
            bone.localRotation = bind.LocalRotation * Quaternion.Euler(0f, 0f, rotDelta);
        }

        private static Transform Resolve(Transform current, Dictionary<string, Transform> lookup, params string[] names)
        {
            if (current != null)
            {
                return current;
            }

            for (int i = 0; i < names.Length; i++)
            {
                if (lookup.TryGetValue(names[i], out Transform found))
                {
                    return found;
                }
            }

            return null;
        }

        private static BindPose Capture(Transform bone)
        {
            return bone == null
                ? default
                : new BindPose { Valid = true, LocalPosition = bone.localPosition, LocalRotation = bone.localRotation };
        }
    }
}
