using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UiNity;
using UnityEngine;

public sealed class SettingsFoundationTests
{
    private sealed class MemoryStore : ISettingsStore
    {
        public PersistedSettings Data;
        public bool FailSave;
        public bool TryLoad(out PersistedSettings settings, out string diagnostic) { settings = Data; diagnostic = null; return true; }
        public bool TrySave(PersistedSettings settings, out string diagnostic)
        { diagnostic = FailSave ? "write failed" : null; if (FailSave) return false; Data = JsonUtility.FromJson<PersistedSettings>(JsonUtility.ToJson(settings)); return true; }
    }

    private static SettingsRegistry CreateRegistry()
    {
        var registry = new SettingsRegistry();
        registry.Register(SettingDefinition.Boolean("audio.music", "Music", true, "Audio"));
        registry.Register(SettingDefinition.Number("game.speed", "Speed", 3f, 1f, 8f, 0.5f, "Gameplay"));
        registry.Register(SettingDefinition.Choice("game.color", "Color", "Amber", new[] { "Amber", "Azure" }, "Gameplay"));
        registry.Register(SettingDefinition.ReadOnly("app.version", "Version", "1.0", "Info"));
        return registry;
    }

    [Test] public void RegistersTypedDefinitionsAndRejectsDuplicateIds()
    {
        var registry = CreateRegistry();
        Assert.That(registry.Definitions.Count, Is.EqualTo(4));
        Assert.Throws<ArgumentException>(() => registry.Register(SettingDefinition.Boolean("game.speed", "Duplicate", false, "Gameplay")));
    }

    [Test] public void RejectsInvalidDefinitionDefaultsAndConstraints()
    {
        Assert.Throws<ArgumentException>(() => new SettingsRegistry().Register(SettingDefinition.Number("bad", "Bad", 9, 0, 5, 1, "General")));
        Assert.Throws<ArgumentException>(() => new SettingsRegistry().Register(SettingDefinition.Choice("bad", "Bad", "Missing", new[] { "A" }, "General")));
        Assert.Throws<ArgumentException>(() => new SettingsRegistry().Register(SettingDefinition.Number("bad", "Bad", 1, 4, 2, 1, "General")));
    }

    [Test] public void ResolvesDefaultsAndValidatesTypedValuesRangesIncrementsAndChoices()
    {
        var session = new SettingsSession(CreateRegistry(), new MemoryStore());
        Assert.That(session.GetCommitted("game.speed").Number, Is.EqualTo(3));
        Assert.That(session.TryStage("game.speed", SettingValue.FromNumber(3.2f), out var incrementError), Is.False);
        Assert.That(incrementError, Does.Contain("increments"));
        Assert.That(session.TryStage("game.speed", SettingValue.FromNumber(9), out var rangeError), Is.False);
        Assert.That(rangeError, Does.Contain("between"));
        Assert.That(session.TryStage("game.speed", SettingValue.FromBoolean(true), out var typeError), Is.False);
        Assert.That(typeError, Does.Contain("expects Number"));
        Assert.That(session.TryStage("game.color", SettingValue.FromChoice("Violet"), out _), Is.False);
        Assert.That(session.TryStage("app.version", SettingValue.FromReadOnly("2"), out _), Is.False);
    }

    [Test] public void CancelDiscardsStagedValuesAndRestoreDefaultsRemainsUncommitted()
    {
        var store = new MemoryStore(); var session = new SettingsSession(CreateRegistry(), store);
        Assert.That(session.TryStage("game.speed", SettingValue.FromNumber(5), out _), Is.True);
        session.Cancel();
        Assert.That(session.GetStaged("game.speed").Number, Is.EqualTo(3));
        session.TryStage("game.speed", SettingValue.FromNumber(5), out _);
        Assert.That(session.Apply(out _), Is.True);
        session.TryStage("game.speed", SettingValue.FromNumber(7), out _);
        var saveBeforeDefaults = JsonUtility.ToJson(store.Data);
        session.RestoreDefaults();
        Assert.That(session.GetStaged("game.speed").Number, Is.EqualTo(3));
        Assert.That(session.GetCommitted("game.speed").Number, Is.EqualTo(5));
        Assert.That(JsonUtility.ToJson(store.Data), Is.EqualTo(saveBeforeDefaults));
        Assert.That(session.Apply(out _), Is.True);
        Assert.That(session.GetCommitted("game.speed").Number, Is.EqualTo(3));
    }

    [Test] public void ApplyCommitsNotifiesAndWritesDeterministicallyByIdentifier()
    {
        var store = new MemoryStore(); var session = new SettingsSession(CreateRegistry(), store); var notifications = 0;
        session.Committed += _ => notifications++;
        session.TryStage("game.color", SettingValue.FromChoice("Azure"), out _);
        session.TryStage("game.speed", SettingValue.FromNumber(4.5f), out _);
        Assert.That(session.Apply(out var error), Is.True, error);
        Assert.That(notifications, Is.EqualTo(1));
        Assert.That(store.Data.schemaVersion, Is.EqualTo(SettingsSession.CurrentSchemaVersion));
        Assert.That(store.Data.values.Select(value => value.id), Is.EqualTo(new[] { "audio.music", "game.color", "game.speed" }));
        var jsonOne = JsonUtility.ToJson(store.Data);
        var second = new SettingsSession(CreateRegistry(), store);
        Assert.That(JsonUtility.ToJson(store.Data), Is.EqualTo(jsonOne));
        Assert.That(second.GetCommitted("game.color").String, Is.EqualTo("Azure"));
    }

    [Test] public void FailedPersistenceLeavesCommittedValuesUntouched()
    {
        var store = new MemoryStore { FailSave = true }; var session = new SettingsSession(CreateRegistry(), store);
        session.TryStage("game.speed", SettingValue.FromNumber(4), out _);
        Assert.That(session.Apply(out var error), Is.False);
        Assert.That(error, Is.EqualTo("write failed"));
        Assert.That(session.GetCommitted("game.speed").Number, Is.EqualTo(3));
    }

    [Test] public void UnsupportedSchemaAndMalformedPayloadRecoverToDefaults()
    {
        var registry = CreateRegistry();
        var store = new MemoryStore { Data = new PersistedSettings { schemaVersion = 99 } };
        var session = new SettingsSession(registry, store);
        Assert.That(session.GetCommitted("game.speed").Number, Is.EqualTo(3));
        var serialized = new PersistedSettings { schemaVersion = SettingsSession.CurrentSchemaVersion,
            values = new List<PersistedSettingEntry> { new PersistedSettingEntry { id = "game.speed", value = SettingValue.FromNumber(99) }, new PersistedSettingEntry { id = "removed.setting", value = SettingValue.FromBoolean(true) } } };
        store.Data = JsonUtility.FromJson<PersistedSettings>(JsonUtility.ToJson(serialized));
        session = new SettingsSession(registry, store);
        Assert.That(session.GetCommitted("game.speed").Number, Is.EqualTo(3));
    }

    [Test] public void PlayerPrefsStoreIgnoresMalformedJsonAndVersionMismatch()
    {
        var key = "uiNity.settings.test." + Guid.NewGuid().ToString("N");
        var store = new PlayerPrefsSettingsStore(key);
        // Store adds its own prefix; write to that exact isolated key.
        PlayerPrefs.SetString("uiNity.settings." + key, "{broken");
        Assert.That(store.TryLoad(out var malformed, out var malformedDiagnostic), Is.True);
        Assert.That(malformed, Is.Null); Assert.That(malformedDiagnostic, Does.Contain("malformed"));
        PlayerPrefs.SetString("uiNity.settings." + key, "{\"schemaVersion\":99,\"values\":[]}");
        store.TryLoad(out var future, out var versionDiagnostic);
        Assert.That(future, Is.Null); Assert.That(versionDiagnostic, Does.Contain("unsupported"));
        PlayerPrefs.DeleteKey("uiNity.settings." + key); PlayerPrefs.Save();
    }

    [Test] public void PlayerPrefsPersistenceSurvivesStoreAndSessionRecreation()
    {
        var namespaceKey = "test.persistence." + Guid.NewGuid().ToString("N");
        var prefsKey = "uiNity.settings." + namespaceKey;
        try
        {
            var registry = CreateRegistry();
            var first = new SettingsSession(registry, new PlayerPrefsSettingsStore(namespaceKey));
            first.TryStage("audio.music", SettingValue.FromBoolean(false), out _);
            first.TryStage("game.speed", SettingValue.FromNumber(6f), out _);
            Assert.That(first.Apply(out var error), Is.True, error);
            var relaunched = new SettingsSession(registry, new PlayerPrefsSettingsStore(namespaceKey));
            Assert.That(relaunched.GetCommitted("audio.music").Boolean, Is.False);
            Assert.That(relaunched.GetCommitted("game.speed").Number, Is.EqualTo(6f));
            Assert.That(relaunched.GetCommitted("app.version").String, Is.EqualTo("1.0"));
        }
        finally { PlayerPrefs.DeleteKey(prefsKey); PlayerPrefs.Save(); }
    }
}
