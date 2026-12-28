using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace UiNity
{
    /// <summary>Versioned, generated defaults for the standard Audio Settings module.</summary>
    [Serializable]
    public sealed class AudioSettingsConfiguration
    {
        public int schemaVersion = 1;
        public string category = "Audio";
        public bool musicEnabled = true;
        public bool soundEffectsEnabled = true;
        [Range(0, 100)] public float masterDefault = 100f;
        [Range(0, 100)] public float musicDefault = 100f;
        [Range(0, 100)] public float soundEffectsDefault = 100f;
        public bool masterMutedDefault;

        public string Validate()
        {
            if (schemaVersion != 1) return $"Audio settings configuration schema {schemaVersion} is unsupported; expected 1.";
            if (string.IsNullOrWhiteSpace(category)) return "Audio settings require a non-empty category.";
            if (!InRange(masterDefault) || !InRange(musicDefault) || !InRange(soundEffectsDefault))
                return "Audio volume defaults must be between 0 and 100 percent.";
            return null;
        }
        private static bool InRange(float value) => !float.IsNaN(value) && !float.IsInfinity(value) && value >= 0f && value <= 100f;
    }

    /// <summary>Current preferences; channel values remain intact while master mute is enabled.</summary>
    public readonly struct AudioSettingsValues : IEquatable<AudioSettingsValues>
    {
        public readonly float MasterPercent;
        public readonly float MusicPercent;
        public readonly float SoundEffectsPercent;
        public readonly bool MasterMuted;
        public float MasterGain => MasterMuted ? 0f : MasterPercent / 100f;
        public float MusicGain => MusicPercent / 100f;
        public float SoundEffectsGain => SoundEffectsPercent / 100f;
        public float EffectiveMusicGain => MasterGain * MusicGain;
        public float EffectiveSoundEffectsGain => MasterGain * SoundEffectsGain;

        public AudioSettingsValues(float masterPercent, float musicPercent, float soundEffectsPercent, bool masterMuted)
        {
            MasterPercent = ClampPercent(masterPercent);
            MusicPercent = ClampPercent(musicPercent);
            SoundEffectsPercent = ClampPercent(soundEffectsPercent);
            MasterMuted = masterMuted;
        }

        private static float ClampPercent(float value) => float.IsNaN(value) || float.IsNegativeInfinity(value)
            ? 0f : float.IsPositiveInfinity(value) ? 100f : Mathf.Clamp(value, 0f, 100f);

        public bool Equals(AudioSettingsValues other) => MasterPercent.Equals(other.MasterPercent)
            && MusicPercent.Equals(other.MusicPercent) && SoundEffectsPercent.Equals(other.SoundEffectsPercent)
            && MasterMuted == other.MasterMuted;
        public override bool Equals(object obj) => obj is AudioSettingsValues other && Equals(other);
        public override int GetHashCode() => MasterPercent.GetHashCode() ^ MusicPercent.GetHashCode() ^ SoundEffectsPercent.GetHashCode() ^ MasterMuted.GetHashCode();

        public static AudioSettingsValues FromSettings(IReadOnlyDictionary<string, SettingValue> values)
        {
            float master = values.TryGetValue(AudioSettingsModule.MasterVolumeId, out var value) ? value.Number : 100f;
            float music = values.TryGetValue(AudioSettingsModule.MusicVolumeId, out value) ? value.Number : 100f;
            float effects = values.TryGetValue(AudioSettingsModule.SoundEffectsVolumeId, out value) ? value.Number : 100f;
            bool muted = values.TryGetValue(AudioSettingsModule.MasterMuteId, out value) && value.Boolean;
            return new AudioSettingsValues(master, music, effects, muted);
        }
    }

    /// <summary>Game-owned backend that maps audio preferences onto its own mixer or audio system.</summary>
    public interface IAudioSettingsBackend
    {
        bool SupportsMusic { get; }
        bool SupportsSoundEffects { get; }
        bool ValidateConfiguration(out string diagnostic);
        bool TryApply(AudioSettingsValues values, out string diagnostic);
    }

    public static class AudioSettingsModule
    {
        public const string MasterVolumeId = "audio.master-volume";
        public const string MusicVolumeId = "audio.music-volume";
        public const string SoundEffectsVolumeId = "audio.sfx-volume";
        public const string MasterMuteId = "audio.master-muted";

        public static bool IsAudioDefinition(SettingDefinition definition) =>
            definition != null && definition.Id.StartsWith("audio.", StringComparison.Ordinal);

        public static bool TryRegister(SettingsRegistry registry, IAudioSettingsBackend backend,
            AudioSettingsConfiguration configuration, out string diagnostic)
        {
            diagnostic = null;
            if (registry == null) { diagnostic = "Cannot register Audio settings without a SettingsRegistry."; return false; }
            if (backend == null) { diagnostic = "Audio settings are unavailable: no IAudioSettingsBackend was registered."; return false; }
            configuration ??= new AudioSettingsConfiguration();
            diagnostic = configuration.Validate();
            if (diagnostic != null) return false;
            if (!backend.ValidateConfiguration(out diagnostic))
            {
                diagnostic = "Audio settings backend is not ready: " + (diagnostic ?? "configuration validation failed.");
                return false;
            }

            var omitted = new List<string>();
            if (configuration.musicEnabled && !backend.SupportsMusic) omitted.Add("Music Volume omitted: the selected audio backend has no music channel.");
            if (configuration.soundEffectsEnabled && !backend.SupportsSoundEffects) omitted.Add("Sound Effects Volume omitted: the selected audio backend has no sound effects channel.");
            var requestedIds = new List<string> { MasterVolumeId, MasterMuteId };
            if (configuration.musicEnabled && backend.SupportsMusic) requestedIds.Add(MusicVolumeId);
            if (configuration.soundEffectsEnabled && backend.SupportsSoundEffects) requestedIds.Add(SoundEffectsVolumeId);
            foreach (var id in requestedIds)
                if (registry.TryGet(id, out _)) { diagnostic = $"Audio setting '{id}' is already registered."; return false; }
            try
            {
                registry.Register(SettingDefinition.Number(MasterVolumeId, "Master Volume", configuration.masterDefault,
                    0f, 100f, 1f, configuration.category, "Overall output level, as a percentage."));
                if (configuration.musicEnabled && backend.SupportsMusic)
                    registry.Register(SettingDefinition.Number(MusicVolumeId, "Music Volume", configuration.musicDefault,
                        0f, 100f, 1f, configuration.category, "Music output level, as a percentage."));
                if (configuration.soundEffectsEnabled && backend.SupportsSoundEffects)
                    registry.Register(SettingDefinition.Number(SoundEffectsVolumeId, "Sound Effects Volume", configuration.soundEffectsDefault,
                        0f, 100f, 1f, configuration.category, "Sound effect output level, as a percentage."));
                registry.Register(SettingDefinition.Boolean(MasterMuteId, "Master Mute", configuration.masterMutedDefault,
                    configuration.category, "Silence all audio without changing saved volume values."));
                diagnostic = string.Join(" ", omitted);
                return true;
            }
            catch (ArgumentException exception)
            {
                diagnostic = "Unable to register Audio settings: " + exception.Message;
                return false;
            }
        }

        public static float PercentToDecibels(float percent)
        {
            if (float.IsNaN(percent) || float.IsNegativeInfinity(percent)) percent = 0f;
            else if (float.IsPositiveInfinity(percent)) percent = 100f;
            var linear = Mathf.Clamp(percent, 0f, 100f) / 100f;
            return linear <= 0.0001f ? -80f : Mathf.Max(-80f, 20f * Mathf.Log10(linear));
        }

        public static bool TryApply(IAudioSettingsBackend backend, IReadOnlyDictionary<string, SettingValue> values, out string diagnostic)
        {
            if (backend == null) { diagnostic = "Audio settings backend is missing."; return false; }
            if (values == null) { diagnostic = "Audio settings values are missing."; return false; }
            return backend.TryApply(AudioSettingsValues.FromSettings(values), out diagnostic);
        }
    }

    /// <summary>AudioMixer backend with configurable exposed parameter names and short click-free ramps.</summary>
    public sealed class AudioMixerSettingsBackend : MonoBehaviour, IAudioSettingsBackend
    {
        [SerializeField] private AudioMixer mixer;
        [SerializeField] private string masterParameter = "MasterVolume";
        [SerializeField] private string musicParameter = "MusicVolume";
        [SerializeField] private string soundEffectsParameter = "SfxVolume";
        [SerializeField, Min(0f)] private float rampSeconds = 0.12f;
        private Coroutine activeRamp;
        private float currentMasterDb = -80f;
        private float currentMusicDb;
        private float currentSoundEffectsDb;
        private bool hasCurrentLevels;

        public AudioMixer Mixer => mixer;
        public bool SupportsMusic => !string.IsNullOrWhiteSpace(musicParameter);
        public bool SupportsSoundEffects => !string.IsNullOrWhiteSpace(soundEffectsParameter);

        public bool ValidateConfiguration(out string diagnostic)
        {
            diagnostic = null;
            if (mixer == null) { diagnostic = "Assign an AudioMixer asset."; return false; }
            if (!HasParameter(masterParameter, out currentMasterDb))
            { diagnostic = $"Required exposed master parameter '{masterParameter}' is missing."; return false; }
            if (SupportsMusic && !HasParameter(musicParameter, out currentMusicDb))
            { diagnostic = $"Configured music parameter '{musicParameter}' is missing or is not exposed."; return false; }
            if (SupportsSoundEffects && !HasParameter(soundEffectsParameter, out currentSoundEffectsDb))
            { diagnostic = $"Configured sound effects parameter '{soundEffectsParameter}' is missing or is not exposed."; return false; }
            hasCurrentLevels = true;
            return true;
        }

        public bool TryApply(AudioSettingsValues values, out string diagnostic)
        {
            if (!ValidateConfiguration(out diagnostic)) return false;
            var targetMaster = AudioSettingsModule.PercentToDecibels(values.MasterMuted ? 0f : values.MasterPercent);
            var targetMusic = AudioSettingsModule.PercentToDecibels(values.MusicPercent);
            var targetEffects = AudioSettingsModule.PercentToDecibels(values.SoundEffectsPercent);
            if (!hasCurrentLevels)
            {
                currentMasterDb = targetMaster;
                currentMusicDb = targetMusic;
                currentSoundEffectsDb = targetEffects;
                hasCurrentLevels = true;
            }
            if (activeRamp != null) StopCoroutine(activeRamp);
            if (!Application.isPlaying || rampSeconds <= 0f)
            {
                if (!SetLevels(targetMaster, targetMusic, targetEffects, out diagnostic)) return false;
                currentMasterDb = targetMaster; currentMusicDb = targetMusic; currentSoundEffectsDb = targetEffects;
                return true;
            }
            activeRamp = StartCoroutine(Ramp(targetMaster, targetMusic, targetEffects));
            diagnostic = null;
            return true;
        }

        public bool TryReadDecibels(out float masterDb, out float musicDb, out float soundEffectsDb, out string diagnostic)
        {
            masterDb = musicDb = soundEffectsDb = 0f;
            if (!ValidateConfiguration(out diagnostic)) return false;
            if (!mixer.GetFloat(masterParameter, out masterDb))
            { diagnostic = $"Could not read exposed mixer parameter '{masterParameter}'."; return false; }
            if (SupportsMusic && !mixer.GetFloat(musicParameter, out musicDb))
            { diagnostic = $"Could not read exposed mixer parameter '{musicParameter}'."; return false; }
            if (SupportsSoundEffects && !mixer.GetFloat(soundEffectsParameter, out soundEffectsDb))
            { diagnostic = $"Could not read exposed mixer parameter '{soundEffectsParameter}'."; return false; }
            diagnostic = null;
            return true;
        }

        private bool HasParameter(string parameter, out float value)
        {
            value = 0f;
            return !string.IsNullOrWhiteSpace(parameter) && mixer != null && mixer.GetFloat(parameter, out value);
        }

        private System.Collections.IEnumerator Ramp(float targetMaster, float targetMusic, float targetEffects)
        {
            var startMaster = currentMasterDb; var startMusic = currentMusicDb; var startEffects = currentSoundEffectsDb;
            var elapsed = 0f;
            while (elapsed < rampSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                var amount = Mathf.Clamp01(elapsed / rampSeconds);
                SetLevels(Mathf.Lerp(startMaster, targetMaster, amount), Mathf.Lerp(startMusic, targetMusic, amount),
                    Mathf.Lerp(startEffects, targetEffects, amount), out _);
                yield return null;
            }
            SetLevels(targetMaster, targetMusic, targetEffects, out _);
            currentMasterDb = targetMaster; currentMusicDb = targetMusic; currentSoundEffectsDb = targetEffects;
            activeRamp = null;
        }

        private bool SetLevels(float masterDb, float musicDb, float effectsDb, out string diagnostic)
        {
            if (!mixer.SetFloat(masterParameter, masterDb))
            { diagnostic = $"Could not set exposed mixer parameter '{masterParameter}'."; return false; }
            if (SupportsMusic && !mixer.SetFloat(musicParameter, musicDb))
            { diagnostic = $"Could not set exposed mixer parameter '{musicParameter}'."; return false; }
            if (SupportsSoundEffects && !mixer.SetFloat(soundEffectsParameter, effectsDb))
            { diagnostic = $"Could not set exposed mixer parameter '{soundEffectsParameter}'."; return false; }
            diagnostic = null;
            return true;
        }
    }
}
