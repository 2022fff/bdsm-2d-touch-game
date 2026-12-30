using BDSMGame.Core.Animation;
using BDSMGame.Core.Physiology;
using BDSMGame.Runtime.Character;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BDSMGame.Tests.EditMode
{
    public class ProceduralMotionSolverTests
    {
        private static PhysiologySnapshot MakeSnapshot(
            ConsciousnessState consciousness = ConsciousnessState.Normal,
            ArousalState arousalState = ArousalState.Calm,
            float arousal = 0f,
            float edgeTension = 0f,
            float breathingIntensity = 30f,
            float breathingPhaseRad = Mathf.PI * 0.5f,
            float climaxIntensity = 0f,
            bool isBegging = false)
        {
            return new PhysiologySnapshot(
                arousal: arousal,
                edgeTension: edgeTension,
                edgeCount: 0,
                breathingIntensity: breathingIntensity,
                airflowCapacity: 1f,
                asphyxiation: 0f,
                effectiveSensitivity: 1f,
                climaxRemainingSeconds: climaxIntensity > 0f ? 2f : 0f,
                climaxIntensity: climaxIntensity,
                arousalState: arousalState,
                consciousnessState: consciousness,
                isBegging: isBegging,
                breathingPhaseRad: breathingPhaseRad,
                gagTriggeredThisStep: false);
        }

        [Test]
        public void StrugglingWithMask_FreeArmsReachMask_RestrainedArmsPullChains()
        {
            var solver = new ProceduralMotionSolver();
            var snapshot = MakeSnapshot(consciousness: ConsciousnessState.Struggling, breathingIntensity: 75f);

            var freeInput = new ProceduralMotionInput
            {
                Physiology = snapshot,
                ArmsRestrained = false,
                WearingMask = true,
                MaskLocked = true
            };
            var boundInput = new ProceduralMotionInput
            {
                Physiology = snapshot,
                ArmsRestrained = true,
                WearingMask = true,
                MaskLocked = true
            };

            ProceduralMotionOutput freeOut = solver.Evaluate(1.25f, freeInput);
            ProceduralMotionOutput boundOut = solver.Evaluate(1.25f, boundInput);

            Assert.That(freeOut.ArmMaskPullWeight, Is.GreaterThan(0.5f));
            Assert.That(freeOut.MaskEdgeStretchAmount, Is.GreaterThan(0f));
            Assert.That(boundOut.ArmMaskPullWeight, Is.EqualTo(0f));
            Assert.That(boundOut.RestraintChainTension, Is.GreaterThan(0.5f));
        }

        [Test]
        public void Unconscious_ZeroesStruggleAndMaskPull_AndAppliesFullDroop()
        {
            var solver = new ProceduralMotionSolver();
            var snapshot = MakeSnapshot(
                consciousness: ConsciousnessState.Unconscious,
                arousalState: ArousalState.Climax,
                climaxIntensity: 1f,
                isBegging: true);

            var input = new ProceduralMotionInput
            {
                Physiology = snapshot,
                ArmsRestrained = true,
                WearingMask = true,
                MaskLocked = true,
                GagPulse = 0.8f,
                InsertionReflexPulse = 0.9f
            };

            ProceduralMotionOutput output = solver.Evaluate(2.0f, input);

            Assert.That(output.UnconsciousDroopWeight, Is.EqualTo(1f));
            Assert.That(output.ArmMaskPullWeight, Is.EqualTo(0f));
            Assert.That(output.TorsoStruggleOffset.magnitude, Is.EqualTo(0f));
            Assert.That(output.HeadShakeAngle, Is.EqualTo(0f));
            Assert.That(output.ClimaxArchAmount, Is.EqualTo(0f));
            Assert.That(output.ChestBreathOffset, Is.EqualTo(0f));
            Assert.That(output.BeggingHipSway, Is.EqualTo(0f));
            Assert.That(output.RestraintChainTension, Is.EqualTo(0.2f).Within(1e-4f));
        }

        [Test]
        public void EyeHoleToyAnticipation_RaisesMicroTremorWithoutStimulation()
        {
            var solver = new ProceduralMotionSolver();
            var snapshot = MakeSnapshot(consciousness: ConsciousnessState.Normal, arousal: 0f, edgeTension: 0f);

            var baselineInput = new ProceduralMotionInput
            {
                Physiology = snapshot,
                EyeAnticipationLevel = 0f
            };
            var anticipatedInput = new ProceduralMotionInput
            {
                Physiology = snapshot,
                EyeAnticipationLevel = 0.85f
            };

            ProceduralMotionOutput baseline = solver.Evaluate(0.75f, baselineInput);
            ProceduralMotionOutput anticipated = solver.Evaluate(0.75f, anticipatedInput);

            Assert.That(anticipated.MicroTremorAmplitude, Is.GreaterThan(baseline.MicroTremorAmplitude + 0.001f));
        }

        [Test]
        public void ClimaxAndBegging_ProduceArchAndHipSway_WithoutNaN()
        {
            var solver = new ProceduralMotionSolver();
            var snapshot = MakeSnapshot(
                consciousness: ConsciousnessState.Gasping,
                arousalState: ArousalState.Climax,
                arousal: 100f,
                climaxIntensity: 0.9f,
                isBegging: true);

            var input = new ProceduralMotionInput
            {
                Physiology = snapshot,
                ArmsRestrained = true
            };

            ProceduralMotionOutput output = solver.Evaluate(0.37f, input);
            Assert.That(output.HasAnyNaN(), Is.False);
            Assert.That(output.ClimaxArchAmount, Is.GreaterThan(0f));
            Assert.That(Mathf.Abs(output.BeggingHipSway), Is.GreaterThan(0f));

            var nanInput = new ProceduralMotionInput
            {
                Physiology = MakeSnapshot(breathingIntensity: float.NaN, breathingPhaseRad: float.NaN, climaxIntensity: float.PositiveInfinity),
                EyeAnticipationLevel = float.NaN,
                ActiveRotorIntensity = float.NaN,
                GagPulse = float.NaN
            };
            ProceduralMotionOutput nanOutput = solver.Evaluate(float.NaN, nanInput);
            Assert.That(nanOutput.HasAnyNaN(), Is.False);
        }

        [Test]
        public void BodyBoneDriver_AppliesIdempotentlyWithoutCumulativeDrift()
        {
            var root = new GameObject("TestRig");
            try
            {
                var waist = CreateNode(root.transform, "Waist", new Vector3(0f, 0f, 0f));
                var torso = CreateNode(waist, "Torso", new Vector3(0f, 1.15f, 0f));
                var breastL = CreateNode(torso, "BreastLeft", new Vector3(-0.34f, 0.25f, 0f));
                var breastR = CreateNode(torso, "BreastRight", new Vector3(0.34f, 0.25f, 0f));
                var head = CreateNode(torso, "Head", new Vector3(0f, 1.75f, 0f));
                CreateNode(head, "MaskEdgeGrabAnchorL", new Vector3(-0.32f, -0.18f, 0f));
                CreateNode(head, "MaskEdgeGrabAnchorR", new Vector3(0.32f, -0.18f, 0f));
                var armL = CreateNode(torso, "ArmLeft", new Vector3(-1.25f, 1.25f, 0f), 42f);
                var armR = CreateNode(torso, "ArmRight", new Vector3(1.25f, 1.25f, 0f), -42f);
                var legL = CreateNode(root.transform, "LegLeft", new Vector3(-0.72f, -1.95f, 0f), -14f);
                var legR = CreateNode(root.transform, "LegRight", new Vector3(0.72f, -1.95f, 0f), 14f);
                CreateNode(root.transform, "IkAnchor_HandL", new Vector3(-2.15f, 3.35f, 0f));
                CreateNode(root.transform, "IkAnchor_HandR", new Vector3(2.15f, 3.35f, 0f));

                var driver = root.AddComponent<BodyBoneDriver>();
                driver.CaptureBindPose();

                var solver = new ProceduralMotionSolver();
                var snapshot = MakeSnapshot(
                    consciousness: ConsciousnessState.Struggling,
                    arousalState: ArousalState.Climax,
                    climaxIntensity: 0.7f,
                    isBegging: true);
                ProceduralMotionOutput output = solver.Evaluate(1.1f, new ProceduralMotionInput
                {
                    Physiology = snapshot,
                    ArmsRestrained = false,
                    WearingMask = true,
                    MaskLocked = true,
                    GagPulse = 0.4f
                });

                driver.Apply(output, armsRestrained: false);
                Vector3 torsoPos1 = torso.localPosition;
                Vector3 headPos1 = head.localPosition;
                Vector3 armLPos1 = armL.localPosition;
                Quaternion armLRot1 = armL.localRotation;
                Vector3 breastLPos1 = breastL.localPosition;
                Vector3 waistPos1 = waist.localPosition;
                Vector3 legLPos1 = legL.localPosition;

                driver.Apply(output, armsRestrained: false);
                Assert.That(torso.localPosition, Is.EqualTo(torsoPos1));
                Assert.That(head.localPosition, Is.EqualTo(headPos1));
                Assert.That(armL.localPosition, Is.EqualTo(armLPos1));
                Assert.That(armL.localRotation, Is.EqualTo(armLRot1));
                Assert.That(breastL.localPosition, Is.EqualTo(breastLPos1));
                Assert.That(waist.localPosition, Is.EqualTo(waistPos1));
                Assert.That(legL.localPosition, Is.EqualTo(legLPos1));
                Assert.That(breastR.localPosition.y, Is.GreaterThan(0.25f - 0.1f));
                Assert.That(armR.localPosition, Is.Not.EqualTo(new Vector3(1.25f, 1.25f, 0f)));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PoseXFramePrefab_HasWiredBodyBoneDriver()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Poses/Pose_XFrameRestraint.prefab");
            Assert.That(prefab, Is.Not.Null);

            var driver = prefab.GetComponent<BodyBoneDriver>();
            Assert.That(driver, Is.Not.Null);
            Assert.That(driver.HeadBone, Is.Not.Null);
            Assert.That(driver.TorsoBone, Is.Not.Null);
            Assert.That(driver.ChestLeftBone, Is.Not.Null);
            Assert.That(driver.ChestRightBone, Is.Not.Null);
            Assert.That(driver.WaistBone, Is.Not.Null);
            Assert.That(driver.ArmLeftBone, Is.Not.Null);
            Assert.That(driver.ArmRightBone, Is.Not.Null);
            Assert.That(driver.LegLeftBone, Is.Not.Null);
            Assert.That(driver.LegRightBone, Is.Not.Null);
            Assert.That(driver.IkAnchorHandL, Is.Not.Null);
            Assert.That(driver.IkAnchorHandR, Is.Not.Null);
            Assert.That(driver.MaskEdgeGrabAnchorL, Is.Not.Null);
            Assert.That(driver.MaskEdgeGrabAnchorR, Is.Not.Null);
        }

        private static Transform CreateNode(Transform parent, string name, Vector3 pos, float rotZ = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, 0f, rotZ);
            return go.transform;
        }
    }
}
