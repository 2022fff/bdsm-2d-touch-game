# Articulation, Facial Rig, Multi-Clip Audio & Japanese UI Upgrade Plan

> **For agentic workers:** Execute via `subagent-driven-development` + `ponytail` (`full` level). Commit each task with `.meta` files and full EditMode test verification (`unity test UnityProject --mode EditMode`).

**Goal:** Upgrade the existing Unity 6 URP 2D project on branch `feat/bdsm-2d-game` with: (1) articulated elbow/knee/wrist/hand/5-finger skeletons with 2-bone 2D IK & realistic finger struggle/clenching/droop, (2) independent articulated facial parts (brows, eyelids, moving eyeballs/pupils, lips/jaw/tongue for oral/fellatio & gagging) plus distinct face flush & face pallor/lip cyanosis, (3) multi-variant state-based breathing & voice clip banks with non-repeating playback, and (4) full Japanese UI localization with Windows OS Japanese font support.

**Base Commit:** `4f19ea0` (64/64 EditMode tests passing)

---

## Upgrade Tasks

### U1: Articulated Elbows, Knees, Hands & 5 Fingers + 2-Bone 2D IK (`ProceduralMotionSolver`, `BodyBoneDriver`, `PlaceholderAssetGenerator`)
- Extend `ProceduralMotionOutput` with `LeftFingerCurl`, `RightFingerCurl`, `FingerSplay`, `ElbowBendHint`, `KneeBendHint`, and per-finger micro-flutter offsets (`FingerClawJitter`).
- Update `PlaceholderAssetGenerator` (all 4 poses) so every arm is `UpperArmL/R -> ElbowL/R -> ForearmL/R -> WristL/R -> HandL/R -> Finger_Thumb/Index/Middle/Ring/Pinky` (5 fingers × 2 hands = 10 articulated finger bones + sprites) and every leg is `ThighL/R -> KneeL/R -> ShinL/R -> AnkleL/R -> FootL/R` (keeping existing `BodyZoneHitbox` zones intact).
- Upgrade `BodyBoneDriver` with analytical 2-bone 2D IK (`SolveTwoBoneIK`) bending elbows/knees naturally toward wrist/ankle IK anchors or `MaskEdgeGrabAnchorL/R` when free arms claw at the mask, clenching fingers during struggle/climax, and opening fingers limply on `Unconscious`.
- EditMode TDD tests verifying 2-bone IK reach, elbow/knee joint articulation across all 4 prefabs, finger curl on struggle vs limp open on `Unconscious`, and zero NaNs.

### U2: Independent Articulated Facial Rig, Eyeball Movement & Face Flush/Pallor (`FacialRigSolver`, `FacialRigController`, `BDSM_CharacterSkin2D.shader`)
- Create `Core/Animation/FacialRigSolver.cs`: continuous `FacialRigOutput` (`BrowHeight`, `BrowAngle`, `EyelidOpen`, `EyeGazeOffset` `[-1..1]`, `PupilScale`, `EyeHighlightAlpha`, `EyeRollUp`, `MouthOpen` `[0..1]`, `MouthWidth` `[-1..1]`, `LipStretch` `[0..1]`, `TongueOut` `[0..1]`, `FaceFlush` `[0..1]`, `FacePallor` `[0..1]`, `LipCyanosis` `[0..1]`), with oral/inner-dildo mouth stretching & lip pursing, automatic blinking (paused on `Unconscious`), toy-gaze tracking, begging camera gaze, climax eye-roll, and optional manual overrides (`FacialManualOverride`).
- Create `Runtime/Character/FacialRigController.cs` driving independent facial child Transforms (`BrowL/R`, `EyeWhiteL/R`, `PupilL/R`, `EyeHighlightL/R`, `EyelidL/R`, `MouthRoot`, `UpperLip`, `LowerLip`, `Jaw`, `Tongue`, `FaceFlushOverlay`) and feeding `_FaceFlushAmount`, `_FacePallorAmount`, `_LipCyanosisAmount` into `BDSM_CharacterSkin2D.shader`.
- Update `PlaceholderAssetGenerator` (all 4 pose prefabs) to build independent facial part children under `Head/FaceBase`, and wire `FacialRigController` into `GameBootstrap` & `PoseRigController` (cleanly clearing refs on `BindRig` across pose switches).
- EditMode TDD tests verifying independent mouth/lip/tongue opening & pursing on oral insertion/fellatio, eyeball gaze tracking toward toy vs begging center vs unconscious dead-eye, distinct face flush (arousal) vs face pallor/lip cyanosis (asphyxiation/fear), and shader compilation.

### U3: Multi-Clip State-Based Breathing & Voice Variation Banks (`AudioRoutingLogic`, `DynamicAudioController`, `PlaceholderAssetGenerator`)
- Add `BreathAudioState` (`Calm`, `Aroused`, `Edge`, `Gasping`, `Struggling`, `RecoveryGasp`) and non-repeating `ClipVariationSelector` in `AudioRoutingLogic.cs`.
- Upgrade `DynamicAudioController.cs` so every `BreathAudioState` holds `AudioClip[]` (3+ distinct variations per state) with crossfade/cycling on breath phase wrap & state transition, and every `(MouthVoiceBankType, VoiceEventKind)` holds multiple `AudioClip[]` variations selected without consecutive repeats.
- Update `PlaceholderAssetGenerator.cs` to generate 3 distinct procedural WAV variations per `BreathAudioState` (18 breath clips) + multi-variant voice clips for `Clear`, `Gagged`, and `OralFilled`, and load them automatically in `DynamicAudioController`.
- EditMode TDD tests verifying state mapping, non-repeating random clip selection across consecutive calls, multi-clip breath bank loading, and clean mute on `Unconscious`.

### U4: Full Japanese UI Localization (`GameHudController`), Facial/Gaze Controls & Doc Updates
- Localize all `GameHudController` labels, buttons, toggles, sliders, meters, enum display names (4 poses, 12 mask subtypes, 5 materials, 3 crotch styles, 5 toys, physiology states, residue labels) into natural Japanese, using `Font.CreateDynamicFontFromOSFont(new[] { "Yu Gothic UI", "Meiryo", "MS Gothic", "Arial" }, 14)` with safe fallback so Japanese renders crisply on Windows.
- Add compact Japanese controls in HUD for manual facial pose/oral adjustment (`口開き`, `口すぼめ`, `舌出し`, `まぶた`, `視線追従ON/OFF`) and live `ほてり / 青ざめ` status display.
- Update `docs/AI-ASSET-REPLACEMENT-GUIDE.md` and `docs/superpowers/specs/2026-12-30-bdsm-2d-touch-game-spec-v2.md` to document all 6 additions accurately.
- EditMode TDD tests asserting Japanese HUD labels & facial manual override wiring, plus full regression pass.
