using System;
using System.Collections.Generic;
using BDSMGame.Core.Equipment;
using BDSMGame.Core.Physiology;
using BDSMGame.Core.Residue;
using BDSMGame.Runtime.Character;
using UnityEngine;

namespace BDSMGame.Runtime.VFX
{
    public enum ExpressionState
    {
        Normal,
        Endure,
        Aroused,
        Begging,
        AgonyGag,
        Struggling,
        Edge,
        Climax,
        Afterglow,
        Unconscious
    }

    [Serializable]
    public struct ExpressionSpriteEntry
    {
        public ExpressionState State;
        public Sprite Sprite;
    }

    public sealed class AdultVfxController : MonoBehaviour
    {
        private static readonly int BlushAmountId = Shader.PropertyToID("_BlushAmount");
        private static readonly int CyanosisTintId = Shader.PropertyToID("_CyanosisTint");
        private static readonly int FaceFlushAmountId = Shader.PropertyToID("_FaceFlushAmount");
        private static readonly int FacePallorAmountId = Shader.PropertyToID("_FacePallorAmount");
        private static readonly int LipCyanosisAmountId = Shader.PropertyToID("_LipCyanosisAmount");
        private static readonly int SweatGlossId = Shader.PropertyToID("_SweatGloss");
        private static readonly int BodyResidueAmountId = Shader.PropertyToID("_BodyResidueAmount");
        private static readonly int WhipMarkAmountId = Shader.PropertyToID("_WhipMarkAmount");
        private static readonly int PinchCenterId = Shader.PropertyToID("_PinchCenter");
        private static readonly int PinchVectorId = Shader.PropertyToID("_PinchVector");

        [SerializeField] private SpriteRenderer[] skinRenderers;
        [SerializeField] private SpriteRenderer[] lipRenderers;
        [SerializeField] private SpriteRenderer expressionRenderer;
        [SerializeField] private ExpressionSpriteEntry[] expressionSprites;
        [SerializeField] private Transform mouthAnchor;
        [SerializeField] private Transform nostrilAnchor;
        [SerializeField] private Transform maskPullTipAnchor;
        [SerializeField] private LineRenderer mucusStrandRenderer;
        [SerializeField] private ParticleSystem mucusDropletBurst;
        [SerializeField] private float whipFadeRatePerSec = 0.04f;
        [SerializeField] private int mucusSegments = 10;

        private readonly Dictionary<BodyZone, float> _whipMarks = new Dictionary<BodyZone, float>();
        private readonly List<BodyZone> _whipZoneScratch = new List<BodyZone>();
        private MaterialPropertyBlock _mpb;
        private Vector2 _pinchCenter = new Vector2(0.5f, 0.5f);
        private Vector2 _pinchVector;
        private BodyZone? _activePinchZone;
        private float _faceFlush;
        private float _facePallor;
        private float _lipCyanosis;
        private float _gagExpressionHoldTimer;
        private bool _wasMucusActive;

        public ExpressionState CurrentExpression { get; private set; } = ExpressionState.Normal;
        public int SnapBurstCount { get; private set; }

        public void SetSkinRenderers(params SpriteRenderer[] renderers) => skinRenderers = renderers;

        public void BindRig(Transform poseRoot)
        {
            if (poseRoot == null)
            {
                return;
            }

            mouthAnchor = null;
            nostrilAnchor = null;
            expressionRenderer = null;
            mucusStrandRenderer = null;
            mucusDropletBurst = null;
            skinRenderers = Array.Empty<SpriteRenderer>();
            lipRenderers = Array.Empty<SpriteRenderer>();

            var skinList = new List<SpriteRenderer>();
            var lipList = new List<SpriteRenderer>();
            Transform[] all = poseRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform tr = all[i];
                string n = tr.name;
                if (n == "MouthAnchor") mouthAnchor = tr;
                else if (n == "NostrilAnchor") nostrilAnchor = tr;
                else if (n == "FaceBase") expressionRenderer = tr.GetComponent<SpriteRenderer>();
                else if (n == "MucusStrand") mucusStrandRenderer = tr.GetComponent<LineRenderer>();
                else if (n == "MucusDropletBurst") mucusDropletBurst = tr.GetComponent<ParticleSystem>();

                var sr = tr.GetComponent<SpriteRenderer>();
                if (sr == null)
                {
                    continue;
                }

                if (n == "UpperLip" || n == "LowerLip")
                {
                    lipList.Add(sr);
                }
                else if (!IsExcludedFromSkin(n))
                {
                    skinList.Add(sr);
                }
            }

            skinRenderers = skinList.ToArray();
            lipRenderers = lipList.ToArray();
        }

        public static BodyZone ResolveRendererZone(SpriteRenderer sr)
        {
            if (sr == null)
            {
                return BodyZone.Torso;
            }

            string n = sr.name;
            if (n == "Head" || n == "FaceBase" || n == "Jaw" || n == "EyelidL" || n == "EyelidR") return BodyZone.Face;
            if (n == "BreastLeft" || n == "ChestLeft") return BodyZone.ChestLeft;
            if (n == "BreastRight" || n == "ChestRight") return BodyZone.ChestRight;
            if (n == "Torso") return BodyZone.Torso;
            if (n == "Waist") return BodyZone.Waist;
            if (n == "Crotch") return BodyZone.Crotch;
            if (n == "Neck") return BodyZone.Neck;
            if (n == "ArmLeft" || n == "UpperArmL" || n == "ForearmL" || n == "HandL") return BodyZone.ArmLeft;
            if (n == "ArmRight" || n == "UpperArmR" || n == "ForearmR" || n == "HandR") return BodyZone.ArmRight;
            if (n == "LegLeft" || n == "ThighL" || n == "ShinL" || n == "FootL") return BodyZone.LegLeft;
            if (n == "LegRight" || n == "ThighR" || n == "ShinR" || n == "FootR") return BodyZone.LegRight;

            BodyZoneHitbox hitbox = sr.GetComponentInParent<BodyZoneHitbox>();
            if (hitbox != null)
            {
                return hitbox.Zone;
            }

            Transform p = sr.transform.parent;
            while (p != null)
            {
                if (p.name == "HandL" || p.name == "ForearmL" || p.name == "UpperArmL") return BodyZone.ArmLeft;
                if (p.name == "HandR" || p.name == "ForearmR" || p.name == "UpperArmR") return BodyZone.ArmRight;
                if (p.name == "ShinL" || p.name == "ThighL") return BodyZone.LegLeft;
                if (p.name == "ShinR" || p.name == "ThighR") return BodyZone.LegRight;
                p = p.parent;
            }

            return BodyZone.Torso;
        }

        private static bool IsFaceSkinRenderer(string n)
        {
            return n == "Head"
                || n == "FaceBase"
                || n == "Jaw"
                || n == "EyelidL"
                || n == "EyelidR";
        }

        public static bool IsExcludedFromSkin(string n)
        {
            return n == "Hair"
                || n == "MouthInterior"
                || n == "Tongue"
                || n == "UpperLip"
                || n == "LowerLip"
                || n == "InsertionVisual"
                || n.EndsWith("Overlay", StringComparison.Ordinal)
                || n.EndsWith("Backdrop", StringComparison.Ordinal)
                || n.StartsWith("RotorVisual", StringComparison.Ordinal)
                || n.StartsWith("EyeWhite", StringComparison.Ordinal)
                || n.StartsWith("Pupil", StringComparison.Ordinal)
                || n.StartsWith("EyeHighlight", StringComparison.Ordinal)
                || n.StartsWith("Brow", StringComparison.Ordinal);
        }

        public void SetFaceTone(float flush, float pallor, float lipCyanosis)
        {
            _faceFlush = Mathf.Clamp01(flush);
            _facePallor = Mathf.Clamp01(pallor);
            _lipCyanosis = Mathf.Clamp01(lipCyanosis);
        }

        public void SetPinchDeform(Vector2 uvCenter, Vector2 vector, BodyZone? zone = null)
        {
            _pinchCenter = uvCenter;
            _pinchVector = vector;
            _activePinchZone = zone;
        }

        public void AddWhipMark(BodyZone zone, float intensity)
        {
            if (intensity <= 0f)
            {
                return;
            }

            _whipMarks.TryGetValue(zone, out float current);
            _whipMarks[zone] = Mathf.Clamp01(current + intensity);
        }

        public float GetWhipMarkIntensity(BodyZone zone)
        {
            return _whipMarks.TryGetValue(zone, out float val) ? val : 0f;
        }

        public void TickVfx(
            float dt,
            in PhysiologySnapshot phys,
            EquipmentStateManager equip,
            MaskSystemController mask,
            ResidueManager residue)
        {
            if (dt > 0f)
            {
                DecayWhipMarks(dt);
                if (_gagExpressionHoldTimer > 0f)
                {
                    _gagExpressionHoldTimer = Mathf.Max(0f, _gagExpressionHoldTimer - dt);
                }
            }

            if (phys.GagTriggeredThisStep)
            {
                _gagExpressionHoldTimer = 0.6f;
            }

            UpdateSkinMaterial(phys, residue);
            UpdateExpression(phys);
            UpdateMucusStrand(equip, mask);
        }

        private void DecayWhipMarks(float dt)
        {
            if (_whipMarks.Count == 0 || whipFadeRatePerSec <= 0f)
            {
                return;
            }

            _whipZoneScratch.Clear();
            foreach (var key in _whipMarks.Keys)
            {
                _whipZoneScratch.Add(key);
            }

            float decay = whipFadeRatePerSec * dt;
            for (int i = 0; i < _whipZoneScratch.Count; i++)
            {
                BodyZone zone = _whipZoneScratch[i];
                float next = _whipMarks[zone] - decay;
                if (next <= 0f)
                {
                    _whipMarks.Remove(zone);
                }
                else
                {
                    _whipMarks[zone] = next;
                }
            }
        }

        private void UpdateSkinMaterial(in PhysiologySnapshot phys, ResidueManager residue)
        {
            bool hasSkin = skinRenderers != null && skinRenderers.Length > 0;
            bool hasLips = lipRenderers != null && lipRenderers.Length > 0;
            if (!hasSkin && !hasLips)
            {
                return;
            }

            if (_mpb == null)
            {
                _mpb = new MaterialPropertyBlock();
            }

            float arousal01 = Mathf.Clamp01(phys.Arousal / 100f);
            float asphyxiation01 = Mathf.Clamp01(phys.Asphyxiation / 100f);
            float breathing01 = Mathf.Clamp01(phys.BreathingIntensity / 100f);

            float blush = Mathf.Clamp01(arousal01 * 0.85f + phys.ClimaxIntensity * 0.35f + (phys.IsBegging ? 0.15f : 0f));
            float cyanosis = Mathf.Clamp01((asphyxiation01 - 0.35f) / 0.65f);

            float bodySweat = residue != null ? residue.GetTotalResidue(ResidueTarget.Body, ResidueKind.Sweat) : 0f;
            float bodyMucus = residue != null ? residue.GetTotalResidue(ResidueTarget.Body, ResidueKind.Mucus) : 0f;
            float bodyLoveJuice = residue != null ? residue.GetTotalResidue(ResidueTarget.Body, ResidueKind.LoveJuice) : 0f;

            float sweatGloss = Mathf.Clamp01(Mathf.Max(bodySweat, breathing01 * 0.35f));
            float bodyResidue = Mathf.Clamp01(Mathf.Max(bodySweat, Mathf.Max(bodyMucus, bodyLoveJuice)));

            if (hasSkin)
            {
                for (int i = 0; i < skinRenderers.Length; i++)
                {
                    SpriteRenderer sr = skinRenderers[i];
                    if (sr == null)
                    {
                        continue;
                    }

                    bool isFace = IsFaceSkinRenderer(sr.name);
                    BodyZone zone = ResolveRendererZone(sr);
                    float zoneWhip = GetWhipMarkIntensity(zone);
                    if (zone == BodyZone.Face)
                    {
                        zoneWhip = Mathf.Max(zoneWhip, GetWhipMarkIntensity(BodyZone.Head));
                    }

                    bool applyPinch = !_activePinchZone.HasValue
                        || _activePinchZone.Value == zone
                        || (zone == BodyZone.Face && (_activePinchZone.Value == BodyZone.Head || _activePinchZone.Value == BodyZone.Eyes || _activePinchZone.Value == BodyZone.Mouth));
                    Vector4 pinchVec = applyPinch ? new Vector4(_pinchVector.x, _pinchVector.y, 0f, 0f) : Vector4.zero;

                    sr.GetPropertyBlock(_mpb);
                    _mpb.SetFloat(BlushAmountId, blush);
                    _mpb.SetFloat(CyanosisTintId, cyanosis);
                    _mpb.SetFloat(FaceFlushAmountId, isFace ? _faceFlush : 0f);
                    _mpb.SetFloat(FacePallorAmountId, isFace ? _facePallor : 0f);
                    _mpb.SetFloat(LipCyanosisAmountId, 0f);
                    _mpb.SetFloat(SweatGlossId, sweatGloss);
                    _mpb.SetFloat(BodyResidueAmountId, bodyResidue);
                    _mpb.SetFloat(WhipMarkAmountId, zoneWhip);
                    _mpb.SetVector(PinchCenterId, new Vector4(_pinchCenter.x, _pinchCenter.y, 0f, 0f));
                    _mpb.SetVector(PinchVectorId, pinchVec);
                    sr.SetPropertyBlock(_mpb);
                }
            }

            if (hasLips)
            {
                for (int i = 0; i < lipRenderers.Length; i++)
                {
                    SpriteRenderer lip = lipRenderers[i];
                    if (lip == null)
                    {
                        continue;
                    }

                    lip.GetPropertyBlock(_mpb);
                    _mpb.SetFloat(FaceFlushAmountId, 0f);
                    _mpb.SetFloat(FacePallorAmountId, 0f);
                    _mpb.SetFloat(LipCyanosisAmountId, _lipCyanosis);
                    lip.SetPropertyBlock(_mpb);
                }
            }
        }

        private void UpdateExpression(in PhysiologySnapshot phys)
        {
            ExpressionState next = ResolveExpression(phys);
            CurrentExpression = next;

            if (expressionRenderer == null || expressionSprites == null)
            {
                return;
            }

            for (int i = 0; i < expressionSprites.Length; i++)
            {
                if (expressionSprites[i].State == next && expressionSprites[i].Sprite != null)
                {
                    expressionRenderer.sprite = expressionSprites[i].Sprite;
                    break;
                }
            }
        }

        private ExpressionState ResolveExpression(in PhysiologySnapshot phys)
        {
            if (phys.ConsciousnessState == ConsciousnessState.Unconscious)
            {
                return ExpressionState.Unconscious;
            }

            if (phys.ArousalState == ArousalState.Climax)
            {
                return ExpressionState.Climax;
            }

            if (_gagExpressionHoldTimer > 0f)
            {
                return ExpressionState.AgonyGag;
            }

            if (phys.ConsciousnessState == ConsciousnessState.Struggling)
            {
                return ExpressionState.Struggling;
            }

            if (phys.ArousalState == ArousalState.EdgeZone)
            {
                return ExpressionState.Edge;
            }

            if (phys.IsBegging)
            {
                return ExpressionState.Begging;
            }

            if (phys.ArousalState == ArousalState.Afterglow)
            {
                return ExpressionState.Afterglow;
            }

            if (phys.ConsciousnessState == ConsciousnessState.Gasping || GetPeakWhipMark() > 0.35f)
            {
                return ExpressionState.Endure;
            }

            if (phys.ArousalState == ArousalState.Stimulated)
            {
                return ExpressionState.Aroused;
            }

            return ExpressionState.Normal;
        }

        private void UpdateMucusStrand(EquipmentStateManager equip, MaskSystemController mask)
        {
            bool active = mask != null && mask.IsMucusStrandActive;
            float stretch = active ? mask.MucusStrandStretch : 0f;

            // Detect snap when hood progress crosses > 0.85 from an active stretched strand
            if (_wasMucusActive && !active)
            {
                float hoodProgress = equip != null ? equip.GetSlot(EquipSlot.HoodMask).Progress : 1f;
                if (hoodProgress > 0.85f)
                {
                    SnapBurstCount++;
                    if (mucusDropletBurst != null)
                    {
                        mucusDropletBurst.Emit(8);
                    }
                }
            }

            _wasMucusActive = active;

            if (mucusStrandRenderer == null)
            {
                return;
            }

            Transform origin = ResolveMucusOrigin(mask);
            mucusStrandRenderer.enabled = active && origin != null;
            if (!mucusStrandRenderer.enabled)
            {
                return;
            }

            Vector3 p0 = origin.position;
            Vector3 p2 = maskPullTipAnchor != null
                ? maskPullTipAnchor.position
                : p0 + new Vector3(0.06f, 0.15f + stretch * 0.65f, 0f);

            float sag = 0.08f + stretch * 0.16f;
            Vector3 p1 = Vector3.Lerp(p0, p2, 0.5f) + new Vector3(0f, -sag, 0f);

            int count = Mathf.Max(3, mucusSegments);
            if (mucusStrandRenderer.positionCount != count)
            {
                mucusStrandRenderer.positionCount = count;
            }

            float width = Mathf.Lerp(0.035f, 0.008f, stretch);
            mucusStrandRenderer.startWidth = width;
            mucusStrandRenderer.endWidth = width * 0.7f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)(count - 1);
                float u = 1f - t;
                Vector3 pos = (u * u) * p0 + (2f * u * t) * p1 + (t * t) * p2;
                mucusStrandRenderer.SetPosition(i, pos);
            }
        }

        private Transform ResolveMucusOrigin(MaskSystemController mask)
        {
            if (mask != null
                && mask.MouthInteriorAttachment == MaskMouthInteriorAttachment.None
                && mask.NasalAttachment == MaskNasalAttachment.NasalBreathingTube
                && nostrilAnchor != null)
            {
                return nostrilAnchor;
            }

            return mouthAnchor != null ? mouthAnchor : nostrilAnchor;
        }

        private float GetPeakWhipMark()
        {
            float peak = 0f;
            foreach (var kv in _whipMarks)
            {
                if (kv.Value > peak)
                {
                    peak = kv.Value;
                }
            }
            return peak;
        }
    }
}
