using System;
using BDSMGame.Core.Equipment;
using BDSMGame.Core.Physiology;
using BDSMGame.Core.Residue;
using UnityEngine;

namespace BDSMGame.Core.Toys
{
    public sealed class ToyInteractionEngine
    {
        private readonly EquipmentStateManager _equipment;
        private readonly MaskSystemController _mask;
        private readonly ResidueManager _residue;
        private readonly AttachedRotorState[] _rotors = new AttachedRotorState[3];

        private float _handheldIntensity = 0.7f;
        private float _pistonPhase;
        private float _lastInsertionDepth;
        private float _timeSinceLastTouch = 999f;
        private bool _wasTouching;

        public event Action<BodyZone, float> OnImpactTriggered;
        public event Action<BodyZone> OnInsertionRetracted;
        public event Action<BodyZone> OnBlindStartle;

        public ToyItemData ActiveToy { get; private set; }
        public EquipmentStateManager Equipment => _equipment;
        public MaskSystemController Mask => _mask;

        public float HandheldIntensity
        {
            get => _handheldIntensity;
            set => _handheldIntensity = Mathf.Clamp01(value);
        }

        public VibePattern HandheldPattern { get; set; } = VibePattern.Continuous;
        public InsertionRuntimeState ActiveInsertion { get; } = new InsertionRuntimeState();
        public bool IsHoldingBreathCover { get; private set; }

        public ToyInteractionEngine(
            EquipmentStateManager equipment,
            MaskSystemController mask,
            ResidueManager residue = null)
        {
            _equipment = equipment ?? throw new ArgumentNullException(nameof(equipment));
            _mask = mask ?? throw new ArgumentNullException(nameof(mask));
            _residue = residue;

            _equipment.OnCrotchAccessClosed += HandleCrotchAccessClosed;
        }

        public void SelectActiveToy(ToyItemData toy) => ActiveToy = toy;

        public bool IsZoneGarmentCovered(BodyZone zone) => _equipment.GetZoneExposure(zone) != ExposureLevel.Bare;

        public static float GetZoneSensitivity(BodyZone zone)
        {
            switch (zone)
            {
                case BodyZone.Crotch: return 1.6f;
                case BodyZone.ChestLeft:
                case BodyZone.ChestRight: return 1.35f;
                case BodyZone.Mouth:
                case BodyZone.Neck: return 1.1f;
                case BodyZone.Torso:
                case BodyZone.Waist: return 0.8f;
                case BodyZone.Face:
                case BodyZone.Eyes: return 0.7f;
                default: return 0.45f;
            }
        }

        public float ComputeFrameStimulation(
            float dt,
            float time,
            BodyZone? hoveredZone,
            Vector2 cursorVelocity,
            bool pointerDown,
            bool isHoldingBreathCover,
            bool isPresentingNearEyes,
            out float eyeAnticipationLevel,
            bool isManualInsertionDragActive = false)
        {
            float safeDt = dt > 0f ? dt : 0f;

            bool breathCoverToolHeld = ActiveToy != null
                && ActiveToy.Category == ToyCategory.BreathCover
                && pointerDown
                && hoveredZone.HasValue
                && IsAirwayZone(hoveredZone.Value);
            bool effectiveBreathCover = isHoldingBreathCover || breathCoverToolHeld;

            if (effectiveBreathCover != IsHoldingBreathCover)
            {
                IsHoldingBreathCover = effectiveBreathCover;
                _mask.SetDirectAirwayBlocked(effectiveBreathCover);
            }

            eyeAnticipationLevel = 0f;
            if (isPresentingNearEyes && ActiveToy != null && ActiveToy.Category != ToyCategory.BareHand)
            {
                VisionState vision = _mask.ComputeVisionState();
                if (vision == VisionState.Clear || vision == VisionState.Peephole)
                {
                    eyeAnticipationLevel = Mathf.Clamp01(ActiveToy.IntimidationLevel);
                }
            }

            bool touchingNow = pointerDown && hoveredZone.HasValue;
            if (touchingNow)
            {
                if (!_wasTouching && _timeSinceLastTouch >= 1.5f && _mask.ComputeVisionState() == VisionState.Blind)
                {
                    OnBlindStartle?.Invoke(hoveredZone.Value);
                }
                _wasTouching = true;
                _timeSinceLastTouch = 0f;
            }
            else
            {
                _wasTouching = false;
                _timeSinceLastTouch += safeDt;
            }

            float totalStim = 0f;

            if (ActiveToy != null && pointerDown && hoveredZone.HasValue)
            {
                float exposureMult = GetExposureMultiplier(_equipment.GetZoneExposure(hoveredZone.Value));
                float zoneSens = GetZoneSensitivity(hoveredZone.Value);
                if (ActiveToy.Category == ToyCategory.BareHand)
                {
                    float speedScale = Mathf.Clamp(0.35f + cursorVelocity.magnitude * 0.25f, 0.35f, 2f);
                    totalStim += ActiveToy.BaseStimulationRate * speedScale * exposureMult * zoneSens;
                }
                else if (ActiveToy.Category == ToyCategory.HandheldVibe)
                {
                    totalStim += ActiveToy.BaseStimulationRate
                        * _handheldIntensity
                        * EvaluatePattern(HandheldPattern, time)
                        * exposureMult
                        * zoneSens;
                }
                else if (ActiveToy.Category == ToyCategory.TowelWipe && _residue != null && safeDt > 0f)
                {
                    WipeHoveredZoneResidue(hoveredZone.Value, safeDt * (0.25f + cursorVelocity.magnitude * 0.35f));
                }
            }

            for (int i = 0; i < _rotors.Length; i++)
            {
                var rotor = _rotors[i];
                if (rotor == null)
                {
                    continue;
                }

                BodyZone rotorZone = PointToZone(rotor.Point);
                rotor.IsUnderSuit = _equipment.GetZoneExposure(rotorZone) != ExposureLevel.Bare;
                totalStim += rotor.Toy.BaseStimulationRate
                    * rotor.Intensity
                    * EvaluatePattern(rotor.Pattern, time)
                    * GetZoneSensitivity(rotorZone);
            }

            if (ActiveInsertion.IsActive)
            {
                if (ActiveInsertion.TargetZone == BodyZone.Mouth && !_mask.CanInsertIntoMouth())
                {
                    RetractInsertion();
                }
                else
                {
                    float strokeScale;
                    if (!isManualInsertionDragActive && ActiveInsertion.AutoPistonEnabled && ActiveInsertion.PistonSpeed > 0f)
                    {
                        _pistonPhase += safeDt * ActiveInsertion.PistonSpeed * Mathf.PI * 2f;
                        ActiveInsertion.Depth01 = 0.5f - 0.5f * Mathf.Cos(_pistonPhase);
                        strokeScale = Mathf.Clamp(ActiveInsertion.PistonSpeed, 0.25f, 3f);
                    }
                    else
                    {
                        float manualSpeed = safeDt > 0.0001f
                            ? Mathf.Abs(ActiveInsertion.Depth01 - _lastInsertionDepth) / safeDt
                            : 0f;
                        strokeScale = Mathf.Clamp(0.35f + manualSpeed * 0.6f, 0.35f, 2.5f);
                    }

                    _lastInsertionDepth = ActiveInsertion.Depth01;
                    float sheathMult = ActiveInsertion.ThroughCondomSheath ? 0.9f : 1f;
                    float baseRate = ActiveInsertion.Toy != null ? ActiveInsertion.Toy.BaseStimulationRate : 12f;
                    totalStim += baseRate * strokeScale * sheathMult;

                    if (_residue != null && safeDt > 0f)
                    {
                        ResidueKind kind = ActiveInsertion.TargetZone == BodyZone.Mouth
                            ? ResidueKind.Mucus
                            : ResidueKind.LoveJuice;
                        _residue.Accumulate(ActiveInsertion.TargetZone, kind, 0.06f * strokeScale * safeDt, _equipment, _mask);
                    }
                }
            }

            return totalStim;
        }

        public bool TryAttachRotor(
            AttachmentPoint point,
            ToyItemData rotor,
            float intensity = 0.6f,
            VibePattern pattern = VibePattern.Continuous)
        {
            if (rotor == null || rotor.Category != ToyCategory.AttachableRotor)
            {
                return false;
            }

            bool isUnderSuit = _equipment.GetZoneExposure(PointToZone(point)) != ExposureLevel.Bare;
            _rotors[(int)point] = new AttachedRotorState(point, rotor, intensity, pattern, isUnderSuit);
            return true;
        }

        public void DetachRotor(AttachmentPoint point) => _rotors[(int)point] = null;

        public AttachedRotorState GetAttachedRotor(AttachmentPoint point) => _rotors[(int)point];

        public float GetMaxRotorIntensity(out bool anyUnderSuit)
        {
            float maxIntensity = 0f;
            anyUnderSuit = false;

            for (int i = 0; i < _rotors.Length; i++)
            {
                var rotor = _rotors[i];
                if (rotor == null)
                {
                    continue;
                }

                rotor.IsUnderSuit = _equipment.GetZoneExposure(PointToZone(rotor.Point)) != ExposureLevel.Bare;
                if (rotor.IsUnderSuit)
                {
                    anyUnderSuit = true;
                }

                if (rotor.Intensity > maxIntensity)
                {
                    maxIntensity = rotor.Intensity;
                }
            }

            return maxIntensity;
        }

        public void SetRotorControl(AttachmentPoint point, float intensity, VibePattern pattern)
        {
            var rotor = _rotors[(int)point];
            if (rotor == null)
            {
                return;
            }

            rotor.Intensity = intensity;
            rotor.Pattern = pattern;
        }

        public void SetAllRotorsIntensity(float intensity)
        {
            for (int i = 0; i < _rotors.Length; i++)
            {
                if (_rotors[i] != null)
                {
                    _rotors[i].Intensity = intensity;
                }
            }
        }

        public bool TryStartInsertion(BodyZone targetZone, ToyItemData toy)
        {
            if (toy == null || toy.Category != ToyCategory.InsertionPiston)
            {
                return false;
            }

            bool throughSheath = false;
            if (targetZone == BodyZone.Crotch)
            {
                if (!_equipment.CanInsertAtCrotch(out throughSheath))
                {
                    return false;
                }
            }
            else if (targetZone == BodyZone.Mouth)
            {
                if (!_mask.CanInsertIntoMouth())
                {
                    return false;
                }
            }
            else
            {
                return false;
            }

            if (ActiveInsertion.IsActive && ActiveInsertion.TargetZone != targetZone)
            {
                RetractInsertion();
            }

            ActiveInsertion.IsActive = true;
            ActiveInsertion.TargetZone = targetZone;
            ActiveInsertion.Toy = toy;
            ActiveInsertion.Depth01 = 0.2f;
            ActiveInsertion.ThroughCondomSheath = throughSheath;
            ActiveInsertion.AutoPistonEnabled = false;
            ActiveInsertion.PistonSpeed = 1f;
            _pistonPhase = Mathf.Acos(Mathf.Clamp(1f - 2f * ActiveInsertion.Depth01, -1f, 1f));
            _lastInsertionDepth = ActiveInsertion.Depth01;
            return true;
        }

        public void UpdateInsertionStroke(float depth01, bool autoPiston, float pistonSpeed)
        {
            if (!ActiveInsertion.IsActive)
            {
                return;
            }

            ActiveInsertion.Depth01 = Mathf.Clamp01(depth01);
            ActiveInsertion.AutoPistonEnabled = autoPiston;
            ActiveInsertion.PistonSpeed = Mathf.Max(0f, pistonSpeed);
            _pistonPhase = Mathf.Acos(Mathf.Clamp(1f - 2f * ActiveInsertion.Depth01, -1f, 1f));
        }

        public void RetractInsertion()
        {
            if (!ActiveInsertion.IsActive)
            {
                return;
            }

            BodyZone retractedZone = ActiveInsertion.TargetZone;
            ActiveInsertion.Reset();
            _pistonPhase = 0f;
            _lastInsertionDepth = 0f;

            if (_residue != null)
            {
                ResidueKind kind = retractedZone == BodyZone.Mouth ? ResidueKind.Mucus : ResidueKind.LoveJuice;
                _residue.Accumulate(retractedZone, kind, 0.2f, _equipment, _mask);
            }

            OnInsertionRetracted?.Invoke(retractedZone);
        }

        public float TriggerImpact(BodyZone zone, ToyItemData impactToy)
        {
            if (impactToy == null || impactToy.Category != ToyCategory.Impact)
            {
                return 0f;
            }

            float exposureMult = GetExposureMultiplier(_equipment.GetZoneExposure(zone));
            float stim = Mathf.Max(0f, impactToy.BaseStimulationRate) * exposureMult * GetZoneSensitivity(zone);
            float markIntensity = Mathf.Clamp01(impactToy.WhipMarkIntensity * exposureMult);

            OnImpactTriggered?.Invoke(zone, markIntensity);
            return stim;
        }

        public static BodyZone PointToZone(AttachmentPoint point)
        {
            switch (point)
            {
                case AttachmentPoint.BreastLeft: return BodyZone.ChestLeft;
                case AttachmentPoint.BreastRight: return BodyZone.ChestRight;
                default: return BodyZone.Crotch;
            }
        }

        public static float EvaluatePattern(VibePattern pattern, float time)
        {
            switch (pattern)
            {
                case VibePattern.Pulse:
                    return Mathf.Repeat(time * 2f, 1f) < 0.55f ? 1f : 0.15f;
                case VibePattern.Wave:
                    return 0.55f + 0.45f * Mathf.Sin(time * 4f);
                default:
                    return 1f;
            }
        }

        public static float GetExposureMultiplier(ExposureLevel exposure)
        {
            switch (exposure)
            {
                case ExposureLevel.Bare: return 1f;
                case ExposureLevel.ThinSheath: return 0.9f;
                case ExposureLevel.ZentaiCovered: return 0.8f;
                case ExposureLevel.LatexCovered: return 0.72f;
                default: return 1f;
            }
        }

        public static bool IsAirwayZone(BodyZone zone)
        {
            return zone == BodyZone.Face
                || zone == BodyZone.Mouth
                || zone == BodyZone.Neck
                || zone == BodyZone.Head
                || zone == BodyZone.Eyes;
        }

        public static string GetBlockedInsertionMessage(BodyZone zone)
        {
            if (zone == BodyZone.Crotch)
            {
                return "股間ジッパーを開くか、スーツを半脱ぎ／脱衣してください";
            }
            if (zone == BodyZone.Mouth)
            {
                return "口元を開くか、口枷・インナーを外してください";
            }
            return string.Empty;
        }

        private void WipeHoveredZoneResidue(BodyZone zone, float wipeAmount)
        {
            _residue.WipeZone(ResidueTarget.Body, zone, wipeAmount);

            if (IsAirwayZone(zone))
            {
                var hoodSlot = _equipment.GetSlot(EquipSlot.HoodMask);
                if (hoodSlot.IsEquipped && hoodSlot.Progress < 0.99f)
                {
                    string maskId = _mask.ActiveMask != null ? _mask.ActiveMask.ItemId : hoodSlot.Item.ItemId;
                    _residue.WipeZone(ResidueTarget.Mask, zone, wipeAmount, maskId);
                }
                return;
            }

            var suitSlot = _equipment.GetSlot(EquipSlot.BaseSuit);
            if (suitSlot.IsEquipped && suitSlot.Progress < 0.99f)
            {
                _residue.WipeZone(ResidueTarget.Suit, zone, wipeAmount, suitSlot.Item.ItemId);
            }
        }

        private void HandleCrotchAccessClosed()
        {
            if (ActiveInsertion.IsActive && ActiveInsertion.TargetZone == BodyZone.Crotch)
            {
                RetractInsertion();
            }
        }
    }
}
