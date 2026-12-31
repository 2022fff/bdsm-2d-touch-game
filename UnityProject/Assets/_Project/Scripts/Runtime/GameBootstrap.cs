using System.Collections.Generic;
using BDSMGame.Core.Animation;
using BDSMGame.Core.Audio;
using BDSMGame.Core.Equipment;
using BDSMGame.Core.Physiology;
using BDSMGame.Core.Poses;
using BDSMGame.Core.Residue;
using BDSMGame.Core.Toys;
using BDSMGame.Runtime.Audio;
using BDSMGame.Runtime.Camera;
using BDSMGame.Runtime.Character;
using BDSMGame.Runtime.Equipment;
using BDSMGame.Runtime.Toys;
using BDSMGame.Runtime.UI;
using BDSMGame.Runtime.VFX;
using UnityEngine;

namespace BDSMGame.Runtime
{
    public sealed class GameBootstrap : MonoBehaviour
    {
        [Header("Scene Adapters")]
        [SerializeField] private CameraRigController cameraRig;
        [SerializeField] private BodyBoneDriver bodyBoneDriver;
        [SerializeField] private FacialRigController facialRigController;
        [SerializeField] private GarmentVisualController garmentVisuals;
        [SerializeField] private AdultVfxController vfxController;
        [SerializeField] private DynamicAudioController audioController;
        [SerializeField] private ToyToolController toyToolController;
        [SerializeField] private GameHudController hudController;

        [Header("Active Pose")]
        [SerializeField] private PoseProfileData activePoseProfile;
        [SerializeField] private GameObject activePoseRoot;

        private readonly List<ScriptableObject> _ownedAssets = new List<ScriptableObject>();
        private bool _initialized;
        private bool _pendingRevive;
        private float _gagPulse;
        private float _insertionReflexPulse;
        private float _afterglowTwitch;
        private float _blindStartleTwitch;
        private float _stimMoanTimer;
        private float _idleMoanTimer;
        private float _lastChestZipper;
        private float _lastCrotchZipper;
        private float _lastAirValve;
        private float _zipperSfxCooldown;
        private float _valveSfxCooldown;
        private float _chainCreakTimer;

        public PhysiologyConfig PhysiologyConfig { get; private set; }
        public PhysiologySimulation Physiology { get; private set; }
        public EquipmentStateManager Equipment { get; private set; }
        public MaskSystemController MaskSystem { get; private set; }
        public InteractiveMaskDonningController MaskDonning { get; private set; }
        public ResidueManager Residue { get; private set; }
        public ToyInteractionEngine Toys { get; private set; }
        public ProceduralMotionSolver MotionSolver { get; private set; }
        public FacialRigSolver FacialSolver { get; private set; }
        public AudioRoutingLogic AudioRouting { get; private set; }

        public MaskItemData[] MaskCatalog { get; private set; }
        public OutfitItemData[] OutfitCatalog { get; private set; }
        public ToyItemData[] ToyCatalog { get; private set; }

        public CameraRigController CameraRig => cameraRig;
        public BodyBoneDriver BoneDriver => bodyBoneDriver;
        public FacialRigController FacialRig => facialRigController;
        public GarmentVisualController GarmentVisuals => garmentVisuals;
        public AdultVfxController Vfx => vfxController;
        public DynamicAudioController Audio => audioController;
        public ToyToolController ToyTool => toyToolController;
        public GameHudController Hud => hudController;
        public PoseProfileData ActivePoseProfile => activePoseProfile;
        public GameObject ActivePoseRoot => activePoseRoot;

        public bool EdgeLockEnabled { get; set; }
        public bool BeggingSubtitlesEnabled { get; set; } = true;
        public FacialManualOverride FacialManualOverride { get; set; } = FacialManualOverride.Default;
        public ProceduralMotionOutput LastMotionOutput { get; private set; }
        public FacialRigOutput LastFacialOutput { get; private set; }
        public PhysiologySnapshot LastSnapshot => Physiology != null ? Physiology.Current : default;

        public void ConfigureSceneReferences(
            CameraRigController cameraRigRef,
            BodyBoneDriver boneDriverRef,
            GarmentVisualController garmentRef,
            AdultVfxController vfxRef,
            DynamicAudioController audioRef,
            ToyToolController toyToolRef,
            GameHudController hudRef,
            PoseProfileData poseProfileRef,
            GameObject poseRootRef,
            FacialRigController facialRigRef = null)
        {
            cameraRig = cameraRigRef;
            bodyBoneDriver = boneDriverRef;
            facialRigController = facialRigRef;
            garmentVisuals = garmentRef;
            vfxController = vfxRef;
            audioController = audioRef;
            toyToolController = toyToolRef;
            hudController = hudRef;
            activePoseProfile = poseProfileRef;
            activePoseRoot = poseRootRef;
        }

        public void RequestRevive() => _pendingRevive = true;

        private void Awake()
        {
            InitializeIfNeeded();
        }

        private void Update()
        {
            bool revive = _pendingRevive;
            _pendingRevive = false;
            StepFrame(Time.deltaTime, Time.time, EdgeLockEnabled, revive);
        }

        private void OnDestroy()
        {
            UnsubscribeCoreEvents();
            if (toyToolController != null)
            {
                toyToolController.OnBlockedActionToast -= HandleBlockedActionToast;
            }
            for (int i = 0; i < _ownedAssets.Count; i++)
            {
                if (_ownedAssets[i] == null)
                {
                    continue;
                }

                if (Application.isPlaying)
                {
                    Destroy(_ownedAssets[i]);
                }
                else
                {
                    DestroyImmediate(_ownedAssets[i]);
                }
            }
            _ownedAssets.Clear();
        }

        public void InitializeIfNeeded()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;

            PhysiologyConfig = PhysiologyConfig.CreateDefault();
            _ownedAssets.Add(PhysiologyConfig);

            Physiology = new PhysiologySimulation(PhysiologyConfig);
            Equipment = new EquipmentStateManager();
            MaskSystem = new MaskSystemController(Equipment);
            MaskDonning = new InteractiveMaskDonningController(Equipment, MaskSystem);
            Residue = new ResidueManager();
            Toys = new ToyInteractionEngine(Equipment, MaskSystem, Residue);
            MotionSolver = new ProceduralMotionSolver();
            FacialSolver = new FacialRigSolver();
            AudioRouting = new AudioRoutingLogic();

            MaskCatalog = MaskCatalogFactory.CreateDefaultCatalog();
            OutfitCatalog = CreateDefaultOutfitCatalog();
            ToyCatalog = ToyItemData.CreateDefaultCatalog();
            TrackCatalog(MaskCatalog);
            TrackCatalog(OutfitCatalog);
            TrackCatalog(ToyCatalog);

            if (ToyCatalog.Length > 0)
            {
                Toys.SelectActiveToy(ToyCatalog[0]);
            }

            AutoDiscoverAdapters();
            SubscribeCoreEvents();
            _lastChestZipper = Equipment.ChestZipperOpen;
            _lastCrotchZipper = Equipment.CrotchZipperOpen;
            _lastAirValve = MaskSystem.AirValveOpen;

            if (toyToolController != null)
            {
                toyToolController.ExternalTickDriven = true;
                toyToolController.Initialize(
                    Toys,
                    cameraRig != null ? cameraRig.GetComponent<UnityEngine.Camera>() : null,
                    garmentVisuals,
                    vfxController,
                    audioController);
                toyToolController.OnBlockedActionToast -= HandleBlockedActionToast;
                toyToolController.OnBlockedActionToast += HandleBlockedActionToast;
            }

            if (activePoseProfile != null || activePoseRoot != null)
            {
                RebindPoseRig(activePoseProfile, activePoseRoot);
            }

            hudController?.Bind(this);
        }

        public void RebindPoseRig(PoseProfileData profile, GameObject poseRoot)
        {
            if (profile != null)
            {
                activePoseProfile = profile;
            }

            if (poseRoot != null)
            {
                activePoseRoot = poseRoot;
            }

            if (cameraRig != null && activePoseProfile != null)
            {
                cameraRig.SetProfile(activePoseProfile, snapToFull: true);
            }

            if (activePoseRoot != null)
            {
                BodyBoneDriver foundDriver = activePoseRoot.GetComponentInChildren<BodyBoneDriver>(true);
                if (foundDriver != null)
                {
                    bodyBoneDriver = foundDriver;
                }

                bodyBoneDriver?.CaptureBindPose();
                facialRigController?.BindRig(activePoseRoot);
                garmentVisuals?.BindRig(activePoseRoot.transform);
                vfxController?.BindRig(activePoseRoot.transform);
                toyToolController?.BindRig(activePoseRoot.transform);
            }

            if (toyToolController != null && Toys != null)
            {
                toyToolController.ExternalTickDriven = true;
                toyToolController.Initialize(
                    Toys,
                    cameraRig != null ? cameraRig.GetComponent<UnityEngine.Camera>() : null,
                    garmentVisuals,
                    vfxController,
                    audioController);
            }
        }

        public PhysiologySnapshot StepFrame(float dt, float time, bool edgeLockEnabled, bool reviveRequested)
        {
            InitializeIfNeeded();
            EdgeLockEnabled = edgeLockEnabled;

            float safeDt = dt > 0f ? dt : 0f;
            Equipment.TickTweens(safeDt);
            if (MaskDonning != null && MaskDonning.IsSessionOpen)
            {
                MaskDonning.Step(safeDt);
            }

            float rawStim;
            float eyeAnticipation;
            float cursorSpeed;
            if (toyToolController != null)
            {
                toyToolController.TickInput(safeDt, time);
                rawStim = toyToolController.CurrentStimulationRate;
                eyeAnticipation = toyToolController.CurrentEyeAnticipationLevel;
                cursorSpeed = toyToolController.CurrentCursorSpeed;
                toyToolController.ConsumePendingImpactStimulus();
            }
            else
            {
                rawStim = Toys.ComputeFrameStimulation(
                    safeDt, time, null, Vector2.zero, false, false, false, out eyeAnticipation);
                cursorSpeed = 0f;
            }

            var physInput = new PhysiologyInput
            {
                RawStimulation = rawStim,
                VoluntaryExertion = 0f,
                AirflowCapacity = MaskSystem.ComputeAirflowCapacity(),
                SensitivityMultiplier = Equipment.ComputeEquipmentSensitivityMultiplier(),
                EdgeLockEnabled = edgeLockEnabled,
                HasMaskInteriorTrigger = MaskSystem.HasAutonomousGagTrigger(),
                ReviveRequested = reviveRequested
            };

            PhysiologySnapshot snap = Physiology.Tick(safeDt, physInput);
            AccumulatePassiveResidue(safeDt, in snap);

            float pulseDecay = safeDt * 2.5f;
            _gagPulse = Mathf.Max(0f, _gagPulse - pulseDecay);
            _insertionReflexPulse = Mathf.Max(0f, _insertionReflexPulse - pulseDecay);
            _afterglowTwitch = Mathf.Max(0f, _afterglowTwitch - pulseDecay);
            _blindStartleTwitch = Mathf.Max(0f, _blindStartleTwitch - pulseDecay);
            if (snap.ArousalState == ArousalState.Afterglow && rawStim > 0f)
            {
                _afterglowTwitch = 1f;
            }

            bool armsRestrained = (activePoseProfile != null && activePoseProfile.ArmsRestrainedByPose)
                || Equipment.HasArmRestraintGear();
            float maxRotor = Toys.GetMaxRotorIntensity(out bool anyRotorUnderSuit);

            var motionInput = new ProceduralMotionInput
            {
                Physiology = snap,
                ArmsRestrained = armsRestrained,
                WearingMask = Equipment.IsSlotEquipped(EquipSlot.HoodMask),
                MaskLocked = MaskSystem.MaskLockEnabled,
                EyeAnticipationLevel = eyeAnticipation,
                ActiveRotorIntensity = maxRotor,
                InsertionReflexPulse = _insertionReflexPulse,
                GagPulse = _gagPulse,
                AfterglowTouchTwitch = Mathf.Max(_afterglowTwitch, _blindStartleTwitch)
            };

            ProceduralMotionOutput motion = MotionSolver.Evaluate(time, motionInput);
            LastMotionOutput = motion;
            bodyBoneDriver?.Apply(motion, armsRestrained);
            garmentVisuals?.SetMaskEdgeStretch(motion.MaskEdgeStretchAmount);

            Vector2 gazeTarget = Vector2.zero;
            if (toyToolController != null && toyToolController.HasWorldCursorPosition && bodyBoneDriver != null && bodyBoneDriver.HeadBone != null)
            {
                Vector3 headPos = bodyBoneDriver.HeadBone.position;
                Vector2 delta = toyToolController.LastWorldCursorPosition - new Vector2(headPos.x, headPos.y);
                gazeTarget = new Vector2(Mathf.Clamp(delta.x / 2.0f, -1f, 1f), Mathf.Clamp(delta.y / 2.0f, -1f, 1f));
            }

            bool wearingMask = Equipment.IsSlotEquipped(EquipSlot.HoodMask);
            bool oralInsertionActive = Toys.ActiveInsertion.IsActive && Toys.ActiveInsertion.TargetZone == BodyZone.Mouth;
            var facialInput = new FacialRigInput
            {
                Physiology = snap,
                VisionState = MaskSystem.ComputeVisionState(),
                MouthInterior = wearingMask ? MaskSystem.MouthInteriorAttachment : MaskMouthInteriorAttachment.None,
                OralInsertionActive = oralInsertionActive,
                OralInsertionDepth01 = oralInsertionActive ? Toys.ActiveInsertion.Depth01 : 0f,
                MouthExternalGagActive = Equipment.IsSlotEquipped(EquipSlot.MouthExternal),
                WearingMask = wearingMask,
                EyeAnticipationLevel = eyeAnticipation,
                NormalizedGazeTarget = gazeTarget,
                GagPulse = _gagPulse,
                InsertionReflexPulse = _insertionReflexPulse,
                DonningMouthOpenHint = MaskDonning != null && MaskDonning.IsSessionOpen ? MaskDonning.RequiredMouthOpen01 : 0f,
                ManualOverride = FacialManualOverride
            };
            FacialRigOutput facial = FacialSolver.Evaluate(time, facialInput);
            LastFacialOutput = facial;
            facialRigController?.Apply(facial);
            vfxController?.SetFaceTone(facial.FaceFlush, facial.FacePallor, facial.LipCyanosis);

            garmentVisuals?.ApplyVisuals(safeDt, Equipment, MaskSystem, Residue);
            vfxController?.TickVfx(safeDt, snap, Equipment, MaskSystem, Residue);

            float handheldHum = rawStim > 0f && Toys.ActiveToy != null && Toys.ActiveToy.Category == ToyCategory.HandheldVibe
                ? Toys.HandheldIntensity
                : 0f;
            bool isRubbingGarment = toyToolController != null && toyToolController.IsTouchingGarmentWhileDragging;
            audioController?.TickAudio(snap, MaskSystem, Equipment, cursorSpeed, Mathf.Max(maxRotor, handheldHum), anyRotorUnderSuit, isRubbingGarment);
            TickLiveAudioTriggers(safeDt, in snap, rawStim, armsRestrained, motion.RestraintChainTension);
            hudController?.TickHud(safeDt, snap);
            hudController?.DonningWindow?.TickWindow();

            return snap;
        }

        private void TickLiveAudioTriggers(
            float dt,
            in PhysiologySnapshot snap,
            float rawStim,
            bool armsRestrained,
            float chainTension)
        {
            if (dt <= 0f)
            {
                return;
            }

            bool conscious = snap.ConsciousnessState != ConsciousnessState.Unconscious;
            if (conscious && rawStim > 2f)
            {
                float stimCadence = Mathf.Lerp(3.5f, 2.0f, Mathf.Clamp01(snap.Arousal / 100f));
                _stimMoanTimer += dt;
                if (_stimMoanTimer >= stimCadence)
                {
                    _stimMoanTimer = 0f;
                    audioController?.SyncRouting(snap, MaskSystem, Equipment);
                    audioController?.PlayVoiceEvent(VoiceEventKind.StimulatedMoan, false);
                }
                _idleMoanTimer = 0f;
            }
            else if (conscious && snap.Arousal >= 25f && rawStim <= 2f)
            {
                float idleCadence = Mathf.Lerp(8.0f, 5.0f, Mathf.Clamp01((snap.Arousal - 25f) / 75f));
                _idleMoanTimer += dt;
                if (_idleMoanTimer >= idleCadence)
                {
                    _idleMoanTimer = 0f;
                    audioController?.SyncRouting(snap, MaskSystem, Equipment);
                    audioController?.PlayVoiceEvent(VoiceEventKind.IdleMoan, false);
                }
                _stimMoanTimer = 0f;
            }
            else
            {
                _stimMoanTimer = 0f;
                _idleMoanTimer = 0f;
            }

            _zipperSfxCooldown = Mathf.Max(0f, _zipperSfxCooldown - dt);
            if (Mathf.Abs(Equipment.ChestZipperOpen - _lastChestZipper) > 0.05f
                || Mathf.Abs(Equipment.CrotchZipperOpen - _lastCrotchZipper) > 0.05f)
            {
                _lastChestZipper = Equipment.ChestZipperOpen;
                _lastCrotchZipper = Equipment.CrotchZipperOpen;
                if (_zipperSfxCooldown <= 0f)
                {
                    audioController?.PlayOneShotSfx("zipper");
                    _zipperSfxCooldown = 0.35f;
                }
            }

            _valveSfxCooldown = Mathf.Max(0f, _valveSfxCooldown - dt);
            if (Mathf.Abs(MaskSystem.AirValveOpen - _lastAirValve) > 0.05f)
            {
                _lastAirValve = MaskSystem.AirValveOpen;
                if (_valveSfxCooldown <= 0f)
                {
                    audioController?.PlayOneShotSfx("valve");
                    _valveSfxCooldown = 0.35f;
                }
            }

            if (armsRestrained && snap.ConsciousnessState == ConsciousnessState.Struggling && chainTension > 0.45f)
            {
                _chainCreakTimer -= dt;
                if (_chainCreakTimer <= 0f)
                {
                    audioController?.PlayOneShotSfx("chain_creak", Mathf.Clamp01(0.45f + chainTension * 0.45f));
                    _chainCreakTimer = 1.6f;
                }
            }
            else
            {
                _chainCreakTimer = 0f;
            }
        }

        public OutfitItemData GetDefaultOutfit(EquipSlot slot)
        {
            if (OutfitCatalog == null)
            {
                return null;
            }

            for (int i = 0; i < OutfitCatalog.Length; i++)
            {
                if (OutfitCatalog[i] != null && OutfitCatalog[i].Slot == slot)
                {
                    return OutfitCatalog[i];
                }
            }
            return null;
        }

        public ToyItemData GetDefaultToy(ToyCategory category)
        {
            if (ToyCatalog == null)
            {
                return null;
            }

            for (int i = 0; i < ToyCatalog.Length; i++)
            {
                if (ToyCatalog[i] != null && ToyCatalog[i].Category == category)
                {
                    return ToyCatalog[i];
                }
            }
            return null;
        }

        public static string GetBeggingSubtitle(MouthVoiceBankType bank)
        {
            switch (bank)
            {
                case MouthVoiceBankType.Gagged: return "んっ…！んんーっ…！（イかせて…！）";
                case MouthVoiceBankType.OralFilled: return "んぐっ…んぅっ…！（もう限界…！）";
                default: return "お願い…イかせて…";
            }
        }

        private void AccumulatePassiveResidue(float dt, in PhysiologySnapshot snap)
        {
            if (dt <= 0f)
            {
                return;
            }

            bool airtightSuit = Equipment.IsSlotEquipped(EquipSlot.BaseSuit)
                && (Equipment.ActiveSuitMaterial == SuitMaterialType.Latex || Equipment.ActiveSuitMaterial == SuitMaterialType.PvcEnamel);

            if (snap.Arousal > 35f || snap.Asphyxiation > 25f || airtightSuit)
            {
                float sweatRate = 0.008f + 0.02f * (snap.Arousal / 100f) + 0.025f * (snap.Asphyxiation / 100f);
                Residue.Accumulate(BodyZone.Torso, ResidueKind.Sweat, sweatRate * dt, Equipment, MaskSystem);
                if (Equipment.IsSlotEquipped(EquipSlot.HoodMask))
                {
                    Residue.Accumulate(BodyZone.Face, ResidueKind.Sweat, sweatRate * dt, Equipment, MaskSystem);
                }
            }

            if (snap.Arousal > 55f)
            {
                float juiceRate = 0.015f * Mathf.Clamp01((snap.Arousal - 55f) / 45f);
                Residue.Accumulate(BodyZone.Crotch, ResidueKind.LoveJuice, juiceRate * dt, Equipment, MaskSystem);
            }
        }

        private void SubscribeCoreEvents()
        {
            Physiology.OnBeggingPulse += HandleBeggingPulse;
            Physiology.OnGagReflex += HandleGagReflex;
            Physiology.OnClimaxStarted += HandleClimaxStarted;
            Physiology.OnRecoveredConsciousness += HandleRecoveredConsciousness;
            MaskSystem.OnInsertionReflex += HandleInsertionReflex;
            MaskSystem.OnMucusStrandSnapped += HandleMucusStrandSnapped;
            MaskDonning.OnManualInsertionReflex += HandleInsertionReflex;
            MaskDonning.OnClamshellSnapped += HandleClamshellSnapped;
            MaskDonning.OnDonningCompleted += HandleDonningCompleted;
            Toys.OnImpactTriggered += HandleImpactTriggered;
            Toys.OnInsertionRetracted += HandleInsertionRetracted;
            Toys.OnBlindStartle += HandleBlindStartle;
        }

        private void UnsubscribeCoreEvents()
        {
            if (Physiology != null)
            {
                Physiology.OnBeggingPulse -= HandleBeggingPulse;
                Physiology.OnGagReflex -= HandleGagReflex;
                Physiology.OnClimaxStarted -= HandleClimaxStarted;
                Physiology.OnRecoveredConsciousness -= HandleRecoveredConsciousness;
            }

            if (MaskSystem != null)
            {
                MaskSystem.OnInsertionReflex -= HandleInsertionReflex;
                MaskSystem.OnMucusStrandSnapped -= HandleMucusStrandSnapped;
            }

            if (MaskDonning != null)
            {
                MaskDonning.OnManualInsertionReflex -= HandleInsertionReflex;
                MaskDonning.OnClamshellSnapped -= HandleClamshellSnapped;
                MaskDonning.OnDonningCompleted -= HandleDonningCompleted;
            }

            if (Toys != null)
            {
                Toys.OnImpactTriggered -= HandleImpactTriggered;
                Toys.OnInsertionRetracted -= HandleInsertionRetracted;
                Toys.OnBlindStartle -= HandleBlindStartle;
            }
        }

        private void HandleBeggingPulse(float intensity01)
        {
            bool unconscious = Physiology.Current.ConsciousnessState == ConsciousnessState.Unconscious;
            audioController?.SyncRouting(Physiology.Current, MaskSystem, Equipment);
            audioController?.PlayVoiceEvent(VoiceEventKind.Begging, unconscious);
            if (BeggingSubtitlesEnabled && !unconscious)
            {
                hudController?.ShowBeggingSubtitle(GetBeggingSubtitle(MaskSystem.ComputeMouthVoiceBank()));
            }
        }

        private void HandleGagReflex(float intensity01)
        {
            float clamped = Mathf.Clamp01(intensity01);
            _gagPulse = Mathf.Max(_gagPulse, clamped);
            Residue.Accumulate(BodyZone.Mouth, ResidueKind.Mucus, 0.12f * Mathf.Max(0.3f, clamped), Equipment, MaskSystem);
            audioController?.SyncRouting(Physiology.Current, MaskSystem, Equipment);
            audioController?.PlayVoiceEvent(VoiceEventKind.AutonomousGag, Physiology.Current.ConsciousnessState == ConsciousnessState.Unconscious);
        }

        private void HandleClimaxStarted(float climaxIntensity)
        {
            Residue.Accumulate(BodyZone.Crotch, ResidueKind.LoveJuice, 0.35f, Equipment, MaskSystem);
            Residue.Accumulate(BodyZone.Torso, ResidueKind.Sweat, 0.25f, Equipment, MaskSystem);
            audioController?.SyncRouting(Physiology.Current, MaskSystem, Equipment);
            audioController?.PlayVoiceEvent(VoiceEventKind.Climax, Physiology.Current.ConsciousnessState == ConsciousnessState.Unconscious);
        }

        private void HandleRecoveredConsciousness()
        {
            audioController?.SyncRouting(Physiology.Current, MaskSystem, Equipment);
            audioController?.PlayVoiceEvent(VoiceEventKind.RecoveryGasp, false);
        }

        private void HandleInsertionReflex(MaskInteriorReflexType reflexType, float progress)
        {
            _insertionReflexPulse = 1f;
            Residue.Accumulate(BodyZone.Mouth, ResidueKind.Mucus, 0.15f, Equipment, MaskSystem);
            audioController?.SyncRouting(Physiology.Current, MaskSystem, Equipment);
            audioController?.PlayVoiceEvent(VoiceEventKind.InsertionGag, Physiology.Current.ConsciousnessState == ConsciousnessState.Unconscious);
        }

        private void HandleClamshellSnapped()
        {
            audioController?.PlayOneShotSfx("valve");
            audioController?.PlayOneShotSfx("zipper", 0.7f);
        }

        private void HandleDonningCompleted()
        {
            hudController?.ShowToast("マスクを装着しました");
        }

        private void HandleMucusStrandSnapped()
        {
            Residue.DepositMaskDetachMucus(MaskSystem, 0.35f);
            audioController?.PlayOneShotSfx("wet_pull");
        }

        private void HandleImpactTriggered(BodyZone zone, float whipMarkIntensity)
        {
            float baseRate = Toys.ActiveToy != null && Toys.ActiveToy.Category == ToyCategory.Impact
                ? Toys.ActiveToy.BaseStimulationRate
                : 16f;
            float exposureMult = ToyInteractionEngine.GetExposureMultiplier(Equipment.GetZoneExposure(zone));
            float zoneSens = ToyInteractionEngine.GetZoneSensitivity(zone);
            Physiology.ApplyInstantStimulus(baseRate * exposureMult * zoneSens, 10f * exposureMult);
            vfxController?.AddWhipMark(zone, whipMarkIntensity);
            audioController?.PlayOneShotSfx("whip_hit", Mathf.Clamp01(0.55f + whipMarkIntensity * 0.45f));
            audioController?.SyncRouting(Physiology.Current, MaskSystem, Equipment);
            audioController?.PlayVoiceEvent(VoiceEventKind.ScreamImpact, Physiology.Current.ConsciousnessState == ConsciousnessState.Unconscious);
        }

        private void HandleInsertionRetracted(BodyZone zone)
        {
            audioController?.PlayOneShotSfx("wet_pull");
        }

        private void HandleBlindStartle(BodyZone zone)
        {
            if (Physiology.Current.ConsciousnessState == ConsciousnessState.Unconscious)
            {
                return;
            }

            _blindStartleTwitch = 1f;
            Physiology.ApplyInstantStimulus(2f * ToyInteractionEngine.GetZoneSensitivity(zone), 14f);
            audioController?.SyncRouting(Physiology.Current, MaskSystem, Equipment);
            audioController?.PlayVoiceEvent(VoiceEventKind.StimulatedMoan, false);
        }

        private void HandleBlockedActionToast(string message)
        {
            hudController?.ShowToast(message);
        }

        private void AutoDiscoverAdapters()
        {
            cameraRig = cameraRig ?? FindInScene<CameraRigController>();
            facialRigController = facialRigController ?? GetComponentInChildren<FacialRigController>(true) ?? FindInScene<FacialRigController>();
            garmentVisuals = garmentVisuals ?? GetComponentInChildren<GarmentVisualController>(true) ?? FindInScene<GarmentVisualController>();
            vfxController = vfxController ?? GetComponentInChildren<AdultVfxController>(true) ?? FindInScene<AdultVfxController>();
            audioController = audioController ?? GetComponentInChildren<DynamicAudioController>(true) ?? FindInScene<DynamicAudioController>();
            toyToolController = toyToolController ?? GetComponentInChildren<ToyToolController>(true) ?? FindInScene<ToyToolController>();
            hudController = hudController ?? GetComponentInChildren<GameHudController>(true) ?? FindInScene<GameHudController>();
            bodyBoneDriver = bodyBoneDriver ?? FindInScene<BodyBoneDriver>();

            if (activePoseRoot == null && bodyBoneDriver != null)
            {
                activePoseRoot = bodyBoneDriver.gameObject;
            }
            if (activePoseProfile == null && cameraRig != null)
            {
                activePoseProfile = cameraRig.ActiveProfile;
            }
        }

        private T FindInScene<T>() where T : Component
        {
            if (!gameObject.scene.IsValid())
            {
                return null;
            }

            GameObject[] roots = gameObject.scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                T found = roots[i].GetComponentInChildren<T>(true);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }

        private static OutfitItemData[] CreateDefaultOutfitCatalog()
        {
            return new[]
            {
                OutfitItemData.CreateRuntime("suit_latex_full", "Full Bodysuit", EquipSlot.BaseSuit, SuitMaterialType.Latex, coversChest: true, coversCrotch: true, sensitivityBonus: 0.10f),
                OutfitItemData.CreateRuntime("outer_harness", "Bondage Harness", EquipSlot.OuterGear, SuitMaterialType.Leather, sensitivityBonus: 0.06f),
                OutfitItemData.CreateRuntime("eyes_blindfold", "Blindfold", EquipSlot.Eyes, SuitMaterialType.Leather, sensitivityBonus: 0.05f),
                OutfitItemData.CreateRuntime("mouth_ballgag", "External Ball Gag", EquipSlot.MouthExternal, SuitMaterialType.Latex, airflowReduction: 0.30f),
                OutfitItemData.CreateRuntime("collar_choker", "Locked Collar", EquipSlot.Collar, SuitMaterialType.Leather, sensitivityBonus: 0.08f, airflowReduction: 0.12f),
                OutfitItemData.CreateRuntime("limb_gloves", "Opera Gloves & Stockings", EquipSlot.LimbWear, SuitMaterialType.Latex, sensitivityBonus: 0.05f),
                OutfitItemData.CreateRuntime("restraint_cuffs", "Wrist & Ankle Cuffs", EquipSlot.Restraints, SuitMaterialType.Leather, restrainsArms: true, sensitivityBonus: 0.05f)
            };
        }

        private void TrackCatalog<T>(T[] items) where T : ScriptableObject
        {
            if (items == null)
            {
                return;
            }

            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] != null)
                {
                    _ownedAssets.Add(items[i]);
                }
            }
        }
    }
}
