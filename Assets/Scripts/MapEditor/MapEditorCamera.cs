using UnityEngine;

/// <summary>
/// Camera controller for the map editor
/// Handles WASD movement, right-click drag, zoom, and boundary clamping
/// </summary>
public class MapEditorCamera : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float keyboardMoveSpeed = 10f;
    [SerializeField] private float dragSpeed = 1f;

    [Header("Zoom Settings")]
    [SerializeField] private float zoomSpeed = 2f;
    [SerializeField] private float minZoom = 5f;
    [SerializeField] private float maxZoom = 50f;

    [Header("Camera Bounds")]
    [SerializeField] private float boundaryPadding = 2f; // Extra space around map edges

    private Camera cameraRef;
    private Vector3 dragOrigin;
    private bool isDragging = false;

    // Map boundaries (will be set based on grid size)
    private float minX, maxX, minY, maxY;

    private void Awake()
    {
        cameraRef = GetComponent<Camera>();

        if (cameraRef == null)
        {
            Debug.LogError("MapEditorCamera requires a Camera component!");
            enabled = false;
        }
    }

    private void Start()
    {
        // Wait for GridManager to initialize
        if (GridManager.Instance != null)
        {
            SetupCameraBounds();
            PositionCameraAtStart();
        }
        else
        {
            Debug.LogWarning("GridManager not found! Camera bounds not set.");
        }
    }

    private void Update()
    {
        HandleKeyboardMovement();
        HandleMouseDrag();
        HandleZoom();
        ClampCameraPosition();
    }

    private void SetupCameraBounds()
    {
        int gridWidth = GridManager.Instance.logicGrid.GetLength(0);
        int gridHeight = GridManager.Instance.logicGrid.GetLength(1);

        var originPoint = GridManager.Instance.referenceTilemap.origin;

        // Calculate world bounds (grid coordinates + cell size)
        // Assuming each cell is 1 unit, adjust if different
        minX = originPoint.x -boundaryPadding;
        maxX = originPoint.x + gridWidth + boundaryPadding;
        minY = originPoint.y -boundaryPadding;
        maxY = originPoint.y + gridHeight + boundaryPadding;

        Debug.Log($"Camera bounds set: X:[{minX}, {maxX}], Y:[{minY}, {maxY}]");
    }

    private void PositionCameraAtStart()
    {
        // Position camera at bottom-left with some offset
        float startX = minX + 10; // Slight offset from edge
        float startY = minY + 10;

        // Account for camera orthographic size
        float verticalSize = cameraRef.orthographicSize;
        float horizontalSize = verticalSize * cameraRef.aspect;

        startX = Mathf.Max(startX, horizontalSize);
        startY = Mathf.Max(startY, verticalSize);

        transform.position = new Vector3(startX, startY, transform.position.z);

        Debug.Log($"Camera positioned at: ({startX}, {startY})");
    }

    private void HandleKeyboardMovement()
    {
        Vector3 movement = Vector3.zero;

        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow))
            movement.y += 1f;

        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow))
            movement.y -= 1f;

        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow))
            movement.x -= 1f;

        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow))
            movement.x += 1f;

        if (movement != Vector3.zero)
        {
            movement.Normalize();
            transform.position += keyboardMoveSpeed * Time.deltaTime * movement;
        }
    }

    private void HandleMouseDrag()
    {
        // Start drag on right mouse button down
        if (Input.GetMouseButtonDown(1))
        {
            dragOrigin = cameraRef.ScreenToWorldPoint(Input.mousePosition);
            isDragging = true;
        }

        // Stop drag on right mouse button up
        if (Input.GetMouseButtonUp(1))
        {
            isDragging = false;
        }

        // Perform drag
        if (isDragging)
        {
            Vector3 currentMousePos = cameraRef.ScreenToWorldPoint(Input.mousePosition);
            Vector3 difference = dragOrigin - currentMousePos;

            transform.position += difference * dragSpeed;

            // Update drag origin for smooth continuous dragging
            dragOrigin = cameraRef.ScreenToWorldPoint(Input.mousePosition);
        }
    }

    private void HandleZoom()
    {
        float scrollInput = Input.GetAxis("Mouse ScrollWheel");

        if (scrollInput != 0f)
        {
            float newSize = cameraRef.orthographicSize - scrollInput * zoomSpeed;
            cameraRef.orthographicSize = Mathf.Clamp(newSize, minZoom, maxZoom);
        }
    }

    private void ClampCameraPosition()
    {
        if (GridManager.Instance == null)
            return;

        // Calculate camera bounds based on orthographic size
        float verticalSize = cameraRef.orthographicSize;
        float horizontalSize = verticalSize * cameraRef.aspect;

        // Clamp position so camera doesn't show outside map
        float clampedX = Mathf.Clamp(
            transform.position.x,
            minX + horizontalSize,
            maxX - horizontalSize
        );

        float clampedY = Mathf.Clamp(
            transform.position.y,
            minY + verticalSize,
            maxY - verticalSize
        );

        transform.position = new Vector3(clampedX, clampedY, transform.position.z);
    }

    // Public method to manually set camera to specific grid position
    public void FocusOnPosition(Vector2Int gridPos)
    {
        Vector3 worldPos = GridManager.Instance.GridToWorldPosition(gridPos.x, gridPos.y);
        transform.position = new Vector3(worldPos.x, worldPos.y, transform.position.z);
    }

    // Public method to reset camera to start position
    public void ResetCamera()
    {
        PositionCameraAtStart();
        cameraRef.orthographicSize = 20f; // Default zoom level
    }
}