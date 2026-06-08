using System.Collections.Generic;
using UnityEngine;

public enum PathfindingAlgorithm
{
    AStar,
    Dijkstra,
    Greedy
}

public static class PathfindingCore
{
    // track how many tiles were explored in the last FindPath call
    public static int LastExploredCount { get; private set; }

    // Main entry point - returns final path
    public static List<Cell> FindPath(
        Cell startCell,
        Cell goalCell,
        PathfindingAlgorithm algorithm,
        bool allowDiagonal,
        Queue<Cell> explorationQueue = null // For visual pathfinding
        )
    {
        if (startCell == null || goalCell == null || !goalCell.IsWalkable())
        {
            Debug.LogError("Invalid start or goal cell");
            return null;
        }

        if (explorationQueue != null)
        {
            explorationQueue.Clear();
        }

        ResetCells();

        switch (algorithm)
        {
            case PathfindingAlgorithm.AStar:
                return FindPathAStar(startCell, goalCell, allowDiagonal, explorationQueue);
            case PathfindingAlgorithm.Dijkstra:
                return FindPathDijkstra(startCell, goalCell, allowDiagonal, explorationQueue);
            case PathfindingAlgorithm.Greedy:
                return FindPathGreedy(startCell, goalCell, allowDiagonal, explorationQueue);

            default:
                return null;
        }
    }

    private static List<Cell> FindPathAStar(
        Cell startCell,
        Cell goalCell,
        bool allowDiagonal,
        Queue<Cell> explorationQueue = null
    )
    {
        int exploredCount = 0;
        List<Cell> openSet = new List<Cell>();
        HashSet<Cell> closedSet = new HashSet<Cell>();

        openSet.Add(startCell);
        startCell.gCost = 0;
        startCell.hCost = GetCellDistance(startCell, goalCell, allowDiagonal);

        while (openSet.Count > 0)
        {
            Cell currentCell = GetLowestFCostCell(openSet);

            // Add to exploration queue for visual pathfinding
            if (explorationQueue != null)
            {
                explorationQueue.Enqueue(currentCell);
            }

            // Reached Goal
            if (currentCell == goalCell)
            {
                exploredCount++;
                LastExploredCount = exploredCount;
                return RetracePath(startCell, goalCell);
            }

            openSet.Remove(currentCell);
            closedSet.Add(currentCell); exploredCount++;

            // Check all neighbors
            Neighbors neighbors = GridManager.Instance.GetNeighbors(currentCell);
            List<Cell> walkableNeighbors;
            if (allowDiagonal)
            {
                walkableNeighbors = neighbors.GetAll();
            }
            else walkableNeighbors = neighbors.GetCardinal(); // 4-directional movement

            foreach (Cell neighbor in walkableNeighbors)
            {
                if (closedSet.Contains(neighbor))
                    continue;

                int costToNeighbor;
                // Check if it's a diagonal move (both X and Y coordinates changed)
                if (currentCell.x != neighbor.x && currentCell.y != neighbor.y)
                {
                    // Diagonal movement cost
                    costToNeighbor = 14;
                }
                else
                {
                    // Cardinal (horizontal or vertical) movement cost
                    costToNeighbor = 10;
                }

                int newGCost = currentCell.gCost + costToNeighbor;

                if (newGCost < neighbor.gCost || !openSet.Contains(neighbor))
                {
                    neighbor.gCost = newGCost;
                    neighbor.hCost = GetCellDistance(neighbor, goalCell, allowDiagonal);
                    neighbor.parent = currentCell;

                    if (!openSet.Contains(neighbor))
                    {
                        openSet.Add(neighbor);
                    }
                }
            }
        }

        // Failed to find path
        LastExploredCount = exploredCount;
        return null;
    }

    private static List<Cell> FindPathDijkstra(
        Cell startCell,
        Cell goalCell,
        bool allowDiagonal,
        Queue<Cell> explorationQueue = null
    )
    {
        // Dijkstra is like A* but without heuristic (h cost is always 0)
        // It explores uniformly in all directions based only on actual distance traveled
        int exploredCount = 0;
        List<Cell> openSet = new List<Cell>();
        HashSet<Cell> closedSet = new HashSet<Cell>();

        openSet.Add(startCell);
        startCell.gCost = 0;
        startCell.hCost = 0; // No heuristic in Dijkstra

        while (openSet.Count > 0)
        {
            // Get cell with lowest gCost (since hCost is always 0, fCost = gCost)
            Cell currentCell = GetLowestGCostCell(openSet);

            if (explorationQueue != null)
            {
                explorationQueue.Enqueue(currentCell);
            }

            if (currentCell == goalCell)
            {
                exploredCount++;
                LastExploredCount = exploredCount;
                return RetracePath(startCell, goalCell);
            }

            openSet.Remove(currentCell);
            closedSet.Add(currentCell); exploredCount++;

            Neighbors neighbors = GridManager.Instance.GetNeighbors(currentCell);
            List<Cell> walkableNeighbors = allowDiagonal ?
                neighbors.GetAll() : neighbors.GetCardinal();

            foreach (Cell neighbor in walkableNeighbors)
            {
                if (closedSet.Contains(neighbor))
                    continue;

                int costToNeighbor = (currentCell.x != neighbor.x && currentCell.y != neighbor.y) ? 14 : 10;
                int newGCost = currentCell.gCost + costToNeighbor;

                if (newGCost < neighbor.gCost || !openSet.Contains(neighbor))
                {
                    neighbor.gCost = newGCost;
                    neighbor.hCost = 0; // No heuristic
                    neighbor.parent = currentCell;

                    if (!openSet.Contains(neighbor))
                    {
                        openSet.Add(neighbor);
                    }
                }
            }
        }

        LastExploredCount = exploredCount;
        return null;
    }

    private static List<Cell> FindPathGreedy(
        Cell startCell,
        Cell goalCell,
        bool allowDiagonal,
        Queue<Cell> explorationQueue = null
    )
    {
        // Greedy Best-First Search only considers heuristic (distance to goal)
        // It ignores the actual distance traveled (gCost)
        // This makes it fast but not guaranteed to find the optimal path
        int exploredCount = 0;
        List<Cell> openSet = new List<Cell>();
        HashSet<Cell> closedSet = new HashSet<Cell>();

        openSet.Add(startCell);
        startCell.gCost = 0; // Still track it for consistency, but don't use it for selection
        startCell.hCost = GetCellDistance(startCell, goalCell, allowDiagonal);

        while (openSet.Count > 0)
        {
            // Get cell with lowest hCost (greedy towards goal)
            Cell currentCell = GetLowestHCostCell(openSet);

            if (explorationQueue != null)
            {
                explorationQueue.Enqueue(currentCell);
            }

            if (currentCell == goalCell)
            {
                exploredCount++;
                LastExploredCount = exploredCount;
                return RetracePath(startCell, goalCell);
            }

            openSet.Remove(currentCell);
            closedSet.Add(currentCell); exploredCount++;

            Neighbors neighbors = GridManager.Instance.GetNeighbors(currentCell);
            List<Cell> walkableNeighbors = allowDiagonal ?
                neighbors.GetAll() : neighbors.GetCardinal();

            foreach (Cell neighbor in walkableNeighbors)
            {
                if (closedSet.Contains(neighbor))
                    continue;

                // For greedy, we only care about heuristic
                if (!openSet.Contains(neighbor))
                {
                    int costToNeighbor = (currentCell.x != neighbor.x && currentCell.y != neighbor.y) ? 14 : 10;
                    neighbor.gCost = currentCell.gCost + costToNeighbor; // Track for path length
                    neighbor.hCost = GetCellDistance(neighbor, goalCell, allowDiagonal);
                    neighbor.parent = currentCell;
                    openSet.Add(neighbor);
                }
            }
        }

        LastExploredCount = exploredCount;
        return null;
    }


    private static void ResetCells()
    {
        foreach (Cell cell in GridManager.Instance.logicGrid)
        {
            cell.gCost = int.MaxValue;
            cell.hCost = 0;
            cell.parent = null;
        }
    }

    private static Cell GetLowestFCostCell(List<Cell> cells)
    {
        Cell lowest = cells[0];
        for (int i = 1; i < cells.Count; i++)
        {
            if (cells[i].fCost < lowest.fCost ||
                (cells[i].fCost == lowest.fCost && cells[i].hCost < lowest.hCost))
            {
                lowest = cells[i];
            }
        }
        return lowest;
    }

    private static Cell GetLowestGCostCell(List<Cell> cells)
    {
        Cell lowest = cells[0];
        for (int i = 1; i < cells.Count; i++)
        {
            if (cells[i].gCost < lowest.gCost)
            {
                lowest = cells[i];
            }
        }
        return lowest;
    }

    private static Cell GetLowestHCostCell(List<Cell> cells)
    {
        Cell lowest = cells[0];
        for (int i = 1; i < cells.Count; i++)
        {
            if (cells[i].hCost < lowest.hCost)
            {
                lowest = cells[i];
            }
        }
        return lowest;
    }

    private static int GetCellDistance(Cell a, Cell b, bool allowDiagonal)
    {
        int dx = Mathf.Abs(a.x - b.x);
        int dy = Mathf.Abs(a.y - b.y);

        if (allowDiagonal)
        {
            // Diagonal distance formula for 10/14 costs:
            // H = 14 * min(dx, dy) + 10 * abs(dx - dy)
            return 14 * Mathf.Min(dx, dy) + 10 * Mathf.Abs(dx - dy);
        }
        else
        {
            return 10 * (dx + dy); // Manhattan distance
        }
    }

    public static List<Cell> RetracePath(Cell startCell, Cell endCell)
    {
        List<Cell> path = new List<Cell>();
        Cell currentCell = endCell;

        while (currentCell != startCell)
        {
            path.Add(currentCell);
            currentCell = currentCell.parent;
        }
        path.Add(startCell);

        path.Reverse();
        return path;
    }
}