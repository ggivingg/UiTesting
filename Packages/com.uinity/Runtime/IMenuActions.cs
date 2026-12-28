namespace UiNity
{
    /// <summary>Game-owned actions remain explicit integration points.</summary>
    public interface IMenuActions
    {
        void StartGame();
        void OpenSettings();
        void QuitGame();
    }
}
