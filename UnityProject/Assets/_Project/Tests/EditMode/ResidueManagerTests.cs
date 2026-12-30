using System.Collections.Generic;
using BDSMGame.Core.Equipment;
using BDSMGame.Core.Physiology;
using BDSMGame.Core.Residue;
using BDSMGame.Runtime.VFX;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BDSMGame.Tests.EditMode
{
    public class ResidueManagerTests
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

        private MaskItemData CreateMask(string id, SuitMaterialType material = SuitMaterialType.Latex)
        {
            var mask = MaskItemData.CreateRuntime(
                id,
                id,
                MaskCategory.LatexMask,
                MaskSubType.LatexAirtightValve,
                0,
                material,
                baseAirflow: 0.7f,
                fixedExpression: false,
                defaultPeephole: false,
                defaultMouthMode: MouthApertureMode.FixedClosed,
                hasAirValve: true);
            _createdObjects.Add(mask);
            return mask;
        }

        private OutfitItemData CreateSuit(string id, SuitMaterialType material = SuitMaterialType.Latex)
        {
            var suit = OutfitItemData.CreateRuntime(
                id,
                id,
                EquipSlot.BaseSuit,
                material,
                coversChest: true,
                coversCrotch: true);
            _createdObjects.Add(suit);
            return suit;
        }

        [Test]
        public void UnequippingMaskAndSuit_RetainsResidueOnBody_Mask_AndSuitIndependently()
        {
            var equip = new EquipmentStateManager();
            var masks = new MaskSystemController(equip);
            var residue = new ResidueManager();

            var maskA = CreateMask("mask_A");
            var maskB = CreateMask("mask_B");
            var suitA = CreateSuit("suit_A");
            var suitB = CreateSuit("suit_B");

            masks.SetInteriorMouth(MaskMouthInteriorAttachment.InnerDildo, TubeRoutingMode.External);
            masks.EquipMask(maskA, animate: false);
            equip.SetSuitMaterial(SuitMaterialType.Latex);
            equip.Equip(EquipSlot.BaseSuit, suitA, animate: false);

            residue.Accumulate(BodyZone.Face, ResidueKind.Sweat, 0.25f, equip, masks);
            residue.Accumulate(BodyZone.Mouth, ResidueKind.Mucus, 0.40f, equip, masks);
            residue.Accumulate(BodyZone.Crotch, ResidueKind.LoveJuice, 0.50f, equip, masks);
            residue.Accumulate(BodyZone.Torso, ResidueKind.Sweat, 0.20f, equip, masks);

            // Airtight Latex sweat trap boosts body sweat above raw amount
            Assert.That(residue.GetResidue(ResidueTarget.Body, BodyZone.Face, ResidueKind.Sweat), Is.GreaterThan(0.25f));
            Assert.That(residue.GetResidue(ResidueTarget.Body, BodyZone.Torso, ResidueKind.Sweat), Is.GreaterThan(0.20f));

            // Unequip both maskA and suitA
            masks.UnequipMask(animate: false);
            equip.Unequip(EquipSlot.BaseSuit, animate: false);

            // All 3 persistence layers remain > 0 after unequip
            Assert.That(residue.GetResidue(ResidueTarget.Body, BodyZone.Face, ResidueKind.Sweat), Is.GreaterThan(0f));
            Assert.That(residue.GetResidue(ResidueTarget.Body, BodyZone.Mouth, ResidueKind.Mucus), Is.GreaterThan(0f));
            Assert.That(residue.GetResidue(ResidueTarget.Body, BodyZone.Crotch, ResidueKind.LoveJuice), Is.GreaterThan(0f));

            Assert.That(residue.GetResidue(ResidueTarget.Mask, BodyZone.Face, ResidueKind.Sweat), Is.GreaterThan(0f));
            Assert.That(residue.GetResidue(ResidueTarget.Mask, BodyZone.Mouth, ResidueKind.Mucus, maskA.ItemId), Is.GreaterThan(0f));

            Assert.That(residue.GetResidue(ResidueTarget.Suit, BodyZone.Crotch, ResidueKind.LoveJuice), Is.GreaterThan(0f));
            Assert.That(residue.GetResidue(ResidueTarget.Suit, BodyZone.Torso, ResidueKind.Sweat, suitA.ItemId), Is.GreaterThan(0f));

            // Equipping different mask/suit starts clean at 0
            masks.EquipMask(maskB, animate: false);
            equip.Equip(EquipSlot.BaseSuit, suitB, animate: false);
            Assert.That(residue.GetResidue(ResidueTarget.Mask, BodyZone.Mouth, ResidueKind.Mucus, maskB.ItemId), Is.EqualTo(0f).Within(0.0001f));
            Assert.That(residue.GetResidue(ResidueTarget.Suit, BodyZone.Crotch, ResidueKind.LoveJuice, suitB.ItemId), Is.EqualTo(0f).Within(0.0001f));

            // Re-equipping maskA and suitA restores their original residue
            masks.EquipMask(maskA, animate: false);
            equip.Equip(EquipSlot.BaseSuit, suitA, animate: false);
            Assert.That(residue.GetResidue(ResidueTarget.Mask, BodyZone.Mouth, ResidueKind.Mucus, maskA.ItemId), Is.EqualTo(0.40f).Within(0.0001f));
            Assert.That(residue.GetResidue(ResidueTarget.Suit, BodyZone.Crotch, ResidueKind.LoveJuice, suitA.ItemId), Is.EqualTo(0.50f).Within(0.0001f));
        }

        [Test]
        public void MaskDetachMucus_TransfersResidueToBodyAndMask()
        {
            var equip = new EquipmentStateManager();
            var masks = new MaskSystemController(equip);
            var residue = new ResidueManager();

            var mask = CreateMask("mask_dildo");
            masks.SetInteriorMouth(MaskMouthInteriorAttachment.InnerDildo, TubeRoutingMode.InternalOnly);
            masks.EquipMask(mask, animate: false);

            residue.DepositMaskDetachMucus(masks, 0.45f);

            Assert.That(residue.GetResidue(ResidueTarget.Body, BodyZone.Mouth, ResidueKind.Mucus), Is.GreaterThan(0f));
            Assert.That(residue.GetResidue(ResidueTarget.Body, BodyZone.Face, ResidueKind.Mucus), Is.GreaterThan(0f));
            Assert.That(residue.GetResidue(ResidueTarget.Mask, BodyZone.Mouth, ResidueKind.Mucus, mask.ItemId), Is.GreaterThan(0f));
            Assert.That(residue.GetResidue(ResidueTarget.Mask, BodyZone.Face, ResidueKind.Mucus, mask.ItemId), Is.GreaterThan(0f));
            Assert.That(residue.GetTotalResidue(ResidueTarget.Mask, ResidueKind.Mucus, mask.ItemId), Is.GreaterThan(0f));
        }

        [Test]
        public void WipeAndClean_ClearOnlyTargetedResidueSystem()
        {
            var equip = new EquipmentStateManager();
            var masks = new MaskSystemController(equip);
            var residue = new ResidueManager();

            var mask = CreateMask("mask_clean");
            var suit = CreateSuit("suit_clean");
            masks.EquipMask(mask, animate: false);
            equip.Equip(EquipSlot.BaseSuit, suit, animate: false);

            residue.Accumulate(BodyZone.Mouth, ResidueKind.Mucus, 0.60f, equip, masks);
            residue.Accumulate(BodyZone.Crotch, ResidueKind.LoveJuice, 0.70f, equip, masks);

            // Partial wipe on Body Mouth reduces Body Mouth only
            residue.WipeZone(ResidueTarget.Body, BodyZone.Mouth, 0.25f);
            Assert.That(residue.GetResidue(ResidueTarget.Body, BodyZone.Mouth, ResidueKind.Mucus), Is.EqualTo(0.35f).Within(0.0001f));
            Assert.That(residue.GetResidue(ResidueTarget.Mask, BodyZone.Mouth, ResidueKind.Mucus, mask.ItemId), Is.EqualTo(0.60f).Within(0.0001f));

            // CleanTarget(Body) zeros Body while leaving Mask and Suit intact
            residue.CleanTarget(ResidueTarget.Body);
            Assert.That(residue.GetTotalResidue(ResidueTarget.Body, ResidueKind.Mucus), Is.EqualTo(0f).Within(0.0001f));
            Assert.That(residue.GetTotalResidue(ResidueTarget.Body, ResidueKind.LoveJuice), Is.EqualTo(0f).Within(0.0001f));
            Assert.That(residue.GetResidue(ResidueTarget.Mask, BodyZone.Mouth, ResidueKind.Mucus, mask.ItemId), Is.EqualTo(0.60f).Within(0.0001f));
            Assert.That(residue.GetResidue(ResidueTarget.Suit, BodyZone.Crotch, ResidueKind.LoveJuice, suit.ItemId), Is.EqualTo(0.70f).Within(0.0001f));

            // CleanTarget(Mask) zeros Mask while leaving Suit intact
            residue.CleanTarget(ResidueTarget.Mask, mask.ItemId);
            Assert.That(residue.GetTotalResidue(ResidueTarget.Mask, ResidueKind.Mucus, mask.ItemId), Is.EqualTo(0f).Within(0.0001f));
            Assert.That(residue.GetResidue(ResidueTarget.Suit, BodyZone.Crotch, ResidueKind.LoveJuice, suit.ItemId), Is.EqualTo(0.70f).Within(0.0001f));
        }

        [Test]
        public void ShadersCompileAndExist_ForSkinGarmentAndMucusStrand()
        {
            Shader skin = Shader.Find("BDSMGame/CharacterSkin2D");
            Shader garment = Shader.Find("BDSMGame/Garment2D");
            Shader mucus = Shader.Find("BDSMGame/MucusStrand2D");

            Assert.That(skin, Is.Not.Null, "Missing shader BDSMGame/CharacterSkin2D");
            Assert.That(garment, Is.Not.Null, "Missing shader BDSMGame/Garment2D");
            Assert.That(mucus, Is.Not.Null, "Missing shader BDSMGame/MucusStrand2D");

            Assert.That(skin.isSupported, Is.True, "BDSMGame/CharacterSkin2D is not supported");
            Assert.That(garment.isSupported, Is.True, "BDSMGame/Garment2D is not supported");
            Assert.That(mucus.isSupported, Is.True, "BDSMGame/MucusStrand2D is not supported");

            Assert.That(ShaderUtil.ShaderHasError(skin), Is.False, "BDSMGame/CharacterSkin2D has shader compile errors");
            Assert.That(ShaderUtil.ShaderHasError(garment), Is.False, "BDSMGame/Garment2D has shader compile errors");
            Assert.That(ShaderUtil.ShaderHasError(mucus), Is.False, "BDSMGame/MucusStrand2D has shader compile errors");
        }

        [Test]
        public void AdultVfxController_NormalizesPhysiology0To100Scale_ForSkinShaderProperties()
        {
            var go = new GameObject("VfxTest");
            _createdObjects.Add(go);
            var sr = go.AddComponent<SpriteRenderer>();
            var vfx = go.AddComponent<AdultVfxController>();
            vfx.SetSkinRenderers(sr);

            var equip = new EquipmentStateManager();
            var masks = new MaskSystemController(equip);
            var residue = new ResidueManager();
            var mpb = new MaterialPropertyBlock();

            var resting = new PhysiologySnapshot(
                arousal: 5f,
                edgeTension: 0f,
                edgeCount: 0,
                breathingIntensity: 10f,
                airflowCapacity: 1f,
                asphyxiation: 5f,
                effectiveSensitivity: 1f,
                climaxRemainingSeconds: 0f,
                climaxIntensity: 0f,
                arousalState: ArousalState.Calm,
                consciousnessState: ConsciousnessState.Normal,
                isBegging: false,
                breathingPhaseRad: 0f,
                gagTriggeredThisStep: false);

            vfx.TickVfx(0.016f, resting, equip, masks, residue);
            sr.GetPropertyBlock(mpb);
            Assert.That(mpb.GetFloat("_BlushAmount"), Is.GreaterThan(0f).And.LessThan(0.2f));
            Assert.That(mpb.GetFloat("_CyanosisTint"), Is.EqualTo(0f).Within(0.0001f));
            Assert.That(mpb.GetFloat("_SweatGloss"), Is.GreaterThan(0f).And.LessThan(0.2f));

            var highState = new PhysiologySnapshot(
                arousal: 85f,
                edgeTension: 40f,
                edgeCount: 1,
                breathingIntensity: 90f,
                airflowCapacity: 0.2f,
                asphyxiation: 80f,
                effectiveSensitivity: 1.3f,
                climaxRemainingSeconds: 0f,
                climaxIntensity: 0f,
                arousalState: ArousalState.EdgeZone,
                consciousnessState: ConsciousnessState.Struggling,
                isBegging: false,
                breathingPhaseRad: 1f,
                gagTriggeredThisStep: false);

            vfx.TickVfx(0.016f, highState, equip, masks, residue);
            sr.GetPropertyBlock(mpb);
            Assert.That(mpb.GetFloat("_BlushAmount"), Is.GreaterThan(0.5f).And.LessThan(1f));
            Assert.That(mpb.GetFloat("_CyanosisTint"), Is.GreaterThan(0.5f).And.LessThan(1f));
            Assert.That(mpb.GetFloat("_SweatGloss"), Is.GreaterThan(0.25f).And.LessThan(1f));
        }

        [Test]
        public void AdultVfxController_PushingHalfOffMaskBackOn_DoesNotFireSnapBurst()
        {
            var go = new GameObject("VfxMucusTest");
            _createdObjects.Add(go);
            var vfx = go.AddComponent<AdultVfxController>();

            var equip = new EquipmentStateManager();
            var masks = new MaskSystemController(equip);
            var residue = new ResidueManager();
            var mask = CreateMask("mask_mucus_pushback");

            masks.SetInteriorMouth(MaskMouthInteriorAttachment.InnerDildo, TubeRoutingMode.InternalOnly);
            masks.EquipMask(mask, animate: false);

            var resting = new PhysiologySnapshot(
                arousal: 10f,
                edgeTension: 0f,
                edgeCount: 0,
                breathingIntensity: 15f,
                airflowCapacity: 0.7f,
                asphyxiation: 0f,
                effectiveSensitivity: 1f,
                climaxRemainingSeconds: 0f,
                climaxIntensity: 0f,
                arousalState: ArousalState.Calm,
                consciousnessState: ConsciousnessState.Normal,
                isBegging: false,
                breathingPhaseRad: 0f,
                gagTriggeredThisStep: false);

            // Pull half-off past 0.5 stretch, then push back onto the face -> must NOT snap
            equip.SetDragProgress(EquipSlot.HoodMask, 0.65f);
            Assert.That(masks.IsMucusStrandActive, Is.True);
            Assert.That(masks.MucusStrandStretch, Is.GreaterThan(0.5f));
            vfx.TickVfx(0.016f, resting, equip, masks, residue);
            Assert.That(vfx.SnapBurstCount, Is.EqualTo(0));

            equip.SetDragProgress(EquipSlot.HoodMask, 0f);
            Assert.That(masks.IsMucusStrandActive, Is.False);
            vfx.TickVfx(0.016f, resting, equip, masks, residue);
            Assert.That(vfx.SnapBurstCount, Is.EqualTo(0));

            // Pulling past the 0.85 snap threshold still triggers exactly one snap burst
            equip.SetDragProgress(EquipSlot.HoodMask, 0.65f);
            vfx.TickVfx(0.016f, resting, equip, masks, residue);
            equip.SetDragProgress(EquipSlot.HoodMask, 0.90f);
            vfx.TickVfx(0.016f, resting, equip, masks, residue);
            Assert.That(vfx.SnapBurstCount, Is.EqualTo(1));
        }

        [Test]
        public void AdultVfxController_WhipMarkAndPinch_ScopeStrictlyToTargetedBodyZone()
        {
            var host = new GameObject("VfxZoneScopeHost");
            _createdObjects.Add(host);
            var vfx = host.AddComponent<AdultVfxController>();

            var thighLGo = new GameObject("ThighL");
            thighLGo.transform.SetParent(host.transform, false);
            var thighLSr = thighLGo.AddComponent<SpriteRenderer>();

            var thighRGo = new GameObject("ThighR");
            thighRGo.transform.SetParent(host.transform, false);
            var thighRSr = thighRGo.AddComponent<SpriteRenderer>();

            var breastLGo = new GameObject("BreastLeft");
            breastLGo.transform.SetParent(host.transform, false);
            var breastLSr = breastLGo.AddComponent<SpriteRenderer>();

            var torsoGo = new GameObject("Torso");
            torsoGo.transform.SetParent(host.transform, false);
            var torsoSr = torsoGo.AddComponent<SpriteRenderer>();

            vfx.SetSkinRenderers(thighLSr, thighRSr, breastLSr, torsoSr);

            var equip = new EquipmentStateManager();
            var masks = new MaskSystemController(equip);
            var residue = new ResidueManager();
            var snap = new PhysiologySnapshot(
                arousal: 20f, edgeTension: 0f, edgeCount: 0, breathingIntensity: 20f,
                airflowCapacity: 1f, asphyxiation: 0f, effectiveSensitivity: 1f,
                climaxRemainingSeconds: 0f, climaxIntensity: 0f,
                arousalState: ArousalState.Stimulated, consciousnessState: ConsciousnessState.Normal,
                isBegging: false, breathingPhaseRad: 0f, gagTriggeredThisStep: false);

            // Slap LegLeft and pinch ChestLeft
            vfx.AddWhipMark(BodyZone.LegLeft, 0.75f);
            vfx.SetPinchDeform(new Vector2(0.5f, 0.5f), new Vector2(0.12f, -0.06f), BodyZone.ChestLeft);
            vfx.TickVfx(0.016f, snap, equip, masks, residue);

            var mpb = new MaterialPropertyBlock();

            thighLSr.GetPropertyBlock(mpb);
            Assert.That(mpb.GetFloat("_WhipMarkAmount"), Is.GreaterThan(0.5f), "LegLeft renderer should receive LegLeft whip mark.");
            Assert.That(((Vector2)mpb.GetVector("_PinchVector")).sqrMagnitude, Is.EqualTo(0f).Within(1e-5f), "LegLeft renderer must NOT receive ChestLeft pinch.");

            thighRSr.GetPropertyBlock(mpb);
            Assert.That(mpb.GetFloat("_WhipMarkAmount"), Is.EqualTo(0f).Within(1e-5f), "LegRight renderer must NOT receive LegLeft whip mark.");

            torsoSr.GetPropertyBlock(mpb);
            Assert.That(mpb.GetFloat("_WhipMarkAmount"), Is.EqualTo(0f).Within(1e-5f), "Torso renderer must NOT receive LegLeft whip mark.");
            Assert.That(((Vector2)mpb.GetVector("_PinchVector")).sqrMagnitude, Is.EqualTo(0f).Within(1e-5f), "Torso renderer must NOT receive ChestLeft pinch.");

            breastLSr.GetPropertyBlock(mpb);
            Assert.That(mpb.GetFloat("_WhipMarkAmount"), Is.EqualTo(0f).Within(1e-5f), "BreastLeft renderer must NOT receive LegLeft whip mark.");
            Assert.That(mpb.GetVector("_PinchVector").x, Is.EqualTo(0.12f).Within(1e-4f), "BreastLeft renderer should receive ChestLeft pinch.");
            Assert.That(mpb.GetVector("_PinchVector").y, Is.EqualTo(-0.06f).Within(1e-4f));
        }
    }
}
