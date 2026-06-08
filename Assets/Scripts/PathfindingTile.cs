using UnityEngine;
using UnityEngine.Tilemaps;

[CreateAssetMenu(fileName = "Pathfinding Tile", menuName = "Pathfinding/Tile")]
public class PathfindingTile : Tile
{
    public CellTileType tileType;
}

public enum CellTileType { Walkable, Obstacle, Goal, Unknown }