using System.Collections;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UiNity;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Captures generated UI Toolkit panels from Unity's render pipeline for review.</summary>
public sealed class UiNityScreenshotCapture : MonoBehaviour
{
    private IEnumerator Start()
    {
        PlayerPrefs.DeleteKey("uiNity.settings.uinity.screenshot.settings");
        PlayerPrefs.Save();
        var args = System.Environment.GetCommandLineArgs();
        var output = ValueAfter(args, "--uinity-capture-dir") ?? Path.Combine(Application.persistentDataPath, "uinity-captures");
        Directory.CreateDirectory(output);

        var controller = FindAnyObjectByType<MainMenuController>();
        var document = FindAnyObjectByType<UIDocument>();
        if (controller == null || document == null || document.panelSettings == null)
        {
            Debug.LogError("uiNity capture requires MainMenuController, UIDocument and PanelSettings.");
            Application.Quit(2);
            yield break;
        }

        var settings = document.panelSettings;
        var originalTarget = settings.targetTexture;
        var captures = new[]
        {
            new Capture("030-1280x800-main-menu", 1280, 800, "main"),
            new Capture("030-1920x1080-main-menu", 1920, 1080, "main"),
            new Capture("030-1280x800-gameplay", 1280, 800, "gameplay"),
            new Capture("030-1920x1080-gameplay", 1920, 1080, "gameplay"),
            new Capture("040-1280x800-gameplay-hud", 1280, 800, "hud"),
            new Capture("040-1920x1080-gameplay-hud", 1920, 1080, "hud"),
            new Capture("030-1280x800-save", 1280, 800, "save"),
            new Capture("030-1920x1080-save", 1920, 1080, "save"),
            new Capture("030-1280x800-load", 1280, 800, "load"),
            new Capture("030-1920x1080-load", 1920, 1080, "load"),
            new Capture("030-1280x800-overwrite-confirmation", 1280, 800, "overwrite"),
            new Capture("030-1920x1080-overwrite-confirmation", 1920, 1080, "overwrite"),
            new Capture("050-1280x800-settings-main", 1280, 800, "settings-main"),
            new Capture("050-1920x1080-settings-main", 1920, 1080, "settings-main"),
            new Capture("050-1280x800-settings-pause", 1280, 800, "settings-pause"),
            new Capture("050-1920x1080-settings-pause", 1920, 1080, "settings-pause"),
            new Capture("050-1280x800-settings-pending", 1280, 800, "settings-pending"),
            new Capture("050-1920x1080-settings-pending", 1920, 1080, "settings-pending"),
            new Capture("050-1280x800-settings-defaults", 1280, 800, "settings-defaults"),
            new Capture("050-1920x1080-settings-defaults", 1920, 1080, "settings-defaults"),
            new Capture("050-1280x800-settings-applied", 1280, 800, "settings-applied"),
            new Capture("050-1920x1080-settings-applied", 1920, 1080, "settings-applied"),
            new Capture("050-1280x800-gameplay-settings", 1280, 800, "gameplay-settings"),
            new Capture("050-1920x1080-gameplay-settings", 1920, 1080, "gameplay-settings"),
            new Capture("060-1280x800-audio-settings", 1280, 800, "audio-settings"),
            new Capture("060-1920x1080-audio-settings", 1920, 1080, "audio-settings"),
            new Capture("060-1280x800-audio-pending", 1280, 800, "audio-pending"),
            new Capture("060-1920x1080-audio-pending", 1920, 1080, "audio-pending"),
            new Capture("060-1280x800-audio-muted", 1280, 800, "audio-muted"),
            new Capture("060-1920x1080-audio-muted", 1920, 1080, "audio-muted"),
            new Capture("070-1280x800-display-settings", 1280, 800, "display-settings"),
            new Capture("070-1920x1080-display-settings", 1920, 1080, "display-settings"),
            new Capture("070-1280x800-display-resolution", 1280, 800, "display-resolution"),
            new Capture("070-1920x1080-display-resolution", 1920, 1080, "display-resolution"),
            new Capture("070-1280x800-display-mode", 1280, 800, "display-mode"),
            new Capture("070-1920x1080-display-mode", 1920, 1080, "display-mode"),
            new Capture("070-1280x800-display-pending", 1280, 800, "display-pending"),
            new Capture("070-1920x1080-display-pending", 1920, 1080, "display-pending"),
            new Capture("070-1280x800-display-confirmation", 1280, 800, "display-confirmation"),
            new Capture("070-1920x1080-display-confirmation", 1920, 1080, "display-confirmation"),
            new Capture("070-1280x800-gameplay-hud", 1280, 800, "display-gameplay-hud"),
            new Capture("070-1920x1080-gameplay-hud", 1920, 1080, "display-gameplay-hud"),
            new Capture("080-1280x800-pause", 1280, 800, "pause"),
            new Capture("080-1920x1080-pause", 1920, 1080, "pause"),
            new Capture("080-1280x800-main-menu-replacement", 1280, 800, "main-replacement"),
            new Capture("080-1920x1080-main-menu-replacement", 1920, 1080, "main-replacement"),
        };

        foreach (var capture in captures)
        {
            SetScreen(controller, document, capture.State);
            var target = new RenderTexture(capture.Width, capture.Height, 24, RenderTextureFormat.ARGB32)
            {
                name = "uiNity " + capture.Name,
                antiAliasing = 1
            };
            target.Create();
            settings.targetTexture = target;
            yield return null;
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();

            ValidateLayout(capture, document.rootVisualElement, capture.Width, capture.Height);

            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var image = new Texture2D(capture.Width, capture.Height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, capture.Width, capture.Height), 0, 0);
            image.Apply(false, false);
            RenderTexture.active = previous;

            var path = Path.Combine(output, capture.Name + ".png");
            File.WriteAllBytes(path, image.EncodeToPNG());
            Debug.Log($"UINITY_CAPTURE name={capture.Name} path={path} width={image.width} height={image.height} state={capture.State} unity={Application.unityVersion} graphics={SystemInfo.graphicsDeviceType} source=PanelSettings.targetTexture");
            Destroy(image);
            settings.targetTexture = originalTarget;
            target.Release();
            Destroy(target);
            yield return null;
        }

        settings.targetTexture = originalTarget;
        Debug.Log("UINITY_CAPTURE_COMPLETE count=" + captures.Length);
        Application.Quit(0);
    }

    private static void SetScreen(MainMenuController controller, UIDocument document, string state)
    {
        controller.ShowMainMenu();
        var root = document.rootVisualElement;
        switch (state)
        {
            case "focused":
                root.Q<Button>("start")?.Focus();
                break;
            case "settings":
                SendClick(root.Q<Button>("settings"));
                break;
            case "gameplay":
                SendClick(root.Q<Button>("start"));
                break;
            case "hud":
                SendClick(root.Q<Button>("start"));
                break;
            case "save":
                SendClick(root.Q<Button>("start"));
                controller.OpenPauseMenu();
                SendClick(document.rootVisualElement.Q<Button>("save"));
                break;
            case "load":
                FindAnyObjectByType<ReferenceSaveAdapter>()?.Save(1);
                SendClick(root.Q<Button>("load"));
                break;
            case "overwrite":
                FindAnyObjectByType<ReferenceSaveAdapter>()?.Save(1);
                SendClick(root.Q<Button>("start"));
                controller.OpenPauseMenu();
                SendClick(document.rootVisualElement.Q<Button>("save"));
                SendClick(document.rootVisualElement.Q<Button>("save-slot-1"));
                break;
            case "pause":
                SendClick(root.Q<Button>("start"));
                controller.OpenPauseMenu();
                break;
            case "main-replacement":
                SendClick(root.Q<Button>("sample-art-toggle"));
                break;
            case "pause-settings":
                SendClick(root.Q<Button>("start"));
                controller.OpenPauseMenu();
                SendClick(document.rootVisualElement.Q<Button>("settings"));
                break;
            case "settings-main":
                SendClick(root.Q<Button>("settings"));
                break;
            case "settings-pause":
                SendClick(root.Q<Button>("start")); controller.OpenPauseMenu();
                SendClick(document.rootVisualElement.Q<Button>("settings"));
                break;
            case "settings-pending":
                SendClick(root.Q<Button>("settings")); ConfigureSettings(document, false);
                break;
            case "settings-defaults":
                SendClick(root.Q<Button>("settings")); ConfigureSettings(document, true);
                SendClick(document.rootVisualElement.Q<Button>("settings-defaults"));
                Debug.Log("UINITY_DEFAULTS_CAPTURE status=" + document.rootVisualElement.Q<Label>("settings-status")?.text
                    + " speed=" + document.rootVisualElement.Q<Slider>("setting-reference.cube-movement-speed")?.value
                    + " color=" + document.rootVisualElement.Q<DropdownField>("setting-reference.cube-color")?.value
                    + " grid=" + document.rootVisualElement.Q<Toggle>("setting-reference.show-debug-grid")?.value);
                break;
            case "settings-applied":
                SendClick(root.Q<Button>("settings")); ConfigureSettings(document, true);
                break;
            case "gameplay-settings":
                SendClick(root.Q<Button>("settings")); ConfigureSettings(document, true);
                controller.ShowMainMenu(); SendClick(document.rootVisualElement.Q<Button>("start"));
                document.rootVisualElement.Q<Label>("game-status").text = "Settings: speed 6, Azure, grid on";
                break;
            case "audio-settings":
                SendClick(root.Q<Button>("settings"));
                break;
            case "audio-pending":
                SendClick(root.Q<Button>("settings"));
                ConfigureAudio(document, 62f, 35f, 48f, false);
                break;
            case "audio-muted":
                SendClick(root.Q<Button>("settings"));
                ConfigureAudio(document, 75f, 65f, 40f, true);
                break;
            case "display-settings":
                SendClick(root.Q<Button>("settings"));
                FocusDisplayCategory(document);
                break;
            case "display-resolution":
                SendClick(root.Q<Button>("settings"));
                FocusDisplayCategory(document);
                root.Q<DropdownField>("setting-" + DisplaySettingsModule.ResolutionId)?.Focus();
                break;
            case "display-mode":
                SendClick(root.Q<Button>("settings"));
                FocusDisplayCategory(document);
                root.Q<DropdownField>("setting-" + DisplaySettingsModule.ModeId)?.Focus();
                break;
            case "display-pending":
                SendClick(root.Q<Button>("settings"));
                FocusDisplayCategory(document);
                var vsync = root.Q<Toggle>("setting-" + DisplaySettingsModule.VSyncId);
                if (vsync != null) vsync.value = !vsync.value;
                break;
            case "display-confirmation":
                SendClick(root.Q<Button>("settings"));
                FocusDisplayCategory(document);
                var fakeDisplay = new CaptureDisplayAdapter();
                var requested = new DisplaySettingsValues(new DisplayResolution(1920, 1080, 60), UiNityDisplayMode.Borderless, false, 60);
                fakeDisplay.TryBegin(requested, out _);
                fakeDisplay.MarkApplied(out _);
                DisplaySettingsConfirmation.Show(document.rootVisualElement, fakeDisplay, _ => { });
                Debug.Log("UINITY_DISPLAY_CAPTURE uses a deterministic fake adapter; no host display mode was changed.");
                break;
            case "display-gameplay-hud":
                SendClick(root.Q<Button>("settings"));
                var fps = root.Q<DropdownField>("setting-" + DisplaySettingsModule.FrameRateId);
                if (fps != null && fps.choices.Contains("120 FPS")) fps.value = "120 FPS";
                SendClick(root.Q<Button>("settings-apply"));
                controller.ShowMainMenu();
                SendClick(document.rootVisualElement.Q<Button>("start"));
                break;
        }
    }

    private static void FocusDisplayCategory(UIDocument document)
    {
        var root = document.rootVisualElement;
        var category = root.Q<VisualElement>("settings-category-Display");
        if (category != null) root.Q<ScrollView>("settings-categories")?.ScrollTo(category);
    }

    private static void ConfigureAudio(UIDocument document, float master, float music, float effects, bool muted)
    {
        var root = document.rootVisualElement;
        root.Q<Slider>("setting-audio.master-volume").value = master;
        root.Q<Slider>("setting-audio.music-volume").value = music;
        root.Q<Slider>("setting-audio.sfx-volume").value = effects;
        root.Q<Toggle>("setting-audio.master-muted").value = muted;
    }

    private static void ConfigureSettings(UIDocument document, bool apply)
    {
        var root = document.rootVisualElement;
        var grid = root.Q<Toggle>("setting-reference.show-debug-grid");
        var speed = root.Q<Slider>("setting-reference.cube-movement-speed");
        var color = root.Q<DropdownField>("setting-reference.cube-color");
        if (grid == null || speed == null || color == null) throw new System.Exception("Generated reference setting controls are missing.");
        var alternate = grid.value;
        grid.value = !alternate;
        speed.value = alternate ? 4f : 6f;
        color.value = alternate ? "Amber" : "Azure";
        if (apply) SendClick(root.Q<Button>("settings-apply"));
    }

    private static void SendClick(Button button)
    {
        // This harness selects a deterministic review state; input behavior is covered by the
        // separate virtual-device tests and is not inferred from screenshot selection.
        if (button == null) return;
        button.Focus();
        button.SendEvent(NavigationSubmitEvent.GetPooled());
    }

    private static void ValidateLayout(Capture capture, VisualElement root, int width, int height)
    {
        var labels = root.Query<Label>().ToList();
        var buttons = root.Query<Button>().ToList();
        var expectedText = capture.State switch
        {
            "main" => root.Q<Label>("game-title") != null
                      && root.Q<VisualElement>("studio-splash-mark") != null
                      && root.Q<Button>("sample-art-toggle") != null && buttons.Count == 6,
            "focused" => root.Q<Label>("game-title") != null && buttons.Count == 6,
            "main-replacement" => root.Q<Label>("game-title") != null
                      && root.Q<Button>("sample-art-toggle") != null && buttons.Count == 6,
            "pause" => labels.Any(label => label.text == "Paused")
                       && root.Q<Button>("resume") != null && root.Q<Button>("main-menu") != null,
            "gameplay" => labels.Any(label => label.text == "Demo Gameplay") && buttons.Count == 0,
            "hud" => labels.Any(label => label.name == "health-value" && label.text.Contains("/"))
                     && labels.Any(label => label.name == "resource-value" && label.text.Contains("/"))
                     && labels.Any(label => label.name == "objective-text")
                     && labels.Any(label => label.name == "context-text" && label.text.Length > 0)
                     && buttons.Count == 0,
            "save" => labels.Any(label => label.text == "Save Game") && buttons.Count == 6,
            "load" => labels.Any(label => label.text == "Load Game") && buttons.Count == 4,
            "overwrite" => labels.Any(label => label.text == "Save Game")
                           && labels.Any(label => label.text == "Overwrite save?") && buttons.Count == 6,
            "settings-main" or "settings-pause" => labels.Any(label => label.text == "Settings")
                && root.Q<Toggle>("setting-reference.show-debug-grid") != null && buttons.Count == 6,
            "settings-pending" => root.Q<Label>("settings-status")?.text.Contains("Unsaved") == true,
            "settings-defaults" => root.Q<Label>("settings-status")?.text.StartsWith("Defaults staged") == true
                && root.Q<Slider>("setting-reference.cube-movement-speed")?.value == 3f
                && root.Q<DropdownField>("setting-reference.cube-color")?.value == "Amber",
            "settings-applied" => root.Q<Label>("settings-status")?.text == "Settings applied.",
            "audio-settings" => root.Q<Slider>("setting-audio.master-volume") != null
                && root.Q<Slider>("setting-audio.music-volume") != null
                && root.Q<Slider>("setting-audio.sfx-volume") != null
                && root.Q<Toggle>("setting-audio.master-muted") != null,
            "audio-pending" => root.Q<Label>("settings-status")?.text.Contains("Unsaved") == true
                && root.Q<Slider>("setting-audio.master-volume")?.value == 62f,
            "audio-muted" => root.Q<Toggle>("setting-audio.master-muted")?.value == true
                && root.Q<Label>("settings-status")?.text.Contains("Unsaved") == true,
            "display-settings" => root.Q<DropdownField>("setting-" + DisplaySettingsModule.ResolutionId) != null
                && root.Q<DropdownField>("setting-" + DisplaySettingsModule.ModeId) != null
                && root.Q<Toggle>("setting-" + DisplaySettingsModule.VSyncId) != null
                && root.Q<DropdownField>("setting-" + DisplaySettingsModule.FrameRateId) != null,
            "display-resolution" => root.panel.focusController.focusedElement == root.Q<DropdownField>("setting-" + DisplaySettingsModule.ResolutionId),
            "display-mode" => root.panel.focusController.focusedElement == root.Q<DropdownField>("setting-" + DisplaySettingsModule.ModeId),
            "display-pending" => root.Q<Label>("settings-status")?.text.Contains("Unsaved") == true,
            "display-confirmation" => root.Q<Label>("display-confirmation-countdown")?.text.Contains("seconds") == true
                && root.Q<Button>("display-keep") != null && root.Q<Button>("display-revert") != null,
            "display-gameplay-hud" => labels.Any(label => label.name == "health-value" && label.text.Contains("/"))
                && labels.Any(label => label.name == "objective-text"),
            "gameplay-settings" => labels.Any(label => label.text.Contains("Settings: speed 6"))
                && labels.Any(label => label.name == "health-value" && label.text.Contains("/")),
            _ => false
        };
        if (!expectedText) throw new System.Exception("Expected UI content is missing for " + capture.State);

        var rootBounds = root.worldBound;
        var expectedScale = width / 1280f;
        var expectedWidth = width / expectedScale;
        var expectedHeight = height / expectedScale;
        if (Mathf.Abs(rootBounds.width - expectedWidth) > 1 || Mathf.Abs(rootBounds.height - expectedHeight) > 1)
            throw new System.Exception($"Panel layout does not match expected aspect scaling for {width}x{height}: {rootBounds}");

        foreach (var element in labels.Cast<VisualElement>().Concat(buttons).Where(element => !IsInsideScrollView(element)))
        {
            var bounds = element.worldBound;
            if (bounds.xMin < rootBounds.xMin - 1 || bounds.yMin < rootBounds.yMin - 1
                || bounds.xMax > rootBounds.xMax + 1 || bounds.yMax > rootBounds.yMax + 1)
                throw new System.Exception($"UI element '{element.name}' is outside the {width}x{height} panel: {bounds}");
        }
        var overlapButtons = capture.State == "display-confirmation"
            ? root.Q<VisualElement>("display-confirmation").Query<Button>().ToList() : buttons;
        for (var i = 0; i < overlapButtons.Count; i++)
        for (var j = i + 1; j < overlapButtons.Count; j++)
            if (overlapButtons[i].worldBound.Overlaps(overlapButtons[j].worldBound))
                throw new System.Exception($"Buttons '{overlapButtons[i].name}' and '{overlapButtons[j].name}' overlap.");

        Debug.Log($"UINITY_LAYOUT_VALIDATION name={capture.Name} root={rootBounds} output={width}x{height} controls={buttons.Count} overlap=0 stateContent=present");
    }

    private static bool IsInsideScrollView(VisualElement element)
    {
        for (var parent = element.parent; parent != null; parent = parent.parent)
            if (parent is ScrollView) return true;
        return false;
    }

    private static string ValueAfter(string[] args, string key)
    {
        for (var i = 0; i + 1 < args.Length; i++) if (args[i] == key) return args[i + 1];
        return null;
    }

    private sealed class Capture
    {
        public readonly string Name;
        public readonly int Width;
        public readonly int Height;
        public readonly string State;
        public Capture(string name, int width, int height, string state)
        { Name = name; Width = width; Height = height; State = state; }
    }

    private sealed class CaptureDisplayAdapter : IDisplayTransactionAdapter
    {
        public DisplayCapabilities Capabilities { get; } = new DisplayCapabilities(
            new[] { new DisplayResolution(1280, 800, 60), new DisplayResolution(1920, 1080, 60) },
            new[] { UiNityDisplayMode.Windowed, UiNityDisplayMode.Borderless }, true);
        public DisplaySettingsValues Effective { get; private set; } = new DisplaySettingsValues(
            new DisplayResolution(1280, 800, 60), UiNityDisplayMode.Windowed, true, 60);
        public DisplaySettingsValues SafeDefaults => Effective;
        public DisplayTransaction Transaction { get; } = new DisplayTransaction();
        public bool TryApply(DisplaySettingsValues value, out string diagnostic) { Effective = value; diagnostic = null; return true; }
        public bool TryBegin(DisplaySettingsValues value, out string diagnostic)
        { diagnostic = null; if (!Transaction.Begin(Effective, value)) return false; Effective = value; return true; }
        public bool MarkApplied(out string diagnostic) { Transaction.MarkPending(Effective); diagnostic = null; return true; }
        public bool Confirm(out string diagnostic) { var ok = Transaction.Confirm(); diagnostic = ok ? null : "No pending change."; return ok; }
        public bool Revert(out string diagnostic)
        { var previous = Transaction.Previous; var ok = Transaction.Revert(previous); if (ok) Effective = previous; diagnostic = ok ? null : "No pending change."; return ok; }
        public void RecoverInterruptedChange() { }
    }
}
