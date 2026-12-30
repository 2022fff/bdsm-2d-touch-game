using System;
using System.Collections.Generic;
using BDSMGame.Core.Audio;
using BDSMGame.Core.Equipment;
using BDSMGame.Core.Physiology;
using UnityEngine;
using UnityEngine.Audio;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace BDSMGame.Runtime.Audio
{
    [Serializable]
    public struct VoiceEventClipEntry
    {
        public VoiceEventKind Kind;
        public AudioClip[] Clips;
    }

    [Serializable]
    public struct BreathStateBank
    {
        public BreathAudioState State;
        public AudioClip[] Clips;
    }

    [Serializable]
    public sealed class MouthVoiceBank
    {
        public VoiceEventClipEntry[] Entries;

        [NonSerialized] private ClipVariationSelector _fallbackSelector;

        public AudioClip[] GetClips(VoiceEventKind kind)
        {
            if (Entries == null)
            {
                return Array.Empty<AudioClip>();
            }

            for (int i = 0; i < Entries.Length; i++)
            {
                if (Entries[i].Kind == kind)
                {
                    return Entries[i].Clips ?? Array.Empty<AudioClip>();
                }
            }

            return Array.Empty<AudioClip>();
        }

        public AudioClip PickNextClip(VoiceEventKind kind, ClipVariationSelector selector, string bucketKey)
        {
            AudioClip[] clips = GetClips(kind);
            if (clips.Length == 0)
            {
                return null;
            }

            int idx = selector.SelectNextIndex(bucketKey, clips.Length);
            return idx >= 0 ? clips[idx] : null;
        }

        public AudioClip PickRandomClip(VoiceEventKind kind)
        {
            _fallbackSelector ??= new ClipVariationSelector();
            return PickNextClip(kind, _fallbackSelector, kind.ToString());
        }
    }

    [Serializable]
    public struct NamedSfxClip
    {
        public string Name;
        public AudioClip Clip;
    }

    public sealed class DynamicAudioController : MonoBehaviour
    {
        private const string PlaceholderAudioRoot = "Assets/_Project/Placeholders/Audio/";

        [Header("Optional Mixer")]
        [SerializeField] private AudioMixer audioMixer;

        [Header("Channels")]
        [SerializeField] private AudioSource voiceSource;
        [SerializeField] private AudioSource breathSource;
        [SerializeField] private AudioSource rubSource;
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioSource vibeSource;
        [SerializeField] private AudioLowPassFilter voiceLowPass;
        [SerializeField] private AudioReverbFilter voiceReverb;
        [SerializeField] private AudioLowPassFilter breathLowPass;
        [SerializeField] private AudioReverbFilter breathReverb;

        [Header("Voice Banks")]
        [SerializeField] private MouthVoiceBank clearVoiceBank = new MouthVoiceBank();
        [SerializeField] private MouthVoiceBank gaggedVoiceBank = new MouthVoiceBank();
        [SerializeField] private MouthVoiceBank oralFilledVoiceBank = new MouthVoiceBank();

        [Header("Breath State Banks")]
        [SerializeField] private BreathStateBank[] breathStateBanks;

        [Header("Loop & SFX Clips")]
        [SerializeField] private AudioClip breathLoopClip;
        [SerializeField] private AudioClip latexRubClip;
        [SerializeField] private AudioClip zentaiRubClip;
        [SerializeField] private AudioClip vibeLoopClip;
        [SerializeField] private NamedSfxClip[] namedSfxClips;

        private readonly AudioRoutingLogic _logic = new AudioRoutingLogic();
        private readonly ClipVariationSelector _variationSelector = new ClipVariationSelector();
        private readonly Dictionary<string, AudioClip> _sfxLookup = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);

        private bool _initialized;
        private bool _breathLoopActive;
        private bool _rubLoopActive;
        private bool _vibeLoopActive;
        private BreathAudioState _activeBreathState;
        private bool _hasLastBreathPhase;
        private float _lastBreathPhaseRad;
        private bool _wasUnconscious;
        private bool _isRecovering;
        private VoiceEventKind _currentVoiceEvent = VoiceEventKind.None;

        public AudioRoutingState CurrentRoutingState { get; private set; } =
            new AudioRoutingState(
                MouthVoiceBankType.Clear,
                MaskDspPreset.None,
                AudioRoutingLogic.GetDspParameters(MaskDspPreset.None),
                breathingAudioActive: true,
                breathingRateMultiplier: 1f,
                activeRubMaterial: SuitMaterialType.Latex,
                rubPitch: 1f,
                rubVolume: 0f);

        public AudioLowPassFilter VoiceLowPassFilter { get { EnsureInitialized(); return voiceLowPass; } }
        public AudioReverbFilter VoiceReverbFilter { get { EnsureInitialized(); return voiceReverb; } }
        public AudioLowPassFilter BreathLowPassFilter { get { EnsureInitialized(); return breathLowPass; } }
        public bool IsBreathingLoopActive => _breathLoopActive;
        public VoiceEventKind CurrentVoiceEvent => _currentVoiceEvent;
        public AudioMixer OptionalMixer => audioMixer;
        public string LastOneShotSfxName { get; private set; }
        public event Action<string> OnOneShotSfxPlayed;

        private void Awake()
        {
            EnsureInitialized();
        }

        public void SyncRouting(in PhysiologySnapshot phys, MaskSystemController mask, EquipmentStateManager equip)
        {
            EnsureInitialized();

            AudioRoutingState state = _logic.Resolve(in phys, mask, equip, cursorRubSpeed: 0f, isRecovering: _isRecovering || _currentVoiceEvent == VoiceEventKind.RecoveryGasp);
            CurrentRoutingState = state;
            ApplyDsp(state.DspParameters);
            voiceSource.volume = state.DspParameters.VolumeAttenuation;
        }

        public void TickAudio(
            in PhysiologySnapshot phys,
            MaskSystemController mask,
            EquipmentStateManager equip,
            float cursorRubSpeed,
            float vibeIntensity,
            bool vibeUnderSuit,
            bool isRubbingGarment = false)
        {
            EnsureInitialized();

            if (phys.ConsciousnessState == ConsciousnessState.Unconscious)
            {
                _wasUnconscious = true;
                _isRecovering = false;
            }
            else if (_wasUnconscious)
            {
                _wasUnconscious = false;
                _isRecovering = true;
            }

            AudioRoutingState state = _logic.Resolve(
                in phys,
                mask,
                equip,
                cursorRubSpeed,
                isRecovering: _isRecovering || _currentVoiceEvent == VoiceEventKind.RecoveryGasp,
                isRubbingGarment: isRubbingGarment);
            CurrentRoutingState = state;

            ApplyDsp(state.DspParameters);
            voiceSource.volume = state.DspParameters.VolumeAttenuation;

            UpdateBreathing(state, in phys);
            UpdateRubLoop(state);
            UpdateVibeLoop(vibeIntensity, vibeUnderSuit);

            if (!state.BreathingAudioActive && _currentVoiceEvent != VoiceEventKind.RecoveryGasp)
            {
                _currentVoiceEvent = VoiceEventKind.None;
                if (voiceSource.isPlaying)
                {
                    voiceSource.Stop();
                }
            }
            else if (Application.isPlaying && !voiceSource.isPlaying)
            {
                _currentVoiceEvent = VoiceEventKind.None;
            }
        }

        public AudioClip[] GetBreathClips(BreathAudioState state)
        {
            EnsureInitialized();

            if (breathStateBanks != null)
            {
                for (int i = 0; i < breathStateBanks.Length; i++)
                {
                    if (breathStateBanks[i].State == state)
                    {
                        return breathStateBanks[i].Clips ?? Array.Empty<AudioClip>();
                    }
                }
            }

            return Array.Empty<AudioClip>();
        }

        public AudioClip PickNextBreathClip(BreathAudioState state)
        {
            EnsureInitialized();

            AudioClip[] clips = GetBreathClips(state);
            if (clips.Length == 0)
            {
                return breathLoopClip;
            }

            int idx = _variationSelector.SelectNextIndex("breath:" + state, clips.Length);
            return idx >= 0 ? clips[idx] : breathLoopClip;
        }

        public AudioClip PickNextVoiceClip(MouthVoiceBankType bank, VoiceEventKind kind)
        {
            EnsureInitialized();
            return GetBank(bank).PickNextClip(kind, _variationSelector, $"voice:{bank}:{kind}");
        }

        public bool PlayVoiceEvent(VoiceEventKind kind, bool isUnconscious)
        {
            EnsureInitialized();

            if (Application.isPlaying && !voiceSource.isPlaying)
            {
                _currentVoiceEvent = VoiceEventKind.None;
            }

            if (!_logic.TrySelectVoiceEvent(kind, _currentVoiceEvent, isUnconscious))
            {
                return false;
            }

            _currentVoiceEvent = kind;
            AudioClip clip = PickNextVoiceClip(CurrentRoutingState.ActiveVoiceBank, kind);
            if (clip != null)
            {
                voiceSource.clip = clip;
                voiceSource.Play();
            }

            return true;
        }

        public void PlayOneShotSfx(string sfxName, float volume = 1f, float pitch = 1f)
        {
            EnsureInitialized();

            if (string.IsNullOrEmpty(sfxName) || !_sfxLookup.TryGetValue(sfxName, out AudioClip clip) || clip == null)
            {
                return;
            }

            sfxSource.pitch = Mathf.Clamp(pitch, 0.5f, 2.0f);
            sfxSource.PlayOneShot(clip, Mathf.Clamp01(volume));
            LastOneShotSfxName = sfxName;
            OnOneShotSfxPlayed?.Invoke(sfxName);
        }

#if UNITY_EDITOR
        public void PopulateSerializedClipsFromEditor()
        {
            breathLoopClip = LoadClip("breath_loop");
            latexRubClip = LoadClip("latex_rub");
            zentaiRubClip = LoadClip("zentai_rub");
            vibeLoopClip = LoadClip("vibe_loop");

            var states = (BreathAudioState[])Enum.GetValues(typeof(BreathAudioState));
            breathStateBanks = new BreathStateBank[states.Length];
            for (int i = 0; i < states.Length; i++)
            {
                BreathAudioState state = states[i];
                breathStateBanks[i] = new BreathStateBank
                {
                    State = state,
                    Clips = LoadClipVariations(GetBreathClipPrefix(state), 3, breathLoopClip)
                };
            }

            AudioClip[] moanClear = LoadClipVariations("moan_clear", 3, LoadClip("moan_clear"));
            AudioClip[] moanGagged = LoadClipVariations("moan_gagged", 3, LoadClip("moan_gagged"));
            AudioClip[] moanOral = LoadClipVariations("moan_oral", 3, LoadClip("moan_oral"));
            AudioClip gagCoughSingle = LoadClip("gag_cough");
            AudioClip[] gagCough = LoadClipVariations("gag_cough", 3, gagCoughSingle);

            clearVoiceBank = new MouthVoiceBank();
            gaggedVoiceBank = new MouthVoiceBank();
            oralFilledVoiceBank = new MouthVoiceBank();
            PopulateBankDefaults(clearVoiceBank, moanClear, gagCough);
            PopulateBankDefaults(gaggedVoiceBank, moanGagged.Length > 0 ? moanGagged : moanClear, gagCough);
            PopulateBankDefaults(oralFilledVoiceBank, moanOral.Length > 0 ? moanOral : moanGagged, gagCough);

            var sfxList = new List<NamedSfxClip>();
            AddSerializedSfx(sfxList, "zipper", LoadClip("zipper"));
            AddSerializedSfx(sfxList, "wet_pull", LoadClip("wet_pull"));
            AddSerializedSfx(sfxList, "whip_hit", LoadClip("whip_hit"));
            AddSerializedSfx(sfxList, "chain_creak", LoadClip("chain_creak"));
            AddSerializedSfx(sfxList, "gag_cough", gagCoughSingle);
            AddSerializedSfx(sfxList, "valve", LoadClip("valve") ?? LoadClip("wet_pull"));
            namedSfxClips = sfxList.ToArray();

            EditorUtility.SetDirty(this);
        }

        private static void AddSerializedSfx(List<NamedSfxClip> list, string name, AudioClip clip)
        {
            if (clip != null)
            {
                list.Add(new NamedSfxClip { Name = name, Clip = clip });
            }
        }
#endif

        private void ApplyDsp(MaskDspParameters dsp)
        {
            ApplyChannelDsp(voiceLowPass, voiceReverb, dsp);
            ApplyChannelDsp(breathLowPass, breathReverb, dsp);
        }

        private static void ApplyChannelDsp(AudioLowPassFilter lpf, AudioReverbFilter reverb, MaskDspParameters dsp)
        {
            if (lpf != null)
            {
                lpf.cutoffFrequency = dsp.LowPassCutoffHz;
            }

            if (reverb != null)
            {
                reverb.reverbPreset = AudioReverbPreset.User;
                reverb.dryLevel = dsp.ReverbDryLevel;
                reverb.reverbLevel = dsp.ReverbLevel;
            }
        }

        private void UpdateBreathing(AudioRoutingState state, in PhysiologySnapshot phys)
        {
            if (state.BreathingAudioActive)
            {
                breathSource.pitch = state.BreathingRateMultiplier;
                breathSource.volume = Mathf.Clamp01(0.25f + 0.65f * (phys.BreathingIntensity / 100f)) * state.DspParameters.VolumeAttenuation;

                bool cycleWrapped = _hasLastBreathPhase && phys.BreathingPhaseRad < _lastBreathPhaseRad;
                _lastBreathPhaseRad = phys.BreathingPhaseRad;
                _hasLastBreathPhase = true;

                bool stateChanged = !_breathLoopActive || state.ActiveBreathState != _activeBreathState;
                bool clipFinished = Application.isPlaying && !breathSource.isPlaying;

                if (stateChanged || cycleWrapped || clipFinished)
                {
                    BreathAudioState targetBreathState = state.ActiveBreathState;
                    if (!stateChanged && _isRecovering && (cycleWrapped || clipFinished))
                    {
                        _isRecovering = false;
                        targetBreathState = AudioRoutingLogic.ResolveBreathAudioState(in phys, _currentVoiceEvent == VoiceEventKind.RecoveryGasp);
                    }

                    AudioClip nextClip = PickNextBreathClip(targetBreathState);
                    _activeBreathState = targetBreathState;
                    if (nextClip != null)
                    {
                        breathSource.clip = nextClip;
                        breathSource.Play();
                    }
                    _breathLoopActive = true;
                }
            }
            else
            {
                breathSource.volume = 0f;
                if (_breathLoopActive || breathSource.isPlaying)
                {
                    breathSource.Stop();
                }
                _breathLoopActive = false;
                _hasLastBreathPhase = false;
            }
        }

        private void UpdateRubLoop(AudioRoutingState state)
        {
            AudioClip targetClip = state.ActiveRubMaterial == SuitMaterialType.Zentai || state.ActiveRubMaterial == SuitMaterialType.Mesh
                ? zentaiRubClip
                : latexRubClip;

            if (rubSource.clip != targetClip)
            {
                rubSource.clip = targetClip;
                if (_rubLoopActive && targetClip != null)
                {
                    rubSource.Play();
                }
            }

            rubSource.volume = state.RubVolume;
            rubSource.pitch = state.RubPitch;

            if (state.RubVolume > 0.001f)
            {
                if (!_rubLoopActive && rubSource.clip != null)
                {
                    rubSource.Play();
                }
                _rubLoopActive = true;
            }
            else
            {
                if (_rubLoopActive || rubSource.isPlaying)
                {
                    rubSource.Stop();
                }
                _rubLoopActive = false;
            }
        }

        private void UpdateVibeLoop(float vibeIntensity, bool vibeUnderSuit)
        {
            float clamped = Mathf.Clamp01(vibeIntensity);
            if (clamped > 0.001f)
            {
                if (vibeSource.clip == null && vibeLoopClip != null)
                {
                    vibeSource.clip = vibeLoopClip;
                }

                vibeSource.volume = clamped * (vibeUnderSuit ? 0.55f : 0.9f);
                vibeSource.pitch = Mathf.Lerp(0.85f, 1.35f, clamped);
                if (!_vibeLoopActive && vibeSource.clip != null)
                {
                    vibeSource.Play();
                }
                _vibeLoopActive = true;
            }
            else
            {
                vibeSource.volume = 0f;
                if (_vibeLoopActive || vibeSource.isPlaying)
                {
                    vibeSource.Stop();
                }
                _vibeLoopActive = false;
            }
        }

        private MouthVoiceBank GetBank(MouthVoiceBankType bankType)
        {
            switch (bankType)
            {
                case MouthVoiceBankType.Gagged: return gaggedVoiceBank;
                case MouthVoiceBankType.OralFilled: return oralFilledVoiceBank;
                default: return clearVoiceBank;
            }
        }

        private void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            voiceSource = EnsureChannelSource(voiceSource, "VoiceChannel", loop: false);
            breathSource = EnsureChannelSource(breathSource, "BreathChannel", loop: false);
            rubSource = EnsureChannelSource(rubSource, "RubChannel", loop: true);
            sfxSource = EnsureChannelSource(sfxSource, "SfxChannel", loop: false);
            vibeSource = EnsureChannelSource(vibeSource, "VibeChannel", loop: true);

            voiceLowPass = EnsureComponent(voiceSource.gameObject, voiceLowPass);
            voiceReverb = EnsureComponent(voiceSource.gameObject, voiceReverb);
            breathLowPass = EnsureComponent(breathSource.gameObject, breathLowPass);
            breathReverb = EnsureComponent(breathSource.gameObject, breathReverb);

            voiceLowPass.cutoffFrequency = 22000f;
            breathLowPass.cutoffFrequency = 22000f;
            voiceReverb.reverbPreset = AudioReverbPreset.User;
            breathReverb.reverbPreset = AudioReverbPreset.User;
            voiceReverb.reverbLevel = -10000f;
            breathReverb.reverbLevel = -10000f;

            LoadFallbackClips();
        }

        private AudioSource EnsureChannelSource(AudioSource existing, string childName, bool loop)
        {
            if (existing == null)
            {
                Transform child = transform.Find(childName);
                GameObject channelGo = child != null ? child.gameObject : new GameObject(childName);
                if (child == null)
                {
                    channelGo.transform.SetParent(transform, false);
                }

                existing = channelGo.GetComponent<AudioSource>();
                if (existing == null)
                {
                    existing = channelGo.AddComponent<AudioSource>();
                }
            }

            existing.playOnAwake = false;
            existing.loop = loop;
            return existing;
        }

        private static T EnsureComponent<T>(GameObject host, T existing) where T : Component
        {
            if (existing != null)
            {
                return existing;
            }

            T found = host.GetComponent<T>();
            return found != null ? found : host.AddComponent<T>();
        }

        private void LoadFallbackClips()
        {
            if (breathLoopClip == null) breathLoopClip = LoadClip("breath_loop");
            if (latexRubClip == null) latexRubClip = LoadClip("latex_rub");
            if (zentaiRubClip == null) zentaiRubClip = LoadClip("zentai_rub");
            if (vibeLoopClip == null) vibeLoopClip = LoadClip("vibe_loop");

            EnsureBreathStateBanksLoaded();

            AudioClip[] moanClear = LoadClipVariations("moan_clear", 3, LoadClip("moan_clear"));
            AudioClip[] moanGagged = LoadClipVariations("moan_gagged", 3, LoadClip("moan_gagged"));
            AudioClip[] moanOral = LoadClipVariations("moan_oral", 3, LoadClip("moan_oral"));
            AudioClip gagCoughSingle = LoadClip("gag_cough");
            AudioClip[] gagCough = LoadClipVariations("gag_cough", 3, gagCoughSingle);

            PopulateBankDefaults(clearVoiceBank, moanClear, gagCough);
            PopulateBankDefaults(gaggedVoiceBank, moanGagged.Length > 0 ? moanGagged : moanClear, gagCough);
            PopulateBankDefaults(oralFilledVoiceBank, moanOral.Length > 0 ? moanOral : moanGagged, gagCough);

            _sfxLookup.Clear();
            RegisterFallbackSfx("zipper", LoadClip("zipper"));
            RegisterFallbackSfx("wet_pull", LoadClip("wet_pull"));
            RegisterFallbackSfx("whip_hit", LoadClip("whip_hit"));
            RegisterFallbackSfx("chain_creak", LoadClip("chain_creak"));
            RegisterFallbackSfx("gag_cough", gagCoughSingle);
            RegisterFallbackSfx("valve", LoadClip("valve") ?? LoadClip("wet_pull"));

            if (namedSfxClips != null)
            {
                for (int i = 0; i < namedSfxClips.Length; i++)
                {
                    if (!string.IsNullOrEmpty(namedSfxClips[i].Name) && namedSfxClips[i].Clip != null)
                    {
                        _sfxLookup[namedSfxClips[i].Name] = namedSfxClips[i].Clip;
                    }
                }
            }
        }

        private void EnsureBreathStateBanksLoaded()
        {
            var states = (BreathAudioState[])Enum.GetValues(typeof(BreathAudioState));
            var map = new Dictionary<BreathAudioState, AudioClip[]>(states.Length);
            if (breathStateBanks != null)
            {
                for (int i = 0; i < breathStateBanks.Length; i++)
                {
                    if (breathStateBanks[i].Clips != null && breathStateBanks[i].Clips.Length > 0)
                    {
                        map[breathStateBanks[i].State] = breathStateBanks[i].Clips;
                    }
                }
            }

            var populated = new BreathStateBank[states.Length];
            for (int i = 0; i < states.Length; i++)
            {
                BreathAudioState state = states[i];
                if (!map.TryGetValue(state, out AudioClip[] clips) || clips == null || clips.Length == 0)
                {
                    clips = LoadClipVariations(GetBreathClipPrefix(state), 3, breathLoopClip);
                }
                populated[i] = new BreathStateBank { State = state, Clips = clips };
            }
            breathStateBanks = populated;
        }

        private static string GetBreathClipPrefix(BreathAudioState state)
        {
            switch (state)
            {
                case BreathAudioState.Aroused: return "breath_aroused";
                case BreathAudioState.Edge: return "breath_edge";
                case BreathAudioState.Gasping: return "breath_gasping";
                case BreathAudioState.Struggling: return "breath_struggling";
                case BreathAudioState.RecoveryGasp: return "breath_recovery";
                default: return "breath_calm";
            }
        }

        private static AudioClip[] LoadClipVariations(string baseName, int expectedCount, AudioClip fallback)
        {
            var list = new List<AudioClip>(expectedCount);
            for (int i = 0; i < expectedCount; i++)
            {
                AudioClip variant = LoadClip($"{baseName}_{i}");
                if (variant != null)
                {
                    list.Add(variant);
                }
            }

            if (list.Count == 0 && fallback != null)
            {
                list.Add(fallback);
            }

            return list.ToArray();
        }

        private void RegisterFallbackSfx(string name, AudioClip clip)
        {
            if (clip != null && !_sfxLookup.ContainsKey(name))
            {
                _sfxLookup[name] = clip;
            }
        }

        private static void PopulateBankDefaults(MouthVoiceBank bank, AudioClip[] primaryClips, AudioClip[] gagClips)
        {
            if (bank.Entries != null && bank.Entries.Length > 0)
            {
                return;
            }

            AudioClip[] primary = primaryClips ?? Array.Empty<AudioClip>();
            AudioClip[] gag = gagClips != null && gagClips.Length > 0 ? gagClips : primary;

            bank.Entries = new[]
            {
                new VoiceEventClipEntry { Kind = VoiceEventKind.IdleMoan, Clips = primary },
                new VoiceEventClipEntry { Kind = VoiceEventKind.StimulatedMoan, Clips = primary },
                new VoiceEventClipEntry { Kind = VoiceEventKind.AutonomousGag, Clips = gag },
                new VoiceEventClipEntry { Kind = VoiceEventKind.Begging, Clips = primary },
                new VoiceEventClipEntry { Kind = VoiceEventKind.InsertionGag, Clips = gag },
                new VoiceEventClipEntry { Kind = VoiceEventKind.ScreamImpact, Clips = primary },
                new VoiceEventClipEntry { Kind = VoiceEventKind.Climax, Clips = primary },
                new VoiceEventClipEntry { Kind = VoiceEventKind.RecoveryGasp, Clips = primary }
            };
        }

        private static AudioClip LoadClip(string clipName)
        {
#if UNITY_EDITOR
            AudioClip editorClip = AssetDatabase.LoadAssetAtPath<AudioClip>(PlaceholderAudioRoot + clipName + ".wav");
            if (editorClip != null)
            {
                return editorClip;
            }
#endif
            return Resources.Load<AudioClip>("Audio/" + clipName);
        }
    }
}
