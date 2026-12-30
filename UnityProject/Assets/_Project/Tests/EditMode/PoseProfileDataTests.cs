using System;
using System.Linq;
using BDSMGame.Core.Physiology;
using BDSMGame.Core.Poses;
using BDSMGame.Runtime.Camera;
using BDSMGame.Runtime.Character;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BDSMGame.Tests.EditMode
{
    public class PoseProfileDataTests
    {
        [Test]
        public void GetPreset_ReturnsExactSpec_ForAllFourCameraPresets()
        {
            var profile = ScriptableObject.CreateInstance<PoseProfileData>();
            try
            {
                profile.InitializeDefaults(PoseId.XFrameRestraint);

                Assert.That(profile.PoseId, Is.EqualTo(PoseId.XFrameRestraint));
                Assert.That(profile.ArmsRestrainedByPose, Is.True);
                Assert.That(profile.LegsRestrainedByPose, Is.True);
                Assert.That(profile.MasterCanvasSize, Is.EqualTo(new Vector2(2048f, 3072f)));

                var full = profile.GetCameraPreset(CameraPreset.Full);
                var face = profile.GetCameraPreset(CameraPreset.Face);
                var chest = profile.GetCameraPreset(CameraPreset.Chest);
                var lower = profile.GetCameraPreset(CameraPreset.Lower);

                Assert.That(full.Preset, Is.EqualTo(CameraPreset.Full));
                Assert.That(face.Preset, Is.EqualTo(CameraPreset.Face));
                Assert.That(chest.Preset, Is.EqualTo(CameraPreset.Chest));
                Assert.That(lower.Preset, Is.EqualTo(CameraPreset.Lower));

                Assert.That(face.OrthoSize, Is.LessThan(full.OrthoSize));
                Assert.That(chest.OrthoSize, Is.LessThan(full.OrthoSize));
                Assert.That(lower.OrthoSize, Is.LessThan(full.OrthoSize));
                Assert.That(face.TargetOffset.y, Is.GreaterThan(chest.TargetOffset.y));
                Assert.That(chest.TargetOffset.y, Is.GreaterThan(lower.TargetOffset.y));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void GetCameraPreset_ThrowsArgumentOutOfRange_WhenMissing()
        {
            var profile = ScriptableObject.CreateInstance<PoseProfileData>();
            try
            {
                profile.CameraPresets = Array.Empty<CameraPresetSpec>();
                Assert.Throws<ArgumentOutOfRangeException>(() => profile.GetCameraPreset(CameraPreset.Full));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void InitializeDefaults_SetsExpectedRestraintFlags_ForAllFourPoses()
        {
            var expected = new (PoseId id, bool arms, bool legs)[]
            {
                (PoseId.XFrameRestraint, true, true),
                (PoseId.ChairSpread, true, true),
                (PoseId.StandingRestraint, true, false),
                (PoseId.FreeStanding, false, false),
            };

            foreach (var (id, arms, legs) in expected)
            {
                var profile = ScriptableObject.CreateInstance<PoseProfileData>();
                try
                {
                    profile.InitializeDefaults(id);
                    Assert.That(profile.PoseId, Is.EqualTo(id));
                    Assert.That(profile.ArmsRestrainedByPose, Is.EqualTo(arms), $"Arms mismatch for {id}");
                    Assert.That(profile.LegsRestrainedByPose, Is.EqualTo(legs), $"Legs mismatch for {id}");
                    Assert.That(profile.CameraPresets.Length, Is.EqualTo(4), $"Preset count mismatch for {id}");
                    Assert.That(profile.IkAnchorNormalizedPositions.Length, Is.EqualTo(4), $"IK anchors mismatch for {id}");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(profile);
                }
            }
        }

        [Test]
        public void BodyZoneHitbox_ClampsAndDecaysPinchOffset()
        {
            var go = new GameObject("ChestHitbox");
            try
            {
                go.AddComponent<BoxCollider2D>();
                var hitbox = go.AddComponent<BodyZoneHitbox>();
                hitbox.Zone = BodyZone.ChestLeft;

                Assert.That(hitbox.Zone, Is.EqualTo(BodyZone.ChestLeft));
                Assert.That(hitbox.LocalPinchOffset, Is.EqualTo(Vector2.zero));

                hitbox.ApplyPinchDisplacement(new Vector2(2f, 0f), 0.25f);
                Assert.That(hitbox.LocalPinchOffset.magnitude, Is.EqualTo(0.25f).Within(1e-4f));

                float before = hitbox.LocalPinchOffset.magnitude;
                hitbox.DecayPinch(0.1f, 12f);
                Assert.That(hitbox.LocalPinchOffset.magnitude, Is.LessThan(before));
                Assert.That(hitbox.LocalPinchOffset.magnitude, Is.GreaterThan(0f));

                for (int i = 0; i < 60; i++)
                {
                    hitbox.DecayPinch(0.1f, 12f);
                }
                Assert.That(hitbox.LocalPinchOffset.magnitude, Is.LessThan(1e-3f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void CameraRigController_AppliesPresetsAndClampsZoomAndPan()
        {
            var go = new GameObject("TestCamera");
            var profile = ScriptableObject.CreateInstance<PoseProfileData>();
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.orthographic = true;
                var rig = go.AddComponent<CameraRigController>();
                profile.InitializeDefaults(PoseId.XFrameRestraint);

                rig.SetProfile(profile, snapToFull: true);
                var full = profile.GetCameraPreset(CameraPreset.Full);
                Assert.That(cam.orthographicSize, Is.EqualTo(full.OrthoSize).Within(1e-4f));
                Assert.That(go.transform.position.x, Is.EqualTo(full.TargetOffset.x).Within(1e-4f));
                Assert.That(go.transform.position.y, Is.EqualTo(full.TargetOffset.y).Within(1e-4f));

                rig.ApplyPreset(CameraPreset.Face, immediate: true);
                var face = profile.GetCameraPreset(CameraPreset.Face);
                Assert.That(cam.orthographicSize, Is.EqualTo(face.OrthoSize).Within(1e-4f));
                Assert.That(go.transform.position.y, Is.EqualTo(face.TargetOffset.y).Within(1e-4f));

                rig.ZoomBy(-100f);
                Assert.That(rig.TargetOrthoSize, Is.EqualTo(1.2f).Within(1e-4f));
                rig.ZoomBy(100f);
                Assert.That(rig.TargetOrthoSize, Is.EqualTo(7.5f).Within(1e-4f));

                rig.PanBy(new Vector2(999f, -999f));
                Assert.That(Mathf.Abs(rig.TargetPosition.x), Is.LessThanOrEqualTo(rig.PanBounds.x + 1e-4f));
                Assert.That(Mathf.Abs(rig.TargetPosition.y), Is.LessThanOrEqualTo(rig.PanBounds.y + 1e-4f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
                UnityEngine.Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void GeneratedAssets_ExistAndContainRequiredRigStructure()
        {
            var profile = AssetDatabase.LoadAssetAtPath<PoseProfileData>("Assets/_Project/Data/Poses/PoseProfile_XFrameRestraint.asset");
            Assert.That(profile, Is.Not.Null);
            Assert.That(profile.PoseId, Is.EqualTo(PoseId.XFrameRestraint));
            Assert.That(profile.ArmsRestrainedByPose, Is.True);
            Assert.That(profile.LegsRestrainedByPose, Is.True);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Poses/Pose_XFrameRestraint.prefab");
            Assert.That(prefab, Is.Not.Null);

            var hitboxes = prefab.GetComponentsInChildren<BodyZoneHitbox>(true);
            var zones = hitboxes.Select(h => h.Zone).Distinct().ToArray();
            Assert.That(zones.Length, Is.EqualTo(Enum.GetValues(typeof(BodyZone)).Length));

            var renderers = prefab.GetComponentsInChildren<SpriteRenderer>(true);
            Assert.That(renderers.Length, Is.EqualTo(64));
            Assert.That(renderers.All(r => r.sprite != null), Is.True);

            var transformNames = prefab.GetComponentsInChildren<Transform>(true).Select(t => t.name).ToHashSet();
            string[] requiredAnchors =
            {
                "IkAnchor_HandL", "IkAnchor_HandR", "IkAnchor_FootL", "IkAnchor_FootR",
                "HeadVfxAnchor", "MouthAnchor", "NostrilAnchor", "ChestAnchor", "CrotchAnchor"
            };
            foreach (string anchor in requiredAnchors)
            {
                Assert.That(transformNames.Contains(anchor), Is.True, $"Missing anchor {anchor}");
            }

            var sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/_Project/Scenes/MainPlayScene.unity");
            Assert.That(sceneAsset, Is.Not.Null);
        }
    }
}
