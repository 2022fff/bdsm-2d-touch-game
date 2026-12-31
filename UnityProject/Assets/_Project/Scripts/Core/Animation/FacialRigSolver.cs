using BDSMGame.Core.Equipment;
using BDSMGame.Core.Physiology;
using UnityEngine;

namespace BDSMGame.Core.Animation
{
    public struct FacialManualOverride
    {
        public bool Enabled;
        public bool CursorGazeFollow;
        public float MouthOpenOverride;
        public float MouthWidthOverride;
        public float TongueOutOverride;
        public float EyelidOpenOverride;
        public Vector2 ManualGazeOverride;

        public static FacialManualOverride Default => new FacialManualOverride
        {
            Enabled = false,
            CursorGazeFollow = true,
            MouthOpenOverride = -1f,
            MouthWidthOverride = -2f,
            TongueOutOverride = -1f,
            EyelidOpenOverride = -1f
        };
    }

    public struct FacialRigInput
    {
        public PhysiologySnapshot Physiology;
        public VisionState VisionState;
        public MaskMouthInteriorAttachment MouthInterior;
        public bool OralInsertionActive;
        public float OralInsertionDepth01;
        public bool MouthExternalGagActive;
        public bool WearingMask;
        public float EyeAnticipationLevel;
        public Vector2 NormalizedGazeTarget;
        public float GagPulse;
        public float InsertionReflexPulse;
        public float DonningMouthOpenHint;
        public FacialManualOverride ManualOverride;
    }

    public readonly struct FacialRigOutput
    {
        public float BrowHeight { get; }
        public float BrowAngle { get; }
        public float EyelidOpen { get; }
        public Vector2 EyeGazeOffset { get; }
        public float PupilScale { get; }
        public float EyeHighlightAlpha { get; }
        public float EyeRollUp { get; }
        public float MouthOpen { get; }
        public float MouthWidth { get; }
        public float LipStretch { get; }
        public float TongueOut { get; }
        public float FaceFlush { get; }
        public float FacePallor { get; }
        public float LipCyanosis { get; }

        public FacialRigOutput(
            float browHeight,
            float browAngle,
            float eyelidOpen,
            Vector2 eyeGazeOffset,
            float pupilScale,
            float eyeHighlightAlpha,
            float eyeRollUp,
            float mouthOpen,
            float mouthWidth,
            float lipStretch,
            float tongueOut,
            float faceFlush,
            float facePallor,
            float lipCyanosis)
        {
            BrowHeight = browHeight;
            BrowAngle = browAngle;
            EyelidOpen = eyelidOpen;
            EyeGazeOffset = eyeGazeOffset;
            PupilScale = pupilScale;
            EyeHighlightAlpha = eyeHighlightAlpha;
            EyeRollUp = eyeRollUp;
            MouthOpen = mouthOpen;
            MouthWidth = mouthWidth;
            LipStretch = lipStretch;
            TongueOut = tongueOut;
            FaceFlush = faceFlush;
            FacePallor = facePallor;
            LipCyanosis = lipCyanosis;
        }

        public bool HasAnyNaN()
        {
            return IsInvalid(BrowHeight)
                || IsInvalid(BrowAngle)
                || IsInvalid(EyelidOpen)
                || IsInvalid(EyeGazeOffset.x) || IsInvalid(EyeGazeOffset.y)
                || IsInvalid(PupilScale)
                || IsInvalid(EyeHighlightAlpha)
                || IsInvalid(EyeRollUp)
                || IsInvalid(MouthOpen)
                || IsInvalid(MouthWidth)
                || IsInvalid(LipStretch)
                || IsInvalid(TongueOut)
                || IsInvalid(FaceFlush)
                || IsInvalid(FacePallor)
                || IsInvalid(LipCyanosis);
        }

        private static bool IsInvalid(float v) => float.IsNaN(v) || float.IsInfinity(v);
    }

    public sealed class FacialRigSolver
    {
        public FacialRigOutput Evaluate(float time, in FacialRigInput input)
        {
            float safeTime = IsFinite(time) ? time : 0f;
            PhysiologySnapshot p = input.Physiology;

            float arousal = SanitizeRange(p.Arousal, 0f, 100f);
            float edgeTension = SanitizeRange(p.EdgeTension, 0f, 100f);
            float breathing = SanitizeRange(p.BreathingIntensity, 0f, 100f);
            float asphyxiation = SanitizeRange(p.Asphyxiation, 0f, 100f);
            float climaxIntensity = Sanitize01(p.ClimaxIntensity);
            float breathingPhase = IsFinite(p.BreathingPhaseRad) ? p.BreathingPhaseRad : 0f;

            float oralDepth = Sanitize01(input.OralInsertionDepth01);
            float eyeAnticipation = Sanitize01(input.EyeAnticipationLevel);
            float gagPulse = Sanitize01(input.GagPulse);
            float insertionPulse = Sanitize01(input.InsertionReflexPulse);
            Vector2 rawGaze = new Vector2(
                SanitizeRange(input.NormalizedGazeTarget.x, -1f, 1f),
                SanitizeRange(input.NormalizedGazeTarget.y, -1f, 1f));

            bool unconscious = p.ConsciousnessState == ConsciousnessState.Unconscious;
            bool struggling = p.ConsciousnessState == ConsciousnessState.Struggling;
            bool gasping = p.ConsciousnessState == ConsciousnessState.Gasping;
            bool climax = !unconscious && p.ArousalState == ArousalState.Climax;
            bool afterglow = !unconscious && p.ArousalState == ArousalState.Afterglow;
            bool begging = !unconscious && p.IsBegging;

            float arousal01 = arousal / 100f;
            float edge01 = edgeTension / 100f;
            float breath01 = breathing / 100f;
            float breathWave = 0.5f + 0.5f * Mathf.Sin(breathingPhase);
            float gagReflex = unconscious ? 0f : Mathf.Clamp01(Mathf.Max(gagPulse, insertionPulse));

            // 1. Brows
            float browHeight;
            float browAngle;
            if (unconscious)
            {
                browHeight = -0.20f;
                browAngle = -0.10f;
            }
            else
            {
                browHeight = Mathf.Clamp(
                    eyeAnticipation * 0.40f
                    + (begging ? 0.25f : 0f)
                    - gagReflex * 0.35f
                    - (struggling ? 0.25f : 0f)
                    + (climax ? 0.18f : 0f),
                    -1f, 1f);
                browAngle = Mathf.Clamp(
                    -eyeAnticipation * 0.45f
                    - (begging ? 0.55f : 0f)
                    - (struggling ? 0.50f : 0f)
                    - gagReflex * 0.45f
                    - edge01 * 0.25f
                    - (climax ? 0.50f : 0f),
                    -1f, 1f);
            }

            // 2. Eyelids, Eyeball Gaze, Pupil Scale, Eye Highlight, Eye Roll-Up
            float eyelidOpen;
            Vector2 eyeGaze;
            float pupilScale;
            float eyeHighlightAlpha;
            float eyeRollUp;

            FacialManualOverride manual = input.ManualOverride;
            bool followCursor = manual.CursorGazeFollow;

            if (unconscious)
            {
                eyelidOpen = 0.14f;
                eyeGaze = Vector2.zero;
                pupilScale = 0.85f;
                eyeHighlightAlpha = 0f;
                eyeRollUp = 0.55f;
            }
            else
            {
                eyeHighlightAlpha = Mathf.Clamp01(1f - Mathf.InverseLerp(70f, 100f, asphyxiation) * 0.65f - (climax ? 0.12f : 0f));

                if (climax)
                {
                    eyeRollUp = Mathf.Clamp01(0.68f + climaxIntensity * 0.28f);
                }
                else
                {
                    eyeRollUp = Mathf.Clamp01(
                        (struggling ? 0.28f : 0f)
                        + gagReflex * 0.32f
                        + Mathf.InverseLerp(75f, 99f, asphyxiation) * 0.25f
                        + edge01 * 0.08f);
                }

                pupilScale = Mathf.Clamp(
                    1.0f + arousal01 * 0.22f + (climax ? 0.13f * Mathf.Max(0.6f, climaxIntensity) : 0f) - eyeAnticipation * 0.25f,
                    0.7f, 1.35f);

                if (climax)
                {
                    eyelidOpen = 0.44f + 0.08f * Mathf.Sin(safeTime * 12f);
                }
                else
                {
                    eyelidOpen = 1.0f
                        - arousal01 * 0.28f
                        - edge01 * 0.14f
                        - (afterglow ? 0.24f : 0f)
                        + eyeAnticipation * 0.22f
                        + (struggling ? 0.16f : 0f)
                        + gagReflex * 0.12f;

                    // Natural periodic auto-blink when conscious and eyes are not forced wide/closed
                    if (eyeAnticipation < 0.35f && !struggling && eyelidOpen > 0.3f)
                    {
                        float blinkCycle = Mathf.Repeat(safeTime, 3.8f);
                        if (blinkCycle < 0.14f)
                        {
                            float blinkT = Mathf.Sin((blinkCycle / 0.14f) * Mathf.PI);
                            eyelidOpen *= 1f - 0.92f * blinkT;
                        }
                    }
                }
                eyelidOpen = Mathf.Clamp(eyelidOpen, 0f, 1.2f);

                if (climax)
                {
                    eyeGaze = new Vector2(
                        Mathf.Sin(safeTime * 19.3f) * 0.18f,
                        Mathf.Cos(safeTime * 23.7f) * 0.12f);
                }
                else if (begging)
                {
                    eyeGaze = new Vector2(Mathf.Sin(safeTime * 2.1f) * 0.03f, 0.10f);
                }
                else if (!followCursor)
                {
                    eyeGaze = Vector2.zero;
                }
                else if (input.VisionState != VisionState.Blind)
                {
                    float gain = input.VisionState == VisionState.Peephole ? 0.85f : 1.0f;
                    Vector2 tremor = eyeAnticipation > 0.2f
                        ? new Vector2(Mathf.Sin(safeTime * 41f), Mathf.Cos(safeTime * 47f)) * (0.04f * eyeAnticipation)
                        : Vector2.zero;
                    eyeGaze = new Vector2(
                        Mathf.Clamp(rawGaze.x * gain + tremor.x, -1f, 1f),
                        Mathf.Clamp(rawGaze.y * gain + tremor.y, -1f, 1f));
                }
                else
                {
                    eyeGaze = new Vector2(
                        Mathf.Sin(safeTime * 0.7f) * 0.08f,
                        Mathf.Cos(safeTime * 0.5f) * 0.06f);
                }
            }

            // 3. Mouth Kinematics (Oral / Fellatio, Inner Dildo, Gags, Breathing, Begging, Climax)
            float mouthOpen;
            float mouthWidth;
            float lipStretch;
            float tongueOut;

            bool oralActive = input.OralInsertionActive || input.MouthInterior == MaskMouthInteriorAttachment.InnerDildo;
            bool gagHeldOpen = input.MouthExternalGagActive
                || input.MouthInterior == MaskMouthInteriorAttachment.BreathingMouthpiece
                || input.MouthInterior == MaskMouthInteriorAttachment.BuiltInBallGag;

            if (oralActive)
            {
                float depth = input.OralInsertionActive ? oralDepth : 0.65f;
                mouthOpen = Mathf.Clamp01(Mathf.Lerp(0.56f, 0.88f, depth) + breathWave * 0.04f);
                mouthWidth = Mathf.Clamp(Mathf.Lerp(-0.56f, -0.82f, depth), -1f, 1f);
                lipStretch = Mathf.Clamp01(Mathf.Lerp(0.68f, 0.98f, depth) + gagReflex * 0.05f);
                tongueOut = Mathf.Clamp01(Mathf.Lerp(0.36f, 0.74f, depth) + (climax ? 0.12f : 0f));
            }
            else if (gagHeldOpen)
            {
                bool isTube = input.MouthInterior == MaskMouthInteriorAttachment.BreathingMouthpiece && !input.MouthExternalGagActive;
                mouthOpen = Mathf.Clamp01(0.58f + gagReflex * 0.18f + breathWave * 0.06f);
                mouthWidth = isTube ? -0.45f : Mathf.Clamp(0.35f + gagReflex * 0.22f, -1f, 1f);
                lipStretch = Mathf.Clamp01(0.55f + gagReflex * 0.22f);
                tongueOut = Mathf.Clamp01(gagReflex * 0.28f + (climax ? 0.22f : 0f));
            }
            else if (unconscious)
            {
                mouthOpen = 0.22f;
                mouthWidth = -0.05f;
                lipStretch = 0f;
                tongueOut = 0.10f;
            }
            else
            {
                float breathOpen = breath01 * (0.14f + 0.26f * breathWave);
                float beggingOpen = begging ? 0.22f + 0.12f * Mathf.Abs(Mathf.Sin(safeTime * 6.5f)) : 0f;
                float climaxOpen = climax ? 0.62f + 0.24f * climaxIntensity : 0f;
                float distressOpen = (struggling ? 0.36f : (gasping ? 0.18f : 0f)) + gagReflex * 0.45f;
                float donningOpen = Sanitize01(input.DonningMouthOpenHint);

                mouthOpen = Mathf.Clamp01(0.04f + Mathf.Max(
                    donningOpen * 0.85f,
                    Mathf.Max(breathOpen + beggingOpen, Mathf.Max(climaxOpen, distressOpen))));
                mouthWidth = Mathf.Clamp(
                    (struggling ? 0.45f : 0f) + gagReflex * 0.40f + (climax ? 0.22f : 0f) - (begging ? 0.10f : 0f),
                    -1f, 1f);
                lipStretch = Mathf.Clamp01(Mathf.Max((climax ? 0.25f : 0f) + gagReflex * 0.35f, donningOpen * 0.40f));
                tongueOut = Mathf.Clamp01(
                    (climax ? 0.38f + 0.32f * climaxIntensity : 0f)
                    + edge01 * 0.24f
                    + gagReflex * 0.35f);
            }

            // 4. Face Flush, Face Pallor & Lip Cyanosis
            float faceFlush = Mathf.Clamp01(
                arousal01 * 0.62f
                + edge01 * 0.22f
                + (climax ? 0.28f * Mathf.Max(0.5f, climaxIntensity) : 0f)
                + (begging ? 0.12f : 0f)
                + (input.WearingMask ? 0.14f : 0f));

            float asphyxPallor = Mathf.InverseLerp(30f, 100f, asphyxiation);
            if (unconscious)
            {
                asphyxPallor = Mathf.Max(asphyxPallor, 0.85f);
            }
            float fearPallor = eyeAnticipation * 0.35f;
            float facePallor = Mathf.Clamp01(asphyxPallor + fearPallor);

            float lipCyanosis = Mathf.InverseLerp(55f, 100f, asphyxiation);
            if (unconscious)
            {
                lipCyanosis = Mathf.Max(lipCyanosis, 0.85f);
            }

            // 5. Manual Overrides
            if (manual.Enabled)
            {
                if (IsFinite(manual.MouthOpenOverride) && manual.MouthOpenOverride >= 0f)
                {
                    mouthOpen = Mathf.Clamp01(manual.MouthOpenOverride);
                }

                if (IsFinite(manual.MouthWidthOverride) && manual.MouthWidthOverride >= -1.5f)
                {
                    mouthWidth = Mathf.Clamp(manual.MouthWidthOverride, -1f, 1f);
                }

                if (IsFinite(manual.TongueOutOverride) && manual.TongueOutOverride >= 0f)
                {
                    tongueOut = Mathf.Clamp01(manual.TongueOutOverride);
                }

                if (IsFinite(manual.EyelidOpenOverride) && manual.EyelidOpenOverride >= 0f)
                {
                    eyelidOpen = Mathf.Clamp(manual.EyelidOpenOverride, 0f, 1.2f);
                }

                if (!manual.CursorGazeFollow)
                {
                    Vector2 manualGaze = new Vector2(
                        SanitizeRange(manual.ManualGazeOverride.x, -1f, 1f),
                        SanitizeRange(manual.ManualGazeOverride.y, -1f, 1f));
                    if (manualGaze.sqrMagnitude > 1e-6f)
                    {
                        eyeGaze = manualGaze;
                    }
                }
            }

            return new FacialRigOutput(
                browHeight,
                browAngle,
                eyelidOpen,
                eyeGaze,
                pupilScale,
                eyeHighlightAlpha,
                eyeRollUp,
                mouthOpen,
                mouthWidth,
                lipStretch,
                tongueOut,
                faceFlush,
                facePallor,
                lipCyanosis);
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        private static float Sanitize01(float v) => IsFinite(v) ? Mathf.Clamp01(v) : 0f;
        private static float SanitizeRange(float v, float min, float max) => IsFinite(v) ? Mathf.Clamp(v, min, max) : min;
    }
}
