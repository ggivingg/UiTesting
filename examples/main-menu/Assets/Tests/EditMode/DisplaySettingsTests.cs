using System.Collections.Generic;
using NUnit.Framework;
using UiNity;

public sealed class DisplaySettingsTests
{
    private sealed class Store : ISettingsStore
    {
        public PersistedSettings Values;
        public bool TryLoad(out PersistedSettings settings, out string diagnostic) { settings = Values; diagnostic = null; return true; }
        public bool TrySave(PersistedSettings settings, out string diagnostic) { Values = settings; diagnostic = null; return true; }
    }

    private sealed class Adapter : IDisplaySettingsAdapter
    {
        public DisplayCapabilities Capabilities { get; set; } = new DisplayCapabilities(
            new[] { new DisplayResolution(1280, 800, 60), new DisplayResolution(1920, 1080, 60000, 1001), new DisplayResolution(1920, 1080, 60) },
            new[] { UiNityDisplayMode.Windowed, UiNityDisplayMode.Borderless }, true);
        public DisplaySettingsValues Effective { get; set; } = new DisplaySettingsValues(new DisplayResolution(1280, 800, 60), UiNityDisplayMode.Windowed, true, 60);
        public DisplaySettingsValues SafeDefaults => new DisplaySettingsValues(new DisplayResolution(1280, 800, 60), UiNityDisplayMode.Windowed, false, 60);
        public bool TryApply(DisplaySettingsValues requested, out string diagnostic) { Effective = requested; diagnostic = null; return true; }
    }

    [Test]
    public void RegistersOnlySupportedResolutionAndModeChoicesAndAllRatePreferences()
    {
        var registry = new SettingsRegistry();
        Assert.That(DisplaySettingsModule.TryRegister(registry, new Adapter(), out var error), Is.True, error);
        Assert.That(registry.TryGet(DisplaySettingsModule.ResolutionId, out var resolution), Is.True);
        Assert.That(resolution.Choices, Does.Contain("1920 × 1080 (16:9) @ 59.94 Hz"));
        Assert.That(resolution.Choices, Does.Contain("1920 × 1080 (16:9) @ 60 Hz"));
        Assert.That(registry.TryGet(DisplaySettingsModule.ModeId, out var mode), Is.True);
        Assert.That(mode.Choices, Does.Not.Contain("Exclusive Fullscreen"));
        Assert.That(registry.TryGet(DisplaySettingsModule.FrameRateId, out var fps), Is.True);
        CollectionAssert.AreEqual(new[] { "30 FPS", "60 FPS", "120 FPS", "Unlimited" }, fps.Choices);
    }

    [Test]
    public void ResolutionMaintainsAspectRatioAndRationalRefreshIdentity()
    {
        var fractional = new DisplayResolution(1920, 1080, 60000, 1001);
        var integer = new DisplayResolution(1920, 1080, 60);
        Assert.That(fractional.AspectRatio, Is.EqualTo("16:9"));
        Assert.That(fractional, Is.Not.EqualTo(integer));
        Assert.That(fractional.Label, Does.Contain("59.94 Hz"));
    }

    [Test]
    public void MissingResolutionEnumerationUsesSafeFallbackWithoutInventingModes()
    {
        var adapter = new Adapter { Capabilities = new DisplayCapabilities(null, new[] { UiNityDisplayMode.Windowed }, false, "fallback") };
        var registry = new SettingsRegistry();
        Assert.That(DisplaySettingsModule.TryRegister(registry, adapter, out var error), Is.True, error);
        Assert.That(registry.TryGet(DisplaySettingsModule.ResolutionId, out _), Is.False);
        Assert.That(registry.TryGet(DisplaySettingsModule.ModeId, out var mode), Is.True);
        Assert.That(mode.Choices, Is.EquivalentTo(new[] { "Windowed" }));
        Assert.That(error, Is.EqualTo("fallback"));
    }

    [Test]
    public void DisplaySettingsUseExistingVersionedSessionStoreAndSurviveRecreation()
    {
        var registry = new SettingsRegistry(); var adapter = new Adapter(); var store = new Store();
        Assert.That(DisplaySettingsModule.TryRegister(registry, adapter, out var error), Is.True, error);
        var session = new SettingsSession(registry, store);
        Assert.That(session.TryStage(DisplaySettingsModule.VSyncId, SettingValue.FromBoolean(false), out error), Is.True, error);
        Assert.That(session.TryStage(DisplaySettingsModule.FrameRateId, SettingValue.FromChoice("120 FPS"), out error), Is.True, error);
        Assert.That(session.Apply(out error), Is.True, error);
        var resumed = new SettingsSession(registry, store);
        Assert.That(resumed.GetCommitted(DisplaySettingsModule.VSyncId).Boolean, Is.False);
        Assert.That(resumed.GetCommitted(DisplaySettingsModule.FrameRateId).String, Is.EqualTo("120 FPS"));
        Assert.That(store.Values.schemaVersion, Is.EqualTo(SettingsSession.CurrentSchemaVersion));
    }

    [Test]
    public void TransactionRejectsOverlappingChangesAndRequiresPendingStateForConfirmation()
    {
        var transaction = new DisplayTransaction();
        var old = new DisplaySettingsValues(new DisplayResolution(1280, 800, 60), UiNityDisplayMode.Windowed, false, 60);
        var requested = new DisplaySettingsValues(new DisplayResolution(1920, 1080, 60), UiNityDisplayMode.Borderless, false, 60);
        Assert.That(transaction.Begin(old, requested), Is.True);
        Assert.That(transaction.Begin(old, requested), Is.False);
        Assert.That(transaction.Confirm(), Is.False);
        transaction.MarkPending(requested);
        Assert.That(transaction.State, Is.EqualTo(DisplayTransactionState.PendingConfirmation));
        Assert.That(transaction.Confirm(), Is.True);
        Assert.That(transaction.State, Is.EqualTo(DisplayTransactionState.Confirmed));
    }

    [Test]
    public void RevertAndFailureTransitionsAreBounded()
    {
        var transaction = new DisplayTransaction();
        var old = new DisplaySettingsValues(new DisplayResolution(1280, 800, 60), UiNityDisplayMode.Windowed, false, 60);
        var requested = new DisplaySettingsValues(new DisplayResolution(1920, 1080, 60), UiNityDisplayMode.Borderless, false, 60);
        Assert.That(transaction.Begin(old, requested), Is.True);
        Assert.That(transaction.Revert(old), Is.True);
        Assert.That(transaction.State, Is.EqualTo(DisplayTransactionState.Reverted));
        Assert.That(transaction.Revert(old), Is.False);
        transaction.Fail();
        Assert.That(transaction.State, Is.EqualTo(DisplayTransactionState.Failed));
    }

    [Test]
    public void InvalidAdapterAndUnknownFrameRateAreReported()
    {
        Assert.That(DisplaySettingsModule.TryRegister(new SettingsRegistry(), null, out var error), Is.False);
        Assert.That(error, Does.Contain("missing"));
        Assert.That(DisplaySettingsModule.ParseFrameRate("unavailable"), Is.EqualTo(60));
        Assert.That(DisplaySettingsModule.ParseFrameRate("Unlimited"), Is.Zero);
    }
}
