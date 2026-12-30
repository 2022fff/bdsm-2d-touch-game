using System.Collections.Generic;
using System.Linq;
using BDSMGame.Core.Equipment;
using BDSMGame.Core.Physiology;
using BDSMGame.Core.Residue;
using BDSMGame.Core.Toys;
using BDSMGame.Runtime.Character;
using BDSMGame.Runtime.Equipment;
using BDSMGame.Runtime.Toys;
using NUnit.Framework;
using UnityEngine;

namespace BDSMGame.Tests.EditMode
{
    public class ToyInteractionEngineTests
    {
        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _createdObjects.Count; i++)
            {
                if (_createdObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_createdObjects[i]);
                }
            }
            _createdObjects.Clear();
        }

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            if (obj != null)
            {
                _createdObjects.Add(obj);
            }
            return obj;
        }

        private OutfitItemData MakeSuit(SuitMaterialType material = SuitMaterialType.Latex)
        {
            return Track(OutfitItemData.CreateRuntime(
                "test_suit",
                "Test Suit",
                EquipSlot.BaseSuit,
                material,
                coversChest: true,
                coversCrotch: true));
        }

        private MaskItemData MakeMask(bool defaultPeephole = true, MouthApertureMode mouthMode = MouthApertureMode.Openable)
        {
            return Track(MaskItemData.CreateRuntime(
                "test_mask",
                "Test Mask",
                MaskCategory.LatexMask,
                MaskSubType.LatexSculpted,
                0,
                SuitMaterialType.Latex,
                0.6f,
                false,
                defaultPeephole,
                mouthMode,
                true));
        }

        private ToyItemData MakeToy(
            string id,
            ToyCategory category,
            float baseStimRate = 12f,
            float intimidation = 0.7f,
            float whipMark = 0f)
        {
            return Track(ToyItemData.CreateRuntime(id, id, category, baseStimRate, intimidation, whipMark));
        }

        private BodyZoneHitbox MakeHitbox(BodyZone zone)
        {
            var go = Track(new GameObject($"Hitbox_{zone}"));
            go.AddComponent<BoxCollider2D>();
            var hitbox = go.AddComponent<BodyZoneHitbox>();
            hitbox.Zone = zone;
            return hitbox;
        }

        [Test]
        public void MultiPointRotors_OperateSimultaneously_AndDetectUnderSuitState()
        {
            var equip = new EquipmentStateManager();
            var mask = new MaskSystemController(equip);
            var engine = new ToyInteractionEngine(equip, mask);
            var rotor = MakeToy("rotor_mini", ToyCategory.AttachableRotor, baseStimRate: 10f);

            Assert.That(engine.TryAttachRotor(AttachmentPoint.BreastLeft, rotor, 0.5f, VibePattern.Continuous), Is.True);
            float stimOne = engine.ComputeFrameStimulation(0.1f, 1f, null, Vector2.zero, false, false, false, out _);

            Assert.That(engine.TryAttachRotor(AttachmentPoint.BreastRight, rotor, 0.6f, VibePattern.Continuous), Is.True);
            float stimTwo = engine.ComputeFrameStimulation(0.1f, 1f, null, Vector2.zero, false, false, false, out _);

            Assert.That(engine.TryAttachRotor(AttachmentPoint.Crotch, rotor, 0.8f, VibePattern.Continuous), Is.True);
            float stimThree = engine.ComputeFrameStimulation(0.1f, 1f, null, Vector2.zero, false, false, false, out _);

            Assert.That(stimOne, Is.EqualTo(6.75f).Within(0.01f));
            Assert.That(stimTwo, Is.EqualTo(14.85f).Within(0.01f));
            Assert.That(stimThree, Is.EqualTo(27.65f).Within(0.01f));
            Assert.That(engine.GetAttachedRotor(AttachmentPoint.BreastLeft).IsUnderSuit, Is.False);
            Assert.That(engine.GetAttachedRotor(AttachmentPoint.BreastRight).IsUnderSuit, Is.False);
            Assert.That(engine.GetAttachedRotor(AttachmentPoint.Crotch).IsUnderSuit, Is.False);

            // Equip full suit over all 3 rotors
            var suit = MakeSuit(SuitMaterialType.Latex);
            equip.Equip(EquipSlot.BaseSuit, suit, animate: false);
            equip.SetSuitCrotchStyle(CrotchStyle.SeamlessSolid);

            float stimUnderSuit = engine.ComputeFrameStimulation(0.1f, 1f, null, Vector2.zero, false, false, false, out _);
            Assert.That(stimUnderSuit, Is.EqualTo(27.65f).Within(0.01f));
            Assert.That(engine.GetAttachedRotor(AttachmentPoint.BreastLeft).IsUnderSuit, Is.True);
            Assert.That(engine.GetAttachedRotor(AttachmentPoint.BreastRight).IsUnderSuit, Is.True);
            Assert.That(engine.GetAttachedRotor(AttachmentPoint.Crotch).IsUnderSuit, Is.True);

            float maxIntensity = engine.GetMaxRotorIntensity(out bool anyUnderSuit);
            Assert.That(anyUnderSuit, Is.True);
            Assert.That(maxIntensity, Is.EqualTo(0.8f).Within(0.001f));
        }

        [Test]
        public void InsertionToy_RespectsCrotchStyle_AndEjectsWhenSuitBecomesSeamlessSolid()
        {
            var equip = new EquipmentStateManager();
            var mask = new MaskSystemController(equip);
            var residue = new ResidueManager();
            var engine = new ToyInteractionEngine(equip, mask, residue);

            var suit = MakeSuit(SuitMaterialType.Latex);
            var dildo = MakeToy("dildo_piston", ToyCategory.InsertionPiston, baseStimRate: 15f);

            var retractedZones = new List<BodyZone>();
            engine.OnInsertionRetracted += z => retractedZones.Add(z);

            equip.Equip(EquipSlot.BaseSuit, suit, animate: false);

            // SeamlessSolid closed -> blocked
            equip.SetSuitCrotchStyle(CrotchStyle.SeamlessSolid);
            Assert.That(engine.TryStartInsertion(BodyZone.Crotch, dildo), Is.False);
            Assert.That(engine.ActiveInsertion.IsActive, Is.False);

            // Zipper closed -> blocked
            equip.SetSuitCrotchStyle(CrotchStyle.Zipper);
            equip.SetCrotchZipper(0f, immediate: true);
            Assert.That(engine.TryStartInsertion(BodyZone.Crotch, dildo), Is.False);

            // CondomSheath closed -> succeeds with ThroughCondomSheath == true
            equip.SetSuitCrotchStyle(CrotchStyle.CondomSheath);
            Assert.That(engine.TryStartInsertion(BodyZone.Crotch, dildo), Is.True);
            Assert.That(engine.ActiveInsertion.IsActive, Is.True);
            Assert.That(engine.ActiveInsertion.TargetZone, Is.EqualTo(BodyZone.Crotch));
            Assert.That(engine.ActiveInsertion.ThroughCondomSheath, Is.True);

            engine.UpdateInsertionStroke(0.5f, autoPiston: true, pistonSpeed: 1.5f);
            float sheathStim = engine.ComputeFrameStimulation(0.2f, 0.2f, null, Vector2.zero, false, false, false, out _);
            Assert.That(sheathStim, Is.GreaterThan(0f));

            // Switching to SeamlessSolid auto-retracts and fires OnInsertionRetracted
            equip.SetSuitCrotchStyle(CrotchStyle.SeamlessSolid);
            Assert.That(engine.ActiveInsertion.IsActive, Is.False);
            Assert.That(retractedZones.Count, Is.EqualTo(1));
            Assert.That(retractedZones[0], Is.EqualTo(BodyZone.Crotch));
            Assert.That(residue.GetResidue(ResidueTarget.Body, BodyZone.Crotch, ResidueKind.LoveJuice), Is.GreaterThan(0f));

            // Zipper open -> succeeds directly (ThroughCondomSheath == false)
            equip.SetSuitCrotchStyle(CrotchStyle.Zipper);
            equip.SetCrotchZipper(1f, immediate: true);
            Assert.That(engine.TryStartInsertion(BodyZone.Crotch, dildo), Is.True);
            Assert.That(engine.ActiveInsertion.ThroughCondomSheath, Is.False);

            // Closing zipper auto-retracts and fires OnInsertionRetracted
            equip.SetCrotchZipper(0f, immediate: true);
            Assert.That(engine.ActiveInsertion.IsActive, Is.False);
            Assert.That(retractedZones.Count, Is.EqualTo(2));
            Assert.That(retractedZones[1], Is.EqualTo(BodyZone.Crotch));

            // Non-insertable zone rejected
            Assert.That(engine.TryStartInsertion(BodyZone.Torso, dildo), Is.False);
        }

        [Test]
        public void PresentingToyNearEyes_TriggersAnticipationOnlyWhenVisionClearOrPeephole()
        {
            var equip = new EquipmentStateManager();
            var mask = new MaskSystemController(equip);
            var engine = new ToyInteractionEngine(equip, mask);

            var vibe = MakeToy("vibe_wand", ToyCategory.HandheldVibe, baseStimRate: 14f, intimidation: 0.75f);
            var hand = MakeToy("hand", ToyCategory.BareHand, baseStimRate: 8f, intimidation: 0.5f);

            // Clear vision + Vibe -> anticipation > 0
            engine.SelectActiveToy(vibe);
            engine.ComputeFrameStimulation(0.1f, 0f, BodyZone.Eyes, Vector2.zero, false, false, isPresentingNearEyes: true, out float clearAnticipation);
            Assert.That(clearAnticipation, Is.EqualTo(0.75f).Within(0.001f));

            // Peephole vision + Vibe -> anticipation > 0
            var hood = MakeMask(defaultPeephole: true);
            mask.EquipMask(hood, animate: false);
            Assert.That(mask.ComputeVisionState(), Is.EqualTo(VisionState.Peephole));
            engine.ComputeFrameStimulation(0.1f, 0f, BodyZone.Eyes, Vector2.zero, false, false, isPresentingNearEyes: true, out float peepholeAnticipation);
            Assert.That(peepholeAnticipation, Is.EqualTo(0.75f).Within(0.001f));

            // Blind vision + Vibe -> 0
            mask.SetVisionPeepholeEnabled(false);
            Assert.That(mask.ComputeVisionState(), Is.EqualTo(VisionState.Blind));
            engine.ComputeFrameStimulation(0.1f, 0f, BodyZone.Eyes, Vector2.zero, false, false, isPresentingNearEyes: true, out float blindAnticipation);
            Assert.That(blindAnticipation, Is.EqualTo(0f));

            // BareHand never triggers toy intimidation anticipation even when Clear
            mask.UnequipMask(animate: false);
            engine.SelectActiveToy(hand);
            engine.ComputeFrameStimulation(0.1f, 0f, BodyZone.Eyes, Vector2.zero, false, false, isPresentingNearEyes: true, out float handAnticipation);
            Assert.That(handAnticipation, Is.EqualTo(0f));
        }

        [Test]
        public void BareHandHoldOnFaceOrNeck_BlocksAirwayAndReleasesCleanly()
        {
            var equip = new EquipmentStateManager();
            var mask = new MaskSystemController(equip);
            var engine = new ToyInteractionEngine(equip, mask);
            var hand = MakeToy("hand", ToyCategory.BareHand, baseStimRate: 8f);
            engine.SelectActiveToy(hand);

            Assert.That(mask.DirectAirwayBlocked, Is.False);

            engine.ComputeFrameStimulation(0.1f, 0f, BodyZone.Face, Vector2.zero, true, isHoldingBreathCover: true, isPresentingNearEyes: false, out _);
            Assert.That(engine.IsHoldingBreathCover, Is.True);
            Assert.That(mask.DirectAirwayBlocked, Is.True);
            Assert.That(mask.ComputeAirflowCapacity(), Is.EqualTo(0f));

            engine.ComputeFrameStimulation(0.1f, 0.1f, BodyZone.Face, Vector2.zero, false, isHoldingBreathCover: false, isPresentingNearEyes: false, out _);
            Assert.That(engine.IsHoldingBreathCover, Is.False);
            Assert.That(mask.DirectAirwayBlocked, Is.False);
            Assert.That(mask.ComputeAirflowCapacity(), Is.GreaterThan(0f));
        }

        [Test]
        public void TriggerImpact_ComputesExposureScaledStimulusAndFiresWhipMarkEvent()
        {
            var equip = new EquipmentStateManager();
            var mask = new MaskSystemController(equip);
            var engine = new ToyInteractionEngine(equip, mask);
            var crop = MakeToy("whip_crop", ToyCategory.Impact, baseStimRate: 20f, intimidation: 0.85f, whipMark: 0.6f);

            BodyZone? eventZone = null;
            float eventMark = 0f;
            engine.OnImpactTriggered += (zone, mark) =>
            {
                eventZone = zone;
                eventMark = mark;
            };

            // Bare torso -> 1.0x exposure * 0.8x Torso zone sensitivity
            float bareStim = engine.TriggerImpact(BodyZone.Torso, crop);
            Assert.That(bareStim, Is.EqualTo(20f * 0.8f).Within(0.01f));
            Assert.That(eventZone, Is.EqualTo(BodyZone.Torso));
            Assert.That(eventMark, Is.EqualTo(0.6f).Within(0.01f));

            // LatexCovered torso -> 0.72x exposure * 0.8x Torso zone sensitivity
            var suit = MakeSuit(SuitMaterialType.Latex);
            equip.Equip(EquipSlot.BaseSuit, suit, animate: false);
            float latexStim = engine.TriggerImpact(BodyZone.Torso, crop);
            Assert.That(latexStim, Is.EqualTo(20f * 0.72f * 0.8f).Within(0.01f));
            Assert.That(eventMark, Is.EqualTo(0.6f * 0.72f).Within(0.01f));
        }

        [Test]
        public void ZoneHitPriority_PrefersEyesAndMouthOverHead()
        {
            var head = MakeHitbox(BodyZone.Head);
            var face = MakeHitbox(BodyZone.Face);
            var mouth = MakeHitbox(BodyZone.Mouth);
            var eyes = MakeHitbox(BodyZone.Eyes);

            Assert.That(ToyToolController.SelectHighestPriorityHitbox(new[] { head, eyes }), Is.EqualTo(eyes));
            Assert.That(ToyToolController.SelectHighestPriorityHitbox(new[] { head, mouth }), Is.EqualTo(mouth));
            Assert.That(ToyToolController.SelectHighestPriorityHitbox(new[] { head, face }), Is.EqualTo(face));
            Assert.That(ToyToolController.SelectHighestPriorityHitbox(new[] { head, face, mouth, eyes }), Is.EqualTo(eyes));
            Assert.That(ToyToolController.SelectHighestPriorityHitbox(new[] { head, face, mouth }), Is.EqualTo(mouth));
        }

        [Test]
        public void BodyZoneSensitivity_CrotchAndChestStimulateFasterThanLimbs()
        {
            Assert.That(ToyInteractionEngine.GetZoneSensitivity(BodyZone.Crotch), Is.EqualTo(1.6f).Within(0.001f));
            Assert.That(ToyInteractionEngine.GetZoneSensitivity(BodyZone.ChestLeft), Is.EqualTo(1.35f).Within(0.001f));
            Assert.That(ToyInteractionEngine.GetZoneSensitivity(BodyZone.ChestRight), Is.EqualTo(1.35f).Within(0.001f));
            Assert.That(ToyInteractionEngine.GetZoneSensitivity(BodyZone.Mouth), Is.EqualTo(1.1f).Within(0.001f));
            Assert.That(ToyInteractionEngine.GetZoneSensitivity(BodyZone.Neck), Is.EqualTo(1.1f).Within(0.001f));
            Assert.That(ToyInteractionEngine.GetZoneSensitivity(BodyZone.Torso), Is.EqualTo(0.8f).Within(0.001f));
            Assert.That(ToyInteractionEngine.GetZoneSensitivity(BodyZone.Face), Is.EqualTo(0.7f).Within(0.001f));
            Assert.That(ToyInteractionEngine.GetZoneSensitivity(BodyZone.LegLeft), Is.EqualTo(0.45f).Within(0.001f));
            Assert.That(ToyInteractionEngine.GetZoneSensitivity(BodyZone.ArmRight), Is.EqualTo(0.45f).Within(0.001f));

            var equip = new EquipmentStateManager();
            var mask = new MaskSystemController(equip);
            var engine = new ToyInteractionEngine(equip, mask);
            var vibe = MakeToy("vibe_sens", ToyCategory.HandheldVibe, baseStimRate: 10f);
            engine.SelectActiveToy(vibe);
            engine.HandheldIntensity = 1f;
            engine.HandheldPattern = VibePattern.Continuous;

            float crotchStim = engine.ComputeFrameStimulation(0.1f, 0f, BodyZone.Crotch, Vector2.zero, true, false, false, out _);
            float chestStim = engine.ComputeFrameStimulation(0.1f, 0.1f, BodyZone.ChestLeft, Vector2.zero, true, false, false, out _);
            float legStim = engine.ComputeFrameStimulation(0.1f, 0.2f, BodyZone.LegLeft, Vector2.zero, true, false, false, out _);

            Assert.That(crotchStim, Is.GreaterThan(chestStim));
            Assert.That(chestStim, Is.GreaterThan(legStim));
            Assert.That(crotchStim / legStim, Is.EqualTo(1.6f / 0.45f).Within(0.01f));
        }

        [Test]
        public void BlindfoldedFreshTouch_FiresOnBlindStartle()
        {
            var equip = new EquipmentStateManager();
            var mask = new MaskSystemController(equip);
            var engine = new ToyInteractionEngine(equip, mask);
            var hand = MakeToy("hand_startle", ToyCategory.BareHand, baseStimRate: 8f);
            engine.SelectActiveToy(hand);

            var startleZones = new List<BodyZone>();
            engine.OnBlindStartle += z => startleZones.Add(z);

            // Clear vision -> no startle
            engine.ComputeFrameStimulation(0.1f, 0f, BodyZone.Torso, Vector2.zero, true, false, false, out _);
            Assert.That(startleZones.Count, Is.EqualTo(0));

            // Equip blindfold mask (Blind vision)
            var blindMask = MakeMask(defaultPeephole: false);
            mask.EquipMask(blindMask, animate: false);
            Assert.That(mask.ComputeVisionState(), Is.EqualTo(VisionState.Blind));

            // Release touch for < 1.5s -> should NOT startle yet
            engine.ComputeFrameStimulation(0.5f, 0.5f, null, Vector2.zero, false, false, false, out _);
            engine.ComputeFrameStimulation(0.1f, 0.6f, BodyZone.ChestLeft, Vector2.zero, true, false, false, out _);
            Assert.That(startleZones.Count, Is.EqualTo(0));

            // Release touch for >= 1.5s -> fresh touch fires OnBlindStartle once
            engine.ComputeFrameStimulation(1.6f, 2.2f, null, Vector2.zero, false, false, false, out _);
            engine.ComputeFrameStimulation(0.1f, 2.3f, BodyZone.Waist, Vector2.zero, true, false, false, out _);
            Assert.That(startleZones.Count, Is.EqualTo(1));
            Assert.That(startleZones[0], Is.EqualTo(BodyZone.Waist));

            // Holding touch on next frame does NOT re-fire
            engine.ComputeFrameStimulation(0.1f, 2.4f, BodyZone.Waist, Vector2.zero, true, false, false, out _);
            Assert.That(startleZones.Count, Is.EqualTo(1));
        }

        [Test]
        public void ManualInsertionDrag_OverridesAutoPistonWhileDragging_AndResumesOnRelease()
        {
            var equip = new EquipmentStateManager();
            var mask = new MaskSystemController(equip);
            var engine = new ToyInteractionEngine(equip, mask);
            var piston = MakeToy("piston_manual", ToyCategory.InsertionPiston, baseStimRate: 15f);

            Assert.That(engine.TryStartInsertion(BodyZone.Crotch, piston), Is.True);
            engine.UpdateInsertionStroke(0.85f, autoPiston: true, pistonSpeed: 1.5f);

            // While manually dragging, AutoPistonEnabled does not overwrite manual depth
            float dragStim = engine.ComputeFrameStimulation(
                0.2f, 0.2f, BodyZone.Crotch, Vector2.zero, true, false, false, out _, isManualInsertionDragActive: true);
            Assert.That(dragStim, Is.GreaterThan(0f));
            Assert.That(engine.ActiveInsertion.Depth01, Is.EqualTo(0.85f).Within(0.0001f));

            // After release, auto-piston resumes from the current phase
            engine.ComputeFrameStimulation(
                0.2f, 0.4f, BodyZone.Crotch, Vector2.zero, false, false, false, out _, isManualInsertionDragActive: false);
            Assert.That(engine.ActiveInsertion.Depth01, Is.Not.EqualTo(0.85f).Within(0.01f));
        }

        [Test]
        public void BreathCoverTool_LeftHoldOnFaceBlocksAirway_AndReleasesCleanly()
        {
            ToyItemData[] catalog = ToyItemData.CreateDefaultCatalog();
            Assert.That(catalog.Length, Is.EqualTo(7));
            foreach (ToyItemData item in catalog)
            {
                Track(item);
            }

            ToyItemData breathCover = catalog.FirstOrDefault(t => t.Category == ToyCategory.BreathCover);
            Assert.That(breathCover, Is.Not.Null);
            Assert.That(breathCover.ToyId, Is.EqualTo("breath_cover"));

            var equip = new EquipmentStateManager();
            var mask = new MaskSystemController(equip);
            var engine = new ToyInteractionEngine(equip, mask);
            engine.SelectActiveToy(breathCover);

            // Holding on non-airway zone does NOT block airway
            engine.ComputeFrameStimulation(0.1f, 0f, BodyZone.Torso, Vector2.zero, true, false, false, out _);
            Assert.That(mask.DirectAirwayBlocked, Is.False);
            Assert.That(engine.IsHoldingBreathCover, Is.False);

            // Holding left button on Face blocks airway
            engine.ComputeFrameStimulation(0.1f, 0.1f, BodyZone.Face, Vector2.zero, true, false, false, out _);
            Assert.That(engine.IsHoldingBreathCover, Is.True);
            Assert.That(mask.DirectAirwayBlocked, Is.True);
            Assert.That(mask.ComputeAirflowCapacity(), Is.EqualTo(0f));

            // Releasing restores airway cleanly
            engine.ComputeFrameStimulation(0.1f, 0.2f, BodyZone.Face, Vector2.zero, false, false, false, out _);
            Assert.That(engine.IsHoldingBreathCover, Is.False);
            Assert.That(mask.DirectAirwayBlocked, Is.False);
            Assert.That(mask.ComputeAirflowCapacity(), Is.GreaterThan(0f));

            // Mouth and Neck also block airway
            engine.ComputeFrameStimulation(0.1f, 0.3f, BodyZone.Mouth, Vector2.zero, true, false, false, out _);
            Assert.That(mask.DirectAirwayBlocked, Is.True);
            engine.ComputeFrameStimulation(0.1f, 0.4f, BodyZone.Neck, Vector2.zero, true, false, false, out _);
            Assert.That(mask.DirectAirwayBlocked, Is.True);
        }

        [Test]
        public void TowelWipeTool_DraggingOverZoneWipesBodyMaskAndSuitResidue()
        {
            ToyItemData[] catalog = ToyItemData.CreateDefaultCatalog();
            foreach (ToyItemData item in catalog)
            {
                Track(item);
            }

            ToyItemData towel = catalog.FirstOrDefault(t => t.Category == ToyCategory.TowelWipe);
            Assert.That(towel, Is.Not.Null);
            Assert.That(towel.ToyId, Is.EqualTo("towel_wipe"));

            var equip = new EquipmentStateManager();
            var mask = new MaskSystemController(equip);
            var residue = new ResidueManager();
            var engine = new ToyInteractionEngine(equip, mask, residue);

            var suit = MakeSuit(SuitMaterialType.Latex);
            var hood = MakeMask(defaultPeephole: true);
            equip.Equip(EquipSlot.BaseSuit, suit, animate: false);
            mask.EquipMask(hood, animate: false);

            residue.Accumulate(BodyZone.Face, ResidueKind.Sweat, 0.5f, equip, mask);
            residue.Accumulate(BodyZone.Crotch, ResidueKind.LoveJuice, 0.6f, equip, mask);

            float initialBodyFace = residue.GetResidue(ResidueTarget.Body, BodyZone.Face, ResidueKind.Sweat);
            float initialMaskFace = residue.GetResidue(ResidueTarget.Mask, BodyZone.Face, ResidueKind.Sweat, hood.ItemId);
            float initialBodyCrotch = residue.GetResidue(ResidueTarget.Body, BodyZone.Crotch, ResidueKind.LoveJuice);
            float initialSuitCrotch = residue.GetResidue(ResidueTarget.Suit, BodyZone.Crotch, ResidueKind.LoveJuice, suit.ItemId);

            engine.SelectActiveToy(towel);

            // Pointer up does NOT wipe
            engine.ComputeFrameStimulation(0.2f, 0f, BodyZone.Face, new Vector2(2f, 0f), false, false, false, out _);
            Assert.That(residue.GetResidue(ResidueTarget.Body, BodyZone.Face, ResidueKind.Sweat), Is.EqualTo(initialBodyFace));
            Assert.That(residue.GetResidue(ResidueTarget.Mask, BodyZone.Face, ResidueKind.Sweat, hood.ItemId), Is.EqualTo(initialMaskFace));

            // Dragging over Face wipes Body + Mask residue on Face (leaves Crotch Suit untouched)
            float stimFace = engine.ComputeFrameStimulation(0.2f, 0.2f, BodyZone.Face, new Vector2(2f, 0f), true, false, false, out _);
            float expectedWipe = 0.2f * (0.25f + 2f * 0.35f);
            Assert.That(stimFace, Is.EqualTo(0f));
            Assert.That(residue.GetResidue(ResidueTarget.Body, BodyZone.Face, ResidueKind.Sweat), Is.EqualTo(initialBodyFace - expectedWipe).Within(0.001f));
            Assert.That(residue.GetResidue(ResidueTarget.Mask, BodyZone.Face, ResidueKind.Sweat, hood.ItemId), Is.EqualTo(initialMaskFace - expectedWipe).Within(0.001f));
            Assert.That(residue.GetResidue(ResidueTarget.Suit, BodyZone.Crotch, ResidueKind.LoveJuice, suit.ItemId), Is.EqualTo(initialSuitCrotch));

            // Dragging over Crotch wipes Body + Suit residue on Crotch
            engine.ComputeFrameStimulation(0.2f, 0.4f, BodyZone.Crotch, new Vector2(0f, 1f), true, false, false, out _);
            float expectedCrotchWipe = 0.2f * (0.25f + 1f * 0.35f);
            Assert.That(residue.GetResidue(ResidueTarget.Body, BodyZone.Crotch, ResidueKind.LoveJuice), Is.EqualTo(initialBodyCrotch - expectedCrotchWipe).Within(0.001f));
            Assert.That(residue.GetResidue(ResidueTarget.Suit, BodyZone.Crotch, ResidueKind.LoveJuice, suit.ItemId), Is.EqualTo(initialSuitCrotch - expectedCrotchWipe).Within(0.001f));
        }

        [Test]
        public void DirectOnCharacterDrag_ScrubsMaskHalfOff_ChestAndCrotchZippers_AndPinchesExternalTube()
        {
            var rigRoot = Track(new GameObject("DirectDragRig"));
            var head = new GameObject("Head");
            head.transform.SetParent(rigRoot.transform, false);
            head.transform.position = new Vector3(0f, 2.9f, 0f);

            var nostrilAnchor = new GameObject("NostrilAnchor");
            nostrilAnchor.transform.SetParent(head.transform, false);
            nostrilAnchor.transform.localPosition = new Vector3(0f, -0.06f, 0f);

            var grabL = new GameObject("MaskEdgeGrabAnchorL");
            grabL.transform.SetParent(head.transform, false);
            grabL.transform.localPosition = new Vector3(-0.32f, -0.18f, 0f);

            var grabR = new GameObject("MaskEdgeGrabAnchorR");
            grabR.transform.SetParent(head.transform, false);
            grabR.transform.localPosition = new Vector3(0.32f, -0.18f, 0f);

            var nasalTubeGo = new GameObject("ExternalNasalTube");
            nasalTubeGo.transform.SetParent(head.transform, false);
            var nasalLr = nasalTubeGo.AddComponent<LineRenderer>();
            nasalLr.useWorldSpace = true;

            var maskOverlayGo = new GameObject("MaskOverlay");
            maskOverlayGo.transform.SetParent(head.transform, false);
            maskOverlayGo.AddComponent<SpriteRenderer>();

            var torso = new GameObject("Torso");
            torso.transform.SetParent(rigRoot.transform, false);
            torso.transform.position = new Vector3(0f, 1.15f, 0f);
            var chestAnchor = new GameObject("ChestAnchor");
            chestAnchor.transform.SetParent(torso.transform, false);
            chestAnchor.transform.localPosition = new Vector3(0f, 0.22f, 0f);

            var suitOverlayGo = new GameObject("SuitOverlay");
            suitOverlayGo.transform.SetParent(rigRoot.transform, false);
            suitOverlayGo.AddComponent<SpriteRenderer>();

            var crotch = new GameObject("Crotch");
            crotch.transform.SetParent(rigRoot.transform, false);
            crotch.transform.position = new Vector3(0f, -0.60f, 0f);
            var crotchAnchor = new GameObject("CrotchAnchor");
            crotchAnchor.transform.SetParent(crotch.transform, false);
            crotchAnchor.transform.localPosition = new Vector3(0f, -0.08f, 0f);

            var garment = rigRoot.AddComponent<GarmentVisualController>();
            garment.BindRig(rigRoot.transform);

            var equip = new EquipmentStateManager();
            var mask = new MaskSystemController(equip);
            var engine = new ToyInteractionEngine(equip, mask);
            var tool = rigRoot.AddComponent<ToyToolController>();
            tool.ExternalTickDriven = true;
            tool.Initialize(engine, garmentOverride: garment);

            var suit = MakeSuit(SuitMaterialType.Latex);
            var hood = MakeMask(defaultPeephole: true);
            equip.Equip(EquipSlot.BaseSuit, suit, animate: false);
            equip.SetSuitCrotchStyle(CrotchStyle.Zipper);
            mask.SetInteriorNasal(MaskNasalAttachment.NasalBreathingTube, TubeRoutingMode.External);
            mask.EquipMask(hood, animate: false);
            garment.ApplyVisuals(0.016f, equip, mask, null);

            // 1. External tube pinch
            Vector2 tubePoint = nasalLr.GetPosition(nasalLr.positionCount / 2);
            Assert.That(garment.IsPointNearExternalTube(tubePoint, 0.28f), Is.True);
            Assert.That(tool.TryBeginDirectDrag(tubePoint), Is.EqualTo(DirectDragKind.ExternalTube));
            Assert.That(tool.ActiveDirectDrag, Is.EqualTo(DirectDragKind.ExternalTube));
            Assert.That(mask.DirectAirwayBlocked, Is.True);
            Assert.That(garment.IsTubePinched, Is.True);

            tool.UpdateDirectDrag(new Vector2(0.05f, 0.05f));
            Assert.That(mask.DirectAirwayBlocked, Is.True);

            tool.EndDirectDrag();
            Assert.That(tool.ActiveDirectDrag, Is.EqualTo(DirectDragKind.None));
            Assert.That(mask.DirectAirwayBlocked, Is.False);
            Assert.That(garment.IsTubePinched, Is.False);

            // 2. Mask rim vertical half-off drag (drag UP peels mask off 0 -> 1, activating mucus strand)
            Vector2 maskRimPos = garment.GetMaskRimHandleWorldPos();
            Assert.That(tool.TryBeginDirectDrag(maskRimPos), Is.EqualTo(DirectDragKind.MaskRim));
            tool.UpdateDirectDrag(new Vector2(0f, 0.6f));
            Assert.That(equip.GetSlot(EquipSlot.HoodMask).Progress, Is.GreaterThan(0.3f));
            Assert.That(mask.IsMucusStrandActive, Is.True);
            float heldMaskProgress = equip.GetSlot(EquipSlot.HoodMask).Progress;
            tool.EndDirectDrag();
            Assert.That(tool.ActiveDirectDrag, Is.EqualTo(DirectDragKind.None));
            Assert.That(equip.GetSlot(EquipSlot.HoodMask).Progress, Is.EqualTo(heldMaskProgress).Within(0.001f));

            // 3. Chest zipper vertical drag (drag DOWN opens 0 -> 1)
            Vector2 chestPos = garment.GetChestZipperHandleWorldPos();
            Assert.That(tool.TryBeginDirectDrag(chestPos), Is.EqualTo(DirectDragKind.ChestZipper));
            tool.UpdateDirectDrag(new Vector2(0f, -0.7f));
            Assert.That(equip.ChestZipperOpen, Is.GreaterThan(0.5f));
            float heldChestZip = equip.ChestZipperOpen;
            tool.EndDirectDrag();
            Assert.That(equip.ChestZipperOpen, Is.EqualTo(heldChestZip).Within(0.001f));

            // 4. Crotch zipper vertical drag (drag DOWN opens 0 -> 1; blocked when SeamlessSolid)
            Vector2 crotchPos = garment.GetCrotchZipperHandleWorldPos();
            Assert.That(tool.TryBeginDirectDrag(crotchPos), Is.EqualTo(DirectDragKind.CrotchZipper));
            tool.UpdateDirectDrag(new Vector2(0f, -0.8f));
            Assert.That(equip.CrotchZipperOpen, Is.GreaterThan(0.5f));
            tool.EndDirectDrag();

            equip.SetSuitCrotchStyle(CrotchStyle.SeamlessSolid);
            Assert.That(tool.TryBeginDirectDrag(crotchPos), Is.EqualTo(DirectDragKind.None));
        }
    }
}
