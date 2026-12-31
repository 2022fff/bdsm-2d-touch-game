using System;
using BDSMGame.Core.Poses;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace BDSMGame.Runtime.Camera
{
    [RequireComponent(typeof(UnityEngine.Camera))]
    public sealed class CameraRigController : MonoBehaviour
    {
        [SerializeField] private PoseProfileData activeProfile;
        [SerializeField] private float minOrthoSize = 1.2f;
        [SerializeField] private float maxOrthoSize = 7.5f;
        [SerializeField] private Vector2 panBounds = new Vector2(4.5f, 4.5f);
        [SerializeField] private float smoothSpeed = 10f;
        [SerializeField] private float wheelZoomSensitivity = 0.004f;

        private UnityEngine.Camera cam;
        private Vector2 targetPosition;
        private float targetOrthoSize = 5.2f;

        public PoseProfileData ActiveProfile => activeProfile;
        public float TargetOrthoSize => targetOrthoSize;
        public Vector2 TargetPosition => targetPosition;
        public Vector2 PanBounds => panBounds;
        public Func<bool> SuppressRightDragPan { get; set; }

        private void Awake()
        {
            EnsureCamera();
            if (activeProfile != null)
            {
                ApplyPreset(CameraPreset.Full, immediate: true);
            }
            else
            {
                targetPosition = ClampPan(transform.position);
                targetOrthoSize = Mathf.Clamp(cam.orthographicSize, minOrthoSize, maxOrthoSize);
            }
        }

        private void Update()
        {
            EnsureCamera();

            bool pointerOverUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            var mouse = Mouse.current;
            if (mouse != null && !pointerOverUi)
            {
                float scrollY = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scrollY) > 0.01f)
                {
                    ZoomBy(-scrollY * wheelZoomSensitivity);
                }

                bool allowRightPan = mouse.rightButton.isPressed && (SuppressRightDragPan == null || !SuppressRightDragPan());
                if (mouse.middleButton.isPressed || allowRightPan)
                {
                    Vector2 screenDelta = mouse.delta.ReadValue();
                    if (screenDelta.sqrMagnitude > 0f)
                    {
                        float worldUnitsPerPixel = (cam.orthographicSize * 2f) / Mathf.Max(1, Screen.height);
                        PanBy(-screenDelta * worldUnitsPerPixel);
                    }
                }
            }

            float t = 1f - Mathf.Exp(-Mathf.Max(0.01f, smoothSpeed) * Time.deltaTime);
            Vector3 pos = transform.position;
            pos.x = Mathf.Lerp(pos.x, targetPosition.x, t);
            pos.y = Mathf.Lerp(pos.y, targetPosition.y, t);
            transform.position = pos;
            cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, targetOrthoSize, t);
        }

        public void SetProfile(PoseProfileData profile, bool snapToFull = true)
        {
            activeProfile = profile;
            if (activeProfile != null && snapToFull)
            {
                ApplyPreset(CameraPreset.Full, immediate: true);
            }
        }

        public void ApplyPreset(CameraPreset preset, bool immediate = false)
        {
            if (activeProfile == null)
            {
                return;
            }

            EnsureCamera();
            CameraPresetSpec spec = activeProfile.GetCameraPreset(preset);
            targetPosition = ClampPan(spec.TargetOffset);
            targetOrthoSize = Mathf.Clamp(spec.OrthoSize, minOrthoSize, maxOrthoSize);

            if (immediate)
            {
                Vector3 pos = transform.position;
                transform.position = new Vector3(targetPosition.x, targetPosition.y, pos.z);
                cam.orthographicSize = targetOrthoSize;
            }
        }

        public void ZoomBy(float delta)
        {
            targetOrthoSize = Mathf.Clamp(targetOrthoSize + delta, minOrthoSize, maxOrthoSize);
        }

        public void PanBy(Vector2 worldDelta)
        {
            targetPosition = ClampPan(targetPosition + worldDelta);
        }

        private Vector2 ClampPan(Vector2 pos)
        {
            return new Vector2(
                Mathf.Clamp(pos.x, -panBounds.x, panBounds.x),
                Mathf.Clamp(pos.y, -panBounds.y, panBounds.y)
            );
        }

        private void EnsureCamera()
        {
            if (cam == null)
            {
                cam = GetComponent<UnityEngine.Camera>();
            }
            if (cam != null)
            {
                cam.orthographic = true;
            }
        }
    }
}
