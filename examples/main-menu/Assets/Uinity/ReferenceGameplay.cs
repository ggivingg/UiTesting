using UiNity;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Reference-only adapter demonstrating game-owned pause and session reset behavior.</summary>
public sealed class ReferenceGameplay : MonoBehaviour, IGameplayPauseAdapter, IGameplayHudAdapter
{
    [SerializeField] private Transform movable;
    [SerializeField] private Transform collectible;
    [SerializeField] private Transform hazard;
    [SerializeField] private Transform recovery;
    [SerializeField] private Transform beacon;
    [SerializeField] private AudioSource effectsSource;
    [SerializeField] private AudioClip interactionClip;
    [SerializeField] private AudioClip collectibleClip;
    public bool IsPaused { get; private set; }
    public int ResetCount { get; private set; }
    public Vector3 Position => movable != null ? movable.position : Vector3.zero;
    public float PlaytimeSeconds { get; private set; }
    public float Health { get; private set; } = 100f;
    public float Resource { get; private set; } = 100f;
    public int Relics { get; private set; }
    public bool ObjectiveComplete { get; private set; }
    public string ContextPrompt { get; private set; } = string.Empty;
    public float MovementSpeed { get; private set; } = 3f;
    private Renderer movableRenderer;
    private bool wasMoving;
    public GameplayHudState CurrentState => new GameplayHudState(Health, 100f, "Health", Resource, 100f, "Energy", Relics, "Relics", ObjectiveComplete ? "Objective complete — interact with the beacon" : "Collect the relic and reach the beacon", ContextPrompt);
    public event System.Action<GameplayHudState> StateChanged;
    private Vector3 startPosition;
    private float previousTimeScale = 1f;

    private void Awake()
    {
        if (movable != null) startPosition = movable.position;
        if (movable != null) movableRenderer = movable.GetComponent<Renderer>();
    }

    private void Start() => PublishHud();

    private void Update()
    {
        if (IsPaused || movable == null) return;
        PlaytimeSeconds += Time.deltaTime;
        var direction = Vector2.zero;
        if (Keyboard.current != null)
        {
            if (Keyboard.current.leftArrowKey.isPressed || Keyboard.current.aKey.isPressed) direction.x--;
            if (Keyboard.current.rightArrowKey.isPressed || Keyboard.current.dKey.isPressed) direction.x++;
            if (Keyboard.current.downArrowKey.isPressed || Keyboard.current.sKey.isPressed) direction.y--;
            if (Keyboard.current.upArrowKey.isPressed || Keyboard.current.wKey.isPressed) direction.y++;
        }
        if (Gamepad.current != null) direction += Gamepad.current.leftStick.ReadValue();
        var isMoving = direction.sqrMagnitude > 0.01f;
        if (isMoving && !wasMoving) PlayEffect(interactionClip);
        wasMoving = isMoving;
        var position = movable.position + new Vector3(direction.x, direction.y, 0f) * (MovementSpeed * Time.deltaTime);
        movable.position = new Vector3(Mathf.Clamp(position.x, -4.3f, 4.3f), Mathf.Clamp(position.y, -2.3f, 2.3f), position.z);
        if (collectible != null && collectible.gameObject.activeSelf && Vector3.Distance(movable.position, collectible.position) < 0.8f)
        {
            PlayEffect(collectibleClip);
            collectible.gameObject.SetActive(false); Relics++; PublishHud();
        }
        if (hazard != null && Vector3.Distance(movable.position, hazard.position) < 1f && Time.frameCount % 30 == 0)
        {
            Health = Mathf.Max(0f, Health - 10f); PublishHud();
        }
        if (recovery != null && Vector3.Distance(movable.position, recovery.position) < 1f && Health < 100f && Time.frameCount % 30 == 0)
        {
            Health = Mathf.Min(100f, Health + 10f); PublishHud();
        }
        var nearBeacon = beacon != null && Vector3.Distance(movable.position, beacon.position) < 1.5f;
        if (nearBeacon && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            if (ObjectiveComplete) { ObjectiveComplete = false; PlayEffect(interactionClip); }
            else if (Relics > 0) { ObjectiveComplete = true; PlayEffect(interactionClip); }
            PublishHud();
        }
        var nearCollectible = collectible != null && collectible.gameObject.activeSelf && Vector3.Distance(movable.position, collectible.position) < 1.5f;
        var prompt = nearBeacon ? (ObjectiveComplete ? "E  Interact with beacon" : Relics > 0 ? "E  Complete objective" : "Collect a relic first") : nearCollectible ? "Move close to collect" : string.Empty;
        if (prompt != ContextPrompt) { ContextPrompt = prompt; PublishHud(); }
        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame && Resource >= 25f)
        {
            Resource -= 25f; PublishHud();
        }
        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
        {
            Resource = Mathf.Min(100f, Resource + 25f); PublishHud();
        }
    }

    public void SetMovementSpeed(float value) => MovementSpeed = Mathf.Clamp(value, 1f, 8f);
    public void SetCubeColor(string value)
    {
        if (movableRenderer == null && movable != null) movableRenderer = movable.GetComponent<Renderer>();
        if (movableRenderer == null) return;
        movableRenderer.material.color = value == "Azure" ? new Color(0.36f, 0.63f, 0.94f)
            : value == "Mint" ? new Color(0.32f, 0.78f, 0.62f) : new Color(0.84f, 0.61f, 0.38f);
    }

    public void SetPaused(bool paused)
    {
        if (paused == IsPaused) return;
        if (paused) previousTimeScale = Time.timeScale;
        IsPaused = paused;
        Time.timeScale = paused ? 0f : previousTimeScale;
    }

    public void ResetSession()
    {
        ResetCount++;
        if (movable != null) movable.position = startPosition;
        PlaytimeSeconds = 0f;
        Health = 100f; Resource = 100f; Relics = 0; ObjectiveComplete = false; ContextPrompt = string.Empty;
        if (collectible != null) collectible.gameObject.SetActive(true);
        PublishHud();
    }

    public void RestoreState(Vector3 position, float playtimeSeconds, float health = 100f, float resource = 100f, int relics = 0, bool objectiveComplete = false)
    {
        if (movable != null) movable.position = position;
        PlaytimeSeconds = Mathf.Max(0f, playtimeSeconds);
        Health = Mathf.Clamp(health, 0f, 100f); Resource = Mathf.Clamp(resource, 0f, 100f); Relics = Mathf.Max(0, relics); ObjectiveComplete = objectiveComplete;
        if (collectible != null) collectible.gameObject.SetActive(Relics == 0);
        ContextPrompt = string.Empty;
        PublishHud();
    }

    private void PublishHud() => StateChanged?.Invoke(CurrentState);

    private void PlayEffect(AudioClip clip)
    {
        if (effectsSource != null && clip != null) effectsSource.PlayOneShot(clip);
    }
}
