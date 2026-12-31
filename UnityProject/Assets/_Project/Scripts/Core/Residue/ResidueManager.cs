using System.Collections.Generic;
using BDSMGame.Core.Equipment;
using BDSMGame.Core.Physiology;
using UnityEngine;

namespace BDSMGame.Core.Residue
{
    public enum ResidueTarget
    {
        Body,
        Mask,
        Suit
    }

    public enum ResidueKind
    {
        Sweat,
        Mucus,
        LoveJuice
    }

    public sealed class ResidueManager
    {
        private const float WornProgressThreshold = 0.99f;

        private readonly Dictionary<(BodyZone zone, ResidueKind kind), float> _body =
            new Dictionary<(BodyZone, ResidueKind), float>();
        private readonly Dictionary<(string itemId, BodyZone zone, ResidueKind kind), float> _mask =
            new Dictionary<(string, BodyZone, ResidueKind), float>();
        private readonly Dictionary<(string itemId, BodyZone zone, ResidueKind kind), float> _suit =
            new Dictionary<(string, BodyZone, ResidueKind), float>();

        private string _lastMaskItemId;
        private string _lastSuitItemId;

        public void Accumulate(
            BodyZone zone,
            ResidueKind kind,
            float amount,
            EquipmentStateManager equip,
            MaskSystemController mask)
        {
            if (amount <= 0f)
            {
                return;
            }

            bool maskWorn = false;
            string activeMaskId = null;
            SuitMaterialType maskMaterial = SuitMaterialType.Latex;
            if (equip != null && mask != null && mask.ActiveMask != null)
            {
                var hoodSlot = equip.GetSlot(EquipSlot.HoodMask);
                if (hoodSlot.Item != null && hoodSlot.Progress < WornProgressThreshold)
                {
                    maskWorn = true;
                    activeMaskId = mask.ActiveMask.ItemId;
                    maskMaterial = mask.ActiveMask.DefaultMaterial;
                    _lastMaskItemId = activeMaskId;
                }
            }

            bool suitWorn = false;
            string activeSuitId = null;
            SuitMaterialType suitMaterial = SuitMaterialType.Latex;
            if (equip != null)
            {
                var suitSlot = equip.GetSlot(EquipSlot.BaseSuit);
                if (suitSlot.Item != null && suitSlot.Progress < WornProgressThreshold)
                {
                    suitWorn = true;
                    activeSuitId = suitSlot.Item.ItemId;
                    suitMaterial = equip.ActiveSuitMaterial;
                    _lastSuitItemId = activeSuitId;
                }
            }

            bool inMaskZone = IsMaskZone(zone);
            bool inSuitZone = IsSuitZone(zone);

            float bodyAmount = amount;
            if (kind == ResidueKind.Sweat)
            {
                if (inMaskZone && maskWorn && IsAirtight(maskMaterial))
                {
                    bodyAmount *= GetSweatTrapMultiplier(maskMaterial);
                }
                else if (inSuitZone && suitWorn && IsAirtight(suitMaterial))
                {
                    bodyAmount *= GetSweatTrapMultiplier(suitMaterial);
                }
            }

            AddClamped(_body, (zone, kind), bodyAmount);

            if (maskWorn && inMaskZone && !string.IsNullOrEmpty(activeMaskId))
            {
                AddClamped(_mask, (activeMaskId, zone, kind), amount);
            }

            if (suitWorn && inSuitZone && !string.IsNullOrEmpty(activeSuitId))
            {
                AddClamped(_suit, (activeSuitId, zone, kind), amount);
            }
        }

        public void DepositMaskDetachMucus(MaskSystemController mask, float amount)
        {
            if (amount <= 0f)
            {
                return;
            }

            if (mask != null && mask.ActiveMask != null && !string.IsNullOrEmpty(mask.ActiveMask.ItemId))
            {
                _lastMaskItemId = mask.ActiveMask.ItemId;
            }

            float faceAmount = amount * 0.6f;
            AddClamped(_body, (BodyZone.Mouth, ResidueKind.Mucus), amount);
            AddClamped(_body, (BodyZone.Face, ResidueKind.Mucus), faceAmount);

            string maskId = (mask != null && mask.ActiveMask != null) ? mask.ActiveMask.ItemId : _lastMaskItemId;
            if (!string.IsNullOrEmpty(maskId))
            {
                AddClamped(_mask, (maskId, BodyZone.Mouth, ResidueKind.Mucus), amount);
                AddClamped(_mask, (maskId, BodyZone.Face, ResidueKind.Mucus), faceAmount);
            }
        }

        public float GetResidue(ResidueTarget target, BodyZone zone, ResidueKind kind, string itemId = null)
        {
            switch (target)
            {
                case ResidueTarget.Body:
                    return _body.TryGetValue((zone, kind), out float b) ? b : 0f;

                case ResidueTarget.Mask:
                {
                    string id = itemId ?? _lastMaskItemId;
                    return !string.IsNullOrEmpty(id) && _mask.TryGetValue((id, zone, kind), out float m) ? m : 0f;
                }

                case ResidueTarget.Suit:
                {
                    string id = itemId ?? _lastSuitItemId;
                    return !string.IsNullOrEmpty(id) && _suit.TryGetValue((id, zone, kind), out float s) ? s : 0f;
                }

                default:
                    return 0f;
            }
        }

        public float GetTotalResidue(ResidueTarget target, ResidueKind kind, string itemId = null)
        {
            float peak = 0f;
            switch (target)
            {
                case ResidueTarget.Body:
                    foreach (var kv in _body)
                    {
                        if (kv.Key.kind == kind && kv.Value > peak)
                        {
                            peak = kv.Value;
                        }
                    }
                    return peak;

                case ResidueTarget.Mask:
                {
                    string id = itemId ?? _lastMaskItemId;
                    if (string.IsNullOrEmpty(id))
                    {
                        return 0f;
                    }

                    foreach (var kv in _mask)
                    {
                        if (kv.Key.itemId == id && kv.Key.kind == kind && kv.Value > peak)
                        {
                            peak = kv.Value;
                        }
                    }
                    return peak;
                }

                case ResidueTarget.Suit:
                {
                    string id = itemId ?? _lastSuitItemId;
                    if (string.IsNullOrEmpty(id))
                    {
                        return 0f;
                    }

                    foreach (var kv in _suit)
                    {
                        if (kv.Key.itemId == id && kv.Key.kind == kind && kv.Value > peak)
                        {
                            peak = kv.Value;
                        }
                    }
                    return peak;
                }

                default:
                    return 0f;
            }
        }

        public void WipeZone(ResidueTarget target, BodyZone zone, float amount, string itemId = null)
        {
            if (amount <= 0f)
            {
                return;
            }

            switch (target)
            {
                case ResidueTarget.Body:
                    WipeKind(_body, (zone, ResidueKind.Sweat), amount);
                    WipeKind(_body, (zone, ResidueKind.Mucus), amount);
                    WipeKind(_body, (zone, ResidueKind.LoveJuice), amount);
                    break;

                case ResidueTarget.Mask:
                {
                    string id = itemId ?? _lastMaskItemId;
                    if (string.IsNullOrEmpty(id))
                    {
                        return;
                    }

                    WipeKind(_mask, (id, zone, ResidueKind.Sweat), amount);
                    WipeKind(_mask, (id, zone, ResidueKind.Mucus), amount);
                    WipeKind(_mask, (id, zone, ResidueKind.LoveJuice), amount);
                    break;
                }

                case ResidueTarget.Suit:
                {
                    string id = itemId ?? _lastSuitItemId;
                    if (string.IsNullOrEmpty(id))
                    {
                        return;
                    }

                    WipeKind(_suit, (id, zone, ResidueKind.Sweat), amount);
                    WipeKind(_suit, (id, zone, ResidueKind.Mucus), amount);
                    WipeKind(_suit, (id, zone, ResidueKind.LoveJuice), amount);
                    break;
                }
            }
        }

        public void CleanTarget(ResidueTarget target, string itemId = null)
        {
            switch (target)
            {
                case ResidueTarget.Body:
                    _body.Clear();
                    break;

                case ResidueTarget.Mask:
                    RemoveMatchingItem(_mask, itemId ?? _lastMaskItemId);
                    break;

                case ResidueTarget.Suit:
                    RemoveMatchingItem(_suit, itemId ?? _lastSuitItemId);
                    break;
            }
        }

        public void TickDry(float dt, float dryRatePerSec)
        {
            if (dt <= 0f || dryRatePerSec <= 0f)
            {
                return;
            }

            float delta = dryRatePerSec * dt;
            DryDictionary(_body, delta);
            DryDictionary(_mask, delta);
            DryDictionary(_suit, delta);
        }

        private static bool IsMaskZone(BodyZone zone)
        {
            switch (zone)
            {
                case BodyZone.Head:
                case BodyZone.Face:
                case BodyZone.Eyes:
                case BodyZone.Mouth:
                case BodyZone.Neck:
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsSuitZone(BodyZone zone) => !IsMaskZone(zone);

        private static bool IsAirtight(SuitMaterialType material)
        {
            return material == SuitMaterialType.Latex || material == SuitMaterialType.PvcEnamel;
        }

        private static float GetSweatTrapMultiplier(SuitMaterialType material)
        {
            switch (material)
            {
                case SuitMaterialType.Latex: return 1.8f;
                case SuitMaterialType.PvcEnamel: return 1.7f;
                case SuitMaterialType.Leather: return 1.4f;
                case SuitMaterialType.Zentai: return 1.25f;
                case SuitMaterialType.Mesh: return 0.6f;
                default: return 1f;
            }
        }

        private static void AddClamped<TKey>(Dictionary<TKey, float> dict, TKey key, float delta)
        {
            dict.TryGetValue(key, out float current);
            dict[key] = Mathf.Clamp01(current + delta);
        }

        private static void WipeKind<TKey>(Dictionary<TKey, float> dict, TKey key, float amount)
        {
            if (!dict.TryGetValue(key, out float current))
            {
                return;
            }

            float next = current - amount;
            if (next <= 0f)
            {
                dict.Remove(key);
            }
            else
            {
                dict[key] = next;
            }
        }

        private static void RemoveMatchingItem(
            Dictionary<(string itemId, BodyZone zone, ResidueKind kind), float> dict,
            string targetId)
        {
            if (string.IsNullOrEmpty(targetId) || dict.Count == 0)
            {
                return;
            }

            var toRemove = new List<(string, BodyZone, ResidueKind)>();
            foreach (var key in dict.Keys)
            {
                if (key.itemId == targetId)
                {
                    toRemove.Add(key);
                }
            }

            for (int i = 0; i < toRemove.Count; i++)
            {
                dict.Remove(toRemove[i]);
            }
        }

        private static void DryDictionary<TKey>(Dictionary<TKey, float> dict, float delta)
        {
            if (dict.Count == 0)
            {
                return;
            }

            var keys = new List<TKey>(dict.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                TKey key = keys[i];
                float next = dict[key] - delta;
                if (next <= 0f)
                {
                    dict.Remove(key);
                }
                else
                {
                    dict[key] = next;
                }
            }
        }
    }
}
