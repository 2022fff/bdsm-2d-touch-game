using UnityEngine;

namespace BDSMGame.Core.Physics
{
    public enum HangingAttachmentKind
    {
        None,
        NasalTube,
        Mouthpiece,
        InnerDildo
    }

    internal static class PhysicsMath
    {
        public static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        public static Vector2 SanitizeVec(Vector2 v) =>
            new Vector2(IsFinite(v.x) ? v.x : 0f, IsFinite(v.y) ? v.y : 0f);
    }

    public sealed class SoftMaskMeshSim
    {
        private struct DistanceConstraint
        {
            public int A;
            public int B;
            public float RestLength;
            public float Stiffness;
        }

        private const float MaxSubstep = 1f / 60f;
        private const float SoftGravity = -9.8f * 1.15f;
        private const float SoftDamping = 0.94f;
        private const int ConstraintIterations = 4;

        private readonly float _width;
        private readonly float _height;
        private readonly Vector2[] _prevPositions;
        private readonly Vector2[] _restLocal;
        private readonly Vector2[] _normUV;
        private readonly float[] _invMass;
        private readonly DistanceConstraint[] _constraints;

        private Vector2 _lastGrabPos;
        private bool _hasLastGrab;
        private float _rigidTiltRad;

        public int Cols { get; }
        public int Rows { get; }
        public int NodeCount => Cols * Rows;
        public Vector2[] Positions { get; }
        public float DroopAmount { get; private set; }
        public bool IsRigid { get; set; }

        public SoftMaskMeshSim(float width = 1.1f, float height = 1.25f, int cols = 5, int rows = 5)
        {
            Cols = Mathf.Max(2, cols);
            Rows = Mathf.Max(2, rows);
            _width = Mathf.Max(0.05f, PhysicsMath.IsFinite(width) ? width : 1.1f);
            _height = Mathf.Max(0.05f, PhysicsMath.IsFinite(height) ? height : 1.25f);

            int count = NodeCount;
            Positions = new Vector2[count];
            _prevPositions = new Vector2[count];
            _restLocal = new Vector2[count];
            _normUV = new Vector2[count];
            _invMass = new float[count];

            for (int r = 0; r < Rows; r++)
            {
                float v = (float)r / (Rows - 1) * 2f - 1f;
                for (int c = 0; c < Cols; c++)
                {
                    float u = (float)c / (Cols - 1) * 2f - 1f;
                    int idx = r * Cols + c;
                    _normUV[idx] = new Vector2(u, v);
                    _restLocal[idx] = new Vector2(u * (_width * 0.5f), v * (_height * 0.5f));
                }
            }

            int horizCount = (Cols - 1) * Rows;
            int vertCount = Cols * (Rows - 1);
            int shearCount = 2 * (Cols - 1) * (Rows - 1);
            _constraints = new DistanceConstraint[horizCount + vertCount + shearCount];

            int k = 0;
            for (int r = 0; r < Rows; r++)
            {
                for (int c = 0; c < Cols - 1; c++)
                {
                    k = AddConstraint(k, r * Cols + c, r * Cols + c + 1, 0.85f);
                }
            }

            for (int r = 0; r < Rows - 1; r++)
            {
                for (int c = 0; c < Cols; c++)
                {
                    k = AddConstraint(k, r * Cols + c, (r + 1) * Cols + c, 0.85f);
                }
            }

            for (int r = 0; r < Rows - 1; r++)
            {
                for (int c = 0; c < Cols - 1; c++)
                {
                    int bl = r * Cols + c;
                    int br = bl + 1;
                    int tl = (r + 1) * Cols + c;
                    int tr = tl + 1;
                    k = AddConstraint(k, bl, tr, 0.40f);
                    k = AddConstraint(k, br, tl, 0.40f);
                }
            }

            ResetAt(Vector2.zero);
        }

        private int AddConstraint(int index, int a, int b, float stiffness)
        {
            _constraints[index] = new DistanceConstraint
            {
                A = a,
                B = b,
                RestLength = Vector2.Distance(_restLocal[a], _restLocal[b]),
                Stiffness = stiffness
            };
            return index + 1;
        }

        public void ResetAt(Vector2 center)
        {
            Vector2 safeCenter = PhysicsMath.SanitizeVec(center);
            for (int i = 0; i < NodeCount; i++)
            {
                Positions[i] = safeCenter + _restLocal[i];
                _prevPositions[i] = Positions[i];
            }

            _lastGrabPos = safeCenter;
            _hasLastGrab = false;
            _rigidTiltRad = 0f;
            DroopAmount = 0f;
        }

        public void Step(
            float dt,
            Vector2 grabWorldPos,
            bool isGrabbingTop,
            float fitProgress01,
            Vector2 headCenter,
            Vector2 headRadii,
            bool rollFromBottom)
        {
            if (!PhysicsMath.IsFinite(dt) || dt <= 0f)
            {
                return;
            }

            grabWorldPos = PhysicsMath.SanitizeVec(grabWorldPos);
            headCenter = PhysicsMath.SanitizeVec(headCenter);
            headRadii = new Vector2(
                Mathf.Max(0.05f, PhysicsMath.IsFinite(headRadii.x) ? headRadii.x : 0.55f),
                Mathf.Max(0.05f, PhysicsMath.IsFinite(headRadii.y) ? headRadii.y : 0.7f));
            float fit = Mathf.Clamp01(PhysicsMath.IsFinite(fitProgress01) ? fitProgress01 : 0f);

            float clampedDt = Mathf.Min(dt, 0.5f);
            int substeps = Mathf.Max(1, Mathf.CeilToInt(clampedDt / MaxSubstep));
            float h = clampedDt / substeps;
            Vector2 startGrab = _hasLastGrab ? _lastGrabPos : grabWorldPos;

            if (IsRigid)
            {
                StepRigid(clampedDt, grabWorldPos, startGrab, fit, headCenter);
                _lastGrabPos = grabWorldPos;
                _hasLastGrab = true;
                return;
            }

            int grabRow = isGrabbingTop ? Rows - 1 : 0;
            float pinT = Mathf.Clamp01((fit - 0.05f) / 0.50f);
            float basePin = 1f - (pinT * pinT * (3f - 2f * pinT));

            for (int s = 0; s < substeps; s++)
            {
                Vector2 stepGrab = Vector2.Lerp(startGrab, grabWorldPos, (s + 1f) / substeps);
                IntegrateSoftSubstep(h, stepGrab, grabRow, basePin, fit, headCenter, headRadii, rollFromBottom);
            }

            float minY = float.MaxValue;
            for (int i = 0; i < NodeCount; i++)
            {
                if (Positions[i].y < minY)
                {
                    minY = Positions[i].y;
                }
            }

            float hangRatio = Mathf.Clamp01((grabWorldPos.y - minY) / (_height * 1.1f));
            DroopAmount = hangRatio * (1f - fit);

            _lastGrabPos = grabWorldPos;
            _hasLastGrab = true;
        }

        private void StepRigid(float dt, Vector2 grabWorldPos, Vector2 startGrab, float fit, Vector2 headCenter)
        {
            float velX = _hasLastGrab ? (grabWorldPos.x - startGrab.x) / dt : 0f;
            float targetTilt = Mathf.Clamp(-velX * 0.04f, -0.25f, 0.25f) * (1f - fit);
            float blend = 1f - Mathf.Exp(-12f * dt);
            _rigidTiltRad = Mathf.Lerp(_rigidTiltRad, targetTilt, blend);

            float cos = Mathf.Cos(_rigidTiltRad);
            float sin = Mathf.Sin(_rigidTiltRad);
            Vector2 center = Vector2.Lerp(grabWorldPos, headCenter, fit);

            for (int i = 0; i < NodeCount; i++)
            {
                Vector2 local = _restLocal[i];
                Vector2 rotated = new Vector2(local.x * cos - local.y * sin, local.x * sin + local.y * cos);
                Positions[i] = center + rotated;
                _prevPositions[i] = Positions[i];
            }

            DroopAmount = 0f;
        }

        private void IntegrateSoftSubstep(
            float h,
            Vector2 stepGrab,
            int grabRow,
            float basePin,
            float fit,
            Vector2 headCenter,
            Vector2 headRadii,
            bool rollFromBottom)
        {
            float gravityStep = SoftGravity * h * h;
            for (int i = 0; i < NodeCount; i++)
            {
                Vector2 vel = (Positions[i] - _prevPositions[i]) * SoftDamping;
                _prevPositions[i] = Positions[i];
                Positions[i] = new Vector2(Positions[i].x + vel.x, Positions[i].y + vel.y + gravityStep);
            }

            ApplyAnchorAndHeadTargets(stepGrab, grabRow, basePin, fit, headCenter, headRadii, rollFromBottom, updateMass: true);

            for (int iter = 0; iter < ConstraintIterations; iter++)
            {
                for (int k = 0; k < _constraints.Length; k++)
                {
                    DistanceConstraint c = _constraints[k];
                    float wA = _invMass[c.A];
                    float wB = _invMass[c.B];
                    float wSum = wA + wB;
                    if (wSum <= 1e-5f)
                    {
                        continue;
                    }

                    Vector2 delta = Positions[c.B] - Positions[c.A];
                    float dist = delta.magnitude;
                    if (dist <= c.RestLength || dist <= 1e-6f)
                    {
                        // Cloth resists stretching but folds freely under compression.
                        continue;
                    }

                    Vector2 offset = delta * ((dist - c.RestLength) / dist * c.Stiffness / wSum);
                    Positions[c.A] += offset * wA;
                    Positions[c.B] -= offset * wB;
                }
            }

            ApplyAnchorAndHeadTargets(stepGrab, grabRow, basePin, fit, headCenter, headRadii, rollFromBottom, updateMass: false);
        }

        private void ApplyAnchorAndHeadTargets(
            Vector2 stepGrab,
            int grabRow,
            float basePin,
            float fit,
            Vector2 headCenter,
            Vector2 headRadii,
            bool rollFromBottom,
            bool updateMass)
        {
            for (int r = 0; r < Rows; r++)
            {
                float tRow = (float)r / (Rows - 1);
                float rowFit = rollFromBottom
                    ? Mathf.Clamp01(fit * 1.45f - tRow * 0.45f)
                    : Mathf.Clamp01(fit * 1.45f - (1f - tRow) * 0.45f);
                float headPull = rowFit * rowFit;
                float effectivePin = r == grabRow ? basePin * (1f - headPull) : 0f;
                float rimFlareX = rollFromBottom ? Mathf.Sin(rowFit * Mathf.PI) * 0.14f * headRadii.x : 0f;

                for (int c = 0; c < Cols; c++)
                {
                    int idx = r * Cols + c;
                    Vector2 uv = _normUV[idx];

                    if (effectivePin > 0.001f)
                    {
                        Vector2 grabTarget = stepGrab + new Vector2(_restLocal[idx].x * 0.55f, 0f);
                        Positions[idx] = effectivePin >= 0.999f
                            ? grabTarget
                            : Vector2.Lerp(Positions[idx], grabTarget, effectivePin * 0.65f);
                    }

                    if (headPull > 0.001f)
                    {
                        float xScale = Mathf.Sqrt(Mathf.Max(0.14f, 1f - 0.80f * uv.y * uv.y));
                        Vector2 headTarget = new Vector2(
                            headCenter.x + uv.x * headRadii.x * xScale + rimFlareX * Mathf.Sign(uv.x),
                            headCenter.y + uv.y * headRadii.y);
                        float pullAlpha = fit >= 0.999f ? 0.55f : Mathf.Min(1f, headPull * 0.45f);
                        Positions[idx] = Vector2.Lerp(Positions[idx], headTarget, pullAlpha);
                    }

                    if (updateMass)
                    {
                        _invMass[idx] = Mathf.Clamp01(1f - Mathf.Max(effectivePin, headPull * 0.85f));
                    }
                }
            }
        }

        public bool HasAnyNaN()
        {
            if (float.IsNaN(DroopAmount) || float.IsInfinity(DroopAmount))
            {
                return true;
            }

            for (int i = 0; i < NodeCount; i++)
            {
                if (!PhysicsMath.IsFinite(Positions[i].x) || !PhysicsMath.IsFinite(Positions[i].y))
                {
                    return true;
                }
            }

            return false;
        }
    }

    public sealed class HangingAttachmentChainSim
    {
        private const float MaxSubstep = 1f / 60f;
        private const int ConstraintIterations = 5;

        private readonly Vector2[] _prevNodes;
        private float _totalLength;
        private float _damping;
        private float _gravityScale;
        private float _bendStiffness;
        private Vector2 _lastAnchor;
        private bool _hasLastAnchor;

        public HangingAttachmentKind Kind { get; private set; }
        public int SegmentCount { get; }
        public Vector2[] Nodes { get; }
        public float SwingAngleDeg { get; private set; }
        public float InsertionGuideBlend { get; private set; }

        public HangingAttachmentChainSim(HangingAttachmentKind kind, int segments = 6)
        {
            SegmentCount = Mathf.Max(2, segments);
            Nodes = new Vector2[SegmentCount + 1];
            _prevNodes = new Vector2[SegmentCount + 1];
            Configure(kind);
            ResetAtAnchor(Vector2.zero);
        }

        public void Configure(HangingAttachmentKind kind)
        {
            Kind = kind;
            switch (kind)
            {
                case HangingAttachmentKind.NasalTube:
                    _totalLength = 0.95f;
                    _damping = 0.97f;
                    _gravityScale = 0.9f;
                    _bendStiffness = 0.08f;
                    break;
                case HangingAttachmentKind.Mouthpiece:
                    _totalLength = 0.38f;
                    _damping = 0.93f;
                    _gravityScale = 1.0f;
                    _bendStiffness = 0.35f;
                    break;
                case HangingAttachmentKind.InnerDildo:
                    _totalLength = 0.68f;
                    _damping = 0.95f;
                    _gravityScale = 1.35f;
                    _bendStiffness = 0.65f;
                    break;
                default:
                    _totalLength = 0f;
                    _damping = 0.9f;
                    _gravityScale = 1f;
                    _bendStiffness = 0f;
                    break;
            }
        }

        public void ResetAtAnchor(Vector2 anchorWorldPos)
        {
            Vector2 safeAnchor = PhysicsMath.SanitizeVec(anchorWorldPos);
            float segLen = _totalLength / SegmentCount;
            for (int i = 0; i <= SegmentCount; i++)
            {
                Nodes[i] = safeAnchor + new Vector2(0f, -segLen * i);
                _prevNodes[i] = Nodes[i];
            }

            _lastAnchor = safeAnchor;
            _hasLastAnchor = false;
            SwingAngleDeg = 0f;
            InsertionGuideBlend = 0f;
        }

        public void Step(
            float dt,
            Vector2 anchorWorldPos,
            float insertionBlend01,
            Vector2 entryPointWorldPos,
            Vector2 deepTargetWorldPos)
        {
            if (!PhysicsMath.IsFinite(dt) || dt <= 0f)
            {
                return;
            }

            anchorWorldPos = PhysicsMath.SanitizeVec(anchorWorldPos);
            entryPointWorldPos = PhysicsMath.SanitizeVec(entryPointWorldPos);
            deepTargetWorldPos = PhysicsMath.SanitizeVec(deepTargetWorldPos);
            float blend = Mathf.Clamp01(PhysicsMath.IsFinite(insertionBlend01) ? insertionBlend01 : 0f);
            InsertionGuideBlend = blend;

            if (Kind == HangingAttachmentKind.None)
            {
                for (int i = 0; i <= SegmentCount; i++)
                {
                    Nodes[i] = anchorWorldPos;
                    _prevNodes[i] = anchorWorldPos;
                }
                _lastAnchor = anchorWorldPos;
                _hasLastAnchor = true;
                SwingAngleDeg = 0f;
                return;
            }

            float clampedDt = Mathf.Min(dt, 0.5f);
            int substeps = Mathf.Max(1, Mathf.CeilToInt(clampedDt / MaxSubstep));
            float h = clampedDt / substeps;
            float segLen = _totalLength / SegmentCount;
            Vector2 startAnchor = _hasLastAnchor ? _lastAnchor : anchorWorldPos;

            for (int s = 0; s < substeps; s++)
            {
                Vector2 stepAnchor = Vector2.Lerp(startAnchor, anchorWorldPos, (s + 1f) / substeps);
                StepSubstep(h, stepAnchor, segLen, blend, entryPointWorldPos, deepTargetWorldPos);
            }

            Vector2 tipDelta = Nodes[SegmentCount] - Nodes[0];
            SwingAngleDeg = tipDelta.sqrMagnitude > 1e-8f
                ? Mathf.Atan2(tipDelta.x, -tipDelta.y) * Mathf.Rad2Deg
                : 0f;

            _lastAnchor = anchorWorldPos;
            _hasLastAnchor = true;
        }

        private void StepSubstep(
            float h,
            Vector2 stepAnchor,
            float segLen,
            float blend,
            Vector2 entryPoint,
            Vector2 deepTarget)
        {
            float gravityStep = -9.8f * _gravityScale * h * h;
            for (int i = 1; i <= SegmentCount; i++)
            {
                Vector2 vel = (Nodes[i] - _prevNodes[i]) * _damping;
                _prevNodes[i] = Nodes[i];
                Vector2 pos = new Vector2(Nodes[i].x + vel.x, Nodes[i].y + vel.y + gravityStep);

                if (_bendStiffness > 0f && i >= 2)
                {
                    Vector2 prevDir = Nodes[i - 1] - Nodes[i - 2];
                    if (prevDir.sqrMagnitude > 1e-8f)
                    {
                        Vector2 straightTarget = Nodes[i - 1] + prevDir.normalized * segLen;
                        pos = Vector2.Lerp(pos, straightTarget, _bendStiffness * 0.12f * (1f - blend));
                    }
                }

                Nodes[i] = pos;
            }

            Nodes[0] = stepAnchor;
            _prevNodes[0] = stepAnchor;

            for (int iter = 0; iter < ConstraintIterations; iter++)
            {
                Nodes[0] = stepAnchor;
                for (int i = 1; i <= SegmentCount; i++)
                {
                    Vector2 delta = Nodes[i] - Nodes[i - 1];
                    float dist = delta.magnitude;
                    Vector2 dir = dist > 1e-6f ? delta / dist : Vector2.down;
                    float err = dist - segLen;

                    if (i == 1)
                    {
                        Nodes[i] -= dir * err;
                    }
                    else
                    {
                        Vector2 half = dir * (err * 0.5f);
                        Nodes[i - 1] += half;
                        Nodes[i] -= half;
                    }
                }
            }

            if (blend > 0f)
            {
                for (int i = 1; i <= SegmentCount; i++)
                {
                    float t = (float)i / SegmentCount;
                    float invT = 1f - t;
                    Vector2 curvePoint = invT * invT * stepAnchor
                        + 2f * invT * t * entryPoint
                        + t * t * deepTarget;
                    float guideWeight = blend * (0.25f + 0.75f * t) * 0.45f;
                    Nodes[i] = Vector2.Lerp(Nodes[i], curvePoint, Mathf.Min(1f, guideWeight));
                }
            }
        }

        public bool HasAnyNaN()
        {
            if (!PhysicsMath.IsFinite(SwingAngleDeg) || !PhysicsMath.IsFinite(InsertionGuideBlend))
            {
                return true;
            }

            for (int i = 0; i <= SegmentCount; i++)
            {
                if (!PhysicsMath.IsFinite(Nodes[i].x) || !PhysicsMath.IsFinite(Nodes[i].y))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
