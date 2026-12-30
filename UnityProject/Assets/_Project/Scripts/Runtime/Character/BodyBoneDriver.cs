using System.Collections.Generic;
using BDSMGame.Core.Animation;
using UnityEngine;

namespace BDSMGame.Runtime.Character
{
    public sealed class BodyBoneDriver : MonoBehaviour
    {
        private static readonly string[] FingerNames =
        {
            "Finger_Thumb", "Finger_Index", "Finger_Middle", "Finger_Ring", "Finger_Pinky"
        };

        private static readonly float[] FingerCurlScale = { 0.75f, 0.90f, 1.00f, 1.08f, 1.15f };
        private static readonly float[] FingerSplayBias = { -1.6f, -0.8f, 0.0f, 0.8f, 1.5f };

        [SerializeField] private Transform headBone;
        [SerializeField] private Transform torsoBone;
        [SerializeField] private Transform chestLeftBone;
        [SerializeField] private Transform chestRightBone;
        [SerializeField] private Transform waistBone;
        [SerializeField] private Transform armLeftBone;
        [SerializeField] private Transform armRightBone;
        [SerializeField] private Transform elbowLeftBone;
        [SerializeField] private Transform elbowRightBone;
        [SerializeField] private Transform forearmLeftBone;
        [SerializeField] private Transform forearmRightBone;
        [SerializeField] private Transform wristLeftBone;
        [SerializeField] private Transform wristRightBone;
        [SerializeField] private Transform handLeftBone;
        [SerializeField] private Transform handRightBone;
        [SerializeField] private Transform[] leftFingerBones = new Transform[5];
        [SerializeField] private Transform[] rightFingerBones = new Transform[5];
        [SerializeField] private Transform legLeftBone;
        [SerializeField] private Transform legRightBone;
        [SerializeField] private Transform kneeLeftBone;
        [SerializeField] private Transform kneeRightBone;
        [SerializeField] private Transform shinLeftBone;
        [SerializeField] private Transform shinRightBone;
        [SerializeField] private Transform ankleLeftBone;
        [SerializeField] private Transform ankleRightBone;
        [SerializeField] private Transform footLeftBone;
        [SerializeField] private Transform footRightBone;
        [SerializeField] private Transform ikAnchorHandL;
        [SerializeField] private Transform ikAnchorHandR;
        [SerializeField] private Transform ikAnchorFootL;
        [SerializeField] private Transform ikAnchorFootR;
        [SerializeField] private Transform maskEdgeGrabAnchorL;
        [SerializeField] private Transform maskEdgeGrabAnchorR;

        public Transform HeadBone => headBone;
        public Transform TorsoBone => torsoBone;
        public Transform ChestLeftBone => chestLeftBone;
        public Transform ChestRightBone => chestRightBone;
        public Transform WaistBone => waistBone;
        public Transform ArmLeftBone => armLeftBone;
        public Transform ArmRightBone => armRightBone;
        public Transform ElbowLeftBone => elbowLeftBone;
        public Transform ElbowRightBone => elbowRightBone;
        public Transform ForearmLeftBone => forearmLeftBone;
        public Transform ForearmRightBone => forearmRightBone;
        public Transform WristLeftBone => wristLeftBone;
        public Transform WristRightBone => wristRightBone;
        public Transform HandLeftBone => handLeftBone;
        public Transform HandRightBone => handRightBone;
        public IReadOnlyList<Transform> LeftFingerBones => leftFingerBones;
        public IReadOnlyList<Transform> RightFingerBones => rightFingerBones;
        public Transform LegLeftBone => legLeftBone;
        public Transform LegRightBone => legRightBone;
        public Transform KneeLeftBone => kneeLeftBone;
        public Transform KneeRightBone => kneeRightBone;
        public Transform ShinLeftBone => shinLeftBone;
        public Transform ShinRightBone => shinRightBone;
        public Transform AnkleLeftBone => ankleLeftBone;
        public Transform AnkleRightBone => ankleRightBone;
        public Transform FootLeftBone => footLeftBone;
        public Transform FootRightBone => footRightBone;
        public Transform IkAnchorHandL => ikAnchorHandL;
        public Transform IkAnchorHandR => ikAnchorHandR;
        public Transform IkAnchorFootL => ikAnchorFootL;
        public Transform IkAnchorFootR => ikAnchorFootR;
        public Transform MaskEdgeGrabAnchorL => maskEdgeGrabAnchorL;
        public Transform MaskEdgeGrabAnchorR => maskEdgeGrabAnchorR;

        private struct BindPose
        {
            public bool Valid;
            public Vector3 LocalPosition;
            public Quaternion LocalRotation;
        }

        private struct LimbChainBind
        {
            public BindPose Upper;
            public BindPose Mid;
            public BindPose End;
            public float UpperLen;
            public float LowerLen;
            public Vector2 RestTargetLocal;
        }

        private struct FingerChain
        {
            public Transform Proximal;
            public Transform Mid;
            public Transform Distal;
            public BindPose ProximalBind;
            public BindPose MidBind;
            public BindPose DistalBind;
        }

        private BindPose headBind;
        private BindPose torsoBind;
        private BindPose chestLeftBind;
        private BindPose chestRightBind;
        private BindPose waistBind;
        private LimbChainBind armLeftChain;
        private LimbChainBind armRightChain;
        private LimbChainBind legLeftChain;
        private LimbChainBind legRightChain;
        private readonly FingerChain[] leftFingerChains = new FingerChain[5];
        private readonly FingerChain[] rightFingerChains = new FingerChain[5];
        private bool bindPoseCaptured;

        private void Awake()
        {
            CaptureBindPose();
        }

        public static bool SolveTwoBoneIK(
            Vector2 rootPos,
            Vector2 targetPos,
            float upperLen,
            float lowerLen,
            float bendDirSign,
            out float upperAngleDeg,
            out float elbowLocalAngleDeg)
        {
            if (!IsFinite(rootPos.x) || !IsFinite(rootPos.y)
                || !IsFinite(targetPos.x) || !IsFinite(targetPos.y)
                || !IsFinite(upperLen) || !IsFinite(lowerLen)
                || upperLen <= 1e-5f || lowerLen <= 1e-5f)
            {
                upperAngleDeg = 0f;
                elbowLocalAngleDeg = 0f;
                return false;
            }

            float sign = bendDirSign < 0f ? -1f : 1f;
            Vector2 delta = targetPos - rootPos;
            float dist = delta.magnitude;
            float baseAngleRad = dist > 1e-5f ? Mathf.Atan2(delta.y, delta.x) : 0f;

            float minReach = Mathf.Max(Mathf.Abs(upperLen - lowerLen), 1e-4f);
            float maxReach = upperLen + lowerLen;
            float d = Mathf.Clamp(dist, minReach, maxReach);

            float cosShoulder = Mathf.Clamp((d * d + upperLen * upperLen - lowerLen * lowerLen) / (2f * upperLen * d), -1f, 1f);
            float cosElbow = Mathf.Clamp((d * d - upperLen * upperLen - lowerLen * lowerLen) / (2f * upperLen * lowerLen), -1f, 1f);

            float alpha = Mathf.Acos(cosShoulder);
            float beta = Mathf.Acos(cosElbow);

            upperAngleDeg = (baseAngleRad - sign * alpha) * Mathf.Rad2Deg;
            elbowLocalAngleDeg = (sign * beta) * Mathf.Rad2Deg;
            return true;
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

            armLeftBone = Resolve(armLeftBone, lookup, "UpperArmL", "ArmLeft");
            armRightBone = Resolve(armRightBone, lookup, "UpperArmR", "ArmRight");
            elbowLeftBone = Resolve(elbowLeftBone, lookup, "ElbowL");
            elbowRightBone = Resolve(elbowRightBone, lookup, "ElbowR");
            forearmLeftBone = Resolve(forearmLeftBone, lookup, "ForearmL");
            forearmRightBone = Resolve(forearmRightBone, lookup, "ForearmR");
            wristLeftBone = Resolve(wristLeftBone, lookup, "WristL");
            wristRightBone = Resolve(wristRightBone, lookup, "WristR");
            handLeftBone = Resolve(handLeftBone, lookup, "HandL");
            handRightBone = Resolve(handRightBone, lookup, "HandR");

            ResolveFingers(handLeftBone, ref leftFingerBones);
            ResolveFingers(handRightBone, ref rightFingerBones);

            legLeftBone = Resolve(legLeftBone, lookup, "ThighL", "LegLeft");
            legRightBone = Resolve(legRightBone, lookup, "ThighR", "LegRight");
            kneeLeftBone = Resolve(kneeLeftBone, lookup, "KneeL");
            kneeRightBone = Resolve(kneeRightBone, lookup, "KneeR");
            shinLeftBone = Resolve(shinLeftBone, lookup, "ShinL");
            shinRightBone = Resolve(shinRightBone, lookup, "ShinR");
            ankleLeftBone = Resolve(ankleLeftBone, lookup, "AnkleL");
            ankleRightBone = Resolve(ankleRightBone, lookup, "AnkleR");
            footLeftBone = Resolve(footLeftBone, lookup, "FootL");
            footRightBone = Resolve(footRightBone, lookup, "FootR");

            ikAnchorHandL = Resolve(ikAnchorHandL, lookup, "IkAnchor_HandL");
            ikAnchorHandR = Resolve(ikAnchorHandR, lookup, "IkAnchor_HandR");
            ikAnchorFootL = Resolve(ikAnchorFootL, lookup, "IkAnchor_FootL");
            ikAnchorFootR = Resolve(ikAnchorFootR, lookup, "IkAnchor_FootR");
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

            armLeftChain = CaptureLimbChain(armLeftBone, elbowLeftBone, wristLeftBone, 1.18f, 1.12f);
            armRightChain = CaptureLimbChain(armRightBone, elbowRightBone, wristRightBone, 1.18f, 1.12f);
            legLeftChain = CaptureLimbChain(legLeftBone, kneeLeftBone, ankleLeftBone, 1.78f, 1.72f);
            legRightChain = CaptureLimbChain(legRightBone, kneeRightBone, ankleRightBone, 1.78f, 1.72f);

            CaptureFingers(leftFingerBones, leftFingerChains);
            CaptureFingers(rightFingerBones, rightFingerChains);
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

            ApplyArm(
                armLeftBone, elbowLeftBone, wristLeftBone, leftFingerChains,
                armLeftChain, ikAnchorHandL, maskEdgeGrabAnchorL, output, armsRestrained, isLeft: true);
            ApplyArm(
                armRightBone, elbowRightBone, wristRightBone, rightFingerChains,
                armRightChain, ikAnchorHandR, maskEdgeGrabAnchorR, output, armsRestrained, isLeft: false);

            ApplyLeg(legLeftBone, kneeLeftBone, ankleLeftBone, legLeftChain, ikAnchorFootL, output, isLeft: true);
            ApplyLeg(legRightBone, kneeRightBone, ankleRightBone, legRightChain, ikAnchorFootR, output, isLeft: false);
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
            Transform upperBone,
            Transform elbowBone,
            Transform wristBone,
            FingerChain[] fingerChains,
            in LimbChainBind chain,
            Transform ikAnchor,
            Transform maskAnchor,
            in ProceduralMotionOutput output,
            bool armsRestrained,
            bool isLeft)
        {
            if (!chain.Upper.Valid)
            {
                return;
            }

            if (elbowBone == null || wristBone == null || upperBone.parent == null)
            {
                ApplyArmLegacy(upperBone, chain.Upper, ikAnchor, maskAnchor, output, armsRestrained, isLeft);
                return;
            }

            float sideSign = isLeft ? -1f : 1f;
            float curl = isLeft ? output.LeftFingerCurl : output.RightFingerCurl;
            Transform parent = upperBone.parent;
            Vector2 rootLocal = (Vector2)chain.Upper.LocalPosition + output.MicroTremorOffset * 0.25f;

            Vector2 targetLocal;
            if (armsRestrained)
            {
                Vector2 anchorLocal = ikAnchor != null
                    ? (Vector2)parent.InverseTransformPoint(ikAnchor.position)
                    : chain.RestTargetLocal;
                float tug = Mathf.Clamp01(output.RestraintChainTension * 0.08f + output.ElbowBendAmount * 0.14f);
                targetLocal = Vector2.Lerp(anchorLocal, rootLocal, tug);
                targetLocal.y -= output.UnconsciousDroopWeight * 0.12f;
                targetLocal += output.MicroTremorOffset * 0.5f;
            }
            else
            {
                Vector2 relaxedTarget = chain.RestTargetLocal;
                if (output.UnconsciousDroopWeight > 0f)
                {
                    relaxedTarget.y -= output.UnconsciousDroopWeight * 0.14f;
                    relaxedTarget.x -= sideSign * output.UnconsciousDroopWeight * 0.14f;
                }
                else if (output.ElbowBendAmount > 0f)
                {
                    Vector2 flexedTarget = rootLocal + new Vector2(sideSign * 0.28f, -chain.UpperLen * 0.65f);
                    relaxedTarget = Vector2.Lerp(relaxedTarget, flexedTarget, output.ElbowBendAmount * 0.35f);
                }

                targetLocal = relaxedTarget;
                if (output.ArmMaskPullWeight > 0f)
                {
                    Transform maskTarget = maskAnchor != null ? maskAnchor : headBone;
                    if (maskTarget != null)
                    {
                        float pull = Mathf.Clamp01(output.ArmMaskPullWeight);
                        Vector2 maskLocal = parent.InverseTransformPoint(maskTarget.position);
                        maskLocal += new Vector2(
                            output.FingerClawFlutter * 0.035f * sideSign,
                            Mathf.Abs(output.FingerClawFlutter) * 0.025f) * pull;
                        targetLocal = Vector2.Lerp(relaxedTarget, maskLocal, pull);
                    }
                }
            }

            if (SolveTwoBoneIK(rootLocal, targetLocal, chain.UpperLen, chain.LowerLen, sideSign, out float upperDeg, out float elbowDeg))
            {
                upperBone.localPosition = new Vector3(rootLocal.x, rootLocal.y, chain.Upper.LocalPosition.z);
                upperBone.localRotation = Quaternion.Euler(0f, 0f, upperDeg + 90f);
                elbowBone.localRotation = Quaternion.Euler(0f, 0f, elbowDeg);
            }

            if (chain.End.Valid)
            {
                float wristDelta = sideSign * (output.ArmMaskPullWeight * 22f + curl * 10f - output.UnconsciousDroopWeight * 16f);
                wristBone.localRotation = chain.End.LocalRotation * Quaternion.Euler(0f, 0f, wristDelta);
            }

            bool clawingMask = !armsRestrained && output.ArmMaskPullWeight > 0.2f;
            ApplyHandFingers(fingerChains, curl, output.FingerSplay, output.FingerClawFlutter, isLeft, clawingMask);
        }

        private void ApplyArmLegacy(
            Transform bone,
            in BindPose bind,
            Transform ikAnchor,
            Transform maskAnchor,
            in ProceduralMotionOutput output,
            bool armsRestrained,
            bool isLeft)
        {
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

        private void ApplyLeg(
            Transform thighBone,
            Transform kneeBone,
            Transform ankleBone,
            in LimbChainBind chain,
            Transform ikAnchorFoot,
            in ProceduralMotionOutput output,
            bool isLeft)
        {
            if (!chain.Upper.Valid)
            {
                return;
            }

            if (kneeBone == null || ankleBone == null || thighBone.parent == null)
            {
                ApplyLegLegacy(thighBone, chain.Upper, output, isLeft);
                return;
            }

            float sideSign = isLeft ? -1f : 1f;
            Transform parent = thighBone.parent;
            Vector2 rootLocal = (Vector2)chain.Upper.LocalPosition + new Vector2(
                output.BeggingHipSway * 0.15f + output.MicroTremorOffset.x * 0.25f,
                output.MicroTremorOffset.y * 0.25f - output.UnconsciousDroopWeight * 0.04f);

            Vector2 baseTarget = ikAnchorFoot != null
                ? (Vector2)parent.InverseTransformPoint(ikAnchorFoot.position)
                : chain.RestTargetLocal;

            Vector2 toFoot = baseTarget - rootLocal;
            float baseDist = toFoot.magnitude;
            float flexPull = Mathf.Clamp(output.KneeBendAmount * 0.34f, 0f, baseDist * 0.35f);
            Vector2 targetLocal = baseDist > 1e-4f
                ? baseTarget - (toFoot / baseDist) * flexPull
                : baseTarget;
            targetLocal.x += sideSign * output.ClimaxArchAmount * 0.06f + output.MicroTremorOffset.x * 1.2f;

            // Opposite bend sign from arms so knees flare naturally outward
            if (SolveTwoBoneIK(rootLocal, targetLocal, chain.UpperLen, chain.LowerLen, -sideSign, out float thighDeg, out float kneeDeg))
            {
                thighBone.localPosition = new Vector3(rootLocal.x, rootLocal.y, chain.Upper.LocalPosition.z);
                thighBone.localRotation = Quaternion.Euler(0f, 0f, thighDeg + 90f);
                kneeBone.localRotation = Quaternion.Euler(0f, 0f, kneeDeg);
            }

            if (chain.End.Valid)
            {
                float ankleDelta = sideSign * (output.ClimaxArchAmount * 18f - output.UnconsciousDroopWeight * 12f);
                ankleBone.localRotation = chain.End.LocalRotation * Quaternion.Euler(0f, 0f, ankleDelta);
            }
        }

        private static void ApplyLegLegacy(Transform bone, in BindPose bind, in ProceduralMotionOutput output, bool isLeft)
        {
            Vector3 pos = bind.LocalPosition;
            pos.x += output.BeggingHipSway * 0.25f + output.MicroTremorOffset.x * 0.35f;
            pos.y += output.MicroTremorOffset.y * 0.35f - output.UnconsciousDroopWeight * 0.05f;
            float rotDelta = (isLeft ? 1f : -1f) * output.ClimaxArchAmount * 4f;
            bone.localPosition = pos;
            bone.localRotation = bind.LocalRotation * Quaternion.Euler(0f, 0f, rotDelta);
        }

        private static void ApplyHandFingers(
            FingerChain[] chains,
            float curl,
            float splay,
            float flutter,
            bool isLeft,
            bool clawingMask)
        {
            if (chains == null)
            {
                return;
            }

            float sideSign = isLeft ? -1f : 1f;
            bool unconsciousRelax = curl <= 0.15f;

            for (int i = 0; i < chains.Length; i++)
            {
                ref readonly FingerChain chain = ref chains[i];
                // Thumb curls opposite the 4 fingers to oppose across the palm
                float curlDir = i == 0 ? -sideSign : sideSign;
                float perFinger = FingerCurlScale[i];

                float proxDeg;
                float midDeg;
                float distalDeg;

                if (unconsciousRelax)
                {
                    float relaxOpen = 1f - Mathf.Clamp01(curl / 0.15f);
                    proxDeg = curlDir * curl * 18f * perFinger + sideSign * splay * 10f * FingerSplayBias[i];
                    midDeg = -curlDir * relaxOpen * 3f;
                    distalDeg = -curlDir * relaxOpen * 4f;
                }
                else
                {
                    float baseBend = curlDir * curl * 42f * perFinger;
                    float splayDeg = sideSign * splay * 14f * FingerSplayBias[i];
                    float flutterPhase = ((i & 1) == 0 ? 1f : -1f) * (0.75f + 0.12f * i);
                    float flutterDeg = sideSign * flutter * 9f * flutterPhase;

                    if (clawingMask)
                    {
                        proxDeg = baseBend * 0.72f + splayDeg + flutterDeg * 0.7f;
                        midDeg = baseBend * 1.50f + flutterDeg;
                        distalDeg = baseBend * 1.20f + flutterDeg * 0.9f;
                    }
                    else
                    {
                        proxDeg = baseBend + splayDeg + flutterDeg * 0.8f;
                        midDeg = baseBend * 1.35f + flutterDeg * 0.6f;
                        distalDeg = baseBend * 0.95f + flutterDeg * 0.5f;
                    }
                }

                if (chain.ProximalBind.Valid && chain.Proximal != null)
                {
                    chain.Proximal.localRotation = chain.ProximalBind.LocalRotation * Quaternion.Euler(0f, 0f, proxDeg);
                }

                if (chain.MidBind.Valid && chain.Mid != null)
                {
                    chain.Mid.localRotation = chain.MidBind.LocalRotation * Quaternion.Euler(0f, 0f, midDeg);
                }

                if (chain.DistalBind.Valid && chain.Distal != null)
                {
                    chain.Distal.localRotation = chain.DistalBind.LocalRotation * Quaternion.Euler(0f, 0f, distalDeg);
                }
            }
        }

        private static void ResolveFingers(Transform hand, ref Transform[] target)
        {
            if (target == null || target.Length != FingerNames.Length)
            {
                target = new Transform[FingerNames.Length];
            }

            if (hand == null)
            {
                return;
            }

            for (int i = 0; i < FingerNames.Length; i++)
            {
                if (target[i] == null)
                {
                    target[i] = hand.Find(FingerNames[i]);
                }
            }
        }

        private static void CaptureFingers(Transform[] fingers, FingerChain[] chains)
        {
            if (fingers == null || chains == null)
            {
                return;
            }

            int count = Mathf.Min(fingers.Length, chains.Length);
            for (int i = 0; i < count; i++)
            {
                Transform proximal = fingers[i];
                Transform mid = proximal != null ? proximal.Find(FingerNames[i] + "_Mid") : null;
                Transform distal = mid != null
                    ? mid.Find(FingerNames[i] + "_Distal")
                    : (proximal != null ? proximal.Find(FingerNames[i] + "_Distal") : null);

                chains[i] = new FingerChain
                {
                    Proximal = proximal,
                    Mid = mid,
                    Distal = distal,
                    ProximalBind = Capture(proximal),
                    MidBind = Capture(mid),
                    DistalBind = Capture(distal)
                };
            }
        }

        private static LimbChainBind CaptureLimbChain(
            Transform upper,
            Transform mid,
            Transform end,
            float defaultUpperLen,
            float defaultLowerLen)
        {
            var chain = new LimbChainBind
            {
                Upper = Capture(upper),
                Mid = Capture(mid),
                End = Capture(end),
                UpperLen = defaultUpperLen,
                LowerLen = defaultLowerLen
            };

            if (upper != null && mid != null)
            {
                float measuredUpper = mid.localPosition.magnitude;
                if (measuredUpper > 1e-4f) chain.UpperLen = measuredUpper;
            }

            if (mid != null && end != null)
            {
                float measuredLower = mid.InverseTransformPoint(end.position).magnitude;
                if (measuredLower > 1e-4f) chain.LowerLen = measuredLower;
            }

            if (upper != null && upper.parent != null && end != null)
            {
                chain.RestTargetLocal = upper.parent.InverseTransformPoint(end.position);
            }

            return chain;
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

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    }
}
