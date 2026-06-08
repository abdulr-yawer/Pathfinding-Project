using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Agent that visualizes pathfinding algorithm exploration
/// Moves as the algorithm explores cells
/// </summary>
public class AgentVisualPathfinding : AgentBase
{
    [Header("Algorithm Settings")]
    public PathfindingAlgorithm algorithm = PathfindingAlgorithm.AStar;

    [Header("Visualization Settings")]
    public float stepDelay = 0.5f;
    public Color exploredColor = new Color(1f, 0.5f, 0f, 0.3f);

    private Queue<Cell> explorationQueue = new Queue<Cell>();
    private List<Cell> visitedCells = new List<Cell>();

    protected override IEnumerator ExecutePathfinding()
    {
        if (GridManager.Instance.goalPosition == new Vector2Int(-1, -1))
        {
            Debug.LogWarning($"[{gameObject.name}] No goal tile placed!");
            yield break;
        }

        Cell startCell = GridManager.Instance.GetCell(currentGridPosition.x, currentGridPosition.y);
        Cell goalCell = GridManager.Instance.GetCell(
            GridManager.Instance.goalPosition.x,
            GridManager.Instance.goalPosition.y
        );

        visitedCells.Clear();
        explorationQueue.Clear();

        float computeStart = Time.realtimeSinceStartup;

        // Calculate path with exploration tracking
        currentPath = PathfindingCore.FindPath(
            startCell,
            goalCell,
            algorithm,
            allowDiagonal,
            explorationQueue
        );

        float computeTime = Time.realtimeSinceStartup - computeStart;

        metrics.agentType = $"Visual ({algorithm})";
        metrics.computationTime = computeTime;
        metrics.pathLength = currentPath?.Count ?? 0;
        metrics.tilesExplored = visitedCells.Count;

        // Move through exploration queue
        while (explorationQueue.Count > 0)
        {
            Cell cell = explorationQueue.Dequeue();
            visitedCells.Add(cell);

            Vector3 targetPosition = GridManager.Instance.GridToWorldPosition(cell.x, cell.y)
                + new Vector3(0.5f, 0.5f);

            transform.position = targetPosition;
            currentGridPosition = new Vector2Int(cell.x, cell.y);

            yield return new WaitForSeconds(stepDelay);
        }

        if (currentPath != null && currentPath.Count > 0)
        {
            metrics.tilesExplored = visitedCells.Count;
            if (showDebugLogs) Debug.Log($"[{gameObject.name}] Explored {visitedCells.Count} tiles");
            OnGoalReached();
        }
        else
        {
            Debug.LogWarning($"[{gameObject.name}] No path found!");
        }
    }

    protected override void OnDrawGizmos()
    {

        if (visitedCells == null || visitedCells.Count == 0 || GridManager.Instance == null)
            return;

        // Draw explored cells
        Gizmos.color = exploredColor;
        foreach (Cell cell in visitedCells)
        {
            Vector3 pos = GridManager.Instance.GridToWorldPosition(cell.x, cell.y)
                + new Vector3(0.5f, 0.5f);
            Gizmos.DrawCube(pos, Vector3.one * 0.8f);
        }
        base.OnDrawGizmos();
    }
}