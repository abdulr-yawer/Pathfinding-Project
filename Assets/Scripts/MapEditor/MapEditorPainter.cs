using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;

/// <summary>
/// Handles painting tiles in the map editor
/// Supports brush and box tools with tile type selection
/// Uses generated Input Actions class
/// </summary>
public class MapEditorPainter : MonoBehaviour
{
    public static MapEditorPainter Instance;
    TileHoverTracker hoverTracker => TileHoverTracker.instance;
    AgentSpawnConfig agentSpawnConfig => AgentSpawnConfig.Instance;


    [Header("Tile References")]
    [SerializeField] private PathfindingTile walkableTile;
    [SerializeField] private PathfindingTile obstacleTile;
    [SerializeField] private PathfindingTile goalTile;
    
    [Header("Tool Settings")]
    [SerializeField] private Color boxPreviewColor = new Color(1f, 1f, 0f, 0.2f);
    
    // Current state
    private CellTileType currentTileType = CellTileType.Walkable;
    private PaintTool currentTool = PaintTool.Brush;
    
    // Box tool state
    private bool isDrawingBox = false;
    private Vector2Int boxStartPosition;
    private Vector2Int boxEndPosition;
    
    // Box preview visual
    private GameObject boxPreviewObject;
    private SpriteRenderer boxPreviewRenderer;
    
    // Input actions - assign your generated class here
    private MapEditorInputActions inputActions;
    
    public enum PaintTool
    {
        Brush,
        Box,
        Agent
    }
    
    // Public properties
    public CellTileType CurrentTileType => currentTileType;
    public PaintTool CurrentTool => currentTool;
    
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        inputActions = new MapEditorInputActions();
        CreateBoxPreview();
    }
    
    private void OnEnable()
    {
        // Enable the action map
        inputActions.MapEditor.Enable();
        
        // Subscribe to paint actions
        inputActions.MapEditor.Paint.performed += ctx => OnPaintPerformed();
        inputActions.MapEditor.Paint.canceled += ctx => OnPaintCanceled();
        
        // Subscribe to right-click for removing spawn points
        inputActions.MapEditor.RemoveSpawnPoint.performed += ctx => OnRemoveSpawnPoint();
        
        // Subscribe to tile type/agent type cycling (1, 2, 3)
        inputActions.MapEditor.SelectWalkable.performed += ctx => SetTileType(CellTileType.Walkable);
        inputActions.MapEditor.SelectObstacle.performed += ctx => SetTileType(CellTileType.Obstacle);
        inputActions.MapEditor.SelectGoal.performed += ctx => SetTileType(CellTileType.Goal);
        
        // Subscribe to algorithm cycling (E for exploration, W for walking)
        inputActions.MapEditor.CycleExplorationAlgorithm.performed += ctx => CycleExplorationAlgorithm();
        
        // Subscribe to tool switching
        inputActions.MapEditor.SwitchTool.performed += ctx => SwitchTool();
    }
    
    private void OnDisable()
    {
        // Unsubscribe from all actions
        inputActions.MapEditor.Paint.performed -= ctx => OnPaintPerformed();
        inputActions.MapEditor.Paint.canceled -= ctx => OnPaintCanceled();
        inputActions.MapEditor.RemoveSpawnPoint.performed -= ctx => OnRemoveSpawnPoint();
        inputActions.MapEditor.SelectWalkable.performed -= ctx => SetTileType(CellTileType.Walkable);
        inputActions.MapEditor.SelectObstacle.performed -= ctx => SetTileType(CellTileType.Obstacle);
        inputActions.MapEditor.SelectGoal.performed -= ctx => SetTileType(CellTileType.Goal);
        inputActions.MapEditor.CycleExplorationAlgorithm.performed -= ctx => CycleExplorationAlgorithm();
        inputActions.MapEditor.SwitchTool.performed -= ctx => SwitchTool();
        
        inputActions.MapEditor.Disable();
    }
    
    private void CreateBoxPreview()
    {
        boxPreviewObject = new GameObject("BoxPreview");
        boxPreviewObject.transform.parent = transform;
        
        boxPreviewRenderer = boxPreviewObject.AddComponent<SpriteRenderer>();
        
        // Create simple square sprite
        Texture2D texture = new Texture2D(1, 1);
        texture.SetPixel(0, 0, Color.white);
        texture.Apply();
        
        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1);
        boxPreviewRenderer.sprite = sprite;
        boxPreviewRenderer.color = boxPreviewColor;
        boxPreviewRenderer.sortingOrder = 99; // Just below hover highlight
        
        boxPreviewObject.SetActive(false);
    }
    
    private void Update()
    {
        if (currentTool == PaintTool.Box && isDrawingBox && hoverTracker.IsHoveringValidTile)
        {
            UpdateBoxPreview();
        }
    }

    private bool IsPointerOverUI()
    {
        PointerEventData eventData = new PointerEventData(EventSystem.current)
        {
            position = Mouse.current.position.ReadValue()
        };

        List<RaycastResult> results = new List<RaycastResult>();
        EventSystem.current.RaycastAll(eventData, results);
        return results.Count > 0;
    }

    private void OnPaintPerformed()
    {
        if (IsPointerOverUI())
            return;

        if (!hoverTracker.IsHoveringValidTile)
            return;
        
        if (currentTool == PaintTool.Brush)
        {
            StartBrushPainting();
        }
        else if (currentTool == PaintTool.Box)
        {
            StartBoxSelection();
        }
        else if (currentTool == PaintTool.Agent)
        {
            PlaceAgent();
        }
    }
    
    private void OnPaintCanceled()
    {
        if (currentTool == PaintTool.Box && isDrawingBox)
        {
            FinishBoxSelection();
        }
    }
    
    // Brush tool methods
    private void StartBrushPainting()
    {
        if (!hoverTracker.IsHoveringValidTile)
            return;
        
        Vector2Int tilePos = hoverTracker.HoveredTile.Value;
        PaintTile(tilePos);
        
        // Continue painting while holding mouse button
        StartCoroutine(ContinuousBrushPainting());
    }
    
    private System.Collections.IEnumerator ContinuousBrushPainting()
    {
        Vector2Int? lastPaintedTile = null;
        
        while (inputActions.MapEditor.Paint.IsPressed())
        {
            if (hoverTracker.IsHoveringValidTile)
            {
                Vector2Int currentTile = hoverTracker.HoveredTile.Value;
                
                // Only paint if we moved to a new tile
                if (lastPaintedTile != currentTile)
                {
                    PaintTile(currentTile);
                    lastPaintedTile = currentTile;
                }
            }
            
            yield return null;
        }
    }
    
    // Box tool methods
    private void StartBoxSelection()
    {
        if (!hoverTracker.IsHoveringValidTile)
            return;
        
        boxStartPosition = hoverTracker.HoveredTile.Value;
        isDrawingBox = true;
        boxPreviewObject.SetActive(true);
    }
    
    private void UpdateBoxPreview()
    {
        boxEndPosition = hoverTracker.HoveredTile.Value;
        
        // Calculate box bounds
        int minX = Mathf.Min(boxStartPosition.x, boxEndPosition.x);
        int maxX = Mathf.Max(boxStartPosition.x, boxEndPosition.x);
        int minY = Mathf.Min(boxStartPosition.y, boxEndPosition.y);
        int maxY = Mathf.Max(boxStartPosition.y, boxEndPosition.y);
        
        // Calculate center and size
        float width = maxX - minX + 1;
        float height = maxY - minY + 1;
        
        // Position and scale preview
        Vector3 worldCenter = GridManager.Instance.GridToWorldPosition(minX, minY) 
            + new Vector3(width / 2f, height / 2f, 0);
        
        boxPreviewObject.transform.position = worldCenter;
        boxPreviewObject.transform.localScale = new Vector3(width, height, 1);
    }
    
    private void FinishBoxSelection()
    {
        if (!isDrawingBox)
            return;
        
        // Paint all tiles in the box
        int minX = Mathf.Min(boxStartPosition.x, boxEndPosition.x);
        int maxX = Mathf.Max(boxStartPosition.x, boxEndPosition.x);
        int minY = Mathf.Min(boxStartPosition.y, boxEndPosition.y);
        int maxY = Mathf.Max(boxStartPosition.y, boxEndPosition.y);
        
        for (int x = minX; x <= maxX; x++)
        {
            for (int y = minY; y <= maxY; y++)
            {
                if (GridManager.Instance.IsInBounds(x, y))
                {
                    PaintTile(new Vector2Int(x, y));
                }
            }
        }
        
        isDrawingBox = false;
        boxPreviewObject.SetActive(false);
    }

    // Core painting logic
    private void PaintTile(Vector2Int tilePos)
    {
        if (GridManager.Instance == null)
            return;

        // Block placing a second goal tile
        if (currentTileType == CellTileType.Goal
            && GridManager.Instance.goalPosition != new Vector2Int(-1, -1)
            && GridManager.Instance.goalPosition != tilePos)
        {
            Debug.LogWarning("A goal tile already exists! Remove it first before placing a new one.");
            return;
        }


        PathfindingTile tileToPaint = GetTileForType(currentTileType);

        if (tileToPaint == null)
        {
            Debug.LogWarning($"No tile assigned for type: {currentTileType}");
            return;
        }

        // Use gridOrigin to match how GridManager reads tiles back
        Vector3Int tilemapPos = new Vector3Int(
            GridManager.Instance.gridOrigin.x + tilePos.x,
            GridManager.Instance.gridOrigin.y + tilePos.y,
            0
        );

        GridManager.Instance.referenceTilemap.SetTile(tilemapPos, tileToPaint);

        // Update logic grid directly
        GridManager.Instance.logicGrid[tilePos.x, tilePos.y].type = currentTileType;

        if (currentTileType == CellTileType.Goal)
        {
            GridManager.Instance.goalPosition = tilePos;
        }
        // If we just painted over the goal tile with something else, clear the goal position
        else if (currentTileType != CellTileType.Goal
            && tilePos == GridManager.Instance.goalPosition)
        {
            GridManager.Instance.goalPosition = new Vector2Int(-1, -1);
        }
    }

    private PathfindingTile GetTileForType(CellTileType type)
    {
        switch (type)
        {
            case CellTileType.Walkable:
                return walkableTile;
            case CellTileType.Obstacle:
                return obstacleTile;
            case CellTileType.Goal:
                return goalTile;
            default:
                return null;
        }
    }
    
    // Public methods for UI
    public void SetTileType(CellTileType type)
    {
        currentTileType = type;
        Debug.Log($"Selected tile type: {type}");
    }
    
    public void SetTool(PaintTool tool)
    {
        currentTool = tool;
        
        // Cancel any ongoing box selection
        if (tool != PaintTool.Box && isDrawingBox)
        {
            isDrawingBox = false;
            boxPreviewObject.SetActive(false);
        }
        
        Debug.Log($"Selected tool: {tool}");
    }
    
    public void SwitchTool()
    {
        // Cycle through tools: Brush -> Box -> Agent -> Brush
        switch (currentTool)
        {
            case PaintTool.Brush:
                currentTool = PaintTool.Box;
                break;
            case PaintTool.Box:
                currentTool = PaintTool.Agent;
                break;
            case PaintTool.Agent:
                currentTool = PaintTool.Brush;
                break;
        }
        
        SetTool(currentTool);
    }

    // Method to remove agent spawn points (triggered by right-click in your Input Actions)
    private void OnRemoveSpawnPoint()
    {
        if (IsPointerOverUI())
            return;
        if (!hoverTracker.IsHoveringValidTile || agentSpawnConfig == null)
            return;

        Vector2Int tilePos = hoverTracker.HoveredTile.Value;

        // This will only return true and destroy the indicator if a spawn point exists there
        agentSpawnConfig.RemoveSpawnPointAt(tilePos);
    }

    // Cycles the algorithm used for "Exploration" or "Full Knowledge" agents
    private void CycleExplorationAlgorithm()
    {
        if (agentSpawnConfig == null) return;

        agentSpawnConfig.CycleExplorationAlgorithm();

        // Tip: You could add a UI call here to update a HUD text element
        Debug.Log($"Exploration Algorithm set to: {agentSpawnConfig.ExplorationAlgorithm}");
    }

    // Agent placement method
    private void PlaceAgent()
    {
        if (!hoverTracker.IsHoveringValidTile || agentSpawnConfig == null)
            return;
        
        Vector2Int tilePos = hoverTracker.HoveredTile.Value;
        agentSpawnConfig.TryPlaceSpawnPoint(tilePos);
    }
    
    private void OnDestroy()
    {
        // Clean up
        if (boxPreviewRenderer != null && boxPreviewRenderer.sprite != null)
        {
            Destroy(boxPreviewRenderer.sprite.texture);
            Destroy(boxPreviewRenderer.sprite);
        }
    }
}