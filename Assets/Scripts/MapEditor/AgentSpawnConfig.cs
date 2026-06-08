using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

/// <summary>
/// Stores configuration for spawning agents in the map editor
/// Manages agent spawn points and their settings
/// </summary>
public class AgentSpawnConfig : MonoBehaviour
{
    public static AgentSpawnConfig Instance { get; private set; }

    [Header("Agent Prefabs")]
    [SerializeField] private GameObject fullKnowledgeAgentPrefab;
    [SerializeField] private GameObject limitedKnowledgeAgentPrefab;
    [SerializeField] private GameObject visualPathfindingAgentPrefab;

    [Header("Agent Colors")]
    [SerializeField] private Color fullKnowledgeColor = new Color(0.2f, 0.6f, 1f); // Blue
    [SerializeField] private Color limitedKnowledgeColor = new Color(1f, 0.6f, 0.2f); // Orange
    [SerializeField] private Color visualPathfindingColor = new Color(0.6f, 0.2f, 1f); // Purple

    [Header("Spawn Indicator")]
    [SerializeField] private GameObject spawnPointIndicatorPrefab; // Must have SpriteRenderer and TextMeshPro child

    // Current agent configuration
    private AgentType currentAgentType = AgentType.FullKnowledge;
    private PathfindingAlgorithm explorationAlgorithm = PathfindingAlgorithm.AStar;
    private bool isDiagonal = false;

    // List of spawn points
    private List<AgentSpawnPoint> spawnPoints = new List<AgentSpawnPoint>();

    public enum AgentType
    {
        FullKnowledge,
        LimitedKnowledge,
        VisualPathfinding
    }

    // Public properties
    public AgentType CurrentAgentType => currentAgentType;
    public PathfindingAlgorithm ExplorationAlgorithm => explorationAlgorithm;
    public bool IsDiagonal => isDiagonal;
    public int SpawnPointCount => spawnPoints.Count;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    /// <summary>
    /// Attempts to place an agent spawn point at the given position
    /// </summary>
    public bool TryPlaceSpawnPoint(Vector2Int gridPosition)
    {
        if (GridManager.Instance == null)
            return false;

        // Check if position is valid (walkable tile)
        if (!GridManager.Instance.IsInBounds(gridPosition.x, gridPosition.y))
        {
            Debug.LogWarning("Cannot place agent outside grid bounds!");
            return false;
        }

        Cell cell = GridManager.Instance.GetCell(gridPosition.x, gridPosition.y);
        if (cell.type != CellTileType.Walkable)
        {
            Debug.LogWarning("Agents can only be placed on walkable tiles!");
            return false;
        }

        // Check if spawn point already exists at this position
        if (HasSpawnPointAt(gridPosition))
        {
            Debug.LogWarning("A spawn point already exists at this position!");
            return false;
        }

        // Create spawn point
        CreateSpawnPoint(gridPosition);
        return true;
    }

    /// <summary>
    /// Removes spawn point at the given position
    /// </summary>
    public bool RemoveSpawnPointAt(Vector2Int gridPosition)
    {
        for (int i = spawnPoints.Count - 1; i >= 0; i--)
        {
            if (spawnPoints[i].gridPosition == gridPosition)
            {
                Destroy(spawnPoints[i].visualIndicator);
                spawnPoints.RemoveAt(i);
                Debug.Log($"Removed spawn point at ({gridPosition.x}, {gridPosition.y})");
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Checks if a spawn point exists at the given position
    /// </summary>
    public bool HasSpawnPointAt(Vector2Int gridPosition)
    {
        foreach (var spawnPoint in spawnPoints)
        {
            if (spawnPoint.gridPosition == gridPosition)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Clears all spawn points
    /// </summary>
    public void ClearAllSpawnPoints()
    {
        foreach (var spawnPoint in spawnPoints)
        {
            if (spawnPoint.visualIndicator != null)
                Destroy(spawnPoint.visualIndicator);
        }
        spawnPoints.Clear();
        Debug.Log("All spawn points cleared");
    }

    /// <summary>
    /// Spawns all configured agents for simulation
    /// </summary>
    public List<GameObject> SpawnAllAgents()
    {
        List<GameObject> spawnedAgents = new List<GameObject>();

        int num = 0;
        foreach (var spawnPoint in spawnPoints)
        {
            GameObject agentPrefab = GetAgentPrefab(spawnPoint.agentType);

            if (agentPrefab == null)
            {
                Debug.LogError($"No prefab assigned for agent type: {spawnPoint.agentType}");
                continue;
            }

            Vector3 worldPos = GridManager.Instance.GridToWorldPosition(
                spawnPoint.gridPosition.x,
                spawnPoint.gridPosition.y
            ) + new Vector3(0.5f, 0.5f, 0);

            GameObject agent = Instantiate(agentPrefab, worldPos, Quaternion.identity);
            agent.name = $"{spawnPoint.agentType}_Agent_{num}";

            ConfigureAgent(agent, spawnPoint);

            // Set agent color
            SetAgentColor(agent, GetColorForAgentType(spawnPoint.agentType));

            spawnedAgents.Add(agent);

            if (spawnPoint.visualIndicator != null)
                spawnPoint.visualIndicator.SetActive(false);
            num++;
        }

        Debug.Log($"Spawned {spawnedAgents.Count} agents");
        return spawnedAgents;
    }

    /// <summary>
    /// Removes all spawned agents (called when returning to edit mode)
    /// </summary>
    public void DespawnAllAgents()
    {
        AgentBase[] agents = FindObjectsByType<AgentBase>(FindObjectsSortMode.None);
        foreach (var agent in agents)
        {
            Destroy(agent.gameObject);
        }

        foreach (var spawnPoint in spawnPoints)
        {
            if (spawnPoint.visualIndicator != null)
                spawnPoint.visualIndicator.SetActive(true);
        }

        Debug.Log("All agents despawned");
    }

    private void CreateSpawnPoint(Vector2Int gridPosition)
    {
        AgentSpawnPoint spawnPoint = new AgentSpawnPoint
        {
            gridPosition = gridPosition,
            agentType = currentAgentType,
            explorationAlgorithm = explorationAlgorithm,
            isDiagonal = isDiagonal,
        };

        GameObject indicator = CreateSpawnIndicator(gridPosition, spawnPoint);
        spawnPoint.visualIndicator = indicator;

        spawnPoints.Add(spawnPoint);

        Debug.Log($"Placed {currentAgentType} spawn point at ({gridPosition.x}, {gridPosition.y})");
    }

    private GameObject CreateSpawnIndicator(Vector2Int gridPosition, AgentSpawnPoint spawnPoint)
    {
        GameObject indicator;
        Color agentColor = GetColorForAgentType(spawnPoint.agentType);

        if (spawnPointIndicatorPrefab != null)
        {
            indicator = Instantiate(spawnPointIndicatorPrefab, transform);

            // Set color
            if (indicator.TryGetComponent<SpriteRenderer>(out var renderer))
            {
                renderer.color = agentColor;
            }

            // Set text
            TextMeshPro text = indicator.GetComponentInChildren<TextMeshPro>();
            if (text != null)
            {
                text.text = GetAlgorithmText(spawnPoint);
            }
        }
        else
        {
            Debug.LogWarning("No spawn point indicator prefab assigned! Please assign one in the inspector.");
            indicator = new GameObject($"SpawnPoint_{gridPosition.x}_{gridPosition.y}");
            indicator.transform.parent = transform;
        }

        Vector3 worldPos = GridManager.Instance.GridToWorldPosition(gridPosition.x, gridPosition.y)
            + new Vector3(0.5f, 0.5f, 0);
        indicator.transform.position = worldPos;

        return indicator;
    }

    private string GetAlgorithmText(AgentSpawnPoint spawnPoint)
    {
        string explorationShort = GetAlgorithmShorthand(spawnPoint.explorationAlgorithm);
        return explorationShort;
    }

    private string GetAlgorithmShorthand(PathfindingAlgorithm algorithm)
    {
        switch (algorithm)
        {
            case PathfindingAlgorithm.AStar:
                return "A*";
            case PathfindingAlgorithm.Greedy:
                return "G";
            case PathfindingAlgorithm.Dijkstra:
                return "D";
            default:
                return "?";
        }
    }

    private Color GetColorForAgentType(AgentType type)
    {
        switch (type)
        {
            case AgentType.FullKnowledge:
                return fullKnowledgeColor;
            case AgentType.LimitedKnowledge:
                return limitedKnowledgeColor;
            case AgentType.VisualPathfinding:
                return visualPathfindingColor;
            default:
                return Color.white;
        }
    }

    private GameObject GetAgentPrefab(AgentType type)
    {
        switch (type)
        {
            case AgentType.FullKnowledge:
                return fullKnowledgeAgentPrefab;
            case AgentType.LimitedKnowledge:
                return limitedKnowledgeAgentPrefab;
            case AgentType.VisualPathfinding:
                return visualPathfindingAgentPrefab;
            default:
                return null;
        }
    }

    private void SetAgentColor(GameObject agent, Color color)
    {
        // Try to set color on SpriteRenderer
        SpriteRenderer spriteRenderer = agent.GetComponent<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            spriteRenderer.color = color;
        }

        // Also try children
        SpriteRenderer[] childRenderers = agent.GetComponentsInChildren<SpriteRenderer>();
        foreach (var renderer in childRenderers)
        {
            renderer.color = color;
        }
    }

    private void ConfigureAgent(GameObject agent, AgentSpawnPoint spawnPoint)
    {
        switch (spawnPoint.agentType)
        {
            case AgentType.FullKnowledge:
                var fullKnowledge = agent.GetComponent<AgentFullKnowledge>();
                if (fullKnowledge != null)
                {
                    fullKnowledge.algorithm = spawnPoint.explorationAlgorithm;
                    fullKnowledge.allowDiagonal = spawnPoint.isDiagonal;
                }
                break;

            case AgentType.LimitedKnowledge:
                var limitedKnowledge = agent.GetComponent<AgentLimitedKnowledge>();
                if (limitedKnowledge != null)
                {
                    limitedKnowledge.explorationAlgorithm = spawnPoint.explorationAlgorithm;
                    limitedKnowledge.allowDiagonal = spawnPoint.isDiagonal;
                }
                break;

            case AgentType.VisualPathfinding:
                var visualPathfinding = agent.GetComponent<AgentVisualPathfinding>();
                if (visualPathfinding != null)
                {
                    visualPathfinding.algorithm = spawnPoint.explorationAlgorithm;
                    visualPathfinding.allowDiagonal = spawnPoint.isDiagonal;
                }
                break;
        }
    }

    // Public setters for UI
    public void SetAgentType(AgentType type)
    {
        currentAgentType = type;
        Debug.Log($"Selected agent type: {type}");
    }

    public void SetExplorationAlgorithm(PathfindingAlgorithm algorithm)
    {
        explorationAlgorithm = algorithm;
        Debug.Log($"Selected exploration algorithm: {algorithm}");
    }

    public void SwitchAgentDiagonal()
    {
        SetAgentDiagonal(!isDiagonal);
    }

    public void SetAgentDiagonal(bool diagonalAllowed)
    {
        isDiagonal = diagonalAllowed;
    }

    public void CycleAgentType()
    {
        currentAgentType = (AgentType)(((int)currentAgentType + 1) % 3);
        Debug.Log($"Cycled to agent type: {currentAgentType}");
    }

    public void CycleExplorationAlgorithm()
    {
        explorationAlgorithm = (PathfindingAlgorithm)(((int)explorationAlgorithm + 1) % 3);
        Debug.Log($"Cycled to exploration algorithm: {explorationAlgorithm}");
    }

    // Context menu for setting button colors
    [ContextMenu("Update Full Knowledge Button Color")]
    public void UpdateFullKnowledgeButtonColor()
    {
        Debug.Log($"Full Knowledge Color: #{ColorUtility.ToHtmlStringRGB(fullKnowledgeColor)}");
    }

    [ContextMenu("Update Limited Knowledge Button Color")]
    public void UpdateLimitedKnowledgeButtonColor()
    {
        Debug.Log($"Limited Knowledge Color: #{ColorUtility.ToHtmlStringRGB(limitedKnowledgeColor)}");
    }

    [ContextMenu("Update Visual Pathfinding Button Color")]
    public void UpdateVisualPathfindingButtonColor()
    {
        Debug.Log($"Visual Pathfinding Color: #{ColorUtility.ToHtmlStringRGB(visualPathfindingColor)}");
    }

    // Data class for spawn points
    [System.Serializable]
    private class AgentSpawnPoint
    {
        public Vector2Int gridPosition;
        public AgentType agentType;
        public PathfindingAlgorithm explorationAlgorithm;
        public GameObject visualIndicator;
        public bool isDiagonal;
    }
}