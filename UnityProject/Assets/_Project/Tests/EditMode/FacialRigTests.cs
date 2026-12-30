using System.Linq;
using BDSMGame.Core.Animation;
using BDSMGame.Core.Equipment;
using BDSMGame.Core.Physiology;
using BDSMGame.Core.Poses;
using BDSMGame.Core.Toys;
using BDSMGame.Runtime;
using BDSMGame.Runtime.Audio;
using BDSMGame.Runtime.Camera;
using BDSMGame.Runtime.Character;
using BDSMGame.Runtime.Equipment;
using BDSMGame.Runtime.Toys;
using BDSMGame.Runtime.UI;
using BDSMGame.Runtime.VFX;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BDSMGame.Tests.EditMode
{
    public class FacialRigTests
    {
        private static readonly string[] ExpectedFacialParts =
        {
            "BrowL", "BrowR",
            "EyeWhiteL", "EyeWhiteR",
            "PupilL", "PupilR",
            "EyeHighlightL", "EyeHighlightR",
            "EyelidL", "EyelidR",
            "FaceFlushOverlay",
            "MouthRoot", "MouthInterior", "Tongue", "UpperLip", "LowerLip", "Jaw"
        };

        private static PhysiologySnapshot MakeSnapshot(
            float arousal = 0f,
            float edgeTension = 0f,
            float breathing = 15f,
            float asphyxiation = 0f,
            float climaxIntensity = 0f,
            ArousalState arousalState = ArousalState.Calm,
            ConsciousnessState consciousnessState = ConsciousnessState.Normal,
            bool isBegging = false,
            float breathingPhaseRad = 0f)
        {
            return new PhysiologySnapshot(
                arousal, edgeTension, 0, breathing, 1f, asphyxiation, 1f,
                climaxIntensity > 0f ? 3f : 0f, climaxIntensity,
                arousalState, consciousnessState, isBegging, breathingPhaseRad, false);
        }

        [Test]
        public void OralInsertionAndInnerDildo_OpenMouthPurseLipsAndExtendTongueContinuously()
        {
            var solver = new FacialRigSolver();

            var shallowInput = new FacialRigInput
            {
                Physiology = MakeSnapshot(arousal: 40f, breathing: 35f, arousalState: ArousalState.Stimulated),
                VisionState = VisionState.Clear,
                OralInsertionActive = true,
                OralInsertionDepth01 = 0.15f,
                ManualOverride = FacialManualOverride.Default
            };
            var deepInput = shallowInput;
            deepInput.OralInsertionDepth01 = 0.90f;

            FacialRigOutput shallow = solver.Evaluate(1.0f, shallowInput);
            FacialRigOutput deep = solver.Evaluate(1.0f, deepInput);

            Assert.That(shallow.HasAnyNaN(), Is.False);
            Assert.That(deep.HasAnyNaN(), Is.False);

            Assert.That(shallow.MouthOpen, Is.GreaterThan(0.5f));
            Assert.That(shallow.MouthWidth, Is.LessThan(-0.4f));
            Assert.That(shallow.LipStretch, Is.GreaterThan(0.5f));
            Assert.That(shallow.TongueOut, Is.GreaterThan(0.2f));

            Assert.That(deep.MouthOpen, Is.GreaterThan(shallow.MouthOpen));
            Assert.That(deep.TongueOut, Is.GreaterThan(shallow.TongueOut));
            Assert.That(deep.LipStretch, Is.GreaterThan(shallow.LipStretch));

            var innerDildoInput = new FacialRigInput
            {
                Physiology = MakeSnapshot(arousal: 55f, breathing: 40f, arousalState: ArousalState.Stimulated),
                VisionState = VisionState.Peephole,
                MouthInterior = MaskMouthInteriorAttachment.InnerDildo,
                WearingMask = true,
                ManualOverride = FacialManualOverride.Default
            };
            FacialRigOutput innerDildo = solver.Evaluate(1.0f, innerDildoInput);
            Assert.That(innerDildo.HasAnyNaN(), Is.False);
            Assert.That(innerDildo.MouthOpen, Is.GreaterThan(0.5f));
            Assert.That(innerDildo.MouthWidth, Is.LessThan(-0.4f));
            Assert.That(innerDildo.LipStretch, Is.GreaterThan(0.5f));
            Assert.That(innerDildo.TongueOut, Is.GreaterThan(0.2f));

            var gagInput = new FacialRigInput
            {
                Physiology = MakeSnapshot(breathing: 30f),
                VisionState = VisionState.Clear,
                MouthExternalGagActive = true,
                ManualOverride = FacialManualOverride.Default
            };
            FacialRigOutput gagged = solver.Evaluate(1.0f, gagInput);
            Assert.That(gagged.MouthOpen, Is.GreaterThanOrEqualTo(0.5f));
        }

        [Test]
        public void EyeballGaze_TracksToyWhenVisible_CentersOnBegging_AndRollsDeadOnUnconscious()
        {
            var solver = new FacialRigSolver();
            var targetRightUp = new Vector2(0.85f, 0.45f);

            var clearInput = new FacialRigInput
            {
                Physiology = MakeSnapshot(),
                VisionState = VisionState.Clear,
                NormalizedGazeTarget = targetRightUp,
                ManualOverride = FacialManualOverride.Default
            };
            FacialRigOutput clearOut = solver.Evaluate(1.0f, clearInput);
            Assert.That(clearOut.HasAnyNaN(), Is.False);
            Assert.That(clearOut.EyeGazeOffset.x, Is.GreaterThan(0.5f));
            Assert.That(clearOut.EyeGazeOffset.y, Is.GreaterThan(0.2f));
            Assert.That(clearOut.EyeHighlightAlpha, Is.GreaterThan(0.8f));

            var peepholeInput = clearInput;
            peepholeInput.VisionState = VisionState.Peephole;
            peepholeInput.EyeAnticipationLevel = 0.6f;
            FacialRigOutput peepholeOut = solver.Evaluate(1.0f, peepholeInput);
            Assert.That(peepholeOut.EyeGazeOffset.x, Is.GreaterThan(0.4f));

            var blindInput = clearInput;
            blindInput.VisionState = VisionState.Blind;
            FacialRigOutput blindOut = solver.Evaluate(1.0f, blindInput);
            Assert.That(Mathf.Abs(blindOut.EyeGazeOffset.x), Is.LessThan(0.2f));

            var beggingInput = new FacialRigInput
            {
                Physiology = MakeSnapshot(arousal: 90f, edgeTension: 75f, arousalState: ArousalState.EdgeZone, isBegging: true),
                VisionState = VisionState.Clear,
                NormalizedGazeTarget = new Vector2(0.95f, -0.8f),
                ManualOverride = FacialManualOverride.Default
            };
            FacialRigOutput beggingOut = solver.Evaluate(1.0f, beggingInput);
            Assert.That(Mathf.Abs(beggingOut.EyeGazeOffset.x), Is.LessThan(0.15f));
            Assert.That(Mathf.Abs(beggingOut.EyeGazeOffset.y), Is.LessThan(0.2f));

            var climaxInput = new FacialRigInput
            {
                Physiology = MakeSnapshot(arousal: 100f, climaxIntensity: 0.9f, arousalState: ArousalState.Climax),
                VisionState = VisionState.Clear,
                NormalizedGazeTarget = targetRightUp,
                ManualOverride = FacialManualOverride.Default
            };
            FacialRigOutput climaxOut = solver.Evaluate(1.0f, climaxInput);
            Assert.That(climaxOut.EyeRollUp, Is.GreaterThanOrEqualTo(0.65f));

            var unconsciousInput = new FacialRigInput
            {
                Physiology = MakeSnapshot(asphyxiation: 100f, consciousnessState: ConsciousnessState.Unconscious),
                VisionState = VisionState.Clear,
                NormalizedGazeTarget = targetRightUp,
                ManualOverride = FacialManualOverride.Default
            };
            FacialRigOutput unconsciousOut = solver.Evaluate(1.0f, unconsciousInput);
            Assert.That(unconsciousOut.HasAnyNaN(), Is.False);
            Assert.That(unconsciousOut.EyeGazeOffset.magnitude, Is.LessThan(0.05f));
            Assert.That(unconsciousOut.EyeHighlightAlpha, Is.EqualTo(0f).Within(1e-5f));
            Assert.That(unconsciousOut.EyeRollUp, Is.GreaterThan(0.4f));
            Assert.That(unconsciousOut.EyelidOpen, Is.LessThanOrEqualTo(0.25f));
        }

        [Test]
        public void FaceFlushAndPallor_RespondDistinctlyToArousalVsAsphyxiationAndFear()
        {
            var solver = new FacialRigSolver();

            var arousedInput = new FacialRigInput
            {
                Physiology = MakeSnapshot(arousal: 92f, edgeTension: 65f, asphyxiation: 0f, arousalState: ArousalState.EdgeZone),
                VisionState = VisionState.Clear,
                ManualOverride = FacialManualOverride.Default
            };
            FacialRigOutput aroused = solver.Evaluate(1.0f, arousedInput);
            Assert.That(aroused.FaceFlush, Is.GreaterThan(0.55f));
            Assert.That(aroused.FacePallor, Is.LessThan(0.05f));
            Assert.That(aroused.LipCyanosis, Is.LessThan(0.05f));

            var asphyxInput = new FacialRigInput
            {
                Physiology = MakeSnapshot(arousal: 10f, asphyxiation: 88f, consciousnessState: ConsciousnessState.Struggling),
                VisionState = VisionState.Clear,
                ManualOverride = FacialManualOverride.Default
            };
            FacialRigOutput asphyx = solver.Evaluate(1.0f, asphyxInput);
            Assert.That(asphyx.FacePallor, Is.GreaterThan(0.65f));
            Assert.That(asphyx.LipCyanosis, Is.GreaterThan(0.55f));

            var fearInput = new FacialRigInput
            {
                Physiology = MakeSnapshot(arousal: 0f, asphyxiation: 0f),
                VisionState = VisionState.Clear,
                EyeAnticipationLevel = 0.9f,
                ManualOverride = FacialManualOverride.Default
            };
            FacialRigOutput fear = solver.Evaluate(1.0f, fearInput);
            Assert.That(fear.FacePallor, Is.GreaterThan(0.2f));
            Assert.That(fear.EyelidOpen, Is.GreaterThan(1.05f));
        }

        [Test]
        public void ManualOverride_DrivesIndependentMouthAndEyelidParameters()
        {
            var solver = new FacialRigSolver();

            var input = new FacialRigInput
            {
                Physiology = MakeSnapshot(),
                VisionState = VisionState.Clear,
                NormalizedGazeTarget = new Vector2(0.9f, 0.9f),
                ManualOverride = new FacialManualOverride
                {
                    Enabled = true,
                    CursorGazeFollow = false,
                    MouthOpenOverride = 0.77f,
                    MouthWidthOverride = -0.62f,
                    TongueOutOverride = 0.54f,
                    EyelidOpenOverride = 0.35f,
                    ManualGazeOverride = new Vector2(-0.5f, 0.25f)
                }
            };

            FacialRigOutput output = solver.Evaluate(1.0f, input);
            Assert.That(output.HasAnyNaN(), Is.False);
            Assert.That(output.MouthOpen, Is.EqualTo(0.77f).Within(1e-4f));
            Assert.That(output.MouthWidth, Is.EqualTo(-0.62f).Within(1e-4f));
            Assert.That(output.TongueOut, Is.EqualTo(0.54f).Within(1e-4f));
            Assert.That(output.EyelidOpen, Is.EqualTo(0.35f).Within(1e-4f));
            Assert.That(output.EyeGazeOffset.x, Is.EqualTo(-0.5f).Within(1e-4f));
            Assert.That(output.EyeGazeOffset.y, Is.EqualTo(0.25f).Within(1e-4f));

            // NaN inputs never leak into output
            var nanInput = input;
            nanInput.ManualOverride.MouthOpenOverride = float.NaN;
            nanInput.NormalizedGazeTarget = new Vector2(float.PositiveInfinity, float.NaN);
            FacialRigOutput safe = solver.Evaluate(float.NaN, nanInput);
            Assert.That(safe.HasAnyNaN(), Is.False);
        }

        [Test]
        public void AllFourPosePrefabs_HaveArticulatedFacialParts_AndFacialRigControllerAppliesIdempotently()
        {
            string[] poseNames = { "XFrameRestraint", "ChairSpread", "StandingRestraint", "FreeStanding" };
            var solver = new FacialRigSolver();

            var controllerHost = new GameObject("FacialRigControllerHost");
            try
            {
                var controller = controllerHost.AddComponent<FacialRigController>();

                foreach (string poseName in poseNames)
                {
                    string prefabPath = $"Assets/_Project/Prefabs/Poses/Pose_{poseName}.prefab";
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                    Assert.That(prefab, Is.Not.Null, $"Missing pose prefab: {prefabPath}");

                    GameObject instance = UnityEngine.Object.Instantiate(prefab);
                    try
                    {
                        Transform faceBase = instance.GetComponentsInChildren<Transform>(true)
                            .FirstOrDefault(t => t.name == "FaceBase");
                        Assert.That(faceBase, Is.Not.Null, $"Missing FaceBase on {prefabPath}");

                        var faceDescendants = faceBase.GetComponentsInChildren<Transform>(true)
                            .ToDictionary(t => t.name, t => t);
                        foreach (string part in ExpectedFacialParts)
                        {
                            Assert.That(faceDescendants.ContainsKey(part), Is.True, $"Missing facial part '{part}' under Head/FaceBase on {prefabPath}");
                        }

                        controller.BindRig(instance);

                        var oralOutput = solver.Evaluate(1.2f, new FacialRigInput
                        {
                            Physiology = MakeSnapshot(arousal: 80f, asphyxiation: 70f, arousalState: ArousalState.EdgeZone),
                            VisionState = VisionState.Clear,
                            OralInsertionActive = true,
                            OralInsertionDepth01 = 0.75f,
                            NormalizedGazeTarget = new Vector2(0.7f, -0.3f),
                            ManualOverride = FacialManualOverride.Default
                        });

                        controller.Apply(oralOutput);

                        Vector3 pupilPos1 = faceDescendants["PupilL"].localPosition;
                        Vector3 browPos1 = faceDescendants["BrowL"].localPosition;
                        Vector3 upperLipPos1 = faceDescendants["UpperLip"].localPosition;
                        Vector3 lowerLipPos1 = faceDescendants["LowerLip"].localPosition;
                        Vector3 tongueScale1 = faceDescendants["Tongue"].localScale;
                        float flushAlpha1 = faceDescendants["FaceFlushOverlay"].GetComponent<SpriteRenderer>().color.a;

                        // Re-applying identical output must be 100% idempotent (no drift)
                        controller.Apply(oralOutput);

                        Assert.That(faceDescendants["PupilL"].localPosition, Is.EqualTo(pupilPos1));
                        Assert.That(faceDescendants["BrowL"].localPosition, Is.EqualTo(browPos1));
                        Assert.That(faceDescendants["UpperLip"].localPosition, Is.EqualTo(upperLipPos1));
                        Assert.That(faceDescendants["LowerLip"].localPosition, Is.EqualTo(lowerLipPos1));
                        Assert.That(faceDescendants["Tongue"].localScale, Is.EqualTo(tongueScale1));
                        Assert.That(faceDescendants["FaceFlushOverlay"].GetComponent<SpriteRenderer>().color.a, Is.EqualTo(flushAlpha1).Within(1e-5f));
                        Assert.That(flushAlpha1, Is.GreaterThan(0.3f));

                        // Unconscious must zero eye highlights
                        var unconsciousOutput = solver.Evaluate(2.0f, new FacialRigInput
                        {
                            Physiology = MakeSnapshot(asphyxiation: 100f, consciousnessState: ConsciousnessState.Unconscious),
                            VisionState = VisionState.Clear,
                            ManualOverride = FacialManualOverride.Default
                        });
                        controller.Apply(unconsciousOutput);
                        Assert.That(faceDescendants["EyeHighlightL"].GetComponent<SpriteRenderer>().color.a, Is.EqualTo(0f).Within(1e-5f));
                        Assert.That(faceDescendants["EyeHighlightR"].GetComponent<SpriteRenderer>().color.a, Is.EqualTo(0f).Within(1e-5f));
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(instance);
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(controllerHost);
            }
        }

        [Test]
        public void ShaderVfxAndMainScene_SupportFaceTone_AndExcludeFacialOverlaysFromSkinRenderers()
        {
            Shader skinShader = Shader.Find("BDSMGame/CharacterSkin2D");
            Assert.That(skinShader, Is.Not.Null);
            Assert.That(skinShader.FindPropertyIndex("_FaceFlushAmount"), Is.GreaterThanOrEqualTo(0));
            Assert.That(skinShader.FindPropertyIndex("_FacePallorAmount"), Is.GreaterThanOrEqualTo(0));
            Assert.That(skinShader.FindPropertyIndex("_LipCyanosisAmount"), Is.GreaterThanOrEqualTo(0));

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Poses/Pose_XFrameRestraint.prefab");
            Assert.That(prefab, Is.Not.Null);

            var instance = UnityEngine.Object.Instantiate(prefab);
            var host = new GameObject("VfxFaceToneHost");
            try
            {
                var vfx = host.AddComponent<AdultVfxController>();
                vfx.BindRig(instance.transform);
                vfx.SetFaceTone(0.8f, 0.7f, 0.9f);
                vfx.TickVfx(0.016f, MakeSnapshot(arousal: 85f, asphyxiation: 70f), null, null, null);

                var mpb = new MaterialPropertyBlock();
                var faceBaseSr = instance.GetComponentsInChildren<Transform>(true)
                    .First(t => t.name == "FaceBase").GetComponent<SpriteRenderer>();
                faceBaseSr.GetPropertyBlock(mpb);
                Assert.That(mpb.GetFloat("_FaceFlushAmount"), Is.EqualTo(0.8f).Within(1e-4f));
                Assert.That(mpb.GetFloat("_FacePallorAmount"), Is.EqualTo(0.7f).Within(1e-4f));
                Assert.That(mpb.GetFloat("_LipCyanosisAmount"), Is.EqualTo(0f).Within(1e-5f));

                var torsoSr = instance.GetComponentsInChildren<Transform>(true)
                    .First(t => t.name == "Torso").GetComponent<SpriteRenderer>();
                torsoSr.GetPropertyBlock(mpb);
                Assert.That(mpb.GetFloat("_BlushAmount"), Is.GreaterThan(0f));
                Assert.That(mpb.GetFloat("_FaceFlushAmount"), Is.EqualTo(0f).Within(1e-5f));
                Assert.That(mpb.GetFloat("_FacePallorAmount"), Is.EqualTo(0f).Within(1e-5f));
                Assert.That(mpb.GetFloat("_LipCyanosisAmount"), Is.EqualTo(0f).Within(1e-5f));

                foreach (string lipName in new[] { "UpperLip", "LowerLip" })
                {
                    var lipSr = instance.GetComponentsInChildren<Transform>(true)
                        .First(t => t.name == lipName).GetComponent<SpriteRenderer>();
                    lipSr.GetPropertyBlock(mpb);
                    Assert.That(mpb.GetFloat("_LipCyanosisAmount"), Is.EqualTo(0.9f).Within(1e-4f));
                    Assert.That(mpb.GetFloat("_FaceFlushAmount"), Is.EqualTo(0f).Within(1e-5f));
                    Assert.That(mpb.GetFloat("_FacePallorAmount"), Is.EqualTo(0f).Within(1e-5f));
                    Assert.That(mpb.GetFloat("_BlushAmount"), Is.EqualTo(0f).Within(1e-5f));
                }

                string[] excludedOverlays = { "EyeWhiteL", "PupilL", "EyeHighlightL", "BrowL", "MouthInterior", "Tongue", "FaceFlushOverlay" };
                foreach (string name in excludedOverlays)
                {
                    var sr = instance.GetComponentsInChildren<Transform>(true)
                        .First(t => t.name == name).GetComponent<SpriteRenderer>();
                    sr.GetPropertyBlock(mpb);
                    Assert.That(mpb.GetFloat("_BlushAmount"), Is.EqualTo(0f).Within(1e-5f), $"{name} should not receive skin _BlushAmount");
                    Assert.That(mpb.GetFloat("_FaceFlushAmount"), Is.EqualTo(0f).Within(1e-5f), $"{name} should not receive skin _FaceFlushAmount");
                    Assert.That(mpb.GetFloat("_FacePallorAmount"), Is.EqualTo(0f).Within(1e-5f), $"{name} should not receive skin _FacePallorAmount");
                    Assert.That(mpb.GetFloat("_LipCyanosisAmount"), Is.EqualTo(0f).Within(1e-5f), $"{name} should not receive skin _LipCyanosisAmount");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
                UnityEngine.Object.DestroyImmediate(instance);
            }

            var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/MainPlayScene.unity", OpenSceneMode.Additive);
            try
            {
                GameBootstrap bootstrap = scene.GetRootGameObjects()
                    .SelectMany(r => r.GetComponentsInChildren<GameBootstrap>(true)).FirstOrDefault();
                Assert.That(bootstrap, Is.Not.Null);
                Assert.That(bootstrap.FacialRig, Is.Not.Null, "MainPlayScene GameSystems must wire FacialRigController on GameBootstrap.");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }
    }
}
