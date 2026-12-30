using System.Collections.Generic;
using BDSMGame.Core.Animation;
using UnityEngine;

namespace BDSMGame.Runtime.Character
{
    public sealed class FacialRigController : MonoBehaviour
    {
        private struct PartBind
        {
            public Transform Transform;
            public SpriteRenderer Renderer;
            public Vector3 LocalPosition;
            public Quaternion LocalRotation;
            public Vector3 LocalScale;
            public Color BaseColor;

            public bool Valid => Transform != null;
        }

        private static readonly Color CyanosisLipColor = new Color(0.46f, 0.44f, 0.72f, 1f);

        private PartBind _browL;
        private PartBind _browR;
        private PartBind _eyeWhiteL;
        private PartBind _eyeWhiteR;
        private PartBind _pupilL;
        private PartBind _pupilR;
        private PartBind _eyeHighlightL;
        private PartBind _eyeHighlightR;
        private PartBind _eyelidL;
        private PartBind _eyelidR;
        private PartBind _faceFlushOverlay;
        private PartBind _mouthRoot;
        private PartBind _mouthInterior;
        private PartBind _tongue;
        private PartBind _upperLip;
        private PartBind _lowerLip;
        private PartBind _jaw;

        public FacialRigOutput LastOutput { get; private set; }

        public void BindRig(GameObject poseRoot)
        {
            ClearBindings();
            if (poseRoot == null)
            {
                return;
            }

            Transform searchRoot = FindFaceSearchRoot(poseRoot.transform);
            Transform[] all = searchRoot.GetComponentsInChildren<Transform>(true);
            var lookup = new Dictionary<string, Transform>(all.Length);
            for (int i = 0; i < all.Length; i++)
            {
                if (!lookup.ContainsKey(all[i].name))
                {
                    lookup[all[i].name] = all[i];
                }
            }

            _browL = Capture(lookup, "BrowL");
            _browR = Capture(lookup, "BrowR");
            _eyeWhiteL = Capture(lookup, "EyeWhiteL");
            _eyeWhiteR = Capture(lookup, "EyeWhiteR");
            _pupilL = Capture(lookup, "PupilL");
            _pupilR = Capture(lookup, "PupilR");
            _eyeHighlightL = Capture(lookup, "EyeHighlightL");
            _eyeHighlightR = Capture(lookup, "EyeHighlightR");
            _eyelidL = Capture(lookup, "EyelidL");
            _eyelidR = Capture(lookup, "EyelidR");
            _faceFlushOverlay = Capture(lookup, "FaceFlushOverlay");
            _mouthRoot = Capture(lookup, "MouthRoot");
            _mouthInterior = Capture(lookup, "MouthInterior");
            _tongue = Capture(lookup, "Tongue");
            _upperLip = Capture(lookup, "UpperLip");
            _lowerLip = Capture(lookup, "LowerLip");
            _jaw = Capture(lookup, "Jaw");
        }

        public void Apply(in FacialRigOutput output)
        {
            if (output.HasAnyNaN())
            {
                return;
            }

            LastOutput = output;

            ApplyBrow(_browL, output.BrowHeight, output.BrowAngle, sideSign: -1f);
            ApplyBrow(_browR, output.BrowHeight, output.BrowAngle, sideSign: 1f);

            ApplyPupil(_pupilL, output.EyeGazeOffset, output.EyeRollUp, output.PupilScale);
            ApplyPupil(_pupilR, output.EyeGazeOffset, output.EyeRollUp, output.PupilScale);

            ApplyAlpha(_eyeHighlightL, Mathf.Clamp01(output.EyeHighlightAlpha));
            ApplyAlpha(_eyeHighlightR, Mathf.Clamp01(output.EyeHighlightAlpha));

            ApplyEyelid(_eyelidL, output.EyelidOpen);
            ApplyEyelid(_eyelidR, output.EyelidOpen);

            float flushAlpha = Mathf.Clamp01(output.FaceFlush * (1f - output.FacePallor * 0.35f));
            ApplyAlpha(_faceFlushOverlay, flushAlpha);

            ApplyMouth(output);
        }

        private void ClearBindings()
        {
            _browL = default;
            _browR = default;
            _eyeWhiteL = default;
            _eyeWhiteR = default;
            _pupilL = default;
            _pupilR = default;
            _eyeHighlightL = default;
            _eyeHighlightR = default;
            _eyelidL = default;
            _eyelidR = default;
            _faceFlushOverlay = default;
            _mouthRoot = default;
            _mouthInterior = default;
            _tongue = default;
            _upperLip = default;
            _lowerLip = default;
            _jaw = default;
        }

        private static Transform FindFaceSearchRoot(Transform root)
        {
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name == "FaceBase")
                {
                    return all[i];
                }
            }
            return root;
        }

        private static PartBind Capture(Dictionary<string, Transform> lookup, string name)
        {
            if (!lookup.TryGetValue(name, out Transform tr) || tr == null)
            {
                return default;
            }

            var sr = tr.GetComponent<SpriteRenderer>();
            return new PartBind
            {
                Transform = tr,
                Renderer = sr,
                LocalPosition = tr.localPosition,
                LocalRotation = tr.localRotation,
                LocalScale = tr.localScale,
                BaseColor = sr != null ? sr.color : Color.white
            };
        }

        private static void ApplyBrow(in PartBind part, float height, float angle, float sideSign)
        {
            if (!part.Valid)
            {
                return;
            }

            part.Transform.localPosition = part.LocalPosition + new Vector3(0f, height * 0.045f, 0f);
            part.Transform.localRotation = part.LocalRotation * Quaternion.Euler(0f, 0f, sideSign * angle * 18f);
        }

        private static void ApplyPupil(in PartBind part, Vector2 gaze, float rollUp, float scale)
        {
            if (!part.Valid)
            {
                return;
            }

            part.Transform.localPosition = part.LocalPosition + new Vector3(
                gaze.x * 0.045f,
                gaze.y * 0.030f + rollUp * 0.042f,
                0f);
            part.Transform.localScale = part.LocalScale * scale;
        }

        private static void ApplyEyelid(in PartBind part, float eyelidOpen)
        {
            if (!part.Valid)
            {
                return;
            }

            float closure = Mathf.Clamp01(1f - eyelidOpen);
            float wideLift = Mathf.Max(0f, eyelidOpen - 1f);
            part.Transform.localPosition = part.LocalPosition + new Vector3(0f, -closure * 0.055f + wideLift * 0.03f, 0f);
            float yScale = Mathf.Lerp(0.35f, 1.85f, closure) * (1f - wideLift * 0.35f);
            part.Transform.localScale = new Vector3(part.LocalScale.x, part.LocalScale.y * yScale, part.LocalScale.z);
        }

        private void ApplyMouth(in FacialRigOutput output)
        {
            float open = Mathf.Clamp01(output.MouthOpen);
            float widthScale = 1f + output.MouthWidth * 0.32f;
            float stretch = Mathf.Clamp01(output.LipStretch);
            float cyanosis = Mathf.Clamp01(output.LipCyanosis);
            float tongueOut = Mathf.Clamp01(output.TongueOut);

            if (_mouthRoot.Valid)
            {
                _mouthRoot.Transform.localScale = new Vector3(
                    _mouthRoot.LocalScale.x * widthScale,
                    _mouthRoot.LocalScale.y * (1f + stretch * 0.18f),
                    _mouthRoot.LocalScale.z);
            }

            if (_upperLip.Valid)
            {
                _upperLip.Transform.localPosition = _upperLip.LocalPosition + new Vector3(0f, open * 0.038f + stretch * 0.012f, 0f);
                _upperLip.Transform.localScale = new Vector3(
                    _upperLip.LocalScale.x,
                    _upperLip.LocalScale.y * (1f + stretch * 0.25f),
                    _upperLip.LocalScale.z);
                ApplyLipCyanosis(_upperLip, cyanosis);
            }

            if (_lowerLip.Valid)
            {
                _lowerLip.Transform.localPosition = _lowerLip.LocalPosition + new Vector3(0f, -open * 0.058f - stretch * 0.015f, 0f);
                _lowerLip.Transform.localScale = new Vector3(
                    _lowerLip.LocalScale.x,
                    _lowerLip.LocalScale.y * (1f + stretch * 0.25f),
                    _lowerLip.LocalScale.z);
                ApplyLipCyanosis(_lowerLip, cyanosis);
            }

            if (_jaw.Valid)
            {
                _jaw.Transform.localPosition = _jaw.LocalPosition + new Vector3(0f, -open * 0.065f, 0f);
            }

            if (_mouthInterior.Valid)
            {
                _mouthInterior.Transform.localScale = new Vector3(
                    _mouthInterior.LocalScale.x * Mathf.Lerp(0.65f, 1.05f, open),
                    _mouthInterior.LocalScale.y * Mathf.Lerp(0.10f, 1.45f, open),
                    _mouthInterior.LocalScale.z);
                ApplyAlpha(_mouthInterior, Mathf.Clamp01(open * 3.0f));
            }

            if (_tongue.Valid)
            {
                _tongue.Transform.localPosition = _tongue.LocalPosition + new Vector3(0f, -tongueOut * 0.075f, 0f);
                _tongue.Transform.localScale = new Vector3(
                    _tongue.LocalScale.x * Mathf.Lerp(0.6f, 1.05f, tongueOut),
                    _tongue.LocalScale.y * Mathf.Lerp(0.05f, 1.35f, tongueOut),
                    _tongue.LocalScale.z);
                ApplyAlpha(_tongue, Mathf.Clamp01(tongueOut * 2.5f));
            }
        }

        private static void ApplyAlpha(in PartBind part, float alpha01)
        {
            if (part.Renderer == null)
            {
                return;
            }

            Color c = part.BaseColor;
            c.a = part.BaseColor.a * alpha01;
            part.Renderer.color = c;
        }

        private static void ApplyLipCyanosis(in PartBind part, float cyanosis01)
        {
            if (part.Renderer == null)
            {
                return;
            }

            Color target = new Color(CyanosisLipColor.r, CyanosisLipColor.g, CyanosisLipColor.b, part.BaseColor.a);
            part.Renderer.color = Color.Lerp(part.BaseColor, target, cyanosis01 * 0.75f);
        }
    }
}
