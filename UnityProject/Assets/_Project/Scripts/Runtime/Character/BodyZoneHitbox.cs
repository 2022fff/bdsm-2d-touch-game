using BDSMGame.Core.Physiology;
using UnityEngine;

namespace BDSMGame.Runtime.Character
{
    [RequireComponent(typeof(Collider2D))]
    public sealed class BodyZoneHitbox : MonoBehaviour
    {
        [SerializeField] private BodyZone zone;

        public BodyZone Zone
        {
            get => zone;
            set => zone = value;
        }

        public Vector2 LocalPinchOffset { get; set; }

        public void ApplyPinchDisplacement(Vector2 localDelta, float maxOffset = 0.25f)
        {
            LocalPinchOffset = Vector2.ClampMagnitude(LocalPinchOffset + localDelta, Mathf.Max(0f, maxOffset));
        }

        public void DecayPinch(float dt, float returnSpeed = 12f)
        {
            if (dt <= 0f || LocalPinchOffset.sqrMagnitude <= 0f)
            {
                return;
            }

            float t = 1f - Mathf.Exp(-Mathf.Max(0f, returnSpeed) * dt);
            LocalPinchOffset = Vector2.Lerp(LocalPinchOffset, Vector2.zero, t);
            if (LocalPinchOffset.sqrMagnitude < 1e-8f)
            {
                LocalPinchOffset = Vector2.zero;
            }
        }
    }
}
