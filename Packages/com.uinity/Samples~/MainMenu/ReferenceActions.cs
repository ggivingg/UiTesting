using UiNity;
using UnityEngine;

public sealed class ReferenceActions : MonoBehaviour, IMenuActions
{
    public void StartGame() => Debug.Log("Reference demo: Start Game requested.");
    public void OpenSettings() => Debug.Log("Reference demo: Settings requested.");
    public void QuitGame() => Debug.Log("Reference demo: Quit requested.");
}
