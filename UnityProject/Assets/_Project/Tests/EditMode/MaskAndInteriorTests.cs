using System;
using System.Collections.Generic;
using BDSMGame.Core.Equipment;
using NUnit.Framework;
using UnityEngine;

namespace BDSMGame.Tests.EditMode
{
    public class MaskAndInteriorTests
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

        private MaskItemData Track(MaskItemData mask)
        {
            _createdObjects.Add(mask);
            return mask;
        }

        private OutfitItemData Track(OutfitItemData item)
        {
            _createdObjects.Add(item);
            return item;
        }

        [Test]
        public void MaskInteriorAttachments_DriveVoiceBank_Airflow_AndInsertionReflex()
        {
            var equipment = new EquipmentStateManager { TweenSpeed = 2.0f };
            var masks = new MaskSystemController(equipment);
            var mask = Track(MaskItemData.CreateRuntime(
                "latex_valve",
                "Latex Airtight Valve",
                MaskCategory.LatexMask,
                MaskSubType.LatexAirtightValve,
                0,
                SuitMaterialType.Latex,
                baseAirflow: 0.7f,
                fixedExpression: false,
                defaultPeephole: false,
                defaultMouthMode: MouthApertureMode.FixedClosed,
                hasAirValve: true));

            var reflexes = new List<MaskInteriorReflexType>();
            masks.OnInsertionReflex += (reflex, _) => reflexes.Add(reflex);

            masks.SetInteriorNasal(MaskNasalAttachment.NasalBreathingTube, TubeRoutingMode.External);
            masks.SetInteriorMouth(MaskMouthInteriorAttachment.InnerDildo, TubeRoutingMode.External);

            masks.EquipMask(mask, animate: true);
            Assert.That(masks.ComputeMouthVoiceBank(), Is.EqualTo(MouthVoiceBankType.Clear));
            Assert.That(masks.HasAutonomousGagTrigger(), Is.False);

            // Progress moves 1.0 -> 0.5 -> 0.0 across two ticks
            equipment.TickTweens(0.25f);
            equipment.TickTweens(0.25f);

            Assert.That(reflexes, Does.Contain(MaskInteriorReflexType.NasalTubeInsertion));
            Assert.That(reflexes, Does.Contain(MaskInteriorReflexType.InnerDildoInsertion));
            Assert.That(reflexes.Count, Is.EqualTo(2));
            Assert.That(masks.ComputeMouthVoiceBank(), Is.EqualTo(MouthVoiceBankType.OralFilled));
            Assert.That(masks.HasAutonomousGagTrigger(), Is.True);

            float airflow = masks.ComputeAirflowCapacity();
            Assert.That(airflow, Is.GreaterThan(0f).And.LessThan(0.7f));

            masks.SetDirectAirwayBlocked(true);
            Assert.That(masks.ComputeAirflowCapacity(), Is.LessThanOrEqualTo(0.02f));
        }

        [Test]
        public void ToggleTubeRouting_ExternalToInternalOnly_PreservesValveAirflow()
        {
            var equipment = new EquipmentStateManager();
            var masks = new MaskSystemController(equipment);
            var mask = Track(MaskItemData.CreateRuntime(
                "latex_valve",
                "Latex Airtight Valve",
                MaskCategory.LatexMask,
                MaskSubType.LatexAirtightValve,
                0,
                SuitMaterialType.Latex,
                baseAirflow: 0.8f,
                fixedExpression: false,
                defaultPeephole: false,
                defaultMouthMode: MouthApertureMode.FixedClosed,
                hasAirValve: true));

            masks.EquipMask(mask, animate: false);
            masks.SetInteriorNasal(MaskNasalAttachment.NasalBreathingTube, TubeRoutingMode.External);
            masks.SetInteriorMouth(MaskMouthInteriorAttachment.BreathingMouthpiece, TubeRoutingMode.External);
            masks.SetAirValveOpen(0.25f);

            float baselineAirflow = masks.ComputeAirflowCapacity();

            masks.SetTubeRouting(isNasal: true, TubeRoutingMode.InternalOnly);
            masks.SetTubeRouting(isNasal: false, TubeRoutingMode.InternalOnly);
            Assert.That(masks.NasalTubeRouting, Is.EqualTo(TubeRoutingMode.InternalOnly));
            Assert.That(masks.MouthTubeRouting, Is.EqualTo(TubeRoutingMode.InternalOnly));
            Assert.That(masks.AirValveOpen, Is.EqualTo(0.25f).Within(0.0001f));
            Assert.That(masks.ComputeAirflowCapacity(), Is.EqualTo(baselineAirflow).Within(0.0001f));

            masks.SetTubeRouting(isNasal: true, TubeRoutingMode.External);
            masks.SetTubeRouting(isNasal: false, TubeRoutingMode.External);
            Assert.That(masks.AirValveOpen, Is.EqualTo(0.25f).Within(0.0001f));
            Assert.That(masks.ComputeAirflowCapacity(), Is.EqualTo(baselineAirflow).Within(0.0001f));
        }

        [Test]
        public void MaskMouthAperture_AndVisionHole_UpdateAirflowAndVisionState()
        {
            var equipment = new EquipmentStateManager();
            var masks = new MaskSystemController(equipment);

            // Unmasked -> Clear vision, can insert into mouth
            Assert.That(masks.ComputeVisionState(), Is.EqualTo(VisionState.Clear));
            Assert.That(masks.CanInsertIntoMouth(), Is.True);

            var openableMask = Track(MaskItemData.CreateRuntime(
                "female_western",
                "Female Western",
                MaskCategory.FemaleMask,
                MaskSubType.FemaleWestern,
                0,
                SuitMaterialType.Latex,
                baseAirflow: 0.5f,
                fixedExpression: false,
                defaultPeephole: true,
                defaultMouthMode: MouthApertureMode.Openable,
                hasAirValve: true));

            masks.EquipMask(openableMask, animate: false);
            Assert.That(masks.ComputeVisionState(), Is.EqualTo(VisionState.Peephole));

            masks.SetMouthApertureOpen(0f);
            float closedMouthAirflow = masks.ComputeAirflowCapacity();
            Assert.That(masks.CanInsertIntoMouth(), Is.False);

            masks.SetMouthApertureOpen(1f);
            float openMouthAirflow = masks.ComputeAirflowCapacity();
            Assert.That(openMouthAirflow, Is.GreaterThan(closedMouthAirflow));
            Assert.That(masks.CanInsertIntoMouth(), Is.True);

            // FixedClosed ignores open attempts
            masks.SetMaskMouthApertureMode(MouthApertureMode.FixedClosed);
            masks.SetMouthApertureOpen(1f);
            Assert.That(masks.MouthApertureOpen, Is.EqualTo(0f).Within(0.0001f));
            Assert.That(masks.CanInsertIntoMouth(), Is.False);

            // FixedOpen enforces open = 1
            masks.SetMaskMouthApertureMode(MouthApertureMode.FixedOpen);
            masks.SetMouthApertureOpen(0f);
            Assert.That(masks.MouthApertureOpen, Is.EqualTo(1f).Within(0.0001f));
            Assert.That(masks.CanInsertIntoMouth(), Is.True);

            // External gag blocks mouth insertion and forces Gagged voice bank
            var gag = Track(OutfitItemData.CreateRuntime("ball_gag", "Ball Gag", EquipSlot.MouthExternal, airflowReduction: 0.2f));
            equipment.Equip(EquipSlot.MouthExternal, gag, animate: false);
            Assert.That(masks.CanInsertIntoMouth(), Is.False);
            Assert.That(masks.ComputeMouthVoiceBank(), Is.EqualTo(MouthVoiceBankType.Gagged));

            // Disabling peephole -> Blind; blindfold in Eyes also forces Blind
            masks.SetVisionPeepholeEnabled(false);
            Assert.That(masks.ComputeVisionState(), Is.EqualTo(VisionState.Blind));

            masks.SetVisionPeepholeEnabled(true);
            Assert.That(masks.ComputeVisionState(), Is.EqualTo(VisionState.Peephole));
            var blindfold = Track(OutfitItemData.CreateRuntime("blindfold", "Blindfold", EquipSlot.Eyes));
            equipment.Equip(EquipSlot.Eyes, blindfold, animate: false);
            Assert.That(masks.ComputeVisionState(), Is.EqualTo(VisionState.Blind));
        }

        [Test]
        public void HalfOffMaskWithInnerDildo_MaintainsMucusStretchUntilSnapThreshold()
        {
            var equipment = new EquipmentStateManager();
            var masks = new MaskSystemController(equipment);
            var mask = Track(MaskItemData.CreateRuntime(
                "kig_anime",
                "Kigurumi Anime",
                MaskCategory.Kigurumi,
                MaskSubType.KigurumiAnime,
                0,
                SuitMaterialType.Latex,
                baseAirflow: 0.75f,
                fixedExpression: true,
                defaultPeephole: true,
                defaultMouthMode: MouthApertureMode.FixedClosed,
                hasAirValve: true));

            masks.SetInteriorMouth(MaskMouthInteriorAttachment.InnerDildo, TubeRoutingMode.InternalOnly);
            masks.EquipMask(mask, animate: false);

            int snapCount = 0;
            float lastStretch = -1f;
            masks.OnDetachMucusStretch += s => lastStretch = s;
            masks.OnMucusStrandSnapped += () => snapCount++;

            Assert.That(masks.IsMucusStrandActive, Is.False);

            equipment.SetDragProgress(EquipSlot.HoodMask, 0.4f);
            Assert.That(masks.IsMucusStrandActive, Is.True);
            Assert.That(masks.MucusStrandStretch, Is.GreaterThan(0f));
            Assert.That(lastStretch, Is.GreaterThan(0f));
            Assert.That(snapCount, Is.EqualTo(0));

            equipment.SetDragProgress(EquipSlot.HoodMask, 0.9f);
            Assert.That(snapCount, Is.EqualTo(1));
            Assert.That(masks.IsMucusStrandActive, Is.False);
            Assert.That(masks.MucusStrandStretch, Is.EqualTo(0f).Within(0.0001f));

            equipment.SetDragProgress(EquipSlot.HoodMask, 0.95f);
            Assert.That(snapCount, Is.EqualTo(1));
        }

        [Test]
        public void DefaultMaskCatalog_CoversAllTwelveSubTypesAndMultipleVariants()
        {
            MaskItemData[] catalog = MaskCatalogFactory.CreateDefaultCatalog();
            Assert.That(catalog, Is.Not.Null.And.Not.Empty);

            var countsBySubType = new Dictionary<MaskSubType, int>();
            foreach (MaskSubType subType in Enum.GetValues(typeof(MaskSubType)))
            {
                countsBySubType[subType] = 0;
            }

            foreach (MaskItemData item in catalog)
            {
                _createdObjects.Add(item);
                Assert.That(item.Slot, Is.EqualTo(EquipSlot.HoodMask));
                countsBySubType[item.SubType]++;
            }

            foreach (MaskSubType subType in Enum.GetValues(typeof(MaskSubType)))
            {
                Assert.That(countsBySubType[subType], Is.GreaterThanOrEqualTo(1), $"Missing subtype {subType}");
            }

            Assert.That(countsBySubType[MaskSubType.KigurumiRealistic], Is.GreaterThanOrEqualTo(2));
            Assert.That(countsBySubType[MaskSubType.KigurumiAnime], Is.GreaterThanOrEqualTo(2));
            Assert.That(countsBySubType[MaskSubType.KigurumiMonochromeSculpt], Is.GreaterThanOrEqualTo(2));
            Assert.That(countsBySubType[MaskSubType.FemaleWestern], Is.GreaterThanOrEqualTo(2));
            Assert.That(countsBySubType[MaskSubType.FemaleAsian], Is.GreaterThanOrEqualTo(2));
        }

        [Test]
        public void LatexNasalHoleOnly_WithNasalTube_RestrictsAirflowWhenAirValveClosed()
        {
            var equipment = new EquipmentStateManager();
            var masks = new MaskSystemController(equipment);

            MaskItemData[] catalog = MaskCatalogFactory.CreateDefaultCatalog();
            MaskItemData nasalHoleMask = null;
            MaskItemData zentaiHood = null;
            for (int i = 0; i < catalog.Length; i++)
            {
                _createdObjects.Add(catalog[i]);
                if (catalog[i].SubType == MaskSubType.LatexNasalHoleOnly) nasalHoleMask = catalog[i];
                if (catalog[i].SubType == MaskSubType.ZentaiFullHood) zentaiHood = catalog[i];
            }

            Assert.That(nasalHoleMask, Is.Not.Null);
            Assert.That(nasalHoleMask.HasAirValve, Is.False);

            masks.EquipMask(nasalHoleMask, animate: false);
            masks.SetInteriorNasal(MaskNasalAttachment.NasalBreathingTube, TubeRoutingMode.External);
            masks.SetAirValveOpen(1f);
            float openFlow = masks.ComputeAirflowCapacity();
            Assert.That(openFlow, Is.GreaterThan(0.25f));

            masks.SetAirValveOpen(0f);
            Assert.That(masks.ComputeAirflowCapacity(), Is.EqualTo(0f).Within(0.0001f));

            Assert.That(zentaiHood, Is.Not.Null);
            Assert.That(zentaiHood.HasAirValve, Is.False);
            masks.SetInteriorNasal(MaskNasalAttachment.None, TubeRoutingMode.External);
            masks.SetInteriorMouth(MaskMouthInteriorAttachment.BreathingMouthpiece, TubeRoutingMode.External);
            masks.EquipMask(zentaiHood, animate: false);
            masks.SetAirValveOpen(0f);
            Assert.That(masks.ComputeAirflowCapacity(), Is.EqualTo(0f).Within(0.0001f));
        }
    }
}
