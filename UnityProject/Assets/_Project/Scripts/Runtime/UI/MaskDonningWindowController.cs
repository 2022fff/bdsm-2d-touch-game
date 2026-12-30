using System;
using BDSMGame.Core.Animation;
using BDSMGame.Core.Equipment;
using BDSMGame.Core.Physics;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BDSMGame.Runtime.UI
{
    public sealed class MaskDonningWindowController : MonoBehaviour
    {
        private static readonly Vector3 StageOrigin = new Vector3(120f, 0f, 0f);
        private static readonly Color WindowBg = new Color(0.08f, 0.08f, 0.12f, 0.96f);
        private static readonly Color HeaderBg = new Color(0.14f, 0.13f, 0.20f, 1f);
        private static readonly Color ButtonBg = new Color(0.20f, 0.21f, 0.28f, 0.95f);
        private static readonly Color AccentColor = new Color(0.76f, 0.24f, 0.48f, 1f);
        private static readonly Color TextColor = new Color(0.95f, 0.95f, 0.98f, 1f);
        private static readonly Color StageBg = new Color(0.07f, 0.08f, 0.12f, 1f);
        private static readonly Color SkinColor = new Color(0.95f, 0.80f, 0.72f, 1f);
        private static readonly Color LipColor = new Color(0.82f, 0.42f, 0.46f, 1f);
        private static readonly Color CavityColor = new Color(0.22f, 0.07f, 0.10f, 1f);
        private static readonly Color EyeWhiteColor = new Color(0.96f, 0.96f, 0.98f, 1f);
        private static readonly Color PupilColor = new Color(0.14f, 0.10f, 0.12f, 1f);
        private static readonly Color NasalTubeColor = new Color(0.76f, 0.90f, 0.98f, 0.88f);
        private static readonly Color MouthpieceColor = new Color(0.70f, 0.84f, 0.94f, 0.90f);
        private static readonly Color InnerDildoColor = new Color(0.88f, 0.42f, 0.56f, 0.96f);

        private GameBootstrap _bootstrap;
        private RectTransform _canvasRect;
        private RectTransform _windowRect;
        private TMP_FontAsset _tmpFont;
        private bool _built;

        private GameObject _stageRoot;
        private UnityEngine.Camera _stageCamera;
        private UnityEngine.RenderTexture _renderTexture;

        private Texture2D _whiteTex;
        private Texture2D _circleTex;
        private Sprite _circleSprite;
        private Material _spriteMat;
        private Material _softMaskMat;
        private Material _backShellMat;
        private Material _nasalLineMat;
        private Material _mouthLineMat;

        private Mesh _softMaskMesh;
        private MeshRenderer _softMaskRenderer;
        private Mesh _backShellMesh;
        private MeshRenderer _backShellRenderer;
        private LineRenderer _nasalChainRenderer;
        private LineRenderer _mouthChainRenderer;

        private GameObject _frontHeadGroup;
        private GameObject _sideHeadGroup;
        private Transform _frontPupilL;
        private Transform _frontPupilR;
        private Transform _frontEyelidL;
        private Transform _frontEyelidR;
        private Transform _frontMouthCavity;
        private Transform _frontUpperLip;
        private Transform _frontLowerLip;
        private Transform _sidePupil;
        private Transform _sideOralCavity;
        private Transform _sideLowerLip;
        private Transform _sideChin;

        private Vector3[] _meshVertices;
        private Vector3[] _linePositions;

        private RawImage _viewportImage;
        private Button _frontViewBtn;
        private Button _sideViewBtn;
        private Button _xrayBtn;
        private GameObject _softModeRow;
        private Button _topDownBtn;
        private Button _rimRollBtn;
        private GameObject _kigModeRow;
        private TextMeshProUGUI _kigProgressText;
        private TextMeshProUGUI _statusText;

        public bool IsOpen => gameObject.activeSelf && _bootstrap?.MaskDonning != null && _bootstrap.MaskDonning.IsSessionOpen;
        public UnityEngine.RenderTexture RenderTexture => _renderTexture;
        public Mesh SoftMaskMesh => _softMaskMesh;
        public MeshRenderer SoftMaskRenderer => _softMaskRenderer;
        public Mesh BackShellMesh => _backShellMesh;
        public MeshRenderer BackShellRenderer => _backShellRenderer;
        public LineRenderer NasalChainRenderer => _nasalChainRenderer;
        public LineRenderer MouthChainRenderer => _mouthChainRenderer;
        public GameObject FrontZoomHeadGroup => _frontHeadGroup;
        public GameObject SideProfileHeadGroup => _sideHeadGroup;

        public void Initialize(GameBootstrap bootstrap, RectTransform canvasRect, TMP_FontAsset tmpFont)
        {
            _bootstrap = bootstrap;
            _canvasRect = canvasRect;
            _tmpFont = tmpFont;
            EnsureBuilt();
            gameObject.SetActive(false);
            if (_stageRoot != null) _stageRoot.SetActive(false);
        }

        public void OpenWindow(MaskItemData mask)
        {
            if (mask == null || _bootstrap?.MaskDonning == null)
            {
                return;
            }

            EnsureBuilt();
            DonningViewMode view = _bootstrap.MaskDonning.ViewMode;
            _bootstrap.MaskDonning.BeginSession(mask, view);
            _bootstrap.MaskDonning.Step(0.016f);

            gameObject.SetActive(true);
            if (_stageRoot != null) _stageRoot.SetActive(true);
            ApplyViewGroupVisibility(view);
            TickWindow();
        }

        public void CloseWindow()
        {
            _bootstrap?.MaskDonning?.CloseSession();
            if (_stageRoot != null) _stageRoot.SetActive(false);
            gameObject.SetActive(false);
        }

        public void SetViewMode(DonningViewMode mode)
        {
            if (_bootstrap?.MaskDonning != null)
            {
                _bootstrap.MaskDonning.ViewMode = mode;
            }

            ApplyViewGroupVisibility(mode);
            TickWindow();
        }

        public void SetSoftGesture(SoftDonningGesture gesture)
        {
            if (_bootstrap?.MaskDonning != null)
            {
                _bootstrap.MaskDonning.SoftGesture = gesture;
            }

            TickWindow();
        }

        public void TickWindow()
        {
            if (!_built || !gameObject.activeSelf || _bootstrap?.MaskDonning == null)
            {
                return;
            }

            InteractiveMaskDonningController donning = _bootstrap.MaskDonning;
            ApplyViewGroupVisibility(donning.ViewMode);
            UpdateHeadVisuals(donning);
            UpdateMaskMeshes(donning);
            UpdateAttachmentChains(donning);
            UpdateWindowUi(donning);
        }

        private void OnDestroy() => Cleanup();

        public void Cleanup()
        {
            if (_stageCamera != null)
            {
                _stageCamera.targetTexture = null;
            }

            if (_viewportImage != null)
            {
                _viewportImage.texture = null;
            }

            if (_renderTexture != null)
            {
                _renderTexture.Release();
                DestroyUnityObj(_renderTexture);
                _renderTexture = null;
            }

            DestroyUnityObj(_softMaskMesh);
            _softMaskMesh = null;
            DestroyUnityObj(_backShellMesh);
            _backShellMesh = null;
            DestroyUnityObj(_softMaskMat);
            _softMaskMat = null;
            DestroyUnityObj(_backShellMat);
            _backShellMat = null;
            DestroyUnityObj(_spriteMat);
            _spriteMat = null;
            DestroyUnityObj(_nasalLineMat);
            _nasalLineMat = null;
            DestroyUnityObj(_mouthLineMat);
            _mouthLineMat = null;
            DestroyUnityObj(_circleSprite);
            _circleSprite = null;
            DestroyUnityObj(_circleTex);
            _circleTex = null;
            DestroyUnityObj(_whiteTex);
            _whiteTex = null;
            DestroyUnityObj(_stageRoot);
            _stageRoot = null;
            _built = false;
        }

        private void EnsureBuilt()
        {
            if (_built)
            {
                return;
            }

            _built = true;
            BuildOffscreenStage();
            BuildWindowUi();
        }

        private void BuildOffscreenStage()
        {
            _whiteTex = CreateSolidTexture(4, 4, Color.white);
            _circleTex = CreateCircleTexture(64);
            _circleSprite = Sprite.Create(_circleTex, new Rect(0f, 0f, 64f, 64f), new Vector2(0.5f, 0.5f), 64f);

            Shader spriteShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("Sprites/Default");
            _spriteMat = new Material(spriteShader) { color = Color.white };
            _softMaskMat = new Material(spriteShader) { color = Color.white, mainTexture = _whiteTex };
            _backShellMat = new Material(spriteShader) { color = Color.white, mainTexture = _whiteTex };
            _nasalLineMat = new Material(spriteShader) { color = NasalTubeColor, mainTexture = _whiteTex };
            _mouthLineMat = new Material(spriteShader) { color = InnerDildoColor, mainTexture = _whiteTex };

            _renderTexture = new UnityEngine.RenderTexture(640, 480, 0, RenderTextureFormat.ARGB32)
            {
                name = "MaskDonningPreviewRT"
            };
            _renderTexture.Create();

            _stageRoot = new GameObject("MaskDonningStage");
            _stageRoot.transform.position = StageOrigin;

            var camGo = new GameObject("MaskDonningCamera", typeof(UnityEngine.Camera));
            camGo.transform.SetParent(_stageRoot.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 0f, -10f);
            _stageCamera = camGo.GetComponent<UnityEngine.Camera>();
            _stageCamera.orthographic = true;
            _stageCamera.orthographicSize = 1.65f;
            _stageCamera.nearClipPlane = 0.1f;
            _stageCamera.farClipPlane = 20f;
            _stageCamera.clearFlags = CameraClearFlags.SolidColor;
            _stageCamera.backgroundColor = StageBg;
            _stageCamera.targetTexture = _renderTexture;

            BuildFrontHeadGroup();
            BuildSideHeadGroup();

            _softMaskMesh = BuildGridMesh(5, 5, "SoftMaskPreviewMesh");
            var softGo = new GameObject("SoftMaskPreviewMesh", typeof(MeshFilter), typeof(MeshRenderer));
            softGo.transform.SetParent(_stageRoot.transform, false);
            softGo.GetComponent<MeshFilter>().sharedMesh = _softMaskMesh;
            _softMaskRenderer = softGo.GetComponent<MeshRenderer>();
            _softMaskRenderer.sharedMaterial = _softMaskMat;
            _softMaskRenderer.sortingOrder = 5;

            _backShellMesh = BuildGridMesh(5, 5, "BackShellPreviewMesh");
            var backGo = new GameObject("BackShellPreviewMesh", typeof(MeshFilter), typeof(MeshRenderer));
            backGo.transform.SetParent(_stageRoot.transform, false);
            backGo.GetComponent<MeshFilter>().sharedMesh = _backShellMesh;
            _backShellRenderer = backGo.GetComponent<MeshRenderer>();
            _backShellRenderer.sharedMaterial = _backShellMat;
            _backShellRenderer.sortingOrder = -1;
            _backShellRenderer.enabled = false;

            _nasalChainRenderer = CreateChainRenderer("NasalChainLine", _nasalLineMat, 0.045f, 4);
            _mouthChainRenderer = CreateChainRenderer("MouthChainLine", _mouthLineMat, 0.11f, 4);

            _meshVertices = new Vector3[25];
            _linePositions = new Vector3[16];
        }

        private void BuildFrontHeadGroup()
        {
            _frontHeadGroup = new GameObject("FrontZoomHead");
            _frontHeadGroup.transform.SetParent(_stageRoot.transform, false);

            CreatePart(_frontHeadGroup.transform, "Neck", new Vector2(0f, -0.82f), new Vector2(0.42f, 0.56f), SkinColor * 0.92f, 0);
            CreatePart(_frontHeadGroup.transform, "Head", new Vector2(0f, 0.02f), new Vector2(1.16f, 1.44f), SkinColor, 1);
            CreatePart(_frontHeadGroup.transform, "EyeL", new Vector2(-0.24f, 0.16f), new Vector2(0.20f, 0.11f), EyeWhiteColor, 2);
            CreatePart(_frontHeadGroup.transform, "EyeR", new Vector2(0.24f, 0.16f), new Vector2(0.20f, 0.11f), EyeWhiteColor, 2);
            _frontPupilL = CreatePart(_frontHeadGroup.transform, "PupilL", new Vector2(-0.24f, 0.16f), new Vector2(0.09f, 0.09f), PupilColor, 3);
            _frontPupilR = CreatePart(_frontHeadGroup.transform, "PupilR", new Vector2(0.24f, 0.16f), new Vector2(0.09f, 0.09f), PupilColor, 3);
            _frontEyelidL = CreatePart(_frontHeadGroup.transform, "EyelidL", new Vector2(-0.24f, 0.21f), new Vector2(0.22f, 0.08f), SkinColor * 0.94f, 4);
            _frontEyelidR = CreatePart(_frontHeadGroup.transform, "EyelidR", new Vector2(0.24f, 0.21f), new Vector2(0.22f, 0.08f), SkinColor * 0.94f, 4);
            CreatePart(_frontHeadGroup.transform, "Nostril", new Vector2(0f, -0.02f), new Vector2(0.09f, 0.05f), SkinColor * 0.78f, 2);
            _frontMouthCavity = CreatePart(_frontHeadGroup.transform, "MouthCavity", new Vector2(0f, -0.26f), new Vector2(0.26f, 0.06f), CavityColor, 2);
            _frontUpperLip = CreatePart(_frontHeadGroup.transform, "UpperLip", new Vector2(0f, -0.22f), new Vector2(0.28f, 0.06f), LipColor, 3);
            _frontLowerLip = CreatePart(_frontHeadGroup.transform, "LowerLip", new Vector2(0f, -0.30f), new Vector2(0.26f, 0.06f), LipColor, 3);
        }

        private void BuildSideHeadGroup()
        {
            _sideHeadGroup = new GameObject("SideProfileHead");
            _sideHeadGroup.transform.SetParent(_stageRoot.transform, false);

            CreatePart(_sideHeadGroup.transform, "Neck", new Vector2(-0.14f, -0.82f), new Vector2(0.44f, 0.56f), SkinColor * 0.92f, 0);
            CreatePart(_sideHeadGroup.transform, "Cranium", new Vector2(-0.04f, 0.04f), new Vector2(1.12f, 1.40f), SkinColor, 1);
            CreatePart(_sideHeadGroup.transform, "NoseProfile", new Vector2(0.50f, 0.04f), new Vector2(0.24f, 0.16f), SkinColor, 1);
            CreatePart(_sideHeadGroup.transform, "NasalPassage", new Vector2(0.32f, 0.04f), new Vector2(0.38f, 0.06f), new Color(0.32f, 0.14f, 0.18f, 0.65f), 2);
            CreatePart(_sideHeadGroup.transform, "NostrilEntry", new Vector2(0.51f, -0.02f), new Vector2(0.08f, 0.05f), CavityColor, 2);
            CreatePart(_sideHeadGroup.transform, "Eye", new Vector2(0.22f, 0.18f), new Vector2(0.14f, 0.10f), EyeWhiteColor, 2);
            _sidePupil = CreatePart(_sideHeadGroup.transform, "Pupil", new Vector2(0.24f, 0.18f), new Vector2(0.07f, 0.07f), PupilColor, 3);
            _sideOralCavity = CreatePart(_sideHeadGroup.transform, "OralPassage", new Vector2(0.28f, -0.25f), new Vector2(0.44f, 0.07f), CavityColor, 2);
            CreatePart(_sideHeadGroup.transform, "UpperLip", new Vector2(0.48f, -0.20f), new Vector2(0.15f, 0.06f), LipColor, 3);
            _sideLowerLip = CreatePart(_sideHeadGroup.transform, "LowerLip", new Vector2(0.45f, -0.31f), new Vector2(0.15f, 0.06f), LipColor, 3);
            _sideChin = CreatePart(_sideHeadGroup.transform, "Chin", new Vector2(0.36f, -0.44f), new Vector2(0.28f, 0.18f), SkinColor, 1);
        }

        private Transform CreatePart(Transform parent, string partName, Vector2 pos, Vector2 scale, Color color, int order)
        {
            var go = new GameObject(partName, typeof(SpriteRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
            go.transform.localScale = new Vector3(scale.x, scale.y, 1f);
            var sr = go.GetComponent<SpriteRenderer>();
            sr.sprite = _circleSprite;
            sr.sharedMaterial = _spriteMat;
            sr.color = color;
            sr.sortingOrder = order;
            return go.transform;
        }

        private LineRenderer CreateChainRenderer(string lineName, Material mat, float width, int order)
        {
            var go = new GameObject(lineName, typeof(LineRenderer));
            go.transform.SetParent(_stageRoot.transform, false);
            var lr = go.GetComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.sharedMaterial = mat;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.numCapVertices = 4;
            lr.sortingOrder = order;
            lr.enabled = false;
            return lr;
        }

        private void BuildWindowUi()
        {
            _windowRect = gameObject.GetComponent<RectTransform>();
            _windowRect.anchorMin = new Vector2(0.5f, 0.5f);
            _windowRect.anchorMax = new Vector2(0.5f, 0.5f);
            _windowRect.pivot = new Vector2(0.5f, 0.5f);
            _windowRect.sizeDelta = new Vector2(660f, 640f);
            _windowRect.anchoredPosition = Vector2.zero;
            gameObject.AddComponent<Image>().color = WindowBg;

            var vlg = gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.padding = new RectOffset(8, 8, 8, 8);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandHeight = false;

            // Header bar (draggable)
            RectTransform header = CreatePanel(_windowRect, "HeaderBar", HeaderBg, 34f);
            var dragHandle = header.gameObject.AddComponent<WindowDragHandle>();
            dragHandle.Bind(_windowRect, _canvasRect);
            var headerLayout = header.gameObject.AddComponent<HorizontalLayoutGroup>();
            headerLayout.spacing = 6f;
            headerLayout.padding = new RectOffset(8, 4, 2, 2);
            headerLayout.childControlWidth = true;
            headerLayout.childControlHeight = true;
            headerLayout.childForceExpandWidth = false;

            RectTransform titleRt = CreateRect(header, "Title");
            titleRt.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            CreateText(titleRt, "マスク手動装着・挿入ウィンドウ", 15f, TextAlignmentOptions.MidlineLeft);

            Button closeBtn = AddButton(header, "×", CloseWindow, width: 32f);
            closeBtn.gameObject.name = "Btn_×";

            // View & X-Ray row
            RectTransform viewRow = CreateRow(_windowRect, 30f);
            _frontViewBtn = AddButton(viewRow, "顔拡大（正面）", () => SetViewMode(DonningViewMode.FrontZoom));
            _sideViewBtn = AddButton(viewRow, "横顔表示", () => SetViewMode(DonningViewMode.SideProfile));
            _xrayBtn = AddButton(viewRow, "透過 (X-Ray)", () =>
            {
                if (_bootstrap?.MaskSystem != null)
                {
                    _bootstrap.MaskSystem.SetXRayPreview(!_bootstrap.MaskSystem.XRayPreviewEnabled);
                }
                TickWindow();
            });

            // Soft gesture row
            RectTransform softRow = CreateRow(_windowRect, 30f);
            _softModeRow = softRow.gameObject;
            _topDownBtn = AddButton(softRow, "上から入れ込む", () => SetSoftGesture(SoftDonningGesture.TopDownPull));
            _rimRollBtn = AddButton(softRow, "めくって被せる", () => SetSoftGesture(SoftDonningGesture.RimRollOver));

            // Kigurumi clamshell row
            RectTransform kigRow = CreateRow(_windowRect, 30f);
            _kigModeRow = kigRow.gameObject;
            RectTransform kigLabelRt = CreateRect(kigRow, "KigInfo");
            kigLabelRt.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            _kigProgressText = CreateText(kigLabelRt, "Kigurumi前後分割：前半分を顔へ→後半分で挟み込み", 14f, TextAlignmentOptions.MidlineLeft);

            // Interactive PiP viewport
            RectTransform vpRt = CreateRect(_windowRect, "Viewport");
            var vpLe = vpRt.gameObject.AddComponent<LayoutElement>();
            vpLe.preferredHeight = 460f;
            vpLe.minHeight = 460f;
            vpLe.flexibleHeight = 1f;
            _viewportImage = vpRt.gameObject.AddComponent<RawImage>();
            _viewportImage.texture = _renderTexture;
            var viewportInput = vpRt.gameObject.AddComponent<MaskDonningViewport>();
            viewportInput.Bind(this);

            // Bottom status bar
            RectTransform statusRt = CreatePanel(_windowRect, "StatusBar", HeaderBg, 38f);
            _statusText = CreateText(statusRt, string.Empty, 14f, TextAlignmentOptions.MidlineLeft, wrap: true);
        }

        private void ApplyViewGroupVisibility(DonningViewMode view)
        {
            if (_frontHeadGroup != null) _frontHeadGroup.SetActive(view == DonningViewMode.FrontZoom);
            if (_sideHeadGroup != null) _sideHeadGroup.SetActive(view == DonningViewMode.SideProfile);
        }

        private void UpdateHeadVisuals(InteractiveMaskDonningController donning)
        {
            FacialRigOutput facial = _bootstrap.LastFacialOutput;
            float mouthOpen = Mathf.Clamp01(Mathf.Max(facial.MouthOpen, donning.RequiredMouthOpen01));
            Vector2 gaze = facial.EyeGazeOffset * 0.04f;

            if (_frontPupilL != null) _frontPupilL.localPosition = new Vector3(-0.24f + gaze.x, 0.16f + gaze.y, 0f);
            if (_frontPupilR != null) _frontPupilR.localPosition = new Vector3(0.24f + gaze.x, 0.16f + gaze.y, 0f);
            float lidScale = Mathf.Lerp(0.14f, 0.03f, Mathf.Clamp01(facial.EyelidOpen));
            if (_frontEyelidL != null) _frontEyelidL.localScale = new Vector3(0.22f, lidScale, 1f);
            if (_frontEyelidR != null) _frontEyelidR.localScale = new Vector3(0.22f, lidScale, 1f);
            if (_frontMouthCavity != null) _frontMouthCavity.localScale = new Vector3(0.26f, 0.04f + mouthOpen * 0.22f, 1f);
            if (_frontUpperLip != null) _frontUpperLip.localPosition = new Vector3(0f, -0.22f + mouthOpen * 0.04f, 0f);
            if (_frontLowerLip != null) _frontLowerLip.localPosition = new Vector3(0f, -0.30f - mouthOpen * 0.12f, 0f);

            if (_sidePupil != null) _sidePupil.localPosition = new Vector3(0.24f + gaze.x * 0.6f, 0.18f + gaze.y * 0.6f, 0f);
            if (_sideOralCavity != null) _sideOralCavity.localScale = new Vector3(0.44f, 0.05f + mouthOpen * 0.18f, 1f);
            if (_sideLowerLip != null) _sideLowerLip.localPosition = new Vector3(0.45f, -0.31f - mouthOpen * 0.11f, 0f);
            if (_sideChin != null) _sideChin.localPosition = new Vector3(0.36f, -0.44f - mouthOpen * 0.08f, 0f);
        }

        private void UpdateMaskMeshes(InteractiveMaskDonningController donning)
        {
            SlotColorSettings cs = _bootstrap.Equipment.GetSlot(EquipSlot.HoodMask).ColorSettings;
            Color maskColor = cs.UseNativeAssetColor ? Color.white : cs.Tint;
            bool xray = _bootstrap.MaskSystem.XRayPreviewEnabled;
            float alpha = xray ? 0.42f : Mathf.Clamp01(cs.Alpha);
            maskColor.a = alpha;

            if (_softMaskMat != null) _softMaskMat.color = maskColor;
            UpdateGridMesh(_softMaskMesh, donning.SoftMaskSim);

            bool clamshell = donning.IsHardClamshell;
            if (_backShellRenderer != null) _backShellRenderer.enabled = clamshell;
            if (clamshell)
            {
                Color backColor = Color.Lerp(maskColor, new Color(0.22f, 0.24f, 0.30f, 1f), 0.35f);
                backColor.a = alpha;
                if (_backShellMat != null) _backShellMat.color = backColor;
                UpdateGridMesh(_backShellMesh, donning.BackShellSim);
            }
        }

        private void UpdateGridMesh(Mesh mesh, SoftMaskMeshSim sim)
        {
            if (mesh == null || sim == null)
            {
                return;
            }

            int count = Mathf.Min(sim.Positions.Length, _meshVertices.Length);
            for (int i = 0; i < count; i++)
            {
                Vector2 p = sim.Positions[i];
                _meshVertices[i] = new Vector3(p.x, p.y, 0f);
            }

            mesh.vertices = _meshVertices;
            mesh.RecalculateBounds();
        }

        private void UpdateAttachmentChains(InteractiveMaskDonningController donning)
        {
            bool hasNasal = donning.NasalChainSim.Kind != HangingAttachmentKind.None;
            UpdateChain(_nasalChainRenderer, donning.NasalChainSim, hasNasal, 0.045f, NasalTubeColor, _nasalLineMat);

            HangingAttachmentKind mouthKind = donning.MouthChainSim.Kind;
            bool hasMouth = mouthKind != HangingAttachmentKind.None;
            float mouthWidth = mouthKind == HangingAttachmentKind.InnerDildo ? 0.13f : 0.09f;
            Color mouthTint = mouthKind == HangingAttachmentKind.InnerDildo ? InnerDildoColor : MouthpieceColor;
            UpdateChain(_mouthChainRenderer, donning.MouthChainSim, hasMouth, mouthWidth, mouthTint, _mouthLineMat);
        }

        private void UpdateChain(
            LineRenderer lr,
            HangingAttachmentChainSim sim,
            bool active,
            float width,
            Color tint,
            Material mat)
        {
            if (lr == null)
            {
                return;
            }

            lr.enabled = active;
            if (!active || sim == null || sim.Nodes == null)
            {
                return;
            }

            if (mat != null) mat.color = tint;
            lr.startWidth = width;
            lr.endWidth = width;

            int count = Mathf.Min(sim.Nodes.Length, _linePositions.Length);
            for (int i = 0; i < count; i++)
            {
                Vector2 n = sim.Nodes[i];
                _linePositions[i] = new Vector3(n.x, n.y, 0f);
            }

            lr.positionCount = count;
            lr.SetPositions(_linePositions);
        }

        private void UpdateWindowUi(InteractiveMaskDonningController donning)
        {
            SetButtonHighlight(_frontViewBtn, donning.ViewMode == DonningViewMode.FrontZoom);
            SetButtonHighlight(_sideViewBtn, donning.ViewMode == DonningViewMode.SideProfile);
            SetButtonHighlight(_xrayBtn, _bootstrap.MaskSystem.XRayPreviewEnabled);

            bool clamshell = donning.IsHardClamshell;
            if (_softModeRow != null) _softModeRow.SetActive(!clamshell);
            if (_kigModeRow != null) _kigModeRow.SetActive(clamshell);

            if (!clamshell)
            {
                SetButtonHighlight(_topDownBtn, donning.SoftGesture == SoftDonningGesture.TopDownPull);
                SetButtonHighlight(_rimRollBtn, donning.SoftGesture == SoftDonningGesture.RimRollOver);
            }
            else if (_kigProgressText != null)
            {
                _kigProgressText.text =
                    $"Kigurumi前後分割：前半分を顔へ→後半分で挟み込み (前: {donning.FrontShellFit01 * 100f:0}% / 後: {donning.BackShellFit01 * 100f:0}%)";
            }

            if (_statusText != null)
            {
                _statusText.text = FormatStageInstruction(donning);
            }
        }

        private static string FormatStageInstruction(InteractiveMaskDonningController donning)
        {
            switch (donning.Stage)
            {
                case DonningStage.IdleInTray:
                    if (donning.IsHardClamshell)
                    {
                        return "前シェルをドラッグして顔へ被せ、後ろシェルで挟み込んでください";
                    }
                    return donning.SoftGesture == SoftDonningGesture.TopDownPull
                        ? "マスクをドラッグして顔（鼻・口）へ当て、頭頂から引き下げてください"
                        : "マスクをドラッグして顎下から上へめくり被せてください";
                case DonningStage.Carrying:
                    return "顔の近くへ運んでください（鼻・口パーツがある場合は位置を合わせて挿入）";
                case DonningStage.InsertingInterior:
                    return "そのまま鼻・口へゆっくり押し込んでください";
                case DonningStage.WrappingOrClamping:
                    if (donning.IsHardClamshell)
                    {
                        return $"前後シェルを頭の中心まで押し当てて密着ロックさせてください ({donning.ClamshellClampProgress01 * 100f:0}%)";
                    }
                    return donning.SoftGesture == SoftDonningGesture.TopDownPull
                        ? $"頭の上から下へ引き下ろして密着させてください ({donning.SoftWrapProgress01 * 100f:0}%)"
                        : $"顎から頭頂へ向かってめくり上げてください ({donning.SoftWrapProgress01 * 100f:0}%)";
                case DonningStage.Seated:
                    return "装着完了！";
                default:
                    return string.Empty;
            }
        }

        internal bool TryViewportToStagePos(RectTransform rectTransform, Vector2 screenPos, UnityEngine.Camera eventCamera, out Vector2 stagePos)
        {
            stagePos = Vector2.zero;
            if (_stageCamera == null || rectTransform == null)
            {
                return false;
            }

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPos, eventCamera, out Vector2 localPoint))
            {
                return false;
            }

            Rect rect = rectTransform.rect;
            if (rect.width <= 1e-4f || rect.height <= 1e-4f)
            {
                return false;
            }

            float u = Mathf.Clamp01((localPoint.x - rect.xMin) / rect.width);
            float v = Mathf.Clamp01((localPoint.y - rect.yMin) / rect.height);
            Vector3 world = _stageCamera.ViewportToWorldPoint(new Vector3(u, v, -_stageCamera.transform.localPosition.z));
            stagePos = new Vector2(world.x - StageOrigin.x, world.y - StageOrigin.y);
            return true;
        }

        internal void HandleViewportBeginDrag(Vector2 stagePos)
        {
            _bootstrap?.MaskDonning?.BeginPointerDrag(stagePos);
            TickWindow();
        }

        internal void HandleViewportDrag(Vector2 stagePos, Vector2 stageDelta)
        {
            _bootstrap?.MaskDonning?.UpdatePointerDrag(stagePos, stageDelta);
            TickWindow();
        }

        internal void HandleViewportEndDrag()
        {
            _bootstrap?.MaskDonning?.EndPointerDrag();
            TickWindow();
        }

        private static Mesh BuildGridMesh(int cols, int rows, string meshName)
        {
            var mesh = new Mesh { name = meshName };
            int vCount = cols * rows;
            var verts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            for (int r = 0; r < rows; r++)
            {
                float v = (float)r / (rows - 1);
                for (int c = 0; c < cols; c++)
                {
                    float u = (float)c / (cols - 1);
                    int idx = r * cols + c;
                    verts[idx] = new Vector3(u - 0.5f, v - 0.5f, 0f);
                    uvs[idx] = new Vector2(u, v);
                }
            }

            var tris = new int[(cols - 1) * (rows - 1) * 6];
            int t = 0;
            for (int r = 0; r < rows - 1; r++)
            {
                for (int c = 0; c < cols - 1; c++)
                {
                    int bl = r * cols + c;
                    int br = bl + 1;
                    int tl = (r + 1) * cols + c;
                    int tr = tl + 1;
                    tris[t++] = bl;
                    tris[t++] = tl;
                    tris[t++] = tr;
                    tris[t++] = bl;
                    tris[t++] = tr;
                    tris[t++] = br;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Texture2D CreateSolidTexture(int w, int h, Color col)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false);
            var pixels = new Color[w * h];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = col;
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateCircleTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
            var pixels = new Color[size * size];
            float inv = 2f / (size - 1);
            for (int y = 0; y < size; y++)
            {
                float ny = y * inv - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = x * inv - 1f;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Clamp01((1f - d) * 16f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static void DestroyUnityObj(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private static void SetButtonHighlight(Button btn, bool active)
        {
            if (btn == null) return;
            var img = btn.GetComponent<Image>();
            if (img != null) img.color = active ? AccentColor : ButtonBg;
        }

        private RectTransform CreateRect(Transform parent, string objName)
        {
            var go = new GameObject(objName, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        private RectTransform CreatePanel(Transform parent, string objName, Color color, float preferredHeight)
        {
            RectTransform rt = CreateRect(parent, objName);
            rt.gameObject.AddComponent<Image>().color = color;
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = preferredHeight;
            le.minHeight = preferredHeight;
            return rt;
        }

        private RectTransform CreateRow(Transform parent, float height)
        {
            RectTransform row = CreateRect(parent, "Row");
            var le = row.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 6f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            return row;
        }

        private TextMeshProUGUI CreateText(Transform parent, string content, float fontSize, TextAlignmentOptions alignment, bool wrap = false)
        {
            RectTransform rt = CreateRect(parent, "Text");
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(6f, 0f);
            rt.offsetMax = new Vector2(-6f, 0f);
            var txt = rt.gameObject.AddComponent<TextMeshProUGUI>();
            txt.font = _tmpFont;
            txt.fontSize = Mathf.Max(14f, fontSize);
            txt.alignment = alignment;
            txt.color = TextColor;
            txt.text = content;
            txt.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            txt.raycastTarget = false;
            return txt;
        }

        private Button AddButton(Transform parent, string label, Action onClick, float width = 0f)
        {
            RectTransform rt = CreateRect(parent, "Btn_" + label);
            rt.gameObject.AddComponent<Image>().color = ButtonBg;
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 28f;
            le.minHeight = 28f;
            if (width > 0f) le.preferredWidth = width;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            CreateText(rt, label, 14f, TextAlignmentOptions.Center);
            return btn;
        }

        private sealed class WindowDragHandle : MonoBehaviour, IDragHandler
        {
            private RectTransform _target;
            private RectTransform _bounds;

            public void Bind(RectTransform target, RectTransform bounds)
            {
                _target = target;
                _bounds = bounds;
            }

            public void OnDrag(PointerEventData eventData)
            {
                if (_target == null || _bounds == null) return;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_bounds, eventData.position, eventData.pressEventCamera, out Vector2 curr) &&
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(_bounds, eventData.position - eventData.delta, eventData.pressEventCamera, out Vector2 prev))
                {
                    Vector2 next = _target.anchoredPosition + (curr - prev);
                    Vector2 halfBound = _bounds.rect.size * 0.5f;
                    Vector2 halfTarget = _target.rect.size * 0.5f;
                    float maxX = Mathf.Max(0f, halfBound.x - halfTarget.x);
                    float maxY = Mathf.Max(0f, halfBound.y - halfTarget.y);
                    next.x = Mathf.Clamp(next.x, -maxX, maxX);
                    next.y = Mathf.Clamp(next.y, -maxY, maxY);
                    _target.anchoredPosition = next;
                }
            }
        }
    }

    public sealed class MaskDonningViewport : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private MaskDonningWindowController _owner;
        private RectTransform _rect;
        private Vector2 _lastStagePos;
        private bool _dragging;

        internal void Bind(MaskDonningWindowController owner)
        {
            _owner = owner;
            _rect = transform as RectTransform;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_owner == null || eventData.button != PointerEventData.InputButton.Left) return;
            if (_owner.TryViewportToStagePos(_rect, eventData.position, eventData.pressEventCamera, out Vector2 stagePos))
            {
                _lastStagePos = stagePos;
                _dragging = true;
                _owner.HandleViewportBeginDrag(stagePos);
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!_dragging || _owner == null) return;
            if (_owner.TryViewportToStagePos(_rect, eventData.position, eventData.pressEventCamera, out Vector2 stagePos))
            {
                Vector2 delta = stagePos - _lastStagePos;
                _lastStagePos = stagePos;
                _owner.HandleViewportDrag(stagePos, delta);
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!_dragging || _owner == null) return;
            _dragging = false;
            _owner.HandleViewportEndDrag();
        }
    }
}
