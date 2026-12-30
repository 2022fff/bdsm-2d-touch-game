using System;
using System.Collections.Generic;
using BDSMGame.Core.Equipment;
using BDSMGame.Core.Physiology;
using BDSMGame.Core.Toys;
using BDSMGame.Runtime.Audio;
using BDSMGame.Runtime.Character;
using BDSMGame.Runtime.Equipment;
using BDSMGame.Runtime.VFX;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace BDSMGame.Runtime.Toys
{
    public sealed class ToyToolController : MonoBehaviour
    {
        [SerializeField] private UnityEngine.Camera worldCamera;
        [SerializeField] private GarmentVisualController garmentVisuals;
        [SerializeField] private AdultVfxController vfxController;
        [SerializeField] private DynamicAudioController audioController;
        [SerializeField] private Transform insertionVisualTransform;
        [SerializeField] private SpriteMask insertionDepthMask;
        [SerializeField] private SpriteRenderer rotorVisualBreastL;
        [SerializeField] private SpriteRenderer rotorVisualBreastR;
        [SerializeField] private SpriteRenderer rotorVisualCrotch;
        [SerializeField] private float pinchStrength = 0.08f;
        [SerializeField] private float insertionDragScale = 0.35f;
        [SerializeField] private float insertionVisualTravel = 0.35f;

        private ToyInteractionEngine _engine;
        private BodyZoneHitbox _activePinchHitbox;
        private Vector2 _lastWorldPos;
        private bool _hasLastWorldPos;
        private float _pendingImpactStimulus;
        private Vector3 _insertionVisualRestLocalPos;
        private bool _hasInsertionRestPos;

        public event Action<string> OnBlockedActionToast;

        public ToyInteractionEngine Engine => _engine;
        public BodyZone? HoveredZone { get; private set; }
        public float CurrentStimulationRate { get; private set; }
        public float CurrentEyeAnticipationLevel { get; private set; }
        public float CurrentCursorSpeed { get; private set; }
        public Vector2 LastWorldCursorPosition => _lastWorldPos;
        public bool HasWorldCursorPosition => _hasLastWorldPos;
        public bool BreathCoverToggled { get; private set; }
        public bool ExternalTickDriven { get; set; }
        public bool IsTouchingGarmentWhileDragging { get; private set; }
        public BodyZone? ActivePinchZone => _activePinchHitbox != null ? (BodyZone?)_activePinchHitbox.Zone : null;
        public float BlindStartlePulse { get; private set; }
        public DirectDragKind ActiveDirectDrag { get; private set; }
        public DirectDragKind HoveredDirectDragKind { get; private set; }

        public void Initialize(
            ToyInteractionEngine engine,
            UnityEngine.Camera cameraOverride = null,
            GarmentVisualController garmentOverride = null,
            AdultVfxController vfxOverride = null,
            DynamicAudioController audioOverride = null)
        {
            if (_engine != null)
            {
                _engine.OnImpactTriggered -= HandleImpactTriggered;
                _engine.OnBlindStartle -= HandleBlindStartle;
            }

            _engine = engine;
            if (cameraOverride != null) worldCamera = cameraOverride;
            if (garmentOverride != null) garmentVisuals = garmentOverride;
            if (vfxOverride != null) vfxController = vfxOverride;
            if (audioOverride != null) audioController = audioOverride;

            if (_engine != null)
            {
                _engine.OnImpactTriggered += HandleImpactTriggered;
                _engine.OnBlindStartle += HandleBlindStartle;
            }

            if (insertionVisualTransform != null && !_hasInsertionRestPos)
            {
                _insertionVisualRestLocalPos = insertionVisualTransform.localPosition;
                _hasInsertionRestPos = true;
            }
        }

        public void BindRig(Transform poseRoot)
        {
            insertionVisualTransform = null;
            insertionDepthMask = null;
            rotorVisualBreastL = null;
            rotorVisualBreastR = null;
            rotorVisualCrotch = null;
            _hasInsertionRestPos = false;

            if (poseRoot == null)
            {
                return;
            }

            Transform[] all = poseRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                string n = all[i].name;
                if (n == "InsertionVisual")
                {
                    insertionVisualTransform = all[i];
                    _insertionVisualRestLocalPos = all[i].localPosition;
                    _hasInsertionRestPos = true;
                }
                else if (n == "InsertionDepthMask") insertionDepthMask = all[i].GetComponent<SpriteMask>();
                else if (n == "RotorVisual_BreastL") rotorVisualBreastL = all[i].GetComponent<SpriteRenderer>();
                else if (n == "RotorVisual_BreastR") rotorVisualBreastR = all[i].GetComponent<SpriteRenderer>();
                else if (n == "RotorVisual_Crotch") rotorVisualCrotch = all[i].GetComponent<SpriteRenderer>();
            }
        }

        public void SetBreathCoverToggle(bool enabled) => BreathCoverToggled = enabled;

        public void ToggleBreathCover() => BreathCoverToggled = !BreathCoverToggled;

        public float ConsumePendingImpactStimulus()
        {
            float value = _pendingImpactStimulus;
            _pendingImpactStimulus = 0f;
            return value;
        }

        private void OnDestroy()
        {
            if (_engine != null)
            {
                _engine.OnImpactTriggered -= HandleImpactTriggered;
                _engine.OnBlindStartle -= HandleBlindStartle;
            }
        }

        private void Update()
        {
            if (_engine == null || ExternalTickDriven)
            {
                return;
            }

            TickInput(Time.deltaTime, Time.time);
        }

        public DirectDragKind ProbeDirectDragTarget(Vector2 worldPos)
        {
            if (garmentVisuals == null || _engine == null)
            {
                return DirectDragKind.None;
            }

            if (garmentVisuals.IsPointNearExternalTube(worldPos, 0.28f))
            {
                return DirectDragKind.ExternalTube;
            }

            EquipmentStateManager equip = _engine.Equipment;
            if (equip == null)
            {
                return DirectDragKind.None;
            }

            if (equip.IsSlotEquipped(EquipSlot.HoodMask)
                && Vector2.Distance(worldPos, garmentVisuals.GetMaskRimHandleWorldPos()) <= 0.35f)
            {
                return DirectDragKind.MaskRim;
            }

            if (equip.IsSlotEquipped(EquipSlot.BaseSuit))
            {
                if (Vector2.Distance(worldPos, garmentVisuals.GetChestZipperHandleWorldPos()) <= 0.32f)
                {
                    return DirectDragKind.ChestZipper;
                }

                if (equip.ActiveCrotchStyle == CrotchStyle.Zipper
                    && Vector2.Distance(worldPos, garmentVisuals.GetCrotchZipperHandleWorldPos()) <= 0.32f)
                {
                    return DirectDragKind.CrotchZipper;
                }
            }

            return DirectDragKind.None;
        }

        public DirectDragKind TryBeginDirectDrag(Vector2 worldPos)
        {
            DirectDragKind kind = ProbeDirectDragTarget(worldPos);
            ActiveDirectDrag = kind;
            if (kind == DirectDragKind.ExternalTube)
            {
                _engine?.Mask?.SetDirectAirwayBlocked(true);
                garmentVisuals?.SetTubePinched(true);
            }
            return kind;
        }

        public void UpdateDirectDrag(Vector2 worldDelta)
        {
            if (_engine == null || ActiveDirectDrag == DirectDragKind.None)
            {
                return;
            }

            EquipmentStateManager equip = _engine.Equipment;
            switch (ActiveDirectDrag)
            {
                case DirectDragKind.MaskRim:
                    if (equip != null)
                    {
                        float current = equip.GetSlot(EquipSlot.HoodMask).Progress;
                        equip.SetDragProgress(EquipSlot.HoodMask, current + worldDelta.y * 0.65f);
                    }
                    break;
                case DirectDragKind.ChestZipper:
                    if (equip != null)
                    {
                        equip.SetChestZipper(equip.ChestZipperOpen - worldDelta.y * 0.85f, immediate: true);
                    }
                    break;
                case DirectDragKind.CrotchZipper:
                    if (equip != null)
                    {
                        equip.SetCrotchZipper(equip.CrotchZipperOpen - worldDelta.y * 0.85f, immediate: true);
                    }
                    break;
                case DirectDragKind.ExternalTube:
                    _engine.Mask?.SetDirectAirwayBlocked(true);
                    garmentVisuals?.SetTubePinched(true);
                    break;
            }
        }

        public void EndDirectDrag()
        {
            if (ActiveDirectDrag == DirectDragKind.ExternalTube)
            {
                _engine?.Mask?.SetDirectAirwayBlocked(false);
                garmentVisuals?.SetTubePinched(false);
            }
            ActiveDirectDrag = DirectDragKind.None;
        }

        public bool TryDirectInsertionClick(BodyZone zone)
        {
            if (_engine?.ActiveToy == null
                || _engine.ActiveToy.Category != ToyCategory.InsertionPiston
                || (zone != BodyZone.Crotch && zone != BodyZone.Mouth))
            {
                return false;
            }

            if (_engine.ActiveInsertion.IsActive && _engine.ActiveInsertion.TargetZone == zone)
            {
                return true;
            }

            if (_engine.TryStartInsertion(zone, _engine.ActiveToy))
            {
                return true;
            }

            string reason = ToyInteractionEngine.GetBlockedInsertionMessage(zone);
            if (!string.IsNullOrEmpty(reason))
            {
                OnBlockedActionToast?.Invoke(reason);
            }
            return false;
        }

        public void TickInput(float dt, float time)
        {
            if (_engine == null)
            {
                return;
            }

            UnityEngine.Camera cam = worldCamera != null ? worldCamera : UnityEngine.Camera.main;
            Mouse mouse = Mouse.current;
            bool pointerOverUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

            BodyZoneHitbox hoveredHitbox = null;
            Vector2 worldPos = _lastWorldPos;
            Vector2 worldDelta = Vector2.zero;
            Vector2 cursorVelocity = Vector2.zero;
            bool leftDown = false;
            bool leftPressed = false;
            bool hasLiveMouse = mouse != null && cam != null;

            if (hasLiveMouse)
            {
                Vector2 screenPos = mouse.position.ReadValue();
                Vector3 worldPos3 = cam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, -cam.transform.position.z));
                worldPos = new Vector2(worldPos3.x, worldPos3.y);

                if (_hasLastWorldPos && dt > 0.0001f)
                {
                    worldDelta = worldPos - _lastWorldPos;
                    cursorVelocity = worldDelta / dt;
                }
                _lastWorldPos = worldPos;
                _hasLastWorldPos = true;

                if (!pointerOverUi)
                {
                    leftDown = mouse.leftButton.isPressed;
                    leftPressed = mouse.leftButton.wasPressedThisFrame;

                    Collider2D[] hits = Physics2D.OverlapPointAll(worldPos);
                    hoveredHitbox = SelectHighestPriorityHitbox(hits);
                }
            }

            HoveredZone = hoveredHitbox != null ? (BodyZone?)hoveredHitbox.Zone : null;
            CurrentCursorSpeed = cursorVelocity.magnitude;
            IsTouchingGarmentWhileDragging = leftDown && HoveredZone.HasValue && _engine.IsZoneGarmentCovered(HoveredZone.Value);
            BlindStartlePulse = Mathf.Max(0f, BlindStartlePulse - (dt > 0f ? dt * 2.5f : 0f));

            ToyItemData activeToy = _engine.ActiveToy;
            bool isBareHand = activeToy != null && activeToy.Category == ToyCategory.BareHand;

            if (hasLiveMouse)
            {
                if (!pointerOverUi && isBareHand)
                {
                    HoveredDirectDragKind = ActiveDirectDrag != DirectDragKind.None
                        ? ActiveDirectDrag
                        : ProbeDirectDragTarget(worldPos);

                    if (leftPressed)
                    {
                        TryBeginDirectDrag(worldPos);
                    }
                    else if (leftDown && ActiveDirectDrag != DirectDragKind.None)
                    {
                        UpdateDirectDrag(worldDelta);
                    }
                    else if (!leftDown && ActiveDirectDrag != DirectDragKind.None)
                    {
                        EndDirectDrag();
                    }
                }
                else
                {
                    HoveredDirectDragKind = DirectDragKind.None;
                    if (ActiveDirectDrag != DirectDragKind.None)
                    {
                        EndDirectDrag();
                    }
                }
            }
            else if (!isBareHand && ActiveDirectDrag != DirectDragKind.None)
            {
                EndDirectDrag();
            }

            UpdatePinchWarp(dt, isBareHand && leftDown && ActiveDirectDrag == DirectDragKind.None, hoveredHitbox, worldDelta);

            bool isBreathCoverHold = activeToy != null
                && activeToy.Category == ToyCategory.BreathCover
                && leftDown
                && HoveredZone.HasValue
                && ToyInteractionEngine.IsAirwayZone(HoveredZone.Value);
            bool isHoldingBreathCover = BreathCoverToggled || isBreathCoverHold || ActiveDirectDrag == DirectDragKind.ExternalTube;

            bool isPresentingNearEyes = !pointerOverUi
                && HoveredZone.HasValue
                && (HoveredZone.Value == BodyZone.Eyes || HoveredZone.Value == BodyZone.Face)
                && activeToy != null
                && activeToy.Category != ToyCategory.BareHand;

            bool isManualInsertionDragActive = false;

            if (activeToy != null && !pointerOverUi)
            {
                if (activeToy.Category == ToyCategory.Impact && leftPressed && HoveredZone.HasValue)
                {
                    _pendingImpactStimulus += _engine.TriggerImpact(HoveredZone.Value, activeToy);
                }
                else if (activeToy.Category == ToyCategory.InsertionPiston)
                {
                    if (leftPressed && HoveredZone.HasValue
                        && (HoveredZone.Value == BodyZone.Crotch || HoveredZone.Value == BodyZone.Mouth))
                    {
                        TryDirectInsertionClick(HoveredZone.Value);
                    }

                    if (leftDown && _engine.ActiveInsertion.IsActive)
                    {
                        isManualInsertionDragActive = true;
                        if (Mathf.Abs(worldDelta.y) > 0.0001f)
                        {
                            float nextDepth = Mathf.Clamp01(_engine.ActiveInsertion.Depth01 + worldDelta.y * insertionDragScale);
                            _engine.UpdateInsertionStroke(nextDepth, _engine.ActiveInsertion.AutoPistonEnabled, _engine.ActiveInsertion.PistonSpeed);
                        }
                    }
                }
            }

            CurrentStimulationRate = _engine.ComputeFrameStimulation(
                dt,
                time,
                HoveredZone,
                cursorVelocity,
                leftDown && ActiveDirectDrag == DirectDragKind.None,
                isHoldingBreathCover,
                isPresentingNearEyes,
                out float eyeAnticipation,
                isManualInsertionDragActive);
            CurrentEyeAnticipationLevel = eyeAnticipation;

            UpdateUnderSuitBulge();
            UpdateInsertionVisual();
            UpdateRotorVisuals(time);
        }

        public static BodyZoneHitbox SelectHighestPriorityHitbox(IReadOnlyList<BodyZoneHitbox> candidates)
        {
            if (candidates == null || candidates.Count == 0)
            {
                return null;
            }

            BodyZoneHitbox best = null;
            int bestPriority = int.MinValue;

            for (int i = 0; i < candidates.Count; i++)
            {
                BodyZoneHitbox candidate = candidates[i];
                if (candidate == null)
                {
                    continue;
                }

                int priority = GetZonePriority(candidate.Zone);
                if (best == null || priority > bestPriority)
                {
                    best = candidate;
                    bestPriority = priority;
                }
            }

            return best;
        }

        private static BodyZoneHitbox SelectHighestPriorityHitbox(Collider2D[] colliders)
        {
            if (colliders == null || colliders.Length == 0)
            {
                return null;
            }

            BodyZoneHitbox best = null;
            int bestPriority = int.MinValue;

            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] == null)
                {
                    continue;
                }

                BodyZoneHitbox hitbox = colliders[i].GetComponent<BodyZoneHitbox>();
                if (hitbox == null)
                {
                    continue;
                }

                int priority = GetZonePriority(hitbox.Zone);
                if (best == null || priority > bestPriority)
                {
                    best = hitbox;
                    bestPriority = priority;
                }
            }

            return best;
        }

        private static int GetZonePriority(BodyZone zone)
        {
            switch (zone)
            {
                case BodyZone.Eyes: return 4;
                case BodyZone.Mouth: return 3;
                case BodyZone.Face: return 2;
                case BodyZone.ChestLeft:
                case BodyZone.ChestRight:
                case BodyZone.Crotch:
                case BodyZone.Neck:
                    return 1;
                default:
                    return 0;
            }
        }

        private void HandleImpactTriggered(BodyZone zone, float whipMarkIntensity)
        {
            if (ExternalTickDriven)
            {
                return;
            }

            if (vfxController != null)
            {
                vfxController.AddWhipMark(zone, whipMarkIntensity);
            }

            if (audioController != null)
            {
                audioController.PlayOneShotSfx("whip_hit", Mathf.Clamp01(0.55f + whipMarkIntensity * 0.45f));
            }
        }

        private void HandleBlindStartle(BodyZone zone)
        {
            BlindStartlePulse = 1f;
        }

        private void UpdatePinchWarp(float dt, bool pinching, BodyZoneHitbox hoveredHitbox, Vector2 worldDelta)
        {
            if (_activePinchHitbox != null && (!pinching || hoveredHitbox != _activePinchHitbox))
            {
                _activePinchHitbox.DecayPinch(dt);
                if (_activePinchHitbox.LocalPinchOffset.sqrMagnitude <= 0f)
                {
                    _activePinchHitbox = null;
                    vfxController?.SetPinchDeform(new Vector2(0.5f, 0.5f), Vector2.zero, null);
                }
                else
                {
                    vfxController?.SetPinchDeform(new Vector2(0.5f, 0.5f), _activePinchHitbox.LocalPinchOffset, _activePinchHitbox.Zone);
                }
            }

            if (pinching && hoveredHitbox != null)
            {
                _activePinchHitbox = hoveredHitbox;
                if (worldDelta.sqrMagnitude > 0f)
                {
                    hoveredHitbox.ApplyPinchDisplacement(worldDelta * pinchStrength);
                }
                vfxController?.SetPinchDeform(new Vector2(0.5f, 0.5f), hoveredHitbox.LocalPinchOffset, hoveredHitbox.Zone);
            }
        }

        private void UpdateUnderSuitBulge()
        {
            if (garmentVisuals == null)
            {
                return;
            }

            float bestIntensity = 0f;
            AttachmentPoint bestPoint = AttachmentPoint.Crotch;
            bool anyUnderSuit = false;

            for (int i = 0; i < 3; i++)
            {
                var point = (AttachmentPoint)i;
                var rotor = _engine.GetAttachedRotor(point);
                if (rotor != null && rotor.IsUnderSuit)
                {
                    anyUnderSuit = true;
                    if (rotor.Intensity >= bestIntensity)
                    {
                        bestIntensity = rotor.Intensity;
                        bestPoint = point;
                    }
                }
            }

            garmentVisuals.SetUnderSuitBulge(GetAttachmentBulgeUv(bestPoint), anyUnderSuit ? bestIntensity : 0f);
        }

        private void UpdateInsertionVisual()
        {
            bool active = _engine.ActiveInsertion.IsActive;
            if (insertionDepthMask != null)
            {
                insertionDepthMask.enabled = active;
            }

            if (insertionVisualTransform != null)
            {
                insertionVisualTransform.gameObject.SetActive(active);
                if (active)
                {
                    if (!_hasInsertionRestPos)
                    {
                        _insertionVisualRestLocalPos = insertionVisualTransform.localPosition;
                        _hasInsertionRestPos = true;
                    }

                    insertionVisualTransform.localPosition = _insertionVisualRestLocalPos
                        + new Vector3(0f, _engine.ActiveInsertion.Depth01 * insertionVisualTravel, 0f);
                }
            }
        }

        private void UpdateRotorVisuals(float time)
        {
            UpdateSingleRotorVisual(rotorVisualBreastL, AttachmentPoint.BreastLeft, time);
            UpdateSingleRotorVisual(rotorVisualBreastR, AttachmentPoint.BreastRight, time);
            UpdateSingleRotorVisual(rotorVisualCrotch, AttachmentPoint.Crotch, time);
        }

        private void UpdateSingleRotorVisual(SpriteRenderer visual, AttachmentPoint point, float time)
        {
            if (visual == null)
            {
                return;
            }

            AttachedRotorState rotor = _engine.GetAttachedRotor(point);
            bool active = rotor != null;
            visual.enabled = active;
            if (active)
            {
                float pulse = 1f + 0.08f * rotor.Intensity * Mathf.Sin(time * 45f);
                visual.transform.localScale = new Vector3(pulse, pulse, 1f);
            }
        }

        private static Vector2 GetAttachmentBulgeUv(AttachmentPoint point)
        {
            switch (point)
            {
                case AttachmentPoint.BreastLeft: return new Vector2(0.42f, 0.66f);
                case AttachmentPoint.BreastRight: return new Vector2(0.58f, 0.66f);
                default: return new Vector2(0.50f, 0.28f);
            }
        }
    }
}
