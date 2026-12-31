using System;
using System.Collections.Generic;
using BDSMGame.Core.Equipment;
using BDSMGame.Core.Physiology;
using UnityEngine;

namespace BDSMGame.Core.Audio
{
    public enum MaskDspPreset
    {
        None,
        LatexMuffle,
        KigurumiCavityResonance,
        FemaleMaskMuffle,
        ZentaiFabricMuffle,
        TubeRestricted
    }

    public enum VoiceEventKind
    {
        None,
        IdleMoan,
        StimulatedMoan,
        AutonomousGag,
        Begging,
        InsertionGag,
        ScreamImpact,
        Climax,
        RecoveryGasp
    }

    public enum BreathAudioState
    {
        Calm,
        Aroused,
        Edge,
        Gasping,
        Struggling,
        RecoveryGasp
    }

    public readonly struct MaskDspParameters
    {
        public float LowPassCutoffHz { get; }
        public float ReverbDryLevel { get; }
        public float ReverbLevel { get; }
        public float VolumeAttenuation { get; }

        public MaskDspParameters(float lowPassCutoffHz, float reverbDryLevel, float reverbLevel, float volumeAttenuation)
        {
            LowPassCutoffHz = lowPassCutoffHz;
            ReverbDryLevel = reverbDryLevel;
            ReverbLevel = reverbLevel;
            VolumeAttenuation = volumeAttenuation;
        }
    }

    public readonly struct AudioRoutingState
    {
        public MouthVoiceBankType ActiveVoiceBank { get; }
        public MaskDspPreset ActiveDspPreset { get; }
        public MaskDspParameters DspParameters { get; }
        public bool BreathingAudioActive { get; }
        public float BreathingRateMultiplier { get; }
        public SuitMaterialType ActiveRubMaterial { get; }
        public float RubPitch { get; }
        public float RubVolume { get; }
        public BreathAudioState ActiveBreathState { get; }

        public AudioRoutingState(
            MouthVoiceBankType activeVoiceBank,
            MaskDspPreset activeDspPreset,
            MaskDspParameters dspParameters,
            bool breathingAudioActive,
            float breathingRateMultiplier,
            SuitMaterialType activeRubMaterial,
            float rubPitch,
            float rubVolume)
            : this(
                activeVoiceBank,
                activeDspPreset,
                dspParameters,
                breathingAudioActive,
                breathingRateMultiplier,
                activeRubMaterial,
                rubPitch,
                rubVolume,
                BreathAudioState.Calm)
        {
        }

        public AudioRoutingState(
            MouthVoiceBankType activeVoiceBank,
            MaskDspPreset activeDspPreset,
            MaskDspParameters dspParameters,
            bool breathingAudioActive,
            float breathingRateMultiplier,
            SuitMaterialType activeRubMaterial,
            float rubPitch,
            float rubVolume,
            BreathAudioState activeBreathState)
        {
            ActiveVoiceBank = activeVoiceBank;
            ActiveDspPreset = activeDspPreset;
            DspParameters = dspParameters;
            BreathingAudioActive = breathingAudioActive;
            BreathingRateMultiplier = breathingRateMultiplier;
            ActiveRubMaterial = activeRubMaterial;
            RubPitch = rubPitch;
            RubVolume = rubVolume;
            ActiveBreathState = activeBreathState;
        }
    }

    public sealed class ClipVariationSelector
    {
        private readonly Dictionary<string, int> _lastIndices = new Dictionary<string, int>();

        public int SelectNextIndex(int count, int lastIndex, Func<int, int> nextInt)
        {
            if (count <= 0)
            {
                return -1;
            }

            if (count == 1)
            {
                return 0;
            }

            Func<int, int> rng = nextInt ?? (max => UnityEngine.Random.Range(0, max));
            if (lastIndex < 0 || lastIndex >= count)
            {
                return Mod(rng(count), count);
            }

            int offset = Mod(rng(count - 1), count - 1);
            return offset >= lastIndex ? offset + 1 : offset;
        }

        public int SelectNextIndex(string bucketKey, int count, Func<int, int> nextInt = null)
        {
            string key = bucketKey ?? string.Empty;
            int lastIndex = _lastIndices.TryGetValue(key, out int prev) ? prev : -1;
            int chosen = SelectNextIndex(count, lastIndex, nextInt);
            if (chosen >= 0)
            {
                _lastIndices[key] = chosen;
            }
            return chosen;
        }

        private static int Mod(int value, int modulus)
        {
            int r = value % modulus;
            return r < 0 ? r + modulus : r;
        }
    }

    public sealed class AudioRoutingLogic
    {
        private const float MaskCoverageThreshold = 0.5f;
        private const float MouthOpenMuffleBypassThreshold = 0.6f;
        private const float MouthWideOpenThreshold = 0.85f;
        private const float RestrictedValveThreshold = 0.45f;

        public static MaskDspParameters GetDspParameters(MaskDspPreset preset)
        {
            switch (preset)
            {
                case MaskDspPreset.ZentaiFabricMuffle:
                    return new MaskDspParameters(2200f, 0f, -10000f, 0.90f);
                case MaskDspPreset.FemaleMaskMuffle:
                    return new MaskDspParameters(1250f, 0f, -10000f, 0.80f);
                case MaskDspPreset.KigurumiCavityResonance:
                    return new MaskDspParameters(1100f, -200f, -350f, 0.78f);
                case MaskDspPreset.LatexMuffle:
                    return new MaskDspParameters(950f, 0f, -10000f, 0.72f);
                case MaskDspPreset.TubeRestricted:
                    return new MaskDspParameters(750f, 0f, -10000f, 0.65f);
                default:
                    return new MaskDspParameters(22000f, 0f, -10000f, 1.0f);
            }
        }

        public static BreathAudioState ResolveBreathAudioState(in PhysiologySnapshot phys, bool isRecovering = false)
        {
            if (isRecovering)
            {
                return BreathAudioState.RecoveryGasp;
            }

            if (phys.ConsciousnessState == ConsciousnessState.Struggling)
            {
                return BreathAudioState.Struggling;
            }

            if (phys.ConsciousnessState == ConsciousnessState.Gasping)
            {
                return BreathAudioState.Gasping;
            }

            if (phys.ArousalState == ArousalState.EdgeZone || phys.ArousalState == ArousalState.Climax)
            {
                return BreathAudioState.Edge;
            }

            if (phys.BreathingIntensity >= 35f || phys.Arousal >= 30f)
            {
                return BreathAudioState.Aroused;
            }

            return BreathAudioState.Calm;
        }

        public AudioRoutingState Resolve(
            in PhysiologySnapshot phys,
            MaskSystemController mask,
            EquipmentStateManager equip,
            float cursorRubSpeed,
            bool isRecovering = false,
            bool isRubbingGarment = false)
        {
            MouthVoiceBankType voiceBank = mask != null
                ? mask.ComputeMouthVoiceBank()
                : ResolveFallbackVoiceBank(equip);

            MaskDspPreset dspPreset = ResolveDspPreset(mask, equip);
            MaskDspParameters dspParams = GetDspParameters(dspPreset);

            bool breathingActive = phys.ConsciousnessState != ConsciousnessState.Unconscious;
            float breathRate = Mathf.Lerp(0.85f, 1.85f, Mathf.Clamp01(phys.BreathingIntensity / 100f));
            BreathAudioState breathState = ResolveBreathAudioState(in phys, isRecovering);

            SuitMaterialType rubMaterial = equip != null ? equip.ActiveSuitMaterial : SuitMaterialType.Latex;
            bool wearingAnyGarment = equip != null && (
                equip.IsSlotEquipped(EquipSlot.BaseSuit)
                || equip.IsSlotEquipped(EquipSlot.HoodMask)
                || equip.IsSlotEquipped(EquipSlot.LimbWear));
            float struggleRub = (wearingAnyGarment && phys.ConsciousnessState == ConsciousnessState.Struggling) ? 0.6f : 0f;
            float dragRub = isRubbingGarment ? Mathf.Max(0f, cursorRubSpeed) : 0f;
            float rubVolume = Mathf.Clamp01(dragRub + struggleRub);
            float rubPitch = rubVolume > 0f ? Mathf.Lerp(0.8f, 1.6f, rubVolume) : 1.0f;

            return new AudioRoutingState(
                voiceBank,
                dspPreset,
                dspParams,
                breathingActive,
                breathRate,
                rubMaterial,
                rubPitch,
                rubVolume,
                breathState);
        }

        public bool TrySelectVoiceEvent(VoiceEventKind candidate, VoiceEventKind currentPlaying, bool isUnconscious)
        {
            if (isUnconscious)
            {
                return candidate == VoiceEventKind.RecoveryGasp;
            }

            if (candidate == VoiceEventKind.None)
            {
                return false;
            }

            return GetPriority(candidate) >= GetPriority(currentPlaying);
        }

        private static MouthVoiceBankType ResolveFallbackVoiceBank(EquipmentStateManager equip)
        {
            if (equip == null)
            {
                return MouthVoiceBankType.Clear;
            }

            var mouthSlot = equip.GetSlot(EquipSlot.MouthExternal);
            return mouthSlot.IsEquipped && mouthSlot.Progress < MaskCoverageThreshold
                ? MouthVoiceBankType.Gagged
                : MouthVoiceBankType.Clear;
        }

        private static MaskDspPreset ResolveDspPreset(MaskSystemController mask, EquipmentStateManager equip)
        {
            if (mask == null || mask.ActiveMask == null || equip == null || equip.GetSlot(EquipSlot.HoodMask).Progress >= MaskCoverageThreshold)
            {
                return MaskDspPreset.None;
            }

            if (mask.ActiveMouthApertureMode != MouthApertureMode.FixedClosed
                && mask.MouthApertureOpen >= MouthOpenMuffleBypassThreshold
                && mask.MouthInteriorAttachment == MaskMouthInteriorAttachment.None)
            {
                return mask.MouthApertureOpen >= MouthWideOpenThreshold
                    ? MaskDspPreset.None
                    : MaskDspPreset.ZentaiFabricMuffle;
            }

            if (mask.NasalAttachment == MaskNasalAttachment.NasalBreathingTube && mask.AirValveOpen < RestrictedValveThreshold)
            {
                return MaskDspPreset.TubeRestricted;
            }

            switch (mask.ActiveMask.Category)
            {
                case MaskCategory.Kigurumi:
                    return MaskDspPreset.KigurumiCavityResonance;
                case MaskCategory.FemaleMask:
                    return MaskDspPreset.FemaleMaskMuffle;
                case MaskCategory.ZentaiHood:
                    return MaskDspPreset.ZentaiFabricMuffle;
                case MaskCategory.LatexMask:
                    return MaskDspPreset.LatexMuffle;
                default:
                    return MaskDspPreset.None;
            }
        }

        private static int GetPriority(VoiceEventKind kind)
        {
            switch (kind)
            {
                case VoiceEventKind.RecoveryGasp: return 8;
                case VoiceEventKind.Climax: return 7;
                case VoiceEventKind.ScreamImpact: return 6;
                case VoiceEventKind.InsertionGag: return 5;
                case VoiceEventKind.Begging: return 4;
                case VoiceEventKind.AutonomousGag: return 3;
                case VoiceEventKind.StimulatedMoan: return 2;
                case VoiceEventKind.IdleMoan: return 1;
                default: return 0;
            }
        }
    }
}
