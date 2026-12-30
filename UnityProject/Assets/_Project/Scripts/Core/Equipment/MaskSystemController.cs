using System;
using UnityEngine;

namespace BDSMGame.Core.Equipment
{
    public sealed class MaskSystemController
    {
        private const float CoverageThreshold = 0.5f;
        private const float InsertionBandHigh = 0.7f;
        private const float InsertionBandLow = 0.1f;
        private const float MucusStartThreshold = 0.05f;
        private const float MucusSnapThreshold = 0.85f;
        private const float MouthOpenInsertionThreshold = 0.6f;

        private readonly EquipmentStateManager _equipment;
        private float _lastHoodProgress = 1f;
        private bool _nasalReflexFired;
        private bool _mouthReflexFired;

        public MaskItemData ActiveMask { get; private set; }
        public MaskNasalAttachment NasalAttachment { get; private set; }
        public MaskMouthInteriorAttachment MouthInteriorAttachment { get; private set; }
        public TubeRoutingMode NasalTubeRouting { get; private set; } = TubeRoutingMode.External;
        public TubeRoutingMode MouthTubeRouting { get; private set; } = TubeRoutingMode.External;
        public MouthApertureMode ActiveMouthApertureMode { get; private set; }
        public float MouthApertureOpen { get; private set; }
        public bool VisionPeepholeEnabled { get; private set; }
        public float AirValveOpen { get; private set; } = 1f;
        public bool DirectAirwayBlocked { get; private set; }
        public bool MaskLockEnabled { get; private set; } = true;
        public bool XRayPreviewEnabled { get; private set; }
        public bool IsMucusStrandActive { get; private set; }
        public float MucusStrandStretch { get; private set; }

        public event Action<MaskInteriorReflexType, float> OnInsertionReflex;
        public event Action<float> OnDetachMucusStretch;
        public event Action OnMucusStrandSnapped;

        public MaskSystemController(EquipmentStateManager equipment)
        {
            _equipment = equipment ?? throw new ArgumentNullException(nameof(equipment));
            _lastHoodProgress = _equipment.GetSlot(EquipSlot.HoodMask).Progress;
            _equipment.OnSlotProgressChanged += HandleSlotProgressChanged;
        }

        public void EquipMask(MaskItemData mask, bool animate)
        {
            if (mask == null)
            {
                UnequipMask(animate);
                return;
            }

            ActiveMask = mask;
            SetMaskMouthApertureMode(mask.DefaultMouthApertureMode);
            if (mask.DefaultMouthApertureMode == MouthApertureMode.Openable)
            {
                MouthApertureOpen = 0f;
            }

            VisionPeepholeEnabled = mask.DefaultVisionPeephole;
            _nasalReflexFired = false;
            _mouthReflexFired = false;
            IsMucusStrandActive = false;
            MucusStrandStretch = 0f;
            _lastHoodProgress = animate ? 1f : 0f;

            _equipment.Equip(EquipSlot.HoodMask, mask, animate);
        }

        public void UnequipMask(bool animate)
        {
            _equipment.Unequip(EquipSlot.HoodMask, animate);
            if (!animate || _equipment.GetSlot(EquipSlot.HoodMask).Item == null)
            {
                ActiveMask = null;
                IsMucusStrandActive = false;
                MucusStrandStretch = 0f;
                _nasalReflexFired = false;
                _mouthReflexFired = false;
            }
        }

        public void SetInteriorNasal(MaskNasalAttachment item, TubeRoutingMode routing)
        {
            NasalAttachment = item;
            NasalTubeRouting = routing;
            _nasalReflexFired = false;
        }

        public void SetInteriorMouth(MaskMouthInteriorAttachment item, TubeRoutingMode routing)
        {
            MouthInteriorAttachment = item;
            MouthTubeRouting = routing;
            _mouthReflexFired = false;
        }

        public void SetTubeRouting(bool isNasal, TubeRoutingMode routing)
        {
            if (isNasal)
            {
                NasalTubeRouting = routing;
            }
            else
            {
                MouthTubeRouting = routing;
            }
        }

        public void SetMaskMouthApertureMode(MouthApertureMode mode)
        {
            ActiveMouthApertureMode = mode;
            SetMouthApertureOpen(MouthApertureOpen);
        }

        public void SetMouthApertureOpen(float open01)
        {
            switch (ActiveMouthApertureMode)
            {
                case MouthApertureMode.FixedClosed:
                    MouthApertureOpen = 0f;
                    break;
                case MouthApertureMode.FixedOpen:
                    MouthApertureOpen = 1f;
                    break;
                default:
                    MouthApertureOpen = Mathf.Clamp01(open01);
                    break;
            }
        }

        public void SetVisionPeepholeEnabled(bool enabled) => VisionPeepholeEnabled = enabled;

        public void SetAirValveOpen(float open01) => AirValveOpen = Mathf.Clamp01(open01);

        public void SetDirectAirwayBlocked(bool blocked) => DirectAirwayBlocked = blocked;

        public void SetMaskLock(bool locked) => MaskLockEnabled = locked;

        public void SetXRayPreview(bool enabled) => XRayPreviewEnabled = enabled;

        public float ComputeAirflowCapacity()
        {
            if (DirectAirwayBlocked)
            {
                return 0f;
            }

            float airflow = 1f;

            if (IsSlotCovering(EquipSlot.HoodMask))
            {
                var hoodSlot = _equipment.GetSlot(EquipSlot.HoodMask);
                MaskItemData mask = ActiveMask ?? hoodSlot.Item as MaskItemData;

                if (mask != null)
                {
                    bool valveControlsFlow = mask.HasAirValve
                        || NasalAttachment == MaskNasalAttachment.NasalBreathingTube
                        || MouthInteriorAttachment == MaskMouthInteriorAttachment.BreathingMouthpiece;
                    airflow = valveControlsFlow ? mask.BaseAirflow * AirValveOpen : mask.BaseAirflow;
                }
                else
                {
                    airflow *= Mathf.Clamp01(1f - hoodSlot.Item.AirflowReduction);
                }

                bool mouthClear = MouthInteriorAttachment != MaskMouthInteriorAttachment.InnerDildo
                    && MouthInteriorAttachment != MaskMouthInteriorAttachment.BuiltInBallGag
                    && !IsSlotCovering(EquipSlot.MouthExternal);

                if (mouthClear && MouthApertureOpen > 0f)
                {
                    airflow += (1f - airflow) * 0.35f * MouthApertureOpen;
                }

                if (NasalAttachment == MaskNasalAttachment.NasalPlug)
                {
                    airflow *= 0.6f;
                }
                else if (NasalAttachment == MaskNasalAttachment.NasalBreathingTube)
                {
                    airflow *= 0.85f;
                }

                switch (MouthInteriorAttachment)
                {
                    case MaskMouthInteriorAttachment.BreathingMouthpiece:
                        airflow *= 0.88f;
                        break;
                    case MaskMouthInteriorAttachment.InnerDildo:
                        airflow *= 0.65f;
                        break;
                    case MaskMouthInteriorAttachment.BuiltInBallGag:
                        airflow *= 0.72f;
                        break;
                }
            }

            if (IsSlotCovering(EquipSlot.MouthExternal))
            {
                airflow *= Mathf.Clamp01(1f - _equipment.GetSlot(EquipSlot.MouthExternal).Item.AirflowReduction);
            }

            if (IsSlotCovering(EquipSlot.Collar))
            {
                airflow *= Mathf.Clamp01(1f - _equipment.GetSlot(EquipSlot.Collar).Item.AirflowReduction);
            }

            return Mathf.Clamp01(airflow);
        }

        public VisionState ComputeVisionState()
        {
            if (IsSlotCovering(EquipSlot.Eyes))
            {
                return VisionState.Blind;
            }

            if (IsSlotCovering(EquipSlot.HoodMask))
            {
                return VisionPeepholeEnabled ? VisionState.Peephole : VisionState.Blind;
            }

            return VisionState.Clear;
        }

        public MouthVoiceBankType ComputeMouthVoiceBank()
        {
            if (IsSlotCovering(EquipSlot.HoodMask))
            {
                if (MouthInteriorAttachment == MaskMouthInteriorAttachment.InnerDildo)
                {
                    return MouthVoiceBankType.OralFilled;
                }

                if (MouthInteriorAttachment == MaskMouthInteriorAttachment.BreathingMouthpiece
                    || MouthInteriorAttachment == MaskMouthInteriorAttachment.BuiltInBallGag)
                {
                    return MouthVoiceBankType.Gagged;
                }
            }

            return IsSlotCovering(EquipSlot.MouthExternal)
                ? MouthVoiceBankType.Gagged
                : MouthVoiceBankType.Clear;
        }

        public bool HasAutonomousGagTrigger()
        {
            return IsSlotCovering(EquipSlot.HoodMask)
                && (NasalAttachment == MaskNasalAttachment.NasalBreathingTube
                    || MouthInteriorAttachment == MaskMouthInteriorAttachment.InnerDildo);
        }

        public bool CanInsertIntoMouth()
        {
            if (IsSlotCovering(EquipSlot.MouthExternal))
            {
                return false;
            }

            if (!IsSlotCovering(EquipSlot.HoodMask))
            {
                return true;
            }

            return MouthInteriorAttachment == MaskMouthInteriorAttachment.None
                && MouthApertureOpen >= MouthOpenInsertionThreshold;
        }

        private bool IsSlotCovering(EquipSlot slot)
        {
            var state = _equipment.GetSlot(slot);
            return state.IsEquipped && state.Progress < CoverageThreshold;
        }

        private bool HasMucusAttachment()
        {
            return NasalAttachment == MaskNasalAttachment.NasalBreathingTube
                || MouthInteriorAttachment == MaskMouthInteriorAttachment.BreathingMouthpiece
                || MouthInteriorAttachment == MaskMouthInteriorAttachment.InnerDildo;
        }

        private void HandleSlotProgressChanged(EquipSlot slot, float progress)
        {
            if (slot != EquipSlot.HoodMask)
            {
                return;
            }

            float prev = _lastHoodProgress;
            _lastHoodProgress = progress;

            var hoodSlot = _equipment.GetSlot(EquipSlot.HoodMask);
            if (hoodSlot.Item == null)
            {
                ActiveMask = null;
                IsMucusStrandActive = false;
                MucusStrandStretch = 0f;
                return;
            }

            if (ActiveMask == null && hoodSlot.Item is MaskItemData maskItem)
            {
                ActiveMask = maskItem;
            }

            // Re-arm insertion reflexes if pulled clear of the insertion band
            if (progress > InsertionBandHigh)
            {
                _nasalReflexFired = false;
                _mouthReflexFired = false;
            }

            if (progress < prev && prev > InsertionBandLow && progress <= InsertionBandHigh)
            {
                if (!_nasalReflexFired && NasalAttachment == MaskNasalAttachment.NasalBreathingTube)
                {
                    _nasalReflexFired = true;
                    OnInsertionReflex?.Invoke(MaskInteriorReflexType.NasalTubeInsertion, progress);
                }

                if (!_mouthReflexFired)
                {
                    if (MouthInteriorAttachment == MaskMouthInteriorAttachment.InnerDildo)
                    {
                        _mouthReflexFired = true;
                        OnInsertionReflex?.Invoke(MaskInteriorReflexType.InnerDildoInsertion, progress);
                    }
                    else if (MouthInteriorAttachment == MaskMouthInteriorAttachment.BreathingMouthpiece)
                    {
                        _mouthReflexFired = true;
                        OnInsertionReflex?.Invoke(MaskInteriorReflexType.MouthpieceInsertion, progress);
                    }
                }
            }

            if (HasMucusAttachment())
            {
                if (progress >= MucusStartThreshold && progress <= MucusSnapThreshold)
                {
                    IsMucusStrandActive = true;
                    MucusStrandStretch = Mathf.Clamp01((progress - MucusStartThreshold) / (MucusSnapThreshold - MucusStartThreshold));
                    OnDetachMucusStretch?.Invoke(MucusStrandStretch);
                }
                else if (progress > MucusSnapThreshold)
                {
                    bool wasActive = IsMucusStrandActive;
                    IsMucusStrandActive = false;
                    MucusStrandStretch = 0f;
                    if (wasActive)
                    {
                        OnMucusStrandSnapped?.Invoke();
                    }
                }
                else
                {
                    IsMucusStrandActive = false;
                    MucusStrandStretch = 0f;
                }
            }
            else
            {
                IsMucusStrandActive = false;
                MucusStrandStretch = 0f;
            }

            if (hoodSlot.IsUnequipping && progress >= 0.999f)
            {
                ActiveMask = null;
            }
        }
    }
}
