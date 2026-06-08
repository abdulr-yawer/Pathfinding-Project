using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

/// <summary>
/// Agent with limited knowledge through vision cone
/// Explores map dynamically and recalculates path as new info is discovered
/// </summary>
public class AgentLimitedKnowledge : AgentBase
{
    [Header("Algorithm Settings")]
    public PathfindingAlgorithm explorationAlgorithm = PathfindingAlgorithm.AStar;

    [Header("Vision Settings")]
    public float visionConeSpread = 90f;
    public int visionConeLength = 5;
    public int raysPerCone = 20;

    [Header("Memory Visuals")]
    public Color memoryWalkableColor = new Color(0.5f, 1f, 0.5f, 0.3f);
    public Color memoryObstacleColor = new Color(1f, 0.3f, 0.3f, 0.5f);
    public Color memoryUnknownColor = new Color(0.3f, 0.3f, 0.3f, 0.2f);
    public Color visionConeColor = new Color(1f, 1f, 0f, 0.2f);
    public Color currentTargetColor = new Color(1f, 0.5f, 0f, 0.8f);

    // Memory system
    private MemoryCell[,] memoryGrid;
    private int gridWidth;
    private int gridHeight;
    private int[][] MovementOffsets => allowDiagonal ?
    new int[][] { new int[] {0,1}, new int[] {1,0}, new int[] {0,-1}, new int[] {-1,0},
                  new int[] {1,1}, new int[] {1,-1}, new int[] {-1,-1}, new int[] {-1,1} } :
    new int[][] { new int[] { 0, 1 }, new int[] { 1, 0 }, new int[] { 0, -1 }, new int[] { -1, 0 } };

    // Limited knowledge state
    private Vector2Int currentTarget;
    private List<Vector3> lastVisionConePoints = new List<Vector3>();

    // Metrics
    public int tilesObserved = 0;
    private int pathRecalculations = 0;
    private int totalFrontierCandidatesEvaluated = 0;
    private int tilesWalked = 0;
    private float totalComputationTime = 0f;

    #region Initialization

    protected override IEnumerator Initialize()
    {
        yield return new WaitForSeconds(0.5f);

        if (GridManager.Instance == null)
        {
            Debug.LogError("GridManager not found!");
            yield break;
        }

        SnapToGrid();
        InitializeMemoryGrid();
        SetInitialRotation();
        UpdateVisionAndMemory();

        totalFrontierCandidatesEvaluated = 0;
        tilesWalked = 0;
        totalComputationTime = 0f;
        startTime = Time.time;
        metrics.agentType = $"Limited Knowledge ({explorationAlgorithm})";
        metrics.agentName = gameObject.name;

        yield return StartCoroutine(ExecutePathfinding());
    }

    private void InitializeMemoryGrid()
    {
        gridWidth = GridManager.Instance.logicGrid.GetLength(0);
        gridHeight = GridManager.Instance.logicGrid.GetLength(1);

        memoryGrid = new MemoryCell[gridWidth, gridHeight];

        for (int x = 0; x < gridWidth; x++)
        {
            for (int y = 0; y < gridHeight; y++)
            {
                memoryGrid[x, y] = new MemoryCell(x, y, CellTileType.Unknown);
            }
        }

        memoryGrid[currentGridPosition.x, currentGridPosition.y].type = CellTileType.Walkable;

        Vector2Int goalPos = GridManager.Instance.goalPosition;
        memoryGrid[goalPos.x, goalPos.y].type = CellTileType.Goal;
    }

    private void SetInitialRotation()
    {
        Vector2Int goalPos = GridManager.Instance.goalPosition;
        Vector2Int directionToGoal = goalPos - currentGridPosition;

        currentRotation = GetSnappedRotation(directionToGoal);
        transform.rotation = Quaternion.Euler(0, 0, currentRotation);
    }

    #endregion

    #region Main Pathfinding Loop

    protected override IEnumerator ExecutePathfinding()
    {
        if (GridManager.Instance.goalPosition == new Vector2Int(-1, -1))
        {
            Debug.LogWarning($"[{gameObject.name}] No goal tile placed!");
            yield break;
        }

        while (true)
        {
            if (currentGridPosition == GridManager.Instance.goalPosition)
            {
                OnGoalReached();
                yield break;
            }

            // Determine next target and get path
            float computeStart = Time.realtimeSinceStartup;
            ExplorationResult result = DetermineNextTargetAndPath();
            totalComputationTime += Time.realtimeSinceStartup - computeStart;

            if (result == null || result.target == new Vector2Int(-1, -1))
            {
                if (showDebugLogs) Debug.LogWarning($"[{gameObject.name}] No reachable target found!");
                yield break;
            }

            currentTarget = result.target;
            currentPath = result.path;

            if (showDebugLogs) Debug.Log($"[{gameObject.name}] New target: ({currentTarget.x}, {currentTarget.y}), Path: {currentPath.Count} steps");

            Vector2Int directionToTarget = currentTarget - currentGridPosition;
            currentRotation = GetSnappedRotation(directionToTarget);
            transform.rotation = Quaternion.Euler(0, 0, currentRotation);
            bool memoryChanged = UpdateVisionAndMemory();

            // Rotate to target and update vision, recalculate until memory stabilizes
            yield return StartCoroutine(RecalculateUntilMemoryStable(memoryChanged));

            if (currentPath == null || currentPath.Count == 0)
            {
                continue; // Try picking new target
            }

            pathRecalculations++;

            // Follow the path
            yield return StartCoroutine(FollowPathWithRecalculation());
        }
    }

    private IEnumerator RecalculateUntilMemoryStable(bool isLastMemoryChanged = true)
    {
        bool memoryChanged = isLastMemoryChanged;

        while (memoryChanged)
        {

            if (showDebugLogs) Debug.Log($"[{gameObject.name}] Memory changed, recalculating...");

            float computeStart = Time.realtimeSinceStartup;
            ExplorationResult result = DetermineNextTargetAndPath();
            totalComputationTime += Time.realtimeSinceStartup - computeStart;

            if (result == null || result.target == new Vector2Int(-1, -1))
            {
                if (showDebugLogs) Debug.LogWarning($"[{gameObject.name}] No reachable target after recalculation!");
                currentPath = null;
                yield break;
            }

            if (result.target != currentTarget)
            {
                currentTarget = result.target;
                currentPath = result.path;

                Vector2Int directionToTarget = currentTarget - currentGridPosition;
                currentRotation = GetSnappedRotation(directionToTarget);
                transform.rotation = Quaternion.Euler(0, 0, currentRotation);

                memoryChanged = UpdateVisionAndMemory();
                pathRecalculations++;
            }
            else
            {
                currentPath = result.path;
                memoryChanged = false;
            }
        }
    }

    private IEnumerator FollowPathWithRecalculation()
    {
        currentPathIndex = 0;

        while (currentPathIndex < currentPath.Count)
        {
            yield return StartCoroutine(MoveToCell(currentPath[currentPathIndex]));
            tilesWalked++;
            print($"{metrics.agentName} has walked {tilesWalked} tiles so far");
            currentPathIndex++;

            bool memoryChanged = UpdateVisionAndMemory();

            if (memoryChanged)
            {
                yield return StartCoroutine(RecalculateUntilMemoryStable());

                if (currentPath == null || currentPath.Count == 0)
                {
                    yield break; // Exit to main loop for new target
                }

                currentPathIndex = 1; // Start from beginning of new path
            }
        }
    }

    #endregion

    #region Vision System

    private bool UpdateVisionAndMemory()
    {
        bool memoryChanged = false;
        lastVisionConePoints.Clear();

        float startAngle = currentRotation - (visionConeSpread / 2f);
        float angleStep = visionConeSpread / (raysPerCone - 1);

        Vector3 agentWorldPos = transform.position;

        for (int i = 0; i < raysPerCone; i++)
        {
            float angle = startAngle + (i * angleStep);
            Vector2 rayDirection = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));

            memoryChanged |= CastVisionRay(agentWorldPos, rayDirection, visionConeLength);
        }

        return memoryChanged;
    }

    private bool CastVisionRay(Vector3 startWorldPos, Vector2 direction, int maxDistance)
    {
        bool memoryChanged = false;

        for (int distance = 0; distance <= maxDistance; distance++)
        {
            Vector3 worldPos = startWorldPos + new Vector3(direction.x, direction.y, 0) * distance;
            Vector2Int gridPos = GridManager.Instance.WorldToGridPosition(worldPos);

            if (!GridManager.Instance.IsInBounds(gridPos.x, gridPos.y))
                break;

            Vector3 tileCenterWorld = GridManager.Instance.GridToWorldPosition(gridPos.x, gridPos.y) + new Vector3(0.5f, 0.5f);
            Vector2 directionToCenter = ((Vector2)tileCenterWorld - (Vector2)startWorldPos).normalized;
            float angleToCenter = Mathf.Atan2(directionToCenter.y, directionToCenter.x) * Mathf.Rad2Deg;
            float angleDiff = Mathf.Abs(Mathf.DeltaAngle(currentRotation, angleToCenter));

            if (angleDiff > visionConeSpread / 2f)
                continue;

            lastVisionConePoints.Add(tileCenterWorld);

            Cell actualCell = GridManager.Instance.GetCell(gridPos.x, gridPos.y);
            CellTileType actualType;

            if (gridPos == GridManager.Instance.goalPosition)
            {
                actualType = CellTileType.Goal;
            }
            else if (actualCell.IsWalkable())
            {
                actualType = CellTileType.Walkable;
            }
            else
            {
                actualType = CellTileType.Obstacle;
            }

            if (memoryGrid[gridPos.x, gridPos.y].type != actualType)
            {
                memoryGrid[gridPos.x, gridPos.y].type = actualType;
                memoryChanged = true;
                tilesObserved++;
            }

            if (actualType == CellTileType.Obstacle)
            {
                break;
            }
        }

        return memoryChanged;
    }

    #endregion

    #region Exploration Algorithm

    private ExplorationResult DetermineNextTargetAndPath()
    {

        MemoryCell startCell = memoryGrid[currentGridPosition.x, currentGridPosition.y];
        MemoryCell goalCell = memoryGrid[GridManager.Instance.goalPosition.x, GridManager.Instance.goalPosition.y];

        // Run a single Dijkstra pass from the agent's position.
        // This populates gCost for every reachable cell in one pass,
        // replacing the old approach of running a separate FindPath per frontier candidate.
        RunDijkstraPass(startCell);


        // If the goal is reachable, go directly to it
        if (goalCell.gCost < int.MaxValue)
        {
            if (showDebugLogs) Debug.Log($"[{gameObject.name}] Path to goal found!");
            List<Cell> cellPath = ConvertMemoryPathToCellPath(RetraceMemoryPath(startCell, goalCell));
            return new ExplorationResult(GridManager.Instance.goalPosition, cellPath);
        }

        // Otherwise find the best frontier using exploration algorithm scoring
        return FindBestReachableUnknownTile(startCell, goalCell);
    }

    /// <summary>
    /// Runs a full Dijkstra expansion from the start cell through all known walkable cells.
    /// After this call, every reachable MemoryCell has its gCost and parent set correctly.
    /// Unknown tiles are treated as impassable (same as obstacles).
    /// </summary>
    private void RunDijkstraPass(MemoryCell start)
    {
        ResetMemoryCells();

        List<MemoryCell> openSet = new List<MemoryCell>();
        HashSet<MemoryCell> closedSet = new HashSet<MemoryCell>();

        start.gCost = 0;
        openSet.Add(start);

        while (openSet.Count > 0)
        {
            // Pick lowest gCost cell
            MemoryCell current = openSet[0];
            for (int i = 1; i < openSet.Count; i++)
            {
                if (openSet[i].gCost < current.gCost)
                    current = openSet[i];
            }

            openSet.Remove(current);
            closedSet.Add(current);

            // Expand all walkable neighbors (unknown = impassable, frontier targets excluded here)
            
            foreach (int[] offset in MovementOffsets)
            {
                int nx = current.x + offset[0];
                int ny = current.y + offset[1];

                if (!GridManager.Instance.IsInBounds(nx, ny))
                    continue;

                MemoryCell neighbor = memoryGrid[nx, ny];

                if (closedSet.Contains(neighbor))
                    continue;

                // Only expand through walkable or goal tiles
                if (neighbor.type != CellTileType.Walkable && neighbor.type != CellTileType.Goal)
                    continue;

                int moveCost = (current.x != neighbor.x && current.y != neighbor.y) ? 14 : 10;
                int newGCost = current.gCost + moveCost;

                if (newGCost < neighbor.gCost)
                {
                    neighbor.gCost = newGCost;
                    neighbor.parent = current;

                    if (!openSet.Contains(neighbor))
                        openSet.Add(neighbor);
                }
            }
        }
    }

    private ExplorationResult FindBestReachableUnknownTile(MemoryCell startCell, MemoryCell goalCell)
    {
        MemoryCell bestFrontier = null;
        MemoryCell bestFrontierNeighbor = null;
        int bestScore = int.MaxValue;

        for (int x = 0; x < gridWidth; x++)
        {
            for (int y = 0; y < gridHeight; y++)
            {
                MemoryCell cell = memoryGrid[x, y];

                // Must be an unknown tile adjacent to known walkable space
                if (cell.type != CellTileType.Unknown)
                    continue;

                if (!IsAdjacentToKnownWalkable(x, y))
                    continue;

                // Must be reachable — find its reachable walkable neighbor with lowest gCost
                // The frontier tile itself is unknown so it won't have a gCost from the Dijkstra pass.
                // We use the minimum gCost among its known walkable neighbors as a proxy.
                int accessCost = GetFrontierAccessCost(x, y, out var bestNeighbor);

                print($"Found frontier at {cell.x}, {cell.y}, that is reachable with access cost {accessCost}");
                if (accessCost >= int.MaxValue - 1)
                {
                    Debug.Log($"Frontier ({x},{y}) skipped - unreachable");
                    continue;
                }

                totalFrontierCandidatesEvaluated++;

                int distanceToGoal = GetMemoryCellDistance(cell, goalCell, allowDiagonal);
                int score = CalculateExplorationScore(accessCost, distanceToGoal);

                if (score < bestScore)
                {
                    bestScore = score;
                    bestFrontier = cell;
                    bestFrontierNeighbor = bestNeighbor;
                }
            }
        }

        if (bestFrontier == null)
            return null;

        // Now run a single path retrieval to the best frontier's accessible neighbor,
        // then extend one step into the frontier tile itself.
        List<MemoryCell> memoryPath = RetraceMemoryPath(startCell, bestFrontierNeighbor);
        memoryPath.Add(bestFrontier);
        List<Cell> path = ConvertMemoryPathToCellPath(memoryPath); 

        if (path == null || path.Count == 0)
            return null;

        return new ExplorationResult(new Vector2Int(bestFrontier.x, bestFrontier.y), path);
    }

    /// <summary>
    /// Returns the lowest gCost among the known walkable neighbors of a frontier tile.
    /// This is the effective access cost to reach the frontier from the agent.
    /// </summary>
    private int GetFrontierAccessCost(int x, int y, out MemoryCell bestNeighbor)
    {
        bestNeighbor = null;
        int minCost =  int.MaxValue;

        foreach (int[] offset in MovementOffsets)
        {
            int nx = x + offset[0];
            int ny = y + offset[1];

            if (!GridManager.Instance.IsInBounds(nx, ny))
                continue;

            MemoryCell neighbor = memoryGrid[nx, ny];
            int moveCost = (offset[0] != 0 && offset[1] != 0) ? 14 : 10;
            if (neighbor.type == CellTileType.Walkable && neighbor.gCost != int.MaxValue)
            {
                int cost = neighbor.gCost + moveCost;
                if (cost < minCost)
                {
                    minCost = cost;
                    bestNeighbor = neighbor;
                }
            }
        }

        return minCost;
    }
    

    private int CalculateExplorationScore(int accessCost, int distanceToGoal)
    {
        switch (explorationAlgorithm)
        {
            case PathfindingAlgorithm.AStar:
                return accessCost + distanceToGoal;

            case PathfindingAlgorithm.Dijkstra:
                return accessCost;

            case PathfindingAlgorithm.Greedy:
                return distanceToGoal;

            default:
                return distanceToGoal;
        }
    }

    private List<Cell> ConvertMemoryPathToCellPath(List<MemoryCell> memoryPath)
    {
        List<Cell> cellPath = new List<Cell>();
        foreach (MemoryCell mc in memoryPath)
        {
            cellPath.Add(GridManager.Instance.GetCell(mc.x, mc.y));
        }
        return cellPath;
    }

    #endregion

    #region Memory Pathfinding

    private bool IsAdjacentToKnownWalkable(int x, int y)
    {
        foreach (int[] offset in MovementOffsets)
        {
            int nx = x + offset[0];
            int ny = y + offset[1];

            if (GridManager.Instance.IsInBounds(nx, ny))
            {
                if (memoryGrid[nx, ny].type == CellTileType.Walkable)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private void ResetMemoryCells()
    {
        for (int x = 0; x < gridWidth; x++)
        {
            for (int y = 0; y < gridHeight; y++)
            {
                memoryGrid[x, y].gCost = int.MaxValue;
                memoryGrid[x, y].hCost = 0;
                memoryGrid[x, y].parent = null;
            }
        }
    }

    private int GetMemoryCellDistance(MemoryCell a, MemoryCell b, bool diagonal)
    {
        int dx = Mathf.Abs(a.x - b.x);
        int dy = Mathf.Abs(a.y - b.y);

        if (diagonal)
        {
            return 14 * Mathf.Min(dx, dy) + 10 * Mathf.Abs(dx - dy);
        }
        else
        {
            return 10 * (dx + dy);
        }
    }

    private List<MemoryCell> RetraceMemoryPath(MemoryCell start, MemoryCell end)
    {
        List<MemoryCell> path = new List<MemoryCell>();
        MemoryCell current = end;

        while (current != start && current != null)
        {
            path.Add(current);
            current = current.parent;
        }
        path.Add(start);

        path.Reverse();
        return path;
    }

    #endregion

    #region Metrics & Visualization

    protected override void OnGoalReached()
    {
        metrics.agentType = $"Limited Knowledge ({explorationAlgorithm}, Diagonal:{allowDiagonal})";
        metrics.timeToComplete = Time.time - startTime;
        metrics.tilesObserved = tilesObserved;
        metrics.tilesWalked = tilesWalked;
        metrics.pathRecalculations = pathRecalculations;
        metrics.frontierCandidatesEvaluated = totalFrontierCandidatesEvaluated;
        metrics.computationTime = totalComputationTime;
        metrics.PrintResults();

        if (showDebugLogs) Debug.Log($"[{gameObject.name}] Path recalculations: {pathRecalculations}");
    }

    protected override void OnDrawGizmos()
    {
        if (GridManager.Instance == null || memoryGrid == null)
            return;

        // Draw memory grid
        for (int x = 0; x < gridWidth; x++)
        {
            for (int y = 0; y < gridHeight; y++)
            {
                Vector3 pos = GridManager.Instance.GridToWorldPosition(x, y) + new Vector3(0.5f, 0.5f);

                switch (memoryGrid[x, y].type)
                {
                    case CellTileType.Walkable:
                        Gizmos.color = memoryWalkableColor;
                        Gizmos.DrawCube(pos, Vector3.one * 0.9f);
                        break;
                    case CellTileType.Obstacle:
                        Gizmos.color = memoryObstacleColor;
                        Gizmos.DrawCube(pos, Vector3.one * 0.9f);
                        break;
                    case CellTileType.Unknown:
                        Gizmos.color = memoryUnknownColor;
                        Gizmos.DrawCube(pos, Vector3.one * 0.9f);
                        break;
                }
            }
        }

        // Draw current target
        if (currentTarget != new Vector2Int(-1, -1))
        {
            Vector3 targetPos = GridManager.Instance.GridToWorldPosition(currentTarget.x, currentTarget.y) + new Vector3(0.5f, 0.5f);
            Gizmos.color = currentTargetColor;
            Gizmos.DrawCube(targetPos, Vector3.one * 1.1f);
        }

        // Draw vision cone
        Gizmos.color = visionConeColor;
        foreach (Vector3 point in lastVisionConePoints)
        {
            Gizmos.DrawSphere(point, 0.15f);
        }

        // Draw base gizmos (path and direction)
        base.OnDrawGizmos();
    }

    #endregion
}

// Helper classes
public class MemoryCell
{
    public int x, y;
    public CellTileType type;

    public int gCost;
    public int hCost;
    public int fCost => gCost + hCost;
    public MemoryCell parent;

    public MemoryCell(int x, int y, CellTileType type)
    {
        this.x = x;
        this.y = y;
        this.type = type;
        this.gCost = int.MaxValue;
        this.hCost = 0;
        this.parent = null;
    }
}

public class ExplorationResult
{
    public Vector2Int target;
    public List<Cell> path;

    public ExplorationResult(Vector2Int target, List<Cell> path)
    {
        this.target = target;
        this.path = path;
    }
}