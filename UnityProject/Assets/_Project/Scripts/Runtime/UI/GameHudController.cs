using System;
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

        public event Action<PoseId> OnPoseRequested;

        public bool IsHudVisible { get; private set; } = true;
        public string CurrentBeggingSubtitle { get; private set; } = string.Empty;
        public bool IsBeggingSubtitleVisible => _subtitleBanner != null && _subtitleBanner.activeSelf;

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

            if (_stateLabel != null)
            {
                string beg = snap.IsBegging ? " [BEGGING]" : string.Empty;
                _stateLabel.text = $"{snap.ArousalState} | {snap.ConsciousnessState}{beg}";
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
                _residueLabel.text = $"Body Sw:{bSw:0.00} Mu:{bMu:0.00} LJ:{bLj:0.00}\nMask:{mRes:0.00}  Suit:{sRes:0.00}";
            }
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
            {
                SetHudVisible(!IsHudVisible);
            }
        }

        private void EnsureUiBuilt()
        {
            if (_built)
            {
                return;
            }

            _built = true;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null)
            {
                _font = Font.CreateDynamicFontFromOSFont("Arial", 14);
            }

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

            RectTransform showBtnRect = CreateRect(rootRect, "ShowHudButton", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-150f, -44f), new Vector2(-10f, -10f));
            _showHudFloatingButton = showBtnRect.gameObject;
            var showImg = _showHudFloatingButton.AddComponent<Image>();
            showImg.color = PanelBg;
            var showBtn = _showHudFloatingButton.AddComponent<Button>();
            showBtn.onClick.AddListener(() => SetHudVisible(true));
            CreateText(showBtnRect, "Show HUD (Tab)", 13, TextAnchor.MiddleCenter);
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

            AddButton(bar, "X-Frame", () => OnPoseRequested?.Invoke(PoseId.XFrameRestraint));
            AddButton(bar, "Chair", () => OnPoseRequested?.Invoke(PoseId.ChairSpread));
            AddButton(bar, "Standing", () => OnPoseRequested?.Invoke(PoseId.StandingRestraint));
            AddButton(bar, "Free", () => OnPoseRequested?.Invoke(PoseId.FreeStanding));

            AddButton(bar, "Cam:Full", () => _bootstrap?.CameraRig?.ApplyPreset(CameraPreset.Full));
            AddButton(bar, "Cam:Face", () => _bootstrap?.CameraRig?.ApplyPreset(CameraPreset.Face));
            AddButton(bar, "Cam:Chest", () => _bootstrap?.CameraRig?.ApplyPreset(CameraPreset.Chest));
            AddButton(bar, "Cam:Lower", () => _bootstrap?.CameraRig?.ApplyPreset(CameraPreset.Lower));

            AddButton(bar, "Hide HUD (Tab)", () => SetHudVisible(false));
        }

        private void BuildLeftPanel(RectTransform parent)
        {
            RectTransform container = CreatePanel(parent, "LeftPanel", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(8f, 10f), new Vector2(340f, -54f), PanelBg);
            RectTransform header = CreatePanel(container, "LeftHeader", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -32f), Vector2.zero, SectionBg);
            AddButton(header, "Mask & Dress-Up [Toggle]", () => _leftBody.SetActive(!_leftBody.activeSelf), fillParent: true);

            RectTransform content = CreateScrollColumn(container, "LeftScroll", new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(4f, 4f), new Vector2(-4f, -36f), out _leftBody);

            AddHeader(content, "Mask Selector");
            _maskLabel = AddLabel(content, "Mask: None");
            RectTransform maskRow = CreateRow(content, 26f);
            AddButton(maskRow, "< Prev", () => CycleMask(-1));
            AddButton(maskRow, "Next >", () => CycleMask(1));
            AddButton(maskRow, "Unequip", () => { _maskIndex = -1; _bootstrap?.MaskSystem?.UnequipMask(animate: true); RefreshMaskLabel(); });
            AddSlider(content, "Mask Half-Off", 0f, 1f, 0f, v => _bootstrap?.Equipment?.SetDragProgress(EquipSlot.HoodMask, v));

            RectTransform maskColors = CreateRow(content, 24f);
            AddButton(maskColors, "Blk", () => ApplyMaskColor(new Color(0.10f, 0.10f, 0.12f, 1f)));
            AddButton(maskColors, "Red", () => ApplyMaskColor(new Color(0.68f, 0.10f, 0.18f, 1f)));
            AddButton(maskColors, "Wht", () => ApplyMaskColor(new Color(0.92f, 0.92f, 0.95f, 1f)));
            AddButton(maskColors, "Pnk", () => ApplyMaskColor(new Color(0.88f, 0.45f, 0.65f, 1f)));
            AddButton(maskColors, "Skn", () => ApplyMaskColor(new Color(0.95f, 0.80f, 0.72f, 1f)));

            AddSlider(content, "Mask Hue", 0f, 1f, 0f, h => ApplyMaskColor(Color.HSVToRGB(h, 0.75f, 0.85f)));
            AddSlider(content, "Mask Gloss", 0f, 1f, _maskGloss, g => { _maskGloss = g; PushMaskColor(); });
            AddSlider(content, "Mask Alpha", 0.2f, 1f, _maskAlpha, a => { _maskAlpha = a; PushMaskColor(); });

            AddHeader(content, "Mask Aperture & Interior");
            RectTransform mouthModeRow = CreateRow(content, 24f);
            AddButton(mouthModeRow, "Closed", () => _bootstrap?.MaskSystem?.SetMaskMouthApertureMode(MouthApertureMode.FixedClosed));
            AddButton(mouthModeRow, "Openable", () => _bootstrap?.MaskSystem?.SetMaskMouthApertureMode(MouthApertureMode.Openable));
            AddButton(mouthModeRow, "Open", () => _bootstrap?.MaskSystem?.SetMaskMouthApertureMode(MouthApertureMode.FixedOpen));
            AddSlider(content, "Mouth Open", 0f, 1f, 0f, v => _bootstrap?.MaskSystem?.SetMouthApertureOpen(v));

            AddToggle(content, "Vision Peephole", true, v => _bootstrap?.MaskSystem?.SetVisionPeepholeEnabled(v));

            RectTransform nasalRow = CreateRow(content, 24f);
            AddButton(nasalRow, "N:None", () => _bootstrap?.MaskSystem?.SetInteriorNasal(MaskNasalAttachment.None, _tubeRouting));
            AddButton(nasalRow, "N:Tube", () => _bootstrap?.MaskSystem?.SetInteriorNasal(MaskNasalAttachment.NasalBreathingTube, _tubeRouting));
            AddButton(nasalRow, "N:Plug", () => _bootstrap?.MaskSystem?.SetInteriorNasal(MaskNasalAttachment.NasalPlug, _tubeRouting));

            RectTransform mouthIntRow = CreateRow(content, 24f);
            AddButton(mouthIntRow, "M:None", () => _bootstrap?.MaskSystem?.SetInteriorMouth(MaskMouthInteriorAttachment.None, _tubeRouting));
            AddButton(mouthIntRow, "M:Piece", () => _bootstrap?.MaskSystem?.SetInteriorMouth(MaskMouthInteriorAttachment.BreathingMouthpiece, _tubeRouting));
            AddButton(mouthIntRow, "M:Dildo", () => _bootstrap?.MaskSystem?.SetInteriorMouth(MaskMouthInteriorAttachment.InnerDildo, _tubeRouting));
            AddButton(mouthIntRow, "M:Gag", () => _bootstrap?.MaskSystem?.SetInteriorMouth(MaskMouthInteriorAttachment.BuiltInBallGag, _tubeRouting));

            AddToggle(content, "External Tube Routing", true, ext =>
            {
                _tubeRouting = ext ? TubeRoutingMode.External : TubeRoutingMode.InternalOnly;
                _bootstrap?.MaskSystem?.SetTubeRouting(true, _tubeRouting);
                _bootstrap?.MaskSystem?.SetTubeRouting(false, _tubeRouting);
            });
            AddSlider(content, "Air Valve", 0f, 1f, 1f, v => _bootstrap?.MaskSystem?.SetAirValveOpen(v));
            AddToggle(content, "Mask Lock", true, v => _bootstrap?.MaskSystem?.SetMaskLock(v));
            AddToggle(content, "X-Ray Preview", false, v => _bootstrap?.MaskSystem?.SetXRayPreview(v));

            AddHeader(content, "Suit & Material");
            RectTransform matRow = CreateRow(content, 24f);
            AddButton(matRow, "Latex", () => _bootstrap?.Equipment?.SetSuitMaterial(SuitMaterialType.Latex));
            AddButton(matRow, "Zentai", () => _bootstrap?.Equipment?.SetSuitMaterial(SuitMaterialType.Zentai));
            AddButton(matRow, "PVC", () => _bootstrap?.Equipment?.SetSuitMaterial(SuitMaterialType.PvcEnamel));
            AddButton(matRow, "Mesh", () => _bootstrap?.Equipment?.SetSuitMaterial(SuitMaterialType.Mesh));
            AddButton(matRow, "Lthr", () => _bootstrap?.Equipment?.SetSuitMaterial(SuitMaterialType.Leather));

            RectTransform suitColors = CreateRow(content, 24f);
            AddButton(suitColors, "Blk", () => ApplySuitColor(new Color(0.10f, 0.10f, 0.12f, 1f)));
            AddButton(suitColors, "Red", () => ApplySuitColor(new Color(0.65f, 0.10f, 0.16f, 1f)));
            AddButton(suitColors, "Wht", () => ApplySuitColor(new Color(0.92f, 0.92f, 0.95f, 1f)));
            AddButton(suitColors, "Nvy", () => ApplySuitColor(new Color(0.12f, 0.16f, 0.34f, 1f)));

            AddSlider(content, "Suit Hue", 0f, 1f, 0f, h => ApplySuitColor(Color.HSVToRGB(h, 0.75f, 0.85f)));
            AddSlider(content, "Suit Gloss", 0f, 1f, _suitGloss, g => { _suitGloss = g; PushSuitColor(); });
            AddSlider(content, "Suit Sheer", 0.2f, 1f, _suitAlpha, a => { _suitAlpha = a; PushSuitColor(); });
            AddSlider(content, "Chest Zipper", 0f, 1f, 0f, v => _bootstrap?.Equipment?.SetChestZipper(v));

            RectTransform crotchRow = CreateRow(content, 24f);
            AddButton(crotchRow, "Zipper", () => _bootstrap?.Equipment?.SetSuitCrotchStyle(CrotchStyle.Zipper));
            AddButton(crotchRow, "Sheath", () => _bootstrap?.Equipment?.SetSuitCrotchStyle(CrotchStyle.CondomSheath));
            AddButton(crotchRow, "Solid", () => _bootstrap?.Equipment?.SetSuitCrotchStyle(CrotchStyle.SeamlessSolid));
            AddSlider(content, "Crotch Zipper", 0f, 1f, 0f, v => _bootstrap?.Equipment?.SetCrotchZipper(v));

            RectTransform suitEquipRow = CreateRow(content, 24f);
            AddButton(suitEquipRow, "Equip Suit", () => _bootstrap?.Equipment?.Equip(EquipSlot.BaseSuit, _bootstrap.GetDefaultOutfit(EquipSlot.BaseSuit), animate: true));
            AddButton(suitEquipRow, "Unequip Suit", () => _bootstrap?.Equipment?.Unequip(EquipSlot.BaseSuit, animate: true));
            AddSlider(content, "Suit Half-Off", 0f, 1f, 0f, v => _bootstrap?.Equipment?.SetDragProgress(EquipSlot.BaseSuit, v));

            AddHeader(content, "Accessories & Restraints");
            AddSlotToggle(content, "Outer Gear", EquipSlot.OuterGear);
            AddSlotToggle(content, "Collar", EquipSlot.Collar);
            AddSlotToggle(content, "Eyes (Blindfold)", EquipSlot.Eyes);
            AddSlotToggle(content, "Mouth External", EquipSlot.MouthExternal);
            AddSlotToggle(content, "Limb Wear", EquipSlot.LimbWear);
            AddSlotToggle(content, "Restraints", EquipSlot.Restraints);
        }

        private void BuildRightPanel(RectTransform parent)
        {
            RectTransform container = CreatePanel(parent, "RightPanel", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-340f, 10f), new Vector2(-8f, -54f), PanelBg);
            RectTransform header = CreatePanel(container, "RightHeader", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -32f), Vector2.zero, SectionBg);
            AddButton(header, "Toys, Residue & Phys [Toggle]", () => _rightBody.SetActive(!_rightBody.activeSelf), fillParent: true);

            RectTransform content = CreateScrollColumn(container, "RightScroll", new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(4f, 4f), new Vector2(-4f, -36f), out _rightBody);

            AddHeader(content, "Toys");
            RectTransform toyRow1 = CreateRow(content, 24f);
            AddButton(toyRow1, "Hand", () => SelectToyCategory(ToyCategory.BareHand));
            AddButton(toyRow1, "Vibe", () => SelectToyCategory(ToyCategory.HandheldVibe));
            AddButton(toyRow1, "Rotor", () => SelectToyCategory(ToyCategory.AttachableRotor));
            RectTransform toyRow2 = CreateRow(content, 24f);
            AddButton(toyRow2, "Impact", () => SelectToyCategory(ToyCategory.Impact));
            AddButton(toyRow2, "Piston", () => SelectToyCategory(ToyCategory.InsertionPiston));

            AddSlider(content, "Vibe / Piston", 0f, 1f, 0.7f, v =>
            {
                if (_bootstrap?.Toys == null) return;
                _bootstrap.Toys.HandheldIntensity = v;
                _pistonSpeed = Mathf.Lerp(0.3f, 2.5f, v);
                if (_bootstrap.Toys.ActiveInsertion.IsActive)
                {
                    _bootstrap.Toys.UpdateInsertionStroke(_bootstrap.Toys.ActiveInsertion.Depth01, _autoPiston, _pistonSpeed);
                }
            });

            RectTransform patRow = CreateRow(content, 24f);
            AddButton(patRow, "Cont", () => SetVibePattern(VibePattern.Continuous));
            AddButton(patRow, "Pulse", () => SetVibePattern(VibePattern.Pulse));
            AddButton(patRow, "Wave", () => SetVibePattern(VibePattern.Wave));

            AddHeader(content, "3-Point Rotors");
            AddRotorControls(content, "Breast L", AttachmentPoint.BreastLeft);
            AddRotorControls(content, "Breast R", AttachmentPoint.BreastRight);
            AddRotorControls(content, "Crotch", AttachmentPoint.Crotch);
            AddSlider(content, "Master Rotor", 0f, 1f, 0.6f, v => _bootstrap?.Toys?.SetAllRotorsIntensity(v));

            AddHeader(content, "Insertion Piston");
            RectTransform insRow = CreateRow(content, 24f);
            AddButton(insRow, "Insert Crotch", () => StartInsertion(BodyZone.Crotch));
            AddButton(insRow, "Insert Mouth", () => StartInsertion(BodyZone.Mouth));
            AddButton(insRow, "Retract", () => _bootstrap?.Toys?.RetractInsertion());
            AddToggle(content, "Auto-Piston", _autoPiston, v =>
            {
                _autoPiston = v;
                if (_bootstrap?.Toys != null && _bootstrap.Toys.ActiveInsertion.IsActive)
                {
                    _bootstrap.Toys.UpdateInsertionStroke(_bootstrap.Toys.ActiveInsertion.Depth01, _autoPiston, _pistonSpeed);
                }
            });

            AddHeader(content, "Residue");
            _residueLabel = AddLabel(content, "Body Sw:0.00 Mu:0.00 LJ:0.00\nMask:0.00  Suit:0.00", 34f);
            RectTransform cleanRow = CreateRow(content, 24f);
            AddButton(cleanRow, "Clean Body", () => _bootstrap?.Residue?.CleanTarget(ResidueTarget.Body));
            AddButton(cleanRow, "Clean Mask", () => _bootstrap?.Residue?.CleanTarget(ResidueTarget.Mask));
            AddButton(cleanRow, "Clean Suit", () => _bootstrap?.Residue?.CleanTarget(ResidueTarget.Suit));

            AddHeader(content, "Physiology");
            _stateLabel = AddLabel(content, "Calm | Normal");
            _arousalMeter = AddMeter(content, "Arousal");
            _edgeMeter = AddMeter(content, "EdgeTension");
            _breathMeter = AddMeter(content, "Breathing");
            _airflowMeter = AddMeter(content, "Airflow");
            _asphyxMeter = AddMeter(content, "Asphyxiation");

            AddToggle(content, "Edge Lock", false, v => { if (_bootstrap != null) _bootstrap.EdgeLockEnabled = v; });
            AddButton(content, "Revive", () => _bootstrap?.RequestRevive());
            AddToggle(content, "Begging Subtitles", true, v => { if (_bootstrap != null) _bootstrap.BeggingSubtitlesEnabled = v; });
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

            string name = _bootstrap?.MaskSystem?.ActiveMask != null
                ? _bootstrap.MaskSystem.ActiveMask.DisplayName
                : "None";
            _maskLabel.text = $"Mask: {name}";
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
            AddToggle(parent, $"Attach {label}", false, on =>
            {
                if (_bootstrap?.Toys == null) return;
                if (on) _bootstrap.Toys.TryAttachRotor(point, _bootstrap.GetDefaultToy(ToyCategory.AttachableRotor), _rotorIntensities[idx], _activePattern);
                else _bootstrap.Toys.DetachRotor(point);
            });
            AddSlider(parent, $"{label} Pwr", 0f, 1f, _rotorIntensities[idx], v =>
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
            lblRt.gameObject.AddComponent<LayoutElement>().preferredWidth = 105f;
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
