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
            float breathingIntensity = 30f)
        {
            return new PhysiologySnapshot(
                arousal: 20f,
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
                breathingPhaseRad: 0f,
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

            equip.SetSuitMaterial(SuitMaterialType.Latex);
            AudioRoutingState idleLatex = logic.Resolve(in normal, masks, equip, 0f);
            Assert.That(idleLatex.ActiveRubMaterial, Is.EqualTo(SuitMaterialType.Latex));
            Assert.That(idleLatex.RubVolume, Is.EqualTo(0f).Within(0.0001f));

            AudioRoutingState rubLatex = logic.Resolve(in normal, masks, equip, 0.5f);
            Assert.That(rubLatex.RubVolume, Is.GreaterThan(0.4f));
            Assert.That(rubLatex.RubPitch, Is.InRange(0.8f, 1.6f));

            equip.SetSuitMaterial(SuitMaterialType.Zentai);
            AudioRoutingState struggleZentai = logic.Resolve(in struggling, masks, equip, 0f);
            Assert.That(struggleZentai.ActiveRubMaterial, Is.EqualTo(SuitMaterialType.Zentai));
            Assert.That(struggleZentai.RubVolume, Is.GreaterThan(0.4f));
            Assert.That(struggleZentai.RubPitch, Is.InRange(0.8f, 1.6f));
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
    }
}
