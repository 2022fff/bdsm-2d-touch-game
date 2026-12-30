using System;
using System.Collections.Generic;
using BDSMGame.Core.Audio;
using BDSMGame.Core.Equipment;
using BDSMGame.Core.Physiology;
using BDSMGame.Runtime.Audio;
using NUnit.Framework;
using UnityEngine;

namespace BDSMGame.Tests.EditMode
{
    public class AudioRoutingLogicTests
    {
        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _createdObjects.Count; i++)
            {
                if (_createdObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_createdObjects[i]);
                }
            }
            _createdObjects.Clear();
        }

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            _createdObjects.Add(obj);
            return obj;
        }

        private static PhysiologySnapshot MakeSnapshot(
            ConsciousnessState consciousness = ConsciousnessState.Normal,
            ArousalState arousalState = ArousalState.Calm,
            float breathingIntensity = 30f,
            float arousal = 20f,
            float breathingPhaseRad = 0f)
        {
            return new PhysiologySnapshot(
                arousal: arousal,
                edgeTension: 0f,
                edgeCount: 0,
                breathingIntensity: breathingIntensity,
                airflowCapacity: 1f,
                asphyxiation: 0f,
                effectiveSensitivity: 1f,
                climaxRemainingSeconds: 0f,
                climaxIntensity: 0f,
                arousalState: arousalState,
                consciousnessState: consciousness,
                isBegging: false,
                breathingPhaseRad: breathingPhaseRad,
                gagTriggeredThisStep: false);
        }

        private MaskItemData CreateMask(
            string id,
            MaskCategory category,
            MaskSubType subType,
            MouthApertureMode mouthMode = MouthApertureMode.FixedClosed)
        {
            return Track(MaskItemData.CreateRuntime(
                id,
                id,
                category,
                subType,
                0,
                category == MaskCategory.ZentaiHood ? SuitMaterialType.Zentai : SuitMaterialType.Latex,
                baseAirflow: 0.7f,
                fixedExpression: category == MaskCategory.Kigurumi,
                defaultPeephole: true,
                defaultMouthMode: mouthMode,
                hasAirValve: true));
        }

        [Test]
        public void Resolve_CombinesMouthVoiceBankAndMaskDspIndependently()
        {
            var equip = new EquipmentStateManager();
            var masks = new MaskSystemController(equip);
            var logic = new AudioRoutingLogic();
            var phys = MakeSnapshot();

            // Unmasked + Empty -> Clear & None
            AudioRoutingState unmasked = logic.Resolve(in phys, masks, equip, 0f);
            Assert.That(unmasked.ActiveVoiceBank, Is.EqualTo(MouthVoiceBankType.Clear));
            Assert.That(unmasked.ActiveDspPreset, Is.EqualTo(MaskDspPreset.None));
            Assert.That(unmasked.DspParameters.LowPassCutoffHz, Is.EqualTo(22000f).Within(0.01f));
            Assert.That(unmasked.DspParameters.VolumeAttenuation, Is.EqualTo(1.0f).Within(0.001f));

            // Kigurumi + InnerDildo -> OralFilled & KigurumiCavityResonance
            var kig = CreateMask("kig_0", MaskCategory.Kigurumi, MaskSubType.KigurumiAnime);
            masks.SetInteriorMouth(MaskMouthInteriorAttachment.InnerDildo, TubeRoutingMode.External);
            masks.EquipMask(kig, animate: false);

            AudioRoutingState kigState = logic.Resolve(in phys, masks, equip, 0f);
            Assert.That(kigState.ActiveVoiceBank, Is.EqualTo(MouthVoiceBankType.OralFilled));
            Assert.That(kigState.ActiveDspPreset, Is.EqualTo(MaskDspPreset.KigurumiCavityResonance));
            Assert.That(kigState.DspParameters.LowPassCutoffHz, Is.EqualTo(1100f).Within(0.01f));
            Assert.That(kigState.DspParameters.ReverbLevel, Is.GreaterThan(-2000f));

            // Latex + BuiltInBallGag -> Gagged & LatexMuffle
            var latex = CreateMask("latex_0", MaskCategory.LatexMask, MaskSubType.LatexSmooth);
            masks.SetInteriorMouth(MaskMouthInteriorAttachment.BuiltInBallGag, TubeRoutingMode.External);
            masks.EquipMask(latex, animate: false);

            AudioRoutingState latexState = logic.Resolve(in phys, masks, equip, 0f);
            Assert.That(latexState.ActiveVoiceBank, Is.EqualTo(MouthVoiceBankType.Gagged));
            Assert.That(latexState.ActiveDspPreset, Is.EqualTo(MaskDspPreset.LatexMuffle));
            Assert.That(latexState.DspParameters.LowPassCutoffHz, Is.EqualTo(950f).Within(0.01f));

            // Nasal tube + restricted valve -> TubeRestricted (750Hz)
            masks.SetInteriorNasal(MaskNasalAttachment.NasalBreathingTube, TubeRoutingMode.External);
            masks.SetAirValveOpen(0.2f);
            AudioRoutingState tubeState = logic.Resolve(in phys, masks, equip, 0f);
            Assert.That(tubeState.ActiveDspPreset, Is.EqualTo(MaskDspPreset.TubeRestricted));
            Assert.That(tubeState.DspParameters.LowPassCutoffHz, Is.EqualTo(750f).Within(0.01f));

            // Zentai hood -> ZentaiFabricMuffle (2200Hz)
            masks.SetInteriorNasal(MaskNasalAttachment.None, TubeRoutingMode.External);
            masks.SetInteriorMouth(MaskMouthInteriorAttachment.None, TubeRoutingMode.External);
            var zentai = CreateMask("zentai_0", MaskCategory.ZentaiHood, MaskSubType.ZentaiFullHood);
            masks.EquipMask(zentai, animate: false);
            AudioRoutingState zentaiState = logic.Resolve(in phys, masks, equip, 0f);
            Assert.That(zentaiState.ActiveDspPreset, Is.EqualTo(MaskDspPreset.ZentaiFabricMuffle));
            Assert.That(zentaiState.DspParameters.LowPassCutoffHz, Is.EqualTo(2200f).Within(0.01f));
        }

        [Test]
        public void RapidDildoAndMouthApertureToggle_NeverLeavesStuckMuffleOrActiveBreathWhenUnconscious()
        {
            var equip = new EquipmentStateManager();
            var masks = new MaskSystemController(equip);
            var logic = new AudioRoutingLogic();
            var physNormal = MakeSnapshot(ConsciousnessState.Normal, breathingIntensity: 60f);
            var physUnconscious = MakeSnapshot(ConsciousnessState.Unconscious, breathingIntensity: 60f);

            var femaleMask = CreateMask("fem_0", MaskCategory.FemaleMask, MaskSubType.FemaleAsian, MouthApertureMode.Openable);
            masks.EquipMask(femaleMask, animate: false);

            for (int i = 0; i < 6; i++)
            {
                masks.SetInteriorMouth(MaskMouthInteriorAttachment.InnerDildo, TubeRoutingMode.External);
                masks.SetMouthApertureOpen(1f);
                AudioRoutingState filled = logic.Resolve(in physNormal, masks, equip, 0f);
                Assert.That(filled.ActiveVoiceBank, Is.EqualTo(MouthVoiceBankType.OralFilled));
                Assert.That(filled.ActiveDspPreset, Is.EqualTo(MaskDspPreset.FemaleMaskMuffle));

                masks.SetInteriorMouth(MaskMouthInteriorAttachment.None, TubeRoutingMode.External);
                masks.SetMouthApertureOpen(0.9f);
                AudioRoutingState openClear = logic.Resolve(in physNormal, masks, equip, 0f);
                Assert.That(openClear.ActiveVoiceBank, Is.EqualTo(MouthVoiceBankType.Clear));
                Assert.That(openClear.ActiveDspPreset, Is.EqualTo(MaskDspPreset.None));
                Assert.That(openClear.DspParameters.LowPassCutoffHz, Is.EqualTo(22000f).Within(0.01f));

                masks.SetMouthApertureOpen(0f);
                AudioRoutingState closedAgain = logic.Resolve(in physNormal, masks, equip, 0f);
                Assert.That(closedAgain.ActiveDspPreset, Is.EqualTo(MaskDspPreset.FemaleMaskMuffle));
            }

            // Unequip immediately resets DSP to None & 22000Hz
            masks.UnequipMask(animate: false);
            AudioRoutingState unequipped = logic.Resolve(in physNormal, masks, equip, 0f);
            Assert.That(unequipped.ActiveDspPreset, Is.EqualTo(MaskDspPreset.None));
            Assert.That(unequipped.DspParameters.LowPassCutoffHz, Is.EqualTo(22000f).Within(0.01f));
            Assert.That(unequipped.BreathingAudioActive, Is.True);

            // Unconscious disables breathing audio strictly
            AudioRoutingState unconscious = logic.Resolve(in physUnconscious, masks, equip, 0f);
            Assert.That(unconscious.BreathingAudioActive, Is.False);
        }

        [Test]
        public void VoicePriority_AllowsClimaxAndGagToInterruptIdleMoan_BlocksAllDuringUnconscious()
        {
            var logic = new AudioRoutingLogic();

            Assert.That(logic.TrySelectVoiceEvent(VoiceEventKind.Climax, VoiceEventKind.IdleMoan, isUnconscious: false), Is.True);
            Assert.That(logic.TrySelectVoiceEvent(VoiceEventKind.AutonomousGag, VoiceEventKind.IdleMoan, isUnconscious: false), Is.True);
            Assert.That(logic.TrySelectVoiceEvent(VoiceEventKind.InsertionGag, VoiceEventKind.StimulatedMoan, isUnconscious: false), Is.True);
            Assert.That(logic.TrySelectVoiceEvent(VoiceEventKind.IdleMoan, VoiceEventKind.Climax, isUnconscious: false), Is.False);
            Assert.That(logic.TrySelectVoiceEvent(VoiceEventKind.Begging, VoiceEventKind.ScreamImpact, isUnconscious: false), Is.False);

            Assert.That(logic.TrySelectVoiceEvent(VoiceEventKind.IdleMoan, VoiceEventKind.None, isUnconscious: true), Is.False);
            Assert.That(logic.TrySelectVoiceEvent(VoiceEventKind.Climax, VoiceEventKind.None, isUnconscious: true), Is.False);
            Assert.That(logic.TrySelectVoiceEvent(VoiceEventKind.ScreamImpact, VoiceEventKind.None, isUnconscious: true), Is.False);
            Assert.That(logic.TrySelectVoiceEvent(VoiceEventKind.RecoveryGasp, VoiceEventKind.None, isUnconscious: true), Is.True);
        }

        [Test]
        public void RubSfx_FollowsSuitMaterialAndStrugglingMotion()
        {
            var equip = new EquipmentStateManager();
            var masks = new MaskSystemController(equip);
            var logic = new AudioRoutingLogic();
            var normal = MakeSnapshot(ConsciousnessState.Normal);
            var struggling = MakeSnapshot(ConsciousnessState.Struggling);
            var suit = Track(OutfitItemData.CreateRuntime("rub_suit", "Rub Suit", EquipSlot.BaseSuit, SuitMaterialType.Latex, coversChest: true, coversCrotch: true));
            equip.Equip(EquipSlot.BaseSuit, suit, animate: false);

            equip.SetSuitMaterial(SuitMaterialType.Latex);
            AudioRoutingState idleLatex = logic.Resolve(in normal, masks, equip, 0f, isRubbingGarment: false);
            Assert.That(idleLatex.ActiveRubMaterial, Is.EqualTo(SuitMaterialType.Latex));
            Assert.That(idleLatex.RubVolume, Is.EqualTo(0f).Within(0.0001f));

            AudioRoutingState rubLatex = logic.Resolve(in normal, masks, equip, 0.5f, isRubbingGarment: true);
            Assert.That(rubLatex.RubVolume, Is.GreaterThan(0.4f));
            Assert.That(rubLatex.RubPitch, Is.InRange(0.8f, 1.6f));

            equip.SetSuitMaterial(SuitMaterialType.Zentai);
            AudioRoutingState struggleZentai = logic.Resolve(in struggling, masks, equip, 0f, isRubbingGarment: false);
            Assert.That(struggleZentai.ActiveRubMaterial, Is.EqualTo(SuitMaterialType.Zentai));
            Assert.That(struggleZentai.RubVolume, Is.GreaterThan(0.4f));
            Assert.That(struggleZentai.RubPitch, Is.InRange(0.8f, 1.6f));
        }

        [Test]
        public void NakedCursorMovement_ProducesZeroRubVolume_WhileGarmentDragProducesRub()
        {
            var equip = new EquipmentStateManager();
            var masks = new MaskSystemController(equip);
            var logic = new AudioRoutingLogic();
            var normal = MakeSnapshot(ConsciousnessState.Normal);
            var struggling = MakeSnapshot(ConsciousnessState.Struggling);

            // Completely naked: fast cursor motion AND struggling produce zero rub volume
            AudioRoutingState nakedMove = logic.Resolve(in normal, masks, equip, cursorRubSpeed: 0.9f, isRubbingGarment: false);
            Assert.That(nakedMove.RubVolume, Is.EqualTo(0f).Within(0.0001f));

            AudioRoutingState nakedStruggle = logic.Resolve(in struggling, masks, equip, cursorRubSpeed: 0.8f, isRubbingGarment: false);
            Assert.That(nakedStruggle.RubVolume, Is.EqualTo(0f).Within(0.0001f));

            // Wearing suit: moving cursor over empty background (isRubbingGarment == false) still produces zero rub when calm
            var suit = Track(OutfitItemData.CreateRuntime("suit_bg", "Suit", EquipSlot.BaseSuit, SuitMaterialType.Latex, coversChest: true, coversCrotch: true));
            equip.Equip(EquipSlot.BaseSuit, suit, animate: false);
            AudioRoutingState suitBgMove = logic.Resolve(in normal, masks, equip, cursorRubSpeed: 0.9f, isRubbingGarment: false);
            Assert.That(suitBgMove.RubVolume, Is.EqualTo(0f).Within(0.0001f));

            // Actively dragging on garment-covered zone produces rub sound
            AudioRoutingState suitDrag = logic.Resolve(in normal, masks, equip, cursorRubSpeed: 0.7f, isRubbingGarment: true);
            Assert.That(suitDrag.RubVolume, Is.EqualTo(0.7f).Within(0.001f));
        }

        [Test]
        public void DynamicAudioController_AppliesDspCutoffAndStopsBreathOnUnconscious()
        {
            var go = Track(new GameObject("AudioControllerTest"));
            var controller = go.AddComponent<DynamicAudioController>();

            var equip = new EquipmentStateManager();
            var masks = new MaskSystemController(equip);
            var kig = CreateMask("kig_test", MaskCategory.Kigurumi, MaskSubType.KigurumiRealistic);
            masks.EquipMask(kig, animate: false);

            var normal = MakeSnapshot(ConsciousnessState.Normal, breathingIntensity: 70f);
            controller.TickAudio(in normal, masks, equip, cursorRubSpeed: 0.3f, vibeIntensity: 0.4f, vibeUnderSuit: false);

            AudioLowPassFilter lpf = go.GetComponentInChildren<AudioLowPassFilter>();
            Assert.That(lpf, Is.Not.Null);
            Assert.That(lpf.cutoffFrequency, Is.EqualTo(1100f).Within(1f));
            Assert.That(controller.VoiceReverbFilter.reverbLevel, Is.GreaterThan(-2000f));
            Assert.That(controller.BreathLowPassFilter.cutoffFrequency, Is.EqualTo(1100f).Within(1f));
            Assert.That(controller.IsBreathingLoopActive, Is.True);
            Assert.That(controller.PlayVoiceEvent(VoiceEventKind.IdleMoan, isUnconscious: false), Is.True);
            Assert.That(controller.PlayVoiceEvent(VoiceEventKind.Climax, isUnconscious: false), Is.True);
            Assert.That(controller.PlayVoiceEvent(VoiceEventKind.IdleMoan, isUnconscious: false), Is.False);
            controller.PlayOneShotSfx("zipper");
            controller.PlayOneShotSfx("valve");

            var unconscious = MakeSnapshot(ConsciousnessState.Unconscious, breathingIntensity: 70f);
            controller.TickAudio(in unconscious, masks, equip, cursorRubSpeed: 0f, vibeIntensity: 0f, vibeUnderSuit: false);
            Assert.That(controller.IsBreathingLoopActive, Is.False);
            Assert.That(controller.PlayVoiceEvent(VoiceEventKind.Climax, isUnconscious: true), Is.False);
            Assert.That(controller.PlayVoiceEvent(VoiceEventKind.RecoveryGasp, isUnconscious: true), Is.True);

            masks.UnequipMask(animate: false);
            controller.TickAudio(in normal, masks, equip, cursorRubSpeed: 0f, vibeIntensity: 0f, vibeUnderSuit: false);
            Assert.That(lpf.cutoffFrequency, Is.EqualTo(22000f).Within(1f));
            Assert.That(controller.VoiceReverbFilter.reverbLevel, Is.EqualTo(-10000f).Within(1f));
            Assert.That(controller.IsBreathingLoopActive, Is.True);
        }

        [Test]
        public void DynamicAudioController_SyncRouting_UpdatesVoiceBankAndDspImmediately()
        {
            var go = Track(new GameObject("AudioSyncRoutingTest"));
            var controller = go.AddComponent<DynamicAudioController>();

            var equip = new EquipmentStateManager();
            var masks = new MaskSystemController(equip);
            var kig = CreateMask("kig_sync", MaskCategory.Kigurumi, MaskSubType.KigurumiAnime);
            var normal = MakeSnapshot(ConsciousnessState.Normal);

            masks.SetInteriorMouth(MaskMouthInteriorAttachment.InnerDildo, TubeRoutingMode.InternalOnly);
            masks.EquipMask(kig, animate: false);

            controller.SyncRouting(in normal, masks, equip);
            Assert.That(controller.CurrentRoutingState.ActiveVoiceBank, Is.EqualTo(MouthVoiceBankType.OralFilled));
            Assert.That(controller.CurrentRoutingState.ActiveDspPreset, Is.EqualTo(MaskDspPreset.KigurumiCavityResonance));
            Assert.That(controller.VoiceLowPassFilter.cutoffFrequency, Is.EqualTo(1100f).Within(1f));

            masks.UnequipMask(animate: false);
            controller.SyncRouting(in normal, masks, equip);
            Assert.That(controller.CurrentRoutingState.ActiveVoiceBank, Is.EqualTo(MouthVoiceBankType.Clear));
            Assert.That(controller.CurrentRoutingState.ActiveDspPreset, Is.EqualTo(MaskDspPreset.None));
            Assert.That(controller.VoiceLowPassFilter.cutoffFrequency, Is.EqualTo(22000f).Within(1f));
        }

        [Test]
        public void ResolveBreathAudioState_MapsCalmArousedEdgeGaspingStrugglingAndRecovery()
        {
            var calm = MakeSnapshot(ConsciousnessState.Normal, ArousalState.Calm, breathingIntensity: 20f, arousal: 15f);
            var arousedByBreath = MakeSnapshot(ConsciousnessState.Normal, ArousalState.Stimulated, breathingIntensity: 35f, arousal: 10f);
            var arousedByArousal = MakeSnapshot(ConsciousnessState.Normal, ArousalState.Stimulated, breathingIntensity: 20f, arousal: 30f);
            var edge = MakeSnapshot(ConsciousnessState.Normal, ArousalState.EdgeZone, breathingIntensity: 70f, arousal: 85f);
            var climax = MakeSnapshot(ConsciousnessState.Normal, ArousalState.Climax, breathingIntensity: 90f, arousal: 100f);
            var gasping = MakeSnapshot(ConsciousnessState.Gasping, ArousalState.EdgeZone, breathingIntensity: 80f, arousal: 85f);
            var struggling = MakeSnapshot(ConsciousnessState.Struggling, ArousalState.Climax, breathingIntensity: 95f, arousal: 100f);

            Assert.That(AudioRoutingLogic.ResolveBreathAudioState(in calm), Is.EqualTo(BreathAudioState.Calm));
            Assert.That(AudioRoutingLogic.ResolveBreathAudioState(in arousedByBreath), Is.EqualTo(BreathAudioState.Aroused));
            Assert.That(AudioRoutingLogic.ResolveBreathAudioState(in arousedByArousal), Is.EqualTo(BreathAudioState.Aroused));
            Assert.That(AudioRoutingLogic.ResolveBreathAudioState(in edge), Is.EqualTo(BreathAudioState.Edge));
            Assert.That(AudioRoutingLogic.ResolveBreathAudioState(in climax), Is.EqualTo(BreathAudioState.Edge));
            Assert.That(AudioRoutingLogic.ResolveBreathAudioState(in gasping), Is.EqualTo(BreathAudioState.Gasping));
            Assert.That(AudioRoutingLogic.ResolveBreathAudioState(in struggling), Is.EqualTo(BreathAudioState.Struggling));
            Assert.That(AudioRoutingLogic.ResolveBreathAudioState(in struggling, isRecovering: true), Is.EqualTo(BreathAudioState.RecoveryGasp));

            var equip = new EquipmentStateManager();
            var masks = new MaskSystemController(equip);
            var logic = new AudioRoutingLogic();
            Assert.That(logic.Resolve(in gasping, masks, equip, 0f).ActiveBreathState, Is.EqualTo(BreathAudioState.Gasping));
        }

        [Test]
        public void ClipVariationSelector_NeverRepeatsConsecutiveIndex_WhenMultipleClipsExist()
        {
            var selector = new ClipVariationSelector();
            var rng = new System.Random(42);

            Assert.That(selector.SelectNextIndex(0, -1, rng.Next), Is.EqualTo(-1));
            Assert.That(selector.SelectNextIndex(1, 0, rng.Next), Is.EqualTo(0));

            int prevIdx = -1;
            var seen = new HashSet<int>();
            for (int i = 0; i < 30; i++)
            {
                int idx = selector.SelectNextIndex(3, prevIdx, rng.Next);
                Assert.That(idx, Is.InRange(0, 2));
                if (prevIdx >= 0)
                {
                    Assert.That(idx, Is.Not.EqualTo(prevIdx));
                }
                seen.Add(idx);
                prevIdx = idx;
            }
            Assert.That(seen.Count, Is.EqualTo(3));

            int bucketPrev = -1;
            var bucketSeen = new HashSet<int>();
            for (int i = 0; i < 30; i++)
            {
                int idx = selector.SelectNextIndex("breath_calm", 3, rng.Next);
                Assert.That(idx, Is.InRange(0, 2));
                if (bucketPrev >= 0)
                {
                    Assert.That(idx, Is.Not.EqualTo(bucketPrev));
                }
                bucketSeen.Add(idx);
                bucketPrev = idx;
            }
            Assert.That(bucketSeen.Count, Is.EqualTo(3));
        }

        [Test]
        public void DynamicAudioController_LoadsMultipleBreathClipsPerState_AndCyclesWithoutConsecutiveRepeats()
        {
            var go = Track(new GameObject("AudioVariationBankTest"));
            var controller = go.AddComponent<DynamicAudioController>();

            foreach (BreathAudioState state in Enum.GetValues(typeof(BreathAudioState)))
            {
                AudioClip[] clips = controller.GetBreathClips(state);
                Assert.That(clips, Is.Not.Null, $"Breath clips missing for {state}");
                Assert.That(clips.Length, Is.GreaterThanOrEqualTo(3), $"Expected >=3 clips for {state}");
                for (int i = 0; i < clips.Length; i++)
                {
                    Assert.That(clips[i], Is.Not.Null, $"Null breath clip at {state}[{i}]");
                }

                AudioClip prevClip = null;
                var distinct = new HashSet<AudioClip>();
                for (int i = 0; i < 12; i++)
                {
                    AudioClip picked = controller.PickNextBreathClip(state);
                    Assert.That(picked, Is.Not.Null);
                    if (prevClip != null)
                    {
                        Assert.That(picked, Is.Not.SameAs(prevClip), $"Consecutive repeat in {state}");
                    }
                    distinct.Add(picked);
                    prevClip = picked;
                }
                Assert.That(distinct.Count, Is.GreaterThanOrEqualTo(3), $"Expected all 3 variations used for {state}");
            }

            foreach (MouthVoiceBankType bank in Enum.GetValues(typeof(MouthVoiceBankType)))
            {
                foreach (VoiceEventKind kind in new[] { VoiceEventKind.IdleMoan, VoiceEventKind.AutonomousGag })
                {
                    AudioClip prevVoice = null;
                    var distinctVoice = new HashSet<AudioClip>();
                    for (int i = 0; i < 12; i++)
                    {
                        AudioClip picked = controller.PickNextVoiceClip(bank, kind);
                        Assert.That(picked, Is.Not.Null, $"Null voice clip for {bank}/{kind}");
                        if (prevVoice != null)
                        {
                            Assert.That(picked, Is.Not.SameAs(prevVoice), $"Consecutive repeat in {bank}/{kind}");
                        }
                        distinctVoice.Add(picked);
                        prevVoice = picked;
                    }
                    Assert.That(distinctVoice.Count, Is.GreaterThanOrEqualTo(3), $"Expected 3 voice clips for {bank}/{kind}");
                }
            }

            // Verify TickAudio updates breath clip on state change & 2*PI cycle wrap, and stops when Unconscious
            var equip = new EquipmentStateManager();
            var masks = new MaskSystemController(equip);
            AudioSource breathSource = go.transform.Find("BreathChannel").GetComponent<AudioSource>();

            var calmStart = MakeSnapshot(ConsciousnessState.Normal, ArousalState.Calm, breathingIntensity: 20f, arousal: 10f, breathingPhaseRad: 0.5f);
            controller.TickAudio(in calmStart, masks, equip, 0f, 0f, false);
            AudioClip firstCalmClip = breathSource.clip;
            Assert.That(firstCalmClip, Is.Not.Null);

            var calmWrap = MakeSnapshot(ConsciousnessState.Normal, ArousalState.Calm, breathingIntensity: 20f, arousal: 10f, breathingPhaseRad: 0.1f);
            controller.TickAudio(in calmWrap, masks, equip, 0f, 0f, false);
            AudioClip secondCalmClip = breathSource.clip;
            Assert.That(secondCalmClip, Is.Not.Null);
            Assert.That(secondCalmClip, Is.Not.SameAs(firstCalmClip));

            var unconscious = MakeSnapshot(ConsciousnessState.Unconscious, ArousalState.Calm, breathingIntensity: 0f, arousal: 10f, breathingPhaseRad: 0f);
            controller.TickAudio(in unconscious, masks, equip, 0f, 0f, false);
            Assert.That(controller.IsBreathingLoopActive, Is.False);

            var recovered = MakeSnapshot(ConsciousnessState.Normal, ArousalState.Calm, breathingIntensity: 40f, arousal: 20f, breathingPhaseRad: 0.2f);
            controller.TickAudio(in recovered, masks, equip, 0f, 0f, false);
            Assert.That(controller.CurrentRoutingState.ActiveBreathState, Is.EqualTo(BreathAudioState.RecoveryGasp));
            Assert.That(controller.IsBreathingLoopActive, Is.True);
        }
    }
}
