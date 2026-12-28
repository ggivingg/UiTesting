using NUnit.Framework;
using System.Collections;
using System.Linq;
using System.Reflection;
using UiNity;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

public sealed class GameplayHudTests
{
    private sealed class TestHudAdapter : IGameplayHudAdapter
    {
        public GameplayHudState CurrentState { get; private set; }
        public event System.Action<GameplayHudState> StateChanged;
        public void Set(GameplayHudState state) { CurrentState = state; StateChanged?.Invoke(state); }
    }

    [Test]
    public void StateClampsValuesAndCarriesLivePresentationFields()
    {
        var state = new GameplayHudState(120, 100, "Vitals", -4, 50, "Charge", -1, "Tokens", "Find the exit", "Press E");
        Assert.AreEqual(100f, state.Health);
        Assert.AreEqual(0f, state.Resource);
        Assert.AreEqual(0, state.Counter);
        Assert.AreEqual("Find the exit", state.Objective);
        Assert.IsTrue(state.ContextPromptVisible);
    }

    [Test]
    public void AdapterPublishesChangedSnapshots()
    {
        var adapter = new TestHudAdapter();
        var changes = 0;
        adapter.StateChanged += _ => changes++;
        adapter.Set(new GameplayHudState(40, 100, "Health", 20, 50, "Energy", 4, "Relics", "Objective complete", ""));
        Assert.AreEqual(1, changes);
        Assert.AreEqual(4, adapter.CurrentState.Counter);
        Assert.IsFalse(adapter.CurrentState.ContextPromptVisible);
    }
}

public sealed class GameplayHudRuntimeTests
{
    private GameObject host;
    private UIDocument document;
    private MainMenuController controller;
    private TestGameplayHudAdapter adapter;

    private sealed class TestGameplayHudAdapter : MonoBehaviour, IGameplayHudAdapter, IGameplayPauseAdapter
    {
        public GameplayHudState CurrentState { get; private set; }
        public event System.Action<GameplayHudState> StateChanged;
        public bool IsPaused { get; private set; }
        public void Set(GameplayHudState state) { CurrentState = state; StateChanged?.Invoke(state); }
        public void SetPaused(bool paused) => IsPaused = paused;
        public void ResetSession() => Set(new GameplayHudState(100, 100, "Health", 100, 100, "Energy", 0, "Items", "Explore", ""));
    }

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        var panel = ScriptableObject.CreateInstance<PanelSettings>();
        host = new GameObject("uiNity Gameplay HUD runtime test");
        host.SetActive(false);
        document = host.AddComponent<UIDocument>();
        document.panelSettings = panel;
        document.visualTreeAsset = Resources.Load<VisualTreeAsset>("TestMainMenu");
        controller = host.AddComponent<MainMenuController>();
        adapter = host.AddComponent<TestGameplayHudAdapter>();
        Set("document", document);
        Set("mainMenuScreen", document.visualTreeAsset);
        Set("settingsScreen", Resources.Load<VisualTreeAsset>("TestSettings"));
        Set("gameplayScreen", Resources.Load<VisualTreeAsset>("TestGameplay"));
        Set("pauseScreen", Resources.Load<VisualTreeAsset>("TestPauseMenu"));
        Set("gameplayHudScreen", Resources.Load<VisualTreeAsset>("TestGameplayHud"));
        Set("gameplayHudProvider", adapter);
        Set("gameplayPauseProvider", adapter);
        Set("quitOnRequest", false);
        adapter.ResetSession();
        host.SetActive(true);
        yield return null;
    }

    private void Set(string field, object value)
        => typeof(MainMenuController).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(controller, value);

    private static void Submit(Button button)
    {
        using (var evt = NavigationSubmitEvent.GetPooled()) button.SendEvent(evt);
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (host != null) Object.Destroy(host);
        yield return null;
    }

    [UnityTest]
    public IEnumerator LiveChangesAreRenderedAndPauseResumeReusesOneReadOnlyHud()
    {
        var root = document.rootVisualElement;
        Submit(root.Q<Button>("start"));
        yield return null;
        var hud = root.Q<VisualElement>("gameplay-hud-host");
        Assert.That(hud, Is.Not.Null);
        Assert.That(hud.Q<Label>("health-value").text, Is.EqualTo("100 / 100"));
        Assert.That(hud.Q<Label>("resource-value").text, Is.EqualTo("100 / 100"));

        adapter.Set(new GameplayHudState(45, 100, "Vitality", 25, 50, "Charge", 3, "Tokens", "Reach the exit", "Press E"));
        Assert.That(hud.Q<Label>("health-label").text, Is.EqualTo("Vitality"));
        Assert.That(hud.Q<Label>("health-value").text, Is.EqualTo("45 / 100"));
        Assert.That(hud.Q<Label>("resource-value").text, Is.EqualTo("25 / 50"));
        Assert.That(hud.Q<Label>("counter-value").text, Is.EqualTo("3"));
        Assert.That(hud.Q<Label>("objective-text").text, Is.EqualTo("Reach the exit"));
        Assert.That(hud.Q<Label>("context-text").text, Is.EqualTo("Press E"));
        Assert.That(hud.Query<VisualElement>().ToList().All(element => element.pickingMode == PickingMode.Ignore && !element.focusable), Is.True,
            "Read-only HUD nodes must not participate in pointer picking or focus.");

        for (var cycle = 0; cycle < 3; cycle++)
        {
            controller.OpenPauseMenu();
            Assert.That(root.Q<VisualElement>("gameplay-hud-host"), Is.Null, "Pause UI must take over the document.");
            controller.ResumeGame();
            hud = root.Q<VisualElement>("gameplay-hud-host");
            Assert.That(hud, Is.Not.Null);
            Assert.That(root.Query<VisualElement>("gameplay-hud-host").ToList().Count, Is.EqualTo(1));
            Assert.That(hud.Q<Label>("health-value").text, Is.EqualTo("45 / 100"));
        }

        adapter.Set(new GameplayHudState(45, 100, "Vitality", 25, 50, "Charge", 3, "Tokens", "Reach the exit", "", contextPromptVisible: false));
        Assert.That(hud.Q<VisualElement>("context-component").style.display.value, Is.EqualTo(DisplayStyle.None));
    }
}
