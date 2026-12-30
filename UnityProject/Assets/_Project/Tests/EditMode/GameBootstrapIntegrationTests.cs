using System.Collections.Generic;
using System.Linq;
using BDSMGame.Core.Audio;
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
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace BDSMGame.Tests.EditMode
{
    public class GameBootstrapIntegrationTests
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

        private GameBootstrap CreateWiredBootstrap()
        {
            var root = Track(new GameObject("TestBootstrapRoot"));
            var camGo = Track(new GameObject("TestCamera"));
            camGo.transform.SetParent(root.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            var camRig = camGo.AddComponent<CameraRigController>();

            var poseRoot = Track(new GameObject("TestPoseRoot"));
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

            var profile = Track(ScriptableObject.CreateInstance<PoseProfileData>());
            profile.InitializeDefaults(PoseId.XFrameRestraint);

            var bootstrap = root.AddComponent<GameBootstrap>();
            bootstrap.ConfigureSceneReferences(camRig, boneDriver, garment, vfx, audio, toyTool, hud, profile, poseRoot);
            bootstrap.InitializeIfNeeded();
            return bootstrap;
        }

        [Test]
        public void FullLoop_ArousalToEdgeZone_Begging_AndClimax_UpdatesPhysiologyAndResidue()
        {
            GameBootstrap bootstrap = CreateWiredBootstrap();
            ToyItemData rotor = bootstrap.ToyCatalog.First(t => t.Category == ToyCategory.AttachableRotor);

            Assert.That(bootstrap.Toys.TryAttachRotor(AttachmentPoint.Crotch, rotor, 1f, VibePattern.Continuous), Is.True);
            Assert.That(bootstrap.Toys.TryAttachRotor(AttachmentPoint.BreastLeft, rotor, 1f, VibePattern.Continuous), Is.True);
            Assert.That(bootstrap.Toys.TryAttachRotor(AttachmentPoint.BreastRight, rotor, 1f, VibePattern.Continuous), Is.True);

            int beggingPulses = 0;
            int climaxCount = 0;
            bootstrap.Physiology.OnBeggingPulse += _ => beggingPulses++;
            bootstrap.Physiology.OnClimaxStarted += _ => climaxCount++;

            float time = 0f;
            const float dt = 0.25f;
            PhysiologySnapshot snap = default;

            // Drive into EdgeZone and hold EdgeLock until begging pulses fire
            for (int i = 0; i < 60; i++)
            {
                time += dt;
                snap = bootstrap.StepFrame(dt, time, edgeLockEnabled: true, reviveRequested: false);
            }

            Assert.That(snap.ArousalState, Is.EqualTo(ArousalState.EdgeZone));
            Assert.That(snap.Arousal, Is.InRange(85f, 99.01f));
            Assert.That(snap.EdgeTension, Is.GreaterThanOrEqualTo(60f));
            Assert.That(snap.IsBegging, Is.True);
            Assert.That(beggingPulses, Is.GreaterThanOrEqualTo(1));
            Assert.That(bootstrap.Hud.IsBeggingSubtitleVisible, Is.True);
            Assert.That(bootstrap.Hud.CurrentBeggingSubtitle, Is.Not.Empty);
            Assert.That(climaxCount, Is.EqualTo(0));

            // Release EdgeLock -> climax triggers and deposits residue
            bool enteredClimax = false;
            for (int i = 0; i < 20; i++)
            {
                time += dt;
                snap = bootstrap.StepFrame(dt, time, edgeLockEnabled: false, reviveRequested: false);
                if (snap.ArousalState == ArousalState.Climax)
                {
                    enteredClimax = true;
                    break;
                }
            }

            Assert.That(enteredClimax, Is.True);
            Assert.That(climaxCount, Is.EqualTo(1));
            Assert.That(bootstrap.Vfx.CurrentExpression, Is.EqualTo(ExpressionState.Climax));
            Assert.That(bootstrap.Audio.CurrentVoiceEvent, Is.EqualTo(VoiceEventKind.Climax));
            Assert.That(bootstrap.Residue.GetResidue(ResidueTarget.Body, BodyZone.Crotch, ResidueKind.LoveJuice), Is.GreaterThan(0f));
            Assert.That(bootstrap.Residue.GetResidue(ResidueTarget.Body, BodyZone.Torso, ResidueKind.Sweat), Is.GreaterThan(0f));
        }

        [Test]
        public void FullLoop_KigurumiWithInnerDildoAndClosedValve_DrivesStrugglingToUnconscious_AndCleanRecovery()
        {
            GameBootstrap bootstrap = CreateWiredBootstrap();
            MaskItemData kigurumi = bootstrap.MaskCatalog.First(m => m.Category == MaskCategory.Kigurumi);

            bootstrap.MaskSystem.SetInteriorMouth(MaskMouthInteriorAttachment.InnerDildo, TubeRoutingMode.InternalOnly);
            bootstrap.MaskSystem.EquipMask(kigurumi, animate: false);
            bootstrap.MaskSystem.SetAirValveOpen(0f);

            int recoveryCount = 0;
            bootstrap.Physiology.OnRecoveredConsciousness += () => recoveryCount++;

            float time = 0f;
            const float dt = 0.25f;
            bool sawStruggling = false;
            bool sawUnconscious = false;
            PhysiologySnapshot snap = default;

            for (int i = 0; i < 120; i++)
            {
                time += dt;
                snap = bootstrap.StepFrame(dt, time, edgeLockEnabled: false, reviveRequested: false);
                if (snap.ConsciousnessState == ConsciousnessState.Struggling)
                {
                    sawStruggling = true;
                }
                if (snap.ConsciousnessState == ConsciousnessState.Unconscious)
                {
                    sawUnconscious = true;
                    break;
                }
            }

            Assert.That(sawStruggling, Is.True);
            Assert.That(sawUnconscious, Is.True);
            Assert.That(bootstrap.Audio.CurrentRoutingState.ActiveVoiceBank, Is.EqualTo(MouthVoiceBankType.OralFilled));
            Assert.That(bootstrap.Audio.CurrentRoutingState.ActiveDspPreset, Is.EqualTo(MaskDspPreset.KigurumiCavityResonance));
            Assert.That(bootstrap.Audio.IsBreathingLoopActive, Is.False);
            Assert.That(bootstrap.Vfx.CurrentExpression, Is.EqualTo(ExpressionState.Unconscious));

            // Open valve & unequip mask, then revive and verify clean recovery with no relapse
            bootstrap.MaskSystem.SetAirValveOpen(1f);
            bootstrap.MaskSystem.UnequipMask(animate: false);
            bootstrap.RequestRevive();

            time += dt;
            snap = bootstrap.StepFrame(dt, time, edgeLockEnabled: false, reviveRequested: true);
            Assert.That(recoveryCount, Is.EqualTo(1));
            Assert.That(snap.ConsciousnessState, Is.Not.EqualTo(ConsciousnessState.Unconscious));
            Assert.That(bootstrap.Audio.IsBreathingLoopActive, Is.True);

            for (int i = 0; i < 30; i++)
            {
                time += dt;
                snap = bootstrap.StepFrame(dt, time, edgeLockEnabled: false, reviveRequested: false);
            }

            Assert.That(snap.ConsciousnessState, Is.EqualTo(ConsciousnessState.Normal));
            Assert.That(snap.Asphyxiation, Is.LessThan(5f));
        }

        [Test]
        public void FullLoop_CrotchStylesAndResiduePersistence_WorkEndToEndThroughBootstrap()
        {
            GameBootstrap bootstrap = CreateWiredBootstrap();
            OutfitItemData suit = bootstrap.OutfitCatalog.First(o => o.Slot == EquipSlot.BaseSuit);
            ToyItemData piston = bootstrap.ToyCatalog.First(t => t.Category == ToyCategory.InsertionPiston);

            bootstrap.Equipment.Equip(EquipSlot.BaseSuit, suit, animate: false);
            bootstrap.Equipment.SetSuitMaterial(SuitMaterialType.Latex);

            // SeamlessSolid blocks insertion
            bootstrap.Equipment.SetSuitCrotchStyle(CrotchStyle.SeamlessSolid);
            Assert.That(bootstrap.Toys.TryStartInsertion(BodyZone.Crotch, piston), Is.False);

            // Zipper closed blocks, open allows direct insertion
            bootstrap.Equipment.SetSuitCrotchStyle(CrotchStyle.Zipper);
            bootstrap.Equipment.SetCrotchZipper(0f, immediate: true);
            Assert.That(bootstrap.Toys.TryStartInsertion(BodyZone.Crotch, piston), Is.False);
            bootstrap.Equipment.SetCrotchZipper(1f, immediate: true);
            Assert.That(bootstrap.Toys.TryStartInsertion(BodyZone.Crotch, piston), Is.True);
            Assert.That(bootstrap.Toys.ActiveInsertion.ThroughCondomSheath, Is.False);
            bootstrap.Toys.RetractInsertion();

            // CondomSheath allows sheath insertion and deposits residue on Body + Suit
            bootstrap.Equipment.SetSuitCrotchStyle(CrotchStyle.CondomSheath);
            Assert.That(bootstrap.Toys.TryStartInsertion(BodyZone.Crotch, piston), Is.True);
            Assert.That(bootstrap.Toys.ActiveInsertion.ThroughCondomSheath, Is.True);
            bootstrap.Toys.UpdateInsertionStroke(0.5f, autoPiston: true, pistonSpeed: 1.5f);

            float time = 0f;
            for (int i = 0; i < 12; i++)
            {
                time += 0.2f;
                bootstrap.StepFrame(0.2f, time, edgeLockEnabled: false, reviveRequested: false);
            }

            // Switching to SeamlessSolid ejects active insertion
            bootstrap.Equipment.SetSuitCrotchStyle(CrotchStyle.SeamlessSolid);
            Assert.That(bootstrap.Toys.ActiveInsertion.IsActive, Is.False);

            Assert.That(bootstrap.Residue.GetResidue(ResidueTarget.Body, BodyZone.Crotch, ResidueKind.LoveJuice), Is.GreaterThan(0f));
            Assert.That(bootstrap.Residue.GetResidue(ResidueTarget.Suit, BodyZone.Crotch, ResidueKind.LoveJuice, suit.ItemId), Is.GreaterThan(0f));

            // Unequip suit & clean body: suit residue persists until suit itself is cleaned
            bootstrap.Equipment.Unequip(EquipSlot.BaseSuit, animate: false);
            bootstrap.Residue.CleanTarget(ResidueTarget.Body);
            Assert.That(bootstrap.Residue.GetResidue(ResidueTarget.Body, BodyZone.Crotch, ResidueKind.LoveJuice), Is.EqualTo(0f));
            Assert.That(bootstrap.Residue.GetResidue(ResidueTarget.Suit, BodyZone.Crotch, ResidueKind.LoveJuice, suit.ItemId), Is.GreaterThan(0f));

            bootstrap.Equipment.Equip(EquipSlot.BaseSuit, suit, animate: false);
            Assert.That(bootstrap.Residue.GetResidue(ResidueTarget.Suit, BodyZone.Crotch, ResidueKind.LoveJuice, suit.ItemId), Is.GreaterThan(0f));

            bootstrap.Residue.CleanTarget(ResidueTarget.Suit, suit.ItemId);
            Assert.That(bootstrap.Residue.GetResidue(ResidueTarget.Suit, BodyZone.Crotch, ResidueKind.LoveJuice, suit.ItemId), Is.EqualTo(0f));
        }

        [Test]
        public void MainPlayScene_ContainsWiredGameBootstrapAndEventSystem()
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/MainPlayScene.unity", OpenSceneMode.Additive);
            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                EventSystem eventSystem = roots.SelectMany(r => r.GetComponentsInChildren<EventSystem>(true)).FirstOrDefault();
                Assert.That(eventSystem, Is.Not.Null, "MainPlayScene must contain an EventSystem.");
                Assert.That(eventSystem.GetComponent<InputSystemUIInputModule>(), Is.Not.Null, "EventSystem must use InputSystemUIInputModule.");

                GameBootstrap bootstrap = roots.SelectMany(r => r.GetComponentsInChildren<GameBootstrap>(true)).FirstOrDefault();
                Assert.That(bootstrap, Is.Not.Null, "MainPlayScene must contain GameBootstrap.");
                Assert.That(bootstrap.CameraRig, Is.Not.Null, "GameBootstrap.CameraRig must be wired.");
                Assert.That(bootstrap.BoneDriver, Is.Not.Null, "GameBootstrap.BoneDriver must be wired.");
                Assert.That(bootstrap.GarmentVisuals, Is.Not.Null, "GameBootstrap.GarmentVisuals must be wired.");
                Assert.That(bootstrap.Vfx, Is.Not.Null, "GameBootstrap.Vfx must be wired.");
                Assert.That(bootstrap.Audio, Is.Not.Null, "GameBootstrap.Audio must be wired.");
                Assert.That(bootstrap.ToyTool, Is.Not.Null, "GameBootstrap.ToyTool must be wired.");
                Assert.That(bootstrap.Hud, Is.Not.Null, "GameBootstrap.Hud must be wired.");
                Assert.That(bootstrap.ActivePoseProfile, Is.Not.Null, "GameBootstrap.ActivePoseProfile must be wired.");
                Assert.That(bootstrap.ActivePoseProfile.PoseId, Is.EqualTo(PoseId.XFrameRestraint));
                Assert.That(bootstrap.ActivePoseRoot, Is.Not.Null, "GameBootstrap.ActivePoseRoot must be wired.");

                bootstrap.InitializeIfNeeded();
                PhysiologySnapshot snap = bootstrap.StepFrame(0.016f, 0.016f, edgeLockEnabled: false, reviveRequested: false);
                Assert.That(snap.ConsciousnessState, Is.EqualTo(ConsciousnessState.Normal));
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }
    }
}
