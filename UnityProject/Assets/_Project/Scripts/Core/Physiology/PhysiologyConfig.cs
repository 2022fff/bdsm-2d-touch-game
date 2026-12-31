using UnityEngine;

namespace BDSMGame.Core.Physiology
{
    [CreateAssetMenu(menuName = "BDSMGame/Physiology Config")]
    public sealed class PhysiologyConfig : ScriptableObject
    {
        [Header("Arousal & Edging")]
        public float EdgeZoneMin = 85f;
        public float EdgeZoneMax = 99f;
        public float ArousalDecayRate = 4f;
        public float EdgeTensionGainRate = 12f;
        public float EdgeTensionDecayRate = 1.5f;

        [Header("Climax & Afterglow")]
        public float BaseClimaxDuration = 3.0f;
        public float MaxExtraClimaxDuration = 7.0f;
        public float AfterglowDuration = 6.0f;

        [Header("Oxygen Balance & Breathing")]
        public float MaxOxygenSupply = 1.0f;
        public float BaseOxygenDemand = 0.25f;
        public float MaxBreathingOxygenDemand = 0.95f;
        public float AsphyxiationRiseRate = 28f;
        public float AsphyxiationRecoveryRate = 22f;
        public float BreathingApproachSpeed = 2.5f;
        public float BaseBreathHz = 0.28f;
        public float MaxBreathHz = 1.35f;

        [Header("Sensitivity Modifiers")]
        public float MildAsphyxiationSensitivityBonus = 0.45f;
        public float EdgeTensionSensitivityBonus = 0.6f;
        public float AfterglowSensitivityBonus = 0.5f;

        [Header("Consciousness & Gag Thresholds")]
        public float GaspingThreshold = 40f;
        public float StrugglingThreshold = 75f;
        public float UnconsciousThreshold = 100f;
        public float RecoveryConsciousThreshold = 65f;
        public float BeggingEdgeThreshold = 60f;
        public float IdleGagRatePerSec = 0.05f;
        public float HeavyBreathingGagRatePerSec = 0.45f;

        public static PhysiologyConfig CreateDefault() => CreateInstance<PhysiologyConfig>();
    }
}
