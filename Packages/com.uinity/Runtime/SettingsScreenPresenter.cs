using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace UiNity
{
    /// <summary>Builds setting rows from typed game definitions and binds them to one edit session.</summary>
    public static class SettingsScreenPresenter
    {
        public static void Bind(VisualElement root, SettingsSession session, ISettingsAdapter adapter, Action cancel)
        {
            if (root == null || session == null || adapter == null) return;
            var host = root.Q<VisualElement>("settings-categories");
            var status = root.Q<Label>("settings-status");
            var applyButton = root.Q<Button>("settings-apply");
            var cancelButton = root.Q<Button>("settings-cancel");
            var backButton = root.Q<Button>("back");
            var defaultsButton = root.Q<Button>("settings-defaults");
            var previewAdapter = adapter as ISettingsPreviewAdapter;
            var applying = false;
            var previewValid = true;
            if (host == null || applyButton == null || cancelButton == null || defaultsButton == null)
            { Debug.LogError("Settings UXML must define settings-categories, settings-apply, settings-cancel, and settings-defaults."); return; }

            host.Clear();
            var version = root.Q<Label>("settings-version");
            if (version != null) version.text = adapter.ApplicationVersion ?? string.Empty;
            foreach (var group in adapter.Settings.Definitions.GroupBy(definition => definition.Category))
            {
                var category = new VisualElement { name = "settings-category-" + SafeName(group.Key) };
                category.AddToClassList("settings-category");
                var definitions = group.ToArray();
                if (group.Key == "Display")
                    definitions = definitions.OrderBy(definition => definition.Id == DisplaySettingsModule.ResolutionId ? 0
                        : definition.Id == DisplaySettingsModule.ModeId ? 1
                        : definition.Id == DisplaySettingsModule.VSyncId ? 2 : 3).ToArray();
                var categoryHeader = new VisualElement(); categoryHeader.AddToClassList("settings-category-header");
                var categoryTitle = new Label(group.Key); categoryTitle.AddToClassList("settings-category-title"); categoryHeader.Add(categoryTitle);
                var audioIds = definitions.Where(AudioSettingsModule.IsAudioDefinition).Select(definition => definition.Id).ToArray();
                if (audioIds.Length > 0)
                {
                    var audioDefaultsButton = new Button { name = "settings-audio-defaults", text = "Restore Audio Defaults" };
                    audioDefaultsButton.AddToClassList("settings-category-restore");
                    audioDefaultsButton.clicked += () =>
                    {
                        session.RestoreDefaults(audioIds);
                        previewValid = Preview(previewAdapter, session, status);
                        if (previewValid) SetStatus(status, "Audio defaults staged. Apply to commit, or Cancel to discard.", false);
                        UpdateDirty(session, status, applyButton);
                    };
                    categoryHeader.Add(audioDefaultsButton);
                }
                var displayIds = definitions.Where(DisplaySettingsModule.IsDisplayDefinition).Select(definition => definition.Id).ToArray();
                if (displayIds.Length > 0 && adapter is IDisplaySettingsAdapter displayAdapter)
                {
                    var displayDefaultsButton = new Button { name = "settings-display-defaults", text = "Restore Display Defaults" };
                    displayDefaultsButton.AddToClassList("settings-category-restore");
                    displayDefaultsButton.clicked += () =>
                    {
                        var defaults = displayAdapter.SafeDefaults;
                        var values = new Dictionary<string, SettingValue>();
                        if (adapter.Settings.TryGet(DisplaySettingsModule.ResolutionId, out _)) values[DisplaySettingsModule.ResolutionId] = SettingValue.FromChoice(defaults.Resolution.Label);
                        if (adapter.Settings.TryGet(DisplaySettingsModule.ModeId, out _)) values[DisplaySettingsModule.ModeId] = SettingValue.FromChoice(DisplaySettingsModule.ModeLabel(defaults.Mode));
                        values[DisplaySettingsModule.VSyncId] = SettingValue.FromBoolean(defaults.VSync);
                        values[DisplaySettingsModule.FrameRateId] = SettingValue.FromChoice(DisplaySettingsModule.FrameRateLabel(defaults.FrameRateLimit));
                        session.RestoreDefaults(displayIds);
                        foreach (var value in values) session.TryStage(value.Key, value.Value, out _);
                        SetStatus(status, "Display defaults staged. Apply to confirm, or Cancel to discard.", false);
                        UpdateDirty(session, status, applyButton);
                    };
                    categoryHeader.Add(displayDefaultsButton);
                }
                category.Add(categoryHeader);
                foreach (var definition in definitions)
                {
                    var row = new VisualElement { name = "setting-row-" + definition.Id };
                    row.AddToClassList("setting-row");
                    var heading = new VisualElement(); heading.AddToClassList("setting-heading");
                    var settingLabel = new Label(definition.Label); settingLabel.AddToClassList("setting-label"); heading.Add(settingLabel);
                    if (!string.IsNullOrWhiteSpace(definition.Description))
                    { var description = new Label(definition.Description); description.AddToClassList("setting-description"); heading.Add(description); }
                    row.Add(heading);
                    var value = session.GetStaged(definition.Id);
                    switch (definition.Type)
                    {
                        case SettingValueType.Boolean:
                        {
                            var toggle = new Toggle { name = "setting-" + definition.Id, value = value.Boolean };
                            toggle.AddToClassList("setting-toggle");
                            toggle.RegisterValueChangedCallback(evt => Stage(session, definition, SettingValue.FromBoolean(evt.newValue), status));
                            row.Add(toggle); break;
                        }
                        case SettingValueType.Number:
                        {
                            var slider = new Slider(definition.Minimum, definition.Maximum)
                            { name = "setting-" + definition.Id, value = value.Number, pageSize = definition.Increment };
                            slider.AddToClassList("setting-slider");
                            var valueLabel = new Label(value.ToString()) { name = "setting-value-" + definition.Id }; valueLabel.AddToClassList("setting-number-value");
                            slider.RegisterValueChangedCallback(evt =>
                            {
                                var adjusted = definition.Increment > 0
                                    ? Mathf.Clamp(definition.Minimum + Mathf.Round((evt.newValue - definition.Minimum) / definition.Increment) * definition.Increment, definition.Minimum, definition.Maximum)
                                    : evt.newValue;
                                valueLabel.text = SettingValue.FromNumber(adjusted).ToString();
                                if (!Mathf.Approximately(adjusted, evt.newValue)) slider.SetValueWithoutNotify(adjusted);
                                Stage(session, definition, SettingValue.FromNumber(adjusted), status);
                            });
                            row.Add(slider); row.Add(valueLabel); break;
                        }
                        case SettingValueType.Choice:
                        {
                            var dropdown = new DropdownField(string.Empty, definition.Choices.ToList(), definition.Choices.ToList().IndexOf(value.String))
                            { name = "setting-" + definition.Id };
                            dropdown.AddToClassList("setting-dropdown");
                            dropdown.RegisterValueChangedCallback(evt => Stage(session, definition, SettingValue.FromChoice(evt.newValue), status));
                            row.Add(dropdown); break;
                        }
                        case SettingValueType.ReadOnly:
                            var readOnly = new Label(value.String) { name = "setting-" + definition.Id }; readOnly.AddToClassList("setting-readonly"); row.Add(readOnly);
                            break;
                    }
                    category.Add(row);
                }
                host.Add(category);
            }

            defaultsButton.clicked += () =>
            {
                session.RestoreDefaults();
                if (previewValid) SetStatus(status, "Defaults staged. Apply to commit, or Cancel to discard.", false);
                UpdateDirty(session, status, applyButton);
            };
            applyButton.clicked += () =>
            {
                var display = adapter as IDisplayTransactionAdapter;
                if (display != null && HasDisplaySettings(session))
                {
                    ApplyWithDisplayConfirmation(root, session, adapter, display, status, applyButton);
                    return;
                }
                applying = true;
                try
                {
                    if (!session.Apply(out var error)) { SetStatus(status, error, true); return; }
                    try { adapter.ApplyCommittedValues(session.CommittedValues); SetStatus(status, "Settings applied.", false); }
                    catch (Exception exception) { SetStatus(status, "Settings were saved, but the game could not apply them: " + exception.Message, true); }
                }
                finally { applying = false; }
                UpdateDirty(session, status, applyButton);
            };
            Action safeCancel = () =>
            {
                if (DisplaySettingsConfirmation.IsOpen(root)) DisplaySettingsConfirmation.Cancel(root);
                session.Cancel();
                cancel?.Invoke();
            };
            cancelButton.clicked += safeCancel;
            if (backButton != null) backButton.clicked += safeCancel;
            session.StagedChanged += () =>
            {
                UpdateStagedControls(root, session, adapter.Settings.Definitions);
                UpdateDirty(session, status, applyButton);
                if (!applying && previewAdapter != null)
                    previewValid = Preview(previewAdapter, session, status);
            };
            UpdateDirty(session, status, applyButton);
            if (!string.IsNullOrEmpty(session.LoadDiagnostic)) SetStatus(status, session.LoadDiagnostic, false);
        }

        private static void Stage(SettingsSession session, SettingDefinition definition, SettingValue value, Label status)
        {
            if (!session.TryStage(definition.Id, value, out var error)) SetStatus(status, error, true);
            else if (status != null) { status.EnableInClassList("error", false); status.text = session.HasChanges ? "Unsaved changes" : string.Empty; }
        }
        private static void UpdateDirty(SettingsSession session, Label status, Button apply)
        {
            if (status != null && (status.text.Length == 0 || status.text == "Unsaved changes"))
                status.text = session.HasChanges ? "Unsaved changes" : string.Empty;
            if (apply != null) apply.SetEnabled(session.HasChanges);
        }
        private static void UpdateStagedControls(VisualElement root, SettingsSession session, System.Collections.Generic.IEnumerable<SettingDefinition> definitions)
        {
            foreach (var definition in definitions)
            {
                var value = session.GetStaged(definition.Id);
                if (definition.Type == SettingValueType.Boolean) root.Q<Toggle>("setting-" + definition.Id)?.SetValueWithoutNotify(value.Boolean);
                else if (definition.Type == SettingValueType.Number)
                {
                    root.Q<Slider>("setting-" + definition.Id)?.SetValueWithoutNotify(value.Number);
                    var label = root.Q<Label>("setting-value-" + definition.Id); if (label != null) label.text = value.ToString();
                }
                else if (definition.Type == SettingValueType.Choice) root.Q<DropdownField>("setting-" + definition.Id)?.SetValueWithoutNotify(value.String);
            }
        }
        private static void SetStatus(Label status, string message, bool error)
        { if (status == null) return; status.text = message ?? string.Empty; status.EnableInClassList("error", error); }
        private static bool Preview(ISettingsPreviewAdapter previewAdapter, SettingsSession session, Label status)
        {
            var valid = previewAdapter.TryPreviewValues(session.StagedValues, out var diagnostic);
            if (!valid) SetStatus(status, "Audio preview failed: " + diagnostic, true);
            else if (status != null && status.ClassListContains("error"))
                SetStatus(status, session.HasChanges ? "Unsaved changes" : string.Empty, false);
            return valid;
        }
        private static bool HasDisplaySettings(SettingsSession session) =>
            session.StagedValues.ContainsKey(DisplaySettingsModule.VSyncId);

        private static void ApplyWithDisplayConfirmation(VisualElement root, SettingsSession session,
            ISettingsAdapter settingsAdapter, IDisplayTransactionAdapter display, Label status, Button applyButton)
        {
            var requested = DisplaySettingsModule.ReadValues(session.StagedValues, display);
            var previous = display.Effective;
            var disruptive = requested.Resolution.Width != previous.Resolution.Width
                || requested.Resolution.Height != previous.Resolution.Height || requested.Mode != previous.Mode;
            if (disruptive)
            {
                if (!display.TryBegin(requested, out var beginError)) { SetStatus(status, beginError, true); return; }
                SetStatus(status, "Applying display change…", false);
                root.schedule.Execute(() =>
                {
                    if (!display.MarkApplied(out var applyError))
                    {
                        session.Cancel(); SetStatus(status, applyError ?? "Display change failed and was reverted.", true);
                        UpdateDirty(session, status, applyButton); return;
                    }
                    DisplaySettingsConfirmation.Show(root, display, kept =>
                    {
                        if (!kept)
                        {
                            session.Cancel();
                            SetStatus(status, "Display change reverted. Other uncommitted settings were canceled.", false);
                            UpdateDirty(session, status, applyButton); return;
                        }
                        if (!session.Apply(out var saveError))
                        {
                            display.TryApply(display.Transaction.Previous, out _);
                            SetStatus(status, "Display change was confirmed but settings could not be saved: " + saveError, true);
                            UpdateDirty(session, status, applyButton); return;
                        }
                        try { settingsAdapter.ApplyCommittedValues(session.CommittedValues); SetStatus(status, "Display changes confirmed and settings applied.", false); }
                        catch (Exception exception) { SetStatus(status, "Settings were saved, but the game could not apply them: " + exception.Message, true); }
                        UpdateDirty(session, status, applyButton);
                    });
                }).StartingIn(250);
                return;
            }

            if (!display.TryApply(requested, out var error)) { SetStatus(status, error, true); return; }
            if (!session.Apply(out error)) { display.TryApply(previous, out _); SetStatus(status, error, true); return; }
            try { settingsAdapter.ApplyCommittedValues(session.CommittedValues); SetStatus(status, "Settings applied.", false); }
            catch (Exception exception) { SetStatus(status, "Settings were saved, but the game could not apply them: " + exception.Message, true); }
            UpdateDirty(session, status, applyButton);
        }
        private static string SafeName(string value) => System.Text.RegularExpressions.Regex.Replace(value ?? string.Empty, "[^A-Za-z0-9_-]", "-");
    }
}
