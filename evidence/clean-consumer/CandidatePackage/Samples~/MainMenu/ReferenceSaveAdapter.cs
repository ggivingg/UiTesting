using System;
using System.Collections.Generic;
using System.IO;
using UiNity;
using UnityEngine;

/// <summary>
/// Reference-only JSON persistence for the movable cube. Production games should implement
/// IGameSaveAdapter using their own save schema and storage policy.
/// </summary>
public sealed class ReferenceSaveAdapter : MonoBehaviour, IGameSaveAdapter
{
    private const int CurrentSchemaVersion = 1;
    [SerializeField] private ReferenceGameplay gameplay;
    [SerializeField] private string saveDirectoryOverride;

    private string SaveDirectory => string.IsNullOrWhiteSpace(saveDirectoryOverride)
        ? Path.Combine(Application.persistentDataPath, "uiNityReference", "saves")
        : saveDirectoryOverride;

    public IReadOnlyList<GameSaveSlotMetadata> GetSaveSlots()
    {
        var result = new List<GameSaveSlotMetadata>(3);
        for (var slot = 1; slot <= 3; slot++)
        {
            var path = PathFor(slot);
            if (!File.Exists(path))
            {
                result.Add(new GameSaveSlotMetadata(slot, GameSaveSlotState.Empty));
                continue;
            }

            if (!TryRead(slot, out var data, out _))
            {
                result.Add(new GameSaveSlotMetadata(slot, GameSaveSlotState.Corrupted,
                    errorMessage: "Save data is corrupted"));
                continue;
            }

            var playtime = TimeSpan.FromSeconds(data.playtimeSeconds);
            var playtimeLabel = playtime.TotalHours >= 1
                ? $"{(int)playtime.TotalHours}h {playtime.Minutes}m"
                : $"{playtime.Minutes}m {playtime.Seconds}s";
            result.Add(new GameSaveSlotMetadata(slot, GameSaveSlotState.Available,
                data.savedAtUnixSeconds, playtimeLabel));
        }
        return result;
    }

    public GameSaveResult Save(int slot)
    {
        if (slot < 1 || slot > 3) return GameSaveResult.Failure("Choose a save slot from 1 to 3.");
        if (gameplay == null) return GameSaveResult.Failure("Gameplay state is unavailable.");
        var position = gameplay.Position;
        var data = new SaveData
        {
            schemaVersion = CurrentSchemaVersion,
            slot = slot,
            savedAtUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            x = position.x,
            y = position.y,
            z = position.z,
            playtimeSeconds = gameplay.PlaytimeSeconds,
            health = gameplay.Health,
            resource = gameplay.Resource,
            relics = gameplay.Relics,
            objectiveComplete = gameplay.ObjectiveComplete
        };
        var destination = PathFor(slot);
        var temporary = destination + ".tmp";
        try
        {
            Directory.CreateDirectory(SaveDirectory);
            File.WriteAllText(temporary, JsonUtility.ToJson(data));
            if (File.Exists(destination)) File.Delete(destination);
            File.Move(temporary, destination);
            return GameSaveResult.Success($"Saved to Slot {slot}.");
        }
        catch (Exception exception)
        {
            try { if (File.Exists(temporary)) File.Delete(temporary); } catch { /* Keep original error. */ }
            return GameSaveResult.Failure("Save failed: " + exception.Message);
        }
    }

    public GameSaveResult Load(int slot)
    {
        if (slot < 1 || slot > 3) return GameSaveResult.Failure("Choose a save slot from 1 to 3.");
        if (gameplay == null) return GameSaveResult.Failure("Gameplay state is unavailable.");
        if (!TryRead(slot, out var data, out var error)) return GameSaveResult.Failure(error);
        gameplay.RestoreState(new Vector3(data.x, data.y, data.z), data.playtimeSeconds, data.health, data.resource, data.relics, data.objectiveComplete);
        return GameSaveResult.Success($"Loaded Slot {slot}.");
    }

    private string PathFor(int slot) => Path.Combine(SaveDirectory, $"slot-{slot}.json");

    private bool TryRead(int requestedSlot, out SaveData data, out string error)
    {
        data = null;
        error = "Save data is corrupted or unavailable.";
        try
        {
            var path = PathFor(requestedSlot);
            if (!File.Exists(path))
            {
                error = "This save slot is empty.";
                return false;
            }
            data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
            if (data == null || data.schemaVersion != CurrentSchemaVersion || data.slot != requestedSlot
                || !IsFinite(data.x) || !IsFinite(data.y) || !IsFinite(data.z)
                || !IsFinite(data.playtimeSeconds) || data.playtimeSeconds < 0f
                || !IsFinite(data.health) || data.health < 0f || data.health > 100f
                || !IsFinite(data.resource) || data.resource < 0f || data.resource > 100f || data.relics < 0
                || data.savedAtUnixSeconds <= 0 || data.savedAtUnixSeconds > 253402300799L)
            {
                data = null;
                return false;
            }
            error = null;
            return true;
        }
        catch (Exception exception)
        {
            data = null;
            error = "Unable to read save: " + exception.Message;
            return false;
        }
    }

    private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

    [Serializable]
    private sealed class SaveData
    {
        public int schemaVersion;
        public int slot;
        public long savedAtUnixSeconds;
        public float x;
        public float y;
        public float z;
        public float playtimeSeconds;
        public float health = 100f;
        public float resource = 100f;
        public int relics;
        public bool objectiveComplete;
    }
}
