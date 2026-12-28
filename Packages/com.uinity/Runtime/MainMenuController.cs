using System.Collections;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.EventSystems;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;

namespace UiNity
{
    /// <summary>Configures the generated menu document and delegates game actions.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class MainMenuController : MonoBehaviour
    {
        [SerializeField] private UIDocument document;
        [SerializeField] private MonoBehaviour actionProvider;
        [SerializeField] private VisualTreeAsset mainMenuScreen;
        [SerializeField] private bool quitOnRequest = true;
        [SerializeField] private VisualTreeAsset gameplayScreen;
        [SerializeField] private VisualTreeAsset settingsScreen;
        [SerializeField] private VisualTreeAsset pauseScreen;
        [SerializeField] private MonoBehaviour gameplayPauseProvider;
        [SerializeField] private MonoBehaviour gameSaveProvider;
        [SerializeField] private VisualTreeAsset saveGameScreen;
        [SerializeField] private VisualTreeAsset loadGameScreen;
        [SerializeField] private VisualTreeAsset saveSlotTemplate;
        [SerializeField] private VisualTreeAsset overwriteConfirmation;
        [SerializeField] private VisualTreeAsset gameplayHudScreen;
        [SerializeField] private MonoBehaviour gameplayHudProvider;
        [SerializeField] private MonoBehaviour settingsProvider;
        [SerializeField] private UiArtCatalog artCatalog;
        [SerializeField] private Texture2D sampleReplacementBackground;
        private bool sampleArtReplacementEnabled;
        private IGameplayPauseAdapter gameplayPause;
        private IGameSaveAdapter gameSaves;
        private bool settingsReturnToPause;
        private bool pauseMenuOpen;
        private bool saveScreenIsSaving;
        private string saveScreenOrigin;
        private int overwriteSlot;
        private IGameplayHudAdapter hudAdapter;
        private ISettingsAdapter settingsAdapter;
        private SettingsSession settingsSession;
        private Action<GameplayHudState> hudChanged;
        private Button overwriteSlotButton;
        private EventCallback<NavigationMoveEvent> saveLoadNavigationCallback;
        private VisualElement gameplayRoot;
        private int pauseInputHandledFrame = -1;
        private IMenuActions actions;
        private InputAction pauseInput;

        private void Awake()
        {
            if (document == null) document = GetComponent<UIDocument>();
            if (artCatalog == null) artCatalog = Resources.Load<UiArtCatalog>("UiNityArt/UiNityArtCatalog");
            if (sampleReplacementBackground == null) sampleReplacementBackground = Resources.Load<Texture2D>("UiNityArt/sample-replacement-background");
            actions = actionProvider as IMenuActions;
            gameplayPause = gameplayPauseProvider as IGameplayPauseAdapter;
            hudAdapter = gameplayHudProvider as IGameplayHudAdapter;
            settingsAdapter = settingsProvider as ISettingsAdapter;
            hudChanged = state =>
            {
                var host = document != null ? document.rootVisualElement.Q<VisualElement>("gameplay-hud-host") : null;
                if (host != null) RenderHud(host, state);
            };
            if (hudAdapter != null) hudAdapter.StateChanged += hudChanged;
            gameSaves = gameSaveProvider as IGameSaveAdapter;
            pauseInput = new InputAction("uiNityPause", InputActionType.Button);
            pauseInput.AddBinding("<Keyboard>/escape");
            pauseInput.AddBinding("<Gamepad>/start");
            pauseInput.performed += _ => HandlePauseInput();
            if (actionProvider != null && actions == null)
                Debug.LogError("Action provider must implement IMenuActions.", actionProvider);
        }

        private IEnumerator Start()
        {
            yield return null;
            if (this == null || document == null) yield break;
            LoadCommittedSettings();
            // The EventSystem creates the UI Toolkit panel handler during Start. The menu can
            // focus its first control in OnEnable before that bridge exists, so synchronize
            // the EventSystem selection as soon as the handler is available.
            for (var frame = 0; frame < 3; frame++)
            {
                if (document == null || document.rootVisualElement == null) yield break;
                if (SynchronizeFocusedPanelSelection(document.rootVisualElement.panel)) yield break;
                yield return null;
            }
        }

        private void OnEnable()
        {
            pauseInput?.Enable();
            ShowMainMenu();
        }

        private void OnDisable() => pauseInput?.Disable();
        private void OnDestroy()
        {
            pauseInput?.Dispose();
            if (hudAdapter != null && hudChanged != null) hudAdapter.StateChanged -= hudChanged;
        }

        private void HandlePauseInput()
        {
            pauseInputHandledFrame = Time.frameCount;
            if (CurrentScreenName() == "settings")
            {
                var root = document != null ? document.rootVisualElement : null;
                if (DisplaySettingsConfirmation.IsOpen(root)) DisplaySettingsConfirmation.Cancel(root);
                settingsSession?.Cancel(); CloseSettings();
            }
            else if (CurrentScreenName() == "save-game" || CurrentScreenName() == "load-game")
            {
                if (IsOverwriteOpen(document.rootVisualElement))
                    CancelOverwriteConfirmation();
                else CloseSaveLoad();
            }
            else if (pauseMenuOpen)
                ResumeGame();
            else if (document.rootVisualElement.Q<VisualElement>("gameplay") != null)
                OpenPauseMenu();
        }

        public void ShowMainMenu()
        {
            pauseMenuOpen = false;
            settingsReturnToPause = false;
            if (gameplayPause != null && gameplayPause.IsPaused) gameplayPause.SetPaused(false);
            LoadCommittedSettings();
            var root = document.rootVisualElement;
            ClearSaveLoadDirectionalNavigation(root);
            root.Clear();
            root.Add(LoadScreen(mainMenuScreen, "main-menu"));
            BindScreenArtwork(root, "main-menu");
            AddSampleArtToggle(root);
            var start = root.Q<Button>("start");
            var settings = root.Q<Button>("settings");
            var quit = root.Q<Button>("quit");
            var continueButton = root.Q<Button>("continue");
            var loadButton = root.Q<Button>("load");
            var menuStatus = root.Q<Label>("menu-status");
            if (start == null || settings == null || quit == null)
            {
                Debug.LogError("Main menu UXML must define buttons named start, settings, and quit.");
                return;
            }
            start.clicked += () =>
            {
                actions?.StartGame();
                if (gameplayPause != null && gameplayPause.IsPaused) gameplayPause.SetPaused(false);
                gameplayPause?.ResetSession();
                pauseMenuOpen = false;
                ShowGameplay();
            };
            settings.clicked += () =>
            {
                actions?.OpenSettings();
                settingsReturnToPause = false;
                ShowSettings();
            };
            var slots = GetSaveSlots(out var slotError);
            var latestSlot = LatestAvailableSlot(slots);
            if (continueButton != null)
            {
                continueButton.SetEnabled(gameSaves != null && latestSlot.HasValue);
                continueButton.clicked += () => ContinueGame(menuStatus);
            }
            if (loadButton != null)
            {
                loadButton.SetEnabled(gameSaves != null && loadGameScreen != null && saveSlotTemplate != null);
                loadButton.clicked += () => OpenSaveLoad(false);
            }
            if (!string.IsNullOrEmpty(slotError)) SetStatus(menuStatus, slotError, true);
            quit.clicked += () =>
            {
                actions?.QuitGame();
                if (quitOnRequest) QuitApplication();
            };
            FocusFirstButton(root);
        }

        private void LoadCommittedSettings()
        {
            if (settingsAdapter == null) return;
            try
            {
                var definitions = settingsAdapter.Settings;
                if (definitions == null) return;
                settingsSession = new SettingsSession(definitions, settingsAdapter.Store);
                settingsAdapter.ApplyCommittedValues(settingsSession.CommittedValues);
            }
            catch (Exception exception) { Debug.LogError("Unable to load committed Settings: " + exception.Message, this); }
        }

        private static VisualElement LoadScreen(VisualTreeAsset source, string screenName)
        {
            var root = CreateScreenContainer(screenName);
            if (source == null)
            {
                Debug.LogError($"Missing VisualTreeAsset for screen '{screenName}'.");
                return root;
            }
            source.CloneTree(root);
            return root;
        }

        private void ShowSettings()
        {
            settingsReturnToPause = IsShowingPause();
            ShowScreen(settingsScreen, "settings");
            if (settingsAdapter != null)
            {
                try
                {
                    settingsSession = new SettingsSession(settingsAdapter.Settings, settingsAdapter.Store);
                    settingsAdapter.ApplyCommittedValues(settingsSession.CommittedValues);
                    SettingsScreenPresenter.Bind(document.rootVisualElement, settingsSession, settingsAdapter,
                        () => { settingsSession.Cancel(); CloseSettings(); });
                    BindScreenArtwork(document.rootVisualElement, "settings");
                }
                catch (Exception exception) { Debug.LogError("Unable to initialize Settings: " + exception.Message, this); }
            }
            var back = document.rootVisualElement.Q<Button>("back");
            if (back != null && settingsAdapter == null) back.clicked += CloseSettings;
            else if (back == null) Debug.LogError("Settings UXML must define a button named back.");
            var settingsRoot = document.rootVisualElement.Q<VisualElement>("settings");
            settingsRoot?.RegisterCallback<NavigationCancelEvent>(evt =>
            {
                evt.StopPropagation();
                if (pauseInputHandledFrame != Time.frameCount) { settingsSession?.Cancel(); CloseSettings(); }
            });
            FocusFirstButton(document.rootVisualElement);
        }

        public void OpenPauseMenu()
        {
            if (pauseMenuOpen) return;
            gameplayPause?.SetPaused(true);
            pauseMenuOpen = true;
            ShowScreen(pauseScreen, "pause-menu");
            var root = document.rootVisualElement;
            BindScreenArtwork(root, "pause");
            var resume = root.Q<Button>("resume");
            var settings = root.Q<Button>("settings");
            var mainMenu = root.Q<Button>("main-menu");
            var save = root.Q<Button>("save");
            var load = root.Q<Button>("load");
            var quit = root.Q<Button>("quit");
            if (resume != null) resume.clicked += ResumeGame;
            if (settings != null) settings.clicked += ShowSettings;
            if (save != null)
            {
                save.SetEnabled(gameSaves != null && saveGameScreen != null && saveSlotTemplate != null);
                save.clicked += () => OpenSaveLoad(true);
            }
            if (load != null)
            {
                load.SetEnabled(gameSaves != null && loadGameScreen != null && saveSlotTemplate != null);
                load.clicked += () => OpenSaveLoad(false);
            }
            if (mainMenu != null) mainMenu.clicked += () =>
            {
                gameplayPause?.SetPaused(false);
                gameplayPause?.ResetSession();
                ShowMainMenu();
            };
            if (quit != null) quit.clicked += () =>
            {
                actions?.QuitGame();
                if (quitOnRequest) QuitApplication();
            };
            FocusFirstButton(root);
        }

        public void ResumeGame()
        {
            if (!pauseMenuOpen) return;
            pauseMenuOpen = false;
            gameplayPause?.SetPaused(false);
            ShowGameplay();
        }

        private void ShowGameplay(string statusMessage = null)
        {
            ShowScreen(gameplayScreen, "gameplay");
            gameplayRoot = document.rootVisualElement.Q<VisualElement>("gameplay");
            if (gameplayRoot != null) gameplayRoot.focusable = true;
            SetStatus(gameplayRoot?.Q<Label>("game-status"), statusMessage, false);
            if (gameplayHudScreen != null && hudAdapter != null)
            {
                var hud = new VisualElement { name = "gameplay-hud-host" };
                hud.style.position = Position.Absolute;
                hud.style.left = 0;
                hud.style.right = 0;
                hud.style.top = 0;
                hud.style.bottom = 0;
                gameplayHudScreen.CloneTree(hud);
                BindScreenArtwork(hud, "gameplay-hud");
                MakeHudReadOnly(hud);
                gameplayRoot?.Add(hud);
                RenderHud(hud, hudAdapter.CurrentState);
            }
            gameplayRoot?.Focus();
            SynchronizeFocusedPanelSelection(document.rootVisualElement.panel);
        }

        private static void MakeHudReadOnly(VisualElement element)
        {
            element.pickingMode = PickingMode.Ignore;
            element.focusable = false;
            foreach (var child in element.Children()) MakeHudReadOnly(child);
        }

        private static void RenderHud(VisualElement hud, GameplayHudState state)
        {
            void Label(string name, string value) { var element = hud.Q<Label>(name); if (element != null) element.text = value; }
            void Visible(string name, bool value) { var element = hud.Q<VisualElement>(name); if (element != null) element.style.display = value ? DisplayStyle.Flex : DisplayStyle.None; }
            Label("health-label", state.HealthLabel); Label("health-value", $"{state.Health:0} / {state.MaxHealth:0}");
            Label("resource-label", state.ResourceLabel); Label("resource-value", $"{state.Resource:0} / {state.MaxResource:0}");
            Label("counter-label", state.CounterLabel); Label("counter-value", state.Counter.ToString());
            Label("objective-text", state.Objective); Label("context-text", state.ContextPrompt);
            Visible("health-component", state.HealthVisible); Visible("resource-component", state.ResourceVisible);
            Visible("counter-component", state.CounterVisible); Visible("objective-component", state.ObjectiveVisible);
            Visible("context-component", state.ContextPromptVisible);
            var health = hud.Q<VisualElement>("health-fill"); if (health != null) health.style.width = Length.Percent(state.MaxHealth <= 0 ? 0 : 100 * state.Health / state.MaxHealth);
            var resource = hud.Q<VisualElement>("resource-fill"); if (resource != null) resource.style.width = Length.Percent(state.MaxResource <= 0 ? 0 : 100 * state.Resource / state.MaxResource);
        }

        private void CloseSettings()
        {
            if (settingsReturnToPause)
            {
                pauseMenuOpen = false;
                OpenPauseMenu();
            }
            else ShowMainMenu();
        }

        private void ContinueGame(Label status)
        {
            var latest = LatestAvailableSlot(GetSaveSlots(out var error));
            if (!latest.HasValue)
            {
                SetStatus(status, string.IsNullOrEmpty(error) ? "No valid save is available." : error, true);
                return;
            }
            var result = SafeLoad(latest.Value);
            if (!result.Succeeded)
            {
                SetStatus(status, result.Message, true);
                return;
            }
            gameplayPause?.SetPaused(false);
            ShowGameplay(result.Message);
        }

        private void OpenSaveLoad(bool saving)
        {
            saveScreenOrigin = CurrentScreenName();
            if (saveScreenOrigin != "main-menu" && saveScreenOrigin != "pause-menu")
                saveScreenOrigin = pauseMenuOpen ? "pause-menu" : "main-menu";
            saveScreenIsSaving = saving;
            var screen = saving ? saveGameScreen : loadGameScreen;
            ShowScreen(screen, saving ? "save-game" : "load-game");
            var root = document.rootVisualElement;
            BindScreenArtwork(root, saving ? "save" : "load");
            var back = root.Q<Button>("back");
            if (back != null) back.clicked += CloseSaveLoad;
            var saveStatus = root.Q<Label>("save-status");
            var slotsRoot = root.Q<VisualElement>("save-slots");
            if (slotsRoot == null || saveSlotTemplate == null || gameSaves == null)
            {
                SetStatus(saveStatus, "Save data is unavailable.", true);
                FocusFirstButton(root);
                return;
            }

            slotsRoot.Clear();
            var slots = GetSaveSlots(out var queryError);
            for (var slot = 1; slot <= 3; slot++)
            {
                var row = new VisualElement();
                saveSlotTemplate.CloneTree(row);
                BindScreenArtwork(row, "save-slot");
                slotsRoot.Add(row);
                var slotInfo = slots.FirstOrDefault(item => item.Slot == slot);
                var title = row.Q<Label>("slot-title");
                var metadata = row.Q<Label>("slot-metadata");
                var select = row.Q<Button>("save-slot-select");
                if (title != null) title.text = $"Slot {slot}";
                if (select != null) select.name = $"save-slot-{slot}";
                if (slotInfo.State == GameSaveSlotState.Available)
                {
                    var saved = DateTimeOffset.FromUnixTimeSeconds(Math.Max(0, slotInfo.SavedAtUnixSeconds)).ToLocalTime();
                    var playtime = string.IsNullOrEmpty(slotInfo.Playtime) ? "" : " · " + slotInfo.Playtime;
                    if (metadata != null) metadata.text = $"Saved {saved:g}{playtime}";
                    if (select != null) select.text = saving ? "Save to Slot" : "Load Slot";
                }
                else if (slotInfo.State == GameSaveSlotState.Corrupted)
                {
                    if (metadata != null) metadata.text = string.IsNullOrEmpty(slotInfo.ErrorMessage)
                        ? "Save data is corrupted" : slotInfo.ErrorMessage;
                    if (select != null)
                    {
                        select.text = saving ? "Replace Corrupt Save" : "Corrupted Save";
                        select.SetEnabled(saving);
                    }
                }
                else
                {
                    if (metadata != null) metadata.text = "Empty slot";
                    if (select != null) select.text = saving ? "Save to Slot" : "Empty Slot";
                    if (select != null && !saving) select.SetEnabled(false);
                }
                var selectedSlot = slot;
                if (select != null) select.clicked += () => SelectSaveSlot(selectedSlot, select, slotInfo, saveStatus);
            }
            SetStatus(saveStatus, queryError, !string.IsNullOrEmpty(queryError));
            if (saving) AttachOverwriteDialog(root);
            var saveRoot = root.Q<VisualElement>(saving ? "save-game" : "load-game");
            ConfigureSaveLoadDirectionalNavigation(saveRoot, root, slotsRoot);
            saveRoot?.RegisterCallback<NavigationCancelEvent>(evt =>
            {
                evt.StopPropagation();
                if (pauseInputHandledFrame != Time.frameCount)
                {
                    if (IsOverwriteOpen(root))
                        CancelOverwriteConfirmation();
                    else CloseSaveLoad();
                }
            });
            FocusFirstSaveSlotOrBack(root, saving);
            // Reassert focus after the newly-cloned screen has completed attachment/layout.
            // This makes keyboard navigation start on a visible slot without requiring Tab.
            root.schedule.Execute(() =>
            {
                var activeScreen = root.Q<VisualElement>(saving ? "save-game" : "load-game");
                if (activeScreen != null) FocusFirstSaveSlotOrBack(root, saving);
            }).ExecuteLater(0);
        }

        private void ConfigureSaveLoadDirectionalNavigation(VisualElement screen, VisualElement root,
            VisualElement slotsRoot)
        {
            if (screen == null || slotsRoot == null) return;
            var controls = slotsRoot.Query<Button>().ToList()
                .Where(button => button.enabledInHierarchy).ToList();
            var back = root.Q<Button>("back");
            if (back != null && back.enabledInHierarchy) controls.Add(back);
            if (controls.Count < 2) return;

            // Save slots live inside cloned row containers, while Back is a sibling of the list.
            // Keep Up/Down navigation deterministic across that template boundary and varying
            // slot metadata/layout widths instead of relying on spatial focus heuristics. Use
            // the same NavigationMoveEvent path for keyboard and controller input so one key
            // press cannot be applied once as a key event and again as a navigation event.
            ClearSaveLoadDirectionalNavigation(root);
            saveLoadNavigationCallback = evt =>
            {
                if (evt.direction != NavigationMoveEvent.Direction.Up
                    && evt.direction != NavigationMoveEvent.Direction.Down) return;
                if (IsOverwriteOpen(root))
                {
                    MoveOverwriteFocus(root, evt.direction == NavigationMoveEvent.Direction.Down);
                    root.panel?.focusController?.IgnoreEvent(evt);
                    evt.StopPropagation();
                    return;
                }
                MoveSaveLoadFocus(controls, root, evt.direction == NavigationMoveEvent.Direction.Down);
                // The explicit order below is authoritative. Prevent the default visual
                // neighbor search from moving focus a second time after this callback.
                root.panel?.focusController?.IgnoreEvent(evt);
                evt.StopPropagation();
            };
            root.RegisterCallback(saveLoadNavigationCallback);
        }

        private static void MoveOverwriteFocus(VisualElement root, bool down)
        {
            var controls = new List<Button>
            {
                root.Q<Button>("overwrite-confirm"),
                root.Q<Button>("overwrite-cancel")
            }.Where(button => button != null && button.enabledInHierarchy).ToList();
            if (controls.Count == 0) return;
            var focused = root.panel?.focusController?.focusedElement as Button;
            var index = controls.IndexOf(focused);
            if (index < 0)
                index = controls.IndexOf(root.Q<Button>("overwrite-cancel"));
            if (index < 0) index = 0;
            var next = (index + (down ? 1 : controls.Count - 1)) % controls.Count;
            controls[next].Focus();
            SynchronizeFocusedPanelSelection(root.panel);
        }

        private void ClearSaveLoadDirectionalNavigation(VisualElement root)
        {
            if (root != null)
            {
                if (saveLoadNavigationCallback != null) root.UnregisterCallback(saveLoadNavigationCallback);
            }
            saveLoadNavigationCallback = null;
        }

        private static void MoveSaveLoadFocus(IReadOnlyList<Button> controls, VisualElement root, bool down)
        {
            var focused = root.panel?.focusController?.focusedElement as Button;
            var index = -1;
            for (var item = 0; item < controls.Count; item++)
                if (controls[item] == focused) { index = item; break; }
            // If focus was lost during a screen transition, the first Down starts at Slot 1
            // and the first Up starts at Back. The user never needs Tab to recover focus.
            if (index < 0)
            {
                controls[down ? 0 : controls.Count - 1].Focus();
                SynchronizeFocusedPanelSelection(root.panel);
                return;
            }
            if (!down && index == 0) return;
            var next = down ? (index + 1) % controls.Count : index - 1;
            controls[next].Focus();
            SynchronizeFocusedPanelSelection(root.panel);
        }

        private void AttachOverwriteDialog(VisualElement root)
        {
            var host = root.Q<VisualElement>("overwrite-host");
            if (host == null || overwriteConfirmation == null) return;
            host.Clear();
            host.style.display = DisplayStyle.None;
            // A cloned VisualTreeAsset may not inherit the generated screen's local stylesheets
            // across the nested template boundary. Make those styles explicit on the host so
            // the modal backdrop remains positioned and its buttons keep their shared styling.
            // ShowScreen clones the UXML onto its outer screen container. The UXML's
            // <Style> elements attach to that container rather than its inner named node.
            var screen = root.childCount == 0 ? root : root[0];
            if (screen != null)
                for (var index = 0; index < screen.styleSheets.count; index++)
                {
                    var styleSheet = screen.styleSheets[index];
                    if (!host.styleSheets.Contains(styleSheet)) host.styleSheets.Add(styleSheet);
                }
            overwriteConfirmation.CloneTree(host);
            BindScreenArtwork(host, "confirmation");
            if (root.Q<VisualElement>("overwrite-dialog") == null) return;
            var confirm = root.Q<Button>("overwrite-confirm");
            var cancel = root.Q<Button>("overwrite-cancel");
            if (confirm != null) confirm.clicked += ConfirmOverwrite;
            if (cancel != null) cancel.clicked += CancelOverwriteConfirmation;
        }

        private void SelectSaveSlot(int slot, Button button, GameSaveSlotMetadata info, Label status)
        {
            if (saveScreenIsSaving)
            {
                if (info.State == GameSaveSlotState.Available || info.State == GameSaveSlotState.Corrupted)
                {
                    overwriteSlot = slot;
                    overwriteSlotButton = button;
                    var copy = document.rootVisualElement.Q<Label>("confirmation-copy");
                    if (copy != null) copy.text = $"Replace the existing data in Slot {slot}?";
                    var host = document.rootVisualElement.Q<VisualElement>("overwrite-host");
                    if (host != null) host.style.display = DisplayStyle.Flex;
                    SetOverwriteBackgroundEnabled(document.rootVisualElement, false);
                    document.rootVisualElement.Q<Button>("overwrite-cancel")?.Focus();
                    SynchronizeFocusedPanelSelection(document.rootVisualElement.panel);
                }
                else SaveToSlot(slot, status);
            }
            else
            {
                if (info.State != GameSaveSlotState.Available)
                {
                    SetStatus(status, info.State == GameSaveSlotState.Corrupted
                        ? "This save is corrupted and cannot be loaded." : "This slot is empty.", true);
                    return;
                }
                LoadFromSlot(slot, status);
            }
        }

        private void ConfirmOverwrite()
        {
            var slot = overwriteSlot;
            HideOverwriteDialog();
            SaveToSlot(slot, document.rootVisualElement.Q<Label>("save-status"));
        }

        private void CancelOverwriteConfirmation()
        {
            var slotButton = overwriteSlotButton;
            HideOverwriteDialog();
            slotButton?.Focus();
            SynchronizeFocusedPanelSelection(document.rootVisualElement.panel);
        }

        private void HideOverwriteDialog()
        {
            var root = document.rootVisualElement;
            var host = root.Q<VisualElement>("overwrite-host");
            if (host != null) host.style.display = DisplayStyle.None;
            SetOverwriteBackgroundEnabled(root, true);
            overwriteSlot = 0;
            overwriteSlotButton = null;
        }

        private static void SetOverwriteBackgroundEnabled(VisualElement root, bool enabled)
        {
            var background = root.Q<VisualElement>("screen")?.Query<VisualElement>(className: "menu-card").First();
            background?.SetEnabled(enabled);
        }

        private static bool IsOverwriteOpen(VisualElement root)
            => root.Q<VisualElement>("overwrite-dialog") != null
                && root.Q<VisualElement>("overwrite-host")?.resolvedStyle.display == DisplayStyle.Flex;

        private void SaveToSlot(int slot, Label status)
        {
            var result = SafeSave(slot);
            if (result.Succeeded)
            {
                OpenSaveLoad(true);
                SetStatus(document.rootVisualElement.Q<Label>("save-status"), result.Message, false);
            }
            else SetStatus(status, result.Message, true);
        }

        private void LoadFromSlot(int slot, Label status)
        {
            var result = SafeLoad(slot);
            if (!result.Succeeded)
            {
                OpenSaveLoad(false);
                SetStatus(document.rootVisualElement.Q<Label>("save-status"), result.Message, true);
                return;
            }
            pauseMenuOpen = false;
            gameplayPause?.SetPaused(false);
            ShowGameplay(result.Message);
        }

        private void CloseSaveLoad()
        {
            HideOverwriteDialog();
            if (saveScreenOrigin == "pause-menu")
            {
                pauseMenuOpen = false;
                OpenPauseMenu();
            }
            else ShowMainMenu();
        }

        private IReadOnlyList<GameSaveSlotMetadata> GetSaveSlots(out string error)
        {
            error = null;
            if (gameSaves == null) return Array.Empty<GameSaveSlotMetadata>();
            try
            {
                return gameSaves.GetSaveSlots() ?? Array.Empty<GameSaveSlotMetadata>();
            }
            catch (Exception exception)
            {
                error = "Unable to read saves: " + exception.Message;
                return Array.Empty<GameSaveSlotMetadata>();
            }
        }

        private int? LatestAvailableSlot(IReadOnlyList<GameSaveSlotMetadata> slots)
        {
            var available = slots.Where(slot => slot.State == GameSaveSlotState.Available)
                .OrderByDescending(slot => slot.SavedAtUnixSeconds).FirstOrDefault();
            return available.Slot > 0 ? available.Slot : (int?)null;
        }

        private GameSaveResult SafeSave(int slot)
        {
            try { return gameSaves?.Save(slot) ?? GameSaveResult.Failure("Save data is unavailable."); }
            catch (Exception exception) { return GameSaveResult.Failure("Save failed: " + exception.Message); }
        }

        private GameSaveResult SafeLoad(int slot)
        {
            try { return gameSaves?.Load(slot) ?? GameSaveResult.Failure("Save data is unavailable."); }
            catch (Exception exception) { return GameSaveResult.Failure("Load failed: " + exception.Message); }
        }

        private static void SetStatus(Label status, string message, bool isError)
        {
            if (status == null) return;
            status.text = message ?? "";
            status.EnableInClassList("error", isError && !string.IsNullOrEmpty(message));
        }

        private static void FocusFirstSaveSlotOrBack(VisualElement root, bool saving)
        {
            var slots = root.Q<VisualElement>("save-slots");
            var buttons = slots?.Query<Button>().ToList() ?? new List<Button>();
            var first = buttons.FirstOrDefault(button => button.enabledInHierarchy);
            (first ?? root.Q<Button>("back"))?.Focus();
            SynchronizeFocusedPanelSelection(root.panel);
        }

        private bool IsShowingPause() => pauseMenuOpen;

        private string CurrentScreenName()
        {
            var root = document.rootVisualElement;
            return root.childCount == 0 ? null : root[0].name;
        }

        private void ShowScreen(VisualTreeAsset asset, string screenName)
        {
            var root = document.rootVisualElement;
            ClearSaveLoadDirectionalNavigation(root);
            root.Clear();
            if (asset == null)
            {
                Debug.LogError($"Missing VisualTreeAsset for screen '{screenName}'.");
                return;
            }
            var screen = CreateScreenContainer(screenName);
            asset.CloneTree(screen);
            root.Add(screen);
        }

        private void BindScreenArtwork(VisualElement root, string screen)
        {
            if (artCatalog == null || root == null) return;
            var surface = root.Q<VisualElement>(className: "screen") ?? root;
            switch (screen)
            {
                case "main-menu":
                    artCatalog.Bind(surface, "main_menu.background");
                    artCatalog.Bind(root.Q<VisualElement>(className: "menu-card"), "shared.panel");
                    var studioMark = new VisualElement { name = "studio-splash-mark" };
                    studioMark.style.position = Position.Absolute;
                    studioMark.style.left = 18;
                    studioMark.style.top = 18;
                    studioMark.style.width = 72;
                    studioMark.style.height = 72;
                    studioMark.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                    artCatalog.Bind(studioMark, "studio.splash_logo");
                    surface.Add(studioMark);
                    var logo = root.Q<Label>("game-title");
                    if (logo != null && artCatalog.Resolve("game.logo") != null)
                    {
                        artCatalog.Bind(logo, "game.logo");
                        logo.text = string.Empty;
                        logo.style.width = 420;
                        logo.style.height = 132;
                        logo.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                    }
                    break;
                case "pause":
                    artCatalog.Bind(surface, "pause.background");
                    artCatalog.Bind(root.Q<VisualElement>(className: "menu-card"), "shared.panel");
                    break;
                case "settings":
                    artCatalog.Bind(root.Q<VisualElement>(className: "settings-screen"), "settings.background");
                    artCatalog.Bind(root.Q<VisualElement>(className: "settings-card"), "shared.panel");
                    BindIfPresent(root, "setting-toggle", "toggle.off");
                    BindIfPresent(root, "setting-slider", "slider.track");
                    BindIfPresent(root, "setting-dropdown", "dropdown.background");
                    break;
                case "save": case "load":
                    artCatalog.Bind(surface, "save_load.background");
                    artCatalog.Bind(root.Q<VisualElement>(className: "save-card"), "shared.panel");
                    break;
                case "save-slot":
                    BindIfPresent(root, "save-slot", "shared.panel");
                    BindIfPresent(root, "save-slot-select", "button.primary", "button.hover");
                    break;
                case "confirmation":
                    artCatalog.Bind(root.Q<VisualElement>(className: "confirm-card"), "dialog.confirmation");
                    BindIfPresent(root, "overwrite-confirm", "button.primary", "button.hover");
                    BindIfPresent(root, "overwrite-cancel", "button.secondary", "button.hover");
                    break;
                case "gameplay-hud":
                    BindIfPresent(root, "health-card", "hud.health_bar");
                    BindIfPresent(root, "resource-card", "hud.resource_bar");
                    BindIfPresent(root, "counter-card", "hud.counter_icon");
                    BindIfPresent(root, "objective-card", "hud.objective_icon");
                    BindIfPresent(root, "context-card", "input.interaction_prompt");
                    break;
            }
            foreach (var button in root.Query<Button>().ToList())
            {
                var secondary = button.name == "back" || button.name.Contains("cancel");
                var key = secondary ? "button.secondary" : "button.primary";
                var focusedKey = button.name == "back" || button.name.Contains("cancel") ? "button.hover" : "button.hover";
                artCatalog.Bind(button, key);
                button.RegisterCallback<FocusInEvent>(_ => SetArt(button, focusedKey));
                button.RegisterCallback<FocusOutEvent>(_ => SetArt(button, key));
                button.RegisterCallback<PointerEnterEvent>(_ => SetArt(button, focusedKey));
                button.RegisterCallback<PointerLeaveEvent>(_ => SetArt(button, key));
            }
        }

        private void AddSampleArtToggle(VisualElement root)
        {
            if (artCatalog == null || sampleReplacementBackground == null) return;
            var screen = root.Q<VisualElement>(className: "screen") ?? root;
            var toggle = new Button { name = "sample-art-toggle", text = sampleArtReplacementEnabled ? "Sample Art: On" : "Sample Art: Off" };
            toggle.style.position = Position.Absolute;
            toggle.style.right = 16;
            toggle.style.bottom = 16;
            toggle.style.width = 190;
            toggle.style.height = 42;
            artCatalog.Bind(toggle, "button.secondary");
            toggle.clicked += () =>
            {
                sampleArtReplacementEnabled = !sampleArtReplacementEnabled;
                artCatalog.SetGameOverride("main_menu.background", sampleArtReplacementEnabled ? sampleReplacementBackground : null);
                artCatalog.Bind(screen, "main_menu.background");
                toggle.text = sampleArtReplacementEnabled ? "Sample Art: On" : "Sample Art: Off";
            };
            screen.Add(toggle);
        }

        private void BindIfPresent(VisualElement root, string className, string key)
        {
            foreach (var element in root.Query<VisualElement>(className: className).ToList()) artCatalog.Bind(element, key);
        }

        private void BindIfPresent(VisualElement root, string name, string key, string focusedKey)
        {
            var element = root.Q<VisualElement>(name);
            if (element == null) return;
            artCatalog.Bind(element, key);
            element.RegisterCallback<FocusInEvent>(_ => SetArt(element, focusedKey));
            element.RegisterCallback<FocusOutEvent>(_ => SetArt(element, key));
            element.RegisterCallback<PointerEnterEvent>(_ => SetArt(element, focusedKey));
            element.RegisterCallback<PointerLeaveEvent>(_ => SetArt(element, key));
        }

        private void SetArt(VisualElement element, string key)
        {
            var texture = artCatalog != null ? artCatalog.Resolve(key) : null;
            if (element != null && texture != null) element.style.backgroundImage = new StyleBackground(texture);
        }

        private static VisualElement CreateScreenContainer(string screenName)
        {
            var container = new VisualElement { name = screenName };
            container.style.flexGrow = 1;
            container.style.flexBasis = 0;
            return container;
        }

        private static void FocusFirstButton(VisualElement root)
        {
            var first = root.Query<Button>().First();
            first?.Focus();
            SynchronizeFocusedPanelSelection(root.panel);
        }

        private static bool SynchronizeFocusedPanelSelection(IPanel panel)
        {
            var eventSystem = EventSystem.current;
            if (eventSystem == null || panel == null) return false;
            var handlers = eventSystem.GetComponentsInChildren<PanelEventHandler>(true);
            foreach (var handler in handlers)
            {
                if (handler.panel != panel) continue;
                if (eventSystem.currentSelectedGameObject != handler.gameObject)
                    eventSystem.SetSelectedGameObject(handler.gameObject);
                return true;
            }
            return false;
        }

        private static void QuitApplication()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
