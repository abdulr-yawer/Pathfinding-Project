using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Controls simulation state: Play, Pause, Reset, and Speed
/// Manages mode switching between Edit and Simulation
/// </summary>
public class SimulationController : MonoBehaviour
{
    public static SimulationController Instance { get; private set; }

    MapEditorPainter painter => MapEditorPainter.Instance;       // Disable painting during simulation
    public enum SimulationState
    {
        Editing,
        Running,
        Paused
    }

    [Header("UI Buttons")]
    [SerializeField] private Button playPauseButton;
    [SerializeField] private Button resetButton;
    [SerializeField] private Button speedButton;

    [Header("Button Labels")]
    [SerializeField] private TextMeshProUGUI playPauseLabel;
    [SerializeField] private TextMeshProUGUI speedLabel;

    [Header("Speed Settings")]
    [SerializeField] private float[] speedSteps = { 0.5f, 1f, 2f, 4f };
    [SerializeField] private int defaultSpeedIndex = 1; // Index into speedSteps for normal speed


    [Header("Button Colors")]
    [SerializeField] private Color playColor = new Color(0.2f, 0.8f, 0.2f);
    [SerializeField] private Color pauseColor = new Color(0.9f, 0.7f, 0.1f);
    [SerializeField] private Color resetColor = new Color(0.9f, 0.3f, 0.3f);
    [SerializeField] private Color speedColor = new Color(0.3f, 0.6f, 1.0f);

    // State
    private SimulationState currentState = SimulationState.Editing;
    private int currentSpeedIndex;

    // Public read-only access
    public SimulationState CurrentState => currentState;
    public bool IsRunning => currentState == SimulationState.Running;
    public bool IsPaused => currentState == SimulationState.Paused;
    public bool IsEditing => currentState == SimulationState.Editing;

    // -------------------------------------------------------------------------
    #region Unity Lifecycle

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        currentSpeedIndex = defaultSpeedIndex;
        SetupButtons();
        UpdateUI();

        // Make sure timescale is clean on startup
        Time.timeScale = 1f;
    }

    private void OnDestroy()
    {
        // Always restore timescale when the controller is destroyed
        Time.timeScale = 1f;
    }

    #endregion

    // -------------------------------------------------------------------------
    #region Button Setup

    private void SetupButtons()
    {
        if (playPauseButton != null)
            playPauseButton.onClick.AddListener(OnPlayPauseClicked);

        if (resetButton != null)
            resetButton.onClick.AddListener(OnResetClicked);

        if (speedButton != null)
            speedButton.onClick.AddListener(OnSpeedClicked);

        // Tint buttons
        SetButtonColor(resetButton, resetColor);
        SetButtonColor(speedButton, speedColor);
    }

    #endregion

    // -------------------------------------------------------------------------
    #region Public Controls

    /// <summary>
    /// Starts simulation from edit mode, or pauses/resumes if already running.
    /// </summary>
    public void OnPlayPauseClicked()
    {
        switch (currentState)
        {
            case SimulationState.Editing:
                StartSimulation();
                break;

            case SimulationState.Running:
                PauseSimulation();
                break;

            case SimulationState.Paused:
                ResumeSimulation();
                break;
        }
    }

    /// <summary>
    /// Stops simulation, destroys agents, restores spawn indicators.
    /// Works from any state.
    /// </summary>
    public void OnResetClicked()
    {
        StopSimulation();
    }

    /// <summary>
    /// Cycles through speed steps. Active during Running or Paused states.
    /// </summary>
    public void OnSpeedClicked()
    {
        currentSpeedIndex = (currentSpeedIndex + 1) % speedSteps.Length;
        ApplyCurrentSpeed();
        UpdateUI();
    }

    #endregion

    // -------------------------------------------------------------------------
    #region State Transitions

    private void StartSimulation()
    {
        if (AgentSpawnConfig.Instance == null)
        {
            Debug.LogWarning("[SimulationController] AgentSpawnConfig not found!");
            return;
        }

        if (AgentSpawnConfig.Instance.SpawnPointCount == 0)
        {
            Debug.LogWarning("[SimulationController] No spawn points placed. Add agents before playing.");
            return;
        }

        currentState = SimulationState.Running;

        // Disable painting so the user can't edit while agents run
        if (painter != null) painter.enabled = false;

        // Spawn agents — they start their coroutines automatically via AgentBase.Start()
        AgentSpawnConfig.Instance.SpawnAllAgents();

        ApplyCurrentSpeed();
        UpdateUI();

        Debug.Log("[SimulationController] Simulation started.");
    }

    private void PauseSimulation()
    {
        currentState = SimulationState.Paused;
        Time.timeScale = 0f;
        UpdateUI();

        Debug.Log("[SimulationController] Simulation paused.");
    }

    private void ResumeSimulation()
    {
        currentState = SimulationState.Running;
        ApplyCurrentSpeed();
        UpdateUI();

        Debug.Log("[SimulationController] Simulation resumed.");
    }

    private void StopSimulation()
    {
        currentState = SimulationState.Editing;
        Time.timeScale = 1f;

        // Destroy all active agents and restore spawn indicators
        if (AgentSpawnConfig.Instance != null)
            AgentSpawnConfig.Instance.DespawnAllAgents();

        // Re-enable painting
        if (painter != null) painter.enabled = true;

        UpdateUI();

        Debug.Log("[SimulationController] Simulation reset.");
    }

    #endregion

    // -------------------------------------------------------------------------
    #region Speed

    private void ApplyCurrentSpeed()
    {
        // Only change timescale if we're actually running
        if (currentState == SimulationState.Running)
            Time.timeScale = speedSteps[currentSpeedIndex];
    }

    #endregion

    // -------------------------------------------------------------------------
    #region UI

    private void UpdateUI()
    {
        UpdatePlayPauseButton();
        UpdateSpeedButton();
        UpdateResetButton();
    }

    private void UpdatePlayPauseButton()
    {
        if (playPauseButton == null) return;

        switch (currentState)
        {
            case SimulationState.Editing:
                SetButtonColor(playPauseButton, playColor);
                if (playPauseLabel != null) playPauseLabel.text = ">  Play";
                break;

            case SimulationState.Running:
                SetButtonColor(playPauseButton, pauseColor);
                if (playPauseLabel != null) playPauseLabel.text = "||  Pause";
                break;

            case SimulationState.Paused:
                SetButtonColor(playPauseButton, playColor);
                if (playPauseLabel != null) playPauseLabel.text = ">  Resume";
                break;
        }
    }

    private void UpdateSpeedButton()
    {
        if (speedLabel != null)
            speedLabel.text = $"Speed: {speedSteps[currentSpeedIndex]}x";

        // Grey out speed button while editing (it has no effect then)
        //if (speedButton != null)
        //    speedButton.interactable = currentState != SimulationState.Editing;
    }

    private void UpdateResetButton()
    {
        // Grey out reset while in edit mode (nothing to reset)
        if (resetButton != null)
            resetButton.interactable = currentState != SimulationState.Editing;
    }

    public static void SetButtonColor(Button button, Color color)
    {
        if (button == null) return;

        ColorBlock cb = button.colors;
        cb.normalColor = color;
        cb.selectedColor = color;
        cb.highlightedColor = color * 1.1f;
        cb.pressedColor = color * 0.85f;
        button.colors = cb;
    }

    #endregion
}