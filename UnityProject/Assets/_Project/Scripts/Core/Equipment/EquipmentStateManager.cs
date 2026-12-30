using System;
using BDSMGame.Core.Physiology;
using UnityEngine;

namespace BDSMGame.Core.Equipment
{
    public sealed class EquipmentStateManager
    {
        private const float ChestZipperOpenThreshold = 0.55f;
        private const float CrotchZipperOpenThreshold = 0.6f;
        private const float BaseSuitChestHalfOffThreshold = 0.45f;
        private const float BaseSuitCrotchHalfOffThreshold = 0.65f;
        private const float GeneralCoverageThreshold = 0.5f;

        private readonly EquippedSlotState[] _slots;
        private float _targetChestZipperOpen;
        private float _targetCrotchZipperOpen;

        public event Action OnCrotchAccessClosed;
        public event Action<EquipSlot, float> OnSlotProgressChanged;

        public SuitMaterialType ActiveSuitMaterial { get; private set; } = SuitMaterialType.Latex;
        public CrotchStyle ActiveCrotchStyle { get; private set; } = CrotchStyle.Zipper;
        public float ChestZipperOpen { get; private set; }
        public float CrotchZipperOpen { get; private set; }
        public float TweenSpeed { get; set; } = 1.25f;

        public EquipmentStateManager()
        {
            int count = Enum.GetValues(typeof(EquipSlot)).Length;
            _slots = new EquippedSlotState[count];
            for (int i = 0; i < count; i++)
            {
                _slots[i] = new EquippedSlotState();
            }
        }

        public EquippedSlotState GetSlot(EquipSlot slot) => _slots[(int)slot];

        public bool IsSlotEquipped(EquipSlot slot) => _slots[(int)slot].IsEquipped;

        public void Equip(EquipSlot slot, OutfitItemData item, bool animate)
        {
            if (item == null)
            {
                Unequip(slot, animate);
                return;
            }

            bool wasInsertable = CanInsertAtCrotch(out _);
            var state = _slots[(int)slot];
            float prevProgress = state.Progress;

            state.Item = item;
            state.IsDragHeld = false;
            state.IsUnequipping = false;
            state.TargetProgress = 0f;
            state.Progress = animate ? 1f : 0f;

            if (!Mathf.Approximately(prevProgress, state.Progress))
            {
                OnSlotProgressChanged?.Invoke(slot, state.Progress);
            }

            NotifyIfCrotchClosed(wasInsertable);
        }

        public void Unequip(EquipSlot slot, bool animate)
        {
            var state = _slots[(int)slot];
            if (state.Item == null)
            {
                return;
            }

            if (animate && state.Progress < 0.999f)
            {
                state.TargetProgress = 1f;
                state.IsDragHeld = false;
                state.IsUnequipping = true;
                return;
            }

            float prevProgress = state.Progress;
            state.Item = null;
            state.Progress = 1f;
            state.TargetProgress = 1f;
            state.IsDragHeld = false;
            state.IsUnequipping = false;

            if (!Mathf.Approximately(prevProgress, state.Progress))
            {
                OnSlotProgressChanged?.Invoke(slot, state.Progress);
            }
        }

        public void SetProgressTarget(EquipSlot slot, float target01)
        {
            var state = _slots[(int)slot];
            state.TargetProgress = Mathf.Clamp01(target01);
            state.IsDragHeld = false;
            state.IsUnequipping = false;
        }

        public void SetDragProgress(EquipSlot slot, float progress01)
        {
            bool wasInsertable = CanInsertAtCrotch(out _);
            var state = _slots[(int)slot];
            float clamped = Mathf.Clamp01(progress01);
            float prevProgress = state.Progress;

            state.Progress = clamped;
            state.TargetProgress = clamped;
            state.IsDragHeld = true;
            state.IsUnequipping = false;

            if (!Mathf.Approximately(prevProgress, clamped))
            {
                OnSlotProgressChanged?.Invoke(slot, clamped);
            }

            NotifyIfCrotchClosed(wasInsertable);
        }

        public void SetSuitMaterial(SuitMaterialType material)
        {
            ActiveSuitMaterial = material;
        }

        public void SetSlotColor(EquipSlot slot, Color color, float gloss, float alpha, bool useNativeAssetColor = false)
        {
            _slots[(int)slot].ColorSettings = new SlotColorSettings
            {
                Tint = color,
                Gloss = Mathf.Clamp01(gloss),
                Alpha = Mathf.Clamp01(alpha),
                UseNativeAssetColor = useNativeAssetColor
            };
        }

        public void SetSuitCrotchStyle(CrotchStyle style)
        {
            bool wasInsertable = CanInsertAtCrotch(out _);
            ActiveCrotchStyle = style;
            NotifyIfCrotchClosed(wasInsertable);
        }

        public void SetChestZipper(float open01, bool immediate = false)
        {
            float clamped = Mathf.Clamp01(open01);
            _targetChestZipperOpen = clamped;
            if (immediate)
            {
                ChestZipperOpen = clamped;
            }
        }

        public void SetCrotchZipper(float open01, bool immediate = false)
        {
            bool wasInsertable = CanInsertAtCrotch(out _);
            float clamped = Mathf.Clamp01(open01);
            _targetCrotchZipperOpen = clamped;
            if (immediate)
            {
                CrotchZipperOpen = clamped;
                NotifyIfCrotchClosed(wasInsertable);
            }
        }

        public void TickTweens(float dt)
        {
            if (dt <= 0f)
            {
                return;
            }

            bool wasInsertable = CanInsertAtCrotch(out _);
            float step = Mathf.Max(0f, TweenSpeed) * dt;

            for (int i = 0; i < _slots.Length; i++)
            {
                var state = _slots[i];
                if (state.IsDragHeld || Mathf.Approximately(state.Progress, state.TargetProgress))
                {
                    continue;
                }

                state.Progress = Mathf.MoveTowards(state.Progress, state.TargetProgress, step);
                OnSlotProgressChanged?.Invoke((EquipSlot)i, state.Progress);

                if (state.IsUnequipping && state.Progress >= 0.999f)
                {
                    state.Item = null;
                    state.Progress = 1f;
                    state.TargetProgress = 1f;
                    state.IsUnequipping = false;
                }
            }

            if (!Mathf.Approximately(ChestZipperOpen, _targetChestZipperOpen))
            {
                ChestZipperOpen = Mathf.MoveTowards(ChestZipperOpen, _targetChestZipperOpen, step);
            }

            if (!Mathf.Approximately(CrotchZipperOpen, _targetCrotchZipperOpen))
            {
                CrotchZipperOpen = Mathf.MoveTowards(CrotchZipperOpen, _targetCrotchZipperOpen, step);
            }

            NotifyIfCrotchClosed(wasInsertable);
        }

        public ExposureLevel GetZoneExposure(BodyZone zone)
        {
            var suit = _slots[(int)EquipSlot.BaseSuit];
            bool suitEquipped = suit.IsEquipped;

            switch (zone)
            {
                case BodyZone.ChestLeft:
                case BodyZone.ChestRight:
                    if (suitEquipped && suit.Item.CoversChest && suit.Progress < BaseSuitChestHalfOffThreshold && ChestZipperOpen < ChestZipperOpenThreshold)
                    {
                        return ToExposure(ActiveSuitMaterial);
                    }
                    return ExposureLevel.Bare;

                case BodyZone.Crotch:
                    if (suitEquipped && suit.Item.CoversCrotch && suit.Progress < BaseSuitCrotchHalfOffThreshold)
                    {
                        switch (ActiveCrotchStyle)
                        {
                            case CrotchStyle.Zipper:
                                return CrotchZipperOpen >= CrotchZipperOpenThreshold ? ExposureLevel.Bare : ToExposure(ActiveSuitMaterial);
                            case CrotchStyle.CondomSheath:
                                return ExposureLevel.ThinSheath;
                            case CrotchStyle.SeamlessSolid:
                                return ToExposure(ActiveSuitMaterial);
                        }
                    }
                    return ExposureLevel.Bare;

                case BodyZone.Torso:
                case BodyZone.Waist:
                    return suitEquipped && suit.Progress < GeneralCoverageThreshold
                        ? ToExposure(ActiveSuitMaterial)
                        : ExposureLevel.Bare;

                case BodyZone.ArmLeft:
                case BodyZone.ArmRight:
                case BodyZone.LegLeft:
                case BodyZone.LegRight:
                    if (suitEquipped && suit.Progress < GeneralCoverageThreshold)
                    {
                        return ToExposure(ActiveSuitMaterial);
                    }
                    var limbWear = _slots[(int)EquipSlot.LimbWear];
                    if (limbWear.IsEquipped && limbWear.Progress < GeneralCoverageThreshold)
                    {
                        return ToExposure(limbWear.Item.DefaultMaterial);
                    }
                    return ExposureLevel.Bare;

                case BodyZone.Head:
                case BodyZone.Face:
                case BodyZone.Eyes:
                case BodyZone.Mouth:
                    var hood = _slots[(int)EquipSlot.HoodMask];
                    return hood.IsEquipped && hood.Progress < GeneralCoverageThreshold
                        ? ToExposure(hood.Item.DefaultMaterial)
                        : ExposureLevel.Bare;

                default:
                    return ExposureLevel.Bare;
            }
        }

        public bool CanInsertAtCrotch(out bool throughCondomSheath)
        {
            ExposureLevel exposure = GetZoneExposure(BodyZone.Crotch);
            switch (exposure)
            {
                case ExposureLevel.Bare:
                    throughCondomSheath = false;
                    return true;
                case ExposureLevel.ThinSheath:
                    throughCondomSheath = true;
                    return true;
                default:
                    throughCondomSheath = false;
                    return false;
            }
        }

        public float ComputeEquipmentSensitivityMultiplier()
        {
            float sum = 1f;
            for (int i = 0; i < _slots.Length; i++)
            {
                var state = _slots[i];
                if (state.IsEquipped)
                {
                    sum += state.Item.SensitivityBonus;
                }
            }
            return sum;
        }

        public bool HasArmRestraintGear()
        {
            var restraints = _slots[(int)EquipSlot.Restraints];
            return restraints.IsEquipped && restraints.Item.RestrainsArms;
        }

        private void NotifyIfCrotchClosed(bool wasInsertable)
        {
            if (wasInsertable && !CanInsertAtCrotch(out _))
            {
                OnCrotchAccessClosed?.Invoke();
            }
        }

        private static ExposureLevel ToExposure(SuitMaterialType material)
        {
            return material == SuitMaterialType.Zentai || material == SuitMaterialType.Mesh
                ? ExposureLevel.ZentaiCovered
                : ExposureLevel.LatexCovered;
        }
    }
}
