using System.Collections.Generic;

namespace UiNity
{
    /// <summary>State of one game-owned save slot.</summary>
    public enum GameSaveSlotState
    {
        Empty,
        Available,
        Corrupted
    }

    /// <summary>UI-safe metadata for a slot. The game remains responsible for save serialization.</summary>
    public readonly struct GameSaveSlotMetadata
    {
        public readonly int Slot;
        public readonly GameSaveSlotState State;
        public readonly long SavedAtUnixSeconds;
        public readonly string Playtime;
        public readonly string ErrorMessage;

        public GameSaveSlotMetadata(int slot, GameSaveSlotState state, long savedAtUnixSeconds = 0,
            string playtime = null, string errorMessage = null)
        {
            Slot = slot;
            State = state;
            SavedAtUnixSeconds = savedAtUnixSeconds;
            Playtime = playtime;
            ErrorMessage = errorMessage;
        }
    }

    /// <summary>Result of a save or load operation.</summary>
    public readonly struct GameSaveResult
    {
        public readonly bool Succeeded;
        public readonly string Message;

        private GameSaveResult(bool succeeded, string message)
        {
            Succeeded = succeeded;
            Message = message;
        }

        public static GameSaveResult Success(string message) => new GameSaveResult(true, message);
        public static GameSaveResult Failure(string message) => new GameSaveResult(false, message);
    }

    /// <summary>
    /// Game-owned persistence adapter. Implementations enumerate UI metadata and serialize/restore
    /// the game's own state; uiNity only presents slots and routes the user's choices.
    /// </summary>
    public interface IGameSaveAdapter
    {
        IReadOnlyList<GameSaveSlotMetadata> GetSaveSlots();
        GameSaveResult Save(int slot);
        GameSaveResult Load(int slot);
    }
}
