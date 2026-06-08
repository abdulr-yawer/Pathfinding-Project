using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;

/// <summary>
/// Handles UI for the map editor
/// Connects buttons to painter and agent spawn functionality
/// </summary>
public class MapEditorUI : MonoBehaviour
{
    MapEditorPainter painter => MapEditorPainter.Instance;

    [Header("Tile Type Buttons")]
    [SerializeField] private Button walkableButton;
    [SerializeField] private Button obstacleButton;
    [SerializeField] private Button goalButton;

    [Header("Tool Buttons")]
    [SerializeField] private Button brushButton;
    [SerializeField] private Button boxButton;
    [SerializeField] private Button agentButton;

    [Header("Agent Type Buttons")]
    [SerializeField] private Button fullKnowledgeButton;
    [SerializeField] private Button limitedKnowledgeButton;
    [SerializeField] private Button visualPathfindingButton;

    [Header("Diagonal Button")]
    [SerializeField] private Button diagonalButton;
    [SerializeField] private TextMeshProUGUI diagonalLabel;
    public Color diagonalButtonColorTrue = Color.green;
    public Color diagonalButtonColorFalse = Color.red;


    [Header("Exploration Algorithm Buttons")]
    [SerializeField] private Button explorationAStarButton;
    [SerializeField] private Button explorationGreedyButton;
    [SerializeField] private Button explorationDijkstraButton;

    [Header("Walking Algorithm Buttons (Deprecated)")]
    [SerializeField] private Button walkingAStarButton;
    [SerializeField] private Button walkingGreedyButton;
    [SerializeField] private Button walkingDijkstraButton;
    [SerializeField] private GameObject walkingAlgorithmPanel; // Panel to show/hide

    [Header("Status Display")]
    [SerializeField] private TextMeshProUGUI currentToolText;
    [SerializeField] private TextMeshProUGUI currentTileTypeText;
    [SerializeField] private TextMeshProUGUI currentAgentTypeText;
    [SerializeField] private TextMeshProUGUI spawnPointCountText;

    [Header("Button Colors")]
    [SerializeField] private Color selectedColor = new Color(0.3f, 0.8f, 0.3f);
    [SerializeField] private Color normalColor = Color.white;

    private void Start()
    {
        SetupButtonListeners();
        UpdateUI();
    }

    private void SetupButtonListeners()
    {
        // Tile type buttons
        if (walkableButton != null)
            walkableButton.onClick.AddListener(() => OnTileTypeSelected(CellTileType.Walkable));

        if (obstacleButton != null)
            obstacleButton.onClick.AddListener(() => OnTileTypeSelected(CellTileType.Obstacle));

        if (goalButton != null)
            goalButton.onClick.AddListener(() => OnTileTypeSelected(CellTileType.Goal));

        // Tool buttons
        if (brushButton != null)
            brushButton.onClick.AddListener(() => OnToolSelected(MapEditorPainter.PaintTool.Brush));

        if (boxButton != null)
            boxButton.onClick.AddListener(() => OnToolSelected(MapEditorPainter.PaintTool.Box));

        if (agentButton != null)
            agentButton.onClick.AddListener(() => OnToolSelected(MapEditorPainter.PaintTool.Agent));

        // Agent type buttons
        if (fullKnowledgeButton != null)
            fullKnowledgeButton.onClick.AddListener(() => OnAgentTypeSelected(AgentSpawnConfig.AgentType.FullKnowledge));

        if (limitedKnowledgeButton != null)
            limitedKnowledgeButton.onClick.AddListener(() => OnAgentTypeSelected(AgentSpawnConfig.AgentType.LimitedKnowledge));

        if (visualPathfindingButton != null)
            visualPathfindingButton.onClick.AddListener(() => OnAgentTypeSelected(AgentSpawnConfig.AgentType.VisualPathfinding));

        if (diagonalButton != null)
            diagonalButton.onClick.AddListener(() => OnDiagonalSelected());


        // Exploration algorithm buttons
        if (explorationAStarButton != null)
            explorationAStarButton.onClick.AddListener(() => OnExplorationAlgorithmSelected(PathfindingAlgorithm.AStar));

        if (explorationGreedyButton != null)
            explorationGreedyButton.onClick.AddListener(() => OnExplorationAlgorithmSelected(PathfindingAlgorithm.Greedy));

        if (explorationDijkstraButton != null)
            explorationDijkstraButton.onClick.AddListener(() => OnExplorationAlgorithmSelected(PathfindingAlgorithm.Dijkstra));


    }

    private void OnDiagonalSelected()
    {
        if (AgentSpawnConfig.Instance != null)
        {
            AgentSpawnConfig.Instance.SwitchAgentDiagonal();
            UpdateUI();
        }
    }

    private void Update()
    {
        UpdateUI();
    }

    private void OnTileTypeSelected(CellTileType type)
    {
        if (painter != null)
        {
            painter.SetTileType(type);
            UpdateUI();
        }
    }

    private void OnToolSelected(MapEditorPainter.PaintTool tool)
    {
        if (painter != null)
        {
            painter.SetTool(tool);
            UpdateUI();
        }
    }

    private void OnAgentTypeSelected(AgentSpawnConfig.AgentType type)
    {
        if (AgentSpawnConfig.Instance != null)
        {
            AgentSpawnConfig.Instance.SetAgentType(type);
            UpdateUI();
        }
    }

    private void OnExplorationAlgorithmSelected(PathfindingAlgorithm algorithm)
    {
        if (AgentSpawnConfig.Instance != null)
        {
            AgentSpawnConfig.Instance.SetExplorationAlgorithm(algorithm);
            UpdateUI();
        }
    }

    private void UpdateUI()
    {
        UpdateButtonHighlights();
        UpdateDiagonalButton();
        UpdateStatusText();
    }

    private void UpdateDiagonalButton()
    {
        bool isDiagonal = AgentSpawnConfig.Instance.IsDiagonal;
        if (isDiagonal)
        {
            SimulationController.SetButtonColor(diagonalButton, diagonalButtonColorTrue);
            diagonalLabel.text = "Diagonal Movement: True";
        }
        else
        {
            SimulationController.SetButtonColor(diagonalButton, diagonalButtonColorFalse);
            diagonalLabel.text = "Diagonal Movement: False";
        }
    }

    private void UpdateButtonHighlights()
    {
        if (painter == null || AgentSpawnConfig.Instance == null)
            return;

        // Update tile type button colors
        SetButtonColor(walkableButton, painter.CurrentTileType == CellTileType.Walkable);
        SetButtonColor(obstacleButton, painter.CurrentTileType == CellTileType.Obstacle);
        SetButtonColor(goalButton, painter.CurrentTileType == CellTileType.Goal);

        // Update tool button colors
        SetButtonColor(brushButton, painter.CurrentTool == MapEditorPainter.PaintTool.Brush);
        SetButtonColor(boxButton, painter.CurrentTool == MapEditorPainter.PaintTool.Box);
        SetButtonColor(agentButton, painter.CurrentTool == MapEditorPainter.PaintTool.Agent);

        // Update agent type button colors
        SetButtonColor(fullKnowledgeButton, AgentSpawnConfig.Instance.CurrentAgentType == AgentSpawnConfig.AgentType.FullKnowledge);
        SetButtonColor(limitedKnowledgeButton, AgentSpawnConfig.Instance.CurrentAgentType == AgentSpawnConfig.AgentType.LimitedKnowledge);
        SetButtonColor(visualPathfindingButton, AgentSpawnConfig.Instance.CurrentAgentType == AgentSpawnConfig.AgentType.VisualPathfinding);

        // Update exploration algorithm button colors
        SetButtonColor(explorationAStarButton, AgentSpawnConfig.Instance.ExplorationAlgorithm == PathfindingAlgorithm.AStar);
        SetButtonColor(explorationGreedyButton, AgentSpawnConfig.Instance.ExplorationAlgorithm == PathfindingAlgorithm.Greedy);
        SetButtonColor(explorationDijkstraButton, AgentSpawnConfig.Instance.ExplorationAlgorithm == PathfindingAlgorithm.Dijkstra);

    }

    private void UpdateStatusText()
    {
        if (painter == null || AgentSpawnConfig.Instance == null)
            return;

        if (currentToolText != null)
        {
            currentToolText.text = $"Tool: {painter.CurrentTool}";
        }

        if (currentTileTypeText != null)
        {
            currentTileTypeText.text = $"Tile: {painter.CurrentTileType}";
        }

        if (currentAgentTypeText != null)
        {
            currentAgentTypeText.text = $"Agent: {AgentSpawnConfig.Instance.CurrentAgentType}";
        }

        if (spawnPointCountText != null)
        {
            spawnPointCountText.text = $"Spawn Points: {AgentSpawnConfig.Instance.SpawnPointCount}";
        }
    }

    private void SetButtonColor(Button button, bool isSelected)
    {
        if (button == null)
            return;

        ColorBlock colors = button.colors;
        colors.normalColor = isSelected ? selectedColor : normalColor;
        colors.selectedColor = isSelected ? selectedColor : normalColor;
        button.colors = colors;
    }
}