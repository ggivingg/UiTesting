namespace UiNity
{
    /// <summary>Game-owned bridge for pausing and resetting gameplay while uiNity owns presentation.</summary>
    public interface IGameplayPauseAdapter
    {
        bool IsPaused { get; }
        void SetPaused(bool paused);
        void ResetSession();
    }
}
