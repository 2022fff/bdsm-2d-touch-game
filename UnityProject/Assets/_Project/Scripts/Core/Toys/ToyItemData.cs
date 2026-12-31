using UnityEngine;

namespace BDSMGame.Core.Toys
{
    [CreateAssetMenu(menuName = "BDSMGame/Toy Item")]
    public sealed class ToyItemData : ScriptableObject
    {
        public string ToyId;
        public string DisplayName;
        public ToyCategory Category;
        public float BaseStimulationRate;
        [Range(0f, 1f)] public float IntimidationLevel;
        [Range(0f, 1f)] public float WhipMarkIntensity;
        public Sprite IconSprite;

        public static ToyItemData CreateRuntime(
            string id,
            string displayName,
            ToyCategory category,
            float baseStimRate,
            float intimidation = 0.6f,
            float whipMark = 0f)
        {
            var item = CreateInstance<ToyItemData>();
            item.ToyId = id;
            item.DisplayName = displayName;
            item.Category = category;
            item.BaseStimulationRate = Mathf.Max(0f, baseStimRate);
            item.IntimidationLevel = Mathf.Clamp01(intimidation);
            item.WhipMarkIntensity = Mathf.Clamp01(whipMark);
            return item;
        }

        public static ToyItemData[] CreateDefaultCatalog()
        {
            return new[]
            {
                CreateRuntime("hand", "Bare Hand", ToyCategory.BareHand, baseStimRate: 8f, intimidation: 0f, whipMark: 0f),
                CreateRuntime("vibe_wand", "Handheld Vibe", ToyCategory.HandheldVibe, baseStimRate: 14f, intimidation: 0.65f, whipMark: 0f),
                CreateRuntime("rotor_mini", "Attachable Rotor", ToyCategory.AttachableRotor, baseStimRate: 10f, intimidation: 0.5f, whipMark: 0f),
                CreateRuntime("whip_crop", "Riding Crop", ToyCategory.Impact, baseStimRate: 18f, intimidation: 0.85f, whipMark: 0.55f),
                CreateRuntime("dildo_piston", "Insertion Piston", ToyCategory.InsertionPiston, baseStimRate: 16f, intimidation: 0.8f, whipMark: 0f),
                CreateRuntime("breath_cover", "口鼻塞ぎ", ToyCategory.BreathCover, baseStimRate: 0f, intimidation: 0.7f, whipMark: 0f),
                CreateRuntime("towel_wipe", "タオル拭き取り", ToyCategory.TowelWipe, baseStimRate: 0f, intimidation: 0f, whipMark: 0f)
            };
        }
    }
}
