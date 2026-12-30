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

        [Test]
        public void SolveTwoBoneIK_ReachesTargetAndClampsExtremeDistancesWithoutNaN()
        {
            Vector2 root = new Vector2(-0.68f, 1.87f);
            Vector2 target = new Vector2(-0.32f, 2.72f);
            const float upperLen = 1.18f;
            const float lowerLen = 1.12f;

            Assert.That(BodyBoneDriver.SolveTwoBoneIK(root, target, upperLen, lowerLen, -1f, out float upperNeg, out float elbowNeg), Is.True);
            Assert.That(BodyBoneDriver.SolveTwoBoneIK(root, target, upperLen, lowerLen, 1f, out float upperPos, out float elbowPos), Is.True);

            Vector2 endNeg = ReconstructEndEffector(root, upperLen, lowerLen, upperNeg, elbowNeg);
            Vector2 endPos = ReconstructEndEffector(root, upperLen, lowerLen, upperPos, elbowPos);
            Assert.That(Vector2.Distance(endNeg, target), Is.LessThanOrEqualTo(0.02f));
            Assert.That(Vector2.Distance(endPos, target), Is.LessThanOrEqualTo(0.02f));
            Assert.That(Mathf.Sign(elbowNeg), Is.Not.EqualTo(Mathf.Sign(elbowPos)));

            // Zero-distance target (equal and unequal segment lengths)
            Assert.That(BodyBoneDriver.SolveTwoBoneIK(root, root, 1.1f, 1.1f, 1f, out float uZero, out float eZero), Is.True);
            Assert.That(float.IsNaN(uZero) || float.IsInfinity(uZero), Is.False);
            Assert.That(float.IsNaN(eZero) || float.IsInfinity(eZero), Is.False);

            // Closer than |upperLen - lowerLen|
            Assert.That(BodyBoneDriver.SolveTwoBoneIK(Vector2.zero, new Vector2(0.15f, 0f), 1.5f, 0.8f, 1f, out float uClose, out float eClose), Is.True);
            Assert.That(float.IsNaN(uClose) || float.IsInfinity(uClose), Is.False);
            Assert.That(float.IsNaN(eClose) || float.IsInfinity(eClose), Is.False);

            // Over-extended target beyond upperLen + lowerLen
            Assert.That(BodyBoneDriver.SolveTwoBoneIK(root, root + new Vector2(8f, 6f), upperLen, lowerLen, -1f, out float uFar, out float eFar), Is.True);
            Assert.That(float.IsNaN(uFar) || float.IsInfinity(uFar), Is.False);
            Assert.That(float.IsNaN(eFar) || float.IsInfinity(eFar), Is.False);
            Assert.That(Mathf.Abs(eFar), Is.LessThan(1f));
        }

        [Test]
        public void StruggleVsUnconscious_FingersClenchAndClawDuringStruggle_AndRelaxOpenOnUnconscious()
        {
            var solver = new ProceduralMotionSolver();

            var struggleSnap = MakeSnapshot(consciousness: ConsciousnessState.Struggling, breathingIntensity: 85f);
            ProceduralMotionOutput freeMaskStruggle = solver.Evaluate(1.25f, new ProceduralMotionInput
            {
                Physiology = struggleSnap,
                ArmsRestrained = false,
                WearingMask = true,
                MaskLocked = true
            });
            Assert.That(freeMaskStruggle.HasAnyNaN(), Is.False);
            Assert.That(freeMaskStruggle.LeftFingerCurl, Is.GreaterThanOrEqualTo(0.75f));
            Assert.That(freeMaskStruggle.RightFingerCurl, Is.GreaterThanOrEqualTo(0.75f));
            Assert.That(Mathf.Abs(freeMaskStruggle.FingerClawFlutter), Is.GreaterThan(0f));
            Assert.That(freeMaskStruggle.ElbowBendAmount, Is.GreaterThan(0.5f));

            ProceduralMotionOutput boundStruggle = solver.Evaluate(1.25f, new ProceduralMotionInput
            {
                Physiology = struggleSnap,
                ArmsRestrained = true,
                WearingMask = true,
                MaskLocked = true
            });
            Assert.That(boundStruggle.HasAnyNaN(), Is.False);
            Assert.That(boundStruggle.LeftFingerCurl, Is.GreaterThanOrEqualTo(0.7f));
            Assert.That(boundStruggle.RightFingerCurl, Is.GreaterThanOrEqualTo(0.7f));

            ProceduralMotionOutput climaxOut = solver.Evaluate(0.8f, new ProceduralMotionInput
            {
                Physiology = MakeSnapshot(
                    consciousness: ConsciousnessState.Gasping,
                    arousalState: ArousalState.Climax,
                    arousal: 100f,
                    climaxIntensity: 0.9f),
                ArmsRestrained = true
            });
            Assert.That(climaxOut.HasAnyNaN(), Is.False);
            Assert.That(climaxOut.KneeBendAmount, Is.GreaterThan(0.25f));
            Assert.That(climaxOut.LeftFingerCurl, Is.GreaterThan(0.5f));

            ProceduralMotionOutput unconsciousOut = solver.Evaluate(2.0f, new ProceduralMotionInput
            {
                Physiology = MakeSnapshot(
                    consciousness: ConsciousnessState.Unconscious,
                    arousalState: ArousalState.Climax,
                    climaxIntensity: 1f),
                ArmsRestrained = false,
                WearingMask = true
            });
            Assert.That(unconsciousOut.HasAnyNaN(), Is.False);
            Assert.That(unconsciousOut.LeftFingerCurl, Is.LessThanOrEqualTo(0.12f));
            Assert.That(unconsciousOut.RightFingerCurl, Is.LessThanOrEqualTo(0.12f));
            Assert.That(unconsciousOut.FingerClawFlutter, Is.EqualTo(0f));
            Assert.That(unconsciousOut.ElbowBendAmount, Is.InRange(0.2f, 0.4f));
            Assert.That(unconsciousOut.KneeBendAmount, Is.InRange(0.2f, 0.4f));
            Assert.That(unconsciousOut.LeftFingerCurl, Is.LessThan(freeMaskStruggle.LeftFingerCurl));
        }

        [Test]
        public void AllFourPosePrefabs_ContainArticulatedElbowsKneesHandsAndFiveFingersPerHand()
        {
            string[] prefabPaths =
            {
                "Assets/_Project/Prefabs/Poses/Pose_XFrameRestraint.prefab",
                "Assets/_Project/Prefabs/Poses/Pose_ChairSpread.prefab",
                "Assets/_Project/Prefabs/Poses/Pose_StandingRestraint.prefab",
                "Assets/_Project/Prefabs/Poses/Pose_FreeStanding.prefab"
            };
            string[] fingerNames =
            {
                "Finger_Thumb", "Finger_Index", "Finger_Middle", "Finger_Ring", "Finger_Pinky"
            };

            var solver = new ProceduralMotionSolver();
            ProceduralMotionOutput struggleOut = solver.Evaluate(1.1f, new ProceduralMotionInput
            {
                Physiology = MakeSnapshot(
                    consciousness: ConsciousnessState.Struggling,
                    arousalState: ArousalState.Climax,
                    climaxIntensity: 0.85f),
                ArmsRestrained = false,
                WearingMask = true,
                MaskLocked = true
            });
            ProceduralMotionOutput unconsciousOut = solver.Evaluate(2.0f, new ProceduralMotionInput
            {
                Physiology = MakeSnapshot(consciousness: ConsciousnessState.Unconscious),
                ArmsRestrained = false,
                WearingMask = true
            });

            foreach (string path in prefabPaths)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.That(prefab, Is.Not.Null, $"Missing prefab: {path}");

                GameObject instance = Object.Instantiate(prefab);
                try
                {
                    var driver = instance.GetComponent<BodyBoneDriver>();
                    Assert.That(driver, Is.Not.Null, $"Missing BodyBoneDriver on {path}");
                    driver.CaptureBindPose();

                    Assert.That(driver.ElbowLeftBone, Is.Not.Null, $"Missing ElbowL on {path}");
                    Assert.That(driver.ElbowRightBone, Is.Not.Null, $"Missing ElbowR on {path}");
                    Assert.That(driver.KneeLeftBone, Is.Not.Null, $"Missing KneeL on {path}");
                    Assert.That(driver.KneeRightBone, Is.Not.Null, $"Missing KneeR on {path}");
                    Assert.That(driver.HandLeftBone, Is.Not.Null, $"Missing HandL on {path}");
                    Assert.That(driver.HandRightBone, Is.Not.Null, $"Missing HandR on {path}");

                    foreach (string fingerName in fingerNames)
                    {
                        Assert.That(driver.HandLeftBone.Find(fingerName), Is.Not.Null, $"Missing {fingerName} under HandL on {path}");
                        Assert.That(driver.HandRightBone.Find(fingerName), Is.Not.Null, $"Missing {fingerName} under HandR on {path}");
                    }

                    // Bind-pose Finger_Thumb tip must fan outward away from Finger_Middle (never crossing inward over palm center)
                    AssertThumbFansOutward(driver.HandLeftBone, path, "HandL");
                    AssertThumbFansOutward(driver.HandRightBone, path, "HandR");

                    driver.Apply(struggleOut, armsRestrained: false);
                    Quaternion elbowLStruggle = driver.ElbowLeftBone.localRotation;
                    Quaternion kneeLStruggle = driver.KneeLeftBone.localRotation;
                    Quaternion indexLStruggle = driver.HandLeftBone.Find("Finger_Index").localRotation;

                    // Idempotency: re-applying identical output produces zero drift
                    driver.Apply(struggleOut, armsRestrained: false);
                    Assert.That(driver.ElbowLeftBone.localRotation, Is.EqualTo(elbowLStruggle), $"ElbowL drifted on {path}");
                    Assert.That(driver.KneeLeftBone.localRotation, Is.EqualTo(kneeLStruggle), $"KneeL drifted on {path}");
                    Assert.That(driver.HandLeftBone.Find("Finger_Index").localRotation, Is.EqualTo(indexLStruggle), $"Finger_Index drifted on {path}");

                    // Switching to Unconscious visibly relaxes elbows, knees, and fingers
                    driver.Apply(unconsciousOut, armsRestrained: false);
                    Assert.That(Quaternion.Angle(driver.ElbowLeftBone.localRotation, elbowLStruggle), Is.GreaterThan(1f), $"ElbowL should move between struggle and unconscious on {path}");
                    Assert.That(Quaternion.Angle(driver.KneeLeftBone.localRotation, kneeLStruggle), Is.GreaterThan(0.5f), $"KneeL should move between struggle and unconscious on {path}");
                    Assert.That(Quaternion.Angle(driver.HandLeftBone.Find("Finger_Index").localRotation, indexLStruggle), Is.GreaterThan(5f), $"Finger_Index should relax between struggle and unconscious on {path}");
                }
                finally
                {
                    Object.DestroyImmediate(instance);
                }
            }
        }

        private static void AssertThumbFansOutward(Transform hand, string prefabPath, string handLabel)
        {
            Transform thumb = hand.Find("Finger_Thumb");
            Transform middle = hand.Find("Finger_Middle");
            Vector3 thumbBase = thumb.localPosition;
            Vector3 thumbTip = thumbBase + (thumb.localRotation * (Vector3.down * 0.3f));
            float baseDistX = Mathf.Abs(thumbBase.x - middle.localPosition.x);
            float tipDistX = Mathf.Abs(thumbTip.x - middle.localPosition.x);
            Assert.That(tipDistX, Is.GreaterThan(baseDistX), $"{handLabel} Finger_Thumb tip should fan outward away from Finger_Middle on {prefabPath}");
        }

        private static Vector2 ReconstructEndEffector(Vector2 root, float upperLen, float lowerLen, float upperDeg, float elbowLocalDeg)
        {
            float uRad = upperDeg * Mathf.Deg2Rad;
            Vector2 elbow = root + new Vector2(Mathf.Cos(uRad), Mathf.Sin(uRad)) * upperLen;
            float totalRad = (upperDeg + elbowLocalDeg) * Mathf.Deg2Rad;
            return elbow + new Vector2(Mathf.Cos(totalRad), Mathf.Sin(totalRad)) * lowerLen;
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
