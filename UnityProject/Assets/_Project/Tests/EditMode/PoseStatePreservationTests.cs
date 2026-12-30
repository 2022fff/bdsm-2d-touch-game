using System;
using System.Collections.Generic;
using System.Linq;
using BDSMGame.Core.Animation;
using BDSMGame.Core.Equipment;
using BDSMGame.Core.Physiology;
using BDSMGame.Core.Poses;
using BDSMGame.Core.Residue;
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
    public class PoseStatePreservationTests
    {
        private readonly List<UnityEngine.Object> _created = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = _created.Count - 1; i >= 0; i--)
            {
                if (_created[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_created[i]);
                }
            }
            _created.Clear();
        }

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            if (obj != null)
            {
                _created.Add(obj);
            }
            return obj;
        }

        private GameObject CreatePoseTemplate(string name)
        {
            var root = Track(new GameObject(name));
            var rigRoot = new GameObject("RigRoot");
            rigRoot.transform.SetParent(root.transform, false);

            var waist = new GameObject("Waist");
            waist.transform.SetParent(rigRoot.transform, false);
            waist.AddComponent<SpriteRenderer>();

            var torso = new GameObject("Torso");
            torso.transform.SetParent(waist.transform, false);
            torso.AddComponent<SpriteRenderer>();

            var head = new GameObject("Head");
            head.transform.SetParent(torso.transform, false);
            head.AddComponent<SpriteRenderer>();

            var face = new GameObject("FaceBase");
            face.transform.SetParent(head.transform, false);
            face.AddComponent<SpriteRenderer>();

            var hair = new GameObject("Hair");
            hair.transform.SetParent(head.transform, false);
            hair.AddComponent<SpriteRenderer>();

            new GameObject("MouthAnchor").transform.SetParent(head.transform, false);
            new GameObject("NostrilAnchor").transform.SetParent(head.transform, false);
            new GameObject("MaskEdgeGrabAnchorL").transform.SetParent(head.transform, false);
            new GameObject("MaskEdgeGrabAnchorR").transform.SetParent(head.transform, false);

            var armL = new GameObject("ArmLeft");
            armL.transform.SetParent(torso.transform, false);
            armL.AddComponent<SpriteRenderer>();
            var armR = new GameObject("ArmRight");
            armR.transform.SetParent(torso.transform, false);
            armR.AddComponent<SpriteRenderer>();

            var ikAnchors = new GameObject("IkAnchors");
            ikAnchors.transform.SetParent(root.transform, false);
            new GameObject("IkAnchor_HandL").transform.SetParent(ikAnchors.transform, false);
            new GameObject("IkAnchor_HandR").transform.SetParent(ikAnchors.transform, false);
            new GameObject("IkAnchor_FootL").transform.SetParent(ikAnchors.transform, false);
            new GameObject("IkAnchor_FootR").transform.SetParent(ikAnchors.transform, false);

            var driver = root.AddComponent<BodyBoneDriver>();
            driver.ResolveBones();
            root.SetActive(false);
            return root;
        }

        private (GameBootstrap bootstrap, PoseRigController poseRig, PoseRigController.PoseEntry[] entries) CreateFourPoseTestRig()
        {
            var root = Track(new GameObject("PoseTestSystems"));
            var camGo = Track(new GameObject("PoseTestCamera"));
            camGo.transform.SetParent(root.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            var camRig = camGo.AddComponent<CameraRigController>();

            var garment = root.AddComponent<GarmentVisualController>();
            var vfx = root.AddComponent<AdultVfxController>();
            var audio = root.AddComponent<DynamicAudioController>();
            var toyTool = root.AddComponent<ToyToolController>();
            var hud = root.AddComponent<GameHudController>();
            var bootstrap = root.AddComponent<GameBootstrap>();
            var poseRig = root.AddComponent<PoseRigController>();

            PoseId[] poseIds =
            {
                PoseId.XFrameRestraint,
                PoseId.ChairSpread,
                PoseId.StandingRestraint,
                PoseId.FreeStanding
            };

            var entries = new PoseRigController.PoseEntry[poseIds.Length];
            for (int i = 0; i < poseIds.Length; i++)
            {
                var profile = Track(ScriptableObject.CreateInstance<PoseProfileData>());
                profile.InitializeDefaults(poseIds[i]);
                GameObject template = CreatePoseTemplate("Template_" + poseIds[i]);
                entries[i] = new PoseRigController.PoseEntry
                {
                    PoseId = poseIds[i],
                    Profile = profile,
                    Prefab = template
                };
            }

            GameObject initialInstance = Track(UnityEngine.Object.Instantiate(entries[0].Prefab));
            initialInstance.SetActive(true);
            var initialDriver = initialInstance.GetComponent<BodyBoneDriver>();

            bootstrap.ConfigureSceneReferences(camRig, initialDriver, garment, vfx, audio, toyTool, hud, entries[0].Profile, initialInstance);
            bootstrap.InitializeIfNeeded();
            poseRig.Configure(bootstrap, entries, initialInstance);

            return (bootstrap, poseRig, entries);
        }

        [Test]
        public void SwitchingAcrossAllFourPoses_PreservesPhysiology_Equipment_Residue_AndUpdatesArmRestraintMode()
        {
            var (bootstrap, poseRig, _) = CreateFourPoseTestRig();

            try
            {
                // 1. Build rich mid-session state:
                //    BaseSuit half-off 0.4f, Kigurumi + InnerDildo, BreastLeft rotor,
                //    Body/Mask/Suit residue > 0, Arousal ~70, EdgeTension ~50, Asphyxiation ~80 (Struggling).
                OutfitItemData suit = bootstrap.OutfitCatalog.First(o => o.Slot == EquipSlot.BaseSuit);
                MaskItemData kigurumi = bootstrap.MaskCatalog.First(m => m.Category == MaskCategory.Kigurumi);
                ToyItemData rotor = bootstrap.ToyCatalog.First(t => t.Category == ToyCategory.AttachableRotor);

                bootstrap.Equipment.Equip(EquipSlot.BaseSuit, suit, animate: false);
                bootstrap.Equipment.SetSuitMaterial(SuitMaterialType.Latex);
                bootstrap.Equipment.SetDragProgress(EquipSlot.BaseSuit, 0.4f);

                Assert.That(bootstrap.Toys.TryAttachRotor(AttachmentPoint.BreastLeft, rotor, 1.0f, VibePattern.Continuous), Is.True);

                // Drive EdgeTension up to ~58 while unmasked (full airflow -> Asphyxiation stays 0)
                float time = 0f;
                const float dt = 0.2f;
                for (int i = 0; i < 120 && bootstrap.LastSnapshot.EdgeTension < 58f; i++)
                {
                    time += dt;
                    bootstrap.StepFrame(dt, time, edgeLockEnabled: true, reviveRequested: false);
                }

                // Dial rotor down briefly so Arousal relaxes toward ~70 while EdgeTension holds near ~50
                bootstrap.Toys.SetRotorControl(AttachmentPoint.BreastLeft, 0f, VibePattern.Continuous);
                for (int i = 0; i < 40 && bootstrap.LastSnapshot.Arousal > 72f; i++)
                {
                    time += dt;
                    bootstrap.StepFrame(dt, time, edgeLockEnabled: false, reviveRequested: false);
                }

                // Now equip Kigurumi + InnerDildo with closed valve and step until Asphyxiation reaches ~80 (Struggling)
                bootstrap.MaskSystem.SetInteriorMouth(MaskMouthInteriorAttachment.InnerDildo, TubeRoutingMode.InternalOnly);
                bootstrap.MaskSystem.EquipMask(kigurumi, animate: false);
                bootstrap.MaskSystem.SetMaskLock(true);
                bootstrap.MaskSystem.SetAirValveOpen(0f);

                bootstrap.Toys.SetRotorControl(AttachmentPoint.BreastLeft, 0.35f, VibePattern.Continuous);
                for (int i = 0; i < 200 && bootstrap.LastSnapshot.Asphyxiation < 80f; i++)
                {
                    time += 0.05f;
                    bootstrap.StepFrame(0.05f, time, edgeLockEnabled: true, reviveRequested: false);
                }

                // Ensure Body, Mask, and Suit residue are all distinctly > 0
                bootstrap.Residue.Accumulate(BodyZone.Torso, ResidueKind.Sweat, 0.35f, bootstrap.Equipment, bootstrap.MaskSystem);
                bootstrap.Residue.Accumulate(BodyZone.Face, ResidueKind.Mucus, 0.30f, bootstrap.Equipment, bootstrap.MaskSystem);
                bootstrap.Residue.Accumulate(BodyZone.Crotch, ResidueKind.LoveJuice, 0.30f, bootstrap.Equipment, bootstrap.MaskSystem);

                PhysiologySnapshot expectedPhys = bootstrap.LastSnapshot;
                Assert.That(expectedPhys.Arousal, Is.InRange(55f, 99f), "Expected mid-session arousal.");
                Assert.That(expectedPhys.EdgeTension, Is.GreaterThanOrEqualTo(40f), "Expected mid-session edge tension.");
                Assert.That(expectedPhys.Asphyxiation, Is.InRange(75f, 95f), "Expected struggling-level asphyxiation.");
                Assert.That(expectedPhys.ConsciousnessState, Is.EqualTo(ConsciousnessState.Struggling));

                float expectedSuitProgress = bootstrap.Equipment.GetSlot(EquipSlot.BaseSuit).Progress;
                Assert.That(expectedSuitProgress, Is.EqualTo(0.4f).Within(1e-4f));

                float expectedBodySweat = bootstrap.Residue.GetTotalResidue(ResidueTarget.Body, ResidueKind.Sweat);
                float expectedMaskResidue = Mathf.Max(
                    bootstrap.Residue.GetTotalResidue(ResidueTarget.Mask, ResidueKind.Sweat, kigurumi.ItemId),
                    bootstrap.Residue.GetTotalResidue(ResidueTarget.Mask, ResidueKind.Mucus, kigurumi.ItemId));
                float expectedSuitResidue = Mathf.Max(
                    bootstrap.Residue.GetTotalResidue(ResidueTarget.Suit, ResidueKind.Sweat, suit.ItemId),
                    bootstrap.Residue.GetTotalResidue(ResidueTarget.Suit, ResidueKind.LoveJuice, suit.ItemId));

                Assert.That(expectedBodySweat, Is.GreaterThan(0f));
                Assert.That(expectedMaskResidue, Is.GreaterThan(0f));
                Assert.That(expectedSuitResidue, Is.GreaterThan(0f));
                Assert.That(bootstrap.Toys.GetAttachedRotor(AttachmentPoint.BreastLeft), Is.Not.Null);

                // 2. Switch across all 4 poses and return to XFrameRestraint
                PoseId[] sequence =
                {
                    PoseId.ChairSpread,
                    PoseId.StandingRestraint,
                    PoseId.FreeStanding,
                    PoseId.XFrameRestraint
                };

                foreach (PoseId nextPose in sequence)
                {
                    Assert.That(poseRig.SwitchPose(nextPose), Is.True, $"SwitchPose({nextPose}) should succeed.");
                    Assert.That(poseRig.ActivePoseId, Is.EqualTo(nextPose));
                    Assert.That(poseRig.ActiveProfile, Is.Not.Null);
                    Assert.That(poseRig.ActiveProfile.PoseId, Is.EqualTo(nextPose));
                    Assert.That(poseRig.ActivePoseInstance, Is.Not.Null);
                    Assert.That(bootstrap.ActivePoseProfile, Is.EqualTo(poseRig.ActiveProfile));
                    Assert.That(bootstrap.ActivePoseRoot, Is.EqualTo(poseRig.ActivePoseInstance));

                    // Strict state preservation assertions after EVERY switch
                    PhysiologySnapshot after = bootstrap.LastSnapshot;
                    Assert.That(after.Arousal, Is.EqualTo(expectedPhys.Arousal).Within(1e-5f));
                    Assert.That(after.EdgeTension, Is.EqualTo(expectedPhys.EdgeTension).Within(1e-5f));
                    Assert.That(after.Asphyxiation, Is.EqualTo(expectedPhys.Asphyxiation).Within(1e-5f));
                    Assert.That(after.ConsciousnessState, Is.EqualTo(expectedPhys.ConsciousnessState));

                    Assert.That(bootstrap.Equipment.GetSlot(EquipSlot.BaseSuit).Progress, Is.EqualTo(expectedSuitProgress).Within(1e-5f));
                    Assert.That(bootstrap.MaskSystem.ActiveMask, Is.EqualTo(kigurumi));
                    Assert.That(bootstrap.MaskSystem.MouthInteriorAttachment, Is.EqualTo(MaskMouthInteriorAttachment.InnerDildo));

                    Assert.That(bootstrap.Residue.GetTotalResidue(ResidueTarget.Body, ResidueKind.Sweat), Is.EqualTo(expectedBodySweat).Within(1e-5f));
                    float maskResNow = Mathf.Max(
                        bootstrap.Residue.GetTotalResidue(ResidueTarget.Mask, ResidueKind.Sweat, kigurumi.ItemId),
                        bootstrap.Residue.GetTotalResidue(ResidueTarget.Mask, ResidueKind.Mucus, kigurumi.ItemId));
                    float suitResNow = Mathf.Max(
                        bootstrap.Residue.GetTotalResidue(ResidueTarget.Suit, ResidueKind.Sweat, suit.ItemId),
                        bootstrap.Residue.GetTotalResidue(ResidueTarget.Suit, ResidueKind.LoveJuice, suit.ItemId));
                    Assert.That(maskResNow, Is.EqualTo(expectedMaskResidue).Within(1e-5f));
                    Assert.That(suitResNow, Is.EqualTo(expectedSuitResidue).Within(1e-5f));

                    AttachedRotorState breastRotor = bootstrap.Toys.GetAttachedRotor(AttachmentPoint.BreastLeft);
                    Assert.That(breastRotor, Is.Not.Null);
                    Assert.That(breastRotor.Toy, Is.EqualTo(rotor));
                }

                // 3. Verify FreeStanding (with Restraints unequipped) switches procedural motion to free-arm mask-pull
                bootstrap.Equipment.Unequip(EquipSlot.Restraints, animate: false);
                Assert.That(poseRig.SwitchPose(PoseId.FreeStanding), Is.True);
                Assert.That(bootstrap.ActivePoseProfile.ArmsRestrainedByPose, Is.False);
                time += 0.016f;
                bootstrap.StepFrame(0.016f, time, edgeLockEnabled: true, reviveRequested: false);
                ProceduralMotionOutput freeOutput = bootstrap.LastMotionOutput;
                Assert.That(freeOutput.HasAnyNaN(), Is.False);
                Assert.That(freeOutput.ArmMaskPullWeight, Is.GreaterThan(0f));

                // 4. Verify XFrameRestraint switches procedural motion back to restraint chain tension
                Assert.That(poseRig.SwitchPose(PoseId.XFrameRestraint), Is.True);
                Assert.That(bootstrap.ActivePoseProfile.ArmsRestrainedByPose, Is.True);
                time += 0.016f;
                bootstrap.StepFrame(0.016f, time, edgeLockEnabled: true, reviveRequested: false);
                ProceduralMotionOutput restrainedOutput = bootstrap.LastMotionOutput;
                Assert.That(restrainedOutput.HasAnyNaN(), Is.False);
                Assert.That(restrainedOutput.ArmMaskPullWeight, Is.EqualTo(0f));
                Assert.That(restrainedOutput.RestraintChainTension, Is.GreaterThan(0f));

                // 5. Missing pose entry returns false cleanly
                poseRig.Configure(bootstrap, Array.Empty<PoseRigController.PoseEntry>(), poseRig.ActivePoseInstance);
                Assert.That(poseRig.SwitchPose(PoseId.ChairSpread), Is.False);
            }
            finally
            {
                if (poseRig.ActivePoseInstance != null)
                {
                    UnityEngine.Object.DestroyImmediate(poseRig.ActivePoseInstance);
                }
            }
        }

        [Test]
        public void AllFourPosePrefabsAndProfiles_ExistAndLoadCleanly()
        {
            var expected = new (PoseId id, string name, bool arms, bool legs)[]
            {
                (PoseId.XFrameRestraint, "XFrameRestraint", true, true),
                (PoseId.ChairSpread, "ChairSpread", true, true),
                (PoseId.StandingRestraint, "StandingRestraint", true, false),
                (PoseId.FreeStanding, "FreeStanding", false, false)
            };

            string[] requiredAnchors =
            {
                "IkAnchor_HandL", "IkAnchor_HandR", "IkAnchor_FootL", "IkAnchor_FootR",
                "HeadVfxAnchor", "MouthAnchor", "NostrilAnchor", "ChestAnchor", "CrotchAnchor",
                "MaskEdgeGrabAnchorL", "MaskEdgeGrabAnchorR"
            };

            int totalZoneCount = Enum.GetValues(typeof(BodyZone)).Length;

            foreach (var (id, name, arms, legs) in expected)
            {
                string profilePath = $"Assets/_Project/Data/Poses/PoseProfile_{name}.asset";
                var profile = AssetDatabase.LoadAssetAtPath<PoseProfileData>(profilePath);
                Assert.That(profile, Is.Not.Null, $"Missing profile asset: {profilePath}");
                Assert.That(profile.PoseId, Is.EqualTo(id));
                Assert.That(profile.ArmsRestrainedByPose, Is.EqualTo(arms));
                Assert.That(profile.LegsRestrainedByPose, Is.EqualTo(legs));

                string prefabPath = $"Assets/_Project/Prefabs/Poses/Pose_{name}.prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                Assert.That(prefab, Is.Not.Null, $"Missing pose prefab: {prefabPath}");

                Assert.That(prefab.GetComponentInChildren<BodyBoneDriver>(true), Is.Not.Null, $"Missing BodyBoneDriver on {prefabPath}");

                var zones = prefab.GetComponentsInChildren<BodyZoneHitbox>(true).Select(h => h.Zone).Distinct().ToArray();
                Assert.That(zones.Length, Is.EqualTo(totalZoneCount), $"Expected all {totalZoneCount} BodyZoneHitbox zones on {prefabPath}");

                var renderers = prefab.GetComponentsInChildren<SpriteRenderer>(true);
                int expectedRenderers = id == PoseId.FreeStanding ? 76 : 77;
                Assert.That(renderers.Length, Is.EqualTo(expectedRenderers), $"Expected {expectedRenderers} SpriteRenderers on {prefabPath}");
                Assert.That(renderers.All(r => r.sprite != null), Is.True, $"All SpriteRenderers must have sprites on {prefabPath}");

                var transformNames = prefab.GetComponentsInChildren<Transform>(true).Select(t => t.name).ToHashSet();
                foreach (string anchor in requiredAnchors)
                {
                    Assert.That(transformNames.Contains(anchor), Is.True, $"Missing anchor '{anchor}' on {prefabPath}");
                }

                Transform nasalTube = prefab.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "ExternalNasalTube");
                Transform mouthTube = prefab.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "ExternalMouthTube");
                Transform dropletBurst = prefab.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "MucusDropletBurst");
                Assert.That(nasalTube?.GetComponent<LineRenderer>()?.sharedMaterial, Is.Not.Null, $"ExternalNasalTube missing sharedMaterial on {prefabPath}");
                Assert.That(mouthTube?.GetComponent<LineRenderer>()?.sharedMaterial, Is.Not.Null, $"ExternalMouthTube missing sharedMaterial on {prefabPath}");
                Assert.That(dropletBurst?.GetComponent<ParticleSystemRenderer>()?.sharedMaterial, Is.Not.Null, $"MucusDropletBurst missing sharedMaterial on {prefabPath}");
            }

            // Verify MainPlayScene.unity contains wired PoseRigController with all 4 entries
            var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/MainPlayScene.unity", OpenSceneMode.Additive);
            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                PoseRigController poseRig = roots.SelectMany(r => r.GetComponentsInChildren<PoseRigController>(true)).FirstOrDefault();
                Assert.That(poseRig, Is.Not.Null, "MainPlayScene must contain PoseRigController.");
                Assert.That(poseRig.ActivePoseId, Is.EqualTo(PoseId.XFrameRestraint));
                Assert.That(poseRig.ActiveProfile, Is.Not.Null);
                Assert.That(poseRig.ActivePoseInstance, Is.Not.Null);

                Assert.That(poseRig.SwitchPose(PoseId.ChairSpread), Is.True);
                Assert.That(poseRig.ActivePoseId, Is.EqualTo(PoseId.ChairSpread));
                Assert.That(poseRig.SwitchPose(PoseId.FreeStanding), Is.True);
                Assert.That(poseRig.ActivePoseId, Is.EqualTo(PoseId.FreeStanding));
                Assert.That(poseRig.SwitchPose(PoseId.XFrameRestraint), Is.True);
                Assert.That(poseRig.ActivePoseId, Is.EqualTo(PoseId.XFrameRestraint));
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }

        [Test]
        public void BindRig_ClearsStaleRefs_AndExcludesGarmentOverlaysFromSkinRenderers()
        {
            var host = Track(new GameObject("BindRigHygieneHost"));
            var garment = host.AddComponent<GarmentVisualController>();
            var vfx = host.AddComponent<AdultVfxController>();

            var rigA = Track(new GameObject("RigA"));
            var skinA = new GameObject("Torso");
            skinA.transform.SetParent(rigA.transform, false);
            skinA.AddComponent<SpriteRenderer>();
            var suitOverlayA = new GameObject("SuitOverlay");
            suitOverlayA.transform.SetParent(rigA.transform, false);
            var suitSrA = suitOverlayA.AddComponent<SpriteRenderer>();
            var maskOverlayA = new GameObject("MaskOverlay");
            maskOverlayA.transform.SetParent(rigA.transform, false);
            var maskSrA = maskOverlayA.AddComponent<SpriteRenderer>();
            var outerOverlayA = new GameObject("OuterGearOverlay");
            outerOverlayA.transform.SetParent(rigA.transform, false);
            var outerSrA = outerOverlayA.AddComponent<SpriteRenderer>();
            var collarOverlayA = new GameObject("CollarOverlay");
            collarOverlayA.transform.SetParent(rigA.transform, false);
            var collarSrA = collarOverlayA.AddComponent<SpriteRenderer>();
            var backdropA = new GameObject("XFrameBackdrop");
            backdropA.transform.SetParent(rigA.transform, false);
            var backdropSrA = backdropA.AddComponent<SpriteRenderer>();

            garment.BindRig(rigA.transform);
            vfx.BindRig(rigA.transform);

            // Overlay & backdrop renderers must not receive skin MaterialPropertyBlock properties from AdultVfxController
            var phys = new PhysiologySnapshot(
                arousal: 90f, edgeTension: 50f, edgeCount: 1, breathingIntensity: 60f,
                airflowCapacity: 0.5f, asphyxiation: 60f, effectiveSensitivity: 1f,
                climaxRemainingSeconds: 0f, climaxIntensity: 0f,
                arousalState: ArousalState.EdgeZone, consciousnessState: ConsciousnessState.Gasping,
                isBegging: false, breathingPhaseRad: 0f, gagTriggeredThisStep: false);
            vfx.TickVfx(0.016f, phys, null, null, null);

            var mpb = new MaterialPropertyBlock();
            skinA.GetComponent<SpriteRenderer>().GetPropertyBlock(mpb);
            Assert.That(mpb.GetFloat("_BlushAmount"), Is.GreaterThan(0f));

            suitSrA.GetPropertyBlock(mpb);
            Assert.That(mpb.GetFloat("_BlushAmount"), Is.EqualTo(0f));
            maskSrA.GetPropertyBlock(mpb);
            Assert.That(mpb.GetFloat("_BlushAmount"), Is.EqualTo(0f));
            outerSrA.GetPropertyBlock(mpb);
            Assert.That(mpb.GetFloat("_BlushAmount"), Is.EqualTo(0f));
            collarSrA.GetPropertyBlock(mpb);
            Assert.That(mpb.GetFloat("_BlushAmount"), Is.EqualTo(0f));
            backdropSrA.GetPropertyBlock(mpb);
            Assert.That(mpb.GetFloat("_BlushAmount"), Is.EqualTo(0f));

            // Rebinding to an empty RigB must clear stale refs from RigA (no stale writes to destroyed/previous RigA)
            var rigB = Track(new GameObject("RigB"));
            garment.BindRig(rigB.transform);
            vfx.BindRig(rigB.transform);

            UnityEngine.Object.DestroyImmediate(rigA);
            var equip = new EquipmentStateManager();
            var mask = new MaskSystemController(equip);
            Assert.DoesNotThrow(() => garment.ApplyVisuals(0.016f, equip, mask, null));
            Assert.DoesNotThrow(() => vfx.TickVfx(0.016f, phys, equip, mask, null));
        }
    }
}
