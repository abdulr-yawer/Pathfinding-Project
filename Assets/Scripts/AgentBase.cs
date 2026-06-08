using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Base class for all pathfinding agents
/// Contains common functionality like grid positioning, movement, and metrics
/// </summary>
public abstract class AgentBase : MonoBehaviour
{
    [Header("Movement Settings")]
    public float moveSpeed = 5f;
    public bool allowDiagonal = false;

    [Header("Visuals")]
    public Color pathColor = Color.cyan;
    public bool showDebugLogs = true;

    // Agent state
    protected Vector2Int currentGridPosition;
    protected List<Cell> currentPath;
    protected int currentPathIndex;
    protected float currentRotation;

    // Metrics
    protected PathfindingMetrics metrics = new PathfindingMetrics();
    protected float startTime;

    protected virtual void Start()
    {
        StartPathing();
    }

    [ContextMenu("Restart Pathing")]
    public void StartPathing()
    {
        StartCoroutine(Initialize());
    }

    protected virtual IEnumerator Initialize()
    {
        yield return new WaitForSeconds(0.5f);

        if (GridManager.Instance == null)
        {
            Debug.LogError("GridManager not found!");
            yield break;
        }

        metrics.agentName = gameObject.name;

        SnapToGrid();
        startTime = Time.time;

        yield return StartCoroutine(ExecutePathfinding());
    }

    /// <summary>
    /// Main pathfinding logic - override in derived classes
    /// </summary>
    protected abstract IEnumerator ExecutePathfinding();

    [ContextMenu("Snap to Grid")]
    protected void SnapToGrid()
    {
        currentGridPosition = GridManager.Instance.WorldToGridPosition(transform.position);

        if (!GridManager.Instance.IsInBounds(currentGridPosition.x, currentGridPosition.y))
        {
            Debug.LogWarning($"Agent is outside grid bounds at {currentGridPosition}");
            return;
        }

        Vector3 cellCenter = GridManager.Instance.GridToWorldPosition(currentGridPosition.x, currentGridPosition.y);
        transform.position = cellCenter + new Vector3(0.5f, 0.5f);

        if (showDebugLogs) Debug.Log($"[{gameObject.name}] Snapped to ({currentGridPosition.x}, {currentGridPosition.y})");
    }

    protected float GetSnappedRotation(Vector2Int direction)
    {
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

        if (allowDiagonal)
        {
            return Mathf.Round(angle / 45f) * 45f;
        }
        else
        {
            return Mathf.Round(angle / 90f) * 90f;
        }
    }

    protected IEnumerator MoveToCell(Cell targetCell)
    {
        Vector3 targetPosition = GridManager.Instance.GridToWorldPosition(targetCell.x, targetCell.y)
            + new Vector3(0.5f, 0.5f);

        Vector2Int direction = new Vector2Int(targetCell.x, targetCell.y) - currentGridPosition;
        currentRotation = GetSnappedRotation(direction);
        transform.rotation = Quaternion.Euler(0, 0, currentRotation);

        while (Vector3.Distance(transform.position, targetPosition) > 0.01f)
        {
            transform.position = Vector3.MoveTowards(
                transform.position,
                targetPosition,
                moveSpeed * Time.deltaTime
            );
            yield return null;
        }

        transform.position = targetPosition;
        currentGridPosition = new Vector2Int(targetCell.x, targetCell.y);
    }

    protected virtual void OnGoalReached()
    {
        metrics.timeToComplete = Time.time - startTime;
        metrics.pathLength = currentPath?.Count ?? 0;
        metrics.PrintResults();

        if (showDebugLogs) Debug.Log($"[{gameObject.name}] Goal Reached!");
        enabled = false;
    }

    protected virtual void OnDrawGizmos()
    {
        if (currentPath == null || currentPath.Count == 0 || GridManager.Instance == null)
            return;

        // Draw current path
        Gizmos.color = pathColor;
        for (int i = 0; i < currentPath.Count - 1; i++)
        {
            Vector3 start = GridManager.Instance.GridToWorldPosition(currentPath[i].x, currentPath[i].y)
                + new Vector3(0.5f, 0.5f);
            Vector3 end = GridManager.Instance.GridToWorldPosition(currentPath[i + 1].x, currentPath[i + 1].y)
                + new Vector3(0.5f, 0.5f);
            Gizmos.DrawLine(start, end);
        }

        // Draw direction indicator
        Vector3 forward = new Vector3(
            Mathf.Cos(currentRotation * Mathf.Deg2Rad),
            Mathf.Sin(currentRotation * Mathf.Deg2Rad),
            0
        );
        Gizmos.color = Color.white;
        Gizmos.DrawLine(transform.position, transform.position + forward * 0.7f);
    }
}

public class PathfindingMetrics
{
    public string agentName;
    public string agentType;

    // Shared
    // Actual time to reach the goal.
    public float timeToComplete;
    // Total computation time (Time while not walking)
    public float computationTime;

    // Full Knowledge / Visual
    // Length of the created path.
    public int pathLength;
    // Amount of tiles explored during the calculation.
    public int tilesExplored;

    // Limited Knowledge
    // Amount of tiles observed by the agent.
    public int tilesObserved;
    // Amount of tiles walked by the agent.
    public int tilesWalked;
    // Amount of times the path was recalculated due to new visionary info.
    public int pathRecalculations;
    // Amount of times frontier tiles were evaluated to pick a new frontier target.
    public int frontierCandidatesEvaluated;

    public void PrintResults()
    {
        StringBuilder sb = new StringBuilder();

        sb.AppendLine($"=== {agentName} ({agentType}) Results ===");
        sb.AppendLine($"Time to Goal: {timeToComplete:F2}s");
        sb.AppendLine($"Computation Time: {computationTime:F6}s");

        if (agentType.StartsWith("Limited"))
        {
            sb.AppendLine($"Tiles Observed: {tilesObserved}");
            sb.AppendLine($"Tiles Walked: {tilesWalked}");
            sb.AppendLine($"Path Recalculations: {pathRecalculations}");
            sb.AppendLine($"Frontier Candidates Evaluated: {frontierCandidatesEvaluated}");
        }
        else
        {
            sb.AppendLine($"Path Length: {pathLength} tiles");
            sb.AppendLine($"Tiles Explored: {tilesExplored}");
        }

        var result = sb.ToString();
        Debug.Log(result);
        // Copies result into clipboard.
        GUIUtility.systemCopyBuffer = result;
    }
}