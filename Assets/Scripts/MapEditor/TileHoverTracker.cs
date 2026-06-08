using UnityEngine;
using TMPro;

/// <summary>
/// Tracks which tile the mouse is currently hovering over
/// Updates UI and provides coordinate info for other systems (like painting)
/// </summary>
public class TileHoverTracker : MonoBehaviour
{
    public static TileHoverTracker instance;
    [Header("UI Reference")]
    [SerializeField] private TextMeshProUGUI coordinateText;

    [Header("Visual Feedback")]
    [SerializeField] private bool showHoverHighlight = true;
    [SerializeField] private Color hoverColor = new Color(1f, 1f, 1f, 0.3f);
    [SerializeField] private GameObject hoverHighlightPrefab; // Optional: use a prefab sprite

    private Camera mainCamera;
    private Vector2Int? currentHoveredTile = null;
    private Vector2Int? previousHoveredTile = null;

    // Runtime highlight visual
    private GameObject hoverHighlightObject;
    private SpriteRenderer hoverHighlightRenderer;

    // Public property for other systems to access
    public Vector2Int? HoveredTile => currentHoveredTile;
    public bool IsHoveringValidTile => currentHoveredTile.HasValue;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        mainCamera = Camera.main;

        if (mainCamera == null)
        {
            Debug.LogError("TileHoverTracker: No main camera found!");
            enabled = false;
            return;
        }

        CreateHoverHighlight();
    }

    private void CreateHoverHighlight()
    {
        if (!showHoverHighlight)
            return;

        if (hoverHighlightPrefab != null)
        {
            // Use provided prefab
            hoverHighlightObject = Instantiate(hoverHighlightPrefab, transform);
        }
        else
        {
            // Create simple sprite highlight
            hoverHighlightObject = new GameObject("HoverHighlight");
            hoverHighlightObject.transform.parent = transform;

            hoverHighlightRenderer = hoverHighlightObject.AddComponent<SpriteRenderer>();

            // Create a simple square sprite
            Texture2D texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();

            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1);
            hoverHighlightRenderer.sprite = sprite;
            hoverHighlightRenderer.color = hoverColor;
            hoverHighlightRenderer.sortingOrder = 100; // Render on top
        }

        hoverHighlightObject.SetActive(false);
    }

    private void Update()
    {
        UpdateHoveredTile();
        UpdateUI();
        UpdateHoverHighlight();
    }

    private void UpdateHoveredTile()
    {
        if (GridManager.Instance == null)
        {
            currentHoveredTile = null;
            return;
        }

        // Get mouse position in world space
        Vector3 mouseWorldPos = mainCamera.ScreenToWorldPoint(Input.mousePosition);

        // Convert to grid coordinates
        Vector2Int gridPos = GridManager.Instance.WorldToGridPosition(mouseWorldPos);

        // Check if within grid bounds
        if (GridManager.Instance.IsInBounds(gridPos.x, gridPos.y))
        {
            previousHoveredTile = currentHoveredTile;
            currentHoveredTile = gridPos;
        }
        else
        {
            previousHoveredTile = currentHoveredTile;
            currentHoveredTile = null;
        }
    }

    private void UpdateUI()
    {
        if (coordinateText == null)
            return;

        if (currentHoveredTile.HasValue)
        {
            coordinateText.text = $"Tile: ({currentHoveredTile.Value.x}, {currentHoveredTile.Value.y})";
        }
        else
        {
            coordinateText.text = "Tile: --";
        }
    }

    private void UpdateHoverHighlight()
    {
        if (!showHoverHighlight || hoverHighlightObject == null)
            return;

        if (currentHoveredTile.HasValue && GridManager.Instance != null)
        {
            // Position highlight at hovered tile
            Vector3 tileWorldPos = GridManager.Instance.GridToWorldPosition(
                currentHoveredTile.Value.x,
                currentHoveredTile.Value.y
            ) + new Vector3(0.5f, 0.5f, 0); // Center of tile

            hoverHighlightObject.transform.position = tileWorldPos;
            hoverHighlightObject.SetActive(true);
        }
        else
        {
            hoverHighlightObject.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        // Clean up created sprite
        if (hoverHighlightRenderer != null && hoverHighlightRenderer.sprite != null)
        {
            Destroy(hoverHighlightRenderer.sprite.texture);
            Destroy(hoverHighlightRenderer.sprite);
        }
    }

    // Public methods for painting tool to use later
    public Vector2Int GetHoveredTileCoordinate()
    {
        return currentHoveredTile ?? new Vector2Int(-1, -1);
    }

    public bool HasTileChangedSinceLastFrame()
    {
        return currentHoveredTile != previousHoveredTile;
    }
}