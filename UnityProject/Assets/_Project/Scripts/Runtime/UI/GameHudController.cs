using System;
using System.Collections.Generic;
using BDSMGame.Core.Animation;
using BDSMGame.Core.Audio;
using BDSMGame.Core.Equipment;
using BDSMGame.Core.Physiology;
using BDSMGame.Core.Poses;
using BDSMGame.Core.Residue;
using BDSMGame.Core.Toys;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BDSMGame.Runtime.UI
{
    public sealed class GameHudController : MonoBehaviour
    {
        private static readonly Color PanelBg = new Color(0.07f, 0.07f, 0.10f, 0.86f);
        private static readonly Color SectionBg = new Color(0.13f, 0.13f, 0.18f, 0.92f);
        private static readonly Color ButtonBg = new Color(0.20f, 0.21f, 0.28f, 0.95f);
        private static readonly Color AccentColor = new Color(0.76f, 0.24f, 0.48f, 1f);
        private static readonly Color TextColor = new Color(0.94f, 0.94f, 0.97f, 1f);
        private static readonly Color HintBg = new Color(0.05f, 0.05f, 0.08f, 0.72f);

        private GameBootstrap _bootstrap;
        private TMP_FontAsset _tmpFont;
        private Font _createdOsFont;
        private bool _built;

        private RectTransform _canvasRect;
        private GameObject _hudContentRoot;
        private GameObject _showHudFloatingButton;
        private GameObject _leftBody;
        private GameObject _rightBody;
        private GameObject _leftTabMaskRoot;
        private GameObject _leftTabSuitRoot;
        private GameObject _rightTabToyRoot;
        private GameObject _rightTabStatusRoot;
        private int _leftTabIndex;
        private int _rightTabIndex;

        private GameObject _subtitleBanner;
        private TextMeshProUGUI _subtitleText;
        private float _subtitleTimer;

        private GameObject _toastBanner;
        private TextMeshProUGUI _toastText;
        private float _toastTimer;

        private GameObject _toolCursorBadge;
        private RectTransform _toolCursorRect;
        private TextMeshProUGUI _toolCursorText;

        private TextMeshProUGUI _maskLabel;
        private TextMeshProUGUI _residueLabel;
        private TextMeshProUGUI _stateLabel;
        private MeterUi _arousalMeter;
        private MeterUi _edgeMeter;
        private MeterUi _breathMeter;
        private MeterUi _airflowMeter;
        private MeterUi _asphyxMeter;
        private MeterUi _faceFlushMeter;
        private MeterUi _facePallorMeter;

        private Slider _mouthApertureSlider;
        private Slider _airValveSlider;
        private Slider _suitHalfOffSlider;
        private Slider _chestZipperSlider;
        private Slider _crotchZipperSlider;
        private Slider _manualMouthOpenSlider;
        private Slider _manualMouthWidthSlider;
        private Slider _manualTongueOutSlider;
        private Slider _manualEyelidOpenSlider;

        private Button _leftTabMaskBtn;
        private Button _leftTabSuitBtn;
        private Button _rightTabToyBtn;
        private Button _rightTabStatusBtn;
        private Button _suitEquipBtn;
        private Button _suitUnequipBtn;

        private readonly Dictionary<PoseId, Button> _poseBtns = new Dictionary<PoseId, Button>();
        private readonly Dictionary<CameraPreset, Button> _camBtns = new Dictionary<CameraPreset, Button>();
        private readonly Dictionary<ToyCategory, Button> _toyBtns = new Dictionary<ToyCategory, Button>();
        private readonly Dictionary<VibePattern, Button> _patternBtns = new Dictionary<VibePattern, Button>();
        private readonly Dictionary<SuitMaterialType, Button> _matBtns = new Dictionary<SuitMaterialType, Button>();
        private readonly Dictionary<CrotchStyle, Button> _crotchBtns = new Dictionary<CrotchStyle, Button>();
        private readonly Dictionary<MouthApertureMode, Button> _apertureBtns = new Dictionary<MouthApertureMode, Button>();
        private readonly Dictionary<MaskNasalAttachment, Button> _nasalBtns = new Dictionary<MaskNasalAttachment, Button>();
        private readonly Dictionary<MaskMouthInteriorAttachment, Button> _mouthIntBtns = new Dictionary<MaskMouthInteriorAttachment, Button>();
        private readonly Dictionary<TubeRoutingMode, Button> _routingBtns = new Dictionary<TubeRoutingMode, Button>();
        private readonly Dictionary<EquipSlot, (Toggle toggle, Image box)> _slotToggles = new Dictionary<EquipSlot, (Toggle, Image)>();
        private readonly List<(Toggle toggle, Image box)> _allToggleBoxes = new List<(Toggle, Image)>();

        private PoseId _activePose = PoseId.XFrameRestraint;
        private CameraPreset _activeCameraPreset = CameraPreset.Full;
        private int _maskIndex = -1;
        private Color _maskBaseColor = new Color(0.10f, 0.10f, 0.12f, 1f);
        private float _maskGloss = 0.92f;
        private float _maskAlpha = 1f;
        private Color _suitBaseColor = new Color(0.10f, 0.10f, 0.12f, 1f);
        private float _suitGloss = 0.92f;
        private float _suitAlpha = 1f;
        private TubeRoutingMode _tubeRouting = TubeRoutingMode.External;
        private VibePattern _activePattern = VibePattern.Continuous;
        private float _pistonSpeed = 1.2f;
        private bool _autoPiston = true;
        private readonly float[] _rotorIntensities = { 0.6f, 0.6f, 0.6f };

        private bool _facialOverrideEnabled;
        private bool _cursorGazeFollow = true;
        private float _manualMouthOpen = 0.25f;
        private float _manualMouthWidth;
        private float _manualTongueOut;
        private float _manualEyelidOpen = 1f;

        public event Action<PoseId> OnPoseRequested;

        public bool IsHudVisible { get; private set; } = true;
        public string CurrentBeggingSubtitle { get; private set; } = string.Empty;
        public bool IsBeggingSubtitleVisible => _subtitleBanner != null && _subtitleBanner.activeSelf;
        public string LastToastMessage { get; private set; } = string.Empty;
        public bool IsToastVisible => _toastBanner != null && _toastBanner.activeSelf;
        public Slider MaskHalfOffSlider { get; private set; }
        public MaskDonningWindowController DonningWindow { get; private set; }

        private struct MeterUi
        {
            public Image Fill;
            public TextMeshProUGUI ValueText;
        }

        public void Bind(GameBootstrap bootstrap)
        {
            _bootstrap = bootstrap;
            if (_bootstrap?.ActivePoseProfile != null)
            {
                _activePose = _bootstrap.ActivePoseProfile.PoseId;
            }
            EnsureUiBuilt();
            RefreshMaskLabel();
            RefreshInteractiveAndVisualState();
        }

        public void SetHudVisible(bool visible)
        {
            IsHudVisible = visible;
            if (_hudContentRoot != null) _hudContentRoot.SetActive(visible);
            if (_showHudFloatingButton != null) _showHudFloatingButton.SetActive(!visible);
        }

        public void ShowBeggingSubtitle(string text, float duration = 2.6f)
        {
            if (_bootstrap != null && !_bootstrap.BeggingSubtitlesEnabled)
            {
                return;
            }

            EnsureUiBuilt();
            CurrentBeggingSubtitle = text ?? string.Empty;
            _subtitleTimer = Mathf.Max(0.2f, duration);
            if (_subtitleText != null) _subtitleText.text = CurrentBeggingSubtitle;
            if (_subtitleBanner != null) _subtitleBanner.SetActive(!string.IsNullOrEmpty(CurrentBeggingSubtitle));
        }

        public void ShowToast(string message, float duration = 2.5f)
        {
            EnsureUiBuilt();
            LastToastMessage = message ?? string.Empty;
            _toastTimer = Mathf.Max(0.2f, duration);
            if (_toastText != null) _toastText.text = LastToastMessage;
            if (_toastBanner != null) _toastBanner.SetActive(!string.IsNullOrEmpty(LastToastMessage));
        }

        public void TickHud(float dt, in PhysiologySnapshot snap)
        {
            if (!_built)
            {
                return;
            }

            float safeDt = Mathf.Max(0f, dt);
            if (_subtitleTimer > 0f)
            {
                _subtitleTimer -= safeDt;
                if (_subtitleTimer <= 0f && _subtitleBanner != null)
                {
                    _subtitleBanner.SetActive(false);
                }
            }

            if (_toastTimer > 0f)
            {
                _toastTimer -= safeDt;
                if (_toastTimer <= 0f && _toastBanner != null)
                {
                    _toastBanner.SetActive(false);
                }
            }

            SetMeter(_arousalMeter, snap.Arousal / 100f, $"{snap.Arousal:0}%");
            SetMeter(_edgeMeter, snap.EdgeTension / 100f, $"{snap.EdgeTension:0}%");
            SetMeter(_breathMeter, snap.BreathingIntensity / 100f, $"{snap.BreathingIntensity:0}%");
            SetMeter(_airflowMeter, snap.AirflowCapacity, $"{snap.AirflowCapacity * 100f:0}%");
            SetMeter(_asphyxMeter, snap.Asphyxiation / 100f, $"{snap.Asphyxiation:0}%");

            FacialRigOutput facial = _bootstrap != null ? _bootstrap.LastFacialOutput : default;
            SetMeter(_faceFlushMeter, facial.FaceFlush, $"{facial.FaceFlush * 100f:0}%");
            SetMeter(_facePallorMeter, facial.FacePallor, $"{facial.FacePallor * 100f:0}%");

            if (_stateLabel != null)
            {
                BreathAudioState breathState = _bootstrap?.Audio != null
                    ? _bootstrap.Audio.CurrentRoutingState.ActiveBreathState
                    : AudioRoutingLogic.ResolveBreathAudioState(in snap);
                string beg = snap.IsBegging ? " [懇願中]" : string.Empty;
                _stateLabel.text = $"状態: {FormatArousalState(snap.ArousalState)} / 意識: {FormatConsciousnessState(snap.ConsciousnessState)}{beg}\n呼吸音: {FormatBreathAudioState(breathState)}";
            }

            RefreshMaskLabel();
            RefreshInteractiveAndVisualState();

            if (_residueLabel != null && _bootstrap?.Residue != null)
            {
                var r = _bootstrap.Residue;
                float bSw = r.GetTotalResidue(ResidueTarget.Body, ResidueKind.Sweat);
                float bMu = r.GetTotalResidue(ResidueTarget.Body, ResidueKind.Mucus);
                float bLj = r.GetTotalResidue(ResidueTarget.Body, ResidueKind.LoveJuice);
                float mRes = Mathf.Max(
                    r.GetTotalResidue(ResidueTarget.Mask, ResidueKind.Sweat),
                    r.GetTotalResidue(ResidueTarget.Mask, ResidueKind.Mucus));
                float sRes = Mathf.Max(
                    r.GetTotalResidue(ResidueTarget.Suit, ResidueKind.Sweat),
                    r.GetTotalResidue(ResidueTarget.Suit, ResidueKind.LoveJuice));
                _residueLabel.text = $"体 汗:{bSw * 100f:0}% 粘液:{bMu * 100f:0}% 愛液:{bLj * 100f:0}%\nマスク:{mRes * 100f:0}%  スーツ:{sRes * 100f:0}%";
            }
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
            {
                SetHudVisible(!IsHudVisible);
            }

            UpdateToolCursorBadge();
        }

        private void OnDestroy()
        {
            DonningWindow?.Cleanup();
            DestroyUnityObject(_tmpFont);
            _tmpFont = null;
            DestroyUnityObject(_createdOsFont);
            _createdOsFont = null;
        }

        private static void DestroyUnityObject(UnityEngine.Object obj)
        {
            if (obj == null)
            {
                return;
            }

            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private TMP_FontAsset ResolveTmpJapaneseFont()
        {
            Font osFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Yu Gothic UI", "Meiryo", "MS Gothic", "Arial" }, 32);
            if (osFont != null)
            {
                _createdOsFont = osFont;
            }
            else
            {
                osFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            if (osFont == null)
            {
                return null;
            }

            TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(osFont);
            if (asset != null)
            {
                asset.atlasPopulationMode = AtlasPopulationMode.Dynamic;
            }
            return asset;
        }

        private void EnsureUiBuilt()
        {
            if (_built)
            {
                return;
            }

            _built = true;
            _tmpFont = ResolveTmpJapaneseFont();

            var canvasGo = new GameObject("HUDCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _canvasRect = canvasGo.GetComponent<RectTransform>();
            _hudContentRoot = CreateRect(_canvasRect, "HudContent", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            var hudRect = _hudContentRoot.GetComponent<RectTransform>();

            BuildTopBar(hudRect);
            BuildLeftPanel(hudRect);
            BuildRightPanel(hudRect);
            BuildBottomRightHint(hudRect);
            BuildSubtitleBanner(_canvasRect);
            BuildToastBanner(_canvasRect);
            BuildToolCursorBadge(_canvasRect);

            RectTransform showBtnRect = CreateRect(_canvasRect, "ShowHudButton", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-176f, -44f), new Vector2(-8f, -6f));
            _showHudFloatingButton = showBtnRect.gameObject;
            _showHudFloatingButton.AddComponent<Image>().color = PanelBg;
            _showHudFloatingButton.AddComponent<Button>().onClick.AddListener(() => SetHudVisible(true));
            CreateText(showBtnRect, "UI表示 (Tab)", 14f, TextAlignmentOptions.Center);
            _showHudFloatingButton.SetActive(false);

            var donningGo = new GameObject("MaskDonningWindow", typeof(RectTransform));
            donningGo.transform.SetParent(_canvasRect, false);
            DonningWindow = donningGo.AddComponent<MaskDonningWindowController>();
            DonningWindow.Initialize(_bootstrap, _canvasRect, _tmpFont);

            SwitchLeftTab(0);
            SwitchRightTab(0);
        }

        private void BuildTopBar(RectTransform parent)
        {
            RectTransform bar = CreatePanel(parent, "TopBar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(8f, -46f), new Vector2(-8f, -6f), PanelBg);
            var layout = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 6f;
            layout.padding = new RectOffset(8, 8, 5, 5);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;

            _poseBtns[PoseId.XFrameRestraint] = AddButton(bar, "X字拘束", () => RequestPose(PoseId.XFrameRestraint));
            _poseBtns[PoseId.ChairSpread] = AddButton(bar, "拘束椅子", () => RequestPose(PoseId.ChairSpread));
            _poseBtns[PoseId.StandingRestraint] = AddButton(bar, "立ち拘束", () => RequestPose(PoseId.StandingRestraint));
            _poseBtns[PoseId.FreeStanding] = AddButton(bar, "自由立ち", () => RequestPose(PoseId.FreeStanding));

            _camBtns[CameraPreset.Full] = AddButton(bar, "全身", () => ApplyCameraPreset(CameraPreset.Full));
            _camBtns[CameraPreset.Face] = AddButton(bar, "顔", () => ApplyCameraPreset(CameraPreset.Face));
            _camBtns[CameraPreset.Chest] = AddButton(bar, "胸", () => ApplyCameraPreset(CameraPreset.Chest));
            _camBtns[CameraPreset.Lower] = AddButton(bar, "下半身", () => ApplyCameraPreset(CameraPreset.Lower));

            AddButton(bar, "UI非表示 (Tab)", () => SetHudVisible(false));
        }

        private void BuildLeftPanel(RectTransform parent)
        {
            RectTransform container = CreatePanel(parent, "LeftPanel", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(8f, 42f), new Vector2(368f, -54f), PanelBg);
            RectTransform header = CreatePanel(container, "LeftHeader", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -34f), Vector2.zero, SectionBg);
            AddButton(header, "マスク・衣装・拘束 [開閉]", () => _leftBody.SetActive(!_leftBody.activeSelf), fillParent: true);

            RectTransform body = CreateRect(container, "LeftBody", Vector2.zero, Vector2.one, new Vector2(0f, 0f), new Vector2(0f, -36f));
            _leftBody = body.gameObject;

            RectTransform tabBar = CreatePanel(body, "LeftTabBar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(4f, -34f), new Vector2(-4f, -2f), SectionBg);
            var tabLayout = tabBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            tabLayout.spacing = 4f;
            tabLayout.padding = new RectOffset(2, 2, 2, 2);
            tabLayout.childControlWidth = true;
            tabLayout.childControlHeight = true;
            tabLayout.childForceExpandWidth = true;

            _leftTabMaskBtn = AddButton(tabBar, "マスク", () => SwitchLeftTab(0), fillParent: true);
            _leftTabSuitBtn = AddButton(tabBar, "衣装・拘束", () => SwitchLeftTab(1), fillParent: true);

            RectTransform maskContent = CreateScrollColumn(body, "LeftTab_Mask", Vector2.zero, Vector2.one, new Vector2(4f, 4f), new Vector2(-4f, -38f), out _leftTabMaskRoot);
            BuildMaskTab(maskContent);

            RectTransform suitContent = CreateScrollColumn(body, "LeftTab_Suit", Vector2.zero, Vector2.one, new Vector2(4f, 4f), new Vector2(-4f, -38f), out _leftTabSuitRoot);
            BuildSuitTab(suitContent);
        }

        private void BuildMaskTab(RectTransform content)
        {
            AddHeader(content, "マスク・内側ギミック");
            _maskLabel = AddLabel(content, "マスク: なし", 28f);
            RectTransform maskRow = CreateRow(content, 30f);
            AddButton(maskRow, "< 前", () => CycleMask(-1));
            AddButton(maskRow, "マスク変更 >", () => CycleMask(1));
            AddButton(maskRow, "マスクを外す", () => { _maskIndex = -1; _bootstrap?.MaskSystem?.UnequipMask(animate: true); RefreshMaskLabel(); RefreshInteractiveAndVisualState(); });
            AddButton(content, "手動装着・挿入ウィンドウ", OpenDonningWindow);
            MaskHalfOffSlider = AddSlider(content, "マスク半脱ぎ", 0f, 1f, 0f, v => _bootstrap?.Equipment?.SetDragProgress(EquipSlot.HoodMask, v));

            RectTransform maskColors = CreateRow(content, 28f);
            AddButton(maskColors, "黒", () => ApplyMaskColor(new Color(0.10f, 0.10f, 0.12f, 1f)));
            AddButton(maskColors, "赤", () => ApplyMaskColor(new Color(0.68f, 0.10f, 0.18f, 1f)));
            AddButton(maskColors, "白", () => ApplyMaskColor(new Color(0.92f, 0.92f, 0.95f, 1f)));
            AddButton(maskColors, "桃", () => ApplyMaskColor(new Color(0.88f, 0.45f, 0.65f, 1f)));
            AddButton(maskColors, "肌", () => ApplyMaskColor(new Color(0.95f, 0.80f, 0.72f, 1f)));

            AddSlider(content, "マスク色相", 0f, 1f, 0f, h => ApplyMaskColor(Color.HSVToRGB(h, 0.75f, 0.85f)));
            AddSlider(content, "マスクツヤ", 0f, 1f, _maskGloss, g => { _maskGloss = g; PushMaskColor(); });
            AddSlider(content, "マスク不透明度", 0.2f, 1f, _maskAlpha, a => { _maskAlpha = a; PushMaskColor(); });

            AddLabel(content, "口元開閉モード", 24f);
            RectTransform mouthModeRow = CreateRow(content, 28f);
            _apertureBtns[MouthApertureMode.FixedClosed] = AddButton(mouthModeRow, "固定密閉", () => SetMouthApertureMode(MouthApertureMode.FixedClosed));
            _apertureBtns[MouthApertureMode.Openable] = AddButton(mouthModeRow, "開閉可能", () => SetMouthApertureMode(MouthApertureMode.Openable));
            _apertureBtns[MouthApertureMode.FixedOpen] = AddButton(mouthModeRow, "固定開口", () => SetMouthApertureMode(MouthApertureMode.FixedOpen));
            _mouthApertureSlider = AddSlider(content, "口元開度", 0f, 1f, 0f, v => _bootstrap?.MaskSystem?.SetMouthApertureOpen(v));

            AddToggle(content, "視界孔（目出し）", true, v => _bootstrap?.MaskSystem?.SetVisionPeepholeEnabled(v));

            AddLabel(content, "鼻パーツ", 24f);
            RectTransform nasalRow = CreateRow(content, 28f);
            _nasalBtns[MaskNasalAttachment.None] = AddButton(nasalRow, "なし", () => SetNasalAttachment(MaskNasalAttachment.None));
            _nasalBtns[MaskNasalAttachment.NasalBreathingTube] = AddButton(nasalRow, "鼻チューブ", () => SetNasalAttachment(MaskNasalAttachment.NasalBreathingTube));
            _nasalBtns[MaskNasalAttachment.NasalPlug] = AddButton(nasalRow, "鼻栓", () => SetNasalAttachment(MaskNasalAttachment.NasalPlug));

            AddLabel(content, "口元内側", 24f);
            RectTransform mouthIntRow1 = CreateRow(content, 28f);
            _mouthIntBtns[MaskMouthInteriorAttachment.None] = AddButton(mouthIntRow1, "なし", () => SetMouthInteriorAttachment(MaskMouthInteriorAttachment.None));
            _mouthIntBtns[MaskMouthInteriorAttachment.BreathingMouthpiece] = AddButton(mouthIntRow1, "呼吸マウスピース", () => SetMouthInteriorAttachment(MaskMouthInteriorAttachment.BreathingMouthpiece));
            RectTransform mouthIntRow2 = CreateRow(content, 28f);
            _mouthIntBtns[MaskMouthInteriorAttachment.InnerDildo] = AddButton(mouthIntRow2, "インナーディルド", () => SetMouthInteriorAttachment(MaskMouthInteriorAttachment.InnerDildo));
            _mouthIntBtns[MaskMouthInteriorAttachment.BuiltInBallGag] = AddButton(mouthIntRow2, "内蔵ボールギャグ", () => SetMouthInteriorAttachment(MaskMouthInteriorAttachment.BuiltInBallGag));

            AddLabel(content, "チューブ取り回し", 24f);
            RectTransform routingRow = CreateRow(content, 28f);
            _routingBtns[TubeRoutingMode.External] = AddButton(routingRow, "外部延長", () => SetTubeRouting(TubeRoutingMode.External));
            _routingBtns[TubeRoutingMode.InternalOnly] = AddButton(routingRow, "マスク内側完結", () => SetTubeRouting(TubeRoutingMode.InternalOnly));

            _airValveSlider = AddSlider(content, "呼吸バルブ開度", 0f, 1f, 1f, v => _bootstrap?.MaskSystem?.SetAirValveOpen(v));
            AddToggle(content, "マスク施錠ロック", true, v => _bootstrap?.MaskSystem?.SetMaskLock(v));
            AddToggle(content, "マスク透過 (X-Ray)", false, v => _bootstrap?.MaskSystem?.SetXRayPreview(v));
        }

        private void BuildSuitTab(RectTransform content)
        {
            AddHeader(content, "スーツ・BDSM装備");
            RectTransform matRow = CreateRow(content, 28f);
            _matBtns[SuitMaterialType.Latex] = AddButton(matRow, "ラバー", () => SetSuitMaterial(SuitMaterialType.Latex));
            _matBtns[SuitMaterialType.Zentai] = AddButton(matRow, "Zentai", () => SetSuitMaterial(SuitMaterialType.Zentai));
            _matBtns[SuitMaterialType.PvcEnamel] = AddButton(matRow, "PVC", () => SetSuitMaterial(SuitMaterialType.PvcEnamel));
            _matBtns[SuitMaterialType.Mesh] = AddButton(matRow, "メッシュ", () => SetSuitMaterial(SuitMaterialType.Mesh));
            _matBtns[SuitMaterialType.Leather] = AddButton(matRow, "レザー", () => SetSuitMaterial(SuitMaterialType.Leather));

            RectTransform suitColors = CreateRow(content, 28f);
            AddButton(suitColors, "黒", () => ApplySuitColor(new Color(0.10f, 0.10f, 0.12f, 1f)));
            AddButton(suitColors, "赤", () => ApplySuitColor(new Color(0.65f, 0.10f, 0.16f, 1f)));
            AddButton(suitColors, "白", () => ApplySuitColor(new Color(0.92f, 0.92f, 0.95f, 1f)));
            AddButton(suitColors, "紺", () => ApplySuitColor(new Color(0.12f, 0.16f, 0.34f, 1f)));

            AddSlider(content, "スーツ色相", 0f, 1f, 0f, h => ApplySuitColor(Color.HSVToRGB(h, 0.75f, 0.85f)));
            AddSlider(content, "スーツツヤ", 0f, 1f, _suitGloss, g => { _suitGloss = g; PushSuitColor(); });
            AddSlider(content, "透け度", 0.2f, 1f, _suitAlpha, a => { _suitAlpha = a; PushSuitColor(); });
            _chestZipperSlider = AddSlider(content, "胸ジッパー", 0f, 1f, 0f, v => _bootstrap?.Equipment?.SetChestZipper(v));

            AddLabel(content, "股間仕様", 24f);
            RectTransform crotchRow = CreateRow(content, 28f);
            _crotchBtns[CrotchStyle.Zipper] = AddButton(crotchRow, "ジッパー", () => SetCrotchStyle(CrotchStyle.Zipper));
            _crotchBtns[CrotchStyle.CondomSheath] = AddButton(crotchRow, "コンドーム状", () => SetCrotchStyle(CrotchStyle.CondomSheath));
            _crotchBtns[CrotchStyle.SeamlessSolid] = AddButton(crotchRow, "密閉（開口なし）", () => SetCrotchStyle(CrotchStyle.SeamlessSolid));
            _crotchZipperSlider = AddSlider(content, "股間ジッパー", 0f, 1f, 0f, v => _bootstrap?.Equipment?.SetCrotchZipper(v));

            RectTransform suitEquipRow = CreateRow(content, 28f);
            _suitEquipBtn = AddButton(suitEquipRow, "スーツ着用", () => { _bootstrap?.Equipment?.Equip(EquipSlot.BaseSuit, _bootstrap.GetDefaultOutfit(EquipSlot.BaseSuit), animate: true); RefreshInteractiveAndVisualState(); });
            _suitUnequipBtn = AddButton(suitEquipRow, "スーツ脱衣", () => { _bootstrap?.Equipment?.Unequip(EquipSlot.BaseSuit, animate: true); RefreshInteractiveAndVisualState(); });
            _suitHalfOffSlider = AddSlider(content, "スーツ半脱ぎ", 0f, 1f, 0f, v => _bootstrap?.Equipment?.SetDragProgress(EquipSlot.BaseSuit, v));

            AddSlotToggle(content, "ハーネス", EquipSlot.OuterGear);
            AddSlotToggle(content, "首輪", EquipSlot.Collar);
            AddSlotToggle(content, "目隠し", EquipSlot.Eyes);
            AddSlotToggle(content, "外部口枷", EquipSlot.MouthExternal);
            AddSlotToggle(content, "グローブ・ソックス", EquipSlot.LimbWear);
            AddSlotToggle(content, "手枷・拘束具", EquipSlot.Restraints);
        }

        private void BuildRightPanel(RectTransform parent)
        {
            RectTransform container = CreatePanel(parent, "RightPanel", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-368f, 42f), new Vector2(-8f, -54f), PanelBg);
            RectTransform header = CreatePanel(container, "RightHeader", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -34f), Vector2.zero, SectionBg);
            AddButton(header, "玩具・表情・状態 [開閉]", () => _rightBody.SetActive(!_rightBody.activeSelf), fillParent: true);

            RectTransform body = CreateRect(container, "RightBody", Vector2.zero, Vector2.one, new Vector2(0f, 0f), new Vector2(0f, -36f));
            _rightBody = body.gameObject;

            RectTransform tabBar = CreatePanel(body, "RightTabBar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(4f, -34f), new Vector2(-4f, -2f), SectionBg);
            var tabLayout = tabBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            tabLayout.spacing = 4f;
            tabLayout.padding = new RectOffset(2, 2, 2, 2);
            tabLayout.childControlWidth = true;
            tabLayout.childControlHeight = true;
            tabLayout.childForceExpandWidth = true;

            _rightTabToyBtn = AddButton(tabBar, "玩具・拭き取り", () => SwitchRightTab(0), fillParent: true);
            _rightTabStatusBtn = AddButton(tabBar, "表情・状態", () => SwitchRightTab(1), fillParent: true);

            RectTransform toyContent = CreateScrollColumn(body, "RightTab_Toy", Vector2.zero, Vector2.one, new Vector2(4f, 4f), new Vector2(-4f, -38f), out _rightTabToyRoot);
            BuildToyTab(toyContent);

            RectTransform statusContent = CreateScrollColumn(body, "RightTab_Status", Vector2.zero, Vector2.one, new Vector2(4f, 4f), new Vector2(-4f, -38f), out _rightTabStatusRoot);
            BuildStatusTab(statusContent);
        }

        private void BuildToyTab(RectTransform content)
        {
            AddHeader(content, "玩具");
            RectTransform toyRow1 = CreateRow(content, 28f);
            _toyBtns[ToyCategory.BareHand] = AddButton(toyRow1, "素手", () => SelectToyCategory(ToyCategory.BareHand));
            _toyBtns[ToyCategory.HandheldVibe] = AddButton(toyRow1, "バイブ", () => SelectToyCategory(ToyCategory.HandheldVibe));
            _toyBtns[ToyCategory.AttachableRotor] = AddButton(toyRow1, "ローター", () => SelectToyCategory(ToyCategory.AttachableRotor));
            RectTransform toyRow2 = CreateRow(content, 28f);
            _toyBtns[ToyCategory.Impact] = AddButton(toyRow2, "鞭・衝撃", () => SelectToyCategory(ToyCategory.Impact));
            _toyBtns[ToyCategory.InsertionPiston] = AddButton(toyRow2, "挿入ピストン", () => SelectToyCategory(ToyCategory.InsertionPiston));
            RectTransform toyRow3 = CreateRow(content, 28f);
            _toyBtns[ToyCategory.BreathCover] = AddButton(toyRow3, "口鼻塞ぎ", () => SelectToyCategory(ToyCategory.BreathCover));
            _toyBtns[ToyCategory.TowelWipe] = AddButton(toyRow3, "タオル拭き", () => SelectToyCategory(ToyCategory.TowelWipe));

            AddSlider(content, "振動強度", 0f, 1f, 0.7f, v => { if (_bootstrap?.Toys != null) _bootstrap.Toys.HandheldIntensity = v; });

            AddLabel(content, "振動パターン", 24f);
            RectTransform patRow = CreateRow(content, 28f);
            _patternBtns[VibePattern.Continuous] = AddButton(patRow, "連続", () => SetVibePattern(VibePattern.Continuous));
            _patternBtns[VibePattern.Pulse] = AddButton(patRow, "パルス", () => SetVibePattern(VibePattern.Pulse));
            _patternBtns[VibePattern.Wave] = AddButton(patRow, "波", () => SetVibePattern(VibePattern.Wave));

            AddRotorControls(content, "左胸", AttachmentPoint.BreastLeft);
            AddRotorControls(content, "右胸", AttachmentPoint.BreastRight);
            AddRotorControls(content, "股間", AttachmentPoint.Crotch);
            AddSlider(content, "ローター一括強度", 0f, 1f, 0.6f, v => _bootstrap?.Toys?.SetAllRotorsIntensity(v));

            RectTransform insRow = CreateRow(content, 28f);
            AddButton(insRow, "股間挿入", () => StartInsertion(BodyZone.Crotch));
            AddButton(insRow, "口元挿入", () => StartInsertion(BodyZone.Mouth));
            AddButton(insRow, "引き抜き", () => _bootstrap?.Toys?.RetractInsertion());
            AddToggle(content, "自動ピストン", _autoPiston, v =>
            {
                _autoPiston = v;
                if (_bootstrap?.Toys != null && _bootstrap.Toys.ActiveInsertion.IsActive)
                {
                    _bootstrap.Toys.UpdateInsertionStroke(_bootstrap.Toys.ActiveInsertion.Depth01, _autoPiston, _pistonSpeed);
                }
            });
            AddSlider(content, "ピストン速度", 0.3f, 2.5f, _pistonSpeed, v =>
            {
                _pistonSpeed = v;
                if (_bootstrap?.Toys != null && _bootstrap.Toys.ActiveInsertion.IsActive)
                {
                    _bootstrap.Toys.UpdateInsertionStroke(_bootstrap.Toys.ActiveInsertion.Depth01, _autoPiston, _pistonSpeed);
                }
            });

            AddHeader(content, "残留・拭き取り");
            _residueLabel = AddLabel(content, "体 汗:0% 粘液:0% 愛液:0%\nマスク:0%  スーツ:0%", 42f, wrap: true);
            RectTransform cleanRow = CreateRow(content, 28f);
            AddButton(cleanRow, "体を拭く", () => _bootstrap?.Residue?.CleanTarget(ResidueTarget.Body));
            AddButton(cleanRow, "マスクを拭く", () => _bootstrap?.Residue?.CleanTarget(ResidueTarget.Mask));
            AddButton(cleanRow, "スーツを拭く", () => _bootstrap?.Residue?.CleanTarget(ResidueTarget.Suit));
        }

        private void BuildStatusTab(RectTransform content)
        {
            AddHeader(content, "表情パーツ手動操作（フェラ・視線）");
            AddToggle(content, "表情手動操作 ON/OFF", _facialOverrideEnabled, v => { _facialOverrideEnabled = v; PushFacialOverride(); RefreshInteractiveAndVisualState(); });
            AddToggle(content, "カーソル視線追従", _cursorGazeFollow, v => { _cursorGazeFollow = v; PushFacialOverride(); });
            _manualMouthOpenSlider = AddSlider(content, "口の開き", 0f, 1f, _manualMouthOpen, v => { _manualMouthOpen = v; PushFacialOverride(); });
            _manualMouthWidthSlider = AddSlider(content, "口の横幅/すぼめ", -1f, 1f, _manualMouthWidth, v => { _manualMouthWidth = v; PushFacialOverride(); });
            _manualTongueOutSlider = AddSlider(content, "舌出し", 0f, 1f, _manualTongueOut, v => { _manualTongueOut = v; PushFacialOverride(); });
            _manualEyelidOpenSlider = AddSlider(content, "まぶた開度", 0f, 1.2f, _manualEyelidOpen, v => { _manualEyelidOpen = v; PushFacialOverride(); });

            AddHeader(content, "生理状態・呼吸制御");
            _stateLabel = AddLabel(content, "状態: 平常 / 意識: 通常\n呼吸音: 平常", 42f, wrap: true);
            _arousalMeter = AddMeter(content, "快楽度");
            _edgeMeter = AddMeter(content, "焦らし度");
            _breathMeter = AddMeter(content, "呼吸の荒さ");
            _airflowMeter = AddMeter(content, "通気量");
            _asphyxMeter = AddMeter(content, "窒息度");
            _faceFlushMeter = AddMeter(content, "顔のほてり");
            _facePallorMeter = AddMeter(content, "顔の青ざめ");

            AddToggle(content, "寸止めロック", false, v => { if (_bootstrap != null) _bootstrap.EdgeLockEnabled = v; });
            AddButton(content, "回復・蘇生", () => _bootstrap?.RequestRevive());
            AddToggle(content, "懇願字幕表示", true, v => { if (_bootstrap != null) _bootstrap.BeggingSubtitlesEnabled = v; });
        }

        private void BuildBottomRightHint(RectTransform parent)
        {
            RectTransform hint = CreatePanel(parent, "ControlHint", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-690f, 6f), new Vector2(-8f, 36f), HintBg);
            hint.GetComponent<Image>().raycastTarget = false;
            CreateText(hint, "左ドラッグ: 操作・直接着脱 / ホイール: ズーム / 右・中ドラッグ: 視点移動 / Tab: UI切替", 14f, TextAlignmentOptions.MidlineRight);
        }

        private void BuildSubtitleBanner(RectTransform parent)
        {
            RectTransform banner = CreatePanel(parent, "BeggingSubtitleBanner", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-320f, 18f), new Vector2(320f, 68f), new Color(0.05f, 0.04f, 0.08f, 0.85f));
            banner.GetComponent<Image>().raycastTarget = false;
            _subtitleBanner = banner.gameObject;
            _subtitleText = CreateText(banner, string.Empty, 20f, TextAlignmentOptions.Center, wrap: true);
            _subtitleBanner.SetActive(false);
        }

        private void BuildToastBanner(RectTransform parent)
        {
            RectTransform banner = CreatePanel(parent, "ToastBanner", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-320f, 76f), new Vector2(320f, 122f), new Color(0.18f, 0.06f, 0.12f, 0.92f));
            banner.GetComponent<Image>().raycastTarget = false;
            _toastBanner = banner.gameObject;
            _toastText = CreateText(banner, string.Empty, 16f, TextAlignmentOptions.Center, wrap: true);
            _toastBanner.SetActive(false);
        }

        private void BuildToolCursorBadge(RectTransform parent)
        {
            RectTransform badge = CreatePanel(parent, "ToolCursorBadge", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -28f), new Vector2(168f, 0f), new Color(0.08f, 0.06f, 0.11f, 0.88f));
            badge.pivot = new Vector2(0f, 1f);
            badge.GetComponent<Image>().raycastTarget = false;
            _toolCursorBadge = badge.gameObject;
            _toolCursorRect = badge;
            _toolCursorText = CreateText(badge, "[素手]", 14f, TextAlignmentOptions.Center);
            _toolCursorBadge.SetActive(false);
        }

        private void UpdateToolCursorBadge()
        {
            if (!_built || _toolCursorBadge == null || _toolCursorRect == null || _canvasRect == null)
            {
                return;
            }

            Mouse mouse = Mouse.current;
            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (mouse == null || overUi)
            {
                if (_toolCursorBadge.activeSelf) _toolCursorBadge.SetActive(false);
                return;
            }

            Vector2 screenPos = mouse.position.ReadValue();
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screenPos, null, out Vector2 localPos))
            {
                _toolCursorRect.anchoredPosition = localPos + new Vector2(18f, -18f);
            }

            if (_toolCursorText != null)
            {
                ToyCategory cat = _bootstrap?.Toys?.ActiveToy != null ? _bootstrap.Toys.ActiveToy.Category : ToyCategory.BareHand;
                DirectDragKind dragKind = _bootstrap?.ToyTool != null
                    ? (_bootstrap.ToyTool.ActiveDirectDrag != DirectDragKind.None
                        ? _bootstrap.ToyTool.ActiveDirectDrag
                        : _bootstrap.ToyTool.HoveredDirectDragKind)
                    : DirectDragKind.None;
                _toolCursorText.text = cat == ToyCategory.BareHand && dragKind != DirectDragKind.None
                    ? FormatDirectDragBadge(dragKind)
                    : FormatToolBadge(cat);
            }

            if (!_toolCursorBadge.activeSelf) _toolCursorBadge.SetActive(true);
        }

        private void SwitchLeftTab(int index)
        {
            _leftTabIndex = index;
            if (_leftTabMaskRoot != null) _leftTabMaskRoot.SetActive(index == 0);
            if (_leftTabSuitRoot != null) _leftTabSuitRoot.SetActive(index == 1);
            RefreshInteractiveAndVisualState();
        }

        private void SwitchRightTab(int index)
        {
            _rightTabIndex = index;
            if (_rightTabToyRoot != null) _rightTabToyRoot.SetActive(index == 0);
            if (_rightTabStatusRoot != null) _rightTabStatusRoot.SetActive(index == 1);
            RefreshInteractiveAndVisualState();
        }

        private void RequestPose(PoseId pose)
        {
            _activePose = pose;
            OnPoseRequested?.Invoke(pose);
            RefreshInteractiveAndVisualState();
        }

        private void ApplyCameraPreset(CameraPreset preset)
        {
            _activeCameraPreset = preset;
            _bootstrap?.CameraRig?.ApplyPreset(preset);
            RefreshInteractiveAndVisualState();
        }

        private void SetMouthApertureMode(MouthApertureMode mode)
        {
            _bootstrap?.MaskSystem?.SetMaskMouthApertureMode(mode);
            RefreshInteractiveAndVisualState();
        }

        private void SetNasalAttachment(MaskNasalAttachment item)
        {
            _bootstrap?.MaskSystem?.SetInteriorNasal(item, _tubeRouting);
            RefreshInteractiveAndVisualState();
        }

        private void SetMouthInteriorAttachment(MaskMouthInteriorAttachment item)
        {
            _bootstrap?.MaskSystem?.SetInteriorMouth(item, _tubeRouting);
            RefreshInteractiveAndVisualState();
        }

        private void SetSuitMaterial(SuitMaterialType mat)
        {
            _bootstrap?.Equipment?.SetSuitMaterial(mat);
            RefreshInteractiveAndVisualState();
        }

        private void SetCrotchStyle(CrotchStyle style)
        {
            _bootstrap?.Equipment?.SetSuitCrotchStyle(style);
            RefreshInteractiveAndVisualState();
        }

        private void CycleMask(int delta)
        {
            if (_bootstrap?.MaskCatalog == null || _bootstrap.MaskCatalog.Length == 0)
            {
                return;
            }

            int count = _bootstrap.MaskCatalog.Length;
            _maskIndex = (_maskIndex + delta + count) % count;
            _bootstrap.MaskSystem.EquipMask(_bootstrap.MaskCatalog[_maskIndex], animate: true);
            PushMaskColor();
            RefreshMaskLabel();
            RefreshInteractiveAndVisualState();
        }

        private void OpenDonningWindow()
        {
            if (_bootstrap == null || DonningWindow == null)
            {
                return;
            }

            MaskItemData target = _bootstrap.MaskSystem?.ActiveMask;
            if (target == null && _bootstrap.MaskCatalog != null && _bootstrap.MaskCatalog.Length > 0)
            {
                int idx = Mathf.Clamp(_maskIndex >= 0 ? _maskIndex : 0, 0, _bootstrap.MaskCatalog.Length - 1);
                _maskIndex = idx;
                target = _bootstrap.MaskCatalog[idx];
            }

            if (target == null)
            {
                return;
            }

            DonningWindow.OpenWindow(target);
            RefreshMaskLabel();
            RefreshInteractiveAndVisualState();
        }

        private void RefreshMaskLabel()
        {
            if (_maskLabel == null)
            {
                return;
            }

            MaskItemData active = _bootstrap?.MaskSystem?.ActiveMask;
            string name = active != null ? FormatMaskName(active) : "なし";
            _maskLabel.text = $"マスク: {name}";
        }

        private void RefreshInteractiveAndVisualState()
        {
            if (!_built)
            {
                return;
            }

            if (_bootstrap?.ActivePoseProfile != null)
            {
                _activePose = _bootstrap.ActivePoseProfile.PoseId;
            }

            SetButtonHighlight(_leftTabMaskBtn, _leftTabIndex == 0);
            SetButtonHighlight(_leftTabSuitBtn, _leftTabIndex == 1);
            SetButtonHighlight(_rightTabToyBtn, _rightTabIndex == 0);
            SetButtonHighlight(_rightTabStatusBtn, _rightTabIndex == 1);

            HighlightMap(_poseBtns, _activePose);
            HighlightMap(_camBtns, _activeCameraPreset);

            ToyCategory activeCat = _bootstrap?.Toys?.ActiveToy != null ? _bootstrap.Toys.ActiveToy.Category : ToyCategory.BareHand;
            HighlightMap(_toyBtns, activeCat);

            VibePattern activePat = _bootstrap?.Toys != null ? _bootstrap.Toys.HandheldPattern : _activePattern;
            HighlightMap(_patternBtns, activePat);

            EquipmentStateManager equip = _bootstrap?.Equipment;
            MaskSystemController ms = _bootstrap?.MaskSystem;

            if (equip != null)
            {
                HighlightMap(_matBtns, equip.ActiveSuitMaterial);
                HighlightMap(_crotchBtns, equip.ActiveCrotchStyle);

                bool suitEquipped = equip.IsSlotEquipped(EquipSlot.BaseSuit);
                SetButtonHighlight(_suitEquipBtn, suitEquipped);
                SetButtonHighlight(_suitUnequipBtn, !suitEquipped);

                foreach (var kvp in _slotToggles)
                {
                    kvp.Value.toggle.SetIsOnWithoutNotify(equip.IsSlotEquipped(kvp.Key));
                }

                MaskHalfOffSlider?.SetValueWithoutNotify(equip.GetSlot(EquipSlot.HoodMask).Progress);
                _suitHalfOffSlider?.SetValueWithoutNotify(equip.GetSlot(EquipSlot.BaseSuit).Progress);
                _chestZipperSlider?.SetValueWithoutNotify(equip.ChestZipperOpen);
                _crotchZipperSlider?.SetValueWithoutNotify(equip.CrotchZipperOpen);

                if (_crotchZipperSlider != null)
                {
                    _crotchZipperSlider.interactable = suitEquipped && equip.ActiveCrotchStyle == CrotchStyle.Zipper;
                }
            }

            if (ms != null)
            {
                HighlightMap(_apertureBtns, ms.ActiveMouthApertureMode);
                HighlightMap(_nasalBtns, ms.NasalAttachment);
                HighlightMap(_mouthIntBtns, ms.MouthInteriorAttachment);
                HighlightMap(_routingBtns, _tubeRouting);

                _mouthApertureSlider?.SetValueWithoutNotify(ms.MouthApertureOpen);

                MaskItemData activeMask = ms.ActiveMask;
                if (_mouthApertureSlider != null)
                {
                    _mouthApertureSlider.interactable = activeMask != null && ms.ActiveMouthApertureMode == MouthApertureMode.Openable;
                }

                if (_airValveSlider != null)
                {
                    _airValveSlider.interactable = activeMask != null && (
                        activeMask.HasAirValve
                        || ms.NasalAttachment == MaskNasalAttachment.NasalBreathingTube
                        || ms.MouthInteriorAttachment == MaskMouthInteriorAttachment.BreathingMouthpiece);
                }
            }

            if (_manualMouthOpenSlider != null) _manualMouthOpenSlider.interactable = _facialOverrideEnabled;
            if (_manualMouthWidthSlider != null) _manualMouthWidthSlider.interactable = _facialOverrideEnabled;
            if (_manualTongueOutSlider != null) _manualTongueOutSlider.interactable = _facialOverrideEnabled;
            if (_manualEyelidOpenSlider != null) _manualEyelidOpenSlider.interactable = _facialOverrideEnabled;

            for (int i = 0; i < _allToggleBoxes.Count; i++)
            {
                var pair = _allToggleBoxes[i];
                if (pair.box != null && pair.toggle != null)
                {
                    pair.box.color = pair.toggle.isOn ? AccentColor : ButtonBg;
                }
            }
        }

        private void SetTubeRouting(TubeRoutingMode mode)
        {
            _tubeRouting = mode;
            _bootstrap?.MaskSystem?.SetTubeRouting(true, _tubeRouting);
            _bootstrap?.MaskSystem?.SetTubeRouting(false, _tubeRouting);
            RefreshInteractiveAndVisualState();
        }

        private void PushFacialOverride()
        {
            if (_bootstrap == null)
            {
                return;
            }

            _bootstrap.FacialManualOverride = new FacialManualOverride
            {
                Enabled = _facialOverrideEnabled,
                CursorGazeFollow = _cursorGazeFollow,
                MouthOpenOverride = _manualMouthOpen,
                MouthWidthOverride = _manualMouthWidth,
                TongueOutOverride = _manualTongueOut,
                EyelidOpenOverride = _manualEyelidOpen,
                ManualGazeOverride = Vector2.zero
            };
        }

        private string FormatMaskName(MaskItemData mask)
        {
            string baseName = GetMaskBaseName(mask);
            int variants = 0;
            if (_bootstrap?.MaskCatalog != null)
            {
                for (int i = 0; i < _bootstrap.MaskCatalog.Length; i++)
                {
                    if (_bootstrap.MaskCatalog[i] != null && _bootstrap.MaskCatalog[i].SubType == mask.SubType)
                    {
                        variants++;
                    }
                }
            }

            if (variants <= 1)
            {
                return baseName;
            }

            if (baseName.EndsWith("）"))
            {
                return $"{baseName.Substring(0, baseName.Length - 1)} #{mask.VariantIndex + 1}）";
            }
            return $"{baseName} #{mask.VariantIndex + 1}";
        }

        private static string GetMaskBaseName(MaskItemData mask)
        {
            switch (mask.SubType)
            {
                case MaskSubType.KigurumiRealistic: return "Kigurumi（リアル造形）";
                case MaskSubType.KigurumiAnime: return "Kigurumi（アニメ顔）";
                case MaskSubType.KigurumiMonochromeSculpt: return "Kigurumi（単色造形）";
                case MaskSubType.FemaleWestern: return "FemaleMask（西洋顔）";
                case MaskSubType.FemaleAsian: return "FemaleMask（アジア顔）";
                case MaskSubType.LatexSculpted: return "ラバー（造形あり）";
                case MaskSubType.LatexSmooth: return "ラバー（造形なし）";
                case MaskSubType.LatexOpenEyes: return "ラバー（目出し）";
                case MaskSubType.LatexOpenMouth: return "ラバー（口出し）";
                case MaskSubType.LatexNasalHoleOnly: return "ラバー（鼻穴のみ）";
                case MaskSubType.LatexAirtightValve: return "ラバー（気密バルブ）";
                case MaskSubType.ZentaiFullHood: return "Zentaiフード";
                default: return string.IsNullOrEmpty(mask.DisplayName) ? "なし" : mask.DisplayName;
            }
        }

        private static string FormatToolBadge(ToyCategory category)
        {
            switch (category)
            {
                case ToyCategory.HandheldVibe: return "[バイブ]";
                case ToyCategory.AttachableRotor: return "[ローター]";
                case ToyCategory.Impact: return "[鞭・衝撃]";
                case ToyCategory.InsertionPiston: return "[挿入ピストン]";
                case ToyCategory.BreathCover: return "[口鼻塞ぎ]";
                case ToyCategory.TowelWipe: return "[タオル]";
                default: return "[素手]";
            }
        }

        private static string FormatDirectDragBadge(DirectDragKind kind)
        {
            switch (kind)
            {
                case DirectDragKind.MaskRim: return "[マスク縁ドラッグ]";
                case DirectDragKind.ChestZipper: return "[胸ジッパー]";
                case DirectDragKind.CrotchZipper: return "[股間ジッパー]";
                case DirectDragKind.ExternalTube: return "[チューブつまみ]";
                default: return "[素手]";
            }
        }

        private static string FormatArousalState(ArousalState state)
        {
            switch (state)
            {
                case ArousalState.Stimulated: return "興奮";
                case ArousalState.EdgeZone: return "寸止め限界";
                case ArousalState.Climax: return "絶頂";
                case ArousalState.Afterglow: return "余韻";
                default: return "平常";
            }
        }

        private static string FormatConsciousnessState(ConsciousnessState state)
        {
            switch (state)
            {
                case ConsciousnessState.Gasping: return "苦悶";
                case ConsciousnessState.Struggling: return "暴れ";
                case ConsciousnessState.Unconscious: return "失神・脱力";
                default: return "通常";
            }
        }

        private static string FormatBreathAudioState(BreathAudioState state)
        {
            switch (state)
            {
                case BreathAudioState.Aroused: return "荒息";
                case BreathAudioState.Edge: return "限界";
                case BreathAudioState.Gasping: return "苦悶息";
                case BreathAudioState.Struggling: return "もがき";
                case BreathAudioState.RecoveryGasp: return "息継ぎ";
                default: return "平常";
            }
        }

        private void ApplyMaskColor(Color c) { _maskBaseColor = c; PushMaskColor(); }
        private void PushMaskColor() => _bootstrap?.Equipment?.SetSlotColor(EquipSlot.HoodMask, _maskBaseColor, _maskGloss, _maskAlpha);
        private void ApplySuitColor(Color c) { _suitBaseColor = c; PushSuitColor(); }
        private void PushSuitColor() => _bootstrap?.Equipment?.SetSlotColor(EquipSlot.BaseSuit, _suitBaseColor, _suitGloss, _suitAlpha);

        private void SelectToyCategory(ToyCategory category)
        {
            ToyItemData toy = _bootstrap?.GetDefaultToy(category);
            if (toy != null)
            {
                _bootstrap.Toys.SelectActiveToy(toy);
            }
            RefreshInteractiveAndVisualState();
        }

        private void SetVibePattern(VibePattern pattern)
        {
            _activePattern = pattern;
            if (_bootstrap?.Toys != null)
            {
                _bootstrap.Toys.HandheldPattern = pattern;
                for (int i = 0; i < 3; i++)
                {
                    _bootstrap.Toys.SetRotorControl((AttachmentPoint)i, _rotorIntensities[i], pattern);
                }
            }
            RefreshInteractiveAndVisualState();
        }

        private void StartInsertion(BodyZone zone)
        {
            ToyItemData piston = _bootstrap?.GetDefaultToy(ToyCategory.InsertionPiston);
            if (piston == null || _bootstrap?.Toys == null)
            {
                return;
            }

            if (_bootstrap.Toys.TryStartInsertion(zone, piston))
            {
                _bootstrap.Toys.UpdateInsertionStroke(0.3f, _autoPiston, _pistonSpeed);
                return;
            }

            string msg = ToyInteractionEngine.GetBlockedInsertionMessage(zone);
            if (!string.IsNullOrEmpty(msg))
            {
                ShowToast(msg);
            }
        }

        private void AddSlotToggle(RectTransform parent, string label, EquipSlot slot)
        {
            Toggle toggle = AddToggle(parent, label, false, on =>
            {
                if (_bootstrap?.Equipment == null) return;
                if (on) _bootstrap.Equipment.Equip(slot, _bootstrap.GetDefaultOutfit(slot), animate: false);
                else _bootstrap.Equipment.Unequip(slot, animate: false);
                RefreshInteractiveAndVisualState();
            }, out Image box);
            _slotToggles[slot] = (toggle, box);
        }

        private void AddRotorControls(RectTransform parent, string label, AttachmentPoint point)
        {
            int idx = (int)point;
            AddToggle(parent, $"ローター装着（{label}）", false, on =>
            {
                if (_bootstrap?.Toys == null) return;
                if (on) _bootstrap.Toys.TryAttachRotor(point, _bootstrap.GetDefaultToy(ToyCategory.AttachableRotor), _rotorIntensities[idx], _activePattern);
                else _bootstrap.Toys.DetachRotor(point);
                RefreshInteractiveAndVisualState();
            });
            AddSlider(parent, $"{label}強度", 0f, 1f, _rotorIntensities[idx], v =>
            {
                _rotorIntensities[idx] = v;
                _bootstrap?.Toys?.SetRotorControl(point, v, _activePattern);
            });
        }

        private static void HighlightMap<T>(Dictionary<T, Button> map, T activeKey)
        {
            foreach (var kvp in map)
            {
                SetButtonHighlight(kvp.Value, EqualityComparer<T>.Default.Equals(kvp.Key, activeKey));
            }
        }

        private static void SetButtonHighlight(Button btn, bool active)
        {
            if (btn == null) return;
            var img = btn.GetComponent<Image>();
            if (img != null) img.color = active ? AccentColor : ButtonBg;
        }

        // --- Compact TMP uGUI builder helpers ---

        private RectTransform CreateRect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return rt;
        }

        private RectTransform CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color color)
        {
            RectTransform rt = CreateRect(parent, name, anchorMin, anchorMax, offsetMin, offsetMax);
            rt.gameObject.AddComponent<Image>().color = color;
            return rt;
        }

        private RectTransform CreateScrollColumn(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, out GameObject scrollObject)
        {
            RectTransform scrollRt = CreateRect(parent, name, anchorMin, anchorMax, offsetMin, offsetMax);
            scrollObject = scrollRt.gameObject;
            var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 24f;

            RectTransform viewport = CreateRect(scrollRt, "Viewport", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            viewport.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.01f);
            viewport.gameObject.AddComponent<Mask>().showMaskGraphic = false;

            RectTransform content = CreateRect(viewport, "Content", new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
            content.pivot = new Vector2(0.5f, 1f);
            var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 5f;
            vlg.padding = new RectOffset(6, 6, 6, 6);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewport;
            scroll.content = content;
            return content;
        }

        private RectTransform CreateRow(Transform parent, float height)
        {
            RectTransform row = CreateRect(parent, "Row", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var le = row.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 4f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            return row;
        }

        private TextMeshProUGUI CreateText(Transform parent, string content, float fontSize, TextAlignmentOptions alignment, bool wrap = false)
        {
            RectTransform rt = CreateRect(parent, "Text", Vector2.zero, Vector2.one, new Vector2(4f, 0f), new Vector2(-4f, 0f));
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

        private void AddHeader(Transform parent, string title)
        {
            RectTransform rt = CreatePanel(parent, "Header_" + title, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, SectionBg);
            rt.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;
            CreateText(rt, title, 15f, TextAlignmentOptions.MidlineLeft);
        }

        private TextMeshProUGUI AddLabel(Transform parent, string text, float height = 24f, bool wrap = false)
        {
            RectTransform rt = CreateRect(parent, "Label", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            rt.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
            return CreateText(rt, text, 14f, TextAlignmentOptions.MidlineLeft, wrap);
        }

        private Button AddButton(Transform parent, string label, Action onClick, bool fillParent = false)
        {
            RectTransform rt = CreatePanel(parent, "Btn_" + label, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, ButtonBg);
            if (!fillParent)
            {
                var le = rt.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = 28f;
                le.minHeight = 28f;
            }
            var btn = rt.gameObject.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            CreateText(rt, label, 14f, TextAlignmentOptions.Center);
            return btn;
        }

        private Toggle AddToggle(Transform parent, string label, bool initial, Action<bool> onChanged)
        {
            return AddToggle(parent, label, initial, onChanged, out _);
        }

        private Toggle AddToggle(Transform parent, string label, bool initial, Action<bool> onChanged, out Image boxImage)
        {
            RectTransform row = CreateRow(parent, 28f);
            row.gameObject.name = "Toggle_" + label;
            var toggle = row.gameObject.AddComponent<Toggle>();
            RectTransform box = CreatePanel(row, "Box", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, initial ? AccentColor : ButtonBg);
            box.gameObject.AddComponent<LayoutElement>().preferredWidth = 28f;
            RectTransform check = CreatePanel(box, "Check", new Vector2(0.22f, 0.22f), new Vector2(0.78f, 0.78f), Vector2.zero, Vector2.zero, TextColor);
            boxImage = box.GetComponent<Image>();

            RectTransform lblRt = CreateRect(row, "Label", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            lblRt.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            CreateText(lblRt, label, 14f, TextAlignmentOptions.MidlineLeft);

            toggle.graphic = check.GetComponent<Image>();
            toggle.targetGraphic = boxImage;
            toggle.SetIsOnWithoutNotify(initial);
            _allToggleBoxes.Add((toggle, boxImage));
            toggle.onValueChanged.AddListener(v =>
            {
                onChanged?.Invoke(v);
                RefreshInteractiveAndVisualState();
            });
            return toggle;
        }

        private Slider AddSlider(Transform parent, string label, float min, float max, float initial, Action<float> onChanged)
        {
            RectTransform row = CreateRow(parent, 28f);
            RectTransform lblRt = CreateRect(row, "Label", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            lblRt.gameObject.AddComponent<LayoutElement>().preferredWidth = 128f;
            CreateText(lblRt, label, 14f, TextAlignmentOptions.MidlineLeft);

            RectTransform sliderRt = CreatePanel(row, "Slider_" + label, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, ButtonBg);
            sliderRt.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            RectTransform fillArea = CreateRect(sliderRt, "FillArea", Vector2.zero, Vector2.one, new Vector2(2f, 4f), new Vector2(-2f, -4f));
            RectTransform fill = CreatePanel(fillArea, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, AccentColor);
            RectTransform handleArea = CreateRect(sliderRt, "HandleArea", Vector2.zero, Vector2.one, new Vector2(9f, 0f), new Vector2(-9f, 0f));
            RectTransform handle = CreatePanel(handleArea, "Handle", new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(-9f, 0f), new Vector2(9f, 0f), TextColor);

            var slider = sliderRt.gameObject.AddComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.SetValueWithoutNotify(Mathf.Clamp(initial, min, max));
            slider.onValueChanged.AddListener(v => onChanged?.Invoke(v));
            return slider;
        }

        private MeterUi AddMeter(Transform parent, string label)
        {
            RectTransform row = CreateRow(parent, 26f);
            RectTransform lblRt = CreateRect(row, "Label", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            lblRt.gameObject.AddComponent<LayoutElement>().preferredWidth = 96f;
            CreateText(lblRt, label, 14f, TextAlignmentOptions.MidlineLeft);

            RectTransform bg = CreatePanel(row, "BarBg", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, ButtonBg);
            bg.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            RectTransform fillRt = CreatePanel(bg, "Fill", Vector2.zero, new Vector2(0f, 1f), Vector2.zero, Vector2.zero, AccentColor);

            RectTransform valRt = CreateRect(row, "Val", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            valRt.gameObject.AddComponent<LayoutElement>().preferredWidth = 48f;
            TextMeshProUGUI valText = CreateText(valRt, "0%", 14f, TextAlignmentOptions.MidlineRight);

            return new MeterUi { Fill = fillRt.GetComponent<Image>(), ValueText = valText };
        }

        private static void SetMeter(MeterUi meter, float normalized, string text)
        {
            if (meter.Fill != null)
            {
                meter.Fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(normalized), 1f);
            }

            if (meter.ValueText != null)
            {
                meter.ValueText.text = text;
            }
        }
    }
}
