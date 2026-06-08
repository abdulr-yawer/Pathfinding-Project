using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Agent with full knowledge of the map
/// Calculates complete path before moving
/// </summary>
public class AgentFullKnowledge : AgentBase
{
    [Header("Algorithm Settings")]
    public PathfindingAlgorithm algorithm = PathfindingAlgorithm.AStar;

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

        // Calculate entire path upfront
        /// Log the start time of computation.
        float computeStart = Time.realtimeSinceStartup;
        currentPath = PathfindingCore.FindPath(
            startCell,
            goalCell,
            algorithm,
            allowDiagonal
        );
        float computeTime = Time.realtimeSinceStartup - computeStart;

        metrics.agentType = $"Full Knowledge ({algorithm}, Diagonal:{allowDiagonal})";
        metrics.computationTime = computeTime;

        if (currentPath == null || currentPath.Count == 0)
        {
            Debug.LogWarning($"[{gameObject.name}] No path found!");
            yield break;
        }

        
        metrics.pathLength = currentPath.Count;
        metrics.tilesExplored = PathfindingCore.LastExploredCount; // explained below


        if (showDebugLogs) Debug.Log($"[{gameObject.name}] Path calculated: {currentPath.Count} steps");

        // Follow the path
        currentPathIndex = 0;
        while (currentPathIndex < currentPath.Count)
        {
            yield return StartCoroutine(MoveToCell(currentPath[currentPathIndex]));
            currentPathIndex++;
        }

        OnGoalReached();
    }
}