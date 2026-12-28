using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace UiNity
{
    public enum UiNityDisplayMode { Windowed, Borderless, Exclusive }
    public enum DisplayTransactionState { Idle, Requested, PendingConfirmation, Confirmed, Reverted, Failed }

    [Serializable]
    public struct DisplayResolution : IEquatable<DisplayResolution>
    {
        public int Width;
        public int Height;
        public uint RefreshNumerator;
        public uint RefreshDenominator;
        public int RefreshRate => RefreshDenominator == 0 ? 0 : Mathf.RoundToInt((float)RefreshNumerator / RefreshDenominator);
        public DisplayResolution(int width, int height, int refreshRate = 0)
        { Width = width; Height = height; RefreshNumerator = (uint)Math.Max(refreshRate, 0); RefreshDenominator = refreshRate > 0 ? 1u : 0u; }
        public DisplayResolution(int width, int height, uint numerator, uint denominator)
        { Width = width; Height = height; RefreshNumerator = numerator; RefreshDenominator = denominator; }
        public string AspectRatio
        {
            get { var gcd = Gcd(Width, Height); return gcd > 0 ? $"{Width / gcd}:{Height / gcd}" : "unknown"; }
        }
        public string Label => $"{Width} × {Height} ({AspectRatio})" + (RefreshDenominator > 0 ? $" @ {(float)RefreshNumerator / RefreshDenominator:0.##} Hz" : string.Empty);
        public bool IsValid => Width > 0 && Height > 0;
        public bool Equals(DisplayResolution other) => Width == other.Width && Height == other.Height && RefreshNumerator == other.RefreshNumerator && RefreshDenominator == other.RefreshDenominator;
        public override bool Equals(object obj) => obj is DisplayResolution other && Equals(other);
        public override int GetHashCode() => ((Width * 397 ^ Height) * 397 ^ (int)RefreshNumerator) * 397 ^ (int)RefreshDenominator;
        public override string ToString() => Label;
        private static int Gcd(int a, int b) { while (b != 0) { var t = b; b = a % b; a = t; } return Math.Abs(a); }
    }

    [Serializable]
    public struct DisplaySettingsValues : IEquatable<DisplaySettingsValues>
    {
        public DisplayResolution Resolution;
        public UiNityDisplayMode Mode;
        public bool VSync;
        public int FrameRateLimit;
        public DisplaySettingsValues(DisplayResolution resolution, UiNityDisplayMode mode, bool vSync, int frameRateLimit)
        { Resolution = resolution; Mode = mode; VSync = vSync; FrameRateLimit = frameRateLimit; }
        public bool Equals(DisplaySettingsValues other) => Resolution.Equals(other.Resolution) && Mode == other.Mode && VSync == other.VSync && FrameRateLimit == other.FrameRateLimit;
        public override bool Equals(object obj) => obj is DisplaySettingsValues other && Equals(other);
        public override int GetHashCode() => Resolution.GetHashCode() ^ (int)Mode ^ VSync.GetHashCode() ^ FrameRateLimit;
    }

    public sealed class DisplayCapabilities
    {
        public IReadOnlyList<DisplayResolution> Resolutions { get; }
        public IReadOnlyList<UiNityDisplayMode> Modes { get; }
        public bool CanChangeResolution { get; }
        public string Diagnostic { get; }
        public DisplayCapabilities(IEnumerable<DisplayResolution> resolutions, IEnumerable<UiNityDisplayMode> modes,
            bool canChangeResolution, string diagnostic = null)
        { Resolutions = resolutions?.Distinct().OrderBy(x => x.Width).ThenBy(x => x.Height).ThenBy(x => x.RefreshRate).ToArray() ?? Array.Empty<DisplayResolution>();
          Modes = modes?.Distinct().ToArray() ?? Array.Empty<UiNityDisplayMode>(); CanChangeResolution = canChangeResolution; Diagnostic = diagnostic; }
    }

    /// <summary>Unity independent contract for display discovery, application, and effective state.</summary>
    public interface IDisplaySettingsAdapter
    {
        DisplayCapabilities Capabilities { get; }
        DisplaySettingsValues Effective { get; }
        bool TryApply(DisplaySettingsValues requested, out string diagnostic);
        DisplaySettingsValues SafeDefaults { get; }
    }

    public interface IDisplayTransactionAdapter : IDisplaySettingsAdapter
    {
        DisplayTransaction Transaction { get; }
        bool TryBegin(DisplaySettingsValues requested, out string diagnostic);
        bool MarkApplied(out string diagnostic);
        bool Confirm(out string diagnostic);
        bool Revert(out string diagnostic);
        void RecoverInterruptedChange();
    }

    /// <summary>Bounded transaction logic shared by native and custom implementations.</summary>
    public sealed class DisplayTransaction
    {
        public DisplayTransactionState State { get; private set; }
        public DisplaySettingsValues Previous { get; private set; }
        public DisplaySettingsValues Requested { get; private set; }
        public DisplaySettingsValues Effective { get; private set; }
        public DisplayTransaction() { State = DisplayTransactionState.Idle; }
        public bool Begin(DisplaySettingsValues previous, DisplaySettingsValues requested)
        {
            if (State == DisplayTransactionState.Requested || State == DisplayTransactionState.PendingConfirmation) return false;
            Previous = previous; Requested = requested; State = DisplayTransactionState.Requested; return true;
        }
        public void MarkPending(DisplaySettingsValues effective) { Effective = effective; State = DisplayTransactionState.PendingConfirmation; }
        public bool Confirm() { if (State != DisplayTransactionState.PendingConfirmation) return false; State = DisplayTransactionState.Confirmed; return true; }
        public bool Revert(DisplaySettingsValues effective) { if (State != DisplayTransactionState.Requested && State != DisplayTransactionState.PendingConfirmation) return false; Effective = effective; State = DisplayTransactionState.Reverted; return true; }
        public void Fail() { State = DisplayTransactionState.Failed; }
    }

    /// <summary>Registers the reusable Display category in the 0.5.0 Settings Foundation.</summary>
    public static class DisplaySettingsModule
    {
        public const string ResolutionId = "display.resolution";
        public const string ModeId = "display.mode";
        public const string VSyncId = "display.vsync";
        public const string FrameRateId = "display.frame-rate-limit";
        public static string[] FrameRateChoices => new[] { "30 FPS", "60 FPS", "120 FPS", "Unlimited" };

        public static bool TryRegister(SettingsRegistry registry, IDisplaySettingsAdapter adapter, out string diagnostic)
        {
            if (registry == null || adapter == null) { diagnostic = "Display settings registry or adapter is missing."; return false; }
            var capabilities = adapter.Capabilities;
            if (capabilities == null) { diagnostic = "Display adapter returned no capabilities."; return false; }
            try
            {
                if (capabilities.CanChangeResolution && capabilities.Resolutions.Count > 0)
                {
                    var choices = capabilities.Resolutions.Select(x => x.Label).ToArray();
                    var preferred = adapter.Effective.Resolution;
                    var selected = capabilities.Resolutions.FirstOrDefault(x => x.Equals(preferred));
                    if (!selected.IsValid) selected = capabilities.Resolutions.OrderByDescending(x => (long)x.Width * x.Height).First();
                    registry.Register(SettingDefinition.Choice(ResolutionId, "Resolution", selected.Label, choices, "Display", "Supported display resolution and refresh rate."));
                }
                if (capabilities.Modes.Count > 0)
                    registry.Register(SettingDefinition.Choice(ModeId, "Display Mode", ModeLabel(adapter.Effective.Mode), capabilities.Modes.Select(ModeLabel), "Display", "Supported window and fullscreen modes."));
                registry.Register(SettingDefinition.Boolean(VSyncId, "VSync", adapter.Effective.VSync, "Display", "VSync can override the requested frame-rate limit."));
                registry.Register(SettingDefinition.Choice(FrameRateId, "Frame Rate Limit", FrameRateLabel(adapter.Effective.FrameRateLimit), FrameRateChoices, "Display", "Requested frame-rate cap; hardware performance is not guaranteed."));
                diagnostic = capabilities.Diagnostic;
                return true;
            }
            catch (ArgumentException exception) { diagnostic = "Unable to register Display settings: " + exception.Message; return false; }
        }

        public static string ModeLabel(UiNityDisplayMode mode) => mode == UiNityDisplayMode.Windowed ? "Windowed" : mode == UiNityDisplayMode.Borderless ? "Borderless Fullscreen" : "Exclusive Fullscreen";
        public static string FrameRateLabel(int fps) => fps <= 0 ? "Unlimited" : fps + " FPS";
        public static bool IsDisplayDefinition(SettingDefinition definition) => definition != null && definition.Category == "Display";

        public static DisplaySettingsValues ReadValues(IReadOnlyDictionary<string, SettingValue> values, IDisplaySettingsAdapter adapter)
        {
            var effective = adapter.Effective;
            var resolution = effective.Resolution;
            if (values.TryGetValue(ResolutionId, out var value))
            {
                var match = adapter.Capabilities.Resolutions.FirstOrDefault(x => x.Label == value.String);
                if (match.IsValid) resolution = match;
            }
            var mode = effective.Mode;
            if (values.TryGetValue(ModeId, out value)) mode = ParseMode(value.String);
            var vsync = values.TryGetValue(VSyncId, out value) ? value.Boolean : effective.VSync;
            var fps = values.TryGetValue(FrameRateId, out value) ? ParseFrameRate(value.String) : effective.FrameRateLimit;
            return new DisplaySettingsValues(resolution, mode, vsync, fps);
        }
        public static UiNityDisplayMode ParseMode(string value) => value == "Windowed" ? UiNityDisplayMode.Windowed : value == "Borderless Fullscreen" ? UiNityDisplayMode.Borderless : UiNityDisplayMode.Exclusive;
        public static int ParseFrameRate(string value) => value == "Unlimited" ? 0 : int.TryParse(value?.Split(' ')[0], out var fps) ? fps : 60;
    }

    /// <summary>Unity Screen/QualitySettings implementation with durable rollback marker.</summary>
    public sealed class UnityDisplaySettingsAdapter : MonoBehaviour, IDisplayTransactionAdapter
    {
        [SerializeField] private string storageNamespace = "uinity.display";
        private string RecoveryKey => "uiNity.display.pending." + storageNamespace;
        private string LastGoodKey => "uiNity.display.last-good." + storageNamespace;
        private readonly DisplayTransaction transaction = new DisplayTransaction();
        public DisplayTransaction Transaction => transaction;
        public DisplayCapabilities Capabilities => DiscoverCapabilities();
        public DisplaySettingsValues Effective => ReadEffective();
        public DisplaySettingsValues SafeDefaults
        {
            get
            {
                var caps = Capabilities;
                var current = Effective;
                var resolution = caps.Resolutions.FirstOrDefault(x => x.Width == current.Resolution.Width && x.Height == current.Resolution.Height);
                if (!resolution.IsValid) resolution = caps.Resolutions.OrderByDescending(x => (long)x.Width * x.Height).FirstOrDefault();
                if (!resolution.IsValid) resolution = current.Resolution;
                var mode = caps.Modes.Contains(UiNityDisplayMode.Windowed) ? UiNityDisplayMode.Windowed : caps.Modes.FirstOrDefault();
                return new DisplaySettingsValues(resolution, mode, false, 60);
            }
        }

        private void Awake() { RecoverInterruptedChange(); }
        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && (transaction.State == DisplayTransactionState.Requested || transaction.State == DisplayTransactionState.PendingConfirmation))
            {
                TryApply(transaction.Previous, out _);
                transaction.Revert(Effective);
                ClearRecovery();
            }
        }
        private void OnApplicationQuit()
        {
            if (transaction.State == DisplayTransactionState.Requested || transaction.State == DisplayTransactionState.PendingConfirmation)
            { ApplyNative(transaction.Previous, out _); ClearRecovery(); }
        }
        public void RecoverInterruptedChange()
        {
            if (!PlayerPrefs.HasKey(RecoveryKey)) return;
            try
            {
                var previous = JsonUtility.FromJson<DisplaySettingsValues>(PlayerPrefs.GetString(RecoveryKey));
                if (!TryApply(previous, out _)) TryApply(SafeDefaults, out _);
                PlayerPrefs.DeleteKey(RecoveryKey);
                PlayerPrefs.Save();
            }
            catch (Exception e) { Debug.LogWarning("Display recovery record was invalid; using safe defaults. " + e.Message, this); TryApply(SafeDefaults, out _); PlayerPrefs.DeleteKey(RecoveryKey); PlayerPrefs.Save(); }
        }

        public bool TryBegin(DisplaySettingsValues requested, out string diagnostic)
        {
            diagnostic = null;
            var before = Effective;
            if (transaction.State == DisplayTransactionState.Requested || transaction.State == DisplayTransactionState.PendingConfirmation)
            { diagnostic = "A display change is already awaiting confirmation."; return false; }
            if (!ValidateRequest(requested, out diagnostic)) return false;
            transaction.Begin(before, requested);
            PlayerPrefs.SetString(RecoveryKey, JsonUtility.ToJson(before)); PlayerPrefs.Save();
            if (!ApplyNative(requested, out diagnostic)) { transaction.Fail(); ApplyNative(before, out _); ClearRecovery(); return false; }
            // Unity applies display transitions asynchronously; caller observes effective values after a frame.
            return true;
        }
        public bool MarkApplied(out string diagnostic)
        {
            var current = Effective;
            if (!EquivalentDisplay(current, transaction.Requested))
            { diagnostic = "The operating system applied a different display configuration."; TryApply(transaction.Previous, out _); transaction.Revert(Effective); ClearRecovery(); return false; }
            transaction.MarkPending(current); diagnostic = null; return true;
        }
        public bool Confirm(out string diagnostic)
        {
            diagnostic = null;
            if (!transaction.Confirm()) { diagnostic = "No display change is awaiting confirmation."; return false; }
            SaveLastGood(Effective); ClearRecovery(); return true;
        }
        public bool Revert(out string diagnostic)
        {
            diagnostic = null;
            if (transaction.State != DisplayTransactionState.Requested && transaction.State != DisplayTransactionState.PendingConfirmation)
            { diagnostic = "No display change is awaiting confirmation."; return false; }
            var previous = transaction.Previous;
            if (!ApplyNative(previous, out diagnostic)) return false;
            transaction.Revert(Effective); ClearRecovery(); return true;
        }
        public bool TryApply(DisplaySettingsValues requested, out string diagnostic)
        {
            if (!ApplyNative(requested, out diagnostic)) return false;
            SaveLastGood(Effective);
            return true;
        }
        private bool ApplyNative(DisplaySettingsValues requested, out string diagnostic)
        {
            if (!ValidateRequest(requested, out diagnostic)) return false;
            try
            {
                var fullscreen = ToUnityMode(requested.Mode);
                if (Screen.fullScreenMode != fullscreen || (requested.Resolution.Width != Screen.width || requested.Resolution.Height != Screen.height))
                    Screen.SetResolution(requested.Resolution.Width, requested.Resolution.Height, fullscreen,
                        requested.Resolution.RefreshDenominator == 0 ? default : new RefreshRate { numerator = requested.Resolution.RefreshNumerator, denominator = requested.Resolution.RefreshDenominator });
                QualitySettings.vSyncCount = requested.VSync ? 1 : 0;
                Application.targetFrameRate = requested.VSync ? -1 : requested.FrameRateLimit <= 0 ? -1 : requested.FrameRateLimit;
                diagnostic = null; return true;
            }
            catch (Exception e) { diagnostic = "Unity could not apply display settings: " + e.Message; return false; }
        }
        public bool CommitNonDisruptive(DisplaySettingsValues values, out string diagnostic)
        {
            if (!ApplyNative(values, out diagnostic)) return false;
            SaveLastGood(Effective); return true;
        }
        public bool TryGetLastGood(out DisplaySettingsValues value)
        {
            value = default;
            if (!PlayerPrefs.HasKey(LastGoodKey)) return false;
            try { value = JsonUtility.FromJson<DisplaySettingsValues>(PlayerPrefs.GetString(LastGoodKey)); return value.Resolution.IsValid; }
            catch { return false; }
        }
        private void SaveLastGood(DisplaySettingsValues value) { PlayerPrefs.SetString(LastGoodKey, JsonUtility.ToJson(value)); PlayerPrefs.Save(); }
        private void ClearRecovery() { PlayerPrefs.DeleteKey(RecoveryKey); PlayerPrefs.Save(); }
        private bool ValidateRequest(DisplaySettingsValues value, out string diagnostic)
        {
            var caps = Capabilities;
            if (caps.CanChangeResolution && !caps.Resolutions.Any(x => x.Equals(value.Resolution))) { diagnostic = "The selected resolution is unavailable."; return false; }
            if (!caps.CanChangeResolution && !value.Resolution.Equals(Effective.Resolution)) { diagnostic = "Resolution changes are unsupported on this platform."; return false; }
            if (caps.Modes.Count > 0 && !caps.Modes.Contains(value.Mode)) { diagnostic = "The selected display mode is unsupported."; return false; }
            if (caps.Modes.Count == 0 && value.Mode != Effective.Mode) { diagnostic = "Display mode changes are unsupported on this platform."; return false; }
            if (value.FrameRateLimit != 0 && value.FrameRateLimit != 30 && value.FrameRateLimit != 60 && value.FrameRateLimit != 120)
            { diagnostic = "Frame rate must be 30, 60, 120, or unlimited."; return false; }
            diagnostic = null; return true;
        }
        private static bool EquivalentDisplay(DisplaySettingsValues a, DisplaySettingsValues b) => a.Resolution.Width == b.Resolution.Width && a.Resolution.Height == b.Resolution.Height && a.Mode == b.Mode;
        private static FullScreenMode ToUnityMode(UiNityDisplayMode mode) => mode == UiNityDisplayMode.Windowed ? FullScreenMode.Windowed : mode == UiNityDisplayMode.Borderless ? FullScreenMode.FullScreenWindow : FullScreenMode.ExclusiveFullScreen;
        private static UiNityDisplayMode FromUnityMode(FullScreenMode mode) => mode == FullScreenMode.Windowed ? UiNityDisplayMode.Windowed : mode == FullScreenMode.ExclusiveFullScreen ? UiNityDisplayMode.Exclusive : UiNityDisplayMode.Borderless;
        private static DisplaySettingsValues ReadEffective() => new DisplaySettingsValues(new DisplayResolution(Screen.width, Screen.height,
            Screen.currentResolution.refreshRateRatio.numerator, Screen.currentResolution.refreshRateRatio.denominator),
            FromUnityMode(Screen.fullScreenMode), QualitySettings.vSyncCount > 0, Application.targetFrameRate <= 0 ? 0 : Application.targetFrameRate);
        private DisplayCapabilities DiscoverCapabilities()
        {
            var resolutions = new List<DisplayResolution>();
            string diagnostic = null;
            try { resolutions.AddRange(Screen.resolutions.Select(x => new DisplayResolution(x.width, x.height, x.refreshRateRatio.numerator, x.refreshRateRatio.denominator))); }
            catch (Exception e) { diagnostic = "Resolution enumeration failed: " + e.Message; }
            var current = Effective.Resolution;
            if (!current.IsValid) current = new DisplayResolution(Math.Max(Screen.width, 1), Math.Max(Screen.height, 1), Screen.currentResolution.refreshRateRatio.numerator, Screen.currentResolution.refreshRateRatio.denominator);
            if (resolutions.Count == 0) { resolutions.Add(current); diagnostic = diagnostic ?? "Resolution enumeration is unavailable; current display size is the safe fallback."; }
            if (!resolutions.Any(x => x.Equals(current))) resolutions.Add(current);
            bool desktop = Application.isEditor || Application.platform == RuntimePlatform.WindowsPlayer
                || Application.platform == RuntimePlatform.OSXPlayer || Application.platform == RuntimePlatform.LinuxPlayer;
            var modes = new List<UiNityDisplayMode>();
            if (desktop) { modes.Add(UiNityDisplayMode.Windowed); modes.Add(UiNityDisplayMode.Borderless); }
#if UNITY_STANDALONE_WIN
            modes.Add(UiNityDisplayMode.Exclusive);
#endif
            return new DisplayCapabilities(resolutions, modes, desktop && resolutions.Count > 1, diagnostic);
        }
    }

    /// <summary>Utility for the built-in safe confirmation dialog. It never commits before Keep Changes.</summary>
    public static class DisplaySettingsConfirmation
    {
        private static Action activeCancel;
        public static bool IsOpen(VisualElement root) => root?.Q<VisualElement>("display-confirmation") != null;
        public static void Cancel(VisualElement root) => activeCancel?.Invoke();
        public static void Show(VisualElement root, IDisplayTransactionAdapter adapter, Action<bool> completed, float seconds = 15f)
        {
            var overlay = new VisualElement { name = "display-confirmation" }; overlay.AddToClassList("display-confirmation-overlay");
            overlay.style.position = Position.Absolute;
            overlay.style.left = 0; overlay.style.right = 0; overlay.style.top = 0; overlay.style.bottom = 0;
            overlay.style.justifyContent = Justify.Center; overlay.style.alignItems = Align.Center;
            overlay.style.backgroundColor = new Color(0.03f, 0.05f, 0.08f, 0.92f);
            var card = new VisualElement(); card.AddToClassList("display-confirmation-card");
            card.style.width = 480; card.style.maxWidth = new Length(90, LengthUnit.Percent);
            card.style.paddingTop = 28; card.style.paddingBottom = 28; card.style.paddingLeft = 28; card.style.paddingRight = 28;
            card.style.alignItems = Align.Center; card.style.backgroundColor = new Color(0.13f, 0.16f, 0.22f, 1f);
            card.style.borderTopWidth = 2; card.style.borderBottomWidth = 2; card.style.borderLeftWidth = 2; card.style.borderRightWidth = 2;
            card.style.borderTopColor = new Color(0.84f, 0.61f, 0.38f, 1f); card.style.borderBottomColor = card.style.borderTopColor.value;
            card.style.borderLeftColor = card.style.borderTopColor.value; card.style.borderRightColor = card.style.borderTopColor.value;
            var title = new Label("Keep these display changes?") { name = "display-confirmation-title" };
            title.style.marginBottom = 12; title.style.color = Color.white; title.style.fontSize = 20; title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.unityTextAlign = TextAnchor.MiddleCenter; title.style.whiteSpace = WhiteSpace.Normal;
            card.Add(title);
            var countdown = new Label(seconds.ToString("0") + " seconds") { name = "display-confirmation-countdown" };
            countdown.style.marginBottom = 12; countdown.style.color = new Color(0.84f, 0.61f, 0.38f, 1f); countdown.style.fontSize = 28;
            countdown.style.unityTextAlign = TextAnchor.MiddleCenter;
            card.Add(countdown);
            var detail = new Label("If time runs out, the previous display will be restored.");
            detail.style.marginBottom = 12; detail.style.color = Color.white; detail.style.whiteSpace = WhiteSpace.Normal; detail.style.unityTextAlign = TextAnchor.MiddleCenter;
            card.Add(detail);
            var actions = new VisualElement(); actions.AddToClassList("display-confirmation-actions");
            actions.style.width = Length.Percent(100); actions.style.flexDirection = FlexDirection.Row; actions.style.justifyContent = Justify.Center;
            var keep = new Button { name = "display-keep", text = "Keep Changes" };
            var revert = new Button { name = "display-revert", text = "Revert" };
            foreach (var button in new[] { revert, keep })
            {
                button.style.minWidth = 150; button.style.height = 48; button.style.marginLeft = 6; button.style.marginRight = 6;
                button.style.color = Color.white; button.style.backgroundColor = new Color(0.19f, 0.23f, 0.30f, 1f);
            }
            actions.Add(revert); actions.Add(keep); card.Add(actions); overlay.Add(card); root.Add(overlay);
            var deadline = Time.realtimeSinceStartup + seconds;
            bool finished = false;
            Action<bool> finish = accept =>
            {
                if (finished) return; finished = true; activeCancel = null; overlay.RemoveFromHierarchy();
                if (accept && !adapter.Confirm(out _)) accept = false;
                if (!accept) adapter.Revert(out _);
                completed?.Invoke(accept);
            };
            activeCancel = () => finish(false);
            keep.clicked += () => finish(true); revert.clicked += () => finish(false);
            keep.Focus();
            root.schedule.Execute(() =>
            {
                if (finished) return;
                var remaining = Mathf.Max(0, deadline - Time.realtimeSinceStartup);
                countdown.text = Mathf.CeilToInt(remaining) + " seconds";
                if (remaining <= 0) finish(false);
            }).Every(100);
        }
    }
}
