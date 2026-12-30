using System;
using BDSMGame.Core.Physics;
using UnityEngine;

namespace BDSMGame.Core.Equipment
{
    public enum DonningViewMode
    {
        FrontZoom,
        SideProfile
    }

    public enum SoftDonningGesture
    {
        TopDownPull,
        RimRollOver
    }

    public enum DonningGrabPart
    {
        None,
        SoftMask,
        KigurumiFrontShell,
        KigurumiBackShell
    }

    public enum DonningStage
    {
        Inactive,
        IdleInTray,
        Carrying,
        InsertingInterior,
        WrappingOrClamping,
        Seated
    }

    public sealed class InteractiveMaskDonningController
    {
        private const float GrabRadius = 0.85f;
        private const float ReflexThreshold = 0.45f;
        private const float SoftCompleteThreshold = 0.92f;
        private const float ShellCompleteThreshold = 0.90f;

        private readonly EquipmentStateManager _equipment;
        private readonly MaskSystemController _maskSystem;
        private bool _nasalReflexFired;
        private bool _mouthReflexFired;

        public SoftMaskMeshSim SoftMaskSim { get; }
        public SoftMaskMeshSim BackShellSim { get; }
        public HangingAttachmentChainSim NasalChainSim { get; }
        public HangingAttachmentChainSim MouthChainSim { get; }

        public Vector2 HeadCenter => Vector2.zero;
        public Vector2 HeadRadii => new Vector2(0.58f, 0.72f);
        public Vector2 NostrilEntryPos => ViewMode == DonningViewMode.SideProfile ? new Vector2(0.52f, -0.02f) : new Vector2(0.0f, -0.02f);
        public Vector2 NostrilDeepPos => ViewMode == DonningViewMode.SideProfile ? new Vector2(0.16f, 0.08f) : new Vector2(0.0f, 0.10f);
        public Vector2 MouthEntryPos => ViewMode == DonningViewMode.SideProfile ? new Vector2(0.50f, -0.26f) : new Vector2(0.0f, -0.26f);
        public Vector2 MouthDeepPos => ViewMode == DonningViewMode.SideProfile ? new Vector2(0.08f, -0.24f) : new Vector2(0.0f, -0.24f);

        private Vector2 SoftTrayPos => ViewMode == DonningViewMode.SideProfile ? new Vector2(1.65f, 0.65f) : new Vector2(1.45f, 0.85f);
        private Vector2 BackTrayPos => ViewMode == DonningViewMode.SideProfile ? new Vector2(-1.65f, 0.15f) : new Vector2(-1.45f, 0.35f);

        public bool IsSessionOpen { get; private set; }
        public MaskItemData TargetMask { get; private set; }
        public bool IsHardClamshell => TargetMask != null && TargetMask.Category == MaskCategory.Kigurumi;
        public DonningViewMode ViewMode { get; set; } = DonningViewMode.SideProfile;
        public SoftDonningGesture SoftGesture { get; set; } = SoftDonningGesture.TopDownPull;
        public DonningStage Stage { get; private set; }
        public DonningGrabPart ActiveGrab { get; private set; }
        public Vector2 SoftOrFrontPos { get; private set; }
        public Vector2 BackShellPos { get; private set; }
        public float NasalInsertion01 { get; private set; }
        public float MouthInsertion01 { get; private set; }
        public float SoftWrapProgress01 { get; private set; }
        public float FrontShellFit01 { get; private set; }
        public float BackShellFit01 { get; private set; }
        public float ClamshellClampProgress01 => Mathf.Min(FrontShellFit01, BackShellFit01);
        public float RequiredMouthOpen01 { get; private set; }

        public event Action<MaskInteriorReflexType, float> OnManualInsertionReflex;
        public event Action OnDonningCompleted;
        public event Action OnClamshellSnapped;

        public InteractiveMaskDonningController(EquipmentStateManager equipment, MaskSystemController maskSystem)
        {
            _equipment = equipment ?? throw new ArgumentNullException(nameof(equipment));
            _maskSystem = maskSystem ?? throw new ArgumentNullException(nameof(maskSystem));

            SoftMaskSim = new SoftMaskMeshSim();
            BackShellSim = new SoftMaskMeshSim { IsRigid = true };
            NasalChainSim = new HangingAttachmentChainSim(HangingAttachmentKind.None);
            MouthChainSim = new HangingAttachmentChainSim(HangingAttachmentKind.None);
        }

        public void BeginSession(MaskItemData mask, DonningViewMode viewMode = DonningViewMode.SideProfile)
        {
            TargetMask = mask ?? throw new ArgumentNullException(nameof(mask));
            ViewMode = viewMode;

            SoftMaskSim.IsRigid = IsHardClamshell;
            BackShellSim.IsRigid = true;

            NasalChainSim.Configure(_maskSystem.NasalAttachment == MaskNasalAttachment.NasalBreathingTube
                ? HangingAttachmentKind.NasalTube
                : HangingAttachmentKind.None);

            HangingAttachmentKind mouthKind = _maskSystem.MouthInteriorAttachment switch
            {
                MaskMouthInteriorAttachment.BreathingMouthpiece => HangingAttachmentKind.Mouthpiece,
                MaskMouthInteriorAttachment.InnerDildo => HangingAttachmentKind.InnerDildo,
                _ => HangingAttachmentKind.None
            };
            MouthChainSim.Configure(mouthKind);

            if (_equipment.IsSlotEquipped(EquipSlot.HoodMask))
            {
                _maskSystem.UnequipMask(animate: false);
            }

            SoftOrFrontPos = SoftTrayPos;
            BackShellPos = BackTrayPos;
            SoftMaskSim.ResetAt(SoftOrFrontPos);
            BackShellSim.ResetAt(BackShellPos);

            Vector2 anchorBase = GetMaskInteriorBase();
            NasalChainSim.ResetAtAnchor(anchorBase + new Vector2(0f, -0.02f));
            MouthChainSim.ResetAtAnchor(anchorBase + new Vector2(0f, -0.22f));

            NasalInsertion01 = 0f;
            MouthInsertion01 = 0f;
            SoftWrapProgress01 = 0f;
            FrontShellFit01 = 0f;
            BackShellFit01 = 0f;
            RequiredMouthOpen01 = 0f;
            _nasalReflexFired = false;
            _mouthReflexFired = false;
            ActiveGrab = DonningGrabPart.None;
            Stage = DonningStage.IdleInTray;
            IsSessionOpen = true;
        }

        public void CloseSession()
        {
            IsSessionOpen = false;
            ActiveGrab = DonningGrabPart.None;
            Stage = DonningStage.Inactive;
        }

        public DonningGrabPart BeginPointerDrag(Vector2 stagePos)
        {
            if (!IsSessionOpen || Stage == DonningStage.Seated)
            {
                return DonningGrabPart.None;
            }

            float frontDist = Vector2.Distance(stagePos, SoftOrFrontPos);
            if (IsHardClamshell)
            {
                float backDist = Vector2.Distance(stagePos, BackShellPos);
                bool hitFront = frontDist <= GrabRadius;
                bool hitBack = backDist <= GrabRadius;
                ActiveGrab = (hitFront && hitBack)
                    ? (frontDist <= backDist ? DonningGrabPart.KigurumiFrontShell : DonningGrabPart.KigurumiBackShell)
                    : hitFront ? DonningGrabPart.KigurumiFrontShell
                    : hitBack ? DonningGrabPart.KigurumiBackShell
                    : DonningGrabPart.None;
            }
            else
            {
                ActiveGrab = frontDist <= GrabRadius ? DonningGrabPart.SoftMask : DonningGrabPart.None;
            }

            if (ActiveGrab != DonningGrabPart.None && Stage == DonningStage.IdleInTray)
            {
                Stage = DonningStage.Carrying;
            }

            return ActiveGrab;
        }

        public void UpdatePointerDrag(Vector2 stagePos, Vector2 stageDelta)
        {
            if (!IsSessionOpen || Stage == DonningStage.Seated || ActiveGrab == DonningGrabPart.None)
            {
                return;
            }

            Vector2 clampedPos = new Vector2(
                Mathf.Clamp(stagePos.x, -2.2f, 2.2f),
                Mathf.Clamp(stagePos.y, -1.5f, 1.8f));

            if (ActiveGrab == DonningGrabPart.SoftMask)
            {
                Vector2 prevPos = SoftOrFrontPos;
                SoftOrFrontPos = clampedPos;
                float effectiveDy = Mathf.Abs(stageDelta.y) > 1e-5f ? stageDelta.y : (clampedPos.y - prevPos.y);

                if (SoftGesture == SoftDonningGesture.TopDownPull)
                {
                    if (Mathf.Abs(prevPos.x) < 0.75f && Mathf.Abs(clampedPos.x) < 0.75f &&
                        effectiveDy < 0f && prevPos.y >= 0.20f && clampedPos.y <= 1.15f)
                    {
                        SoftWrapProgress01 = Mathf.Clamp01(SoftWrapProgress01 + (-effectiveDy) / 0.85f);
                    }
                }
                else if (Vector2.Distance(clampedPos, HeadCenter) < 0.90f && effectiveDy > 0f)
                {
                    SoftWrapProgress01 = Mathf.Clamp01(SoftWrapProgress01 + effectiveDy / 1.05f);
                }

                UpdateInteriorInsertions(clampedPos, SoftWrapProgress01);

                if (SoftWrapProgress01 >= SoftCompleteThreshold)
                {
                    SoftWrapProgress01 = 1f;
                    SoftOrFrontPos = HeadCenter;
                    CompleteDonning(firedClamshellSnap: false);
                    return;
                }
            }
            else if (ActiveGrab == DonningGrabPart.KigurumiFrontShell)
            {
                SoftOrFrontPos = clampedPos;
                FrontShellFit01 = ComputeShellFit(clampedPos, isFront: true);
                UpdateInteriorInsertions(clampedPos, FrontShellFit01);
            }
            else if (ActiveGrab == DonningGrabPart.KigurumiBackShell)
            {
                BackShellPos = clampedPos;
                BackShellFit01 = ComputeShellFit(clampedPos, isFront: false);
            }

            if (IsHardClamshell && FrontShellFit01 >= ShellCompleteThreshold && BackShellFit01 >= ShellCompleteThreshold)
            {
                FrontShellFit01 = 1f;
                BackShellFit01 = 1f;
                SoftOrFrontPos = HeadCenter;
                BackShellPos = HeadCenter;
                CompleteDonning(firedClamshellSnap: true);
                return;
            }

            if (SoftWrapProgress01 > 0.05f || FrontShellFit01 > 0.35f || BackShellFit01 > 0.35f)
            {
                Stage = DonningStage.WrappingOrClamping;
            }
            else if (NasalInsertion01 > 0.05f || MouthInsertion01 > 0.05f)
            {
                Stage = DonningStage.InsertingInterior;
            }
            else
            {
                Stage = DonningStage.Carrying;
            }
        }

        public void EndPointerDrag()
        {
            ActiveGrab = DonningGrabPart.None;
        }

        public void Step(float dt)
        {
            if (!IsSessionOpen || float.IsNaN(dt) || float.IsInfinity(dt) || dt <= 0f)
            {
                return;
            }

            bool isGrabbingTop = IsHardClamshell || SoftGesture == SoftDonningGesture.TopDownPull;
            bool rollFromBottom = !IsHardClamshell && SoftGesture == SoftDonningGesture.RimRollOver;
            float fit = IsHardClamshell ? FrontShellFit01 : SoftWrapProgress01;

            SoftMaskSim.Step(dt, SoftOrFrontPos, isGrabbingTop, fit, HeadCenter, HeadRadii, rollFromBottom);
            if (IsHardClamshell)
            {
                BackShellSim.Step(dt, BackShellPos, isGrabbingTop: true, BackShellFit01, HeadCenter, HeadRadii, rollFromBottom: false);
            }

            Vector2 anchorBase = GetMaskInteriorBase();
            Vector2 nasalAnchor = Vector2.Lerp(anchorBase + new Vector2(0f, -0.02f), NostrilEntryPos, NasalInsertion01 * 0.5f);
            Vector2 mouthAnchor = Vector2.Lerp(anchorBase + new Vector2(0f, -0.22f), MouthEntryPos, MouthInsertion01 * 0.5f);

            NasalChainSim.Step(dt, nasalAnchor, NasalInsertion01, NostrilEntryPos, NostrilDeepPos);
            MouthChainSim.Step(dt, mouthAnchor, MouthInsertion01, MouthEntryPos, MouthDeepPos);

            if (MouthChainSim.Kind == HangingAttachmentKind.None)
            {
                RequiredMouthOpen01 = 0f;
            }
            else
            {
                float approach = Mathf.Clamp01((1.35f - Vector2.Distance(SoftOrFrontPos, HeadCenter)) / 0.90f);
                RequiredMouthOpen01 = Mathf.Clamp01(Mathf.Max(MouthInsertion01, approach * 0.7f));
            }
        }

        private Vector2 GetMaskInteriorBase()
        {
            if (IsHardClamshell)
            {
                return Vector2.Lerp(SoftOrFrontPos, HeadCenter, FrontShellFit01);
            }

            int centerIdx = (SoftMaskSim.Rows / 2) * SoftMaskSim.Cols + (SoftMaskSim.Cols / 2);
            return SoftMaskSim.Positions[centerIdx];
        }

        private float ComputeShellFit(Vector2 pos, bool isFront)
        {
            Vector2 targetPoint;
            if (ViewMode == DonningViewMode.SideProfile)
            {
                float clampedX = isFront ? Mathf.Clamp(pos.x, 0f, 0.25f) : Mathf.Clamp(pos.x, -0.25f, 0f);
                targetPoint = new Vector2(clampedX, 0f);
            }
            else
            {
                targetPoint = HeadCenter;
            }

            return Mathf.Clamp01(1f - Vector2.Distance(pos, targetPoint) / 1.35f);
        }

        private void UpdateInteriorInsertions(Vector2 pos, float baseFit01)
        {
            float distToHead = Vector2.Distance(pos, HeadCenter);
            NasalInsertion01 = ComputeSingleInsertion(NasalChainSim.Kind != HangingAttachmentKind.None, pos, distToHead, NostrilEntryPos, baseFit01);
            MouthInsertion01 = ComputeSingleInsertion(MouthChainSim.Kind != HangingAttachmentKind.None, pos, distToHead, MouthEntryPos, baseFit01);

            if (NasalInsertion01 < 0.15f) _nasalReflexFired = false;
            if (MouthInsertion01 < 0.15f) _mouthReflexFired = false;

            FirePendingReflexes();
        }

        private static float ComputeSingleInsertion(bool active, Vector2 pos, float distToHead, Vector2 entryPos, float baseFit01)
        {
            if (!active)
            {
                return 0f;
            }

            if (distToHead >= 1.35f)
            {
                return baseFit01;
            }

            float headFactor = Mathf.Clamp01((1.35f - distToHead) / 1.05f);
            float entryFactor = Mathf.Clamp01(1f - Vector2.Distance(pos, entryPos) / 1.15f);
            return Mathf.Clamp01(Mathf.Max(baseFit01, headFactor * 0.55f + entryFactor * 0.45f));
        }

        private void FirePendingReflexes()
        {
            if (!_nasalReflexFired && NasalChainSim.Kind == HangingAttachmentKind.NasalTube && NasalInsertion01 >= ReflexThreshold)
            {
                _nasalReflexFired = true;
                OnManualInsertionReflex?.Invoke(MaskInteriorReflexType.NasalTubeInsertion, NasalInsertion01);
            }

            if (!_mouthReflexFired && MouthInsertion01 >= ReflexThreshold)
            {
                if (_maskSystem.MouthInteriorAttachment == MaskMouthInteriorAttachment.InnerDildo)
                {
                    _mouthReflexFired = true;
                    OnManualInsertionReflex?.Invoke(MaskInteriorReflexType.InnerDildoInsertion, MouthInsertion01);
                }
                else if (_maskSystem.MouthInteriorAttachment == MaskMouthInteriorAttachment.BreathingMouthpiece)
                {
                    _mouthReflexFired = true;
                    OnManualInsertionReflex?.Invoke(MaskInteriorReflexType.MouthpieceInsertion, MouthInsertion01);
                }
            }
        }

        private void CompleteDonning(bool firedClamshellSnap)
        {
            if (NasalChainSim.Kind != HangingAttachmentKind.None) NasalInsertion01 = 1f;
            if (MouthChainSim.Kind != HangingAttachmentKind.None) MouthInsertion01 = 1f;
            FirePendingReflexes();

            _maskSystem.EquipMask(TargetMask, animate: false);
            Stage = DonningStage.Seated;
            ActiveGrab = DonningGrabPart.None;

            if (firedClamshellSnap)
            {
                OnClamshellSnapped?.Invoke();
            }

            OnDonningCompleted?.Invoke();
        }
    }
}
