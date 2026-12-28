using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UiNity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

public class UiNityInputSystemTests
{
    private InputTestFixture input;
    private Gamepad gamepad;
    private Keyboard keyboard;
    private Mouse mouse;
    private EventSystem eventSystem;
    private PanelInputConfiguration panelInput;
    private GameObject host;
    private UIDocument document;
    private int starts;
    private int settings;
    private MainMenuController controller;
    private InputSaveAdapter saveAdapter;
    private GameObject movementHarness;
    private float originalTimeScale;

    private sealed class Actions : MonoBehaviour, IMenuActions
    {
        public System.Action start;
        public System.Action openSettings;
        public void StartGame() => start?.Invoke();
        public void OpenSettings() => openSettings?.Invoke();
        public void QuitGame() { }
    }

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        starts = 0;
        settings = 0;
        originalTimeScale = Time.timeScale;
        input = new InputTestFixture();
        input.Setup();
        gamepad = InputSystem.AddDevice<Gamepad>();
        keyboard = InputSystem.AddDevice<Keyboard>();
        mouse = InputSystem.AddDevice<Mouse>();
        var eventSystemObject = new GameObject("EventSystem");
        var inputConfigObject = new GameObject("Panel Input Configuration");
        panelInput = inputConfigObject.AddComponent<PanelInputConfiguration>();
        panelInput.panelInputRedirection = PanelInputConfiguration.PanelInputRedirection.Always;
        panelInput.autoCreatePanelComponents = true;
        eventSystem = eventSystemObject.AddComponent<EventSystem>();
        var module = eventSystemObject.AddComponent<InputSystemUIInputModule>();
        Assert.That(module.actionsAsset, Is.Not.Null);
        Assert.That(module.actionsAsset.FindAction("UI/Navigate"), Is.Not.Null);
        Assert.That(module.actionsAsset.FindAction("UI/Submit"), Is.Not.Null);
        Assert.That(module.actionsAsset.FindAction("UI/Cancel"), Is.Not.Null);
        host = new GameObject("uiNity input test");
        host.SetActive(false);
        var panel = ScriptableObject.CreateInstance<PanelSettings>();
        panel.scaleMode = PanelScaleMode.ConstantPixelSize;
        panel.scale = 1f;
        panel.themeStyleSheet = Resources.Load<ThemeStyleSheet>("TestRuntimeTheme");
        document = host.AddComponent<UIDocument>();
        document.panelSettings = panel;
        document.visualTreeAsset = Resources.Load<VisualTreeAsset>("TestMainMenu");
        var actions = host.AddComponent<Actions>();
        actions.start = () => starts++;
        actions.openSettings = () => settings++;
        var controller = host.AddComponent<MainMenuController>();
        var type = typeof(MainMenuController);
        this.controller = controller;
        type.GetField("document", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(controller, document);
        type.GetField("actionProvider", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(controller, actions);
        type.GetField("mainMenuScreen", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(controller, document.visualTreeAsset);
        type.GetField("settingsScreen", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(controller, Resources.Load<VisualTreeAsset>("TestSettings"));
        type.GetField("gameplayScreen", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(controller, Resources.Load<VisualTreeAsset>("TestGameplay"));
        type.GetField("pauseScreen", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(controller, Resources.Load<VisualTreeAsset>("TestPauseMenu"));
        var pauseAdapter = host.AddComponent<InputPauseAdapter>();
        type.GetField("gameplayPauseProvider", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(controller, pauseAdapter);
        type.GetField("quitOnRequest", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(controller, false);
        host.SetActive(true);
        yield return null;
        yield return null;
        Assert.That(document.rootVisualElement.panel, Is.Not.Null);
        var panelHandler = eventSystem.GetComponentInChildren<PanelEventHandler>();
        Assert.That(panelHandler, Is.Not.Null, "EventSystem interop must attach a PanelEventHandler selectable GameObject.");
        Assert.That(panelHandler.panel, Is.SameAs(document.rootVisualElement.panel));
        Assert.That(eventSystem.currentSelectedGameObject, Is.EqualTo(panelHandler.gameObject), "The controller must synchronize the initially focused panel with EventSystem selection.");
        Assert.That(document.rootVisualElement.panel.focusController.focusedElement, Is.EqualTo(document.rootVisualElement.Q<Button>("start")));
    }

    private sealed class InputPauseAdapter : MonoBehaviour, IGameplayPauseAdapter
    {
        public bool IsPaused { get; private set; }
        public void SetPaused(bool value) { IsPaused = value; }
        public void ResetSession() { }
    }

    private sealed class InputSaveAdapter : MonoBehaviour, IGameSaveAdapter
    {
        public int LastSavedSlot { get; private set; }
        public int SaveCount { get; private set; }
        private readonly Dictionary<int, GameSaveSlotMetadata> slots = new Dictionary<int, GameSaveSlotMetadata>();
        public IReadOnlyList<GameSaveSlotMetadata> GetSaveSlots()
        {
            var result = new List<GameSaveSlotMetadata>();
            for (var slot = 1; slot <= 3; slot++)
                result.Add(slots.TryGetValue(slot, out var info) ? info : new GameSaveSlotMetadata(slot, GameSaveSlotState.Empty));
            return result;
        }
        public GameSaveResult Save(int slot)
        {
            SaveCount++;
            LastSavedSlot = slot;
            slots[slot] = new GameSaveSlotMetadata(slot, GameSaveSlotState.Available, 1, "1m");
            return GameSaveResult.Success("Saved.");
        }
        public GameSaveResult Load(int slot) => GameSaveResult.Failure("No test load.");
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (host != null) Object.Destroy(host);
        if (movementHarness != null) Object.Destroy(movementHarness);
        if (eventSystem != null) Object.Destroy(eventSystem.gameObject);
        var config = Object.FindAnyObjectByType<PanelInputConfiguration>();
        if (config != null) Object.Destroy(config.gameObject);
        yield return null;
        Time.timeScale = originalTimeScale;
        input.TearDown();
    }

    [UnityTest]
    public IEnumerator ReferenceGameplayStopsMovementWhilePausedAndRestoresPriorTimeScale()
    {
        movementHarness = new GameObject("Reference gameplay movement test");
        var movable = movementHarness.transform;
        var gameplayType = System.Type.GetType("ReferenceGameplay, Assembly-CSharp");
        Assert.That(gameplayType, Is.Not.Null, "The reference gameplay adapter must be present in the sample project.");
        var gameplay = (MonoBehaviour)movementHarness.AddComponent(gameplayType);
        gameplayType.GetField("movable", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(gameplay, movable);
        Time.timeScale = 1f;
        input.Press(keyboard.rightArrowKey);
        yield return null;
        Assert.That(movable.position.x, Is.GreaterThan(0f), "Gameplay keyboard input should move the reference object.");
        input.Release(keyboard.rightArrowKey);
        yield return null;

        var pausedPosition = movable.position;
        Time.timeScale = 0.5f;
        gameplayType.GetMethod("SetPaused").Invoke(gameplay, new object[] { true });
        Assert.That(Time.timeScale, Is.EqualTo(0f));
        // Deliberately unfreeze the clock to prove the adapter's paused input guard also works.
        Time.timeScale = 1f;
        input.Press(keyboard.rightArrowKey);
        yield return null;
        Assert.That(movable.position, Is.EqualTo(pausedPosition), "Paused gameplay must ignore movement input even if time advances.");
        input.Release(keyboard.rightArrowKey);
        yield return null;

        gameplayType.GetMethod("SetPaused").Invoke(gameplay, new object[] { false });
        Assert.That(Time.timeScale, Is.EqualTo(0.5f), "Resume must restore the previous simulation time scale.");
        input.Press(keyboard.rightArrowKey);
        yield return null;
        Assert.That(movable.position.x, Is.GreaterThan(pausedPosition.x), "Movement input should work again after resume.");
        input.Release(keyboard.rightArrowKey);
    }

    [UnityTest]
    public IEnumerator DpadMovesUpAndDownConfirmSubmitsOnceAndCancelReturnsToStart()
    {
        var root = document.rootVisualElement;
        var start = root.Q<Button>("start");
        var settingsButton = root.Q<Button>("settings");
        Assert.That(root.panel.focusController.focusedElement, Is.EqualTo(start));

        Assert.That(eventSystem.currentInputModule, Is.TypeOf<InputSystemUIInputModule>());
        var moveEventCount = 0;
        root.RegisterCallback<NavigationMoveEvent>(_ => moveEventCount++, TrickleDown.TrickleDown);
        input.Press(gamepad.dpad.down);
        yield return null;
        yield return null;
        Assert.That(root.panel.focusController.focusedElement, Is.EqualTo(settingsButton));
        Assert.That(moveEventCount, Is.EqualTo(1), "One D-pad direction press should send one move event.");
        input.Release(gamepad.dpad.down);
        yield return null;
        input.Press(gamepad.dpad.up);
        yield return null;
        Assert.That(root.panel.focusController.focusedElement, Is.EqualTo(start));
        input.Release(gamepad.dpad.up);
        yield return null;
        input.Press(gamepad.dpad.down);
        yield return null;
        input.Release(gamepad.dpad.down);
        yield return null;

        Assert.That(root.panel.focusController.focusedElement, Is.EqualTo(settingsButton));
        var submitEventCount = 0;
        settingsButton.RegisterCallback<NavigationSubmitEvent>(_ => submitEventCount++, TrickleDown.TrickleDown);
        input.Press(gamepad.buttonSouth);
        yield return null;
        yield return null;
        Assert.That(submitEventCount, Is.EqualTo(1), "One Confirm press should send one submit event.");
        Assert.That(settings, Is.EqualTo(1), "One Confirm press should invoke the selected action once.");
        Assert.That(document.rootVisualElement.Q<Button>("back"), Is.Not.Null);
        Assert.That(document.rootVisualElement.panel.focusController.focusedElement, Is.EqualTo(document.rootVisualElement.Q<Button>("back")));

        input.Release(gamepad.buttonSouth);
        yield return null;
        input.Press(gamepad.buttonEast);
        yield return null;
        Assert.That(document.rootVisualElement.Q<Button>("start"), Is.Not.Null, "Cancel/Back should return to the main menu.");
        Assert.That(document.rootVisualElement.panel.focusController.focusedElement, Is.EqualTo(document.rootVisualElement.Q<Button>("start")));
        input.Release(gamepad.buttonEast);
        yield return null;
        Assert.That(settings, Is.EqualTo(1), "The navigation event must not be processed twice.");
    }

    [UnityTest]
    public IEnumerator AnalogStickNavigatesAndKeyboardStillSubmitsThroughEventSystem()
    {
        var root = document.rootVisualElement;
        input.Set(gamepad.leftStick, new Vector2(0, -1));
        yield return null;
        yield return null;
        Assert.That(root.panel.focusController.focusedElement, Is.EqualTo(root.Q<Button>("settings")));
        input.Set(gamepad.leftStick, Vector2.zero);
        yield return null;
        input.Press(keyboard.enterKey);
        yield return null;
        Assert.That(settings, Is.EqualTo(1));
        Assert.That(document.rootVisualElement.Q<Button>("back"), Is.Not.Null);
    }

    [UnityTest]
    public IEnumerator VirtualMouseHoverAndClickReachUiToolkitThroughInputModule()
    {
        var root = document.rootVisualElement;
        var settingsButton = root.Q<Button>("settings");
        var pointerEnterCount = 0;
        var pointerLeaveCount = 0;
        settingsButton.RegisterCallback<PointerEnterEvent>(_ => pointerEnterCount++);
        settingsButton.RegisterCallback<PointerLeaveEvent>(_ => pointerLeaveCount++);

        input.Set(mouse.position, ToScreenPosition(settingsButton.worldBound.center));
        yield return null;
        yield return null;
        Assert.That(pointerEnterCount, Is.EqualTo(1),
            $"InputSystemUIInputModule should route pointer enter to the Settings button. Screen={Screen.width}x{Screen.height}; " +
            $"mouse={mouse.position.ReadValue()}; panel={root.panel.visualTree.worldBound}; button={settingsButton.worldBound}; " +
            $"pointAction={eventSystem.currentInputModule.GetComponent<InputSystemUIInputModule>().point?.action?.enabled}");
        Assert.That(settingsButton.resolvedStyle.backgroundColor, Is.EqualTo(new Color(0xD5 / 255f, 0x9B / 255f, 0x62 / 255f, 1f)),
            "The button's visible hover style should be applied by UI Toolkit.");

        input.Set(mouse.position, new Vector2(4, 4));
        yield return null;
        yield return null;
        Assert.That(pointerLeaveCount, Is.EqualTo(1), "Moving the virtual pointer away should send one UI Toolkit PointerLeaveEvent.");
        Assert.That(settingsButton.resolvedStyle.backgroundColor, Is.EqualTo(new Color(0x30 / 255f, 0x3A / 255f, 0x4D / 255f, 1f)),
            "The hover style should clear after the pointer leaves the control.");

        input.Set(mouse.position, ToScreenPosition(settingsButton.worldBound.center));
        yield return null;
        input.Press(mouse.leftButton);
        yield return null;
        input.Release(mouse.leftButton);
        yield return null;
        yield return null;
        Assert.That(settings, Is.EqualTo(1), "The click should invoke the Settings action once.");
        Assert.That(document.rootVisualElement.Q<Button>("back"), Is.Not.Null);

        var back = document.rootVisualElement.Q<Button>("back");
        input.Set(mouse.position, ToScreenPosition(back.worldBound.center));
        yield return null;
        input.Press(mouse.leftButton);
        yield return null;
        input.Release(mouse.leftButton);
        yield return null;
        Assert.That(document.rootVisualElement.Q<Button>("start"), Is.Not.Null, "Mouse click on Back should return to the main menu.");
    }

    [UnityTest]
    public IEnumerator EscapeAndControllerStartTogglePauseAndResume()
    {
        input.Press(keyboard.enterKey);
        yield return null;
        Assert.That(document.rootVisualElement.Q<Label>(null, "game-title")?.text, Is.EqualTo("Demo Gameplay"));
        input.Release(keyboard.enterKey);
        yield return null;
        input.Press(keyboard.escapeKey);
        yield return null;
        Assert.That(document.rootVisualElement.Q<Button>("resume"), Is.Not.Null);
        Assert.That(host.GetComponent<InputPauseAdapter>().IsPaused, Is.True);
        input.Release(keyboard.escapeKey);
        yield return null;
        input.Press(keyboard.escapeKey);
        yield return null;
        Assert.That(document.rootVisualElement.Q<Label>(null, "game-title")?.text, Is.EqualTo("Demo Gameplay"));
        input.Release(keyboard.escapeKey);
        yield return null;
        input.Press(gamepad.startButton);
        yield return null;
        Assert.That(document.rootVisualElement.Q<Button>("resume"), Is.Not.Null);
        input.Release(gamepad.startButton);
        yield return null;
        input.Press(gamepad.startButton);
        yield return null;
        Assert.That(document.rootVisualElement.Q<Label>(null, "game-title")?.text, Is.EqualTo("Demo Gameplay"));
        Assert.That(controller, Is.Not.Null);
    }

    [UnityTest]
    public IEnumerator GamepadNavigatesSaveSlotsAndSubmitsASelection()
    {
        ConfigureSaveScreens();

        controller.ShowMainMenu();
        controller.OpenPauseMenu();
        var resume = document.rootVisualElement.Q<Button>("resume");
        Assert.That(document.rootVisualElement.panel.focusController.focusedElement, Is.EqualTo(resume));
        input.Press(gamepad.dpad.down);
        yield return null;
        Assert.That(document.rootVisualElement.panel.focusController.focusedElement,
            Is.EqualTo(document.rootVisualElement.Q<Button>("save")));
        input.Release(gamepad.dpad.down);
        yield return null;

        input.Press(gamepad.buttonSouth);
        yield return null;
        yield return null;
        Assert.That(document.rootVisualElement.Q<VisualElement>("save-game"), Is.Not.Null);
        input.Release(gamepad.buttonSouth);
        yield return null;
        var first = document.rootVisualElement.Q<Button>("save-slot-1");
        var second = document.rootVisualElement.Q<Button>("save-slot-2");
        Assert.That(second.enabledInHierarchy, Is.True, "An empty slot must accept Save input.");
        Assert.That(document.rootVisualElement.panel.focusController.focusedElement, Is.EqualTo(first));
        input.Press(gamepad.dpad.down);
        yield return null;
        Assert.That(document.rootVisualElement.panel.focusController.focusedElement, Is.EqualTo(second));
        input.Release(gamepad.dpad.down);
        yield return null;
        Assert.That(document.rootVisualElement.panel.focusController.focusedElement, Is.EqualTo(second),
            "Releasing navigation input should preserve the selected save slot.");
        var submitTarget = "none";
        document.rootVisualElement.RegisterCallback<NavigationSubmitEvent>(evt => submitTarget = (evt.target as VisualElement)?.name ?? "non-visual",
            TrickleDown.TrickleDown);
        input.Press(gamepad.buttonSouth);
        yield return null;
        yield return null;
        Assert.That(submitTarget, Is.EqualTo("save-slot-2"), "Gamepad Confirm should submit the focused slot.");
        Assert.That(saveAdapter.LastSavedSlot, Is.EqualTo(2));

        // Saving refreshes the dynamic list and restores Slot 1 focus. Three downward moves
        // must reach the separate Back control after traversing the three slots.
        for (var move = 0; move < 3; move++)
        {
            input.Press(gamepad.dpad.down);
            yield return null;
            yield return null;
            input.Release(gamepad.dpad.down);
            yield return null;
        }
        Assert.That(document.rootVisualElement.panel.focusController.focusedElement,
            Is.EqualTo(document.rootVisualElement.Q<Button>("back")),
            "Controller Down navigation must move from the final save slot to Back.");
    }

    [UnityTest]
    public IEnumerator KeyboardDownCanReachBackOnSaveScreen()
    {
        ConfigureSaveScreens();
        saveAdapter.Save(1);
        saveAdapter.Save(2);
        saveAdapter.Save(3);
        controller.ShowMainMenu();
        controller.OpenPauseMenu();
        input.Press(keyboard.downArrowKey);
        yield return null;
        yield return null;
        Assert.That(document.rootVisualElement.panel.focusController.focusedElement,
            Is.EqualTo(document.rootVisualElement.Q<Button>("save")));
        input.Release(keyboard.downArrowKey);
        yield return null;

        input.Press(keyboard.enterKey);
        yield return null;
        input.Release(keyboard.enterKey);
        yield return null;
        yield return null;
        Assert.That(document.rootVisualElement.Q<VisualElement>("save-game"), Is.Not.Null);
        yield return AssertOrderedSaveLoadArrowNavigation();
        Assert.That(document.rootVisualElement.panel.focusController.focusedElement,
            Is.EqualTo(document.rootVisualElement.Q<Button>("back")),
            "Keyboard Down navigation must move from the final save slot to Back.");
        input.Press(keyboard.enterKey);
        yield return null;
        Assert.That(document.rootVisualElement.Q<Button>("resume"), Is.Not.Null,
            "Keyboard Confirm on Back should return to the originating Pause Menu.");

    }

    [UnityTest]
    public IEnumerator KeyboardDownCanReachBackOnLoadScreen()
    {
        ConfigureSaveScreens();
        saveAdapter.Save(1);
        saveAdapter.Save(2);
        saveAdapter.Save(3);
        controller.ShowMainMenu();
        controller.OpenPauseMenu();
        var loadButton = document.rootVisualElement.Q<Button>("load");
        Assert.That(loadButton, Is.Not.Null);
        loadButton.Focus();
        using (var submit = NavigationSubmitEvent.GetPooled()) loadButton.SendEvent(submit);
        yield return null;
        yield return null;
        Assert.That(document.rootVisualElement.Q<VisualElement>("load-game"), Is.Not.Null);
        yield return AssertOrderedSaveLoadArrowNavigation();
        Assert.That(document.rootVisualElement.panel.focusController.focusedElement,
            Is.EqualTo(document.rootVisualElement.Q<Button>("back")),
            "Keyboard Down navigation must move from the final load slot to Back.");
        input.Press(keyboard.enterKey);
        yield return null;
        Assert.That(document.rootVisualElement.Q<Button>("resume"), Is.Not.Null,
            "Keyboard Confirm on Load Back should return to the originating Pause Menu.");
    }

    [UnityTest]
    public IEnumerator OverwriteDialogKeepsKeyboardFocusInsideUntilChoice()
    {
        ConfigureSaveScreens();
        saveAdapter.Save(1);
        controller.ShowMainMenu();
        controller.OpenPauseMenu();
        var root = document.rootVisualElement;
        var save = root.Q<Button>("save");
        save.Focus();
        using (var submit = NavigationSubmitEvent.GetPooled()) save.SendEvent(submit);
        yield return null;
        yield return null;

        var slot = root.Q<Button>("save-slot-1");
        using (var submit = NavigationSubmitEvent.GetPooled()) slot.SendEvent(submit);
        yield return null;
        Assert.That(root.Q<VisualElement>("overwrite-host").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
        var confirm = root.Q<Button>("overwrite-confirm");
        var cancel = root.Q<Button>("overwrite-cancel");
        Assert.That(root.panel.focusController.focusedElement, Is.EqualTo(cancel),
            "The overwrite dialog should start on the safe Cancel choice.");
        Assert.That(root.Q<Button>("back").enabledInHierarchy, Is.False,
            "The screen behind the modal must be disabled while the decision is open.");

        input.Press(keyboard.tabKey);
        yield return null;
        input.Release(keyboard.tabKey);
        yield return null;
        Assert.That(root.panel.focusController.focusedElement, Is.EqualTo(confirm).Or.EqualTo(cancel),
            "Tab must keep keyboard focus within the overwrite dialog.");
        cancel.Focus();

        yield return PressArrow(true);
        Assert.That(root.panel.focusController.focusedElement, Is.EqualTo(confirm));
        yield return PressArrow(true);
        Assert.That(root.panel.focusController.focusedElement, Is.EqualTo(cancel));
        yield return PressArrow(false);
        Assert.That(root.panel.focusController.focusedElement, Is.EqualTo(confirm));
        Assert.That(root.Q<Button>("save-slot-1").enabledInHierarchy, Is.False,
            "Directional navigation must not move focus to a slot behind the modal.");

        // Cancel closes the dialog, restores the original slot focus, and re-enables the screen.
        cancel.Focus();
        input.Press(keyboard.enterKey);
        yield return null;
        input.Release(keyboard.enterKey);
        yield return null;
        Assert.That(root.Q<VisualElement>("overwrite-host").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
        Assert.That(saveAdapter.SaveCount, Is.EqualTo(1), "Cancel must not overwrite the save.");
        Assert.That(root.Q<Button>("save-slot-1").enabledInHierarchy, Is.True);
        Assert.That(root.panel.focusController.focusedElement, Is.EqualTo(root.Q<Button>("save-slot-1")),
            "Cancel should return focus to the selected save slot.");

        var occupiedSlot = root.Q<Button>("save-slot-1");
        using (var submit = NavigationSubmitEvent.GetPooled()) occupiedSlot.SendEvent(submit);
        yield return null;
        Assert.That(root.panel.focusController.focusedElement, Is.EqualTo(cancel));
        yield return PressArrow(false);
        Assert.That(root.panel.focusController.focusedElement, Is.EqualTo(confirm));
        input.Press(keyboard.enterKey);
        yield return null;
        input.Release(keyboard.enterKey);
        yield return null;
        Assert.That(saveAdapter.SaveCount, Is.EqualTo(2), "Confirm should execute the overwrite exactly once.");
        Assert.That(saveAdapter.LastSavedSlot, Is.EqualTo(1));
        Assert.That(root.Q<VisualElement>("overwrite-host").resolvedStyle.display, Is.EqualTo(DisplayStyle.None),
            "Choosing Overwrite Save should close the dialog.");
    }

    private IEnumerator AssertOrderedSaveLoadArrowNavigation()
    {
        var root = document.rootVisualElement;
        var first = root.Q<Button>("save-slot-1");
        var second = root.Q<Button>("save-slot-2");
        var third = root.Q<Button>("save-slot-3");
        var back = root.Q<Button>("back");
        Assert.That(root.panel.focusController.focusedElement, Is.EqualTo(first),
            "Save/Load should initially focus Slot 1 without requiring Tab.");

        first.Blur();
        yield return PressArrow(true);
        Assert.That(root.panel.focusController.focusedElement, Is.EqualTo(first),
            "Down should restore focus to Slot 1 if a screen transition left focus unset.");

        yield return PressArrow(true);
        Assert.That(root.panel.focusController.focusedElement, Is.EqualTo(second), "Down from Slot 1 should move to Slot 2.");
        yield return PressArrow(true);
        Assert.That(root.panel.focusController.focusedElement, Is.EqualTo(third), "Down from Slot 2 should move to Slot 3.");
        yield return PressArrow(true);
        Assert.That(root.panel.focusController.focusedElement, Is.EqualTo(back), "Down from Slot 3 should move to Back.");
        yield return PressArrow(true);
        Assert.That(root.panel.focusController.focusedElement, Is.EqualTo(first), "Down from Back should wrap to Slot 1.");

        yield return PressArrow(false);
        Assert.That(root.panel.focusController.focusedElement, Is.EqualTo(first), "Up from Slot 1 should not wrap.");
        third.Focus();
        yield return PressArrow(false);
        Assert.That(root.panel.focusController.focusedElement, Is.EqualTo(second), "Up from Slot 3 should move exactly one slot to Slot 2.");
        back.Focus();
    }

    private IEnumerator PressArrow(bool down)
    {
        input.Press(down ? keyboard.downArrowKey : keyboard.upArrowKey);
        yield return null;
        yield return null;
        input.Release(down ? keyboard.downArrowKey : keyboard.upArrowKey);
        yield return null;
    }

    private void ConfigureSaveScreens()
    {
        var type = typeof(MainMenuController);
        type.GetField("mainMenuScreen", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .SetValue(controller, Resources.Load<VisualTreeAsset>("TestSaveMainMenu"));
        type.GetField("pauseScreen", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .SetValue(controller, Resources.Load<VisualTreeAsset>("TestSavePauseMenu"));
        type.GetField("saveGameScreen", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .SetValue(controller, Resources.Load<VisualTreeAsset>("TestSaveScreen"));
        type.GetField("loadGameScreen", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .SetValue(controller, Resources.Load<VisualTreeAsset>("TestSaveScreen"));
        type.GetField("saveSlotTemplate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .SetValue(controller, Resources.Load<VisualTreeAsset>("TestSaveSlot"));
        type.GetField("overwriteConfirmation", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .SetValue(controller, Resources.Load<VisualTreeAsset>("TestOverwriteConfirmation"));
        saveAdapter = host.AddComponent<InputSaveAdapter>();
        type.GetField("gameSaveProvider", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .SetValue(controller, saveAdapter);
        type.GetField("gameSaves", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .SetValue(controller, saveAdapter);
    }

    private static Vector2 ToScreenPosition(Vector2 panelPosition) => new(panelPosition.x, Screen.height - panelPosition.y);
}
