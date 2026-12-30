using UnityEngine;

namespace BDSMGame.Core.Equipment
{
    [CreateAssetMenu(menuName = "BDSMGame/Material Preset")]
    public sealed class MaterialPreset : ScriptableObject
    {
        public SuitMaterialType MaterialType;
        public float DefaultGloss;
        public float DefaultSheerAlpha;
        public float WetDarkenFactor;
        public float SweatTrapMultiplier;
        public float SensitivityMultiplier;
        public float AirflowPenalty;

        public static MaterialPreset CreateDefault(SuitMaterialType type)
        {
            var preset = CreateInstance<MaterialPreset>();
            preset.MaterialType = type;

            switch (type)
            {
                case SuitMaterialType.Latex:
                    preset.DefaultGloss = 0.92f;
                    preset.DefaultSheerAlpha = 1f;
                    preset.WetDarkenFactor = 0.1f;
                    preset.SweatTrapMultiplier = 1.8f;
                    preset.SensitivityMultiplier = 0.85f;
                    preset.AirflowPenalty = 0.65f;
                    break;
                case SuitMaterialType.Zentai:
                    preset.DefaultGloss = 0.25f;
                    preset.DefaultSheerAlpha = 0.88f;
                    preset.WetDarkenFactor = 0.45f;
                    preset.SweatTrapMultiplier = 1.25f;
                    preset.SensitivityMultiplier = 0.92f;
                    preset.AirflowPenalty = 0.25f;
                    break;
                case SuitMaterialType.PvcEnamel:
                    preset.DefaultGloss = 0.85f;
                    preset.DefaultSheerAlpha = 1f;
                    preset.WetDarkenFactor = 0.1f;
                    preset.SweatTrapMultiplier = 1.7f;
                    preset.SensitivityMultiplier = 0.82f;
                    preset.AirflowPenalty = 0.7f;
                    break;
                case SuitMaterialType.Mesh:
                    preset.DefaultGloss = 0.15f;
                    preset.DefaultSheerAlpha = 0.55f;
                    preset.WetDarkenFactor = 0.35f;
                    preset.SweatTrapMultiplier = 0.6f;
                    preset.SensitivityMultiplier = 0.96f;
                    preset.AirflowPenalty = 0.05f;
                    break;
                case SuitMaterialType.Leather:
                    preset.DefaultGloss = 0.45f;
                    preset.DefaultSheerAlpha = 1f;
                    preset.WetDarkenFactor = 0.25f;
                    preset.SweatTrapMultiplier = 1.4f;
                    preset.SensitivityMultiplier = 0.78f;
                    preset.AirflowPenalty = 0.6f;
                    break;
            }

            return preset;
        }
    }

    [CreateAssetMenu(menuName = "BDSMGame/Outfit Item")]
    public class OutfitItemData : ScriptableObject
    {
        public string ItemId;
        public string DisplayName;
        public EquipSlot Slot;
        public SuitMaterialType DefaultMaterial;
        public bool CoversChest;
        public bool CoversCrotch;
        public bool RestrainsArms;
        public bool RestrainsLegs;
        public float SensitivityBonus;
        public float AirflowReduction;
        public Sprite OverlaySprite;

        public static OutfitItemData CreateRuntime(
            string id,
            string displayName,
            EquipSlot slot,
            SuitMaterialType material = SuitMaterialType.Latex,
            bool coversChest = false,
            bool coversCrotch = false,
            bool restrainsArms = false,
            float sensitivityBonus = 0f,
            float airflowReduction = 0f)
        {
            var item = CreateInstance<OutfitItemData>();
            item.ItemId = id;
            item.DisplayName = displayName;
            item.Slot = slot;
            item.DefaultMaterial = material;
            item.CoversChest = coversChest;
            item.CoversCrotch = coversCrotch;
            item.RestrainsArms = restrainsArms;
            item.SensitivityBonus = sensitivityBonus;
            item.AirflowReduction = airflowReduction;
            return item;
        }
    }

    [CreateAssetMenu(menuName = "BDSMGame/Mask Item")]
    public sealed class MaskItemData : OutfitItemData
    {
        public MaskCategory Category;
        public MaskSubType SubType;
        public int VariantIndex;
        public bool FixedExpression;
        public bool DefaultVisionPeephole;
        public MouthApertureMode DefaultMouthApertureMode;
        public bool HasAirValve;
        public bool HasNasalHolesOnly;
        public float BaseAirflow;

        public static MaskItemData CreateRuntime(
            string id,
            string displayName,
            MaskCategory category,
            MaskSubType subType,
            int variantIndex,
            SuitMaterialType material,
            float baseAirflow,
            bool fixedExpression,
            bool defaultPeephole,
            MouthApertureMode defaultMouthMode,
            bool hasAirValve = true)
        {
            var mask = CreateInstance<MaskItemData>();
            mask.ItemId = id;
            mask.DisplayName = displayName;
            mask.Slot = EquipSlot.HoodMask;
            mask.Category = category;
            mask.SubType = subType;
            mask.VariantIndex = variantIndex;
            mask.DefaultMaterial = material;
            mask.BaseAirflow = Mathf.Clamp01(baseAirflow);
            mask.AirflowReduction = 1f - mask.BaseAirflow;
            mask.FixedExpression = fixedExpression;
            mask.DefaultVisionPeephole = defaultPeephole;
            mask.DefaultMouthApertureMode = defaultMouthMode;
            mask.HasAirValve = hasAirValve;
            mask.HasNasalHolesOnly = subType == MaskSubType.LatexNasalHoleOnly;
            return mask;
        }
    }

    [CreateAssetMenu(menuName = "BDSMGame/Mask Interior Item")]
    public sealed class MaskInteriorItemData : ScriptableObject
    {
        public string ItemId;
        public string DisplayName;
        public bool IsNasalSlot;
        public MaskNasalAttachment NasalType;
        public MaskMouthInteriorAttachment MouthType;
        public float AirflowFactor;
        public bool TriggersAutonomousGag;
    }

    public static class MaskCatalogFactory
    {
        public static MaskItemData[] CreateDefaultCatalog()
        {
            var specs = new (MaskCategory cat, MaskSubType sub, int variants, SuitMaterialType mat, float airflow, bool fixedExpr, bool peephole, MouthApertureMode mouth, bool valve)[]
            {
                (MaskCategory.Kigurumi, MaskSubType.KigurumiRealistic, 2, SuitMaterialType.Latex, 0.72f, true, true, MouthApertureMode.FixedClosed, true),
                (MaskCategory.Kigurumi, MaskSubType.KigurumiAnime, 2, SuitMaterialType.Latex, 0.74f, true, true, MouthApertureMode.FixedClosed, true),
                (MaskCategory.Kigurumi, MaskSubType.KigurumiMonochromeSculpt, 2, SuitMaterialType.PvcEnamel, 0.70f, true, true, MouthApertureMode.FixedClosed, true),
                (MaskCategory.FemaleMask, MaskSubType.FemaleWestern, 2, SuitMaterialType.Latex, 0.65f, false, true, MouthApertureMode.Openable, true),
                (MaskCategory.FemaleMask, MaskSubType.FemaleAsian, 2, SuitMaterialType.Latex, 0.65f, false, true, MouthApertureMode.Openable, true),
                (MaskCategory.LatexMask, MaskSubType.LatexSculpted, 1, SuitMaterialType.Latex, 0.55f, false, false, MouthApertureMode.Openable, true),
                (MaskCategory.LatexMask, MaskSubType.LatexSmooth, 1, SuitMaterialType.Latex, 0.35f, false, false, MouthApertureMode.FixedClosed, false),
                (MaskCategory.LatexMask, MaskSubType.LatexOpenEyes, 1, SuitMaterialType.Latex, 0.45f, false, true, MouthApertureMode.FixedClosed, false),
                (MaskCategory.LatexMask, MaskSubType.LatexOpenMouth, 1, SuitMaterialType.Latex, 0.60f, false, false, MouthApertureMode.FixedOpen, false),
                (MaskCategory.LatexMask, MaskSubType.LatexNasalHoleOnly, 1, SuitMaterialType.Latex, 0.40f, false, false, MouthApertureMode.FixedClosed, false),
                (MaskCategory.LatexMask, MaskSubType.LatexAirtightValve, 1, SuitMaterialType.Latex, 0.80f, false, false, MouthApertureMode.FixedClosed, true),
                (MaskCategory.ZentaiHood, MaskSubType.ZentaiFullHood, 1, SuitMaterialType.Zentai, 0.85f, false, false, MouthApertureMode.FixedClosed, false),
            };

            int total = 0;
            for (int i = 0; i < specs.Length; i++) total += specs[i].variants;

            var catalog = new MaskItemData[total];
            int idx = 0;
            for (int i = 0; i < specs.Length; i++)
            {
                var s = specs[i];
                for (int v = 0; v < s.variants; v++)
                {
                    catalog[idx++] = MaskItemData.CreateRuntime(
                        $"mask_{s.sub}_{v}",
                        $"{s.sub} #{v + 1}",
                        s.cat,
                        s.sub,
                        v,
                        s.mat,
                        s.airflow,
                        s.fixedExpr,
                        s.peephole,
                        s.mouth,
                        s.valve);
                }
            }
            return catalog;
        }
    }
}
