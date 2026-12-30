using System;
using UnityEngine;

namespace BDSMGame.Core.Poses
{
    public enum PoseId
    {
        XFrameRestraint,
        ChairSpread,
        StandingRestraint,
        FreeStanding
    }

    public enum CameraPreset
    {
        Full,
        Face,
        Chest,
        Lower
    }

    [Serializable]
    public struct CameraPresetSpec
    {
        public CameraPreset Preset;
        public Vector2 TargetOffset;
        public float OrthoSize;
    }

    [CreateAssetMenu(menuName = "BDSMGame/Pose Profile")]
    public sealed class PoseProfileData : ScriptableObject
    {
        public PoseId PoseId;
        public bool ArmsRestrainedByPose;
        public bool LegsRestrainedByPose;
        public Vector2 MasterCanvasSize = new Vector2(2048f, 3072f);
        public CameraPresetSpec[] CameraPresets = Array.Empty<CameraPresetSpec>();
        public Vector2[] IkAnchorNormalizedPositions = Array.Empty<Vector2>();

        public void InitializeDefaults(PoseId id)
        {
            PoseId = id;
            MasterCanvasSize = new Vector2(2048f, 3072f);

            switch (id)
            {
                case PoseId.XFrameRestraint:
                    ArmsRestrainedByPose = true;
                    LegsRestrainedByPose = true;
                    IkAnchorNormalizedPositions = new[]
                    {
                        new Vector2(0.15f, 0.85f),
                        new Vector2(0.85f, 0.85f),
                        new Vector2(0.25f, 0.12f),
                        new Vector2(0.75f, 0.12f)
                    };
                    break;
                case PoseId.ChairSpread:
                    ArmsRestrainedByPose = true;
                    LegsRestrainedByPose = true;
                    IkAnchorNormalizedPositions = new[]
                    {
                        new Vector2(0.22f, 0.62f),
                        new Vector2(0.78f, 0.62f),
                        new Vector2(0.20f, 0.22f),
                        new Vector2(0.80f, 0.22f)
                    };
                    break;
                case PoseId.StandingRestraint:
                    ArmsRestrainedByPose = true;
                    LegsRestrainedByPose = false;
                    IkAnchorNormalizedPositions = new[]
                    {
                        new Vector2(0.42f, 0.90f),
                        new Vector2(0.58f, 0.90f),
                        new Vector2(0.42f, 0.08f),
                        new Vector2(0.58f, 0.08f)
                    };
                    break;
                case PoseId.FreeStanding:
                    ArmsRestrainedByPose = false;
                    LegsRestrainedByPose = false;
                    IkAnchorNormalizedPositions = new[]
                    {
                        new Vector2(0.32f, 0.50f),
                        new Vector2(0.68f, 0.50f),
                        new Vector2(0.42f, 0.08f),
                        new Vector2(0.58f, 0.08f)
                    };
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(id), id, "Unsupported PoseId.");
            }

            CameraPresets = new[]
            {
                new CameraPresetSpec { Preset = CameraPreset.Full, TargetOffset = new Vector2(0f, 0f), OrthoSize = 5.2f },
                new CameraPresetSpec { Preset = CameraPreset.Face, TargetOffset = new Vector2(0f, 3.0f), OrthoSize = 1.6f },
                new CameraPresetSpec { Preset = CameraPreset.Chest, TargetOffset = new Vector2(0f, 1.35f), OrthoSize = 2.0f },
                new CameraPresetSpec { Preset = CameraPreset.Lower, TargetOffset = new Vector2(0f, -1.1f), OrthoSize = 2.2f }
            };
        }

        public CameraPresetSpec GetCameraPreset(CameraPreset preset)
        {
            if (CameraPresets != null)
            {
                for (int i = 0; i < CameraPresets.Length; i++)
                {
                    if (CameraPresets[i].Preset == preset)
                    {
                        return CameraPresets[i];
                    }
                }
            }

            throw new ArgumentOutOfRangeException(nameof(preset), preset, $"CameraPreset '{preset}' is not defined on '{name}'.");
        }
    }
}
