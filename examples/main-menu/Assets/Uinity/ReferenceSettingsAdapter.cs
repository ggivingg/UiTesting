using System.Collections.Generic;
using System;
using UiNity;
using UnityEngine;

/// <summary>Reference-only implementation of the public settings contracts.</summary>
public sealed class ReferenceSettingsAdapter : MonoBehaviour, ISettingsAdapter, ISettingsPreviewAdapter, IDisplayTransactionAdapter
{
    [SerializeField] private ReferenceGameplay gameplay;
    [SerializeField] private GameObject debugGrid;
    [SerializeField] private AudioMixerSettingsBackend audioBackend;
    [SerializeField] private TextAsset audioSettingsConfiguration;
    [SerializeField] private AudioSource musicSource;
    [SerializeField] private UnityDisplaySettingsAdapter displayBackend;
    [SerializeField] private string storageNamespace = "uinity.reference.settings";
    private SettingsRegistry registry;
    private ISettingsStore store;
    private AudioSettingsValues lastPreview;
    private bool hasAudioPreview;
    public SettingsRegistry Settings { get { EnsureInitialized(); return registry; } }
    public ISettingsStore Store { get { EnsureInitialized(); return store; } }
    public string ApplicationVersion => Application.version;
    public DisplayCapabilities Capabilities => displayBackend != null ? displayBackend.Capabilities : null;
    public DisplaySettingsValues Effective => displayBackend != null ? displayBackend.Effective : default;
    public DisplaySettingsValues SafeDefaults => displayBackend != null ? displayBackend.SafeDefaults : default;
    public DisplayTransaction Transaction => displayBackend != null ? displayBackend.Transaction : null;

    private void Start()
    {
        try
        {
            var session = new SettingsSession(Settings, Store);
            ApplyCommittedValues(session.CommittedValues);
            if (musicSource != null) musicSource.Play();
        }
        catch (Exception exception) { Debug.LogError("Unable to initialize reference audio settings: " + exception.Message, this); }
    }

    private void EnsureInitialized()
    {
        if (registry != null) return;
        registry = new SettingsRegistry();
        registry.Register(SettingDefinition.Boolean("reference.show-debug-grid", "Show Debug Grid", false, "Gameplay", "Show reference arena guides."));
        registry.Register(SettingDefinition.Number("reference.cube-movement-speed", "Cube Movement Speed", 3f, 1f, 8f, 0.5f, "Gameplay", "Movement speed in world units per second."));
        registry.Register(SettingDefinition.Choice("reference.cube-color", "Cube Color", "Amber", new[] { "Amber", "Azure", "Mint" }, "Gameplay", "Color of the reference player cube."));
        registry.Register(SettingDefinition.ReadOnly("application.version", "Application Version", Application.version, "Information", "Read-only build version."));
        var configuration = audioSettingsConfiguration != null
            ? JsonUtility.FromJson<AudioSettingsConfiguration>(audioSettingsConfiguration.text)
            : new AudioSettingsConfiguration();
        if (!AudioSettingsModule.TryRegister(registry, audioBackend, configuration, out var diagnostic))
            throw new InvalidOperationException(diagnostic);
        if (!string.IsNullOrWhiteSpace(diagnostic)) Debug.LogWarning(diagnostic, this);
        if (!DisplaySettingsModule.TryRegister(registry, displayBackend, out diagnostic))
            throw new InvalidOperationException(diagnostic);
        if (!string.IsNullOrWhiteSpace(diagnostic)) Debug.LogWarning(diagnostic, this);
        store = new PlayerPrefsSettingsStore(string.IsNullOrWhiteSpace(storageNamespace) ? "uinity.reference.settings" : storageNamespace);
    }

    public void ApplyCommittedValues(IReadOnlyDictionary<string, SettingValue> values)
    {
        if (values.TryGetValue("reference.show-debug-grid", out var grid) && debugGrid != null) debugGrid.SetActive(grid.Boolean);
        if (values.TryGetValue("reference.cube-movement-speed", out var speed)) gameplay?.SetMovementSpeed(speed.Number);
        if (values.TryGetValue("reference.cube-color", out var color)) gameplay?.SetCubeColor(color.String);
        if (!AudioSettingsModule.TryApply(audioBackend, values, out var diagnostic)) throw new InvalidOperationException(diagnostic);
        var displayValues = DisplaySettingsModule.ReadValues(values, this);
        if (displayBackend != null && !displayBackend.TryApply(displayValues, out diagnostic)) throw new InvalidOperationException(diagnostic);
        lastPreview = AudioSettingsValues.FromSettings(values);
        hasAudioPreview = true;
    }

    public bool TryPreviewValues(IReadOnlyDictionary<string, SettingValue> stagedValues, out string diagnostic)
    {
        var preview = AudioSettingsValues.FromSettings(stagedValues);
        if (hasAudioPreview && preview.Equals(lastPreview)) { diagnostic = null; return true; }
        var result = AudioSettingsModule.TryApply(audioBackend, stagedValues, out diagnostic);
        if (result) { lastPreview = preview; hasAudioPreview = true; }
        return result;
    }

    public bool TryApply(DisplaySettingsValues requested, out string diagnostic) => displayBackend != null
        ? displayBackend.TryApply(requested, out diagnostic) : FailDisplay(out diagnostic);
    public bool TryBegin(DisplaySettingsValues requested, out string diagnostic) => displayBackend != null
        ? displayBackend.TryBegin(requested, out diagnostic) : FailDisplay(out diagnostic);
    public bool MarkApplied(out string diagnostic) => displayBackend != null
        ? displayBackend.MarkApplied(out diagnostic) : FailDisplay(out diagnostic);
    public bool Confirm(out string diagnostic) => displayBackend != null
        ? displayBackend.Confirm(out diagnostic) : FailDisplay(out diagnostic);
    public bool Revert(out string diagnostic) => displayBackend != null
        ? displayBackend.Revert(out diagnostic) : FailDisplay(out diagnostic);
    public void RecoverInterruptedChange() => displayBackend?.RecoverInterruptedChange();
    private static bool FailDisplay(out string diagnostic) { diagnostic = "Reference display adapter is missing."; return false; }
}
