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
}
