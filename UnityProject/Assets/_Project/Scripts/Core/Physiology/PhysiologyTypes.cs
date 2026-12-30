namespace BDSMGame.Core.Physiology
{
    public enum BodyZone
    {
        Head,
        Face,
        Eyes,
        Mouth,
        Neck,
        ChestLeft,
        ChestRight,
        Torso,
        Waist,
        Crotch,
        ArmLeft,
        ArmRight,
        LegLeft,
        LegRight
    }

    public enum ArousalState
    {
        Calm,
        Stimulated,
        EdgeZone,
        Climax,
        Afterglow
    }

    public enum ConsciousnessState
    {
        Normal,
        Gasping,
        Struggling,
        Unconscious
    }

    public struct PhysiologyInput
    {
        public float RawStimulation;
        public float VoluntaryExertion;
        public float AirflowCapacity;
        public float SensitivityMultiplier;
        public bool EdgeLockEnabled;
        public bool HasMaskInteriorTrigger;
        public bool ReviveRequested;

        public static PhysiologyInput Default => new PhysiologyInput
        {
            AirflowCapacity = 1f,
            SensitivityMultiplier = 1f
        };
    }

    public readonly struct PhysiologySnapshot
    {
        public float Arousal { get; }
        public float EdgeTension { get; }
        public int EdgeCount { get; }
        public float BreathingIntensity { get; }
        public float AirflowCapacity { get; }
        public float Asphyxiation { get; }
        public float EffectiveSensitivity { get; }
        public float ClimaxRemainingSeconds { get; }
        public float ClimaxIntensity { get; }
        public ArousalState ArousalState { get; }
        public ConsciousnessState ConsciousnessState { get; }
        public bool IsBegging { get; }
        public float BreathingPhaseRad { get; }
        public bool GagTriggeredThisStep { get; }

        public PhysiologySnapshot(
            float arousal,
            float edgeTension,
            int edgeCount,
            float breathingIntensity,
            float airflowCapacity,
            float asphyxiation,
            float effectiveSensitivity,
            float climaxRemainingSeconds,
            float climaxIntensity,
            ArousalState arousalState,
            ConsciousnessState consciousnessState,
            bool isBegging,
            float breathingPhaseRad,
            bool gagTriggeredThisStep)
        {
            Arousal = arousal;
            EdgeTension = edgeTension;
            EdgeCount = edgeCount;
            BreathingIntensity = breathingIntensity;
            AirflowCapacity = airflowCapacity;
            Asphyxiation = asphyxiation;
            EffectiveSensitivity = effectiveSensitivity;
            ClimaxRemainingSeconds = climaxRemainingSeconds;
            ClimaxIntensity = climaxIntensity;
            ArousalState = arousalState;
            ConsciousnessState = consciousnessState;
            IsBegging = isBegging;
            BreathingPhaseRad = breathingPhaseRad;
            GagTriggeredThisStep = gagTriggeredThisStep;
        }
    }
}
