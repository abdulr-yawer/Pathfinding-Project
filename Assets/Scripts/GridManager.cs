using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;
using static PathfindingTile;

public class GridManager : MonoBehaviour
{
    public static GridManager Instance { get; private set; }

    [Header("References")]
    public Tilemap referenceTilemap;

    [Header("Updated Values")]
    public Cell[,] logicGrid;
    // Coordinate of cell origin in the original tilemap
    public Vector3Int gridOrigin; // Bottom-left in tilemap coords
    public int width;
    public int height; 
    public Vector2Int goalPosition = new Vector2Int(-1, -1);
    public bool goalPositionExists => goalPosition != new Vector2Int(-1, -1);

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        InitializeGridFromTilemap();
    }

    private void InitializeGridFromTilemap()
    {
        // Get tilemap bounds
        referenceTilemap.CompressBounds();
        BoundsInt bounds = referenceTilemap.cellBounds;
        gridOrigin = bounds.min;
        width = bounds.size.x;
        height = bounds.size.y;

        // Create logic grid
        logicGrid = new Cell[width, height];

        // Read from tilemap
        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                Vector3Int tilemapPos = new Vector3Int(
                    gridOrigin.x + x,
                    gridOrigin.y + y,
                    0
                );

                TileBase tile = referenceTilemap.GetTile(tilemapPos);

                if (tile is PathfindingTile pfTile)
                {
                    logicGrid[x, y] = new Cell(x, y, pfTile.tileType);

                    if (pfTile.tileType == CellTileType.Goal)
                    {
                        goalPosition = new Vector2Int(x, y);
                    }
                }
                else
                {
                    // Default to walkable if no tile or unknown type
                    logicGrid[x, y] = new Cell(x, y, CellTileType.Walkable);
                }
            }
        }
    }

    // Access methods
    public Cell GetCell(int x, int y)
    {
        if (IsInBounds(x, y))
            return logicGrid[x, y];
        return null;
    }

    public bool IsInBounds(int x, int y)
    {
        return x >= 0 && x < width && y >= 0 && y < height;
    }

    public bool IsWalkable(int x, int y)
    {
        Cell cell = GetCell(x, y);
        return cell != null && cell.IsWalkable();
    }

    // Convert between grid coords and world position
    public Vector3 GridToWorldPosition(int x, int y)
    {
        return referenceTilemap.CellToWorld(new Vector3Int(
            gridOrigin.x + x,
            gridOrigin.y + y,
            0
        ));
    }

    public Vector2Int WorldToGridPosition(Vector3 worldPos)
    {
        Vector3Int cellPos = referenceTilemap.WorldToCell(worldPos);
        return new Vector2Int(
            cellPos.x - gridOrigin.x,
            cellPos.y - gridOrigin.y
        );
    }

    // Get neighbors for a cell
    public Neighbors GetNeighbors(Cell cell)
    {
        return new Neighbors(this, cell);
    }

    // Convenience overload
    public Neighbors GetNeighbors(int x, int y)
    {
        Cell cell = GetCell(x, y);
        return cell != null ? new Neighbors(this, cell) : null;
    }
}

public class Cell
{
    public int x, y;
    public CellTileType type;

    // For A* pathfinding
    /// <summary>
    /// Distance from start
    /// </summary>
    public int gCost;
    /// <summary>
    /// Distance to goal (heuristic)
    /// </summary>
    public int hCost;
    public int fCost => gCost + hCost; // Total cost
    public Cell parent; // For path reconstruction

    public Cell(int x, int y, CellTileType type)
    {
        this.x = x;
        this.y = y;
        this.type = type;
    }

    public bool IsWalkable() => type == CellTileType.Walkable || type == CellTileType.Goal;
}

public class Neighbors
{
    private GridManager grid;
    private Cell center;

    public Cell Up => grid.GetCell(center.x, center.y + 1);
    public Cell Down => grid.GetCell(center.x, center.y - 1);
    public Cell Left => grid.GetCell(center.x - 1, center.y);
    public Cell Right => grid.GetCell(center.x + 1, center.y);

    // Diagonals
    public Cell UpRight => grid.GetCell(center.x + 1, center.y + 1);
    public Cell UpLeft => grid.GetCell(center.x - 1, center.y + 1);
    public Cell DownRight => grid.GetCell(center.x + 1, center.y - 1);
    public Cell DownLeft => grid.GetCell(center.x - 1, center.y - 1);

    public Neighbors(GridManager grid, Cell center)
    {
        this.grid = grid;
        this.center = center;
    }

    // Get all cardinal neighbors as list (for pathfinding)
    public List<Cell> GetCardinal()
    {
        List<Cell> neighbors = new List<Cell>();

        if (Up != null && Up.IsWalkable()) neighbors.Add(Up);
        if (Right != null && Right.IsWalkable()) neighbors.Add(Right);
        if (Down != null && Down.IsWalkable()) neighbors.Add(Down);
        if (Left != null && Left.IsWalkable()) neighbors.Add(Left);

        return neighbors;
    }

    // Get all neighbors including diagonals
    public List<Cell> GetAll()
    {
        List<Cell> neighbors = GetCardinal();

        if (UpRight != null && UpRight.IsWalkable()) neighbors.Add(UpRight);
        if (UpLeft != null && UpLeft.IsWalkable()) neighbors.Add(UpLeft);
        if (DownRight != null && DownRight.IsWalkable()) neighbors.Add(DownRight);
        if (DownLeft != null && DownLeft.IsWalkable()) neighbors.Add(DownLeft);

        return neighbors;
    }
}
