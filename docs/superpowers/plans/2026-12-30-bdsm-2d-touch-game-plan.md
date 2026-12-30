# BDSM特化・2Dインタラクティブおさわりゲーム Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build a Windows PC personal-use Unity URP 2D interactive game featuring a realistic slender Japanese female character across 4 selectable poses, a mask & interior-attachment specialty system (Kigurumi / FemaleMask / Latex / Zentai + nasal tubes / mouthpiece / inner dildo), multi-layer BDSM dress-up with auto & drag half-off animations, 5 toy categories, an oxygen-balance interlocked physiology engine (arousal / edging / begging / breathing intensity / asphyxiation / struggling / unconsciousness / autonomous gagging), 3-way fluid/sweat/mucus residue persistence, and a 2-layer dynamic audio engine ready for AI-generated asset replacement.

**Architecture:** All simulation, state, routing, and procedural-motion math lives in a pure-C# Unity assembly (`BDSMGame.Core`) verified via NUnit EditMode tests (`unity test run`), completely decoupled from Unity scene/rig/shader/audio adapters (`BDSMGame.Runtime`) and placeholder/catalog generators (`BDSMGame.Editor`). Pose-specific rigs (`PoseProfile`) swap cleanly while preserving physiology, equipment, residue, toys, and audio state. All visual/audio assets are data-driven via `ScriptableObject` catalogs so AI-generated PNG/PSD and voice banks drop in inside the Unity Editor with zero code changes.

**Tech Stack:** Unity 6 (URP 2D, Personal License), C#, Unity `2D Animation`, `2D IK`, `2D PSD Importer`, `Shader Graph`, `Input System`, `UI Toolkit` (or uGUI), Unity `AudioMixer`, Unity Test Framework (NUnit EditMode), Unity CLI (`unity`), local Git.

**Spec:** `docs/superpowers/specs/2026-12-30-bdsm-2d-touch-game-spec-v2.md`

## Global Constraints

- Target platform: Windows PC local personal use only (no mobile, macOS, WebGL, cloud link, authentication, telemetry, IAP, or ads).
- Engine & animation: Unity Personal (free) with Unity-native `2D Animation` + `2D IK` + C# procedural layers + URP 2D `Shader Graph` (no Live2D Pro or Spine Pro dependency).
- Art direction: Realistic (photoreal-to-semireal) slender Japanese beauty; restrained, realistic micro-tremor/breathing/skin-shading tuning; AI-generated assets swapped inside Unity Editor (no runtime external-folder mod loader in MVP).
- Every garment, mask, zipper, and mouth aperture uses continuous progress `0.0` (equipped/closed) to `1.0` (unequipped/open) supporting both 1-click animated tweening and direct mouse-drag half-off holds.
- All tuning parameters for physiology, procedural animation, and shaders must be exposed via `ScriptableObject` / Inspector for live adjustment.
- Git discipline: Unity `.gitignore` excludes `Library/`, `Temp/`, `obj/`, `Build/`; every `.cs`/asset is committed with its `.meta` file; zero Editor console errors before completing each task.

## Review Focus

1. **Unconscious State Freeze & Recovery Safety (`Task 4`)**: At `Asphyxiation == 100` (`Unconscious`), `GagReflexScheduler`, `Begging`, voluntary breathing audio, and `Struggling` must all stop immediately; releasing airflow or triggering revive must lower `Asphyxiation` cleanly without instantly re-triggering `Unconscious` on the first recovery breath.
2. **Suit CrotchStyle & Half-Off Insertion Conflicts (`Task 6` & `Task 10`)**: Switching `CrotchStyle` to `SeamlessSolid` or closing a `Zipper` while an insertion toy is active must cleanly retract/eject the toy rather than leaving it clipped inside a closed suit, whereas `CondomSheath` must allow insertion while closed (`progress == 0`).
3. **Mask Interior Detach Strands & Tube Routing Toggle (`Task 7` & `Task 8`)**: Dragging a mask with an attached nasal tube or inner dildo to a paused half-off progress (`0 < progress < 1`) must keep mucus strands stretched without snapping prematurely, snap cleanly past threshold with residue transferred to both `BodyResidue` and `MaskResidue`, and toggling `External` ↔ `InternalOnly` tube routing must preserve the current valve airflow value.
4. **Pose Switch State Preservation & IK Safety (`Task 12`)**: Switching between any of the 4 poses (`XFrameRestraint`, `ChairSpread`, `StandingRestraint`, `FreeStanding`) mid-session must preserve `Arousal`, `EdgeTension`, `Asphyxiation`, equipment states, half-off progress, attached rotors, and all 3 `ResidueState` layers while cleanly toggling arm behavior between restrained IK chain-pull and free-arm IK mask-pull without NaN/invalid IK targets.
5. **Rapid Voice Bank × Mask DSP Switching (`Task 9`)**: Rapidly inserting/removing an inner dildo or opening/closing a mask mouth aperture mid-vocalization must switch `MouthVoiceBankType` and `AudioMixer` DSP snapshots without stuck muffled filters or duplicate breathing loops.

---

## File Structure Map

```text
UnityProject/
  Assets/_Project/
    Scripts/
      Core/                                 # BDSMGame.Core.asmdef (pure C# + UnityEngine.CoreModule)
        Physiology/
          PhysiologyTypes.cs                # Enums & PhysiologySnapshot
          PhysiologyConfig.cs               # ScriptableObject tuning curves & thresholds
          PhysiologySimulation.cs           # Oxygen-balance loop, edging, begging, asphyxiation, gag scheduler
        Equipment/
          EquipmentTypes.cs                 # Slots, MaterialType, CrotchStyle, Mask/Interior enums
          EquipmentItems.cs                 # MaterialPreset, OutfitItemData, MaskItemData, MaskInteriorItemData
          EquipmentStateManager.cs          # Layer stacking, 0..1 progress, airflow, sensitivity, vision, exposure
        Residue/
          ResidueManager.cs                 # BodyResidue, MaskResidue, SuitResidue + transfer & wipe/clean
        Toys/
          ToyTypes.cs                       # ToyCategory, VibePattern, AttachmentPoint, ToyRuntimeState
          ToyItemData.cs                    # ScriptableObject toy definition
          ToyInteractionEngine.cs           # Exposure-aware stimulation, multi-rotor, insertion rules, eye display
        Audio/
          AudioRoutingLogic.cs              # MouthVoiceBankType × MaskDspPreset, priority queue, breath sync
        Animation/
          ProceduralMotionSolver.cs         # 6-layer bone/IK procedural pose & convulsion composer
        Poses/
          PoseProfileData.cs                # ScriptableObject for 4 poses & camera/IK metadata
      Runtime/                              # BDSMGame.Runtime.asmdef (MonoBehaviours)
        Character/
          PoseRigController.cs              # 4-pose swapper preserving all Core state
          BodyBoneDriver.cs                 # Applies ProceduralMotionSolver to SpriteSkin bones & 2D IK
          BodyZoneHitbox.cs                 # 2D Collider zones + pinch local warp driver
        Equipment/
          GarmentVisualController.cs        # Shader props, drag handles, X-Ray, external vs internal tube rope
        VFX/
          AdultVfxController.cs             # Expressions, blush/cyanosis, whip marks, mucus strands, 3-way residue
        Audio/
          DynamicAudioController.cs         # AudioMixer DSP snapshots, voice banks, dynamic rub/zipper/wet SFX
        Toys/
          ToyToolController.cs              # Cursor tools, stroke/auto-piston depth mask, eye-zone display trigger
        Camera/
          CameraRigController.cs            # Wheel zoom, drag pan, 4 view presets
        UI/
          GameHudController.cs              # Collapsible HUD (Poses, Mask/Interior, Suit, Toys, Meters, Subtitles)
      Editor/                               # BDSMGame.Editor.asmdef
        PlaceholderAssetGenerator.cs        # Generates placeholder PNGs, WAVs, and default ScriptableObject catalog
    Shaders/
      SG_CharacterSkin2D.shadergraph        # Skin shading, blush, cyanosis, sweat, whip marks, residue, pinch warp
      SG_BDSMGarment2D.shadergraph          # Latex/Zentai/Kigurumi/FemaleMask, live color tint, clip/zipper, bulge, X-Ray
      SG_MucusStrand2D.shadergraph          # Glossy translucent dynamic mucus/saliva strand
    Tests/
      EditMode/                             # BDSMGame.Tests.EditMode.asmdef
        PhysiologySimulationTests.cs
        EquipmentStateManagerTests.cs
        MaskAndInteriorTests.cs
        ResidueManagerTests.cs
        ToyInteractionEngineTests.cs
        AudioRoutingLogicTests.cs
        ProceduralMotionSolverTests.cs
        PoseStatePreservationTests.cs
docs/
  AI-ASSET-REPLACEMENT-GUIDE.md             # Master canvas, lighting, neutral-tint & 3-bank AI voice guide
```

---

## Phase 1: Project Foundation, Pose 1 Rig & Test Infrastructure

### Task 1: Unity CLI / URP 2D Project Bootstrap, Git & Assembly Definitions

**Files:**
- Create: `.gitignore` (Unity standard + workspace ignores)
- Create: `UnityProject/` (via `unity projects create` — `--template 2d --no-cloud`)
- Create: `UnityProject/Assets/_Project/Scripts/Core/BDSMGame.Core.asmdef`
- Create: `UnityProject/Assets/_Project/Scripts/Runtime/BDSMGame.Runtime.asmdef`
- Create: `UnityProject/Assets/_Project/Scripts/Editor/BDSMGame.Editor.asmdef`
- Create: `UnityProject/Assets/_Project/Tests/EditMode/BDSMGame.Tests.EditMode.asmdef`
- Test: `UnityProject/Assets/_Project/Tests/EditMode/SmokeTest.cs`

**Interfaces:**
- Produces: Clean Unity 6 URP 2D project with `com.unity.2d.animation`, `com.unity.2d.ik`, `com.unity.2d.psdimporter`, `com.unity.inputsystem`, `com.unity.test-framework`, `com.unity.pipeline`, and compiling assembly boundaries (`Core` ← `Runtime`, `Editor`, `Tests.EditMode`).

- [ ] **Step 1: Confirm Unity CLI, auth/license & terms (human gate)**

Install Unity CLI if missing (`irm https://unity.com/install.ps1 | iex`), check `unity auth status --format json` and `unity license status --format json`. Obtain explicit user confirmation before installing Unity Editor, activating Unity Personal license, or accepting Editor Software Terms (`unity terms accept`).

- [ ] **Step 2: Initialize local Git repo & create URP 2D project**

Run: `git init` at workspace root and write standard Unity `.gitignore` excluding `UnityProject/Library/`, `Temp/`, `Obj/`, `Build/`, `Logs/`, `UserSettings/`.
Create project with `unity projects create "BDSM2DInteractive" --output-dir "UnityProject" --editor-version latest --template 2d --install-editor --no-cloud --accept-eula --format json` (wait for completion), then install required UPM packages via `unity-package-management` (`com.unity.2d.animation`, `com.unity.2d.psdimporter`, `com.unity.inputsystem`, `com.unity.pipeline`).

- [ ] **Step 3: Create the 4 `.asmdef` files and a failing/passing EditMode smoke test**

Create `BDSMGame.Core.asmdef` (`noEngineReferences: false`, references: `[]`), `BDSMGame.Runtime.asmdef` (references: `BDSMGame.Core`, `Unity.InputSystem`, `Unity.2D.Animation.Runtime`, `Unity.2D.IK.Runtime`), `BDSMGame.Editor.asmdef` (`includePlatforms: ["Editor"]`, references: `BDSMGame.Core`, `BDSMGame.Runtime`), and `BDSMGame.Tests.EditMode.asmdef` (`includePlatforms: ["Editor"]`, `optionalUnityReferences: ["TestAssemblies"]`, references: `BDSMGame.Core`, `BDSMGame.Runtime`).
Add `SmokeTest.cs`:
```csharp
using NUnit.Framework;
public class SmokeTest
{
    [Test]
    public void EditModeTestRunner_ExecutesCleanly() => Assert.Pass();
}
```

- [ ] **Step 4: Open Editor, verify zero console errors, and run EditMode tests**

Run `unity open "UnityProject"`, wait via `unity status --until-ready --project-path "UnityProject"`, check `unity command console status --project-path "UnityProject" --caller plugin --skill unity-cli`, and run EditMode tests via `unity test run --project-path "UnityProject" --mode editmode --format json`.
Expected: `0` console errors, `SmokeTest.EditModeTestRunner_ExecutesCleanly` PASS.

- [ ] **Step 5: Commit clean restore point**

Run: `git add -A && git status` (verify no `Library/` or `Temp/` staged) then `git commit -m "chore: bootstrap Unity URP 2D project and test assemblies"`.

---

### Task 2: PoseProfile Data, Placeholder Generator & Pose 1 (`XFrameRestraint`) Scene + Camera Rig

**Files:**
- Create: `UnityProject/Assets/_Project/Scripts/Core/Poses/PoseProfileData.cs`
- Create: `UnityProject/Assets/_Project/Scripts/Runtime/Camera/CameraRigController.cs`
- Create: `UnityProject/Assets/_Project/Scripts/Runtime/Character/BodyZoneHitbox.cs`
- Create: `UnityProject/Assets/_Project/Scripts/Editor/PlaceholderAssetGenerator.cs`
- Create: `UnityProject/Assets/_Project/Scenes/MainPlayScene.unity`
- Test: `UnityProject/Assets/_Project/Tests/EditMode/PoseProfileDataTests.cs`

**Interfaces:**
- Consumes: Unity URP 2D project from Task 1.
- Produces:
  - `public enum PoseId { XFrameRestraint, ChairSpread, StandingRestraint, FreeStanding }`
  - `public enum CameraPreset { Full, Face, Chest, Lower }`
  - `public sealed class PoseProfileData : ScriptableObject` with `PoseId poseId`, `bool armsRestrainedByPose`, `bool legsRestrainedByPose`, `Vector2 masterCanvasSize` (default `2048x3072`), `CameraPresetSpec[] cameraPresets`, `Vector2[] ikAnchorNormalizedPositions`
  - `CameraRigController.ApplyPreset(CameraPreset preset)`, `CameraRigController.ZoomBy(float delta)`, `CameraRigController.PanBy(Vector2 screenDelta)`
  - `BodyZoneHitbox` exposing `BodyZone Zone` and `Vector2 LocalPinchOffset`
  - Editor menu `BDSMGame/Generate Placeholder Assets` producing color-coded slender silhouette parts, bone rig prefab for `XFrameRestraint` (with 2D IK limb anchors & VFX/residue anchor Transforms: `HeadVfxAnchor`, `MouthAnchor`, `NostrilAnchor`, `ChestAnchor`, `CrotchAnchor`), and placeholder procedural WAV clips.

- [ ] **Step 1: Write failing EditMode tests in `PoseProfileDataTests.cs`**

```csharp
[Test]
public void GetPreset_ReturnsExactSpec_ForAllFourCameraPresets()
{
    var profile = ScriptableObject.CreateInstance<PoseProfileData>();
    profile.InitializeDefaults(PoseId.XFrameRestraint);
    Assert.That(profile.ArmsRestrainedByPose, Is.True);
    Assert.That(profile.GetCameraPreset(CameraPreset.Face).OrthoSize, Is.LessThan(profile.GetCameraPreset(CameraPreset.Full).OrthoSize));
}
```

- [ ] **Step 2: Run EditMode tests to confirm failure**

Run: `unity test run --project-path "UnityProject" --mode editmode --filter PoseProfileDataTests --format json`
Expected: FAIL (type `PoseProfileData` not found).

- [ ] **Step 3: Implement `PoseProfileData`, `CameraRigController`, `BodyZoneHitbox`, and `PlaceholderAssetGenerator`**

- `PoseProfileData`: define `PoseId`, `CameraPreset`, `CameraPresetSpec(CameraPreset preset, Vector2 targetOffset, float orthoSize)`, and `InitializeDefaults(PoseId)` setting `ArmsRestrainedByPose`/`LegsRestrainedByPose` (`XFrameRestraint`: true/true, `ChairSpread`: true/true, `StandingRestraint`: true/false, `FreeStanding`: false/false).
- `CameraRigController`: smooth damped `OrthographicSize` clamped to `[1.2f, 7.5f]` on wheel zoom, world-space clamped right/middle-drag pan, and instant/damped preset transition.
- `PlaceholderAssetGenerator`: generate slender-proportioned layered PNGs (Head, FaceExpressions, Hair, Torso, BreastL/R, Waist, Crotch, ArmL/R, LegL/R, plus placeholder Mask/Suit/Toy sprites) and build `Prefabs/Poses/Pose_XFrameRestraint.prefab` + `MainPlayScene.unity` via Unity Editor script.

- [ ] **Step 4: Run generator, verify tests & console**

Execute `PlaceholderAssetGenerator.GenerateAll()` via `unity command script eval`, run `PoseProfileDataTests`, and check `unity command console status`.
Expected: All tests PASS, `MainPlayScene.unity` opens with `0` console errors.

- [ ] **Step 5: Commit**

Run: `git add -A && git commit -m "feat(phase1): add PoseProfile, camera rig, hitboxes, and Pose 1 placeholder rig"`.

---

## Phase 2: Interlocked Physiology Simulation, Edging/Begging, Asphyxiation & Procedural Motion

### Task 3: Oxygen-Balance Interlocked Physiology Core (`PhysiologySimulation`)

**Files:**
- Create: `UnityProject/Assets/_Project/Scripts/Core/Physiology/PhysiologyTypes.cs`
- Create: `UnityProject/Assets/_Project/Scripts/Core/Physiology/PhysiologyConfig.cs`
- Create: `UnityProject/Assets/_Project/Scripts/Core/Physiology/PhysiologySimulation.cs`
- Test: `UnityProject/Assets/_Project/Tests/EditMode/PhysiologySimulationTests.cs`

**Interfaces:**
- Consumes: `BodyZone` enum (defined in `PhysiologyTypes.cs`).
- Produces:
  - `public enum ArousalState { Calm, Stimulated, EdgeZone, Climax, Afterglow }`
  - `public enum ConsciousnessState { Normal, Gasping, Struggling, Unconscious }`
  - `public readonly struct PhysiologyInput` (`float rawStimulation`, `float voluntaryExertion`, `float airflowCapacity` `0..1`, `float sensitivityMultiplier`, `bool edgeLockEnabled`, `bool hasMaskInteriorTrigger`, `bool reviveRequested`)
  - `public readonly struct PhysiologySnapshot` (`float Arousal`, `float EdgeTension`, `int EdgeCount`, `float BreathingIntensity`, `float AirflowCapacity`, `float Asphyxiation`, `ArousalState ArousalState`, `ConsciousnessState ConsciousnessState`, `bool IsBegging`, `float BreathingPhaseRad`, `bool GagTriggeredThisStep`)
  - `public sealed class PhysiologySimulation` with `PhysiologySimulation(PhysiologyConfig config)`, `PhysiologySnapshot Tick(float dt, in PhysiologyInput input)`, `void ApplyInstantStimulus(float amount, float startleBreathSpike)`

- [ ] **Step 1: Write failing tests for oxygen-balance feedback & edging core in `PhysiologySimulationTests.cs`**

```csharp
[Test]
public void HighArousalAndStruggle_RaiseBreathingIntensity_AndRaiseAsphyxiation_WhenAirflowRestricted()
{
    var sim = new PhysiologySimulation(PhysiologyConfig.CreateDefault());
    // Airflow 0.35 is safe while calm, but insufficient under heavy breathing from high arousal
    var calmSnap = sim.Tick(2.0f, new PhysiologyInput { airflowCapacity = 0.35f, sensitivityMultiplier = 1f });
    Assert.That(calmSnap.Asphyxiation, Is.LessThan(1f));

    PhysiologySnapshot snap = default;
    for (int i = 0; i < 60; i++)
        snap = sim.Tick(0.1f, new PhysiologyInput { rawStimulation = 18f, airflowCapacity = 0.35f, sensitivityMultiplier = 1f });

    Assert.That(snap.BreathingIntensity, Is.GreaterThan(45f));
    Assert.That(snap.Asphyxiation, Is.GreaterThan(10f));
}

[Test]
public void EdgeLock_HoldsArousalInEdgeZone_AndAccumulatesEdgeTension()
{
    var sim = new PhysiologySimulation(PhysiologyConfig.CreateDefault());
    PhysiologySnapshot snap = default;
    for (int i = 0; i < 100; i++)
        snap = sim.Tick(0.1f, new PhysiologyInput { rawStimulation = 20f, airflowCapacity = 1f, sensitivityMultiplier = 1f, edgeLockEnabled = true });

    Assert.That(snap.Arousal, Is.InRange(85f, 99f));
    Assert.That(snap.ArousalState, Is.EqualTo(ArousalState.EdgeZone));
    Assert.That(snap.EdgeTension, Is.GreaterThan(30f));
}

[Test]
public void ReleasingEdgeLock_TriggersStrongerLongerClimax_ScaledByEdgeTension()
{
    // Verify ClimaxDuration increases monotonically with EdgeTension accumulated prior to climax
}
```

- [ ] **Step 2: Run tests to verify failure**

Run: `unity test run --project-path "UnityProject" --mode editmode --filter PhysiologySimulationTests --format json`
Expected: FAIL.

- [ ] **Step 3: Implement `PhysiologyTypes`, `PhysiologyConfig`, and `PhysiologySimulation` oxygen-balance core**

Implement exact spec equations in `PhysiologySimulation.Tick`:
- Compute `targetBreathing` from `Arousal`, `EdgeTension`, `Climax` surge, `Struggling` exertion, and active vocal/begging load; smoothly approach `BreathingIntensity` (`0..100`).
- Oxygen balance: `supply = AirflowCapacity * config.maxOxygenSupply`, `demand = config.baseOxygenDemand + (BreathingIntensity / 100f) * config.maxBreathingOxygenDemand`. When `demand > supply`, `Asphyxiation += (demand - supply) * config.asphyxiationRiseRate * dt`; when `supply > demand`, recover by `(supply - demand) * config.asphyxiationRecoveryRate * dt`.
- Mild/moderate asphyxiation (`10..70`) adds sensitivity bonus; `EdgeZone` (`85..99`) with `edgeLockEnabled` or stimulation drop accumulates `EdgeTension`; crossing `100` enters `Climax` (duration & intensity scaled by `EdgeTension`) then `Afterglow`.

- [ ] **Step 4: Run tests to verify pass**

Run: `unity test run --project-path "UnityProject" --mode editmode --filter PhysiologySimulationTests --format json`
Expected: PASS.

- [ ] **Step 5: Commit**

Run: `git add -A && git commit -m "feat(phase2): implement oxygen-balance interlocked physiology core"`.

---

### Task 4: Begging, Struggling/Mask-Pull, Unconscious Freeze & Autonomous Gag Scheduler

**Files:**
- Modify: `UnityProject/Assets/_Project/Scripts/Core/Physiology/PhysiologySimulation.cs`
- Create: `UnityProject/Assets/_Project/Scripts/Core/Physiology/GagReflexScheduler.cs`
- Modify: `UnityProject/Assets/_Project/Tests/EditMode/PhysiologySimulationTests.cs`

**Interfaces:**
- Consumes: `PhysiologySimulation`, `PhysiologyConfig` from Task 3.
- Produces:
  - `GagReflexScheduler`: `bool Step(float dt, float breathingIntensity, bool interiorInstalled, bool isUnconscious, System.Func<float> nextRandom01)` — returns `true` when autonomous gag/cough fires (even at `breathingIntensity == 0`, with rate increasing monotonically with `breathingIntensity`).
  - `PhysiologySimulation` events: `event Action<float> OnBeggingPulse`, `event Action<float> OnGagReflex`, `event Action OnBecameUnconscious`, `event Action OnRecoveredConsciousness`, `event Action<float> OnClimaxStarted`.

- [ ] **Step 1: Write failing tests (including Review Focus #1) in `PhysiologySimulationTests.cs`**

```csharp
[Test]
public void HighEdgeTension_TriggersBegging_AndAddsBreathingLoad()
{
    // Pump EdgeTension >= 60 while conscious -> assert snapshot.IsBegging == true and OnBeggingPulse fires
}

[Test]
public void AsphyxiationStages_ProgressThroughGasping_Struggling_AndFreezeAtUnconscious100()
{
    // Drive AirflowCapacity = 0 -> assert Gasping at >= 40, Struggling at >= 75, Unconscious at 100
    // Review Focus #1: Once Unconscious, assert IsBegging == false, GagTriggeredThisStep == false, BreathingPhaseRad frozen
}

[Test]
public void UnconsciousRecovery_RestoresAirflowCleanly_WithoutInstantRelapse()
{
    // Review Focus #1: From Unconscious (100), set airflowCapacity = 1.0f and tick 10s
    // Assert OnRecoveredConsciousness fires once, Asphyxiation drops cleanly, does not oscillate back to Unconscious
}

[Test]
public void GagReflexScheduler_FiresOccasionallyAtRest_AndMoreFrequentlyWithHeavyBreathing()
{
    // Deterministic RNG sequence over 120s: rest count > 0, heavy breathing (90) count > rest count * 2, unconscious count == 0
}
```

- [ ] **Step 2: Run tests to verify failure**

Run: `unity test run --project-path "UnityProject" --mode editmode --filter PhysiologySimulationTests --format json`
Expected: FAIL.

- [ ] **Step 3: Implement `GagReflexScheduler` and consciousness/begging state transitions**

- Thresholds from spec: `Gasping >= 40`, `Struggling >= 75`, `Unconscious >= 100` (with hysteresis recovery threshold at `<= 65` when airflow restored or immediate recovery ramp on `reviveRequested`, emitting a single recovery gasp/cough).
- While `Unconscious`: clamp `BreathingIntensity` decay toward `0`, freeze `BreathingPhaseRad`, disable `IsBegging`, `Struggling`, and `GagReflexScheduler` firing; allow passive stimulation/equipment edits without waking until airflow opens or revive triggers.
- In `GagReflexScheduler`: Poisson hazard rate `lambda = Mathf.Lerp(config.idleGagRatePerSec, config.heavyBreathingGagRatePerSec, breathingIntensity / 100f)`; each fired gag adds a small breath-disruption spike to `PhysiologySimulation`.

- [ ] **Step 4: Run tests to verify pass**

Run: `unity test run --project-path "UnityProject" --mode editmode --filter PhysiologySimulationTests --format json`
Expected: PASS.

- [ ] **Step 5: Commit**

Run: `git add -A && git commit -m "feat(phase2): add begging, asphyxiation struggle/unconscious freeze, and gag scheduler"`.

---

### Task 5: 6-Layer Procedural Motion Solver & `BodyBoneDriver` (2D IK Restraint Pull + Free-Arm Mask Pull)

**Files:**
- Create: `UnityProject/Assets/_Project/Scripts/Core/Animation/ProceduralMotionSolver.cs`
- Create: `UnityProject/Assets/_Project/Scripts/Runtime/Character/BodyBoneDriver.cs`
- Test: `UnityProject/Assets/_Project/Tests/EditMode/ProceduralMotionSolverTests.cs`

**Interfaces:**
- Consumes: `PhysiologySnapshot`, `PoseProfileData`.
- Produces:
  - `public readonly struct ProceduralMotionInput` (`PhysiologySnapshot physiology`, `bool armsRestrained`, `bool wearingMask`, `bool maskLocked`, `float eyeAnticipationLevel`, `float activeRotorIntensity`, `float insertionReflexPulse`, `float gagPulse`)
  - `public readonly struct ProceduralMotionOutput` (`float ChestBreathOffset`, `float MicroTremorAmplitude`, `Vector2 TorsoStruggleOffset`, `float HeadShakeAngle`, `float ClimaxArchAmount`, `float UnconsciousDroopWeight`, `float ArmMaskPullWeight`, `float RestraintChainTension`, `float MaskEdgeStretchAmount`, `float GagHunchAmount`, `float BeggingHipSway`)
  - `ProceduralMotionSolver.Evaluate(float time, in ProceduralMotionInput input) -> ProceduralMotionOutput`
  - `BodyBoneDriver.Apply(in ProceduralMotionOutput output, PoseRigTargets targets)` — drives `SpriteSkin` bone transforms & 2D IK hand/foot targets.

- [ ] **Step 1: Write failing tests in `ProceduralMotionSolverTests.cs`**

```csharp
[Test]
public void StrugglingWithMask_FreeArmsReachMask_RestrainedArmsPullChains()
{
    var solver = new ProceduralMotionSolver();
    var struggling = new PhysiologySnapshot { Asphyxiation = 85f, ConsciousnessState = ConsciousnessState.Struggling };

    var freeOut = solver.Evaluate(1.0f, new ProceduralMotionInput { physiology = struggling, armsRestrained = false, wearingMask = true, maskLocked = true });
    Assert.That(freeOut.ArmMaskPullWeight, Is.GreaterThan(0.5f));
    Assert.That(freeOut.MaskEdgeStretchAmount, Is.GreaterThan(0f));

    var boundOut = solver.Evaluate(1.0f, new ProceduralMotionInput { physiology = struggling, armsRestrained = true, wearingMask = true, maskLocked = true });
    Assert.That(boundOut.ArmMaskPullWeight, Is.EqualTo(0f));
    Assert.That(boundOut.RestraintChainTension, Is.GreaterThan(0.5f));
}

[Test]
public void Unconscious_ZeroesStruggleAndMaskPull_AndAppliesFullDroop()
{
    var solver = new ProceduralMotionSolver();
    var limp = new PhysiologySnapshot { Asphyxiation = 100f, ConsciousnessState = ConsciousnessState.Unconscious };
    var outLimp = solver.Evaluate(2.0f, new ProceduralMotionInput { physiology = limp, armsRestrained = false, wearingMask = true });

    Assert.That(outLimp.UnconsciousDroopWeight, Is.EqualTo(1f).Within(0.01f));
    Assert.That(outLimp.ArmMaskPullWeight, Is.EqualTo(0f));
    Assert.That(outLimp.TorsoStruggleOffset.magnitude, Is.EqualTo(0f));
}

[Test]
public void EyeHoleToyAnticipation_RaisesMicroTremorWithoutStimulation()
{
    // eyeAnticipationLevel = 0.8f -> MicroTremorAmplitude > baseline
}
```

- [ ] **Step 2: Run tests to verify failure**

Run: `unity test run --project-path "UnityProject" --mode editmode --filter ProceduralMotionSolverTests --format json`
Expected: FAIL.

- [ ] **Step 3: Implement `ProceduralMotionSolver` and `BodyBoneDriver`**

- Blend all 6 spec layers with realistic slender tuning (subtle chest/clavicle ribcage lift, high-frequency micro-tremor scaled by edging/rotor/eye-anticipation, deterministic Perlin-based struggle swing, IK mask-edge target interpolation when `!armsRestrained && wearingMask`, restraint tension scalar when `armsRestrained`, damped sine climax convulsion wave, and smooth gravity droop to `1.0` when `Unconscious`).
- Wire `BodyBoneDriver` onto Pose 1 prefab in `MainPlayScene.unity` so bones and 2D IK anchors respond live.

- [ ] **Step 4: Run tests & verify zero console errors**

Run `ProceduralMotionSolverTests` and check `unity command console status`.
Expected: All tests PASS, `0` console errors.

- [ ] **Step 5: Commit**

Run: `git add -A && git commit -m "feat(phase2): add 6-layer procedural motion solver and 2D IK BodyBoneDriver"`.

---

## Phase 3: Mask Specialty, Multi-Layer BDSM Dress-Up, Residue Persistence & 2-Layer Audio

### Task 6: Multi-Layer Equipment, Suit Materials/Colors, Crotch 3-Modes & Auto/Drag Half-Off (`EquipmentStateManager`)

**Files:**
- Create: `UnityProject/Assets/_Project/Scripts/Core/Equipment/EquipmentTypes.cs`
- Create: `UnityProject/Assets/_Project/Scripts/Core/Equipment/EquipmentItems.cs`
- Create: `UnityProject/Assets/_Project/Scripts/Core/Equipment/EquipmentStateManager.cs`
- Test: `UnityProject/Assets/_Project/Tests/EditMode/EquipmentStateManagerTests.cs`

**Interfaces:**
- Consumes: `BodyZone`, `ExposureLevel` from Task 3.
- Produces:
  - `public enum EquipSlot { HoodMask, Eyes, MouthExternal, Collar, BaseSuit, OuterGear, LimbWear, Restraints }`
  - `public enum SuitMaterialType { Latex, Zentai, PvcEnamel, Mesh, Leather }`
  - `public enum CrotchStyle { Zipper, CondomSheath, SeamlessSolid }`
  - `public enum ExposureLevel { Bare, ThinSheath, LatexCovered, ZentaiCovered }`
  - `EquipmentStateManager`:
    - `void Equip(EquipSlot slot, OutfitItemData item, bool animate)`
    - `void SetProgressTarget(EquipSlot slot, float target01)` (1-click auto tween)
    - `void SetDragProgress(EquipSlot slot, float progress01)` (drag half-off hold)
    - `void SetChestZipper(float open01, bool immediate)` / `void SetCrotchZipper(float open01, bool immediate)`
    - `void SetSuitMaterial(SuitMaterialType material)` / `void SetSlotColor(EquipSlot slot, Color color, float gloss, float alpha)`
    - `void SetSuitCrotchStyle(CrotchStyle style)` — emits `event Action OnCrotchAccessClosed` when switching to closed `SeamlessSolid` or zipping closed
    - `void TickTweens(float dt)`
    - `ExposureLevel GetZoneExposure(BodyZone zone)`
    - `bool CanInsertAtCrotch(out bool throughCondomSheath)`

- [ ] **Step 1: Write failing tests (including Review Focus #2) in `EquipmentStateManagerTests.cs`**

```csharp
[Test]
public void StackingSlots_AllowsBaseSuitPlusOuterGear_AndLimbWearPlusRestraints()
{
    // Equip BaseSuit + OuterGear simultaneously -> both remain equipped without overwriting
}

[Test]
public void SuitCrotchStyles_ControlExposureAndInsertionEligibility()
{
    // Zipper closed -> LatexCovered, CanInsertAtCrotch == false; Zipper open (>= 0.6f) -> Bare, CanInsert == true (throughSheath == false)
    // CondomSheath closed -> ThinSheath, CanInsert == true (throughSheath == true)
    // SeamlessSolid closed -> LatexCovered, CanInsert == false; dragged half-off (>= 0.65f) -> Bare, CanInsert == true
}

[Test]
public void SwitchingToSeamlessSolid_OrClosingZipper_FiresOnCrotchAccessClosed()
{
    // Review Focus #2: Verify OnCrotchAccessClosed event fires so active insertion toys cleanly retract
}

[Test]
public void AutoTween_AndDragHalfOff_UpdateProgressContinuously()
{
    // SetProgressTarget(BaseSuit, 1f) -> TickTweens advances smoothly; SetDragProgress(BaseSuit, 0.45f) holds at 0.45f
}
```

- [ ] **Step 2: Run tests to verify failure**

Run: `unity test run --project-path "UnityProject" --mode editmode --filter EquipmentStateManagerTests --format json`
Expected: FAIL.

- [ ] **Step 3: Implement `EquipmentTypes`, `EquipmentItems`, and `EquipmentStateManager`**

Include `MaterialPreset` (specular gloss, sheer alpha, wet-darkening factor, rub SFX type, airflow penalty), per-slot `SlotColorSettings(Color tint, float gloss, float alpha, bool useNativeAssetColor)`, chest/crotch zipper continuous state, and `OnCrotchAccessClosed` notification.

- [ ] **Step 4: Run tests to verify pass**

Run: `unity test run --project-path "UnityProject" --mode editmode --filter EquipmentStateManagerTests --format json`
Expected: PASS.

- [ ] **Step 5: Commit**

Run: `git add -A && git commit -m "feat(phase3): implement multi-layer BDSM equipment, materials, colors, crotch styles, and half-off state"`.

---

### Task 7: Mask Specialty & Interior Attachments (`MaskItemData`, `MaskInteriorItemData`, Vision, Mouth Aperture & Tube Routing)

**Files:**
- Modify: `UnityProject/Assets/_Project/Scripts/Core/Equipment/EquipmentTypes.cs`
- Modify: `UnityProject/Assets/_Project/Scripts/Core/Equipment/EquipmentItems.cs`
- Create: `UnityProject/Assets/_Project/Scripts/Core/Equipment/MaskSystemController.cs`
- Test: `UnityProject/Assets/_Project/Tests/EditMode/MaskAndInteriorTests.cs`

**Interfaces:**
- Consumes: `EquipmentStateManager`, `VisionState` (`Clear`, `Peephole`, `Blind`), `MouthVoiceBankType` (`Clear`, `Gagged`, `OralFilled`).
- Produces:
  - `public enum MaskCategory { Kigurumi, FemaleMask, LatexMask, ZentaiHood }`
  - `public enum MaskSubType { KigurumiRealistic, KigurumiAnime, KigurumiMonochromeSculpt, FemaleWestern, FemaleAsian, LatexSculpted, LatexSmooth, LatexOpenEyes, LatexOpenMouth, LatexNasalHoleOnly, LatexAirtightValve, ZentaiFullHood }`
  - `public enum MouthApertureMode { FixedClosed, FixedOpen, Openable }`
  - `public enum TubeRoutingMode { External, InternalOnly }`
  - `public enum MaskNasalAttachment { None, NasalBreathingTube, NasalPlug }`
  - `public enum MaskMouthInteriorAttachment { None, BreathingMouthpiece, InnerDildo, BuiltInBallGag }`
  - `MaskSystemController`:
    - `void EquipMask(MaskItemData mask, bool animate)`
    - `void SetInteriorNasal(MaskNasalAttachment item, TubeRoutingMode routing)`
    - `void SetInteriorMouth(MaskMouthInteriorAttachment item, TubeRoutingMode routing)`
    - `void SetTubeRouting(bool isNasal, TubeRoutingMode routing)` (preserves valve airflow!)
    - `void SetMaskMouthApertureMode(MouthApertureMode mode)` / `void SetMouthApertureOpen(float open01)`
    - `void SetVisionPeepholeEnabled(bool enabled)`
    - `void SetAirValveOpen(float open01)` / `void SetDirectAirwayBlocked(bool blocked)`
    - `void SetMaskLock(bool locked)` / `void SetXRayPreview(bool enabled)`
    - `float ComputeAirflowCapacity()` / `VisionState ComputeVisionState()` / `MouthVoiceBankType ComputeMouthVoiceBank()` / `bool HasAutonomousGagTrigger()`
    - Events: `event Action<MaskInteriorReflexType, float> OnInsertionReflex` (fires during mask donning `progress 0.7 -> 0.1` when nasal tube or inner dildo attached), `event Action<float> OnDetachMucusStretch` (fires during doffing/half-off `0.05..0.85`).

- [ ] **Step 1: Write failing tests (including Review Focus #3) in `MaskAndInteriorTests.cs`**

```csharp
[Test]
public void MaskInteriorAttachments_DriveVoiceBank_Airflow_AndInsertionReflex()
{
    // Attach NasalBreathingTube + InnerDildo -> EquipMask tweening from 1.0 to 0.0
    // Assert OnInsertionReflex fires for both NasalTube and InnerDildo, ComputeMouthVoiceBank() == OralFilled, HasAutonomousGagTrigger() == true
}

[Test]
public void ToggleTubeRouting_ExternalToInternalOnly_PreservesValveAirflow()
{
    // Review Focus #3: SetAirValveOpen(0.25f) -> switch External to InternalOnly -> assert valve == 0.25f and ComputeAirflowCapacity unchanged
}

[Test]
public void MaskMouthAperture_AndVisionHole_UpdateAirflowAndVisionState()
{
    // FixedClosed vs Openable (open 1.0 increases airflow); Peephole enabled -> VisionState.Peephole (unless Eyes blindfold overrides to Blind)
}

[Test]
public void HalfOffMaskWithInnerDildo_MaintainsMucusStretchUntilSnapThreshold()
{
    // Review Focus #3: Drag mask to progress 0.4f -> strand active & unbroken; drag to 0.9f -> snaps cleanly
}
```

- [ ] **Step 2: Run tests to verify failure**

Run: `unity test run --project-path "UnityProject" --mode editmode --filter MaskAndInteriorTests --format json`
Expected: FAIL.

- [ ] **Step 3: Implement `MaskSystemController` and extend `PlaceholderAssetGenerator` catalog**

Populate default catalog entries for every spec subtype: Kigurumi (Realistic, Anime, MonochromeSculpt — multiple variants), FemaleMask (Western, Asian — multiple variants), Latex (Sculpted, Smooth, OpenEyes, OpenMouth, NasalHoleOnly, AirtightValve), and ZentaiFullHood.

- [ ] **Step 4: Run tests to verify pass**

Run: `unity test run --project-path "UnityProject" --mode editmode --filter MaskAndInteriorTests --format json`
Expected: PASS.

- [ ] **Step 5: Commit**

Run: `git add -A && git commit -m "feat(phase3): implement mask specialty variations, interior attachments, tube routing, and reflexes"`.

---

### Task 8: 3-Way Residue Persistence (`ResidueManager`), URP 2D Shaders & `AdultVfxController`

**Files:**
- Create: `UnityProject/Assets/_Project/Scripts/Core/Residue/ResidueManager.cs`
- Create: `UnityProject/Assets/_Project/Shaders/SG_CharacterSkin2D.shadergraph`
- Create: `UnityProject/Assets/_Project/Shaders/SG_BDSMGarment2D.shadergraph`
- Create: `UnityProject/Assets/_Project/Shaders/SG_MucusStrand2D.shadergraph`
- Create: `UnityProject/Assets/_Project/Scripts/Runtime/Equipment/GarmentVisualController.cs`
- Create: `UnityProject/Assets/_Project/Scripts/Runtime/VFX/AdultVfxController.cs`
- Test: `UnityProject/Assets/_Project/Tests/EditMode/ResidueManagerTests.cs`

**Interfaces:**
- Consumes: `EquipmentStateManager`, `MaskSystemController`, `PhysiologySnapshot`.
- Produces:
  - `public enum ResidueTarget { Body, Mask, Suit }`
  - `public enum ResidueKind { Sweat, Mucus, LoveJuice }`
  - `ResidueManager`:
    - `void Accumulate(BodyZone zone, ResidueKind kind, float amount, EquipmentStateManager equip, MaskSystemController mask)` (deposits to `BodyResidue` AND transfers to active `MaskResidue`/`SuitResidue` with airtight sweat multiplier)
    - `float GetResidue(ResidueTarget target, BodyZone zone, ResidueKind kind)` (keyed per equipped item ID for `Mask` and `Suit` so unequipping/re-equipping preserves each item's own wetness!)
    - `void WipeZone(ResidueTarget target, BodyZone zone, float amount)`
    - `void CleanTarget(ResidueTarget target)`
  - `GarmentVisualController` & `AdultVfxController`: bind shaders, X-Ray alpha, external rope-physics tube vs internal-only tube, dynamic Bezier mucus strands, expression swaps, blush/cyanosis tint, fading whip marks, and 3-way residue visual intensity.

- [ ] **Step 1: Write failing tests (including Review Focus #3 residue transfer) in `ResidueManagerTests.cs`**

```csharp
[Test]
public void UnequippingMaskAndSuit_RetainsResidueOnBody_Mask_AndSuitIndependently()
{
    // Accumulate Sweat, Mucus (with mask+inner dildo), LoveJuice (with suit) -> unequip mask & suit
    // Assert BodyResidue > 0, detached MaskResidue > 0, detached SuitResidue > 0; re-equipping restores Mask/Suit residue
}

[Test]
public void WipeAndClean_ClearOnlyTargetedResidueSystem()
{
    // CleanTarget(Body) zeroes BodyResidue while leaving MaskResidue and SuitResidue intact
}
```

- [ ] **Step 2: Run tests to verify failure**

Run: `unity test run --project-path "UnityProject" --mode editmode --filter ResidueManagerTests --format json`
Expected: FAIL.

- [ ] **Step 3: Implement `ResidueManager`, the 3 URP 2D Shader Graphs, `GarmentVisualController`, and `AdultVfxController`**

- `SG_CharacterSkin2D`: `_BlushAmount`, `_CyanosisTint`, `_SweatGloss`, `_BodyResidueTex`, `_WhipMarkTex`, `_PinchCenter`, `_PinchVector`.
- `SG_BDSMGarment2D`: `_BaseColor`, `_UseNativeColor`, `_Glossiness`, `_SheerAlpha`, `_WetDarken`, `_ClipProgress`, `_ZipperOpen`, `_BulgeCenter`, `_BulgeAmp`, `_XRayAlpha`, `_ResidueAmount`.
- `SG_MucusStrand2D` + `AdultVfxController`: procedural quad-strip Bezier mesh anchored between `MouthAnchor`/`NostrilAnchor` and mask interior tip / insertion toy tip, stretching continuously while paused half-off and emitting droplet burst on snap.

- [ ] **Step 4: Run tests & verify zero shader/console errors**

Run `ResidueManagerTests` and check `unity command console status` in the running Editor.
Expected: All tests PASS, `0` shader compile or console errors.

- [ ] **Step 5: Commit**

Run: `git add -A && git commit -m "feat(phase3): add 3-way residue persistence, URP 2D garment/skin/mucus shaders, and VFX controller"`.

---

### Task 9: 2-Layer Dynamic Audio Engine (`AudioRoutingLogic` & `DynamicAudioController`)

**Files:**
- Create: `UnityProject/Assets/_Project/Scripts/Core/Audio/AudioRoutingLogic.cs`
- Create: `UnityProject/Assets/_Project/Scripts/Runtime/Audio/DynamicAudioController.cs`
- Create: `UnityProject/Assets/_Project/Audio/MainAudioMixer.mixer`
- Test: `UnityProject/Assets/_Project/Tests/EditMode/AudioRoutingLogicTests.cs`

**Interfaces:**
- Consumes: `PhysiologySnapshot`, `MaskSystemController`, `EquipmentStateManager`, `MouthVoiceBankType`.
- Produces:
  - `public enum MaskDspPreset { None, LatexMuffle, KigurumiCavityResonance, FemaleMaskMuffle, ZentaiFabricMuffle, TubeRestricted }`
  - `public enum VoiceEventKind { IdleMoan, StimulatedMoan, ScreamImpact, Begging, InsertionGag, AutonomousGag, Climax, RecoveryGasp }`
  - `public readonly struct AudioRoutingState` (`MouthVoiceBankType ActiveVoiceBank`, `MaskDspPreset ActiveDspPreset`, `bool BreathingAudioActive`, `float BreathingRateMultiplier`, `SuitMaterialType ActiveRubMaterial`, `float RubPitch`, `float RubVolume`)
  - `AudioRoutingLogic`: `AudioRoutingState Resolve(in PhysiologySnapshot phys, MaskSystemController mask, EquipmentStateManager equip, float cursorRubSpeed)`, `bool TrySelectVoiceEvent(VoiceEventKind candidate, VoiceEventKind currentPlaying, bool isUnconscious)` (priority ordering: `RecoveryGasp > Climax > ScreamImpact > InsertionGag > Begging > AutonomousGag > StimulatedMoan > IdleMoan`).
  - `DynamicAudioController`: applies `AudioMixer` snapshots cleanly on every state change and plays clips from `MouthVoiceBank` (`Clear`/`Gagged`/`OralFilled`).

- [ ] **Step 1: Write failing tests (including Review Focus #5) in `AudioRoutingLogicTests.cs`**

```csharp
[Test]
public void Resolve_CombinesMouthVoiceBankAndMaskDspIndependently()
{
    // Kigurumi + InnerDildo -> ActiveVoiceBank == OralFilled AND ActiveDspPreset == KigurumiCavityResonance
    // OpenMouth + BallGag -> ActiveVoiceBank == Gagged AND ActiveDspPreset == LatexMuffle
    // Unmasked + EmptyMouth -> ActiveVoiceBank == Clear AND ActiveDspPreset == None
}

[Test]
public void RapidDildoAndMouthApertureToggle_NeverLeavesStuckMuffleOrActiveBreathWhenUnconscious()
{
    // Review Focus #5: Rapidly toggle inner dildo & mouth open/close across frames, then enter Unconscious
    // Assert DSP returns immediately to None when unmasked and BreathingAudioActive == false when Unconscious
}

[Test]
public void VoicePriority_AllowsClimaxAndGagToInterruptIdleMoan_BlocksAllDuringUnconscious()
{
    // Assert Climax interrupts IdleMoan, IdleMoan does NOT interrupt Climax, Unconscious blocks non-RecoveryGasp
}
```

- [ ] **Step 2: Run tests to verify failure**

Run: `unity test run --project-path "UnityProject" --mode editmode --filter AudioRoutingLogicTests --format json`
Expected: FAIL.

- [ ] **Step 3: Implement `AudioRoutingLogic`, `MainAudioMixer.mixer`, and `DynamicAudioController`**

Configure `MainAudioMixer` groups (`Voice`, `Breath`, `SFX_Rub`, `SFX_Toys`, `SFX_Mechanical`) with low-pass/band-pass/reverb snapshots matching `MaskDspPreset`. Sync breathing `AudioSource` pitch/clip selection to `PhysiologySnapshot.BreathingPhaseRad` and `BreathingIntensity`.

- [ ] **Step 4: Run tests & verify console**

Run `AudioRoutingLogicTests` and verify `0` console errors.
Expected: PASS.

- [ ] **Step 5: Commit**

Run: `git add -A && git commit -m "feat(phase3): implement 2-layer MouthVoiceBank x Mask DSP audio engine"`.

---

## Phase 4: All 5 Toy Systems, Under-Suit Placement & Collapsible Play HUD

### Task 10: 5-Category Toy Interaction Engine & `ToyToolController`

**Files:**
- Create: `UnityProject/Assets/_Project/Scripts/Core/Toys/ToyTypes.cs`
- Create: `UnityProject/Assets/_Project/Scripts/Core/Toys/ToyItemData.cs`
- Create: `UnityProject/Assets/_Project/Scripts/Core/Toys/ToyInteractionEngine.cs`
- Create: `UnityProject/Assets/_Project/Scripts/Runtime/Toys/ToyToolController.cs`
- Test: `UnityProject/Assets/_Project/Tests/EditMode/ToyInteractionEngineTests.cs`

**Interfaces:**
- Consumes: `PhysiologySimulation`, `EquipmentStateManager`, `MaskSystemController`, `ResidueManager`.
- Produces:
  - `public enum ToyCategory { BareHand, HandheldVibe, AttachableRotor, Impact, InsertionPiston }`
  - `public enum VibePattern { Continuous, Pulse, Wave }`
  - `public enum AttachmentPoint { BreastLeft, BreastRight, Crotch }`
  - `ToyInteractionEngine`:
    - `void SelectActiveToy(ToyItemData toy)`
    - `float ComputeFrameStimulation(float dt, BodyZone hoveredZone, Vector2 cursorVelocity, bool pointerDown, bool isHoldingBreathCover, bool isPresentingNearEyes, out float eyeAnticipationLevel)`
    - `bool TryAttachRotor(AttachmentPoint point, ToyItemData rotor, float intensity, VibePattern pattern)` (supports all 3 points simultaneously + tracks `IsUnderSuit`)
    - `void SetRotorControl(AttachmentPoint point, float intensity, VibePattern pattern)` / `void SetAllRotorsIntensity(float intensity)`
    - `bool TryStartInsertion(BodyZone targetZone, ToyItemData toy)` (checks `EquipmentStateManager.CanInsertAtCrotch` or mouth openness; auto-retracts on `OnCrotchAccessClosed`)
    - `void UpdateInsertionStroke(float depth01, bool autoPiston, float pistonSpeed)`
    - `void TriggerImpact(BodyZone zone, ToyItemData impactToy)` (applies instant stimulus, breath spike, scream trigger, whip mark event)

- [ ] **Step 1: Write failing tests (including Review Focus #2) in `ToyInteractionEngineTests.cs`**

```csharp
[Test]
public void MultiPointRotors_OperateSimultaneously_AndDetectUnderSuitState()
{
    // Attach rotors to BreastLeft, BreastRight, and Crotch; equip BaseSuit over them
    // Assert all 3 active, contribute summed stimulation, and report IsUnderSuit == true
}

[Test]
public void InsertionToy_RespectsCrotchStyle_AndEjectsWhenSuitBecomesSeamlessSolid()
{
    // Review Focus #2: Succeeds on CondomSheath (closed) and Zipper (open); fails on SeamlessSolid (closed);
    // Active insertion automatically retracts when CrotchStyle switches to SeamlessSolid
}

[Test]
public void PresentingToyNearEyes_TriggersAnticipationOnlyWhenVisionClearOrPeephole()
{
    // VisionState.Peephole + presenting Vibe near eyes -> eyeAnticipationLevel > 0
    // VisionState.Blind + presenting Vibe near eyes -> eyeAnticipationLevel == 0
}

[Test]
public void BareHandHoldOnFaceOrNeck_BlocksAirwayAndRaisesAsphyxiation()
{
    // isHoldingBreathCover == true -> notifies MaskSystemController.SetDirectAirwayBlocked(true)
}
```

- [ ] **Step 2: Run tests to verify failure**

Run: `unity test run --project-path "UnityProject" --mode editmode --filter ToyInteractionEngineTests --format json`
Expected: FAIL.

- [ ] **Step 3: Implement `ToyTypes`, `ToyItemData`, `ToyInteractionEngine`, and `ToyToolController`**

Wire cursor interactions in `ToyToolController`: drag velocity tracking, pinch warp feed to `BodyZoneHitbox`, rotor placement/under-suit shader bulge feed to `GarmentVisualController`, whip mark feed to `AdultVfxController`, insertion depth mask occlusion & stroke drag/auto-piston, and eye-zone toy presentation detector.

- [ ] **Step 4: Run tests & verify console**

Run `ToyInteractionEngineTests` and check `unity command console status`.
Expected: PASS, `0` console errors.

- [ ] **Step 5: Commit**

Run: `git add -A && git commit -m "feat(phase4): implement all 5 toy categories, multi-rotor under-suit support, and eye-zone display"`.

---

### Task 11: Collapsible Play HUD (`GameHudController`) & Full Pose 1 Integration Verification

**Files:**
- Create: `UnityProject/Assets/_Project/Scripts/Runtime/UI/GameHudController.cs`
- Create: `UnityProject/Assets/_Project/Scripts/Runtime/GameBootstrap.cs`
- Modify: `UnityProject/Assets/_Project/Scenes/MainPlayScene.unity`

**Interfaces:**
- Consumes: All Core engines & Runtime controllers from Tasks 2–10.
- Produces: Complete playable `MainPlayScene.unity` with `GameBootstrap` wiring all controllers and collapsible/hideable HUD (`Tab` or button toggle) exposing:
  - Pose selector (4 buttons; Pose 1 active, Poses 2–4 wired in Task 12)
  - Mask & Interior panel (Category/SubType/Variant, Color/Gloss/Alpha, Mouth Aperture Mode & slider, Vision Peephole toggle, Nasal & Mouth interior slots, External/Internal tube routing toggle, Air Valve slider, X-Ray toggle, Mask Lock toggle)
  - Suit & BDSM Gear panel (Material preset Latex/Zentai/etc., Color/Gloss/Sheer, Chest Zipper, CrotchStyle 3-way selector & zipper, Layered slots with 1-click Auto Equip/Unequip buttons)
  - Toy panel (5 categories, Vibe/Piston speed & pattern sliders, per-point + master Rotor controls, Wipe/Clean Body/Mask/Suit buttons)
  - Physiology HUD (Arousal, EdgeTension + EdgeLock toggle, BreathingIntensity, Airflow, Asphyxiation + Revive button, optional Begging Subtitle toggle)
  - Camera preset bar (`Full` / `Face` / `Chest` / `Lower`)

- [ ] **Step 1: Implement `GameBootstrap` and `GameHudController` and wire into `MainPlayScene.unity`**

Ensure UI never blocks direct mouse dragging on garment grab handles, zippers, external tubes, or body hitboxes (check pointer-over-UI properly).

- [ ] **Step 2: Run full EditMode test suite and PlayMode runtime verification**

Run all EditMode tests via `unity test run --project-path "UnityProject" --mode editmode --format json`.
Enter Play Mode via `unity command editor.playmode start --project-path "UnityProject" --caller plugin --skill unity-cli`, verify via `unity command script eval` that:
1. `PhysiologySimulation` advances `Arousal` → `EdgeZone` → `Begging` → `Climax`.
2. Equipping `Kigurumi` + `InnerDildo` + closing valve drives `Asphyxiation` → `Struggling` → `Unconscious` (100%) and opening valve recovers cleanly.
3. Switching `CrotchStyle` across `Zipper` / `CondomSheath` / `SeamlessSolid` updates exposure & insertion rules and preserves `ResidueManager` state on unequip.
Exit Play Mode and check `unity command console status` (`0` errors).

- [ ] **Step 3: Commit**

Run: `git add -A && git commit -m "feat(phase4): add collapsible Play HUD and full Pose 1 playable loop"`.

---

## Phase 5: Remaining 3 Poses & AI Asset Replacement Guide

### Task 12: Remaining 3 Poses (`PoseRigController`) & AI Asset/Voice Replacement Guide

**Files:**
- Create: `UnityProject/Assets/_Project/Scripts/Runtime/Character/PoseRigController.cs`
- Modify: `UnityProject/Assets/_Project/Scripts/Editor/PlaceholderAssetGenerator.cs` (add `ChairSpread`, `StandingRestraint`, `FreeStanding` rig prefabs + `PoseProfileData` assets)
- Create: `UnityProject/Assets/_Project/Tests/EditMode/PoseStatePreservationTests.cs`
- Create: `docs/AI-ASSET-REPLACEMENT-GUIDE.md`

**Interfaces:**
- Consumes: `PoseProfileData`, `BodyBoneDriver`, `GarmentVisualController`, `AdultVfxController`, `CameraRigController`, and all Core state managers.
- Produces:
  - `PoseRigController.SwitchPose(PoseId targetPose)` — swaps active rig prefab, rebinds `BodyBoneDriver` / `GarmentVisualController` / `AdultVfxController` / `CameraRigController`, and preserves 100% of Core state (`PhysiologySimulation`, `EquipmentStateManager`, `MaskSystemController`, `ResidueManager`, `ToyInteractionEngine`).
  - All 4 pose prefabs (`Pose_XFrameRestraint`, `Pose_ChairSpread`, `Pose_StandingRestraint`, `Pose_FreeStanding` with free-arm 2D IK mask-pull targets).
  - `docs/AI-ASSET-REPLACEMENT-GUIDE.md` documenting exact master canvas sizes (`2048x3072`), part-slice layer naming, realistic slender Japanese beauty lighting/proportion prompts/standards, neutral-greyscale tinting vs native color setup, `ScriptableObject` registration steps, and `Clear`/`Gagged`/`OralFilled` AI voice folder conventions.

- [ ] **Step 1: Write failing tests (including Review Focus #4) in `PoseStatePreservationTests.cs`**

```csharp
[Test]
public void SwitchingAcrossAllFourPoses_PreservesPhysiology_Equipment_Residue_AndUpdatesArmRestraintMode()
{
    // Review Focus #4: Build state (Arousal=70, EdgeTension=50, Asphyxiation=80, BaseSuit half-off 0.4,
    // Kigurumi+InnerDildo equipped, Body/Mask/Suit residue > 0, BreastLeft rotor attached)
    // Switch XFrameRestraint -> ChairSpread -> StandingRestraint -> FreeStanding -> XFrameRestraint
    // Assert all numeric state identical, FreeStanding switches armsRestrained == false (ArmMaskPullWeight > 0),
    // and no NaN values appear in ProceduralMotionOutput
}
```

- [ ] **Step 2: Run tests to verify failure**

Run: `unity test run --project-path "UnityProject" --mode editmode --filter PoseStatePreservationTests --format json`
Expected: FAIL.

- [ ] **Step 3: Implement `PoseRigController`, generate the 3 additional pose prefabs, wire into `MainPlayScene.unity`, and write `docs/AI-ASSET-REPLACEMENT-GUIDE.md`**

Verify in `Pose_FreeStanding.prefab` that arm 2D IK targets point smoothly to `MaskEdgeGrabAnchorL/R` during `Struggling` and droop smoothly during `Unconscious`.

- [ ] **Step 4: Run full EditMode test suite, PlayMode 4-pose switch check, and console check**

Run all EditMode tests (`unity test run --project-path "UnityProject" --mode editmode --format json`), verify 4-pose switching in Play Mode via `script eval`, and verify `unity command console status` reports `0` errors.

- [ ] **Step 5: Commit**

Run: `git add -A && git commit -m "feat(phase5): add all 4 selectable poses with state preservation and AI asset replacement guide"`.
