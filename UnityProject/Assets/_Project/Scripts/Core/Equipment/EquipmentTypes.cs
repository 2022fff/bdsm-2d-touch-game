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
}
