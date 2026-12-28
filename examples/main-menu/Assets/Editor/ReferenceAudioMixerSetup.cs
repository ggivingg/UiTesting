using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>Creates the small reference mixer using the pinned Unity Editor's Audio Mixer authoring API.</summary>
public static class ReferenceAudioMixerSetup
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    public static AudioMixer EnsureMixer(string path)
    {
        var existing = AssetDatabase.LoadAssetAtPath<AudioMixer>(path);
        if (existing != null) return existing;
        var editorAssembly = typeof(EditorWindow).Assembly;
        var controllerType = editorAssembly.GetType("UnityEditor.Audio.AudioMixerController");
        var pathType = editorAssembly.GetType("UnityEditor.Audio.AudioGroupParameterPath");
        if (controllerType == null || pathType == null)
            throw new InvalidOperationException("This Unity Editor does not expose its Audio Mixer authoring types; create the reference mixer with Master, Music, and SFX groups manually.");

        var create = controllerType.GetMethod("CreateMixerControllerAtPath", Any, null, new[] { typeof(string) }, null);
        if (create == null) throw new InvalidOperationException("Unity Audio Mixer authoring API is missing CreateMixerControllerAtPath.");
        var controller = create.Invoke(null, new object[] { path });
        var master = GetMember(controller, "masterGroup");
        var createGroup = controllerType.GetMethod("CreateNewGroup", Any, null, new[] { typeof(string), typeof(bool) }, null);
        var addChild = controllerType.GetMethod("AddChildToParent", Any);
        var expose = controllerType.GetMethod("AddExposedParameter", Any);
        if (master == null || createGroup == null || addChild == null || expose == null)
            throw new InvalidOperationException("Unity Audio Mixer authoring API did not provide the required group and exposed-parameter operations.");

        var masterGroupType = master.GetType();
        var volumeGuid = masterGroupType.GetMethod("GetGUIDForVolume", Any);
        var pathConstructor = pathType.GetConstructors(Any).FirstOrDefault(constructor =>
            constructor.GetParameters().Length == 2 && constructor.GetParameters()[0].ParameterType.IsInstanceOfType(master));
        if (volumeGuid == null || pathConstructor == null)
            throw new InvalidOperationException("Unity Audio Mixer authoring API cannot expose group volume parameters.");

        var music = createGroup.Invoke(controller, new object[] { "Music", false });
        var sfx = createGroup.Invoke(controller, new object[] { "SFX", false });
        addChild.Invoke(controller, new[] { music, master });
        addChild.Invoke(controller, new[] { sfx, master });
        Expose(controller, expose, pathConstructor, master, volumeGuid, "MasterVolume");
        Expose(controller, expose, pathConstructor, music, volumeGuid, "MusicVolume");
        Expose(controller, expose, pathConstructor, sfx, volumeGuid, "SfxVolume");
        EditorUtility.SetDirty((UnityEngine.Object)controller);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(path);
        if (mixer == null) throw new InvalidOperationException("Unity did not import the generated reference AudioMixer asset.");
        Validate(mixer);
        return mixer;
    }

    private static void Expose(object controller, MethodInfo expose, ConstructorInfo pathConstructor,
        object group, MethodInfo volumeGuid, string parameterName)
    {
        var guid = volumeGuid.Invoke(group, null);
        var path = pathConstructor.Invoke(new[] { group, guid });
        expose.Invoke(controller, new[] { path });
        var exposed = GetMember(controller, "exposedParameters") as Array;
        if (exposed == null) throw new InvalidOperationException("Unity Audio Mixer exposed parameter list could not be read.");
        for (var index = 0; index < exposed.Length; index++)
        {
            var element = exposed.GetValue(index);
            var elementGuid = GetMember(element, "guid");
            if (Equals(elementGuid, guid))
            {
                SetMember(element, "name", parameterName);
                exposed.SetValue(element, index);
                SetMember(controller, "exposedParameters", exposed);
                return;
            }
        }
        throw new InvalidOperationException($"Unity did not register exposed AudioMixer parameter '{parameterName}'.");
    }

    private static object GetMember(object target, string name)
    {
        var type = target.GetType();
        var property = type.GetProperty(name, Any);
        if (property != null) return property.GetValue(target);
        return type.GetField(name, Any)?.GetValue(target);
    }

    private static void SetMember(object target, string name, object value)
    {
        var type = target.GetType();
        if (type.GetProperty(name, Any) is PropertyInfo property) { property.SetValue(target, value); return; }
        var field = type.GetField(name, Any);
        if (field == null) throw new InvalidOperationException($"Unity Audio Mixer authoring member '{name}' could not be set.");
        field.SetValue(target, value);
    }

    private static void Validate(AudioMixer mixer)
    {
        foreach (var parameter in new[] { "MasterVolume", "MusicVolume", "SfxVolume" })
            if (!mixer.GetFloat(parameter, out _)) throw new InvalidOperationException($"Generated reference mixer is missing exposed parameter '{parameter}'.");
        var groups = mixer.FindMatchingGroups(string.Empty).Select(group => group.name).ToArray();
        foreach (var group in new[] { "Master", "Music", "SFX" })
            if (!groups.Contains(group)) throw new InvalidOperationException($"Generated reference mixer is missing group '{group}'.");
    }
}
