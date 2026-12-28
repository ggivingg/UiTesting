using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UiNity;
using UnityEditor;
using UnityEngine;

public sealed class UiArtCatalogTests
{
    private UiArtCatalog catalog;
    private Texture2D game;
    private Texture2D shared;
    private Texture2D placeholder;

    [SetUp]
    public void SetUp()
    {
        catalog = ScriptableObject.CreateInstance<UiArtCatalog>();
        game = new Texture2D(2, 2);
        shared = new Texture2D(2, 2);
        placeholder = new Texture2D(2, 2);
        typeof(UiArtCatalog).GetField("entries", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(catalog, new List<UiArtCatalog.Entry>
            {
                new UiArtCatalog.Entry { key = "test.asset", gameOverride = game, sharedOverride = shared, defaultPlaceholder = placeholder }
            });
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(catalog);
        Object.DestroyImmediate(game);
        Object.DestroyImmediate(shared);
        Object.DestroyImmediate(placeholder);
    }

    [Test]
    public void ResolveUsesGameThenSharedThenPlaceholderPriority()
    {
        Assert.That(catalog.Resolve("test.asset"), Is.SameAs(game));
        catalog.SetGameOverride("test.asset", null);
        Assert.That(catalog.Resolve("test.asset"), Is.SameAs(shared));
        var entries = (List<UiArtCatalog.Entry>)typeof(UiArtCatalog).GetField("entries", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(catalog);
        entries[0].sharedOverride = null;
        Assert.That(catalog.Resolve("test.asset"), Is.SameAs(placeholder));
        Assert.That(catalog.Resolve("test.asset", false), Is.Null);
    }

    [Test]
    public void MissingRequiredKeysHaveActionableDiagnostics()
    {
        var errors = catalog.ValidateRequired(new[] { "unregistered.required" });
        Assert.That(errors, Has.Count.EqualTo(1));
        StringAssert.Contains("unregistered.required", errors[0]);
        StringAssert.Contains("Assign a game-specific or shared texture", errors[0]);
    }

    [Test]
    public void UnknownKeyCannotCreateAnOverride()
    {
        Assert.That(catalog.SetGameOverride("unknown", game), Is.False);
        Assert.That(catalog.Resolve("unknown"), Is.Null);
    }

    [Test]
    public void BindAppliesResolvedTextureToUiToolkitElement()
    {
        var element = new UnityEngine.UIElements.VisualElement();
        catalog.Bind(element, "test.asset");
        Assert.That(element.style.backgroundImage.value.texture, Is.SameAs(game));
        Assert.DoesNotThrow(() => catalog.Bind(null, "test.asset"));
    }

    [Test]
    public void ReferencePlaceholderImportUsesBilinearClampAndAlpha()
    {
        var path = "Assets/UiNityArt/main-menu-background.png";
        Assert.That(AssetDatabase.LoadAssetAtPath<Texture2D>(path), Is.Not.Null);
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        Assert.That(importer, Is.Not.Null);
        Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Bilinear));
        Assert.That(importer.wrapMode, Is.EqualTo(TextureWrapMode.Clamp));
        Assert.That(importer.alphaIsTransparency, Is.False);
        Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite));
    }
}
