using BDSMGame.Core.Physiology;
using UnityEngine;

namespace BDSMGame.Core.Toys
{
    public enum ToyCategory
    {
        BareHand,
        HandheldVibe,
        AttachableRotor,
        Impact,
        InsertionPiston,
        BreathCover,
        TowelWipe
    }

    public enum DirectDragKind
    {
        None,
        MaskRim,
        ChestZipper,
        CrotchZipper,
        ExternalTube
    }

    public enum VibePattern
    {
        Continuous,
        Pulse,
        Wave
    }

    public enum AttachmentPoint
    {
        BreastLeft,
        BreastRight,
        Crotch
    }

    public sealed class AttachedRotorState
    {
        private float _intensity;

        public AttachmentPoint Point { get; }
        public ToyItemData Toy { get; }

        public float Intensity
        {
            get => _intensity;
            set => _intensity = Mathf.Clamp01(value);
        }

        public VibePattern Pattern { get; set; }
        public bool IsUnderSuit { get; set; }

        public AttachedRotorState(
            AttachmentPoint point,
            ToyItemData toy,
            float intensity,
            VibePattern pattern,
            bool isUnderSuit)
        {
            Point = point;
            Toy = toy;
            Intensity = intensity;
            Pattern = pattern;
            IsUnderSuit = isUnderSuit;
        }
    }

    public sealed class InsertionRuntimeState
    {
        public bool IsActive { get; internal set; }
        public BodyZone TargetZone { get; internal set; }
        public ToyItemData Toy { get; internal set; }
        public float Depth01 { get; internal set; }
        public bool ThroughCondomSheath { get; internal set; }
        public bool AutoPistonEnabled { get; internal set; }
        public float PistonSpeed { get; internal set; }

        internal void Reset()
        {
            IsActive = false;
            Toy = null;
            Depth01 = 0f;
            ThroughCondomSheath = false;
            AutoPistonEnabled = false;
            PistonSpeed = 0f;
        }
    }
}
