using System;
using System.Collections.Generic;
using BDSMGame.Core.Equipment;
using BDSMGame.Core.Physiology;
using NUnit.Framework;
using UnityEngine;

namespace BDSMGame.Tests.EditMode
{
    public class EquipmentStateManagerTests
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

        private OutfitItemData MakeItem(
            string id,
            EquipSlot slot,
            SuitMaterialType material = SuitMaterialType.Latex,
            bool coversChest = false,
            bool coversCrotch = false,
            bool restrainsArms = false,
            float sensitivityBonus = 0f,
            float airflowReduction = 0f)
        {
            var item = OutfitItemData.CreateRuntime(
                id,
                id,
                slot,
                material,
                coversChest,
                coversCrotch,
                restrainsArms,
                sensitivityBonus,
                airflowReduction);
            _createdObjects.Add(item);
            return item;
        }

        [Test]
        public void StackingSlots_AllowsBaseSuitPlusOuterGear_AndLimbWearPlusRestraints()
        {
            var mgr = new EquipmentStateManager();

            var hood = MakeItem("hood", EquipSlot.HoodMask, airflowReduction: 0.4f);
            var blindfold = MakeItem("blindfold", EquipSlot.Eyes, sensitivityBonus: 0.25f);
            var gag = MakeItem("gag", EquipSlot.MouthExternal, airflowReduction: 0.2f);
            var collar = MakeItem("collar", EquipSlot.Collar, airflowReduction: 0.1f);
            var suit = MakeItem("suit", EquipSlot.BaseSuit, coversChest: true, coversCrotch: true);
            var harness = MakeItem("harness", EquipSlot.OuterGear);
            var stockings = MakeItem("stockings", EquipSlot.LimbWear);
            var cuffs = MakeItem("cuffs", EquipSlot.Restraints, restrainsArms: true);

            mgr.Equip(EquipSlot.HoodMask, hood, animate: false);
            mgr.Equip(EquipSlot.Eyes, blindfold, animate: false);
            mgr.Equip(EquipSlot.MouthExternal, gag, animate: false);
            mgr.Equip(EquipSlot.Collar, collar, animate: false);
            mgr.Equip(EquipSlot.BaseSuit, suit, animate: false);
            mgr.Equip(EquipSlot.OuterGear, harness, animate: false);
            mgr.Equip(EquipSlot.LimbWear, stockings, animate: false);
            mgr.Equip(EquipSlot.Restraints, cuffs, animate: false);

            foreach (EquipSlot slot in Enum.GetValues(typeof(EquipSlot)))
            {
                Assert.That(mgr.IsSlotEquipped(slot), Is.True, $"Expected slot {slot} to remain equipped.");
            }

            Assert.That(mgr.GetSlot(EquipSlot.BaseSuit).Item, Is.EqualTo(suit));
            Assert.That(mgr.GetSlot(EquipSlot.OuterGear).Item, Is.EqualTo(harness));
            Assert.That(mgr.GetSlot(EquipSlot.LimbWear).Item, Is.EqualTo(stockings));
            Assert.That(mgr.GetSlot(EquipSlot.Restraints).Item, Is.EqualTo(cuffs));
            Assert.That(mgr.HasArmRestraintGear(), Is.True);
            Assert.That(mgr.ComputeEquipmentSensitivityMultiplier(), Is.EqualTo(1.25f).Within(0.001f));
        }

        [Test]
        public void SuitCrotchStyles_ControlExposureAndInsertionEligibility()
        {
            var mgr = new EquipmentStateManager();
            var suit = MakeItem("suit", EquipSlot.BaseSuit, SuitMaterialType.Latex, coversChest: true, coversCrotch: true);
            mgr.Equip(EquipSlot.BaseSuit, suit, animate: false);

            // Zipper closed -> LatexCovered, cannot insert
            mgr.SetSuitCrotchStyle(CrotchStyle.Zipper);
            mgr.SetCrotchZipper(0f, immediate: true);
            Assert.That(mgr.GetZoneExposure(BodyZone.Crotch), Is.EqualTo(ExposureLevel.LatexCovered));
            Assert.That(mgr.CanInsertAtCrotch(out bool throughSheath), Is.False);
            Assert.That(throughSheath, Is.False);

            // Zipper opened (>= 0.6f) -> Bare, can insert directly
            mgr.SetCrotchZipper(0.75f, immediate: true);
            Assert.That(mgr.GetZoneExposure(BodyZone.Crotch), Is.EqualTo(ExposureLevel.Bare));
            Assert.That(mgr.CanInsertAtCrotch(out throughSheath), Is.True);
            Assert.That(throughSheath, Is.False);

            // CondomSheath -> ThinSheath, can insert through sheath
            mgr.SetCrotchZipper(0f, immediate: true);
            mgr.SetSuitCrotchStyle(CrotchStyle.CondomSheath);
            Assert.That(mgr.GetZoneExposure(BodyZone.Crotch), Is.EqualTo(ExposureLevel.ThinSheath));
            Assert.That(mgr.CanInsertAtCrotch(out throughSheath), Is.True);
            Assert.That(throughSheath, Is.True);

            // SeamlessSolid -> LatexCovered, cannot insert
            mgr.SetSuitCrotchStyle(CrotchStyle.SeamlessSolid);
            Assert.That(mgr.GetZoneExposure(BodyZone.Crotch), Is.EqualTo(ExposureLevel.LatexCovered));
            Assert.That(mgr.CanInsertAtCrotch(out throughSheath), Is.False);
            Assert.That(throughSheath, Is.False);

            // Dragged half-off >= 0.65f -> Bare & insertable even in SeamlessSolid
            mgr.SetDragProgress(EquipSlot.BaseSuit, 0.65f);
            Assert.That(mgr.GetZoneExposure(BodyZone.Crotch), Is.EqualTo(ExposureLevel.Bare));
            Assert.That(mgr.CanInsertAtCrotch(out throughSheath), Is.True);
            Assert.That(throughSheath, Is.False);
        }

        [Test]
        public void SwitchingToSeamlessSolid_OrClosingZipper_FiresOnCrotchAccessClosed()
        {
            var mgr = new EquipmentStateManager();
            var suit = MakeItem("suit", EquipSlot.BaseSuit, SuitMaterialType.Latex, coversChest: true, coversCrotch: true);
            mgr.Equip(EquipSlot.BaseSuit, suit, animate: false);

            int closedCount = 0;
            mgr.OnCrotchAccessClosed += () => closedCount++;

            // Open zipper -> access available, no close event
            mgr.SetSuitCrotchStyle(CrotchStyle.Zipper);
            mgr.SetCrotchZipper(1f, immediate: true);
            Assert.That(closedCount, Is.EqualTo(0));

            // Switch to SeamlessSolid while suit covers crotch -> fires
            mgr.SetSuitCrotchStyle(CrotchStyle.SeamlessSolid);
            Assert.That(closedCount, Is.EqualTo(1));

            // Switch to Zipper (still open at 1f) -> access restored, no close event
            mgr.SetSuitCrotchStyle(CrotchStyle.Zipper);
            Assert.That(closedCount, Is.EqualTo(1));

            // Close zipper below 0.6f immediately -> fires
            mgr.SetCrotchZipper(0.4f, immediate: true);
            Assert.That(closedCount, Is.EqualTo(2));

            // Open zipper via tween, then re-close via tween across 0.6f -> fires once when crossing
            mgr.SetCrotchZipper(1f, immediate: true);
            mgr.SetCrotchZipper(0f, immediate: false);
            mgr.TweenSpeed = 1.0f;
            mgr.TickTweens(0.3f); // 0.7f -> still open
            Assert.That(closedCount, Is.EqualTo(2));
            mgr.TickTweens(0.2f); // 0.5f -> crossed below 0.6f!
            Assert.That(closedCount, Is.EqualTo(3));

            // Re-donning suit over closed crotch -> fires
            mgr.SetDragProgress(EquipSlot.BaseSuit, 0.8f); // exposed
            mgr.Equip(EquipSlot.BaseSuit, suit, animate: false); // Progress 0 over closed zipper
            Assert.That(closedCount, Is.EqualTo(4));
        }

        [Test]
        public void AutoTween_AndDragHalfOff_UpdateProgressContinuously()
        {
            var mgr = new EquipmentStateManager { TweenSpeed = 2.0f };
            var suit = MakeItem("suit", EquipSlot.BaseSuit, coversChest: true, coversCrotch: true);

            // Animated equip starts at 1f and tweens to 0f
            mgr.Equip(EquipSlot.BaseSuit, suit, animate: true);
            Assert.That(mgr.GetSlot(EquipSlot.BaseSuit).Progress, Is.EqualTo(1f).Within(0.001f));
            Assert.That(mgr.IsSlotEquipped(EquipSlot.BaseSuit), Is.False);

            mgr.TickTweens(0.25f); // moves 0.5 -> 0.5f
            Assert.That(mgr.GetSlot(EquipSlot.BaseSuit).Progress, Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(mgr.IsSlotEquipped(EquipSlot.BaseSuit), Is.True);

            mgr.TickTweens(0.25f); // reaches 0f
            Assert.That(mgr.GetSlot(EquipSlot.BaseSuit).Progress, Is.EqualTo(0f).Within(0.001f));

            // 1-click auto half-off tween
            int changedEvents = 0;
            mgr.OnSlotProgressChanged += (slot, p) => { if (slot == EquipSlot.BaseSuit) changedEvents++; };
            mgr.SetProgressTarget(EquipSlot.BaseSuit, 0.5f);
            mgr.TickTweens(0.1f); // 0.2f
            Assert.That(mgr.GetSlot(EquipSlot.BaseSuit).Progress, Is.EqualTo(0.2f).Within(0.001f));
            Assert.That(changedEvents, Is.EqualTo(1));

            // Drag hold locks at 0.45f across subsequent ticks
            mgr.SetDragProgress(EquipSlot.BaseSuit, 0.45f);
            Assert.That(mgr.GetSlot(EquipSlot.BaseSuit).IsDragHeld, Is.True);
            mgr.TickTweens(1.0f);
            Assert.That(mgr.GetSlot(EquipSlot.BaseSuit).Progress, Is.EqualTo(0.45f).Within(0.001f));
            Assert.That(mgr.GetSlot(EquipSlot.BaseSuit).IsDragHeld, Is.True);

            // Animated unequip clears item when hitting 1.0f
            mgr.Unequip(EquipSlot.BaseSuit, animate: true);
            mgr.TickTweens(0.5f); // 0.45 + 1.0 -> 1.0f
            Assert.That(mgr.IsSlotEquipped(EquipSlot.BaseSuit), Is.False);
            Assert.That(mgr.GetSlot(EquipSlot.BaseSuit).Item, Is.Null);
        }

        [Test]
        public void MaterialAndColorSelection_UpdatesExposureTypeAndPerSlotColor()
        {
            var mgr = new EquipmentStateManager();
            var suit = MakeItem("suit", EquipSlot.BaseSuit, SuitMaterialType.Latex, coversChest: true, coversCrotch: true);
            var hood = MakeItem("hood", EquipSlot.HoodMask, SuitMaterialType.Latex);
            mgr.Equip(EquipSlot.BaseSuit, suit, animate: false);
            mgr.Equip(EquipSlot.HoodMask, hood, animate: false);

            mgr.SetSuitMaterial(SuitMaterialType.Latex);
            Assert.That(mgr.GetZoneExposure(BodyZone.ChestLeft), Is.EqualTo(ExposureLevel.LatexCovered));
            Assert.That(mgr.GetZoneExposure(BodyZone.Crotch), Is.EqualTo(ExposureLevel.LatexCovered));

            mgr.SetSuitMaterial(SuitMaterialType.Zentai);
            Assert.That(mgr.GetZoneExposure(BodyZone.ChestLeft), Is.EqualTo(ExposureLevel.ZentaiCovered));
            Assert.That(mgr.GetZoneExposure(BodyZone.Crotch), Is.EqualTo(ExposureLevel.ZentaiCovered));

            // Chest zipper exposes chest when >= 0.55f
            mgr.SetChestZipper(0.6f, immediate: true);
            Assert.That(mgr.GetZoneExposure(BodyZone.ChestLeft), Is.EqualTo(ExposureLevel.Bare));

            // Per-slot colors remain independent
            var red = new Color(0.8f, 0.1f, 0.1f, 1f);
            var blue = new Color(0.1f, 0.3f, 0.9f, 1f);
            mgr.SetSlotColor(EquipSlot.BaseSuit, red, 0.95f, 1f, useNativeAssetColor: false);
            mgr.SetSlotColor(EquipSlot.HoodMask, blue, 0.3f, 0.85f, useNativeAssetColor: true);

            var suitColor = mgr.GetSlot(EquipSlot.BaseSuit).ColorSettings;
            var hoodColor = mgr.GetSlot(EquipSlot.HoodMask).ColorSettings;

            Assert.That(suitColor.Tint, Is.EqualTo(red));
            Assert.That(suitColor.Gloss, Is.EqualTo(0.95f).Within(0.001f));
            Assert.That(suitColor.Alpha, Is.EqualTo(1f).Within(0.001f));
            Assert.That(suitColor.UseNativeAssetColor, Is.False);

            Assert.That(hoodColor.Tint, Is.EqualTo(blue));
            Assert.That(hoodColor.Gloss, Is.EqualTo(0.3f).Within(0.001f));
            Assert.That(hoodColor.Alpha, Is.EqualTo(0.85f).Within(0.001f));
            Assert.That(hoodColor.UseNativeAssetColor, Is.True);
        }
    }
}
