using System;
using BDSMGame.Core.Animation;
using BDSMGame.Core.Audio;
using BDSMGame.Core.Equipment;
using BDSMGame.Core.Physiology;
using BDSMGame.Core.Poses;
using BDSMGame.Core.Residue;
using BDSMGame.Core.Toys;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BDSMGame.Runtime.UI
{
    public sealed class GameHudController : MonoBehaviour
    {
        private static readonly Color PanelBg = new Color(0.07f, 0.07f, 0.10f, 0.84f);
        private static readonly Color SectionBg = new Color(0.13f, 0.13f, 0.18f, 0.90f);
        private static readonly Color ButtonBg = new Color(0.20f, 0.21f, 0.28f, 0.95f);
        private static readonly Color AccentColor = new Color(0.76f, 0.24f, 0.48f, 1f);
        private static readonly Color TextColor = new Color(0.94f, 0.94f, 0.97f, 1f);

        private GameBootstrap _bootstrap;
        private Font _font;
        private bool _built;

        private GameObject _hudContentRoot;
        private GameObject _showHudFloatingButton;
        private GameObject _leftBody;
        private GameObject _rightBody;
        private GameObject _subtitleBanner;
        private Text _subtitleText;
        private float _subtitleTimer;

        private Text _maskLabel;
        private Text _residueLabel;
        private Text _stateLabel;
        private MeterUi _arousalMeter;
        private MeterUi _edgeMeter;
        private MeterUi _breathMeter;
        private MeterUi _airflowMeter;
        private MeterUi _asphyxMeter;
        private MeterUi _faceFlushMeter;
        private MeterUi _facePallorMeter;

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
        public Slider MaskHalfOffSlider { get; private set; }

        private struct MeterUi
        {
            public Image Fill;
            public Text ValueText;
        }

        public void Bind(GameBootstrap bootstrap)
        {
            _bootstrap = bootstrap;
            EnsureUiBuilt();
            RefreshMaskLabel();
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

        public void TickHud(float dt, in PhysiologySnapshot snap)
        {
            if (!_built)
            {
                return;
            }

            if (_subtitleTimer > 0f)
            {
                _subtitleTimer -= Mathf.Max(0f, dt);
                if (_subtitleTimer <= 0f && _subtitleBanner != null)
                {
                    _subtitleBanner.SetActive(false);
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

            if (_residueLabel != null && _bootstrap != null && _bootstrap.Residue != null)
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
        }

        private static Font ResolveUiFont()
        {
            Font jp = Font.CreateDynamicFontFromOSFont(
                new[] { "Yu Gothic UI", "Meiryo", "MS Gothic", "Arial" }, 14);
            if (jp != null) return jp;
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private void EnsureUiBuilt()
        {
            if (_built)
            {
                return;
            }

            _built = true;
            _font = ResolveUiFont();

            var canvasGo = new GameObject("HUDCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform rootRect = canvasGo.GetComponent<RectTransform>();
            _hudContentRoot = CreateRect(rootRect, "HudContent", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;

            BuildTopBar(_hudContentRoot.GetComponent<RectTransform>());
            BuildLeftPanel(_hudContentRoot.GetComponent<RectTransform>());
            BuildRightPanel(_hudContentRoot.GetComponent<RectTransform>());
            BuildSubtitleBanner(rootRect);

            RectTransform showBtnRect = CreateRect(rootRect, "ShowHudButton", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-160f, -44f), new Vector2(-10f, -10f));
            _showHudFloatingButton = showBtnRect.gameObject;
            var showImg = _showHudFloatingButton.AddComponent<Image>();
            showImg.color = PanelBg;
            var showBtn = _showHudFloatingButton.AddComponent<Button>();
            showBtn.onClick.AddListener(() => SetHudVisible(true));
            CreateText(showBtnRect, "UI表示 (Tab)", 13, TextAnchor.MiddleCenter);
            _showHudFloatingButton.SetActive(false);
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

            AddButton(bar, "X字拘束", () => OnPoseRequested?.Invoke(PoseId.XFrameRestraint));
            AddButton(bar, "拘束椅子", () => OnPoseRequested?.Invoke(PoseId.ChairSpread));
            AddButton(bar, "立ち拘束", () => OnPoseRequested?.Invoke(PoseId.StandingRestraint));
            AddButton(bar, "自由立ち", () => OnPoseRequested?.Invoke(PoseId.FreeStanding));

            AddButton(bar, "全身", () => _bootstrap?.CameraRig?.ApplyPreset(CameraPreset.Full));
            AddButton(bar, "顔", () => _bootstrap?.CameraRig?.ApplyPreset(CameraPreset.Face));
            AddButton(bar, "胸", () => _bootstrap?.CameraRig?.ApplyPreset(CameraPreset.Chest));
            AddButton(bar, "下半身", () => _bootstrap?.CameraRig?.ApplyPreset(CameraPreset.Lower));

            AddButton(bar, "UI非表示 (Tab)", () => SetHudVisible(false));
        }

        private void BuildLeftPanel(RectTransform parent)
        {
            RectTransform container = CreatePanel(parent, "LeftPanel", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(8f, 10f), new Vector2(348f, -54f), PanelBg);
            RectTransform header = CreatePanel(container, "LeftHeader", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -32f), Vector2.zero, SectionBg);
            AddButton(header, "マスク・着せ替え [開閉]", () => _leftBody.SetActive(!_leftBody.activeSelf), fillParent: true);

            RectTransform content = CreateScrollColumn(container, "LeftScroll", new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(4f, 4f), new Vector2(-4f, -36f), out _leftBody);

            AddHeader(content, "マスク・内側ギミック");
            _maskLabel = AddLabel(content, "マスク: なし");
            RectTransform maskRow = CreateRow(content, 26f);
            AddButton(maskRow, "< 前", () => CycleMask(-1));
            AddButton(maskRow, "マスク変更 >", () => CycleMask(1));
            AddButton(maskRow, "マスクを外す", () => { _maskIndex = -1; _bootstrap?.MaskSystem?.UnequipMask(animate: true); RefreshMaskLabel(); });
            MaskHalfOffSlider = AddSlider(content, "マスク半脱ぎ", 0f, 1f, 0f, v => _bootstrap?.Equipment?.SetDragProgress(EquipSlot.HoodMask, v));

            RectTransform maskColors = CreateRow(content, 24f);
            AddButton(maskColors, "黒", () => ApplyMaskColor(new Color(0.10f, 0.10f, 0.12f, 1f)));
            AddButton(maskColors, "赤", () => ApplyMaskColor(new Color(0.68f, 0.10f, 0.18f, 1f)));
            AddButton(maskColors, "白", () => ApplyMaskColor(new Color(0.92f, 0.92f, 0.95f, 1f)));
            AddButton(maskColors, "桃", () => ApplyMaskColor(new Color(0.88f, 0.45f, 0.65f, 1f)));
            AddButton(maskColors, "肌", () => ApplyMaskColor(new Color(0.95f, 0.80f, 0.72f, 1f)));

            AddSlider(content, "マスク色相", 0f, 1f, 0f, h => ApplyMaskColor(Color.HSVToRGB(h, 0.75f, 0.85f)));
            AddSlider(content, "マスクツヤ", 0f, 1f, _maskGloss, g => { _maskGloss = g; PushMaskColor(); });
            AddSlider(content, "マスク不透明度", 0.2f, 1f, _maskAlpha, a => { _maskAlpha = a; PushMaskColor(); });

            AddLabel(content, "口元開閉モード", 18f);
            RectTransform mouthModeRow = CreateRow(content, 24f);
            AddButton(mouthModeRow, "固定密閉", () => _bootstrap?.MaskSystem?.SetMaskMouthApertureMode(MouthApertureMode.FixedClosed));
            AddButton(mouthModeRow, "開閉可能", () => _bootstrap?.MaskSystem?.SetMaskMouthApertureMode(MouthApertureMode.Openable));
            AddButton(mouthModeRow, "固定開口", () => _bootstrap?.MaskSystem?.SetMaskMouthApertureMode(MouthApertureMode.FixedOpen));
            AddSlider(content, "口元開度", 0f, 1f, 0f, v => _bootstrap?.MaskSystem?.SetMouthApertureOpen(v));

            AddToggle(content, "視界孔（目出し）", true, v => _bootstrap?.MaskSystem?.SetVisionPeepholeEnabled(v));

            AddLabel(content, "鼻パーツ", 18f);
            RectTransform nasalRow = CreateRow(content, 24f);
            AddButton(nasalRow, "なし", () => _bootstrap?.MaskSystem?.SetInteriorNasal(MaskNasalAttachment.None, _tubeRouting));
            AddButton(nasalRow, "鼻チューブ", () => _bootstrap?.MaskSystem?.SetInteriorNasal(MaskNasalAttachment.NasalBreathingTube, _tubeRouting));
            AddButton(nasalRow, "鼻栓", () => _bootstrap?.MaskSystem?.SetInteriorNasal(MaskNasalAttachment.NasalPlug, _tubeRouting));

            AddLabel(content, "口元内側", 18f);
            RectTransform mouthIntRow1 = CreateRow(content, 24f);
            AddButton(mouthIntRow1, "なし", () => _bootstrap?.MaskSystem?.SetInteriorMouth(MaskMouthInteriorAttachment.None, _tubeRouting));
            AddButton(mouthIntRow1, "呼吸マウスピース", () => _bootstrap?.MaskSystem?.SetInteriorMouth(MaskMouthInteriorAttachment.BreathingMouthpiece, _tubeRouting));
            RectTransform mouthIntRow2 = CreateRow(content, 24f);
            AddButton(mouthIntRow2, "インナーディルド", () => _bootstrap?.MaskSystem?.SetInteriorMouth(MaskMouthInteriorAttachment.InnerDildo, _tubeRouting));
            AddButton(mouthIntRow2, "内蔵ボールギャグ", () => _bootstrap?.MaskSystem?.SetInteriorMouth(MaskMouthInteriorAttachment.BuiltInBallGag, _tubeRouting));

            AddLabel(content, "チューブ取り回し", 18f);
            RectTransform routingRow = CreateRow(content, 24f);
            AddButton(routingRow, "外部延長", () => SetTubeRouting(TubeRoutingMode.External));
            AddButton(routingRow, "マスク内側完結", () => SetTubeRouting(TubeRoutingMode.InternalOnly));

            AddSlider(content, "呼吸バルブ開度", 0f, 1f, 1f, v => _bootstrap?.MaskSystem?.SetAirValveOpen(v));
            AddToggle(content, "マスク施錠ロック", true, v => _bootstrap?.MaskSystem?.SetMaskLock(v));
            AddToggle(content, "マスク透過 (X-Ray)", false, v => _bootstrap?.MaskSystem?.SetXRayPreview(v));

            AddHeader(content, "スーツ・BDSM装備");
            RectTransform matRow = CreateRow(content, 24f);
            AddButton(matRow, "ラバー", () => _bootstrap?.Equipment?.SetSuitMaterial(SuitMaterialType.Latex));
            AddButton(matRow, "Zentai", () => _bootstrap?.Equipment?.SetSuitMaterial(SuitMaterialType.Zentai));
            AddButton(matRow, "PVC", () => _bootstrap?.Equipment?.SetSuitMaterial(SuitMaterialType.PvcEnamel));
            AddButton(matRow, "メッシュ", () => _bootstrap?.Equipment?.SetSuitMaterial(SuitMaterialType.Mesh));
            AddButton(matRow, "レザー", () => _bootstrap?.Equipment?.SetSuitMaterial(SuitMaterialType.Leather));

            RectTransform suitColors = CreateRow(content, 24f);
            AddButton(suitColors, "黒", () => ApplySuitColor(new Color(0.10f, 0.10f, 0.12f, 1f)));
            AddButton(suitColors, "赤", () => ApplySuitColor(new Color(0.65f, 0.10f, 0.16f, 1f)));
            AddButton(suitColors, "白", () => ApplySuitColor(new Color(0.92f, 0.92f, 0.95f, 1f)));
            AddButton(suitColors, "紺", () => ApplySuitColor(new Color(0.12f, 0.16f, 0.34f, 1f)));

            AddSlider(content, "スーツ色相", 0f, 1f, 0f, h => ApplySuitColor(Color.HSVToRGB(h, 0.75f, 0.85f)));
            AddSlider(content, "スーツツヤ", 0f, 1f, _suitGloss, g => { _suitGloss = g; PushSuitColor(); });
            AddSlider(content, "透け度", 0.2f, 1f, _suitAlpha, a => { _suitAlpha = a; PushSuitColor(); });
            AddSlider(content, "胸ジッパー", 0f, 1f, 0f, v => _bootstrap?.Equipment?.SetChestZipper(v));

            AddLabel(content, "股間仕様", 18f);
            RectTransform crotchRow = CreateRow(content, 24f);
            AddButton(crotchRow, "ジッパー", () => _bootstrap?.Equipment?.SetSuitCrotchStyle(CrotchStyle.Zipper));
            AddButton(crotchRow, "コンドーム状", () => _bootstrap?.Equipment?.SetSuitCrotchStyle(CrotchStyle.CondomSheath));
            AddButton(crotchRow, "なにもない（密閉）", () => _bootstrap?.Equipment?.SetSuitCrotchStyle(CrotchStyle.SeamlessSolid));
            AddSlider(content, "股間ジッパー", 0f, 1f, 0f, v => _bootstrap?.Equipment?.SetCrotchZipper(v));

            RectTransform suitEquipRow = CreateRow(content, 24f);
            AddButton(suitEquipRow, "スーツ着用", () => _bootstrap?.Equipment?.Equip(EquipSlot.BaseSuit, _bootstrap.GetDefaultOutfit(EquipSlot.BaseSuit), animate: true));
            AddButton(suitEquipRow, "スーツ脱衣", () => _bootstrap?.Equipment?.Unequip(EquipSlot.BaseSuit, animate: true));
            AddSlider(content, "スーツ半脱ぎ", 0f, 1f, 0f, v => _bootstrap?.Equipment?.SetDragProgress(EquipSlot.BaseSuit, v));

            AddSlotToggle(content, "ハーネス", EquipSlot.OuterGear);
            AddSlotToggle(content, "首輪", EquipSlot.Collar);
            AddSlotToggle(content, "目隠し", EquipSlot.Eyes);
            AddSlotToggle(content, "外部口枷", EquipSlot.MouthExternal);
            AddSlotToggle(content, "グローブ・ソックス", EquipSlot.LimbWear);
            AddSlotToggle(content, "手枷・拘束具", EquipSlot.Restraints);
        }

        private void BuildRightPanel(RectTransform parent)
        {
            RectTransform container = CreatePanel(parent, "RightPanel", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-348f, 10f), new Vector2(-8f, -54f), PanelBg);
            RectTransform header = CreatePanel(container, "RightHeader", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -32f), Vector2.zero, SectionBg);
            AddButton(header, "玩具・表情・生理状態 [開閉]", () => _rightBody.SetActive(!_rightBody.activeSelf), fillParent: true);

            RectTransform content = CreateScrollColumn(container, "RightScroll", new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(4f, 4f), new Vector2(-4f, -36f), out _rightBody);

            AddHeader(content, "玩具");
            RectTransform toyRow1 = CreateRow(content, 24f);
            AddButton(toyRow1, "素手", () => SelectToyCategory(ToyCategory.BareHand));
            AddButton(toyRow1, "バイブ", () => SelectToyCategory(ToyCategory.HandheldVibe));
            AddButton(toyRow1, "ローター", () => SelectToyCategory(ToyCategory.AttachableRotor));
            RectTransform toyRow2 = CreateRow(content, 24f);
            AddButton(toyRow2, "鞭・衝撃", () => SelectToyCategory(ToyCategory.Impact));
            AddButton(toyRow2, "挿入ピストン", () => SelectToyCategory(ToyCategory.InsertionPiston));

            AddSlider(content, "振動強度", 0f, 1f, 0.7f, v =>
            {
                if (_bootstrap?.Toys != null)
                {
                    _bootstrap.Toys.HandheldIntensity = v;
                }
            });

            AddLabel(content, "振動パターン", 18f);
            RectTransform patRow = CreateRow(content, 24f);
            AddButton(patRow, "連続", () => SetVibePattern(VibePattern.Continuous));
            AddButton(patRow, "パルス", () => SetVibePattern(VibePattern.Pulse));
            AddButton(patRow, "波", () => SetVibePattern(VibePattern.Wave));

            AddRotorControls(content, "左胸", AttachmentPoint.BreastLeft);
            AddRotorControls(content, "右胸", AttachmentPoint.BreastRight);
            AddRotorControls(content, "股間", AttachmentPoint.Crotch);
            AddSlider(content, "ローター一括強度", 0f, 1f, 0.6f, v => _bootstrap?.Toys?.SetAllRotorsIntensity(v));

            RectTransform insRow = CreateRow(content, 24f);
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

            AddHeader(content, "表情パーツ手動操作（フェラ・視線）");
            AddToggle(content, "表情手動操作 ON/OFF", _facialOverrideEnabled, v => { _facialOverrideEnabled = v; PushFacialOverride(); });
            AddToggle(content, "カーソル視線追従", _cursorGazeFollow, v => { _cursorGazeFollow = v; PushFacialOverride(); });
            AddSlider(content, "口の開き", 0f, 1f, _manualMouthOpen, v => { _manualMouthOpen = v; PushFacialOverride(); });
            AddSlider(content, "口の横幅/すぼめ", -1f, 1f, _manualMouthWidth, v => { _manualMouthWidth = v; PushFacialOverride(); });
            AddSlider(content, "舌出し", 0f, 1f, _manualTongueOut, v => { _manualTongueOut = v; PushFacialOverride(); });
            AddSlider(content, "まぶた開度", 0f, 1.2f, _manualEyelidOpen, v => { _manualEyelidOpen = v; PushFacialOverride(); });

            AddHeader(content, "残留・拭き取り");
            _residueLabel = AddLabel(content, "体 汗:0% 粘液:0% 愛液:0%\nマスク:0%  スーツ:0%", 34f);
            RectTransform cleanRow = CreateRow(content, 24f);
            AddButton(cleanRow, "体を拭く", () => _bootstrap?.Residue?.CleanTarget(ResidueTarget.Body));
            AddButton(cleanRow, "マスクを拭く", () => _bootstrap?.Residue?.CleanTarget(ResidueTarget.Mask));
            AddButton(cleanRow, "スーツを拭く", () => _bootstrap?.Residue?.CleanTarget(ResidueTarget.Suit));

            AddHeader(content, "生理状態・呼吸制御");
            _stateLabel = AddLabel(content, "状態: 平常 / 意識: 通常\n呼吸音: 平常", 34f);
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

        private void BuildSubtitleBanner(RectTransform parent)
        {
            RectTransform banner = CreatePanel(parent, "BeggingSubtitleBanner", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-320f, 18f), new Vector2(320f, 68f), new Color(0.05f, 0.04f, 0.08f, 0.85f));
            _subtitleBanner = banner.gameObject;
            _subtitleText = CreateText(banner, string.Empty, 20, TextAnchor.MiddleCenter);
            _subtitleBanner.SetActive(false);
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

        private void SetTubeRouting(TubeRoutingMode mode)
        {
            _tubeRouting = mode;
            _bootstrap?.MaskSystem?.SetTubeRouting(true, _tubeRouting);
            _bootstrap?.MaskSystem?.SetTubeRouting(false, _tubeRouting);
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

        private static string FormatMaskName(MaskItemData mask)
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
        }

        private void SetVibePattern(VibePattern pattern)
        {
            _activePattern = pattern;
            if (_bootstrap?.Toys == null) return;
            _bootstrap.Toys.HandheldPattern = pattern;
            for (int i = 0; i < 3; i++)
            {
                _bootstrap.Toys.SetRotorControl((AttachmentPoint)i, _rotorIntensities[i], pattern);
            }
        }

        private void StartInsertion(BodyZone zone)
        {
            ToyItemData piston = _bootstrap?.GetDefaultToy(ToyCategory.InsertionPiston);
            if (piston != null && _bootstrap.Toys.TryStartInsertion(zone, piston))
            {
                _bootstrap.Toys.UpdateInsertionStroke(0.3f, _autoPiston, _pistonSpeed);
            }
        }

        private void AddSlotToggle(RectTransform parent, string label, EquipSlot slot)
        {
            AddToggle(parent, label, false, on =>
            {
                if (_bootstrap?.Equipment == null) return;
                if (on) _bootstrap.Equipment.Equip(slot, _bootstrap.GetDefaultOutfit(slot), animate: false);
                else _bootstrap.Equipment.Unequip(slot, animate: false);
            });
        }

        private void AddRotorControls(RectTransform parent, string label, AttachmentPoint point)
        {
            int idx = (int)point;
            AddToggle(parent, $"ローター装着（{label}）", false, on =>
            {
                if (_bootstrap?.Toys == null) return;
                if (on) _bootstrap.Toys.TryAttachRotor(point, _bootstrap.GetDefaultToy(ToyCategory.AttachableRotor), _rotorIntensities[idx], _activePattern);
                else _bootstrap.Toys.DetachRotor(point);
            });
            AddSlider(parent, $"{label}強度", 0f, 1f, _rotorIntensities[idx], v =>
            {
                _rotorIntensities[idx] = v;
                _bootstrap?.Toys?.SetRotorControl(point, v, _activePattern);
            });
        }

        // --- Compact uGUI builder helpers ---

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
            vlg.spacing = 4f;
            vlg.padding = new RectOffset(6, 6, 6, 6);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandHeight = false;
            var csf = content.gameObject.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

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

        private Text CreateText(Transform parent, string content, int fontSize, TextAnchor alignment)
        {
            RectTransform rt = CreateRect(parent, "Text", Vector2.zero, Vector2.one, new Vector2(4f, 0f), new Vector2(-4f, 0f));
            var txt = rt.gameObject.AddComponent<Text>();
            txt.font = _font;
            txt.fontSize = fontSize;
            txt.alignment = alignment;
            txt.color = TextColor;
            txt.text = content;
            txt.raycastTarget = false;
            return txt;
        }

        private void AddHeader(Transform parent, string title)
        {
            RectTransform rt = CreatePanel(parent, "Header_" + title, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, SectionBg);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 22f;
            CreateText(rt, title, 12, TextAnchor.MiddleLeft);
        }

        private Text AddLabel(Transform parent, string text, float height = 20f)
        {
            RectTransform rt = CreateRect(parent, "Label", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            return CreateText(rt, text, 12, TextAnchor.MiddleLeft);
        }

        private Button AddButton(Transform parent, string label, Action onClick, bool fillParent = false)
        {
            RectTransform rt = CreatePanel(parent, "Btn_" + label, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, ButtonBg);
            if (!fillParent)
            {
                var le = rt.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = 24f;
                le.minHeight = 22f;
            }
            var btn = rt.gameObject.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            CreateText(rt, label, 11, TextAnchor.MiddleCenter);
            return btn;
        }

        private Toggle AddToggle(Transform parent, string label, bool initial, Action<bool> onChanged)
        {
            RectTransform row = CreateRow(parent, 22f);
            row.gameObject.name = "Toggle_" + label;
            var toggle = row.gameObject.AddComponent<Toggle>();
            RectTransform box = CreatePanel(row, "Box", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, ButtonBg);
            box.gameObject.AddComponent<LayoutElement>().preferredWidth = 22f;
            RectTransform check = CreatePanel(box, "Check", new Vector2(0.18f, 0.18f), new Vector2(0.82f, 0.82f), Vector2.zero, Vector2.zero, AccentColor);
            var checkImg = check.GetComponent<Image>();

            RectTransform lblRt = CreateRect(row, "Label", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            lblRt.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            CreateText(lblRt, label, 12, TextAnchor.MiddleLeft);

            toggle.graphic = checkImg;
            toggle.targetGraphic = box.GetComponent<Image>();
            toggle.SetIsOnWithoutNotify(initial);
            toggle.onValueChanged.AddListener(v => onChanged?.Invoke(v));
            return toggle;
        }

        private Slider AddSlider(Transform parent, string label, float min, float max, float initial, Action<float> onChanged)
        {
            RectTransform row = CreateRow(parent, 22f);
            RectTransform lblRt = CreateRect(row, "Label", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            lblRt.gameObject.AddComponent<LayoutElement>().preferredWidth = 112f;
            CreateText(lblRt, label, 11, TextAnchor.MiddleLeft);

            RectTransform sliderRt = CreatePanel(row, "Slider_" + label, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, ButtonBg);
            sliderRt.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            RectTransform fillArea = CreateRect(sliderRt, "FillArea", Vector2.zero, Vector2.one, new Vector2(2f, 3f), new Vector2(-2f, -3f));
            RectTransform fill = CreatePanel(fillArea, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, AccentColor);
            RectTransform handleArea = CreateRect(sliderRt, "HandleArea", Vector2.zero, Vector2.one, new Vector2(6f, 0f), new Vector2(-6f, 0f));
            RectTransform handle = CreatePanel(handleArea, "Handle", new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(-6f, 0f), new Vector2(6f, 0f), TextColor);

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
            RectTransform row = CreateRow(parent, 20f);
            RectTransform lblRt = CreateRect(row, "Label", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            lblRt.gameObject.AddComponent<LayoutElement>().preferredWidth = 88f;
            CreateText(lblRt, label, 11, TextAnchor.MiddleLeft);

            RectTransform bg = CreatePanel(row, "BarBg", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, ButtonBg);
            bg.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            RectTransform fillRt = CreatePanel(bg, "Fill", Vector2.zero, new Vector2(0f, 1f), Vector2.zero, Vector2.zero, AccentColor);

            RectTransform valRt = CreateRect(row, "Val", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            valRt.gameObject.AddComponent<LayoutElement>().preferredWidth = 42f;
            Text valText = CreateText(valRt, "0%", 11, TextAnchor.MiddleRight);

            return new MeterUi { Fill = fillRt.GetComponent<Image>(), ValueText = valText };
        }

        private static void SetMeter(MeterUi meter, float normalized, string text)
        {
            if (meter.Fill != null)
            {
                RectTransform rt = meter.Fill.rectTransform;
                rt.anchorMax = new Vector2(Mathf.Clamp01(normalized), 1f);
            }

            if (meter.ValueText != null)
            {
                meter.ValueText.text = text;
            }
        }
    }
}
