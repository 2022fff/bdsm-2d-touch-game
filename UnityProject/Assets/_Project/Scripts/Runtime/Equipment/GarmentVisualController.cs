using BDSMGame.Core.Equipment;
using BDSMGame.Core.Residue;
using UnityEngine;

namespace BDSMGame.Runtime.Equipment
{
    public sealed class GarmentVisualController : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int UseNativeColorId = Shader.PropertyToID("_UseNativeColor");
        private static readonly int GlossinessId = Shader.PropertyToID("_Glossiness");
        private static readonly int SheerAlphaId = Shader.PropertyToID("_SheerAlpha");
        private static readonly int WetDarkenId = Shader.PropertyToID("_WetDarken");
        private static readonly int ClipProgressId = Shader.PropertyToID("_ClipProgress");
        private static readonly int ZipperOpenId = Shader.PropertyToID("_ZipperOpen");
        private static readonly int ChestZipperOpenId = Shader.PropertyToID("_ChestZipperOpen");
        private static readonly int CrotchZipperOpenId = Shader.PropertyToID("_CrotchZipperOpen");
        private static readonly int BulgeCenterId = Shader.PropertyToID("_BulgeCenter");
        private static readonly int BulgeAmpId = Shader.PropertyToID("_BulgeAmp");
        private static readonly int XRayAlphaId = Shader.PropertyToID("_XRayAlpha");
        private static readonly int ResidueAmountId = Shader.PropertyToID("_ResidueAmount");
        private static readonly int MaskEdgeStretchId = Shader.PropertyToID("_MaskEdgeStretch");

        [SerializeField] private SpriteRenderer suitRenderer;
        [SerializeField] private SpriteRenderer maskRenderer;
        [SerializeField] private SpriteRenderer outerGearRenderer;
        [SerializeField] private SpriteRenderer collarRenderer;
        [SerializeField] private SpriteRenderer eyesRenderer;
        [SerializeField] private SpriteRenderer mouthExternalRenderer;
        [SerializeField] private SpriteRenderer limbWearRenderer;
        [SerializeField] private SpriteRenderer restraintsRenderer;
        [SerializeField] private Transform headBone;
        [SerializeField] private Transform nasalTubeAnchor;
        [SerializeField] private Transform mouthTubeAnchor;
        [SerializeField] private LineRenderer externalNasalTubeRenderer;
        [SerializeField] private LineRenderer externalMouthTubeRenderer;
        [SerializeField] private float xrayPreviewAlpha = 0.35f;
        [SerializeField] private float tubeLength = 0.85f;
        [SerializeField] private int tubeSegments = 8;

        private MaterialPropertyBlock _mpb;
        private Vector2 _bulgeCenter = new Vector2(0.5f, 0.5f);
        private float _bulgeAmp;
        private float _maskEdgeStretch;
        private Vector3 _prevHeadPos;
        private bool _hasPrevHeadPos;
        private float _tubeSwayOffset;

        public void SetUnderSuitBulge(Vector2 uvCenter, float amplitude)
        {
            _bulgeCenter = uvCenter;
            _bulgeAmp = Mathf.Clamp01(amplitude);
        }

        public void SetMaskEdgeStretch(float stretch01)
        {
            _maskEdgeStretch = Mathf.Clamp01(stretch01);
        }

        public void BindRig(Transform poseRoot)
        {
            if (poseRoot == null)
            {
                return;
            }

            headBone = null;
            nasalTubeAnchor = null;
            mouthTubeAnchor = null;
            suitRenderer = null;
            maskRenderer = null;
            outerGearRenderer = null;
            collarRenderer = null;
            eyesRenderer = null;
            mouthExternalRenderer = null;
            limbWearRenderer = null;
            restraintsRenderer = null;
            externalNasalTubeRenderer = null;
            externalMouthTubeRenderer = null;
            _hasPrevHeadPos = false;

            Transform[] all = poseRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                string n = all[i].name;
                if (n == "Head") headBone = all[i];
                else if (n == "NostrilAnchor") nasalTubeAnchor = all[i];
                else if (n == "MouthAnchor") mouthTubeAnchor = all[i];
                else if (n == "SuitOverlay") suitRenderer = all[i].GetComponent<SpriteRenderer>();
                else if (n == "MaskOverlay") maskRenderer = all[i].GetComponent<SpriteRenderer>();
                else if (n == "OuterGearOverlay") outerGearRenderer = all[i].GetComponent<SpriteRenderer>();
                else if (n == "CollarOverlay") collarRenderer = all[i].GetComponent<SpriteRenderer>();
                else if (n == "EyesOverlay") eyesRenderer = all[i].GetComponent<SpriteRenderer>();
                else if (n == "MouthExternalOverlay") mouthExternalRenderer = all[i].GetComponent<SpriteRenderer>();
                else if (n == "LimbWearOverlay") limbWearRenderer = all[i].GetComponent<SpriteRenderer>();
                else if (n == "RestraintsOverlay") restraintsRenderer = all[i].GetComponent<SpriteRenderer>();
                else if (n == "ExternalNasalTube") externalNasalTubeRenderer = all[i].GetComponent<LineRenderer>();
                else if (n == "ExternalMouthTube") externalMouthTubeRenderer = all[i].GetComponent<LineRenderer>();
            }
        }

        public void ApplyVisuals(
            float dt,
            EquipmentStateManager equip,
            MaskSystemController mask,
            ResidueManager residue)
        {
            if (equip == null)
            {
                return;
            }

            if (_mpb == null)
            {
                _mpb = new MaterialPropertyBlock();
            }

            ApplySuitVisual(equip, residue);
            ApplyMaskVisual(equip, mask, residue);
            ApplySlotVisual(outerGearRenderer, equip, EquipSlot.OuterGear);
            ApplySlotVisual(collarRenderer, equip, EquipSlot.Collar);
            ApplySlotVisual(eyesRenderer, equip, EquipSlot.Eyes);
            ApplySlotVisual(mouthExternalRenderer, equip, EquipSlot.MouthExternal);
            ApplySlotVisual(limbWearRenderer, equip, EquipSlot.LimbWear);
            ApplySlotVisual(restraintsRenderer, equip, EquipSlot.Restraints);
            UpdateExternalTubes(dt, equip, mask);
        }

        private void ApplySuitVisual(EquipmentStateManager equip, ResidueManager residue)
        {
            if (suitRenderer == null)
            {
                return;
            }

            var slot = equip.GetSlot(EquipSlot.BaseSuit);
            bool visible = slot.IsEquipped;
            suitRenderer.enabled = visible;
            if (!visible)
            {
                return;
            }

            float suitResidue = 0f;
            if (residue != null)
            {
                string suitId = slot.Item.ItemId;
                suitResidue = Mathf.Max(
                    residue.GetTotalResidue(ResidueTarget.Suit, ResidueKind.Sweat, suitId),
                    residue.GetTotalResidue(ResidueTarget.Suit, ResidueKind.LoveJuice, suitId));
            }

            ApplyGarmentBlock(
                suitRenderer,
                slot.ColorSettings,
                equip.ActiveSuitMaterial,
                slot.Progress,
                equip.ChestZipperOpen,
                equip.CrotchZipperOpen,
                _bulgeCenter,
                _bulgeAmp,
                1f,
                suitResidue,
                0f);
        }

        private void ApplyMaskVisual(
            EquipmentStateManager equip,
            MaskSystemController mask,
            ResidueManager residue)
        {
            if (maskRenderer == null)
            {
                return;
            }

            var slot = equip.GetSlot(EquipSlot.HoodMask);
            bool visible = slot.IsEquipped;
            maskRenderer.enabled = visible;
            if (!visible)
            {
                return;
            }

            float maskResidue = 0f;
            if (residue != null)
            {
                string maskId = mask != null && mask.ActiveMask != null ? mask.ActiveMask.ItemId : slot.Item.ItemId;
                maskResidue = Mathf.Max(
                    residue.GetTotalResidue(ResidueTarget.Mask, ResidueKind.Sweat, maskId),
                    residue.GetTotalResidue(ResidueTarget.Mask, ResidueKind.Mucus, maskId));
            }

            float xrayAlpha = (mask != null && mask.XRayPreviewEnabled) ? Mathf.Clamp01(xrayPreviewAlpha) : 1f;
            float stretch = Mathf.Max(_maskEdgeStretch, slot.IsDragHeld ? Mathf.Clamp01(slot.Progress) : 0f);

            ApplyGarmentBlock(
                maskRenderer,
                slot.ColorSettings,
                slot.Item.DefaultMaterial,
                slot.Progress,
                0f,
                0f,
                new Vector2(0.5f, 0.5f),
                0f,
                xrayAlpha,
                maskResidue,
                stretch);
        }

        private void ApplySlotVisual(SpriteRenderer target, EquipmentStateManager equip, EquipSlot equipSlot)
        {
            if (target == null)
            {
                return;
            }

            var slot = equip.GetSlot(equipSlot);
            bool visible = slot.IsEquipped;
            target.enabled = visible;
            if (!visible)
            {
                return;
            }

            ApplyGarmentBlock(
                target,
                slot.ColorSettings,
                slot.Item.DefaultMaterial,
                slot.Progress,
                0f,
                0f,
                new Vector2(0.5f, 0.5f),
                0f,
                1f,
                0f,
                0f);
        }

        private void ApplyGarmentBlock(
            SpriteRenderer target,
            in SlotColorSettings colors,
            SuitMaterialType materialType,
            float clipProgress,
            float chestZipperOpen,
            float crotchZipperOpen,
            Vector2 bulgeCenter,
            float bulgeAmp,
            float xrayAlpha,
            float residueAmount,
            float maskEdgeStretch)
        {
            GetMaterialDefaults(materialType, out float defaultSheer, out float wetDarken);

            target.GetPropertyBlock(_mpb);
            _mpb.SetColor(BaseColorId, colors.Tint);
            _mpb.SetFloat(UseNativeColorId, colors.UseNativeAssetColor ? 1f : 0f);
            _mpb.SetFloat(GlossinessId, Mathf.Clamp01(colors.Gloss));
            _mpb.SetFloat(SheerAlphaId, Mathf.Clamp01(colors.Alpha * defaultSheer));
            _mpb.SetFloat(WetDarkenId, wetDarken);
            _mpb.SetFloat(ClipProgressId, Mathf.Clamp01(clipProgress));
            _mpb.SetFloat(ZipperOpenId, 0f);
            _mpb.SetFloat(ChestZipperOpenId, Mathf.Clamp01(chestZipperOpen));
            _mpb.SetFloat(CrotchZipperOpenId, Mathf.Clamp01(crotchZipperOpen));
            _mpb.SetVector(BulgeCenterId, new Vector4(bulgeCenter.x, bulgeCenter.y, 0f, 0f));
            _mpb.SetFloat(BulgeAmpId, Mathf.Clamp01(bulgeAmp));
            _mpb.SetFloat(XRayAlphaId, Mathf.Clamp01(xrayAlpha));
            _mpb.SetFloat(ResidueAmountId, Mathf.Clamp01(residueAmount));
            _mpb.SetFloat(MaskEdgeStretchId, Mathf.Clamp01(maskEdgeStretch));
            target.SetPropertyBlock(_mpb);
        }

        private void UpdateExternalTubes(float dt, EquipmentStateManager equip, MaskSystemController mask)
        {
            float headVelX = 0f;
            if (headBone != null)
            {
                Vector3 currentPos = headBone.position;
                if (_hasPrevHeadPos && dt > 0.0001f)
                {
                    headVelX = (currentPos.x - _prevHeadPos.x) / dt;
                }
                _prevHeadPos = currentPos;
                _hasPrevHeadPos = true;
            }

            // Damped pendulum sway driven by horizontal head velocity
            float targetSway = Mathf.Clamp(-headVelX * 0.08f, -0.25f, 0.25f);
            _tubeSwayOffset = dt > 0f
                ? Mathf.Lerp(_tubeSwayOffset, targetSway, Mathf.Clamp01(dt * 8f))
                : targetSway;

            var hoodSlot = equip.GetSlot(EquipSlot.HoodMask);
            bool maskWorn = hoodSlot.IsEquipped && mask != null;

            bool showNasal = maskWorn
                && mask.NasalAttachment == MaskNasalAttachment.NasalBreathingTube
                && mask.NasalTubeRouting == TubeRoutingMode.External;

            bool showMouth = maskWorn
                && mask.MouthInteriorAttachment == MaskMouthInteriorAttachment.BreathingMouthpiece
                && mask.MouthTubeRouting == TubeRoutingMode.External;

            UpdateTubeLine(externalNasalTubeRenderer, nasalTubeAnchor, showNasal, sideSign: -1f);
            UpdateTubeLine(externalMouthTubeRenderer, mouthTubeAnchor, showMouth, sideSign: 1f);
        }

        private void UpdateTubeLine(LineRenderer line, Transform anchor, bool visible, float sideSign)
        {
            if (line == null)
            {
                return;
            }

            line.enabled = visible && anchor != null;
            if (!line.enabled)
            {
                return;
            }

            int count = Mathf.Max(3, tubeSegments);
            if (line.positionCount != count)
            {
                line.positionCount = count;
            }

            Vector3 p0 = anchor.position;
            Vector3 p2 = p0 + new Vector3(sideSign * 0.22f + _tubeSwayOffset, -tubeLength, 0f);
            Vector3 p1 = Vector3.Lerp(p0, p2, 0.5f) + new Vector3(sideSign * 0.14f + _tubeSwayOffset * 0.6f, -tubeLength * 0.2f, 0f);

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)(count - 1);
                float u = 1f - t;
                Vector3 pos = (u * u) * p0 + (2f * u * t) * p1 + (t * t) * p2;
                line.SetPosition(i, pos);
            }
        }

        private static void GetMaterialDefaults(SuitMaterialType type, out float sheer, out float wetDarken)
        {
            switch (type)
            {
                case SuitMaterialType.Zentai:
                    sheer = 0.88f;
                    wetDarken = 0.45f;
                    break;
                case SuitMaterialType.Mesh:
                    sheer = 0.55f;
                    wetDarken = 0.35f;
                    break;
                case SuitMaterialType.Leather:
                    sheer = 1f;
                    wetDarken = 0.25f;
                    break;
                default:
                    sheer = 1f;
                    wetDarken = 0.1f;
                    break;
            }
        }
    }
}
