using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BDSMGame.Core.Physiology;
using BDSMGame.Core.Poses;
using BDSMGame.Runtime;
using BDSMGame.Runtime.Audio;
using BDSMGame.Runtime.Camera;
using BDSMGame.Runtime.Character;
using BDSMGame.Runtime.Equipment;
using BDSMGame.Runtime.Toys;
using BDSMGame.Runtime.UI;
using BDSMGame.Runtime.VFX;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;

namespace BDSMGame.Editor
{
    public static class PlaceholderAssetGenerator
    {
        private const string SpritesDir = "Assets/_Project/Placeholders/Sprites";
        private const string AudioDir = "Assets/_Project/Placeholders/Audio";
        private const string MaterialsDir = "Assets/_Project/Materials";
        private const string DataPosesDir = "Assets/_Project/Data/Poses";
        private const string PrefabsPosesDir = "Assets/_Project/Prefabs/Poses";
        private const string ScenesDir = "Assets/_Project/Scenes";

        public const string SkinMaterialPath = MaterialsDir + "/Mat_CharacterSkin2D.mat";
        public const string GarmentMaterialPath = MaterialsDir + "/Mat_Garment2D.mat";
        public const string MucusMaterialPath = MaterialsDir + "/Mat_MucusStrand2D.mat";
        public const string TubeMaterialPath = MaterialsDir + "/Mat_Tube2D.mat";
        public const string ProfileAssetPath = DataPosesDir + "/PoseProfile_XFrameRestraint.asset";
        public const string PrefabAssetPath = PrefabsPosesDir + "/Pose_XFrameRestraint.prefab";
        public const string SceneAssetPath = ScenesDir + "/MainPlayScene.unity";

        private readonly struct PoseLayoutSpec
        {
            public readonly PoseId PoseId;
            public readonly string Key;
            public readonly Vector3 PelvisPos;
            public readonly Vector3 IkHandL;
            public readonly Vector3 IkHandR;
            public readonly Vector3 IkFootL;
            public readonly Vector3 IkFootR;

            public PoseLayoutSpec(
                PoseId poseId,
                string key,
                Vector3 pelvisPos,
                Vector3 ikHandL, Vector3 ikHandR,
                Vector3 ikFootL, Vector3 ikFootR)
            {
                PoseId = poseId;
                Key = key;
                PelvisPos = pelvisPos;
                IkHandL = ikHandL;
                IkHandR = ikHandR;
                IkFootL = ikFootL;
                IkFootR = ikFootR;
            }

            public string ProfilePath => $"{DataPosesDir}/PoseProfile_{Key}.asset";
            public string PrefabPath => $"{PrefabsPosesDir}/Pose_{Key}.prefab";
        }

        private static PoseLayoutSpec[] GetPoseLayouts() => new[]
        {
            new PoseLayoutSpec(
                PoseId.XFrameRestraint, "XFrameRestraint",
                new Vector3(0f, -0.35f, 0f),
                new Vector3(-2.15f, 3.35f, 0f), new Vector3(2.15f, 3.35f, 0f),
                new Vector3(-1.20f, -3.95f, 0f), new Vector3(1.20f, -3.95f, 0f)),
            new PoseLayoutSpec(
                PoseId.ChairSpread, "ChairSpread",
                new Vector3(0f, -0.55f, 0f),
                new Vector3(-1.95f, 0.90f, 0f), new Vector3(1.95f, 0.90f, 0f),
                new Vector3(-1.90f, -2.95f, 0f), new Vector3(1.90f, -2.95f, 0f)),
            new PoseLayoutSpec(
                PoseId.StandingRestraint, "StandingRestraint",
                new Vector3(0f, -0.35f, 0f),
                new Vector3(-0.48f, 3.75f, 0f), new Vector3(0.48f, 3.75f, 0f),
                new Vector3(-0.50f, -3.95f, 0f), new Vector3(0.50f, -3.95f, 0f)),
            new PoseLayoutSpec(
                PoseId.FreeStanding, "FreeStanding",
                new Vector3(0f, -0.35f, 0f),
                new Vector3(-1.30f, -0.30f, 0f), new Vector3(1.30f, -0.30f, 0f),
                new Vector3(-0.52f, -3.95f, 0f), new Vector3(0.52f, -3.95f, 0f))
        };

        private readonly struct SpriteSpec
        {
            public readonly string Name;
            public readonly int Width;
            public readonly int Height;
            public readonly Color Fill;
            public readonly Color Outline;
            public readonly bool IsCapsule;
            public readonly Vector2 Pivot;

            public SpriteSpec(string name, int width, int height, Color fill, Color outline, bool isCapsule, Vector2? pivot = null)
            {
                Name = name;
                Width = width;
                Height = height;
                Fill = fill;
                Outline = outline;
                IsCapsule = isCapsule;
                Pivot = pivot ?? new Vector2(0.5f, 0.5f);
            }
        }

        private readonly struct AudioSpec
        {
            public readonly string FileName;
            public readonly float Duration;
            public readonly float BaseFreq;
            public readonly float ModFreq;
            public readonly float NoiseMix;
            public readonly bool DecayEnvelope;

            public AudioSpec(string fileName, float duration, float baseFreq, float modFreq, float noiseMix, bool decayEnvelope)
            {
                FileName = fileName;
                Duration = duration;
                BaseFreq = baseFreq;
                ModFreq = modFreq;
                NoiseMix = noiseMix;
                DecayEnvelope = decayEnvelope;
            }
        }

        private static SpriteSpec[] GetBodySpriteSpecs() => new[]
        {
            new SpriteSpec("Head", 112, 136, new Color(0.96f, 0.84f, 0.78f), new Color(0.35f, 0.24f, 0.22f), false),
            new SpriteSpec("FaceBase", 96, 112, new Color(0.98f, 0.87f, 0.82f), new Color(0.45f, 0.30f, 0.28f), false),
            new SpriteSpec("Hair", 140, 176, new Color(0.18f, 0.14f, 0.22f), new Color(0.08f, 0.06f, 0.11f), false),
            new SpriteSpec("Torso", 156, 210, new Color(0.95f, 0.82f, 0.76f), new Color(0.35f, 0.24f, 0.22f), true),
            new SpriteSpec("BreastLeft", 76, 76, new Color(0.97f, 0.81f, 0.77f), new Color(0.48f, 0.30f, 0.30f), false),
            new SpriteSpec("BreastRight", 76, 76, new Color(0.97f, 0.81f, 0.77f), new Color(0.48f, 0.30f, 0.30f), false),
            new SpriteSpec("Waist", 136, 128, new Color(0.94f, 0.80f, 0.74f), new Color(0.35f, 0.24f, 0.22f), true),
            new SpriteSpec("Crotch", 120, 96, new Color(0.93f, 0.76f, 0.73f), new Color(0.46f, 0.28f, 0.28f), false),
            new SpriteSpec("ArmLeft", 52, 260, new Color(0.95f, 0.82f, 0.76f), new Color(0.35f, 0.24f, 0.22f), true),
            new SpriteSpec("ArmRight", 52, 260, new Color(0.95f, 0.82f, 0.76f), new Color(0.35f, 0.24f, 0.22f), true),
            new SpriteSpec("LegLeft", 76, 360, new Color(0.95f, 0.81f, 0.75f), new Color(0.35f, 0.24f, 0.22f), true),
            new SpriteSpec("LegRight", 76, 360, new Color(0.95f, 0.81f, 0.75f), new Color(0.35f, 0.24f, 0.22f), true),
            new SpriteSpec("UpperArm", 44, 140, new Color(0.95f, 0.82f, 0.76f), new Color(0.35f, 0.24f, 0.22f), true, new Vector2(0.5f, 0.90f)),
            new SpriteSpec("Forearm", 38, 132, new Color(0.95f, 0.83f, 0.77f), new Color(0.35f, 0.24f, 0.22f), true, new Vector2(0.5f, 0.90f)),
            new SpriteSpec("Hand", 44, 46, new Color(0.96f, 0.84f, 0.78f), new Color(0.35f, 0.24f, 0.22f), false, new Vector2(0.5f, 0.85f)),
            new SpriteSpec("Finger", 12, 34, new Color(0.96f, 0.84f, 0.78f), new Color(0.35f, 0.24f, 0.22f), true, new Vector2(0.5f, 0.88f)),
            new SpriteSpec("Thigh", 74, 204, new Color(0.95f, 0.81f, 0.75f), new Color(0.35f, 0.24f, 0.22f), true, new Vector2(0.5f, 0.90f)),
            new SpriteSpec("Shin", 58, 196, new Color(0.95f, 0.82f, 0.76f), new Color(0.35f, 0.24f, 0.22f), true, new Vector2(0.5f, 0.90f)),
            new SpriteSpec("Foot", 48, 72, new Color(0.96f, 0.83f, 0.77f), new Color(0.35f, 0.24f, 0.22f), true, new Vector2(0.5f, 0.85f)),
            new SpriteSpec("Brow", 28, 10, new Color(0.20f, 0.14f, 0.22f), new Color(0.08f, 0.05f, 0.10f), true),
            new SpriteSpec("EyeWhite", 28, 18, new Color(0.98f, 0.97f, 0.98f), new Color(0.28f, 0.20f, 0.24f), false),
            new SpriteSpec("Pupil", 14, 14, new Color(0.18f, 0.14f, 0.30f), new Color(0.06f, 0.05f, 0.12f), false),
            new SpriteSpec("EyeHighlight", 10, 10, new Color(1.0f, 1.0f, 1.0f), new Color(1.0f, 1.0f, 1.0f), false),
            new SpriteSpec("Eyelid", 30, 14, new Color(0.95f, 0.82f, 0.77f), new Color(0.22f, 0.14f, 0.18f), false),
            new SpriteSpec("FaceFlush", 84, 34, new Color(0.96f, 0.36f, 0.44f), new Color(0.96f, 0.36f, 0.44f), false),
            new SpriteSpec("MouthInterior", 28, 20, new Color(0.45f, 0.12f, 0.18f), new Color(0.26f, 0.07f, 0.11f), false),
            new SpriteSpec("Tongue", 20, 22, new Color(0.92f, 0.44f, 0.50f), new Color(0.62f, 0.22f, 0.28f), true, new Vector2(0.5f, 0.85f)),
            new SpriteSpec("Lip", 30, 10, new Color(0.88f, 0.42f, 0.48f), new Color(0.56f, 0.22f, 0.28f), true),
            new SpriteSpec("Jaw", 48, 24, new Color(0.97f, 0.85f, 0.80f), new Color(0.45f, 0.30f, 0.28f), false),
            new SpriteSpec("SuitOverlay", 176, 360, new Color(0.88f, 0.88f, 0.90f), new Color(0.25f, 0.25f, 0.30f), true),
            new SpriteSpec("MaskOverlay", 128, 152, new Color(0.88f, 0.88f, 0.90f), new Color(0.22f, 0.22f, 0.26f), false),
            new SpriteSpec("OuterGearOverlay", 170, 224, new Color(0.84f, 0.84f, 0.86f), new Color(0.18f, 0.16f, 0.20f), true),
            new SpriteSpec("CollarOverlay", 78, 34, new Color(0.84f, 0.84f, 0.86f), new Color(0.18f, 0.16f, 0.20f), true),
            new SpriteSpec("EyesOverlay", 98, 34, new Color(0.82f, 0.82f, 0.86f), new Color(0.15f, 0.14f, 0.18f), true),
            new SpriteSpec("MouthExternalOverlay", 60, 38, new Color(0.86f, 0.84f, 0.86f), new Color(0.20f, 0.16f, 0.20f), false),
            new SpriteSpec("LimbWearOverlay", 230, 280, new Color(0.86f, 0.86f, 0.88f), new Color(0.22f, 0.22f, 0.26f), true),
            new SpriteSpec("RestraintsOverlay", 220, 140, new Color(0.80f, 0.80f, 0.84f), new Color(0.16f, 0.16f, 0.20f), true),
            new SpriteSpec("InsertionVisual", 38, 128, new Color(0.92f, 0.44f, 0.62f), new Color(0.52f, 0.18f, 0.30f), true),
            new SpriteSpec("RotorVisual", 28, 38, new Color(0.95f, 0.34f, 0.56f), new Color(0.45f, 0.12f, 0.24f), false),
            new SpriteSpec("XFrameBackdrop", 380, 560, new Color(0.20f, 0.14f, 0.14f), new Color(0.08f, 0.05f, 0.06f), true),
            new SpriteSpec("ChairBackdrop", 340, 440, new Color(0.18f, 0.15f, 0.20f), new Color(0.08f, 0.06f, 0.10f), true),
            new SpriteSpec("StandingFrameBackdrop", 280, 560, new Color(0.18f, 0.18f, 0.22f), new Color(0.07f, 0.07f, 0.10f), true)
        };

        private static AudioSpec[] GetPlaceholderAudioSpecs() => new[]
        {
            new AudioSpec("breath_loop.wav", 1.2f, 180f, 1.5f, 0.45f, false),
            new AudioSpec("moan_clear.wav", 0.9f, 340f, 4.0f, 0.08f, true),
            new AudioSpec("moan_gagged.wav", 0.9f, 210f, 3.0f, 0.12f, true),
            new AudioSpec("moan_oral.wav", 0.9f, 260f, 5.0f, 0.18f, true),
            new AudioSpec("gag_cough.wav", 0.45f, 150f, 18.0f, 0.65f, true),
            new AudioSpec("latex_rub.wav", 0.6f, 520f, 9.0f, 0.35f, true),
            new AudioSpec("zentai_rub.wav", 0.6f, 240f, 6.0f, 0.75f, true),
            new AudioSpec("zipper.wav", 0.55f, 880f, 28.0f, 0.50f, true),
            new AudioSpec("valve.wav", 0.35f, 640f, 22.0f, 0.55f, true),
            new AudioSpec("wet_pull.wav", 0.45f, 320f, 14.0f, 0.40f, true),
            new AudioSpec("whip_hit.wav", 0.30f, 140f, 32.0f, 0.90f, true),
            new AudioSpec("chain_creak.wav", 0.70f, 760f, 11.0f, 0.25f, true),
            new AudioSpec("vibe_loop.wav", 1.0f, 95f, 2.0f, 0.05f, false),
            new AudioSpec("breath_calm_0.wav", 1.35f, 140f, 1.1f, 0.50f, false),
            new AudioSpec("breath_calm_1.wav", 1.20f, 155f, 1.3f, 0.54f, false),
            new AudioSpec("breath_calm_2.wav", 1.45f, 165f, 1.0f, 0.46f, false),
            new AudioSpec("breath_aroused_0.wav", 0.88f, 205f, 2.0f, 0.40f, false),
            new AudioSpec("breath_aroused_1.wav", 0.78f, 222f, 2.4f, 0.44f, false),
            new AudioSpec("breath_aroused_2.wav", 0.82f, 236f, 2.7f, 0.48f, false),
            new AudioSpec("breath_edge_0.wav", 0.56f, 275f, 3.6f, 0.36f, true),
            new AudioSpec("breath_edge_1.wav", 0.48f, 295f, 4.1f, 0.42f, true),
            new AudioSpec("breath_edge_2.wav", 0.52f, 315f, 4.5f, 0.38f, true),
            new AudioSpec("breath_gasping_0.wav", 0.44f, 230f, 5.2f, 0.62f, true),
            new AudioSpec("breath_gasping_1.wav", 0.38f, 250f, 6.0f, 0.68f, true),
            new AudioSpec("breath_gasping_2.wav", 0.48f, 268f, 6.8f, 0.65f, true),
            new AudioSpec("breath_struggling_0.wav", 0.50f, 190f, 7.2f, 0.56f, true),
            new AudioSpec("breath_struggling_1.wav", 0.42f, 210f, 8.4f, 0.62f, true),
            new AudioSpec("breath_struggling_2.wav", 0.54f, 226f, 9.2f, 0.66f, true),
            new AudioSpec("breath_recovery_0.wav", 0.78f, 250f, 2.4f, 0.52f, true),
            new AudioSpec("breath_recovery_1.wav", 0.70f, 272f, 2.8f, 0.56f, true),
            new AudioSpec("breath_recovery_2.wav", 0.86f, 290f, 3.2f, 0.48f, true),
            new AudioSpec("moan_clear_0.wav", 0.82f, 325f, 3.6f, 0.07f, true),
            new AudioSpec("moan_clear_1.wav", 0.92f, 355f, 4.3f, 0.09f, true),
            new AudioSpec("moan_clear_2.wav", 1.04f, 385f, 5.0f, 0.11f, true),
            new AudioSpec("moan_gagged_0.wav", 0.78f, 195f, 2.8f, 0.11f, true),
            new AudioSpec("moan_gagged_1.wav", 0.88f, 216f, 3.4f, 0.14f, true),
            new AudioSpec("moan_gagged_2.wav", 0.98f, 236f, 4.0f, 0.16f, true),
            new AudioSpec("moan_oral_0.wav", 0.76f, 242f, 4.5f, 0.16f, true),
            new AudioSpec("moan_oral_1.wav", 0.86f, 265f, 5.3f, 0.20f, true),
            new AudioSpec("moan_oral_2.wav", 0.96f, 288f, 6.1f, 0.24f, true),
            new AudioSpec("gag_cough_0.wav", 0.36f, 138f, 15.5f, 0.60f, true),
            new AudioSpec("gag_cough_1.wav", 0.44f, 154f, 18.5f, 0.66f, true),
            new AudioSpec("gag_cough_2.wav", 0.52f, 172f, 21.5f, 0.72f, true)
        };

        [MenuItem("BDSMGame/Generate Placeholder Assets")]
        public static void GenerateAll()
        {
            EnsureFolder(SpritesDir);
            EnsureFolder(AudioDir);
            EnsureFolder(MaterialsDir);
            EnsureFolder(DataPosesDir);
            EnsureFolder(PrefabsPosesDir);
            EnsureFolder(ScenesDir);

            SpriteSpec[] spriteSpecs = GetBodySpriteSpecs();
            GenerateSprites(spriteSpecs);
            GenerateAudioClips(GetPlaceholderAudioSpecs());
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ConfigureSpriteImporters(spriteSpecs);

            Material skinMat = CreateOrUpdateMaterial(SkinMaterialPath, "BDSMGame/CharacterSkin2D");
            Material garmentMat = CreateOrUpdateMaterial(GarmentMaterialPath, "BDSMGame/Garment2D");
            Material mucusMat = CreateOrUpdateMaterial(MucusMaterialPath, "BDSMGame/MucusStrand2D");
            Shader tubeShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("BDSMGame/Garment2D");
            Material tubeMat = CreateOrUpdateMaterial(TubeMaterialPath, tubeShader != null ? tubeShader.name : "BDSMGame/Garment2D");

            var sprites = LoadBodySprites(spriteSpecs);
            PoseLayoutSpec[] layouts = GetPoseLayouts();
            var poseEntries = new PoseRigController.PoseEntry[layouts.Length];
            for (int i = 0; i < layouts.Length; i++)
            {
                PoseLayoutSpec layout = layouts[i];
                poseEntries[i] = new PoseRigController.PoseEntry
                {
                    PoseId = layout.PoseId,
                    Profile = CreateOrUpdatePoseProfile(layout),
                    Prefab = CreateOrUpdatePosePrefab(layout, sprites, skinMat, garmentMat, mucusMat, tubeMat)
                };
            }

            CreateOrUpdateMainScene(poseEntries);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(SceneAssetPath, true) };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("[PlaceholderAssetGenerator] Generated placeholder PNGs, WAVs, Materials, all 4 PoseProfiles & Pose prefabs, MainPlayScene, and EditorBuildSettings.");
        }

        private static void GenerateSprites(SpriteSpec[] spriteSpecs)
        {
            foreach (SpriteSpec spec in spriteSpecs)
            {
                string assetPath = $"{SpritesDir}/{spec.Name}.png";
                var tex = new Texture2D(spec.Width, spec.Height, TextureFormat.RGBA32, false);
                var pixels = new Color32[spec.Width * spec.Height];

                float halfW = (spec.Width - 6f) * 0.5f;
                float halfH = (spec.Height - 6f) * 0.5f;
                float cx = (spec.Width - 1f) * 0.5f;
                float cy = (spec.Height - 1f) * 0.5f;
                float radius = Mathf.Min(halfW, halfH);
                float segHalfH = Mathf.Max(0f, halfH - radius);

                for (int y = 0; y < spec.Height; y++)
                {
                    for (int x = 0; x < spec.Width; x++)
                    {
                        float dx = x - cx;
                        float dy = y - cy;
                        float normDist;
                        if (spec.IsCapsule)
                        {
                            float clampedY = Mathf.Clamp(dy, -segHalfH, segHalfH);
                            float qx = dx / Mathf.Max(1f, halfW);
                            float qy = (dy - clampedY) / Mathf.Max(1f, radius);
                            normDist = Mathf.Sqrt(qx * qx + qy * qy);
                        }
                        else
                        {
                            float qx = dx / Mathf.Max(1f, halfW);
                            float qy = dy / Mathf.Max(1f, halfH);
                            normDist = Mathf.Sqrt(qx * qx + qy * qy);
                        }

                        Color col = Color.clear;
                        if (normDist <= 1.0f)
                        {
                            float shade = 1.0f - 0.14f * Mathf.Clamp01(normDist) + 0.06f * (dy / Mathf.Max(1f, halfH));
                            col = new Color(
                                Mathf.Clamp01(spec.Fill.r * shade),
                                Mathf.Clamp01(spec.Fill.g * shade),
                                Mathf.Clamp01(spec.Fill.b * shade),
                                1f);

                            if (normDist > 0.88f)
                            {
                                float borderT = Mathf.InverseLerp(0.88f, 0.96f, normDist);
                                col = Color.Lerp(col, spec.Outline, borderT);
                            }

                            if (normDist > 0.96f)
                            {
                                col.a = Mathf.Clamp01(1f - Mathf.InverseLerp(0.96f, 1.0f, normDist));
                            }
                        }

                        pixels[y * spec.Width + x] = col;
                    }
                }

                tex.SetPixels32(pixels);
                tex.Apply(false, false);
                byte[] png = tex.EncodeToPNG();
                UnityEngine.Object.DestroyImmediate(tex);
                File.WriteAllBytes(ToAbsolutePath(assetPath), png);
            }
        }

        private static void ConfigureSpriteImporters(SpriteSpec[] spriteSpecs)
        {
            foreach (SpriteSpec spec in spriteSpecs)
            {
                string assetPath = $"{SpritesDir}/{spec.Name}.png";
                var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer == null)
                {
                    continue;
                }

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.isReadable = true;
                importer.spritePixelsPerUnit = 100f;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                bool customPivot = Vector2.SqrMagnitude(spec.Pivot - new Vector2(0.5f, 0.5f)) > 1e-6f;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteAlignment = customPivot ? (int)SpriteAlignment.Custom : (int)SpriteAlignment.Center;
                settings.spritePivot = spec.Pivot;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }
        }

        private static void GenerateAudioClips(AudioSpec[] audioSpecs)
        {
            const int sampleRate = 22050;
            for (int i = 0; i < audioSpecs.Length; i++)
            {
                AudioSpec spec = audioSpecs[i];
                int sampleCount = Mathf.Max(1, Mathf.RoundToInt(spec.Duration * sampleRate));
                var samples = new short[sampleCount];
                uint rng = (uint)(0x12345678u + i * 7919u);

                for (int s = 0; s < sampleCount; s++)
                {
                    float t = s / (float)sampleRate;
                    float u = s / (float)sampleCount;
                    float env = spec.DecayEnvelope
                        ? Mathf.Sin(Mathf.Min(1f, u * 12f) * Mathf.PI * 0.5f) * Mathf.Exp(-3.5f * u)
                        : 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * spec.ModFreq * t);

                    float freq = spec.BaseFreq * (1f + 0.12f * Mathf.Sin(2f * Mathf.PI * spec.ModFreq * t));
                    float tone = Mathf.Sin(2f * Mathf.PI * freq * t);

                    rng = rng * 1664525u + 1013904223u;
                    float noise = ((rng >> 16) / 32767.5f) - 1f;

                    float value = Mathf.Clamp((tone * (1f - spec.NoiseMix) + noise * spec.NoiseMix) * env * 0.35f, -1f, 1f);
                    samples[s] = (short)Mathf.RoundToInt(value * short.MaxValue);
                }

                WriteMono16Wav(ToAbsolutePath($"{AudioDir}/{spec.FileName}"), sampleRate, samples);
            }
        }

        private static void WriteMono16Wav(string filePath, int sampleRate, short[] samples)
        {
            int dataBytes = samples.Length * 2;
            using var stream = new FileStream(filePath, FileMode.Create, FileAccess.Write);
            using var writer = new BinaryWriter(stream, Encoding.ASCII);

            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + dataBytes);
            writer.Write(Encoding.ASCII.GetBytes("WAVE"));
            writer.Write(Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16);
            writer.Write((short)1); // PCM
            writer.Write((short)1); // Mono
            writer.Write(sampleRate);
            writer.Write(sampleRate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(dataBytes);

            for (int i = 0; i < samples.Length; i++)
            {
                writer.Write(samples[i]);
            }
        }

        private static Dictionary<string, Sprite> LoadBodySprites(SpriteSpec[] spriteSpecs)
        {
            var sprites = new Dictionary<string, Sprite>(spriteSpecs.Length);
            foreach (SpriteSpec spec in spriteSpecs)
            {
                sprites[spec.Name] = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpritesDir}/{spec.Name}.png");
            }
            return sprites;
        }

        private static PoseProfileData CreateOrUpdatePoseProfile(PoseLayoutSpec layout)
        {
            PoseProfileData profile = AssetDatabase.LoadAssetAtPath<PoseProfileData>(layout.ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<PoseProfileData>();
                profile.InitializeDefaults(layout.PoseId);
                AssetDatabase.CreateAsset(profile, layout.ProfilePath);
            }
            else
            {
                profile.InitializeDefaults(layout.PoseId);
                EditorUtility.SetDirty(profile);
            }

            return profile;
        }

        private static Material CreateOrUpdateMaterial(string assetPath, string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else if (shader != null && mat.shader != shader)
            {
                mat.shader = shader;
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        private static GameObject CreateOrUpdatePosePrefab(
            PoseLayoutSpec layout,
            Dictionary<string, Sprite> sprites,
            Material skinMat,
            Material garmentMat,
            Material mucusMat,
            Material tubeMat)
        {
            var root = new GameObject("Pose_" + layout.Key);
            try
            {
                Transform rigRoot = CreateChild(root.transform, "RigRoot", Vector3.zero);
                Transform pelvis = CreateChild(rigRoot, "Pelvis", layout.PelvisPos);

                if (layout.PoseId == PoseId.XFrameRestraint)
                {
                    CreateSpriteOnly(root.transform, "XFrameBackdrop", new Vector3(0f, 0.35f, 0f), sprites["XFrameBackdrop"], -10);
                }
                else if (layout.PoseId == PoseId.ChairSpread)
                {
                    CreateSpriteOnly(root.transform, "ChairBackdrop", new Vector3(0f, -0.35f, 0f), sprites["ChairBackdrop"], -10);
                }
                else if (layout.PoseId == PoseId.StandingRestraint)
                {
                    CreateSpriteOnly(root.transform, "StandingFrameBackdrop", new Vector3(0f, 0.35f, 0f), sprites["StandingFrameBackdrop"], -10);
                }

                Transform waist = CreatePart(pelvis, "Waist", new Vector3(0f, 0.35f, 0f), 0f, sprites["Waist"], 10, BodyZone.Waist, new Vector2(1.25f, 1.15f), false);
                Transform torso = CreatePart(waist, "Torso", new Vector3(0f, 1.15f, 0f), 0f, sprites["Torso"], 12, BodyZone.Torso, new Vector2(1.45f, 1.95f), false);

                Transform breastL = CreatePart(torso, "BreastLeft", new Vector3(-0.34f, 0.25f, 0f), 0f, sprites["BreastLeft"], 15, BodyZone.ChestLeft, new Vector2(0.72f, 0.72f), true);
                Transform breastR = CreatePart(torso, "BreastRight", new Vector3(0.34f, 0.25f, 0f), 0f, sprites["BreastRight"], 15, BodyZone.ChestRight, new Vector2(0.72f, 0.72f), true);
                CreateChild(torso, "ChestAnchor", new Vector3(0f, 0.22f, 0f));

                Transform neck = CreateZoneNode(torso, "Neck", new Vector3(0f, 1.10f, 0f), BodyZone.Neck, new Vector2(0.45f, 0.45f), false);
                Transform head = CreatePart(neck, "Head", new Vector3(0f, 0.65f, 0f), 0f, sprites["Head"], 18, BodyZone.Head, new Vector2(1.05f, 1.25f), true);
                CreateSpriteOnly(head, "Hair", new Vector3(0f, 0.08f, 0f), sprites["Hair"], 16);
                Transform faceBase = CreatePart(head, "FaceBase", new Vector3(0f, -0.02f, 0f), 0f, sprites["FaceBase"], 20, BodyZone.Face, new Vector2(0.90f, 1.05f), true);
                CreateArticulatedFace(faceBase, sprites);
                CreateZoneNode(head, "EyesZone", new Vector3(0f, 0.08f, 0f), BodyZone.Eyes, new Vector2(0.65f, 0.24f), false);
                CreateZoneNode(head, "MouthZone", new Vector3(0f, -0.24f, 0f), BodyZone.Mouth, new Vector2(0.38f, 0.22f), false);
                CreateChild(head, "HeadVfxAnchor", new Vector3(0f, 0.35f, 0f));
                CreateChild(head, "MouthAnchor", new Vector3(0f, -0.24f, 0f));
                CreateChild(head, "NostrilAnchor", new Vector3(0f, -0.06f, 0f));
                CreateChild(head, "MaskEdgeGrabAnchorL", new Vector3(-0.32f, -0.18f, 0f));
                CreateChild(head, "MaskEdgeGrabAnchorR", new Vector3(0.32f, -0.18f, 0f));

                CreateArticulatedArm(torso, isLeft: true, layout.IkHandL, sprites);
                CreateArticulatedArm(torso, isLeft: false, layout.IkHandR, sprites);

                Transform crotch = CreatePart(pelvis, "Crotch", new Vector3(0f, -0.25f, 0f), 0f, sprites["Crotch"], 11, BodyZone.Crotch, new Vector2(1.05f, 0.85f), true);
                CreateChild(crotch, "CrotchAnchor", new Vector3(0f, -0.08f, 0f));

                CreateArticulatedLeg(pelvis, isLeft: true, layout.IkFootL, sprites);
                CreateArticulatedLeg(pelvis, isLeft: false, layout.IkFootR, sprites);

                // All 8 garment overlays (disabled until equipped) using BDSMGame/Garment2D
                CreateGarmentOverlay(waist, "LimbWearOverlay", new Vector3(0f, 0.15f, 0f), sprites["LimbWearOverlay"], 15, garmentMat);
                CreateGarmentOverlay(waist, "SuitOverlay", new Vector3(0f, 0.58f, 0f), sprites["SuitOverlay"], 16, garmentMat);
                CreateGarmentOverlay(torso, "OuterGearOverlay", new Vector3(0f, 0.05f, 0f), sprites["OuterGearOverlay"], 17, garmentMat);
                CreateGarmentOverlay(torso, "RestraintsOverlay", new Vector3(0f, -0.10f, 0f), sprites["RestraintsOverlay"], 18, garmentMat);
                CreateGarmentOverlay(neck, "CollarOverlay", Vector3.zero, sprites["CollarOverlay"], 19, garmentMat);
                CreateGarmentOverlay(head, "MouthExternalOverlay", new Vector3(0f, -0.24f, 0f), sprites["MouthExternalOverlay"], 27, garmentMat);
                CreateGarmentOverlay(head, "EyesOverlay", new Vector3(0f, 0.08f, 0f), sprites["EyesOverlay"], 28, garmentMat);
                CreateGarmentOverlay(head, "MaskOverlay", new Vector3(0f, 0.02f, 0f), sprites["MaskOverlay"], 29, garmentMat);

                // External breathing tubes & mucus strand / droplet burst VFX
                CreateLineRendererChild(head, "ExternalNasalTube", 32, 0.04f, new Color(0.75f, 0.82f, 0.88f, 0.9f), tubeMat);
                CreateLineRendererChild(head, "ExternalMouthTube", 32, 0.05f, new Color(0.78f, 0.84f, 0.90f, 0.9f), tubeMat);
                CreateLineRendererChild(head, "MucusStrand", 33, 0.025f, new Color(0.94f, 0.97f, 1.0f, 0.85f), mucusMat);

                Transform burstTr = CreateChild(head, "MucusDropletBurst", new Vector3(0f, -0.24f, 0f));
                var ps = burstTr.gameObject.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.playOnAwake = false;
                main.startSize = 0.05f;
                main.startSpeed = 0.8f;
                main.startLifetime = 0.45f;
                main.startColor = new Color(0.95f, 0.98f, 1f, 0.85f);
                var psRenderer = burstTr.GetComponent<ParticleSystemRenderer>();
                if (psRenderer != null && mucusMat != null)
                {
                    psRenderer.sharedMaterial = mucusMat;
                }

                // Toy visuals: 3 rotors + insertion visual & depth mask
                CreateToyVisual(breastL, "RotorVisual_BreastL", Vector3.zero, sprites["RotorVisual"], 15, deactivateGameObject: false);
                CreateToyVisual(breastR, "RotorVisual_BreastR", Vector3.zero, sprites["RotorVisual"], 15, deactivateGameObject: false);
                CreateToyVisual(crotch, "RotorVisual_Crotch", new Vector3(0f, -0.05f, 0f), sprites["RotorVisual"], 15, deactivateGameObject: false);
                CreateToyVisual(crotch, "InsertionVisual", new Vector3(0f, -0.55f, 0f), sprites["InsertionVisual"], 17, deactivateGameObject: true);

                Transform maskTr = CreateChild(crotch, "InsertionDepthMask", new Vector3(0f, -0.10f, 0f));
                var depthMask = maskTr.gameObject.AddComponent<SpriteMask>();
                depthMask.sprite = sprites["Crotch"];
                depthMask.enabled = false;

                // Assign BDSMGame/CharacterSkin2D material to all skin & lip renderers
                if (skinMat != null)
                {
                    SpriteRenderer[] allRenderers = root.GetComponentsInChildren<SpriteRenderer>(true);
                    for (int i = 0; i < allRenderers.Length; i++)
                    {
                        string n = allRenderers[i].name;
                        if (n == "UpperLip" || n == "LowerLip" || !AdultVfxController.IsExcludedFromSkin(n))
                        {
                            allRenderers[i].sharedMaterial = skinMat;
                        }
                    }
                }

                Transform ikAnchors = CreateChild(root.transform, "IkAnchors", Vector3.zero);
                CreateChild(ikAnchors, "IkAnchor_HandL", layout.IkHandL);
                CreateChild(ikAnchors, "IkAnchor_HandR", layout.IkHandR);
                CreateChild(ikAnchors, "IkAnchor_FootL", layout.IkFootL);
                CreateChild(ikAnchors, "IkAnchor_FootR", layout.IkFootR);

                var boneDriver = root.AddComponent<BodyBoneDriver>();
                boneDriver.ResolveBones();

                return PrefabUtility.SaveAsPrefabAsset(root, layout.PrefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void CreateGarmentOverlay(Transform parent, string name, Vector3 localPos, Sprite sprite, int sortingOrder, Material garmentMat)
        {
            Transform tr = CreateSpriteOnly(parent, name, localPos, sprite, sortingOrder);
            var sr = tr.GetComponent<SpriteRenderer>();
            if (garmentMat != null)
            {
                sr.sharedMaterial = garmentMat;
            }
            sr.enabled = false;
        }

        private static void CreateToyVisual(Transform parent, string name, Vector3 localPos, Sprite sprite, int sortingOrder, bool deactivateGameObject)
        {
            Transform tr = CreateSpriteOnly(parent, name, localPos, sprite, sortingOrder);
            var sr = tr.GetComponent<SpriteRenderer>();
            if (deactivateGameObject)
            {
                tr.gameObject.SetActive(false);
            }
            else
            {
                sr.enabled = false;
            }
        }

        private static void CreateLineRendererChild(Transform parent, string name, int sortingOrder, float width, Color color, Material mat)
        {
            Transform tr = CreateChild(parent, name, Vector3.zero);
            var lr = tr.gameObject.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.sortingOrder = sortingOrder;
            lr.startWidth = width;
            lr.endWidth = width * 0.8f;
            lr.startColor = color;
            lr.endColor = color;
            lr.positionCount = 0;
            if (mat != null)
            {
                lr.sharedMaterial = mat;
            }
            lr.enabled = false;
        }

        private static void CreateOrUpdateMainScene(PoseRigController.PoseEntry[] poseEntries)
        {
            PoseRigController.PoseEntry initialEntry = poseEntries[0];
            PoseProfileData profile = initialEntry.Profile;
            GameObject posePrefab = initialEntry.Prefab;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            var cam = camGo.AddComponent<UnityEngine.Camera>();
            cam.orthographic = true;
            cam.backgroundColor = new Color(0.10f, 0.08f, 0.12f, 1f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();
            var rig = camGo.AddComponent<CameraRigController>();
            rig.SetProfile(profile, snapToFull: true);

            var lightGo = new GameObject("Global Light 2D");
            var light2D = lightGo.AddComponent<Light2D>();
            light2D.lightType = Light2D.LightType.Global;
            light2D.intensity = 1f;
            light2D.color = Color.white;

            GameObject poseInstance = null;
            if (posePrefab != null)
            {
                poseInstance = PrefabUtility.InstantiatePrefab(posePrefab, scene) as GameObject;
            }

            var eventSystemGo = new GameObject("EventSystem");
            eventSystemGo.AddComponent<EventSystem>();
            eventSystemGo.AddComponent<InputSystemUIInputModule>();

            var systemsGo = new GameObject("GameSystems");
            var facialRig = systemsGo.AddComponent<FacialRigController>();
            var garment = systemsGo.AddComponent<GarmentVisualController>();
            var vfx = systemsGo.AddComponent<AdultVfxController>();
            var audio = systemsGo.AddComponent<DynamicAudioController>();
            var toyTool = systemsGo.AddComponent<ToyToolController>();
            var hud = systemsGo.AddComponent<GameHudController>();
            var bootstrap = systemsGo.AddComponent<GameBootstrap>();
            var poseRig = systemsGo.AddComponent<PoseRigController>();

            BodyBoneDriver boneDriver = poseInstance != null
                ? poseInstance.GetComponentInChildren<BodyBoneDriver>(true)
                : null;
            if (poseInstance != null)
            {
                facialRig.BindRig(poseInstance);
                garment.BindRig(poseInstance.transform);
                vfx.BindRig(poseInstance.transform);
                toyTool.BindRig(poseInstance.transform);
            }

            audio.PopulateSerializedClipsFromEditor();

            bootstrap.ConfigureSceneReferences(rig, boneDriver, garment, vfx, audio, toyTool, hud, profile, poseInstance, facialRig);
            poseRig.Configure(bootstrap, poseEntries, poseInstance);

            EditorSceneManager.SaveScene(scene, SceneAssetPath);
        }

        private static Transform CreateChild(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        private static Transform CreateSpriteOnly(Transform parent, string name, Vector3 localPos, Sprite sprite, int sortingOrder)
        {
            Transform tr = CreateChild(parent, name, localPos);
            var sr = tr.gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;
            return tr;
        }

        private static Transform CreateZoneNode(Transform parent, string name, Vector3 localPos, BodyZone zone, Vector2 size, bool circle)
        {
            Transform tr = CreateChild(parent, name, localPos);
            AttachHitbox(tr.gameObject, zone, size, circle);
            return tr;
        }

        private static void CreateArticulatedFace(Transform faceBase, Dictionary<string, Sprite> sprites)
        {
            CreateSpriteOnly(faceBase, "Jaw", new Vector3(0f, -0.36f, 0f), sprites["Jaw"], 20);
            CreateSpriteOnly(faceBase, "FaceFlushOverlay", new Vector3(0f, -0.02f, 0f), sprites["FaceFlush"], 21);

            for (int s = 0; s < 2; s++)
            {
                bool isLeft = s == 0;
                string side = isLeft ? "L" : "R";
                float x = isLeft ? -0.20f : 0.20f;

                Transform eyeWhite = CreateSpriteOnly(faceBase, "EyeWhite" + side, new Vector3(x, 0.12f, 0f), sprites["EyeWhite"], 22);
                Transform pupil = CreateSpriteOnly(eyeWhite, "Pupil" + side, Vector3.zero, sprites["Pupil"], 23);
                CreateSpriteOnly(pupil, "EyeHighlight" + side, new Vector3(0.025f, 0.025f, 0f), sprites["EyeHighlight"], 24);
                CreateSpriteOnly(faceBase, "Eyelid" + side, new Vector3(x, 0.19f, 0f), sprites["Eyelid"], 25);
                CreateSpriteOnly(faceBase, "Brow" + side, new Vector3(x, 0.27f, 0f), sprites["Brow"], 26);
            }

            Transform mouthRoot = CreateChild(faceBase, "MouthRoot", new Vector3(0f, -0.22f, 0f));
            CreateSpriteOnly(mouthRoot, "MouthInterior", Vector3.zero, sprites["MouthInterior"], 22);
            CreateSpriteOnly(mouthRoot, "Tongue", new Vector3(0f, -0.02f, 0f), sprites["Tongue"], 23);
            CreateSpriteOnly(mouthRoot, "UpperLip", new Vector3(0f, 0.045f, 0f), sprites["Lip"], 24);
            CreateSpriteOnly(mouthRoot, "LowerLip", new Vector3(0f, -0.045f, 0f), sprites["Lip"], 24);
        }

        private static void CreateArticulatedArm(Transform torso, bool isLeft, Vector3 ikHandWorld, Dictionary<string, Sprite> sprites)
        {
            const float upperLen = 1.18f;
            const float lowerLen = 1.12f;
            string side = isLeft ? "L" : "R";
            float sign = isLeft ? -1f : 1f;
            BodyZone zone = isLeft ? BodyZone.ArmLeft : BodyZone.ArmRight;

            Vector3 shoulderLocal = new Vector3(sign * 0.68f, 0.72f, 0f);
            Transform upper = CreateSegmentPart(torso, "UpperArm" + side, shoulderLocal, sprites["UpperArm"], 8, zone, new Vector2(0.42f, 1.24f), new Vector2(0f, -0.58f));
            Transform elbow = CreateChild(upper, "Elbow" + side, new Vector3(0f, -upperLen, 0f));
            Transform forearm = CreateSegmentPart(elbow, "Forearm" + side, Vector3.zero, sprites["Forearm"], 9, zone, new Vector2(0.36f, 1.18f), new Vector2(0f, -0.55f));
            Transform wrist = CreateChild(forearm, "Wrist" + side, new Vector3(0f, -lowerLen, 0f));
            Transform hand = CreateSpriteOnly(wrist, "Hand" + side, Vector3.zero, sprites["Hand"], 28);

            // Uniform per-phalanx scales prevent parent/child shear when joints bend; pivot overlap (-0.23) avoids knuckle gaps
            (string name, Vector3 pos, float rotZ, float proxScale, bool hasMid)[] fingers =
            {
                ("Finger_Thumb",  new Vector3(-sign * 0.18f, -0.12f, 0f), -sign * 42f, 0.52f, false),
                ("Finger_Index",  new Vector3(-sign * 0.13f, -0.34f, 0f), -sign * 10f, 0.47f, true),
                ("Finger_Middle", new Vector3(-sign * 0.04f, -0.37f, 0f),  0f,         0.50f, true),
                ("Finger_Ring",   new Vector3( sign * 0.05f, -0.36f, 0f),  sign * 9f,  0.47f, true),
                ("Finger_Pinky",  new Vector3( sign * 0.14f, -0.31f, 0f),  sign * 18f, 0.40f, true)
            };
            const float phalanxStepY = -0.23f;
            for (int i = 0; i < fingers.Length; i++)
            {
                var spec = fingers[i];
                float curveSign = i == 0 ? -sign : sign;

                Transform proximal = CreateSpriteOnly(hand, spec.name, spec.pos, sprites["Finger"], 29);
                proximal.localRotation = Quaternion.Euler(0f, 0f, spec.rotZ);
                proximal.localScale = new Vector3(spec.proxScale, spec.proxScale, 1f);

                Transform distalParent = proximal;
                if (spec.hasMid)
                {
                    Transform mid = CreateSpriteOnly(proximal, spec.name + "_Mid", new Vector3(0f, phalanxStepY, 0f), sprites["Finger"], 30);
                    mid.localRotation = Quaternion.Euler(0f, 0f, curveSign * 6f);
                    mid.localScale = new Vector3(0.82f, 0.82f, 1f);
                    distalParent = mid;
                }

                Transform distal = CreateSpriteOnly(distalParent, spec.name + "_Distal", new Vector3(0f, phalanxStepY, 0f), sprites["Finger"], 31);
                distal.localRotation = Quaternion.Euler(0f, 0f, curveSign * 8f);
                distal.localScale = new Vector3(0.84f, 0.84f, 1f);
            }

            Vector2 targetLocal = torso.InverseTransformPoint(ikHandWorld);
            if (BodyBoneDriver.SolveTwoBoneIK(shoulderLocal, targetLocal, upperLen, lowerLen, sign, out float upperDeg, out float elbowDeg))
            {
                upper.localRotation = Quaternion.Euler(0f, 0f, upperDeg + 90f);
                elbow.localRotation = Quaternion.Euler(0f, 0f, elbowDeg);
            }
        }

        private static void CreateArticulatedLeg(Transform pelvis, bool isLeft, Vector3 ikFootWorld, Dictionary<string, Sprite> sprites)
        {
            const float upperLen = 1.78f;
            const float lowerLen = 1.72f;
            string side = isLeft ? "L" : "R";
            float sign = isLeft ? -1f : 1f;
            BodyZone zone = isLeft ? BodyZone.LegLeft : BodyZone.LegRight;

            Vector3 hipLocal = new Vector3(sign * 0.44f, -0.30f, 0f);
            Transform thigh = CreateSegmentPart(pelvis, "Thigh" + side, hipLocal, sprites["Thigh"], 7, zone, new Vector2(0.68f, 1.84f), new Vector2(0f, -0.88f));
            Transform knee = CreateChild(thigh, "Knee" + side, new Vector3(0f, -upperLen, 0f));
            Transform shin = CreateSegmentPart(knee, "Shin" + side, Vector3.zero, sprites["Shin"], 7, zone, new Vector2(0.54f, 1.78f), new Vector2(0f, -0.85f));
            Transform ankle = CreateChild(shin, "Ankle" + side, new Vector3(0f, -lowerLen, 0f));
            CreateSpriteOnly(ankle, "Foot" + side, Vector3.zero, sprites["Foot"], 6);

            Vector2 targetLocal = pelvis.InverseTransformPoint(ikFootWorld);
            if (BodyBoneDriver.SolveTwoBoneIK(hipLocal, targetLocal, upperLen, lowerLen, -sign, out float thighDeg, out float kneeDeg))
            {
                thigh.localRotation = Quaternion.Euler(0f, 0f, thighDeg + 90f);
                knee.localRotation = Quaternion.Euler(0f, 0f, kneeDeg);
            }
        }

        private static Transform CreateSegmentPart(
            Transform parent,
            string name,
            Vector3 localPos,
            Sprite sprite,
            int sortingOrder,
            BodyZone zone,
            Vector2 colliderSize,
            Vector2 colliderOffset)
        {
            Transform tr = CreateSpriteOnly(parent, name, localPos, sprite, sortingOrder);
            var col = tr.gameObject.AddComponent<BoxCollider2D>();
            col.size = colliderSize;
            col.offset = colliderOffset;
            var hitbox = tr.gameObject.AddComponent<BodyZoneHitbox>();
            hitbox.Zone = zone;
            return tr;
        }

        private static Transform CreatePart(Transform parent, string name, Vector3 localPos, float rotZ, Sprite sprite, int sortingOrder, BodyZone zone, Vector2 colliderSize, bool circle)
        {
            Transform tr = CreateSpriteOnly(parent, name, localPos, sprite, sortingOrder);
            tr.localRotation = Quaternion.Euler(0f, 0f, rotZ);
            AttachHitbox(tr.gameObject, zone, colliderSize, circle);
            return tr;
        }

        private static void AttachHitbox(GameObject go, BodyZone zone, Vector2 size, bool circle)
        {
            if (circle)
            {
                var col = go.AddComponent<CircleCollider2D>();
                col.radius = Mathf.Min(size.x, size.y) * 0.5f;
            }
            else
            {
                var col = go.AddComponent<BoxCollider2D>();
                col.size = size;
            }

            var hitbox = go.AddComponent<BodyZoneHitbox>();
            hitbox.Zone = zone;
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            string[] parts = assetFolderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }

        private static string ToAbsolutePath(string assetPath)
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return Path.Combine(projectRoot, assetPath.Replace('/', Path.DirectorySeparatorChar));
        }
    }
}
