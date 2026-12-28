using System.Collections.Generic;
using NUnit.Framework;
using UiNity;

public sealed class AudioSettingsTests
{
    private sealed class Backend : IAudioSettingsBackend
    {
        public bool SupportsMusic = true;
        public bool SupportsSoundEffects = true;
        public bool Configured = true;
        public AudioSettingsValues LastApplied;
        public int ApplyCount;
        bool IAudioSettingsBackend.SupportsMusic => SupportsMusic;
        bool IAudioSettingsBackend.SupportsSoundEffects => SupportsSoundEffects;
        public bool ValidateConfiguration(out string diagnostic)
        { diagnostic = Configured ? null : "missing test mixer"; return Configured; }
        public bool TryApply(AudioSettingsValues values, out string diagnostic)
        { LastApplied = values; ApplyCount++; diagnostic = null; return true; }
    }

    private sealed class Store : ISettingsStore
    {
        public PersistedSettings Values;
        public bool TryLoad(out PersistedSettings settings, out string diagnostic)
        { settings = Values; diagnostic = null; return true; }
        public bool TrySave(PersistedSettings settings, out string diagnostic)
        { Values = settings; diagnostic = null; return true; }
    }

    [Test]
    public void RegistersFourTypedAudioPreferencesWithValidatedRanges()
    {
        var registry = new SettingsRegistry();
        var result = AudioSettingsModule.TryRegister(registry, new Backend(), new AudioSettingsConfiguration(), out var diagnostic);
        Assert.That(result, Is.True, diagnostic);
        Assert.That(registry.Definitions.Count, Is.EqualTo(4));
        Assert.That(registry.TryGet(AudioSettingsModule.MasterVolumeId, out var master), Is.True);
        Assert.That(master.Type, Is.EqualTo(SettingValueType.Number));
        Assert.That(master.Minimum, Is.Zero); Assert.That(master.Maximum, Is.EqualTo(100));
        Assert.That(registry.TryGet(AudioSettingsModule.MusicVolumeId, out var music), Is.True);
        Assert.That(music.DefaultValue.Number, Is.EqualTo(100));
        Assert.That(registry.TryGet(AudioSettingsModule.SoundEffectsVolumeId, out var effects), Is.True);
        Assert.That(effects.DefaultValue.Number, Is.EqualTo(100));
        Assert.That(registry.TryGet(AudioSettingsModule.MasterMuteId, out var mute), Is.True);
        Assert.That(mute.Type, Is.EqualTo(SettingValueType.Boolean));
        Assert.That(mute.DefaultValue.Boolean, Is.False);
    }

    [Test]
    public void RejectsInvalidConfigurationAndUnavailableBackendClearly()
    {
        var registry = new SettingsRegistry();
        var invalid = new AudioSettingsConfiguration { masterDefault = 101 };
        Assert.That(AudioSettingsModule.TryRegister(registry, new Backend(), invalid, out var invalidDiagnostic), Is.False);
        Assert.That(invalidDiagnostic, Does.Contain("0 and 100"));
        Assert.That(registry.Definitions, Is.Empty);
        Assert.That(AudioSettingsModule.TryRegister(registry, null, new AudioSettingsConfiguration(), out var missing), Is.False);
        Assert.That(missing, Does.Contain("no IAudioSettingsBackend"));
        var unavailable = new Backend { Configured = false };
        Assert.That(AudioSettingsModule.TryRegister(registry, unavailable, new AudioSettingsConfiguration(), out var unavailableDiagnostic), Is.False);
        Assert.That(unavailableDiagnostic, Does.Contain("missing test mixer"));
    }

    [Test]
    public void OmitsUnsupportedChannelsWithAnActionableDiagnostic()
    {
        var registry = new SettingsRegistry();
        var backend = new Backend { SupportsMusic = false, SupportsSoundEffects = false };
        Assert.That(AudioSettingsModule.TryRegister(registry, backend, new AudioSettingsConfiguration(), out var diagnostic), Is.True);
        Assert.That(registry.TryGet(AudioSettingsModule.MusicVolumeId, out _), Is.False);
        Assert.That(registry.TryGet(AudioSettingsModule.SoundEffectsVolumeId, out _), Is.False);
        Assert.That(diagnostic, Does.Contain("Music Volume omitted"));
        Assert.That(diagnostic, Does.Contain("Sound Effects Volume omitted"));
    }

    [Test]
    public void MapsPercentagesToBoundedDecibelsIncludingSilence()
    {
        Assert.That(AudioSettingsModule.PercentToDecibels(100), Is.EqualTo(0).Within(0.001f));
        Assert.That(AudioSettingsModule.PercentToDecibels(50), Is.EqualTo(-6.0206f).Within(0.01f));
        Assert.That(AudioSettingsModule.PercentToDecibels(0), Is.EqualTo(-80));
        Assert.That(AudioSettingsModule.PercentToDecibels(-20), Is.EqualTo(-80));
        Assert.That(AudioSettingsModule.PercentToDecibels(120), Is.EqualTo(0).Within(0.001f));
    }

    [Test]
    public void MasterMutePreservesIndependentChannelValuesAndEffectiveComposition()
    {
        var values = new AudioSettingsValues(50, 20, 75, false);
        Assert.That(values.MasterGain, Is.EqualTo(0.5f));
        Assert.That(values.EffectiveMusicGain, Is.EqualTo(0.1f));
        Assert.That(values.EffectiveSoundEffectsGain, Is.EqualTo(0.375f));
        var muted = new AudioSettingsValues(values.MasterPercent, values.MusicPercent, values.SoundEffectsPercent, true);
        Assert.That(muted.EffectiveMusicGain, Is.Zero);
        Assert.That(muted.EffectiveSoundEffectsGain, Is.Zero);
        Assert.That(muted.MusicPercent, Is.EqualTo(20));
        Assert.That(muted.SoundEffectsPercent, Is.EqualTo(75));
        Assert.That(new AudioSettingsValues(50, 20, 75, false).EffectiveMusicGain, Is.EqualTo(0.1f));
    }

    [Test]
    public void SettingsSessionPersistsFourAudioValuesAndBackendReceivesPreviewState()
    {
        var registry = new SettingsRegistry(); var backend = new Backend(); var store = new Store();
        Assert.That(AudioSettingsModule.TryRegister(registry, backend, new AudioSettingsConfiguration(), out var error), Is.True, error);
        var session = new SettingsSession(registry, store);
        session.TryStage(AudioSettingsModule.MasterVolumeId, SettingValue.FromNumber(50), out _);
        session.TryStage(AudioSettingsModule.MusicVolumeId, SettingValue.FromNumber(0), out _);
        session.TryStage(AudioSettingsModule.SoundEffectsVolumeId, SettingValue.FromNumber(75), out _);
        session.TryStage(AudioSettingsModule.MasterMuteId, SettingValue.FromBoolean(true), out _);
        Assert.That(AudioSettingsModule.TryApply(backend, session.StagedValues, out error), Is.True, error);
        Assert.That(backend.LastApplied.MasterMuted, Is.True);
        Assert.That(backend.LastApplied.MusicPercent, Is.Zero);
        Assert.That(backend.LastApplied.SoundEffectsPercent, Is.EqualTo(75));
        Assert.That(session.Apply(out error), Is.True, error);
        var resumed = new SettingsSession(registry, store);
        Assert.That(resumed.GetCommitted(AudioSettingsModule.MasterVolumeId).Number, Is.EqualTo(50));
        Assert.That(resumed.GetCommitted(AudioSettingsModule.MusicVolumeId).Number, Is.Zero);
        Assert.That(resumed.GetCommitted(AudioSettingsModule.SoundEffectsVolumeId).Number, Is.EqualTo(75));
        Assert.That(resumed.GetCommitted(AudioSettingsModule.MasterMuteId).Boolean, Is.True);
    }
}
