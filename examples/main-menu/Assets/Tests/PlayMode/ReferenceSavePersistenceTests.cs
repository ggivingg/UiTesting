using System.Collections;
using System.IO;
using System.Reflection;
using UiNity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class ReferenceSavePersistenceTests
{
    private GameObject firstHost;
    private GameObject secondHost;
    private string saveDirectory;
    private System.Type gameplayType;
    private System.Type saveAdapterType;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        gameplayType = System.Type.GetType("ReferenceGameplay, Assembly-CSharp");
        saveAdapterType = System.Type.GetType("ReferenceSaveAdapter, Assembly-CSharp");
        Assert.That(gameplayType, Is.Not.Null);
        Assert.That(saveAdapterType, Is.Not.Null);
        saveDirectory = Path.Combine(Application.temporaryCachePath, "uiNity-save-test-" + System.Guid.NewGuid().ToString("N"));
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (firstHost != null) Object.Destroy(firstHost);
        if (secondHost != null) Object.Destroy(secondHost);
        yield return null;
        if (Directory.Exists(saveDirectory)) Directory.Delete(saveDirectory, true);
    }

    [UnityTest]
    public IEnumerator ReferenceAdapterPersistsAcrossRecreationAndRejectsCorruptedFiles()
    {
        firstHost = CreateHost("first process adapter");
        var firstCube = firstHost.transform.Find("cube");
        firstCube.position = new Vector3(2.5f, -1.25f, 0.75f);
        var firstGameplay = firstHost.GetComponent(gameplayType);
        RestoreHudState(firstGameplay, firstCube.position, 83f, 37f, 6, true);
        var firstAdapter = AddSaveAdapter(firstHost, firstGameplay);
        var saveResult = InvokeResult(firstAdapter, "Save", 1);
        Assert.That(saveResult.Succeeded, Is.True, saveResult.Message);
        Assert.That(File.Exists(Path.Combine(saveDirectory, "slot-1.json")), Is.True);

        Object.Destroy(firstHost);
        firstHost = null;
        yield return null;
        secondHost = CreateHost("recreated adapter");
        var secondCube = secondHost.transform.Find("cube");
        secondCube.position = Vector3.zero;
        var secondGameplay = secondHost.GetComponent(gameplayType);
        var secondAdapter = AddSaveAdapter(secondHost, secondGameplay);
        var loadResult = InvokeResult(secondAdapter, "Load", 1);
        Assert.That(loadResult.Succeeded, Is.True, loadResult.Message);
        Assert.That(secondCube.position, Is.EqualTo(new Vector3(2.5f, -1.25f, 0.75f)));
        Assert.That(ReadProperty(secondGameplay, "Health"), Is.EqualTo(83f));
        Assert.That(ReadProperty(secondGameplay, "Resource"), Is.EqualTo(37f));
        Assert.That(ReadProperty(secondGameplay, "Relics"), Is.EqualTo(6));
        Assert.That(ReadProperty(secondGameplay, "ObjectiveComplete"), Is.EqualTo(true));

        secondCube.position = new Vector3(-4f, 3f, 1f);
        var slotThreeSave = InvokeResult(secondAdapter, "Save", 3);
        Assert.That(slotThreeSave.Succeeded, Is.True, slotThreeSave.Message);
        secondCube.position = Vector3.zero;
        Assert.That(InvokeResult(secondAdapter, "Load", 3).Succeeded, Is.True);
        Assert.That(secondCube.position, Is.EqualTo(new Vector3(-4f, 3f, 1f)));
        Assert.That(InvokeResult(secondAdapter, "Load", 1).Succeeded, Is.True);
        Assert.That(secondCube.position, Is.EqualTo(new Vector3(2.5f, -1.25f, 0.75f)),
            "Saving another slot must not replace the first slot's data.");

        File.WriteAllText(Path.Combine(saveDirectory, "slot-2.json"), "{broken json");
        var slots = (System.Collections.Generic.IReadOnlyList<GameSaveSlotMetadata>)
            saveAdapterType.GetMethod("GetSaveSlots").Invoke(secondAdapter, null);
        Assert.That(slots[0].State, Is.EqualTo(GameSaveSlotState.Available));
        Assert.That(slots[1].State, Is.EqualTo(GameSaveSlotState.Corrupted));
        Assert.That(slots[2].State, Is.EqualTo(GameSaveSlotState.Available));
        var corruptLoad = InvokeResult(secondAdapter, "Load", 2);
        Assert.That(corruptLoad.Succeeded, Is.False);
        Assert.That(secondCube.position, Is.EqualTo(new Vector3(2.5f, -1.25f, 0.75f)),
            "A corrupt slot must fail safely without changing the current gameplay state.");

        gameplayType.GetMethod("ResetSession").Invoke(secondGameplay, null);
        Assert.That(ReadProperty(secondGameplay, "Health"), Is.EqualTo(100f));
        Assert.That(ReadProperty(secondGameplay, "Resource"), Is.EqualTo(100f));
        Assert.That(ReadProperty(secondGameplay, "Relics"), Is.EqualTo(0));
        Assert.That(ReadProperty(secondGameplay, "ObjectiveComplete"), Is.EqualTo(false));
    }

    private GameObject CreateHost(string name)
    {
        var host = new GameObject(name);
        var cube = new GameObject("cube");
        cube.transform.SetParent(host.transform, false);
        var gameplay = (MonoBehaviour)host.AddComponent(gameplayType);
        gameplayType.GetField("movable", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(gameplay, cube.transform);
        return host;
    }

    private Component AddSaveAdapter(GameObject host, Component gameplay)
    {
        var adapter = host.AddComponent(saveAdapterType);
        saveAdapterType.GetField("gameplay", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(adapter, gameplay);
        saveAdapterType.GetField("saveDirectoryOverride", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(adapter, saveDirectory);
        return adapter;
    }

    private GameSaveResult InvokeResult(Component target, string method, int slot)
        => (GameSaveResult)saveAdapterType.GetMethod(method).Invoke(target, new object[] { slot });

    private void RestoreHudState(Component target, Vector3 position, float health, float resource, int relics, bool objectiveComplete)
        => gameplayType.GetMethod("RestoreState").Invoke(target, new object[] { position, 12f, health, resource, relics, objectiveComplete });

    private static object ReadProperty(Component target, string property)
        => target.GetType().GetProperty(property).GetValue(target);
}
