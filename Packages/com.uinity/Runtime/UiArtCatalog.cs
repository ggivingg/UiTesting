using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace UiNity
{
    /// <summary>Runtime key-to-texture resolver. Assign game overrides in the catalog asset; package defaults remain fallbacks.</summary>
    [CreateAssetMenu(menuName = "uiNity/Art Catalog", fileName = "UiNityArtCatalog")]
    public sealed class UiArtCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public string key;
            public Texture2D gameOverride;
            public Texture2D sharedOverride;
            public Texture2D defaultPlaceholder;
        }

        [SerializeField] private List<Entry> entries = new List<Entry>();
        private Dictionary<string, Entry> lookup;

        public Texture2D Resolve(string key, bool allowPlaceholderFallback = true)
        {
            EnsureLookup();
            if (string.IsNullOrWhiteSpace(key) || !lookup.TryGetValue(key, out var entry)) return null;
            return entry.gameOverride != null ? entry.gameOverride :
                entry.sharedOverride != null ? entry.sharedOverride :
                allowPlaceholderFallback ? entry.defaultPlaceholder : null;
        }

        /// <summary>Changes an in-memory game replacement, useful for previews and runtime game themes.</summary>
        public bool SetGameOverride(string key, Texture2D texture)
        {
            EnsureLookup();
            if (string.IsNullOrWhiteSpace(key) || !lookup.TryGetValue(key, out var entry)) return false;
            entry.gameOverride = texture;
            return true;
        }

        public void Bind(VisualElement element, string key, bool allowPlaceholderFallback = true)
        {
            if (element == null) return;
            var texture = Resolve(key, allowPlaceholderFallback);
            if (texture != null) element.style.backgroundImage = new StyleBackground(texture);
            else Debug.LogWarning($"uiNity art key '{key}' has no replacement or permitted placeholder. Assign a game override in UiArtCatalog.");
        }

        public IReadOnlyList<string> ValidateRequired(IEnumerable<string> requiredKeys)
        {
            var messages = new List<string>();
            foreach (var key in requiredKeys ?? Array.Empty<string>())
                if (Resolve(key, false) == null) messages.Add($"Required UI art '{key}' is missing. Assign a game-specific or shared texture override.");
            return messages;
        }

        private void EnsureLookup()
        {
            if (lookup != null) return;
            lookup = new Dictionary<string, Entry>(StringComparer.Ordinal);
            foreach (var entry in entries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.key)) continue;
                if (!lookup.TryAdd(entry.key, entry)) Debug.LogError($"Duplicate uiNity art key '{entry.key}' in {name}.");
            }
        }
    }
}
