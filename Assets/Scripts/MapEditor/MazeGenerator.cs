using UnityEngine;
using UnityEngine.Tilemaps;
using System.Collections.Generic;

public class MazeGenerator : MonoBehaviour
{
    [Header("References")]
    public Tilemap tilemap;
    public PathfindingTile walkableTile;
    public PathfindingTile obstacleTile;
    public PathfindingTile goalTile;

    [Header("Settings")]
    public int width = 60;
    public int height = 40;
    public Vector2Int startPos = new Vector2Int(0, 0);

    [Header("Found Goal")]
    [SerializeField] private Vector2Int currentGoalPos;

    [ContextMenu("Generate Maze")]
    public void Generate()
    {
        if (tilemap == null || walkableTile == null || obstacleTile == null || goalTile == null)
        {
            Debug.LogError("Please assign all references in the inspector.");
            return;
        }

        // 1. Automatically find where you painted the goal
        if (!ScanForGoal())
        {
            Debug.LogWarning("No Goal Tile found on the tilemap! Using default or manual goalPos.");
        }

        // 2. Clear and Fill with Walls
        // We do this AFTER scanning so we don't wipe the goal we're looking for
        tilemap.ClearAllTiles();
        FillWithWalls();

        // 3. Generate Maze Logic
        GenerateRecursiveBacktracker();

        // 4. Final Placement
        SetTile(startPos.x, startPos.y, walkableTile);
        SetTile(currentGoalPos.x, currentGoalPos.y, goalTile);

        Debug.Log($"Maze Generated! Goal found at: {currentGoalPos}");
    }

    private bool ScanForGoal()
    {
        // We scan the tilemap bounds to find the goal tile you painted manually
        BoundsInt bounds = tilemap.cellBounds;

        for (int x = bounds.xMin; x < bounds.xMax; x++)
        {
            for (int y = bounds.yMin; y < bounds.yMax; y++)
            {
                Vector3Int pos = new Vector3Int(x, y, 0);
                TileBase tile = tilemap.GetTile(pos);

                // Checking if the tile is your PathfindingTile and is a Goal
                if (tile is PathfindingTile pfTile && pfTile.tileType == CellTileType.Goal)
                {
                    // Convert back to local grid coordinates (starting from 0,0)
                    currentGoalPos = new Vector2Int(x - bounds.xMin, y - bounds.yMin);
                    return true;
                }
            }
        }
        return false;
    }

    private void FillWithWalls()
    {
        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                SetTile(x, y, obstacleTile);
            }
        }
    }

    private void GenerateRecursiveBacktracker()
    {
        bool[,] visited = new bool[width, height];
        Stack<Vector2Int> stack = new Stack<Vector2Int>();

        Vector2Int current = new Vector2Int(
            startPos.x % 2 == 0 ? startPos.x + 1 : startPos.x,
            startPos.y % 2 == 0 ? startPos.y + 1 : startPos.y
        );

        visited[current.x, current.y] = true;
        SetTile(current.x, current.y, walkableTile);
        stack.Push(current);

        while (stack.Count > 0)
        {
            current = stack.Peek();
            List<Vector2Int> neighbors = GetUnvisitedNeighbors(current, visited);

            if (neighbors.Count > 0)
            {
                Vector2Int chosen = neighbors[Random.Range(0, neighbors.Count)];
                Vector2Int wall = current + (chosen - current) / 2;
                SetTile(wall.x, wall.y, walkableTile);
                SetTile(chosen.x, chosen.y, walkableTile);
                visited[chosen.x, chosen.y] = true;
                stack.Push(chosen);
            }
            else
            {
                stack.Pop();
            }
        }
    }

    private List<Vector2Int> GetUnvisitedNeighbors(Vector2Int p, bool[,] visited)
    {
        List<Vector2Int> list = new List<Vector2Int>();
        Vector2Int[] dirs = { Vector2Int.up * 2, Vector2Int.down * 2, Vector2Int.left * 2, Vector2Int.right * 2 };

        foreach (var d in dirs)
        {
            Vector2Int neighbor = p + d;
            if (neighbor.x > 0 && neighbor.x < width - 1 && neighbor.y > 0 && neighbor.y < height - 1)
            {
                if (!visited[neighbor.x, neighbor.y])
                    list.Add(neighbor);
            }
        }
        return list;
    }

    private void SetTile(int x, int y, TileBase tile)
    {
        // Adjusting to match your GridManager's gridOrigin approach
        tilemap.SetTile(new Vector3Int(tilemap.cellBounds.xMin + x, tilemap.cellBounds.yMin + y, 0), tile);
    }
}