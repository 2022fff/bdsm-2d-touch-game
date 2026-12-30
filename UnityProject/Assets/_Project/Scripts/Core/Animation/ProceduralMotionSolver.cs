using BDSMGame.Core.Physiology;
using UnityEngine;

namespace BDSMGame.Core.Animation
{
    public struct ProceduralMotionInput
    {
        public PhysiologySnapshot Physiology;
        public bool ArmsRestrained;
        public bool WearingMask;
        public bool MaskLocked;
        public float EyeAnticipationLevel;
        public float ActiveRotorIntensity;
        public float InsertionReflexPulse;
        public float GagPulse;
        public float AfterglowTouchTwitch;
    }

    public readonly struct ProceduralMotionOutput
    {
        public float ChestBreathOffset { get; }
        public float MicroTremorAmplitude { get; }
        public Vector2 MicroTremorOffset { get; }
        public Vector2 TorsoStruggleOffset { get; }
        public float HeadShakeAngle { get; }
        public float ClimaxArchAmount { get; }
        public float UnconsciousDroopWeight { get; }
        public float ArmMaskPullWeight { get; }
        public float RestraintChainTension { get; }
        public float MaskEdgeStretchAmount { get; }
        public float GagHunchAmount { get; }
        public float BeggingHipSway { get; }

        public ProceduralMotionOutput(
            float chestBreathOffset,
            float microTremorAmplitude,
            Vector2 microTremorOffset,
            Vector2 torsoStruggleOffset,
            float headShakeAngle,
            float climaxArchAmount,
            float unconsciousDroopWeight,
            float armMaskPullWeight,
            float restraintChainTension,
            float maskEdgeStretchAmount,
            float gagHunchAmount,
            float beggingHipSway)
        {
            ChestBreathOffset = chestBreathOffset;
            MicroTremorAmplitude = microTremorAmplitude;
            MicroTremorOffset = microTremorOffset;
            TorsoStruggleOffset = torsoStruggleOffset;
            HeadShakeAngle = headShakeAngle;
            ClimaxArchAmount = climaxArchAmount;
            UnconsciousDroopWeight = unconsciousDroopWeight;
            ArmMaskPullWeight = armMaskPullWeight;
            RestraintChainTension = restraintChainTension;
            MaskEdgeStretchAmount = maskEdgeStretchAmount;
            GagHunchAmount = gagHunchAmount;
            BeggingHipSway = beggingHipSway;
        }

        public bool HasAnyNaN()
        {
            return IsInvalid(ChestBreathOffset)
                || IsInvalid(MicroTremorAmplitude)
                || IsInvalid(MicroTremorOffset.x) || IsInvalid(MicroTremorOffset.y)
                || IsInvalid(TorsoStruggleOffset.x) || IsInvalid(TorsoStruggleOffset.y)
                || IsInvalid(HeadShakeAngle)
                || IsInvalid(ClimaxArchAmount)
                || IsInvalid(UnconsciousDroopWeight)
                || IsInvalid(ArmMaskPullWeight)
                || IsInvalid(RestraintChainTension)
                || IsInvalid(MaskEdgeStretchAmount)
                || IsInvalid(GagHunchAmount)
                || IsInvalid(BeggingHipSway);
        }

        private static bool IsInvalid(float v) => float.IsNaN(v) || float.IsInfinity(v);
    }

    public sealed class ProceduralMotionSolver
    {
        public ProceduralMotionOutput Evaluate(float time, in ProceduralMotionInput input)
        {
            float safeTime = IsFinite(time) ? time : 0f;
            PhysiologySnapshot p = input.Physiology;

            float breathingIntensity = SanitizeRange(p.BreathingIntensity, 0f, 100f);
            float breathingPhase = IsFinite(p.BreathingPhaseRad) ? p.BreathingPhaseRad : 0f;
            float edgeTension = SanitizeRange(p.EdgeTension, 0f, 100f);
            float climaxIntensity = Sanitize01(p.ClimaxIntensity);

            float eyeAnticipation = Sanitize01(input.EyeAnticipationLevel);
            float rotorIntensity = Sanitize01(input.ActiveRotorIntensity);
            float insertionPulse = Sanitize01(input.InsertionReflexPulse);
            float gagPulse = Sanitize01(input.GagPulse);
            float afterglowTwitch = Sanitize01(input.AfterglowTouchTwitch);

            bool unconscious = p.ConsciousnessState == ConsciousnessState.Unconscious;
            float unconsciousDroop = unconscious ? 1f : 0f;

            // Layer 1: Breathing oscillator (slender ribcage lift)
            float chestBreathOffset = unconscious
                ? 0f
                : Mathf.Sin(breathingPhase) * Mathf.Lerp(0.015f, 0.065f, breathingIntensity / 100f);

            // Layer 2: Gag / insertion impulse
            float gagHunch = unconscious ? 0f : Mathf.Clamp01(gagPulse + insertionPulse);

            // Layer 3: Micro-tremor & anticipation (rotor-only passive vibration when unconscious)
            float tremorAmp = unconscious
                ? rotorIntensity * 0.008f
                : Mathf.Clamp01(
                    0.25f * (edgeTension / 100f) +
                    0.35f * rotorIntensity +
                    0.30f * eyeAnticipation +
                    0.35f * afterglowTwitch) * 0.03f;

            Vector2 tremorOffset = new Vector2(
                Mathf.Sin(safeTime * 47.3f),
                Mathf.Cos(safeTime * 53.7f)) * tremorAmp;

            // Layer 5: Climax convulsion & begging (evaluated before struggle so climax arch boosts chain tension)
            float climaxArch = 0f;
            if (!unconscious && p.ArousalState == ArousalState.Climax)
            {
                float convulsionWave = 0.65f + 0.35f * (0.5f + 0.5f * Mathf.Sin(safeTime * 14f));
                climaxArch = Mathf.Clamp01(climaxIntensity * convulsionWave);
            }

            float beggingHipSway = (!unconscious && p.IsBegging)
                ? Mathf.Sin(safeTime * 2.8f + 0.35f) * 0.055f
                : 0f;

            // Layer 4: Struggling, free-arm mask-pull, and restraint chain tension
            Vector2 torsoStruggle = Vector2.zero;
            float headShake = 0f;
            float armMaskPull = 0f;
            float maskEdgeStretch = 0f;
            float chainTension = unconscious && input.ArmsRestrained ? 0.2f : 0f;

            if (!unconscious)
            {
                float struggleLevel = p.ConsciousnessState switch
                {
                    ConsciousnessState.Gasping => 0.35f,
                    ConsciousnessState.Struggling => 0.85f,
                    _ => 0f
                };

                if (struggleLevel > 0f)
                {
                    float sx = Mathf.Sin(safeTime * 6.7f) * 0.6f + Mathf.Sin(safeTime * 11.3f + 1.1f) * 0.4f;
                    float sy = Mathf.Sin(safeTime * 5.1f + 0.7f) * 0.5f + Mathf.Cos(safeTime * 9.7f) * 0.5f;
                    torsoStruggle = new Vector2(sx * 0.08f, sy * 0.045f) * struggleLevel;
                    headShake = (Mathf.Sin(safeTime * 7.9f) * 0.65f + Mathf.Sin(safeTime * 13.1f + 0.5f) * 0.35f) * 14f * struggleLevel;
                }

                if (!input.ArmsRestrained && input.WearingMask && struggleLevel > 0f)
                {
                    float osc = 0.5f + 0.5f * Mathf.Sin(safeTime * 5.2f);
                    armMaskPull = p.ConsciousnessState == ConsciousnessState.Struggling
                        ? Mathf.Lerp(0.72f, 0.96f, osc)
                        : Mathf.Lerp(0.28f, 0.46f, osc);

                    if (input.MaskLocked)
                    {
                        maskEdgeStretch = Mathf.Clamp01(armMaskPull * 0.75f);
                    }
                }
                else if (input.ArmsRestrained)
                {
                    float baseStruggleTension = p.ConsciousnessState switch
                    {
                        ConsciousnessState.Struggling => 0.74f,
                        ConsciousnessState.Gasping => 0.32f,
                        _ => 0f
                    };
                    chainTension = Mathf.Clamp01(baseStruggleTension + climaxArch * 0.45f);
                }
            }

            return new ProceduralMotionOutput(
                chestBreathOffset,
                tremorAmp,
                tremorOffset,
                torsoStruggle,
                headShake,
                climaxArch,
                unconsciousDroop,
                armMaskPull,
                chainTension,
                maskEdgeStretch,
                gagHunch,
                beggingHipSway);
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        private static float Sanitize01(float v) => IsFinite(v) ? Mathf.Clamp01(v) : 0f;
        private static float SanitizeRange(float v, float min, float max) => IsFinite(v) ? Mathf.Clamp(v, min, max) : min;
    }
}
