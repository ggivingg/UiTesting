using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace UiNity
{
    public enum SettingValueType { Boolean, Number, Choice, ReadOnly }

    /// <summary>A small discriminated value used by setting definitions, sessions, and stores.</summary>
    [Serializable]
    public struct SettingValue : IEquatable<SettingValue>
    {
        [SerializeField] private SettingValueType type;
        [SerializeField] private bool booleanValue;
        [SerializeField] private float numberValue;
        [SerializeField] private string stringValue;
        public SettingValueType Type => type;
        public bool Boolean => type == SettingValueType.Boolean ? booleanValue : throw WrongType(SettingValueType.Boolean);
        public float Number => type == SettingValueType.Number ? numberValue : throw WrongType(SettingValueType.Number);
        public string String => type == SettingValueType.Choice || type == SettingValueType.ReadOnly ? stringValue : throw WrongType(SettingValueType.Choice);
        private InvalidOperationException WrongType(SettingValueType expected) => new InvalidOperationException($"Setting value is {type}, not {expected}.");
        private SettingValue(SettingValueType valueType, bool boolean, float number, string text)
        { type = valueType; booleanValue = boolean; numberValue = number; stringValue = text; }
        public static SettingValue FromBoolean(bool value) => new SettingValue(SettingValueType.Boolean, value, 0, null);
        public static SettingValue FromNumber(float value) => new SettingValue(SettingValueType.Number, false, value, null);
        public static SettingValue FromChoice(string value) => new SettingValue(SettingValueType.Choice, false, 0, value);
        public static SettingValue FromReadOnly(string value) => new SettingValue(SettingValueType.ReadOnly, false, 0, value);
        public bool Equals(SettingValue other) => type == other.type && booleanValue == other.booleanValue && numberValue.Equals(other.numberValue) && stringValue == other.stringValue;
        public override bool Equals(object obj) => obj is SettingValue other && Equals(other);
        public override int GetHashCode() => (int)type * 397 ^ booleanValue.GetHashCode() ^ numberValue.GetHashCode() ^ (stringValue?.GetHashCode() ?? 0);
        public override string ToString() => type == SettingValueType.Boolean ? booleanValue.ToString() : type == SettingValueType.Number ? numberValue.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) : stringValue ?? string.Empty;
        public static bool operator ==(SettingValue left, SettingValue right) => left.Equals(right);
        public static bool operator !=(SettingValue left, SettingValue right) => !left.Equals(right);
    }

    /// <summary>Game-owned metadata for one setting. Identifiers are stable persistence keys.</summary>
    public sealed class SettingDefinition
    {
        public string Id { get; }
        public string Label { get; }
        public string Description { get; }
        public string Category { get; }
        public SettingValueType Type { get; }
        public SettingValue DefaultValue { get; }
        public float Minimum { get; }
        public float Maximum { get; }
        public float Increment { get; }
        public IReadOnlyList<string> Choices { get; }
        public bool Persist { get; }

        private SettingDefinition(string id, string label, string description, string category, SettingValueType type,
            SettingValue defaultValue, float minimum, float maximum, float increment, IReadOnlyList<string> choices, bool persist)
        { Id = id; Label = label; Description = description; Category = category; Type = type; DefaultValue = defaultValue;
          Minimum = minimum; Maximum = maximum; Increment = increment; Choices = choices ?? Array.Empty<string>(); Persist = persist; }

        public static SettingDefinition Boolean(string id, string label, bool defaultValue, string category, string description = null, bool persist = true) =>
            new SettingDefinition(id, label, description, category, SettingValueType.Boolean, SettingValue.FromBoolean(defaultValue), 0, 0, 0, null, persist);
        public static SettingDefinition Number(string id, string label, float defaultValue, float minimum, float maximum, float increment, string category, string description = null, bool persist = true) =>
            new SettingDefinition(id, label, description, category, SettingValueType.Number, SettingValue.FromNumber(defaultValue), minimum, maximum, increment, null, persist);
        public static SettingDefinition Choice(string id, string label, string defaultValue, IEnumerable<string> choices, string category, string description = null, bool persist = true) =>
            new SettingDefinition(id, label, description, category, SettingValueType.Choice, SettingValue.FromChoice(defaultValue), 0, 0, 0, choices?.ToArray(), persist);
        public static SettingDefinition ReadOnly(string id, string label, string value, string category, string description = null) =>
            new SettingDefinition(id, label, description, category, SettingValueType.ReadOnly, SettingValue.FromReadOnly(value), 0, 0, 0, null, false);

        public bool Validate(SettingValue value, out string error)
        {
            error = null;
            if (value.Type != Type) { error = $"Setting '{Id}' expects {Type} but received {value.Type}."; return false; }
            if (Type == SettingValueType.Number)
            {
                var number = value.Number;
                if (float.IsNaN(number) || float.IsInfinity(number) || number < Minimum || number > Maximum)
                { error = $"Setting '{Id}' must be between {Minimum} and {Maximum}."; return false; }
                if (Increment > 0 && Math.Abs((number - Minimum) / Increment - Math.Round((number - Minimum) / Increment)) > 0.001f)
                { error = $"Setting '{Id}' must use increments of {Increment} from {Minimum}."; return false; }
            }
            if (Type == SettingValueType.Choice && !Choices.Contains(value.String))
            { error = $"Setting '{Id}' value '{value.String}' is not one of its registered choices."; return false; }
            if (Type == SettingValueType.ReadOnly && value != DefaultValue)
            { error = $"Read-only setting '{Id}' cannot be changed."; return false; }
            return true;
        }

        public string ValidateDefinition()
        {
            if (string.IsNullOrWhiteSpace(Id) || !System.Text.RegularExpressions.Regex.IsMatch(Id, "^[A-Za-z0-9._-]+$")) return "Setting identifier must be a stable non-empty key containing only letters, digits, dot, underscore, or hyphen.";
            if (string.IsNullOrWhiteSpace(Label)) return $"Setting '{Id}' requires a display label.";
            if (string.IsNullOrWhiteSpace(Category)) return $"Setting '{Id}' requires a category.";
            if (Type == SettingValueType.Number && (float.IsNaN(Minimum) || float.IsNaN(Maximum) || Minimum >= Maximum || Increment < 0)) return $"Numeric setting '{Id}' has invalid range or increment constraints.";
            if (Type == SettingValueType.Choice && (Choices.Count == 0 || Choices.Any(string.IsNullOrWhiteSpace) || Choices.Distinct().Count() != Choices.Count)) return $"Choice setting '{Id}' requires unique non-empty options.";
            return Validate(DefaultValue, out var error) ? null : "Invalid default: " + error;
        }
    }

    public sealed class SettingsRegistry
    {
        private readonly Dictionary<string, SettingDefinition> definitions = new Dictionary<string, SettingDefinition>(StringComparer.Ordinal);
        public IReadOnlyCollection<SettingDefinition> Definitions => definitions.Values.OrderBy(item => item.Category, StringComparer.Ordinal).ThenBy(item => item.Id, StringComparer.Ordinal).ToArray();
        public void Register(SettingDefinition definition)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            var error = definition.ValidateDefinition();
            if (error != null) throw new ArgumentException(error, nameof(definition));
            if (definitions.ContainsKey(definition.Id)) throw new ArgumentException($"Duplicate setting identifier '{definition.Id}'.", nameof(definition));
            definitions.Add(definition.Id, definition);
        }
        public bool TryGet(string id, out SettingDefinition definition) => definitions.TryGetValue(id, out definition);
    }

    [Serializable] public sealed class PersistedSettingEntry { public string id; public SettingValue value; }
    [Serializable] public sealed class PersistedSettings { public int schemaVersion; public List<PersistedSettingEntry> values = new List<PersistedSettingEntry>(); }

    public interface ISettingsStore
    {
        bool TryLoad(out PersistedSettings settings, out string diagnostic);
        bool TrySave(PersistedSettings settings, out string diagnostic);
    }

    /// <summary>Versioned JSON in PlayerPrefs, isolated from gameplay save slots.</summary>
    public sealed class PlayerPrefsSettingsStore : ISettingsStore
    {
        private readonly string key;
        public PlayerPrefsSettingsStore(string stableNamespace) { if (string.IsNullOrWhiteSpace(stableNamespace)) throw new ArgumentException("A stable settings namespace is required."); key = "uiNity.settings." + stableNamespace; }
        public bool TryLoad(out PersistedSettings settings, out string diagnostic)
        {
            diagnostic = null; settings = null;
            if (!PlayerPrefs.HasKey(key)) return true;
            try
            {
                settings = JsonUtility.FromJson<PersistedSettings>(PlayerPrefs.GetString(key));
                if (settings == null || settings.values == null) throw new FormatException("Settings document is missing required fields.");
                if (settings.schemaVersion != SettingsSession.CurrentSchemaVersion)
                { diagnostic = $"Settings schema {settings.schemaVersion} is unsupported; defaults were loaded."; settings = null; }
                return true;
            }
            catch (Exception exception) { diagnostic = "Stored settings are malformed; defaults were loaded: " + exception.Message; settings = null; return true; }
        }
        public bool TrySave(PersistedSettings settings, out string diagnostic)
        {
            diagnostic = null;
            try { PlayerPrefs.SetString(key, JsonUtility.ToJson(settings)); PlayerPrefs.Save(); return true; }
            catch (Exception exception) { diagnostic = "Unable to persist settings: " + exception.Message; return false; }
        }
    }

    public sealed class SettingsSession
    {
        public const int CurrentSchemaVersion = 1;
        private readonly SettingsRegistry registry;
        private readonly ISettingsStore store;
        private readonly Dictionary<string, SettingValue> committed = new Dictionary<string, SettingValue>(StringComparer.Ordinal);
        private readonly Dictionary<string, SettingValue> staged = new Dictionary<string, SettingValue>(StringComparer.Ordinal);
        public event Action<IReadOnlyDictionary<string, SettingValue>> Committed;
        public event Action StagedChanged;
        public bool HasChanges => staged.Any(pair => !committed[pair.Key].Equals(pair.Value));
        public string LoadDiagnostic { get; }
        public IReadOnlyDictionary<string, SettingValue> CommittedValues => new Dictionary<string, SettingValue>(committed);
        public IReadOnlyDictionary<string, SettingValue> StagedValues => new Dictionary<string, SettingValue>(staged);

        public SettingsSession(SettingsRegistry registry, ISettingsStore store)
        {
            this.registry = registry ?? throw new ArgumentNullException(nameof(registry));
            this.store = store ?? throw new ArgumentNullException(nameof(store));
            foreach (var definition in registry.Definitions) committed[definition.Id] = definition.DefaultValue;
            if (!store.TryLoad(out var persisted, out var diagnostic)) diagnostic = "Settings could not be loaded; defaults were used.";
            LoadDiagnostic = diagnostic;
            if (persisted != null && persisted.schemaVersion == CurrentSchemaVersion)
                foreach (var entry in persisted.values ?? new List<PersistedSettingEntry>())
                {
                    if (entry == null || !registry.TryGet(entry.id, out var definition) || !definition.Persist) continue;
                    if (definition.Validate(entry.value, out _)) committed[definition.Id] = entry.value;
                }
            CopyCommittedToStaged();
        }

        public SettingValue GetStaged(string id) => staged.TryGetValue(id, out var value) ? value : throw new KeyNotFoundException($"Unknown setting '{id}'.");
        public SettingValue GetCommitted(string id) => committed.TryGetValue(id, out var value) ? value : throw new KeyNotFoundException($"Unknown setting '{id}'.");
        public bool TryStage(string id, SettingValue value, out string error)
        {
            error = null;
            if (!registry.TryGet(id, out var definition)) { error = $"Unknown setting '{id}'."; return false; }
            if (definition.Type == SettingValueType.ReadOnly) { error = $"Setting '{id}' is read-only."; return false; }
            if (!definition.Validate(value, out error)) return false;
            staged[id] = value; StagedChanged?.Invoke(); return true;
        }
        public void Cancel() { CopyCommittedToStaged(); StagedChanged?.Invoke(); }
        public void RestoreDefaults() => RestoreDefaults(registry.Definitions.Select(definition => definition.Id));

        /// <summary>Stage defaults for selected registered settings without persisting them.</summary>
        public void RestoreDefaults(IEnumerable<string> identifiers)
        {
            if (identifiers == null) throw new ArgumentNullException(nameof(identifiers));
            foreach (var id in identifiers)
            {
                if (!registry.TryGet(id, out var definition)) throw new ArgumentException($"Unknown setting '{id}'.", nameof(identifiers));
                staged[id] = definition.DefaultValue;
            }
            StagedChanged?.Invoke();
        }
        public bool Apply(out string error)
        {
            error = null;
            foreach (var definition in registry.Definitions)
                if (!definition.Validate(staged[definition.Id], out error)) return false;
            var persisted = new PersistedSettings { schemaVersion = CurrentSchemaVersion };
            foreach (var definition in registry.Definitions.Where(item => item.Persist).OrderBy(item => item.Id, StringComparer.Ordinal))
                persisted.values.Add(new PersistedSettingEntry { id = definition.Id, value = staged[definition.Id] });
            if (!store.TrySave(persisted, out error)) return false;
            committed.Clear(); foreach (var pair in staged) committed[pair.Key] = pair.Value;
            Committed?.Invoke(CommittedValues); StagedChanged?.Invoke(); return true;
        }
        private void CopyCommittedToStaged() { staged.Clear(); foreach (var pair in committed) staged[pair.Key] = pair.Value; }
    }

    /// <summary>Game integration boundary. Games define metadata, persistence namespace and apply committed values.</summary>
    public interface ISettingsAdapter
    {
        SettingsRegistry Settings { get; }
        ISettingsStore Store { get; }
        string ApplicationVersion { get; }
        void ApplyCommittedValues(IReadOnlyDictionary<string, SettingValue> values);
    }

    /// <summary>Optional hook for adapters that preview staged values and roll them back on Cancel.</summary>
    public interface ISettingsPreviewAdapter
    {
        bool TryPreviewValues(IReadOnlyDictionary<string, SettingValue> stagedValues, out string diagnostic);
    }
}
