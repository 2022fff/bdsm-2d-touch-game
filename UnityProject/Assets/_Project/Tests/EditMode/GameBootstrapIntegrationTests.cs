using System.Collections.Generic;
using System.Linq;
using BDSMGame.Core.Animation;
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
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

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

        [Test]
        public void GameBootstrap_SyncsVoiceBankAndDsp_BeforeSameFrameVoiceEvents()
        {
            GameBootstrap bootstrap = CreateWiredBootstrap();
            MaskItemData kigurumi = bootstrap.MaskCatalog.First(m => m.Category == MaskCategory.Kigurumi);
            ToyItemData impactToy = bootstrap.ToyCatalog.First(t => t.Category == ToyCategory.Impact);
            bootstrap.Toys.SelectActiveToy(impactToy);

            // Start unmasked & synced to Clear / None
            bootstrap.StepFrame(0.016f, 0.016f, edgeLockEnabled: false, reviveRequested: false);
            Assert.That(bootstrap.Audio.CurrentRoutingState.ActiveVoiceBank, Is.EqualTo(MouthVoiceBankType.Clear));
            Assert.That(bootstrap.Audio.CurrentRoutingState.ActiveDspPreset, Is.EqualTo(MaskDspPreset.None));

            // Same-frame mask + inner dildo equip followed immediately by an impact voice event (no StepFrame in between)
            bootstrap.MaskSystem.SetInteriorMouth(MaskMouthInteriorAttachment.InnerDildo, TubeRoutingMode.InternalOnly);
            bootstrap.MaskSystem.EquipMask(kigurumi, animate: false);
            bootstrap.Toys.TriggerImpact(BodyZone.Torso, impactToy);

            Assert.That(bootstrap.Audio.CurrentRoutingState.ActiveVoiceBank, Is.EqualTo(MouthVoiceBankType.OralFilled));
            Assert.That(bootstrap.Audio.CurrentRoutingState.ActiveDspPreset, Is.EqualTo(MaskDspPreset.KigurumiCavityResonance));
            Assert.That(bootstrap.Audio.VoiceLowPassFilter.cutoffFrequency, Is.EqualTo(1100f).Within(1f));
            Assert.That(bootstrap.Audio.CurrentVoiceEvent, Is.EqualTo(VoiceEventKind.ScreamImpact));

            // Same-frame unequip followed immediately by an impact voice event resets bank & DSP before playing
            bootstrap.MaskSystem.UnequipMask(animate: false);
            bootstrap.Toys.TriggerImpact(BodyZone.Torso, impactToy);

            Assert.That(bootstrap.Audio.CurrentRoutingState.ActiveVoiceBank, Is.EqualTo(MouthVoiceBankType.Clear));
            Assert.That(bootstrap.Audio.CurrentRoutingState.ActiveDspPreset, Is.EqualTo(MaskDspPreset.None));
            Assert.That(bootstrap.Audio.VoiceLowPassFilter.cutoffFrequency, Is.EqualTo(22000f).Within(1f));
        }

        [Test]
        public void GameBootstrap_ImpactStimulus_UsesExposureScaledBaseRate_EvenWhenWhipMarkIsZero()
        {
            GameBootstrap bootstrap = CreateWiredBootstrap();
            var softImpact = Track(ToyItemData.CreateRuntime(
                "impact_soft_slap",
                "Soft Slap",
                ToyCategory.Impact,
                baseStimRate: 20f,
                whipMark: 0f));

            bootstrap.Toys.SelectActiveToy(softImpact);
            bootstrap.Toys.TriggerImpact(BodyZone.Torso, softImpact);

            float torsoSens = ToyInteractionEngine.GetZoneSensitivity(BodyZone.Torso);
            Assert.That(bootstrap.Physiology.Current.Arousal, Is.EqualTo(20f * torsoSens).Within(0.01f));
            Assert.That(bootstrap.Physiology.Current.BreathingIntensity, Is.EqualTo(10f).Within(0.01f));
            Assert.That(bootstrap.Vfx.GetWhipMarkIntensity(BodyZone.Torso), Is.EqualTo(0f).Within(0.0001f));

            OutfitItemData suit = bootstrap.OutfitCatalog.First(o => o.Slot == EquipSlot.BaseSuit);
            bootstrap.Equipment.SetSuitMaterial(SuitMaterialType.Latex);
            bootstrap.Equipment.Equip(EquipSlot.BaseSuit, suit, animate: false);
            bootstrap.StepFrame(0.016f, 0.016f, edgeLockEnabled: false, reviveRequested: false);

            float arousalBefore = bootstrap.Physiology.Current.Arousal;
            float breathBefore = bootstrap.Physiology.Current.BreathingIntensity;
            float sensitivity = bootstrap.Physiology.Current.EffectiveSensitivity;
            float expectedExposure = ToyInteractionEngine.GetExposureMultiplier(ExposureLevel.LatexCovered);

            bootstrap.Toys.TriggerImpact(BodyZone.Torso, softImpact);

            Assert.That(
                bootstrap.Physiology.Current.Arousal - arousalBefore,
                Is.EqualTo(20f * expectedExposure * torsoSens * sensitivity).Within(0.05f));
            Assert.That(
                bootstrap.Physiology.Current.BreathingIntensity - breathBefore,
                Is.EqualTo(10f * expectedExposure).Within(0.05f));
            Assert.That(bootstrap.Vfx.GetWhipMarkIntensity(BodyZone.Torso), Is.EqualTo(0f).Within(0.0001f));
        }

        [Test]
        public void GameHudController_ExposesMaskHalfOffSlider_AndAnimatesMaskTransitions()
        {
            GameBootstrap bootstrap = CreateWiredBootstrap();
            bootstrap.MaskSystem.SetInteriorMouth(MaskMouthInteriorAttachment.InnerDildo, TubeRoutingMode.InternalOnly);

            int insertionReflexCount = 0;
            int mucusSnapCount = 0;
            bootstrap.MaskSystem.OnInsertionReflex += (_, _) => insertionReflexCount++;
            bootstrap.MaskSystem.OnMucusStrandSnapped += () => mucusSnapCount++;

            Slider halfOffSlider = bootstrap.Hud.MaskHalfOffSlider;
            Assert.That(halfOffSlider, Is.Not.Null, "HUD must expose a MaskHalfOffSlider.");
            Assert.That(halfOffSlider.gameObject.name, Is.EqualTo("Slider_マスク半脱ぎ"));
            Assert.That(halfOffSlider.minValue, Is.EqualTo(0f).Within(0.0001f));
            Assert.That(halfOffSlider.maxValue, Is.EqualTo(1f).Within(0.0001f));

            Button nextMaskBtn = bootstrap.Hud.GetComponentsInChildren<Button>(true)
                .FirstOrDefault(b => b.gameObject.name == "Btn_マスク変更 >");
            Button unequipMaskBtn = bootstrap.Hud.GetComponentsInChildren<Button>(true)
                .FirstOrDefault(b => b.gameObject.name == "Btn_マスクを外す");
            Assert.That(nextMaskBtn, Is.Not.Null);
            Assert.That(unequipMaskBtn, Is.Not.Null);

            // Clicking Next animates mask equip (Progress starts at 1.0, Target 0.0) and fires insertion reflex
            nextMaskBtn.onClick.Invoke();
            Assert.That(bootstrap.Equipment.GetSlot(EquipSlot.HoodMask).Progress, Is.EqualTo(1f).Within(0.001f));
            Assert.That(bootstrap.Equipment.GetSlot(EquipSlot.HoodMask).TargetProgress, Is.EqualTo(0f).Within(0.001f));

            float time = 0f;
            for (int i = 0; i < 6; i++)
            {
                time += 0.25f;
                bootstrap.StepFrame(0.25f, time, edgeLockEnabled: false, reviveRequested: false);
            }

            Assert.That(bootstrap.Equipment.GetSlot(EquipSlot.HoodMask).Progress, Is.EqualTo(0f).Within(0.001f));
            Assert.That(insertionReflexCount, Is.EqualTo(1));

            // Mask Half-Off slider drives drag progress and activates mucus strand stretch
            halfOffSlider.value = 0.5f;
            Assert.That(bootstrap.Equipment.GetSlot(EquipSlot.HoodMask).Progress, Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(bootstrap.MaskSystem.IsMucusStrandActive, Is.True);

            halfOffSlider.value = 0f;
            Assert.That(bootstrap.Equipment.GetSlot(EquipSlot.HoodMask).Progress, Is.EqualTo(0f).Within(0.001f));

            // Clicking Unequip animates mask off and fires mucus snap on detach
            unequipMaskBtn.onClick.Invoke();
            Assert.That(bootstrap.Equipment.GetSlot(EquipSlot.HoodMask).TargetProgress, Is.EqualTo(1f).Within(0.001f));
            Assert.That(bootstrap.Equipment.GetSlot(EquipSlot.HoodMask).Progress, Is.EqualTo(0f).Within(0.001f));
            Assert.That(bootstrap.MaskSystem.ActiveMask, Is.Not.Null);

            for (int i = 0; i < 6; i++)
            {
                time += 0.25f;
                bootstrap.StepFrame(0.25f, time, edgeLockEnabled: false, reviveRequested: false);
            }

            Assert.That(bootstrap.MaskSystem.ActiveMask, Is.Null);
            Assert.That(mucusSnapCount, Is.EqualTo(1));
        }

        [Test]
        public void GameHudController_UsesJapaneseLabels_AndResolvesFontCleanly()
        {
            GameBootstrap bootstrap = CreateWiredBootstrap();
            bootstrap.StepFrame(0.016f, 0.016f, edgeLockEnabled: false, reviveRequested: false);

            TMP_Text[] allTexts = bootstrap.Hud.GetComponentsInChildren<TMP_Text>(true);
            Assert.That(allTexts.Length, Is.GreaterThan(20));

            foreach (TMP_Text txt in allTexts)
            {
                Assert.That(txt.font, Is.Not.Null, $"TMP_Text '{txt.text}' must have a resolved non-null TMP_FontAsset.");
                Assert.That(txt.fontSize, Is.GreaterThanOrEqualTo(14f), $"TMP_Text '{txt.text}' must use fontSize >= 14.");
            }

            string[] labels = allTexts.Select(t => t.text).ToArray();
            string[] requiredJapaneseSnippets =
            {
                "マスク",
                "衣装・拘束",
                "玩具・拭き取り",
                "表情・状態",
                "X字拘束",
                "拘束椅子",
                "立ち拘束",
                "自由立ち",
                "UI非表示 (Tab)",
                "UI表示 (Tab)",
                "マスク半脱ぎ",
                "寸止めロック",
                "表情手動操作",
                "カーソル視線追従",
                "体を拭く",
                "マスクを拭く",
                "スーツを拭く",
                "顔のほてり",
                "顔の青ざめ"
            };

            foreach (string snippet in requiredJapaneseSnippets)
            {
                Assert.That(
                    labels.Any(l => l != null && l.Contains(snippet)),
                    Is.True,
                    $"Expected Japanese HUD label containing '{snippet}'.");
            }

            string[] forbiddenEnglishLeftovers =
            {
                "Mask Selector",
                "Mask Aperture & Interior",
                "Suit & Material",
                "Accessories & Restraints",
                "Toys",
                "3-Point Rotors",
                "Insertion Piston",
                "Residue",
                "Physiology",
                "Hide HUD (Tab)",
                "Show HUD (Tab)",
                "Mask & Dress-Up [Toggle]",
                "Toys, Residue & Phys [Toggle]"
            };

            foreach (string leftover in forbiddenEnglishLeftovers)
            {
                Assert.That(
                    labels.Any(l => l == leftover),
                    Is.False,
                    $"Found leftover English-only HUD text: '{leftover}'.");
            }

            MaskItemData[] kigurumis = bootstrap.MaskCatalog.Where(m => m.SubType == MaskSubType.KigurumiRealistic).ToArray();
            Assert.That(kigurumis.Length, Is.GreaterThanOrEqualTo(2));
            bootstrap.MaskSystem.EquipMask(kigurumis[0], animate: false);
            bootstrap.StepFrame(0.016f, 0.032f, edgeLockEnabled: false, reviveRequested: false);
            Assert.That(
                allTexts.Any(t => t.text != null && t.text.Contains("Kigurumi（リアル造形 #1）")),
                Is.True,
                "Active mask label should include variant #1 for multi-variant mask.");

            bootstrap.MaskSystem.EquipMask(kigurumis[1], animate: false);
            bootstrap.StepFrame(0.016f, 0.048f, edgeLockEnabled: false, reviveRequested: false);
            Assert.That(
                allTexts.Any(t => t.text != null && t.text.Contains("Kigurumi（リアル造形 #2）")),
                Is.True,
                "Active mask label should include variant #2 for multi-variant mask.");
        }

        [Test]
        public void GameHudController_ActiveHighlights_SliderGating_AndBidirectionalSync_Work()
        {
            GameBootstrap bootstrap = CreateWiredBootstrap();
            Color accent = new Color(0.76f, 0.24f, 0.48f, 1f);

            Button toyVibeBtn = bootstrap.Hud.GetComponentsInChildren<Button>(true).First(b => b.gameObject.name == "Btn_バイブ");
            Button matPvcBtn = bootstrap.Hud.GetComponentsInChildren<Button>(true).First(b => b.gameObject.name == "Btn_PVC");
            Button crotchCondomBtn = bootstrap.Hud.GetComponentsInChildren<Button>(true).First(b => b.gameObject.name == "Btn_コンドーム状");
            Button suitTabBtn = bootstrap.Hud.GetComponentsInChildren<Button>(true).First(b => b.gameObject.name == "Btn_衣装・拘束");

            suitTabBtn.onClick.Invoke();
            toyVibeBtn.onClick.Invoke();
            matPvcBtn.onClick.Invoke();
            crotchCondomBtn.onClick.Invoke();
            bootstrap.StepFrame(0.016f, 0.016f, edgeLockEnabled: false, reviveRequested: false);

            Assert.That(suitTabBtn.GetComponent<Image>().color, Is.EqualTo(accent));
            Assert.That(toyVibeBtn.GetComponent<Image>().color, Is.EqualTo(accent));
            Assert.That(matPvcBtn.GetComponent<Image>().color, Is.EqualTo(accent));
            Assert.That(crotchCondomBtn.GetComponent<Image>().color, Is.EqualTo(accent));

            // Smart interactable gating
            Slider mouthOpenSlider = bootstrap.Hud.GetComponentsInChildren<Slider>(true).First(s => s.gameObject.name == "Slider_口の開き");
            Slider apertureSlider = bootstrap.Hud.GetComponentsInChildren<Slider>(true).First(s => s.gameObject.name == "Slider_口元開度");
            Slider valveSlider = bootstrap.Hud.GetComponentsInChildren<Slider>(true).First(s => s.gameObject.name == "Slider_呼吸バルブ開度");
            Slider crotchZipSlider = bootstrap.Hud.GetComponentsInChildren<Slider>(true).First(s => s.gameObject.name == "Slider_股間ジッパー");
            Assert.That(mouthOpenSlider.interactable, Is.False);
            Assert.That(apertureSlider.interactable, Is.False);
            Assert.That(valveSlider.interactable, Is.False);
            Assert.That(crotchZipSlider.interactable, Is.False);

            MaskItemData openableMask = bootstrap.MaskCatalog.First(m => m.DefaultMouthApertureMode == MouthApertureMode.Openable);
            bootstrap.MaskSystem.EquipMask(openableMask, animate: true);
            bootstrap.StepFrame(0.4f, 0.416f, edgeLockEnabled: false, reviveRequested: false);

            Assert.That(apertureSlider.interactable, Is.True);
            Assert.That(
                bootstrap.Hud.MaskHalfOffSlider.value,
                Is.EqualTo(bootstrap.Equipment.GetSlot(EquipSlot.HoodMask).Progress).Within(0.01f),
                "TickHud should sync MaskHalfOffSlider with automated mask equip tween.");

            // Blocked crotch & mouth insertions show Japanese toast messages
            OutfitItemData suit = bootstrap.OutfitCatalog.First(o => o.Slot == EquipSlot.BaseSuit);
            bootstrap.Equipment.Equip(EquipSlot.BaseSuit, suit, animate: false);
            bootstrap.Equipment.SetSuitCrotchStyle(CrotchStyle.SeamlessSolid);
            Button crotchInsertBtn = bootstrap.Hud.GetComponentsInChildren<Button>(true).First(b => b.gameObject.name == "Btn_股間挿入");
            crotchInsertBtn.onClick.Invoke();
            Assert.That(bootstrap.Hud.IsToastVisible, Is.True);
            Assert.That(bootstrap.Hud.LastToastMessage, Is.EqualTo("股間ジッパーを開くか、スーツを半脱ぎ／脱衣してください"));

            bootstrap.MaskSystem.EquipMask(openableMask, animate: false);
            bootstrap.MaskSystem.SetInteriorMouth(MaskMouthInteriorAttachment.InnerDildo, TubeRoutingMode.InternalOnly);
            Button mouthInsertBtn = bootstrap.Hud.GetComponentsInChildren<Button>(true).First(b => b.gameObject.name == "Btn_口元挿入");
            mouthInsertBtn.onClick.Invoke();
            Assert.That(bootstrap.Hud.LastToastMessage, Is.EqualTo("口元を開くか、口枷・インナーを外してください"));

            // Control hint exists
            TMP_Text[] allTexts = bootstrap.Hud.GetComponentsInChildren<TMP_Text>(true);
            Assert.That(allTexts.Any(t => t.text != null && t.text.Contains("左ドラッグ: 操作")), Is.True);
        }

        [Test]
        public void GameHudController_FacialManualSliders_UpdateBootstrapFacialRigOutput()
        {
            GameBootstrap bootstrap = CreateWiredBootstrap();

            Toggle overrideToggle = bootstrap.Hud.GetComponentsInChildren<Toggle>(true)
                .FirstOrDefault(t => t.gameObject.name == "Toggle_表情手動操作 ON/OFF");
            Toggle gazeToggle = bootstrap.Hud.GetComponentsInChildren<Toggle>(true)
                .FirstOrDefault(t => t.gameObject.name == "Toggle_カーソル視線追従");
            Slider mouthOpenSlider = bootstrap.Hud.GetComponentsInChildren<Slider>(true)
                .FirstOrDefault(s => s.gameObject.name == "Slider_口の開き");
            Slider mouthWidthSlider = bootstrap.Hud.GetComponentsInChildren<Slider>(true)
                .FirstOrDefault(s => s.gameObject.name == "Slider_口の横幅/すぼめ");
            Slider tongueOutSlider = bootstrap.Hud.GetComponentsInChildren<Slider>(true)
                .FirstOrDefault(s => s.gameObject.name == "Slider_舌出し");
            Slider eyelidSlider = bootstrap.Hud.GetComponentsInChildren<Slider>(true)
                .FirstOrDefault(s => s.gameObject.name == "Slider_まぶた開度");

            Assert.That(overrideToggle, Is.Not.Null, "Facial override toggle must exist.");
            Assert.That(gazeToggle, Is.Not.Null, "Cursor gaze follow toggle must exist.");
            Assert.That(mouthOpenSlider, Is.Not.Null, "Mouth open slider must exist.");
            Assert.That(mouthWidthSlider, Is.Not.Null, "Mouth width/pucker slider must exist.");
            Assert.That(tongueOutSlider, Is.Not.Null, "Tongue out slider must exist.");
            Assert.That(eyelidSlider, Is.Not.Null, "Eyelid open slider must exist.");

            overrideToggle.isOn = true;
            gazeToggle.isOn = false;
            mouthOpenSlider.value = 0.82f;
            mouthWidthSlider.value = -0.85f;
            tongueOutSlider.value = 0.68f;
            eyelidSlider.value = 0.45f;

            bootstrap.StepFrame(0.016f, 0.5f, edgeLockEnabled: false, reviveRequested: false);

            Assert.That(bootstrap.FacialManualOverride.Enabled, Is.True);
            Assert.That(bootstrap.FacialManualOverride.CursorGazeFollow, Is.False);
            Assert.That(bootstrap.LastFacialOutput.MouthOpen, Is.EqualTo(0.82f).Within(0.001f));
            Assert.That(bootstrap.LastFacialOutput.MouthWidth, Is.EqualTo(-0.85f).Within(0.001f));
            Assert.That(bootstrap.LastFacialOutput.TongueOut, Is.EqualTo(0.68f).Within(0.001f));
            Assert.That(bootstrap.LastFacialOutput.EyelidOpen, Is.EqualTo(0.45f).Within(0.001f));
        }

        [Test]
        public void GameHudController_DisablingCursorGazeFollow_CentersGazeIndependentlyOfManualOverride()
        {
            GameBootstrap bootstrap = CreateWiredBootstrap();

            Toggle overrideToggle = bootstrap.Hud.GetComponentsInChildren<Toggle>(true)
                .FirstOrDefault(t => t.gameObject.name == "Toggle_表情手動操作 ON/OFF");
            Toggle gazeToggle = bootstrap.Hud.GetComponentsInChildren<Toggle>(true)
                .FirstOrDefault(t => t.gameObject.name == "Toggle_カーソル視線追従");
            Assert.That(overrideToggle, Is.Not.Null);
            Assert.That(gazeToggle, Is.Not.Null);

            // Keep manual facial override OFF, turn cursor gaze follow OFF
            Assert.That(overrideToggle.isOn, Is.False);
            gazeToggle.isOn = false;

            Assert.That(bootstrap.FacialManualOverride.Enabled, Is.False);
            Assert.That(bootstrap.FacialManualOverride.CursorGazeFollow, Is.False);

            // Step bootstrap to verify runtime integration keeps gaze centered while physiology runs
            PhysiologySnapshot calmSnap = bootstrap.StepFrame(0.016f, 0.5f, edgeLockEnabled: false, reviveRequested: false);
            Assert.That(bootstrap.LastFacialOutput.EyeGazeOffset, Is.EqualTo(Vector2.zero));

            // Evaluate solver with explicit non-zero cursor gaze target (1, 0) & aroused physiology
            var calmOutput = bootstrap.FacialSolver.Evaluate(1.0f, new FacialRigInput
            {
                Physiology = calmSnap,
                VisionState = VisionState.Clear,
                NormalizedGazeTarget = new Vector2(1f, 0f),
                EyeAnticipationLevel = 0.5f,
                ManualOverride = bootstrap.FacialManualOverride
            });

            var arousedSnap = new PhysiologySnapshot(
                arousal: 88f,
                edgeTension: 50f,
                edgeCount: 1,
                breathingIntensity: 78f,
                airflowCapacity: 1f,
                asphyxiation: 0f,
                effectiveSensitivity: 1.2f,
                climaxRemainingSeconds: 0f,
                climaxIntensity: 0f,
                arousalState: ArousalState.EdgeZone,
                consciousnessState: ConsciousnessState.Normal,
                isBegging: false,
                breathingPhaseRad: Mathf.PI * 0.5f,
                gagTriggeredThisStep: false);

            var arousedOutput = bootstrap.FacialSolver.Evaluate(1.0f, new FacialRigInput
            {
                Physiology = arousedSnap,
                VisionState = VisionState.Clear,
                NormalizedGazeTarget = new Vector2(1f, 0f),
                ManualOverride = bootstrap.FacialManualOverride
            });

            Assert.That(calmOutput.EyeGazeOffset, Is.EqualTo(Vector2.zero));
            Assert.That(arousedOutput.EyeGazeOffset, Is.EqualTo(Vector2.zero));
            // Dynamic mouth & eyelid animations still respond to physiology
            Assert.That(arousedOutput.MouthOpen, Is.GreaterThan(calmOutput.MouthOpen + 0.15f));
            Assert.That(arousedOutput.EyelidOpen, Is.LessThan(calmOutput.EyelidOpen - 0.15f));
        }

        [Test]
        public void MainPlayScene_HasMaterialsOverlaysAudioSerializedAndIsInEditorBuildSettings()
        {
            // 1. EditorBuildSettings must include MainPlayScene.unity as enabled build scene 0
            Assert.That(EditorBuildSettings.scenes, Is.Not.Null.And.Length.GreaterThanOrEqualTo(1));
            Assert.That(EditorBuildSettings.scenes[0].path, Is.EqualTo("Assets/_Project/Scenes/MainPlayScene.unity"));
            Assert.That(EditorBuildSettings.scenes[0].enabled, Is.True);

            // 2. Shader properties for split chest/crotch zippers exist
            Shader garmentShader = Shader.Find("BDSMGame/Garment2D");
            Assert.That(garmentShader, Is.Not.Null);
            Assert.That(garmentShader.FindPropertyIndex("_ChestZipperOpen"), Is.GreaterThanOrEqualTo(0));
            Assert.That(garmentShader.FindPropertyIndex("_CrotchZipperOpen"), Is.GreaterThanOrEqualTo(0));

            // 3. Reusable materials exist
            Material skinMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_CharacterSkin2D.mat");
            Material garmentMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_Garment2D.mat");
            Material mucusMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_MucusStrand2D.mat");
            Material tubeMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_Tube2D.mat");
            Assert.That(skinMat, Is.Not.Null, "Missing Mat_CharacterSkin2D.mat");
            Assert.That(garmentMat, Is.Not.Null, "Missing Mat_Garment2D.mat");
            Assert.That(mucusMat, Is.Not.Null, "Missing Mat_MucusStrand2D.mat");
            Assert.That(tubeMat, Is.Not.Null, "Missing Mat_Tube2D.mat");

            var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/MainPlayScene.unity", OpenSceneMode.Additive);
            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                GameBootstrap bootstrap = roots.SelectMany(r => r.GetComponentsInChildren<GameBootstrap>(true)).FirstOrDefault();
                Assert.That(bootstrap, Is.Not.Null);

                Transform poseRoot = bootstrap.ActivePoseRoot.transform;
                SpriteRenderer torsoSr = poseRoot.GetComponentsInChildren<Transform>(true).First(t => t.name == "Torso").GetComponent<SpriteRenderer>();
                Assert.That(torsoSr.sharedMaterial, Is.EqualTo(skinMat), "Skin renderers must use Mat_CharacterSkin2D.");

                string[] allOverlays =
                {
                    "SuitOverlay", "MaskOverlay", "OuterGearOverlay", "CollarOverlay",
                    "EyesOverlay", "MouthExternalOverlay", "LimbWearOverlay", "RestraintsOverlay"
                };
                foreach (string overlayName in allOverlays)
                {
                    Transform overlayTr = poseRoot.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == overlayName);
                    Assert.That(overlayTr, Is.Not.Null, $"Missing overlay '{overlayName}' on pose prefab.");
                    SpriteRenderer sr = overlayTr.GetComponent<SpriteRenderer>();
                    Assert.That(sr, Is.Not.Null);
                    Assert.That(sr.sharedMaterial, Is.EqualTo(garmentMat), $"Overlay '{overlayName}' must use Mat_Garment2D.");
                }

                Transform mucusTr = poseRoot.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "MucusStrand");
                Assert.That(mucusTr, Is.Not.Null);
                Assert.That(mucusTr.GetComponent<LineRenderer>()?.sharedMaterial, Is.EqualTo(mucusMat));

                Assert.That(poseRoot.GetComponentsInChildren<Transform>(true).Any(t => t.name == "ExternalNasalTube"), Is.True);
                Assert.That(poseRoot.GetComponentsInChildren<Transform>(true).Any(t => t.name == "ExternalMouthTube"), Is.True);
                Assert.That(poseRoot.GetComponentsInChildren<Transform>(true).Any(t => t.name == "InsertionVisual"), Is.True);
                Assert.That(poseRoot.GetComponentsInChildren<Transform>(true).Any(t => t.name == "InsertionDepthMask"), Is.True);
                Assert.That(poseRoot.GetComponentsInChildren<Transform>(true).Any(t => t.name == "RotorVisual_Crotch"), Is.True);

                // 4. DynamicAudioController has serialized clips in the scene (for standalone .exe builds)
                var so = new SerializedObject(bootstrap.Audio);
                Assert.That(so.FindProperty("breathLoopClip").objectReferenceValue, Is.Not.Null, "breathLoopClip must be serialized on DynamicAudioController.");
                Assert.That(so.FindProperty("latexRubClip").objectReferenceValue, Is.Not.Null, "latexRubClip must be serialized on DynamicAudioController.");
                Assert.That(so.FindProperty("breathStateBanks").arraySize, Is.GreaterThanOrEqualTo(6), "breathStateBanks must be serialized on DynamicAudioController.");
                Assert.That(so.FindProperty("namedSfxClips").arraySize, Is.GreaterThanOrEqualTo(5), "namedSfxClips must be serialized on DynamicAudioController.");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }

        [Test]
        public void StimulationAndEvents_TriggerStimulatedMoanAndMechanicalSfx()
        {
            GameBootstrap bootstrap = CreateWiredBootstrap();
            var playedSfx = new List<string>();
            bootstrap.Audio.OnOneShotSfxPlayed += name => playedSfx.Add(name);

            // 1. Sustained active stimulation triggers StimulatedMoan
            ToyItemData rotor = bootstrap.ToyCatalog.First(t => t.Category == ToyCategory.AttachableRotor);
            bootstrap.Toys.TryAttachRotor(AttachmentPoint.Crotch, rotor, 0.7f, VibePattern.Continuous);

            float time = 0f;
            bool sawStimMoan = false;
            for (int i = 0; i < 20; i++)
            {
                time += 0.25f;
                bootstrap.StepFrame(0.25f, time, edgeLockEnabled: false, reviveRequested: false);
                if (bootstrap.Audio.CurrentVoiceEvent == VoiceEventKind.StimulatedMoan)
                {
                    sawStimMoan = true;
                    break;
                }
            }
            Assert.That(sawStimMoan, Is.True, "Sustained stimulation should trigger cadenced StimulatedMoan.");

            // 2. Zipper change plays "zipper" SFX
            OutfitItemData suit = bootstrap.OutfitCatalog.First(o => o.Slot == EquipSlot.BaseSuit);
            bootstrap.Equipment.Equip(EquipSlot.BaseSuit, suit, animate: false);
            bootstrap.Equipment.SetCrotchZipper(1f, immediate: true);
            time += 0.1f;
            bootstrap.StepFrame(0.1f, time, edgeLockEnabled: false, reviveRequested: false);
            Assert.That(playedSfx, Contains.Item("zipper"), "Opening zipper should trigger zipper SFX.");

            // 3. Air valve change plays "valve" SFX
            MaskItemData mask = bootstrap.MaskCatalog.First(m => m.HasAirValve);
            bootstrap.MaskSystem.EquipMask(mask, animate: false);
            bootstrap.MaskSystem.SetAirValveOpen(0f);
            time += 0.1f;
            bootstrap.StepFrame(0.1f, time, edgeLockEnabled: false, reviveRequested: false);
            Assert.That(playedSfx, Contains.Item("valve"), "Changing AirValveOpen should trigger valve SFX.");

            // 4. Retracting insertion plays "wet_pull" SFX
            ToyItemData piston = bootstrap.ToyCatalog.First(t => t.Category == ToyCategory.InsertionPiston);
            Assert.That(bootstrap.Toys.TryStartInsertion(BodyZone.Crotch, piston), Is.True);
            bootstrap.Toys.RetractInsertion();
            Assert.That(playedSfx, Contains.Item("wet_pull"), "Retracting insertion should trigger wet_pull SFX.");

            // 5. Restrained struggling plays "chain_creak" SFX
            for (int i = 0; i < 120 && !playedSfx.Contains("chain_creak"); i++)
            {
                time += 0.2f;
                bootstrap.StepFrame(0.2f, time, edgeLockEnabled: true, reviveRequested: false);
            }
            Assert.That(playedSfx, Contains.Item("chain_creak"), "Restrained struggling should trigger chain_creak SFX.");
        }

        [Test]
        public void BlockedDirectCanvasInsertion_FiresJapaneseToastViaBootstrap()
        {
            GameBootstrap bootstrap = CreateWiredBootstrap();
            Assert.That(bootstrap.CameraRig.SuppressRightDragPan, Is.Null);

            ToyItemData piston = bootstrap.GetDefaultToy(ToyCategory.InsertionPiston);
            Assert.That(piston, Is.Not.Null);
            bootstrap.Toys.SelectActiveToy(piston);

            OutfitItemData suit = bootstrap.GetDefaultOutfit(EquipSlot.BaseSuit);
            bootstrap.Equipment.Equip(EquipSlot.BaseSuit, suit, animate: false);
            bootstrap.Equipment.SetSuitCrotchStyle(CrotchStyle.SeamlessSolid);

            Assert.That(bootstrap.ToyTool.TryDirectInsertionClick(BodyZone.Crotch), Is.False);
            Assert.That(bootstrap.Hud.IsToastVisible, Is.True);
            Assert.That(bootstrap.Hud.LastToastMessage, Is.EqualTo("股間ジッパーを開くか、スーツを半脱ぎ／脱衣してください"));

            MaskItemData openableMask = bootstrap.MaskCatalog.First(m => m.DefaultMouthApertureMode == MouthApertureMode.Openable);
            bootstrap.MaskSystem.EquipMask(openableMask, animate: false);
            bootstrap.MaskSystem.SetInteriorMouth(MaskMouthInteriorAttachment.InnerDildo, TubeRoutingMode.InternalOnly);

            Assert.That(bootstrap.ToyTool.TryDirectInsertionClick(BodyZone.Mouth), Is.False);
            Assert.That(bootstrap.Hud.IsToastVisible, Is.True);
            Assert.That(bootstrap.Hud.LastToastMessage, Is.EqualTo("口元を開くか、口枷・インナーを外してください"));
        }

        [Test]
        public void HudToyPalette_IncludesBreathCoverAndTowelWipeWithActiveHighlights()
        {
            GameBootstrap bootstrap = CreateWiredBootstrap();
            Color accent = new Color(0.76f, 0.24f, 0.48f, 1f);

            Button breathBtn = bootstrap.Hud.GetComponentsInChildren<Button>(true)
                .FirstOrDefault(b => b.gameObject.name == "Btn_口鼻塞ぎ");
            Button towelBtn = bootstrap.Hud.GetComponentsInChildren<Button>(true)
                .FirstOrDefault(b => b.gameObject.name == "Btn_タオル拭き");
            Assert.That(breathBtn, Is.Not.Null, "Toy palette must include Btn_口鼻塞ぎ.");
            Assert.That(towelBtn, Is.Not.Null, "Toy palette must include Btn_タオル拭き.");

            breathBtn.onClick.Invoke();
            Assert.That(bootstrap.Toys.ActiveToy, Is.Not.Null);
            Assert.That(bootstrap.Toys.ActiveToy.Category, Is.EqualTo(ToyCategory.BreathCover));
            Assert.That(breathBtn.GetComponent<Image>().color, Is.EqualTo(accent));

            towelBtn.onClick.Invoke();
            Assert.That(bootstrap.Toys.ActiveToy.Category, Is.EqualTo(ToyCategory.TowelWipe));
            Assert.That(towelBtn.GetComponent<Image>().color, Is.EqualTo(accent));
            Assert.That(breathBtn.GetComponent<Image>().color, Is.Not.EqualTo(accent));

            TMP_Text[] allTexts = bootstrap.Hud.GetComponentsInChildren<TMP_Text>(true);
            Assert.That(
                allTexts.Any(t => t.text == "左ドラッグ: 操作・直接着脱 / ホイール: ズーム / 右・中ドラッグ: 視点移動 / Tab: UI切替"),
                Is.True,
                "Bottom-right control hint must reflect direct drag & right/middle camera pan.");
        }
    }
}
