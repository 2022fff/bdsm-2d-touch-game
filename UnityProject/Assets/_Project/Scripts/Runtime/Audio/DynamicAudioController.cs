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
    public sealed class MouthVoiceBank
    {
        public VoiceEventClipEntry[] Entries;

        public AudioClip PickRandomClip(VoiceEventKind kind)
        {
            if (Entries == null)
            {
                return null;
            }

            for (int i = 0; i < Entries.Length; i++)
            {
                if (Entries[i].Kind != kind)
                {
                    continue;
                }

                var clips = Entries[i].Clips;
                if (clips == null || clips.Length == 0)
                {
                    return null;
                }

                return clips[UnityEngine.Random.Range(0, clips.Length)];
            }

            return null;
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

        [Header("Loop & SFX Clips")]
        [SerializeField] private AudioClip breathLoopClip;
        [SerializeField] private AudioClip latexRubClip;
        [SerializeField] private AudioClip zentaiRubClip;
        [SerializeField] private AudioClip vibeLoopClip;
        [SerializeField] private NamedSfxClip[] namedSfxClips;

        private readonly AudioRoutingLogic _logic = new AudioRoutingLogic();
        private readonly Dictionary<string, AudioClip> _sfxLookup = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);

        private bool _initialized;
        private bool _breathLoopActive;
        private bool _rubLoopActive;
        private bool _vibeLoopActive;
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

        private void Awake()
        {
            EnsureInitialized();
        }

        public void SyncRouting(in PhysiologySnapshot phys, MaskSystemController mask, EquipmentStateManager equip)
        {
            EnsureInitialized();

            AudioRoutingState state = _logic.Resolve(in phys, mask, equip, cursorRubSpeed: 0f);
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
            bool vibeUnderSuit)
        {
            EnsureInitialized();

            AudioRoutingState state = _logic.Resolve(in phys, mask, equip, cursorRubSpeed);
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
            MouthVoiceBank bank = GetBank(CurrentRoutingState.ActiveVoiceBank);
            AudioClip clip = bank.PickRandomClip(kind);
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
        }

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
                if (breathSource.clip == null && breathLoopClip != null)
                {
                    breathSource.clip = breathLoopClip;
                }

                if (!_breathLoopActive)
                {
                    if (breathSource.clip != null)
                    {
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
            breathSource = EnsureChannelSource(breathSource, "BreathChannel", loop: true);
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

            AudioClip moanClear = LoadClip("moan_clear");
            AudioClip moanGagged = LoadClip("moan_gagged");
            AudioClip moanOral = LoadClip("moan_oral");
            AudioClip gagCough = LoadClip("gag_cough");

            PopulateBankDefaults(clearVoiceBank, moanClear, gagCough);
            PopulateBankDefaults(gaggedVoiceBank, moanGagged != null ? moanGagged : moanClear, gagCough);
            PopulateBankDefaults(oralFilledVoiceBank, moanOral != null ? moanOral : moanGagged, gagCough);

            _sfxLookup.Clear();
            RegisterFallbackSfx("zipper", LoadClip("zipper"));
            RegisterFallbackSfx("wet_pull", LoadClip("wet_pull"));
            RegisterFallbackSfx("whip_hit", LoadClip("whip_hit"));
            RegisterFallbackSfx("chain_creak", LoadClip("chain_creak"));
            RegisterFallbackSfx("gag_cough", gagCough);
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

        private void RegisterFallbackSfx(string name, AudioClip clip)
        {
            if (clip != null && !_sfxLookup.ContainsKey(name))
            {
                _sfxLookup[name] = clip;
            }
        }

        private static void PopulateBankDefaults(MouthVoiceBank bank, AudioClip primaryClip, AudioClip gagClip)
        {
            if (bank.Entries != null && bank.Entries.Length > 0)
            {
                return;
            }

            AudioClip[] primary = primaryClip != null ? new[] { primaryClip } : Array.Empty<AudioClip>();
            AudioClip[] gag = gagClip != null ? new[] { gagClip } : primary;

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
