using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UiNity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

public class SaveLoadRuntimeTests
{
    private GameObject host;
    private UIDocument document;
    private MainMenuController controller;
    private FakeSaveAdapter saves;
    private FakePauseAdapter pause;

    private sealed class FakeSaveAdapter : MonoBehaviour, IGameSaveAdapter
    {
        private readonly Dictionary<int, GameSaveSlotMetadata> slots = new Dictionary<int, GameSaveSlotMetadata>();
        public int SaveCount { get; private set; }
        public int LoadCount { get; private set; }
        public int LastSavedSlot { get; private set; }
        public int LastLoadedSlot { get; private set; }

        public IReadOnlyList<GameSaveSlotMetadata> GetSaveSlots()
        {
            var result = new List<GameSaveSlotMetadata>();
            for (var slot = 1; slot <= 3; slot++)
                result.Add(slots.TryGetValue(slot, out var info)
                    ? info : new GameSaveSlotMetadata(slot, GameSaveSlotState.Empty));
            return result;
        }

        public GameSaveResult Save(int slot)
        {
            SaveCount++;
            LastSavedSlot = slot;
            slots[slot] = new GameSaveSlotMetadata(slot, GameSaveSlotState.Available, 2000 + SaveCount, "1m 0s");
            return GameSaveResult.Success($"Saved to Slot {slot}.");
        }

        public GameSaveResult Load(int slot)
        {
            LoadCount++;
            LastLoadedSlot = slot;
            return slots.TryGetValue(slot, out var info) && info.State == GameSaveSlotState.Available
                ? GameSaveResult.Success($"Loaded Slot {slot}.")
                : GameSaveResult.Failure("This save slot is empty.");
        }

        public void SetSlot(int slot, GameSaveSlotState state, long timestamp)
            => slots[slot] = new GameSaveSlotMetadata(slot, state, timestamp, "3m 10s");
    }

    private sealed class FakePauseAdapter : MonoBehaviour, IGameplayPauseAdapter
    {
        public bool IsPaused { get; private set; }
        public int ResetCount { get; private set; }
        public void SetPaused(bool paused) => IsPaused = paused;
        public void ResetSession() => ResetCount++;
    }

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        var panel = ScriptableObject.CreateInstance<PanelSettings>();
        panel.themeStyleSheet = Resources.Load<ThemeStyleSheet>("TestRuntimeTheme");
        host = new GameObject("uiNity Save/Load test");
        host.SetActive(false);
        document = host.AddComponent<UIDocument>();
        document.panelSettings = panel;
        document.visualTreeAsset = Resources.Load<VisualTreeAsset>("TestSaveMainMenu");
        controller = host.AddComponent<MainMenuController>();
        Set("document", document);
        Set("mainMenuScreen", document.visualTreeAsset);
        Set("settingsScreen", Resources.Load<VisualTreeAsset>("TestSettings"));
        Set("gameplayScreen", Resources.Load<VisualTreeAsset>("TestGameplay"));
        Set("pauseScreen", Resources.Load<VisualTreeAsset>("TestSavePauseMenu"));
        Set("saveGameScreen", Resources.Load<VisualTreeAsset>("TestSaveScreen"));
        Set("loadGameScreen", Resources.Load<VisualTreeAsset>("TestSaveScreen"));
        Set("saveSlotTemplate", Resources.Load<VisualTreeAsset>("TestSaveSlot"));
        Set("overwriteConfirmation", Resources.Load<VisualTreeAsset>("TestOverwriteConfirmation"));
        saves = host.AddComponent<FakeSaveAdapter>();
        pause = host.AddComponent<FakePauseAdapter>();
        Set("gameSaveProvider", saves);
        Set("gameplayPauseProvider", pause);
        Set("quitOnRequest", false);
        host.SetActive(true);
        yield return null;
    }

    private void Set(string field, object value)
        => typeof(MainMenuController).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(controller, value);

    private static void Submit(Button button)
    {
        Assert.That(button, Is.Not.Null);
        button.Focus();
        using (var evt = NavigationSubmitEvent.GetPooled()) button.SendEvent(evt);
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (host != null) Object.Destroy(host);
        yield return null;
    }

    [UnityTest]
    public IEnumerator ContinueIsDisabledWithoutSaveAndLoadsNewestValidSlot()
    {
        var continueButton = document.rootVisualElement.Q<Button>("continue");
        Assert.That(continueButton.enabledInHierarchy, Is.False);
        saves.SetSlot(1, GameSaveSlotState.Available, 100);
        saves.SetSlot(2, GameSaveSlotState.Available, 300);
        controller.ShowMainMenu();
        continueButton = document.rootVisualElement.Q<Button>("continue");
        Assert.That(continueButton.enabledInHierarchy, Is.True);
        Submit(continueButton);
        yield return null;
        Assert.That(saves.LastLoadedSlot, Is.EqualTo(2));
        Assert.That(document.rootVisualElement.Q<Label>("game-status").text, Is.EqualTo("Loaded Slot 2."));
        Assert.That(document.rootVisualElement.Q<Label>(null, "game-title")?.text, Is.EqualTo("Demo Gameplay"));
    }

    [UnityTest]
    public IEnumerator EmptySaveWritesAndOccupiedSaveRequiresConfirmOrCancel()
    {
        controller.OpenPauseMenu();
        Submit(document.rootVisualElement.Q<Button>("save"));
        yield return null;
        Assert.That(document.rootVisualElement.Q<VisualElement>("save-game"), Is.Not.Null);
        var slot = document.rootVisualElement.Q<Button>("save-slot-1");
        Assert.That(slot.enabledInHierarchy, Is.True);
        Submit(slot);
        yield return null;
        Assert.That(saves.SaveCount, Is.EqualTo(1));
        Assert.That(saves.LastSavedSlot, Is.EqualTo(1));
        Assert.That(document.rootVisualElement.Q<Label>("save-status").text, Is.EqualTo("Saved to Slot 1."));

        Submit(document.rootVisualElement.Q<Button>("save-slot-1"));
        yield return null;
        var dialog = document.rootVisualElement.Q<VisualElement>("overwrite-host");
        Assert.That(dialog, Is.Not.Null);
        Assert.That(dialog.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
        Submit(document.rootVisualElement.Q<Button>("overwrite-cancel"));
        yield return null;
        Assert.That(saves.SaveCount, Is.EqualTo(1), "Cancel must leave the existing slot unchanged.");
        Assert.That(dialog.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));

        Submit(document.rootVisualElement.Q<Button>("save-slot-1"));
        yield return null;
        Submit(document.rootVisualElement.Q<Button>("overwrite-confirm"));
        yield return null;
        Assert.That(saves.SaveCount, Is.EqualTo(2));
        Assert.That(saves.LastSavedSlot, Is.EqualTo(1));
    }

    [UnityTest]
    public IEnumerator SaveAndLoadBackReturnToTheirOriginAndLoadFromPauseResumes()
    {
        controller.OpenPauseMenu();
        Submit(document.rootVisualElement.Q<Button>("save"));
        yield return null;
        Submit(document.rootVisualElement.Q<Button>("back"));
        yield return null;
        Assert.That(document.rootVisualElement.Q<Button>("resume"), Is.Not.Null);
        Assert.That(pause.IsPaused, Is.True);

        controller.ShowMainMenu();
        Submit(document.rootVisualElement.Q<Button>("load"));
        yield return null;
        Assert.That(document.rootVisualElement.Q<VisualElement>("load-game"), Is.Not.Null);
        Assert.That(document.rootVisualElement.Q<Button>("save-slot-1").enabledInHierarchy, Is.False);
        Submit(document.rootVisualElement.Q<Button>("back"));
        yield return null;
        Assert.That(document.rootVisualElement.Q<Button>("start"), Is.Not.Null);

        saves.SetSlot(3, GameSaveSlotState.Available, 500);
        controller.OpenPauseMenu();
        Submit(document.rootVisualElement.Q<Button>("load"));
        yield return null;
        Submit(document.rootVisualElement.Q<Button>("save-slot-3"));
        yield return null;
        Assert.That(saves.LastLoadedSlot, Is.EqualTo(3));
        Assert.That(pause.IsPaused, Is.False);
        Assert.That(document.rootVisualElement.Q<Label>("game-status").text, Is.EqualTo("Loaded Slot 3."));
        Assert.That(document.rootVisualElement.Q<Label>(null, "game-title")?.text, Is.EqualTo("Demo Gameplay"));
    }

    [UnityTest]
    public IEnumerator CorruptSlotsAreVisibleButCannotBeLoadedAndRemainReplaceable()
    {
        saves.SetSlot(2, GameSaveSlotState.Corrupted, 0);
        Submit(document.rootVisualElement.Q<Button>("load"));
        yield return null;
        Assert.That(document.rootVisualElement.Q<Button>("save-slot-2").enabledInHierarchy, Is.False);
        var slotLabels = document.rootVisualElement.Q<VisualElement>("save-slots")
            .Query<Label>("slot-metadata").ToList();
        Assert.That(slotLabels[1].text, Does.Contain("corrupted"));

        controller.ShowMainMenu();
        controller.OpenPauseMenu();
        Submit(document.rootVisualElement.Q<Button>("save"));
        yield return null;
        Submit(document.rootVisualElement.Q<Button>("save-slot-2"));
        yield return null;
        Assert.That(document.rootVisualElement.Q<VisualElement>("overwrite-host").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
    }
}
