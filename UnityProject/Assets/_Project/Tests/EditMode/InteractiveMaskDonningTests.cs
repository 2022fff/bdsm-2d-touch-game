using System.Collections.Generic;
using System.Linq;
using BDSMGame.Core.Audio;
using BDSMGame.Core.Equipment;
using BDSMGame.Core.Physiology;
using BDSMGame.Core.Physics;
using BDSMGame.Core.Poses;
using BDSMGame.Core.Residue;
using BDSMGame.Runtime;
using BDSMGame.Runtime.Audio;
using BDSMGame.Runtime.Camera;
using BDSMGame.Runtime.Character;
using BDSMGame.Runtime.Equipment;
using BDSMGame.Runtime.Toys;
using BDSMGame.Runtime.UI;
using BDSMGame.Runtime.VFX;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace BDSMGame.Tests.EditMode
{
    public class InteractiveMaskDonningTests
    {
        private readonly List<Object> _createdObjects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _createdObjects.Count; i++)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }
            _createdObjects.Clear();
        }

        private MaskItemData CreateMask(
            string id,
            MaskCategory category,
            MaskSubType subType,
            bool fixedExpression = false)
        {
            var mask = MaskItemData.CreateRuntime(
                id,
                id,
                category,
                subType,
                0,
                SuitMaterialType.Latex,
                0.7f,
                fixedExpression,
                true,
                MouthApertureMode.Openable,
                hasAirValve: true);
            _createdObjects.Add(mask);
            return mask;
        }

        [Test]
        public void SoftMaskTopDownAndRimRoll_LiftsLimpInsertsInteriorAttachments_AndSeatsOnHead()
        {
            var equipment = new EquipmentStateManager();
            var masks = new MaskSystemController(equipment);
            var controller = new InteractiveMaskDonningController(equipment, masks);
            var femaleMask = CreateMask("female_western", MaskCategory.FemaleMask, MaskSubType.FemaleWestern);

            masks.SetInteriorNasal(MaskNasalAttachment.NasalBreathingTube, TubeRoutingMode.External);
            masks.SetInteriorMouth(MaskMouthInteriorAttachment.InnerDildo, TubeRoutingMode.InternalOnly);

            var reflexes = new List<MaskInteriorReflexType>();
            int completedCount = 0;
            controller.OnManualInsertionReflex += (reflex, _) => reflexes.Add(reflex);
            controller.OnDonningCompleted += () => completedCount++;

            controller.BeginSession(femaleMask, DonningViewMode.SideProfile);
            Assert.That(controller.IsSessionOpen, Is.True);
            Assert.That(controller.IsHardClamshell, Is.False);
            Assert.That(controller.Stage, Is.EqualTo(DonningStage.IdleInTray));
            Assert.That(equipment.IsSlotEquipped(EquipSlot.HoodMask), Is.False);

            for (int i = 0; i < 60; i++)
            {
                controller.Step(1f / 60f);
            }

            Assert.That(controller.SoftMaskSim.DroopAmount, Is.GreaterThan(0.25f));
            Assert.That(
                controller.NasalChainSim.Nodes[controller.NasalChainSim.SegmentCount].y,
                Is.LessThan(controller.NasalChainSim.Nodes[0].y - 0.3f));
            Assert.That(
                controller.MouthChainSim.Nodes[controller.MouthChainSim.SegmentCount].y,
                Is.LessThan(controller.MouthChainSim.Nodes[0].y - 0.25f));
            Assert.That(controller.RequiredMouthOpen01, Is.EqualTo(0f));

            Assert.That(controller.BeginPointerDrag(controller.SoftOrFrontPos), Is.EqualTo(DonningGrabPart.SoftMask));
            Assert.That(controller.Stage, Is.EqualTo(DonningStage.Carrying));

            // Bring mask near face so nasal tube and inner dildo insert.
            Vector2 faceApproach = new Vector2(0.48f, -0.10f);
            for (int i = 1; i <= 10; i++)
            {
                Vector2 prev = controller.SoftOrFrontPos;
                Vector2 next = Vector2.Lerp(new Vector2(1.65f, 0.65f), faceApproach, i / 10f);
                controller.UpdatePointerDrag(next, next - prev);
                controller.Step(1f / 60f);
            }

            Assert.That(controller.NasalInsertion01, Is.GreaterThanOrEqualTo(0.45f));
            Assert.That(controller.MouthInsertion01, Is.GreaterThanOrEqualTo(0.45f));
            Assert.That(controller.RequiredMouthOpen01, Is.GreaterThan(0.5f));
            Assert.That(reflexes, Does.Contain(MaskInteriorReflexType.NasalTubeInsertion));
            Assert.That(reflexes, Does.Contain(MaskInteriorReflexType.InnerDildoInsertion));
            Assert.That(controller.Stage, Is.Not.EqualTo(DonningStage.Seated));
            Assert.That(completedCount, Is.EqualTo(0));

            // Lift above crown and pull straight down in TopDownPull mode.
            Vector2 crownStart = new Vector2(0.0f, 0.95f);
            controller.UpdatePointerDrag(crownStart, crownStart - controller.SoftOrFrontPos);
            controller.Step(1f / 60f);

            for (int i = 1; i <= 10; i++)
            {
                Vector2 prev = controller.SoftOrFrontPos;
                Vector2 next = Vector2.Lerp(crownStart, new Vector2(0.0f, 0.05f), i / 10f);
                controller.UpdatePointerDrag(next, next - prev);
                controller.Step(1f / 60f);
            }

            Assert.That(controller.SoftWrapProgress01, Is.EqualTo(1f).Within(0.001f));
            Assert.That(controller.Stage, Is.EqualTo(DonningStage.Seated));
            Assert.That(completedCount, Is.EqualTo(1));
            Assert.That(equipment.IsSlotEquipped(EquipSlot.HoodMask), Is.True);
            Assert.That(masks.ActiveMask, Is.EqualTo(femaleMask));

            // Verify RimRollOver mode completes cleanly as well.
            controller.BeginSession(femaleMask, DonningViewMode.SideProfile);
            controller.SoftGesture = SoftDonningGesture.RimRollOver;
            Assert.That(controller.BeginPointerDrag(controller.SoftOrFrontPos), Is.EqualTo(DonningGrabPart.SoftMask));

            Vector2 chinStart = new Vector2(0.15f, -0.65f);
            controller.UpdatePointerDrag(chinStart, chinStart - controller.SoftOrFrontPos);
            controller.Step(1f / 60f);

            for (int i = 1; i <= 12; i++)
            {
                Vector2 prev = controller.SoftOrFrontPos;
                Vector2 next = Vector2.Lerp(chinStart, new Vector2(0.05f, 0.55f), i / 12f);
                controller.UpdatePointerDrag(next, next - prev);
                controller.Step(1f / 60f);
            }

            Assert.That(controller.SoftWrapProgress01, Is.EqualTo(1f).Within(0.001f));
            Assert.That(controller.Stage, Is.EqualTo(DonningStage.Seated));
            Assert.That(completedCount, Is.EqualTo(2));
            Assert.That(equipment.IsSlotEquipped(EquipSlot.HoodMask), Is.True);
        }

        [Test]
        public void KigurumiClamshell_RequiresBothFrontAndBackHalvesToClampBeforeSeating()
        {
            var equipment = new EquipmentStateManager();
            var masks = new MaskSystemController(equipment);
            var controller = new InteractiveMaskDonningController(equipment, masks);
            var kigMask = CreateMask("kig_anime", MaskCategory.Kigurumi, MaskSubType.KigurumiAnime, fixedExpression: true);

            masks.SetInteriorMouth(MaskMouthInteriorAttachment.InnerDildo, TubeRoutingMode.InternalOnly);

            var reflexes = new List<MaskInteriorReflexType>();
            int snappedCount = 0;
            int completedCount = 0;
            controller.OnManualInsertionReflex += (reflex, _) => reflexes.Add(reflex);
            controller.OnClamshellSnapped += () => snappedCount++;
            controller.OnDonningCompleted += () => completedCount++;

            controller.BeginSession(kigMask, DonningViewMode.SideProfile);
            Assert.That(controller.IsHardClamshell, Is.True);
            Assert.That(controller.SoftMaskSim.IsRigid, Is.True);
            Assert.That(controller.BackShellSim.IsRigid, Is.True);

            // Drag front shell alone onto face.
            Assert.That(controller.BeginPointerDrag(controller.SoftOrFrontPos), Is.EqualTo(DonningGrabPart.KigurumiFrontShell));
            Vector2 frontStart = controller.SoftOrFrontPos;
            Vector2 frontTarget = new Vector2(0.25f, 0.0f);
            for (int i = 1; i <= 10; i++)
            {
                Vector2 prev = controller.SoftOrFrontPos;
                Vector2 next = Vector2.Lerp(frontStart, frontTarget, i / 10f);
                controller.UpdatePointerDrag(next, next - prev);
                controller.Step(1f / 60f);
            }
            controller.EndPointerDrag();

            Assert.That(controller.FrontShellFit01, Is.GreaterThanOrEqualTo(0.90f));
            Assert.That(controller.BackShellFit01, Is.EqualTo(0f).Within(0.001f));
            Assert.That(controller.ClamshellClampProgress01, Is.EqualTo(0f).Within(0.001f));
            Assert.That(controller.MouthInsertion01, Is.GreaterThanOrEqualTo(0.45f));
            Assert.That(reflexes, Does.Contain(MaskInteriorReflexType.InnerDildoInsertion));
            Assert.That(controller.Stage, Is.Not.EqualTo(DonningStage.Seated));
            Assert.That(snappedCount, Is.EqualTo(0));
            Assert.That(completedCount, Is.EqualTo(0));
            Assert.That(equipment.IsSlotEquipped(EquipSlot.HoodMask), Is.False);

            // Drag back shell from behind to clamp both halves.
            Assert.That(controller.BeginPointerDrag(controller.BackShellPos), Is.EqualTo(DonningGrabPart.KigurumiBackShell));
            Vector2 backStart = controller.BackShellPos;
            Vector2 backTarget = new Vector2(-0.25f, 0.0f);
            for (int i = 1; i <= 10; i++)
            {
                Vector2 prev = controller.BackShellPos;
                Vector2 next = Vector2.Lerp(backStart, backTarget, i / 10f);
                controller.UpdatePointerDrag(next, next - prev);
                controller.Step(1f / 60f);
            }

            Assert.That(controller.FrontShellFit01, Is.EqualTo(1f).Within(0.001f));
            Assert.That(controller.BackShellFit01, Is.EqualTo(1f).Within(0.001f));
            Assert.That(controller.ClamshellClampProgress01, Is.EqualTo(1f).Within(0.001f));
            Assert.That(controller.Stage, Is.EqualTo(DonningStage.Seated));
            Assert.That(snappedCount, Is.EqualTo(1));
            Assert.That(completedCount, Is.EqualTo(1));
            Assert.That(masks.ActiveMask, Is.EqualTo(kigMask));
            Assert.That(equipment.GetSlot(EquipSlot.HoodMask).Progress, Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void SoftMaskMeshSim_RimRollOver_KeepsCenterColumnSymmetric()
        {
            var sim = new SoftMaskMeshSim(width: 1.1f, height: 1.25f, cols: 5, rows: 5);
            Vector2 headCenter = Vector2.zero;
            Vector2 headRadii = new Vector2(0.58f, 0.72f);
            Vector2 grabPos = new Vector2(0f, -0.72f);

            sim.ResetAt(grabPos);
            for (int i = 0; i < 40; i++)
            {
                sim.Step(1f / 60f, grabPos, isGrabbingTop: false, fitProgress01: 0.45f, headCenter, headRadii, rollFromBottom: true);
            }

            Assert.That(sim.HasAnyNaN(), Is.False);

            int centerCol = sim.Cols / 2;
            for (int r = 0; r < sim.Rows; r++)
            {
                float centerX = sim.Positions[r * sim.Cols + centerCol].x;
                Assert.That(centerX, Is.EqualTo(headCenter.x).Within(0.002f), $"Row {r} center column drifted off symmetry");

                float leftOffset = sim.Positions[r * sim.Cols].x - headCenter.x;
                float rightOffset = sim.Positions[r * sim.Cols + (sim.Cols - 1)].x - headCenter.x;
                Assert.That(leftOffset + rightOffset, Is.EqualTo(0f).Within(0.002f), $"Row {r} left/right flare is asymmetric");
            }
        }

        [Test]
        public void FrontZoomMode_CompletesSoftMaskAndKigurumiClamshellDonningCleanly()
        {
            var equipment = new EquipmentStateManager();
            var masks = new MaskSystemController(equipment);
            var controller = new InteractiveMaskDonningController(equipment, masks);
            var femaleMask = CreateMask("female_front", MaskCategory.FemaleMask, MaskSubType.FemaleAsian);
            var kigMask = CreateMask("kig_front", MaskCategory.Kigurumi, MaskSubType.KigurumiRealistic, fixedExpression: true);

            masks.SetInteriorNasal(MaskNasalAttachment.NasalBreathingTube, TubeRoutingMode.External);
            masks.SetInteriorMouth(MaskMouthInteriorAttachment.InnerDildo, TubeRoutingMode.InternalOnly);

            int completed = 0;
            int snapped = 0;
            controller.OnDonningCompleted += () => completed++;
            controller.OnClamshellSnapped += () => snapped++;

            // Soft mask in FrontZoom mode
            controller.BeginSession(femaleMask, DonningViewMode.FrontZoom);
            Assert.That(controller.ViewMode, Is.EqualTo(DonningViewMode.FrontZoom));
            Assert.That(controller.BeginPointerDrag(controller.SoftOrFrontPos), Is.EqualTo(DonningGrabPart.SoftMask));

            Vector2 crown = new Vector2(0f, 0.95f);
            controller.UpdatePointerDrag(crown, crown - controller.SoftOrFrontPos);
            controller.Step(1f / 60f);

            for (int i = 1; i <= 10; i++)
            {
                Vector2 prev = controller.SoftOrFrontPos;
                Vector2 next = Vector2.Lerp(crown, new Vector2(0f, 0.05f), i / 10f);
                controller.UpdatePointerDrag(next, next - prev);
                controller.Step(1f / 60f);
            }

            Assert.That(controller.Stage, Is.EqualTo(DonningStage.Seated));
            Assert.That(completed, Is.EqualTo(1));
            Assert.That(equipment.IsSlotEquipped(EquipSlot.HoodMask), Is.True);

            // Kigurumi clamshell in FrontZoom mode
            controller.BeginSession(kigMask, DonningViewMode.FrontZoom);
            Assert.That(controller.BeginPointerDrag(controller.SoftOrFrontPos), Is.EqualTo(DonningGrabPart.KigurumiFrontShell));
            Vector2 fStart = controller.SoftOrFrontPos;
            for (int i = 1; i <= 8; i++)
            {
                Vector2 prev = controller.SoftOrFrontPos;
                Vector2 next = Vector2.Lerp(fStart, controller.HeadCenter, i / 8f);
                controller.UpdatePointerDrag(next, next - prev);
                controller.Step(1f / 60f);
            }
            controller.EndPointerDrag();

            Assert.That(controller.BeginPointerDrag(controller.BackShellPos), Is.EqualTo(DonningGrabPart.KigurumiBackShell));
            Vector2 bStart = controller.BackShellPos;
            for (int i = 1; i <= 8; i++)
            {
                Vector2 prev = controller.BackShellPos;
                Vector2 next = Vector2.Lerp(bStart, controller.HeadCenter, i / 8f);
                controller.UpdatePointerDrag(next, next - prev);
                controller.Step(1f / 60f);
            }

            Assert.That(controller.Stage, Is.EqualTo(DonningStage.Seated));
            Assert.That(snapped, Is.EqualTo(1));
            Assert.That(completed, Is.EqualTo(2));
            Assert.That(masks.ActiveMask, Is.EqualTo(kigMask));
        }

        [Test]
        public void MaskDonningWindowController_OpensBuildsStageMeshes_TogglesViews_AndCleansUpWithoutLeaks()
        {
            GameBootstrap bootstrap = CreateWiredBootstrap();
            MaskItemData femaleMask = bootstrap.MaskCatalog.First(m => m.Category == MaskCategory.FemaleMask);
            MaskItemData kigMask = bootstrap.MaskCatalog.First(m => m.Category == MaskCategory.Kigurumi);

            bootstrap.MaskSystem.SetInteriorNasal(MaskNasalAttachment.NasalBreathingTube, TubeRoutingMode.External);
            bootstrap.MaskSystem.SetInteriorMouth(MaskMouthInteriorAttachment.InnerDildo, TubeRoutingMode.InternalOnly);
            bootstrap.MaskSystem.EquipMask(femaleMask, animate: false);

            Button openBtn = bootstrap.Hud.GetComponentsInChildren<Button>(true)
                .FirstOrDefault(b => b.gameObject.name == "Btn_手動装着・挿入ウィンドウ");
            Assert.That(openBtn, Is.Not.Null, "Left Mask tab must contain 手動装着・挿入ウィンドウ button.");

            openBtn.onClick.Invoke();
            bootstrap.StepFrame(1f / 60f, 0.1f, edgeLockEnabled: false, reviveRequested: false);

            MaskDonningWindowController win = bootstrap.Hud.DonningWindow;
            Assert.That(win, Is.Not.Null);
            Assert.That(win.IsOpen, Is.True);
            Assert.That(win.RenderTexture, Is.Not.Null);
            Assert.That(win.SoftMaskMesh, Is.Not.Null);
            Assert.That(win.SoftMaskMesh.vertexCount, Is.EqualTo(25));
            Assert.That(win.SoftMaskRenderer, Is.Not.Null);
            Assert.That(win.SoftMaskRenderer.sharedMaterial, Is.Not.Null);
            Assert.That(win.SoftMaskRenderer.sharedMaterial.shader.name, Is.Not.EqualTo("Hidden/InternalErrorShader"));
            Assert.That(win.NasalChainRenderer, Is.Not.Null);
            Assert.That(win.NasalChainRenderer.enabled, Is.True);
            Assert.That(win.MouthChainRenderer, Is.Not.Null);
            Assert.That(win.MouthChainRenderer.enabled, Is.True);
            Assert.That(win.BackShellRenderer.enabled, Is.False);

            // Toggle FrontZoom <-> SideProfile
            win.SetViewMode(DonningViewMode.FrontZoom);
            Assert.That(bootstrap.MaskDonning.ViewMode, Is.EqualTo(DonningViewMode.FrontZoom));
            Assert.That(win.FrontZoomHeadGroup.activeSelf, Is.True);
            Assert.That(win.SideProfileHeadGroup.activeSelf, Is.False);

            win.SetViewMode(DonningViewMode.SideProfile);
            Assert.That(bootstrap.MaskDonning.ViewMode, Is.EqualTo(DonningViewMode.SideProfile));
            Assert.That(win.FrontZoomHeadGroup.activeSelf, Is.False);
            Assert.That(win.SideProfileHeadGroup.activeSelf, Is.True);

            // Switch to Kigurumi and verify BackShellRenderer enables behind head
            win.OpenWindow(kigMask);
            bootstrap.StepFrame(1f / 60f, 0.2f, edgeLockEnabled: false, reviveRequested: false);
            Assert.That(win.BackShellRenderer, Is.Not.Null);
            Assert.That(win.BackShellRenderer.enabled, Is.True);
            Assert.That(win.BackShellRenderer.sortingOrder, Is.LessThan(0));

            win.CloseWindow();
            Assert.That(win.IsOpen, Is.False);

            Object.DestroyImmediate(bootstrap.gameObject);
            Assert.That(GameObject.Find("MaskDonningStage"), Is.Null);
        }

        [Test]
        public void GameBootstrap_ManualDonningInsertionReflex_OpensMouthAndTriggersGagAndMucus()
        {
            GameBootstrap bootstrap = CreateWiredBootstrap();
            MaskItemData femaleMask = bootstrap.MaskCatalog.First(m => m.Category == MaskCategory.FemaleMask);

            bootstrap.MaskSystem.SetInteriorNasal(MaskNasalAttachment.NasalBreathingTube, TubeRoutingMode.External);
            bootstrap.MaskSystem.SetInteriorMouth(MaskMouthInteriorAttachment.InnerDildo, TubeRoutingMode.InternalOnly);
            bootstrap.MaskDonning.BeginSession(femaleMask, DonningViewMode.SideProfile);

            bootstrap.StepFrame(1f / 60f, 0.1f, edgeLockEnabled: false, reviveRequested: false);
            Assert.That(bootstrap.LastFacialOutput.MouthOpen, Is.LessThan(0.25f));

            Assert.That(bootstrap.MaskDonning.BeginPointerDrag(bootstrap.MaskDonning.SoftOrFrontPos), Is.EqualTo(DonningGrabPart.SoftMask));
            Vector2 start = bootstrap.MaskDonning.SoftOrFrontPos;
            Vector2 faceApproach = new Vector2(0.48f, -0.10f);
            for (int i = 1; i <= 10; i++)
            {
                Vector2 prev = bootstrap.MaskDonning.SoftOrFrontPos;
                Vector2 next = Vector2.Lerp(start, faceApproach, i / 10f);
                bootstrap.MaskDonning.UpdatePointerDrag(next, next - prev);
                bootstrap.StepFrame(1f / 60f, 0.1f + i * (1f / 60f), edgeLockEnabled: false, reviveRequested: false);
            }

            Assert.That(bootstrap.MaskDonning.RequiredMouthOpen01, Is.GreaterThan(0.5f));
            Assert.That(bootstrap.LastFacialOutput.MouthOpen, Is.GreaterThan(0.5f));
            Assert.That(bootstrap.Audio.CurrentVoiceEvent, Is.EqualTo(VoiceEventKind.InsertionGag));
            Assert.That(bootstrap.Residue.GetResidue(ResidueTarget.Body, BodyZone.Mouth, ResidueKind.Mucus), Is.GreaterThan(0f));
        }

        private GameBootstrap CreateWiredBootstrap()
        {
            var root = new GameObject("TestDonningBootstrapRoot");
            _createdObjects.Add(root);

            var camGo = new GameObject("TestCamera");
            camGo.transform.SetParent(root.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            var camRig = camGo.AddComponent<CameraRigController>();

            var poseRoot = new GameObject("TestPoseRoot");
            poseRoot.transform.SetParent(root.transform, false);
            var head = new GameObject("Head");
            head.transform.SetParent(poseRoot.transform, false);
            head.AddComponent<SpriteRenderer>();
            var mouth = new GameObject("MouthAnchor");
            mouth.transform.SetParent(head.transform, false);
            var torso = new GameObject("Torso");
            torso.transform.SetParent(poseRoot.transform, false);
            torso.AddComponent<SpriteRenderer>();
            var boneDriver = poseRoot.AddComponent<BodyBoneDriver>();
            boneDriver.ResolveBones();

            var garment = root.AddComponent<GarmentVisualController>();
            var vfx = root.AddComponent<AdultVfxController>();
            var audio = root.AddComponent<DynamicAudioController>();
            var toyTool = root.AddComponent<ToyToolController>();
            var hud = root.AddComponent<GameHudController>();

            var profile = ScriptableObject.CreateInstance<PoseProfileData>();
            profile.InitializeDefaults(PoseId.XFrameRestraint);
            _createdObjects.Add(profile);

            var bootstrap = root.AddComponent<GameBootstrap>();
            bootstrap.ConfigureSceneReferences(camRig, boneDriver, garment, vfx, audio, toyTool, hud, profile, poseRoot);
            bootstrap.InitializeIfNeeded();
            return bootstrap;
        }
    }
}
