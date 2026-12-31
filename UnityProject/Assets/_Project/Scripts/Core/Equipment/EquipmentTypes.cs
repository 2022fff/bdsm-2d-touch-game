using System;
using UnityEngine;

namespace BDSMGame.Core.Equipment
{
    public enum EquipSlot
    {
        HoodMask,
        Eyes,
        MouthExternal,
        Collar,
        BaseSuit,
        OuterGear,
        LimbWear,
        Restraints
    }

    public enum SuitMaterialType
    {
        Latex,
        Zentai,
        PvcEnamel,
        Mesh,
        Leather
    }

    public enum CrotchStyle
    {
        Zipper,
        CondomSheath,
        SeamlessSolid
    }

    public enum ExposureLevel
    {
        Bare,
        ThinSheath,
        LatexCovered,
        ZentaiCovered
    }

    [Serializable]
    public struct SlotColorSettings
    {
        public Color Tint;
        public float Gloss;
        public float Alpha;
        public bool UseNativeAssetColor;

        public static SlotColorSettings Default => new SlotColorSettings
        {
            Tint = Color.white,
            Gloss = 0.85f,
            Alpha = 1f,
            UseNativeAssetColor = false
        };

        public static SlotColorSettings DefaultLatex => new SlotColorSettings
        {
            Tint = new Color(0.1f, 0.1f, 0.12f, 1f),
            Gloss = 0.92f,
            Alpha = 1f,
            UseNativeAssetColor = false
        };
    }

    public sealed class EquippedSlotState
    {
        public OutfitItemData Item { get; internal set; }
        public float Progress { get; internal set; } = 1f;
        public float TargetProgress { get; internal set; } = 1f;
        public bool IsDragHeld { get; internal set; }
        public SlotColorSettings ColorSettings { get; set; } = SlotColorSettings.Default;
        internal bool IsUnequipping { get; set; }

        public bool IsEquipped => Item != null && Progress < 0.999f;
    }

    public enum VisionState
    {
        Clear,
        Peephole,
        Blind
    }

    public enum MouthVoiceBankType
    {
        Clear,
        Gagged,
        OralFilled
    }

    public enum MaskCategory
    {
        Kigurumi,
        FemaleMask,
        LatexMask,
        ZentaiHood
    }

    public enum MaskSubType
    {
        KigurumiRealistic,
        KigurumiAnime,
        KigurumiMonochromeSculpt,
        FemaleWestern,
        FemaleAsian,
        LatexSculpted,
        LatexSmooth,
        LatexOpenEyes,
        LatexOpenMouth,
        LatexNasalHoleOnly,
        LatexAirtightValve,
        ZentaiFullHood
    }

    public enum MouthApertureMode
    {
        FixedClosed,
        FixedOpen,
        Openable
    }

    public enum TubeRoutingMode
    {
        External,
        InternalOnly
    }

    public enum MaskNasalAttachment
    {
        None,
        NasalBreathingTube,
        NasalPlug
    }

    public enum MaskMouthInteriorAttachment
    {
        None,
        BreathingMouthpiece,
        InnerDildo,
        BuiltInBallGag
    }

    public enum MaskInteriorReflexType
    {
        NasalTubeInsertion,
        InnerDildoInsertion,
        MouthpieceInsertion
    }
}
