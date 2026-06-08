using System;
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public enum PathingMode
{
    Waypoints,
    Directions
}

public enum PathingEndBehavior
{
    Stop,
    Loop,
    StayInLastDirection
}

[System.Serializable]
public class WaypointData
{
    public Transform target;
    public Vector2 position;
    public float speed = 1f;
    public float delayAfterReaching = 0f;

    public WaypointData(Vector2 pos)
    {
        position = pos;
    }
}

[System.Serializable]
public class DirectionData
{
    public Vector2 direction = Vector2.right;
    public float distance = 1f;
    public float speed = 1f;
    public float delayAfterCompleting = 0f;

    [Header("Debug/Helper")]
    [Tooltip("Shows where this direction leads to. Edit to change direction.")]
    public Vector2 debugEndPoint = Vector2.right;

    // Store previous values to detect changes
    [System.NonSerialized]
    public Vector2 previousDirection = Vector2.right;
    [System.NonSerialized]
    public float previousDistance = 1f;
    [System.NonSerialized]
    public Vector2 previousDebugEndPoint = Vector2.right;

    public DirectionData(Vector2 dir, float dist)
    {
        direction = dir.normalized;
        distance = dist;
        debugEndPoint = direction * distance;

        // Initialize previous values
        previousDirection = direction;
        previousDistance = distance;
        previousDebugEndPoint = debugEndPoint;
    }

    // Update direction and distance based on start point and desired end point
    public void UpdateFromEndPoint(Vector2 startPoint)
    {
        Vector2 newDirection = (debugEndPoint - startPoint);
        float newDistance = newDirection.magnitude;

        if (newDistance > 0.01f)
        {
            direction = newDirection.normalized;
            distance = newDistance;
        }

        // Update previous values
        previousDirection = direction;
        previousDistance = distance;
        previousDebugEndPoint = debugEndPoint;
    }

    // Update debug end point based on current direction and distance
    public void UpdateDebugEndPoint(Vector2 startPoint)
    {
        debugEndPoint = startPoint + (direction * distance);

        // Update previous values
        previousDirection = direction;
        previousDistance = distance;
        previousDebugEndPoint = debugEndPoint;
    }

    // Check what changed and return the change type
    public enum ChangeType { None, DirectionOrDistance, DebugEndPoint }
    public ChangeType DetectChange(Vector2 startPoint)
    {
        // Check if debug end point was manually changed
        if (Vector2.Distance(debugEndPoint, previousDebugEndPoint) > 0.01f)
        {
            return ChangeType.DebugEndPoint;
        }

        // Check if direction or distance was manually changed
        if (Vector2.Distance(direction, previousDirection) > 0.01f ||
            Mathf.Abs(distance - previousDistance) > 0.01f)
        {
            return ChangeType.DirectionOrDistance;
        }

        return ChangeType.None;
    }
}

public class PathingV3 : MonoBehaviour
{
    [Header("Pathing Settings")]
    public PathingMode pathingMode = PathingMode.Waypoints;
    public PathingEndBehavior endBehavior = PathingEndBehavior.Loop;

    [Header("Movement Settings")]
    public bool useManualMovement = false;
    public bool useLocalPosition = false;
    public float startDelay = 0f;

    [Header("Rotation Settings")]
    public bool rotateTowardsMovement = false;
    [Tooltip("Speed of rotation in degrees per second. 0 = instant rotation")]
    public float rotationSpeed = 360f;
    [Tooltip("Additional rotation offset in degrees (e.g., 90 if sprite faces up instead of right)")]
    public float rotationOffset = 0f;

    [Header("Waypoint Mode")]
    public List<WaypointData> waypoints = new List<WaypointData>();

    [Header("Direction Mode")]
    public List<DirectionData> directions = new List<DirectionData>();

    [Header("Debug")]
    public bool showGizmos = true;
    public Color gizmoColor = Color.white;

    // Private state
    private int currentIndex = 0;
    private float currentDelay = 0f;
#pragma warning disable 0414
    private bool isMoving = false;
    private Vector2 currentTarget;
    private float currentSpeed = 1f;
    private Coroutine movementCoroutine;

    // Rotation state
    private Vector2 lastPosition;
    private float targetRotation = 0f;

    // Direction mode specific
    private Vector2 directionStartPoint;
    private float directionTravelDistance;
    private bool isCompletingDirection = false;

    // Events for pathfinding integration
    public Action<Vector2> OnTargetChanged;
    public Action<int> OnIndexChanged;
    public Action OnPathCompleted;

    void Start()
    {
        Initialize();
    }

    void OnEnable()
    {
        Initialize();
    }

    private void Initialize()
    {
        currentIndex = 0;
        currentDelay = startDelay;
        isMoving = false;
        lastPosition = GetCurrentPosition();

        if (pathingMode == PathingMode.Waypoints && waypoints.Count > 0)
        {
            InitializeWaypoints();
            SetCurrentWaypoint();
        }
        else if (pathingMode == PathingMode.Directions && directions.Count > 0)
        {
            SetCurrentDirection();
        }
    }

    void Update()
    {
        if (useManualMovement) return;

        if (currentDelay > 0f)
        {
            currentDelay -= Time.deltaTime;
            return;
        }

        if (pathingMode == PathingMode.Waypoints)
        {
            UpdateWaypointMovement();
        }
        else if (pathingMode == PathingMode.Directions)
        {
            UpdateDirectionMovement();
        }

        // Update rotation based on movement
        if (rotateTowardsMovement)
        {
            UpdateRotation();
        }
    }

    #region Rotation
    private void UpdateRotation()
    {
        Vector2 currentPos = GetCurrentPosition();
        Vector2 movementDirection = (currentPos - lastPosition).normalized;

        // Only update rotation if there's actual movement
        if (movementDirection.sqrMagnitude > 0.01f)
        {
            // Calculate target angle from movement direction
            float angle = Mathf.Atan2(movementDirection.y, movementDirection.x) * Mathf.Rad2Deg;
            targetRotation = angle + rotationOffset;

            // Apply rotation (instant or smooth)
            if (rotationSpeed <= 0f)
            {
                // Instant rotation
                transform.rotation = Quaternion.Euler(0, 0, targetRotation);
            }
            else
            {
                // Smooth rotation
                float currentZ = transform.rotation.eulerAngles.z;
                float newZ = Mathf.MoveTowardsAngle(currentZ, targetRotation, rotationSpeed * Time.deltaTime);
                transform.rotation = Quaternion.Euler(0, 0, newZ);
            }
        }

        lastPosition = currentPos;
    }

    public void SetRotationImmediate(Vector2 direction)
    {
        if (direction.sqrMagnitude > 0.01f)
        {
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            targetRotation = angle + rotationOffset;
            transform.rotation = Quaternion.Euler(0, 0, targetRotation);
        }
    }
    #endregion

    #region Waypoint Movement
    [ContextMenu("Waypoint positions equal to target object")]
    void InitializeWaypoints()
    {
        foreach (var waypoint in waypoints)
        {
            if (waypoint.target != null)
            {
                waypoint.position = waypoint.target.position;
            }
        }
    }
    private void SetCurrentWaypoint()
    {
        if (waypoints.Count == 0) return;

        currentTarget = waypoints[currentIndex].position;
        currentSpeed = waypoints[currentIndex].speed;

        // Set initial rotation towards waypoint
        if (rotateTowardsMovement)
        {
            Vector2 currentPos = GetCurrentPosition();
            Vector2 direction = (currentTarget - currentPos).normalized;
            SetRotationImmediate(direction);
        }

        OnTargetChanged?.Invoke(currentTarget);
        OnIndexChanged?.Invoke(currentIndex);
    }

    private void UpdateWaypointMovement()
    {
        if (waypoints.Count == 0) return;

        Vector2 currentPos = useLocalPosition ? transform.localPosition : (Vector2)transform.position;
        Vector2 newPos = Vector2.MoveTowards(currentPos, currentTarget, currentSpeed * Time.deltaTime);

        if (useLocalPosition)
            transform.localPosition = newPos;
        else
            transform.position = newPos;

        // Check if reached waypoint
        if (Vector2.Distance(currentPos, currentTarget) < 0.1f)
        {
            OnWaypointReached();
        }
    }

    private void OnWaypointReached()
    {
        if (waypoints.Count == 0) return;

        // Set delay for current waypoint
        currentDelay = waypoints[currentIndex].delayAfterReaching;

        // Move to next waypoint
        currentIndex++;

        if (currentIndex >= waypoints.Count)
        {
            HandleEndOfPath();
        }
        else
        {
            SetCurrentWaypoint();
        }
    }

    #endregion

    #region Direction Movement
    private void SetCurrentDirection()
    {
        if (directions.Count == 0) return;
        isCompletingDirection = false; // Reset the flag so StartDirection() will be called
        OnIndexChanged?.Invoke(currentIndex);
    }

    private void UpdateDirectionMovement()
    {
        if (directions.Count == 0) return;

        if (!isCompletingDirection)
        {
            StartDirection();
        }

        Vector2 currentPos = useLocalPosition ? transform.localPosition : (Vector2)transform.position;
        Vector2 movement = directions[currentIndex].direction * currentSpeed * Time.deltaTime;
        Vector2 newPos = currentPos + movement;

        if (useLocalPosition)
            transform.localPosition = newPos;
        else
            transform.position = newPos;

        // Check if completed direction distance
        float distanceTraveled = Vector2.Distance(directionStartPoint, newPos);
        if (distanceTraveled >= directionTravelDistance)
        {
            OnDirectionCompleted();
        }
    }

    private void StartDirection()
    {
        directionStartPoint = useLocalPosition ? transform.localPosition : (Vector2)transform.position;
        directionTravelDistance = directions[currentIndex].distance;
        currentSpeed = directions[currentIndex].speed;
        isCompletingDirection = true;

        // Set rotation towards direction
        if (rotateTowardsMovement)
        {
            SetRotationImmediate(directions[currentIndex].direction);
        }

        // Calculate target for pathfinding integration
        Vector2 targetPos = directionStartPoint + (directions[currentIndex].direction * directionTravelDistance);
        currentTarget = targetPos;
        OnTargetChanged?.Invoke(targetPos);
    }

    private void OnDirectionCompleted()
    {
        if (directions.Count == 0) return;

        currentDelay = directions[currentIndex].delayAfterCompleting;

        currentIndex++;

        if (currentIndex >= directions.Count)
        {
            HandleEndOfPath();
        }
        else
        {
            SetCurrentDirection();
        }
    }

    #endregion

    #region Path Management

    private void HandleEndOfPath()
    {
        switch (endBehavior)
        {
            case PathingEndBehavior.Stop:
                useManualMovement = true;
                OnPathCompleted?.Invoke();
                break;

            case PathingEndBehavior.Loop:
                currentIndex = 0;
                if (pathingMode == PathingMode.Waypoints)
                    SetCurrentWaypoint();
                else
                    SetCurrentDirection();
                break;

            case PathingEndBehavior.StayInLastDirection:
                if (pathingMode == PathingMode.Directions)
                {
                    currentIndex = directions.Count - 1;
                    SetCurrentDirection();
                    // Will continue moving in last direction indefinitely
                }
                else
                {
                    useManualMovement = true;
                    OnPathCompleted?.Invoke();
                }
                break;
        }
    }

    #endregion

    #region Manual Movement API

    public void MoveToPosition(Vector2 position, float speed = -1f, System.Action onComplete = null)
    {
        if (movementCoroutine != null)
            StopCoroutine(movementCoroutine);

        float moveSpeed = speed > 0 ? speed : currentSpeed;
        movementCoroutine = StartCoroutine(MoveToPositionCoroutine(position, moveSpeed, onComplete));
    }

    public void MoveToWaypoint(int waypointIndex, System.Action onComplete = null)
    {
        if (waypoints.Count == 0 || waypointIndex < 0 || waypointIndex >= waypoints.Count) return;

        MoveToPosition(waypoints[waypointIndex].position, waypoints[waypointIndex].speed, onComplete);
    }

    private IEnumerator MoveToPositionCoroutine(Vector2 destination, float speed, System.Action onComplete)
    {
        isMoving = true;

        // Set initial rotation
        if (rotateTowardsMovement)
        {
            Vector2 direction = (destination - GetCurrentPosition()).normalized;
            SetRotationImmediate(direction);
        }

        while (Vector2.Distance(GetCurrentPosition(), destination) > 0.1f)
        {
            Vector2 currentPos = GetCurrentPosition();
            Vector2 newPos = Vector2.MoveTowards(currentPos, destination, speed * Time.deltaTime);

            if (useLocalPosition)
                transform.localPosition = newPos;
            else
                transform.position = newPos;

            yield return null;
        }

        isMoving = false;
        onComplete?.Invoke();
    }

    public void StopMovement()
    {
        if (movementCoroutine != null)
        {
            StopCoroutine(movementCoroutine);
            movementCoroutine = null;
        }
        isMoving = false;
    }

    #endregion

    #region Utility Methods

    public void SetCurrentIndex(int index)
    {
        if (pathingMode == PathingMode.Waypoints)
        {
            if (index >= 0 && index < waypoints.Count)
            {
                currentIndex = index;
                SetCurrentWaypoint();
            }
        }
        else if (pathingMode == PathingMode.Directions)
        {
            if (index >= 0 && index < directions.Count)
            {
                currentIndex = index;
                isCompletingDirection = false;
            }
        }
    }

    public void SetRandomIndex()
    {
        int maxIndex = pathingMode == PathingMode.Waypoints ? waypoints.Count : directions.Count;
        if (maxIndex > 0)
        {
            SetCurrentIndex(UnityEngine.Random.Range(0, maxIndex));
        }
    }

    public void TeleportToWaypoint(int index)
    {
        if (waypoints.Count == 0 || index < 0 || index >= waypoints.Count) return;

        if (useLocalPosition)
            transform.localPosition = waypoints[index].position;
        else
            transform.position = waypoints[index].position;
    }

    public void SetDelay(float delay)
    {
        currentDelay = delay;
    }

    public void ResetPath()
    {
        currentIndex = 0;
        currentDelay = startDelay;
        lastPosition = GetCurrentPosition();

        if (pathingMode == PathingMode.Waypoints && waypoints.Count > 0)
            SetCurrentWaypoint();
        else if (pathingMode == PathingMode.Directions && directions.Count > 0) SetCurrentDirection();
    }

    private Vector2 GetCurrentPosition()
    {
        return useLocalPosition ? transform.localPosition : (Vector2)transform.position;
    }

    #endregion

    #region Validation

    private void OnValidate()
    {
        // Update debug end points when inspector values change
        if (directions != null && directions.Count > 0)
        {
            Vector2 currentPos = useLocalPosition ?
                (Vector2)transform.localPosition :
                (Vector2)transform.position;

            for (int i = 0; i < directions.Count; i++)
            {
                var changeType = directions[i].DetectChange(currentPos);

                switch (changeType)
                {
                    case DirectionData.ChangeType.DebugEndPoint:
                        // Debug end point was manually changed, update direction/distance
                        directions[i].UpdateFromEndPoint(currentPos);
                        break;

                    case DirectionData.ChangeType.DirectionOrDistance:
                        // Direction or distance was manually changed, update debug end point
                        directions[i].UpdateDebugEndPoint(currentPos);
                        break;

                    case DirectionData.ChangeType.None:
                        // No manual changes detected, just ensure everything is in sync
                        directions[i].UpdateDebugEndPoint(currentPos);
                        break;
                }

                currentPos = directions[i].debugEndPoint;
            }
        }
    }

    #endregion

    #region Gizmos

    private void OnDrawGizmos()
    {
        if (!showGizmos) return;

        Gizmos.color = gizmoColor;

        if (pathingMode == PathingMode.Waypoints)
        {
            DrawWaypointGizmos();
        }
        else if (pathingMode == PathingMode.Directions)
        {
            DrawDirectionGizmos();
        }
    }

    private void DrawWaypointGizmos()
    {
        if (waypoints.Count == 0) return;

        Vector2 basePosition = useLocalPosition ? (Vector2)transform.position : Vector2.zero;
        Vector2 startPos = useLocalPosition ? (Vector2)transform.localPosition : (Vector2)transform.position;

        // Draw line from object's current position to first waypoint
        if (waypoints.Count > 0)
        {
            Vector2 firstWaypointPos = useLocalPosition ? waypoints[0].position + basePosition : waypoints[0].position;
            Gizmos.color = Color.cyan; // Different color for start line
            Gizmos.DrawLine(startPos, firstWaypointPos);
            Gizmos.color = gizmoColor;
        }

        for (int i = 0; i < waypoints.Count; i++)
        {
            Vector2 worldPos = useLocalPosition ? waypoints[i].position + basePosition : waypoints[i].position;

            // Draw waypoint sphere
            Gizmos.DrawWireSphere(worldPos, 0.2f);

            // Draw connection to next waypoint
            if (i < waypoints.Count - 1)
            {
                Vector2 nextWorldPos = useLocalPosition ? waypoints[i + 1].position + basePosition : waypoints[i + 1].position;
                Gizmos.DrawLine(worldPos, nextWorldPos);
            }

            // Draw connection back to object's position if looping (not to first waypoint)
            if (i == waypoints.Count - 1 && endBehavior == PathingEndBehavior.Loop)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawLine(worldPos, startPos);
                Gizmos.color = gizmoColor;
            }
        }
    }

    private void DrawDirectionGizmos()
    {
        if (directions.Count == 0) return;

        Vector2 currentPos = useLocalPosition ? (Vector2)transform.position : (Vector2)transform.position;

        for (int i = 0; i < directions.Count; i++)
        {
            Vector2 endPos = currentPos + (directions[i].direction * directions[i].distance);

            // Draw direction line
            Gizmos.DrawLine(currentPos, endPos);

            // Draw arrow at end
            Vector2 arrowDir = directions[i].direction * 0.5f;
            Vector2 perpendicular = new Vector2(-arrowDir.y, arrowDir.x) * 0.5f;

            Gizmos.DrawLine(endPos, endPos - arrowDir + perpendicular);
            Gizmos.DrawLine(endPos, endPos - arrowDir - perpendicular);

            // Draw sphere at end
            Gizmos.DrawWireSphere(endPos, 0.2f);

            currentPos = endPos;
        }

        // Draw loop connection if applicable
        if (endBehavior == PathingEndBehavior.Loop && directions.Count > 0)
        {
            Vector2 startPos = useLocalPosition ? (Vector2)transform.position : (Vector2)transform.position;
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(currentPos, startPos);
            Gizmos.color = gizmoColor;
        }
    }

    #endregion
}

#if UNITY_EDITOR
[CustomEditor(typeof(PathingV3)), CanEditMultipleObjects]
public class PathingV3Editor : Editor
{
    private PathingV3 pathingScript;

    private void OnEnable()
    {
        pathingScript = (PathingV3)target;
    }

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space();

        if (pathingScript.pathingMode == PathingMode.Waypoints)
        {
            DrawWaypointTools();
        }
        else if (pathingScript.pathingMode == PathingMode.Directions)
        {
            DrawDirectionTools();
        }
    }

    private void DrawWaypointTools()
    {
        EditorGUILayout.LabelField("Waypoint Tools", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Add Waypoint"))
        {
            Undo.RecordObject(pathingScript, "Add Waypoint");
            pathingScript.waypoints.Add(new WaypointData(pathingScript.transform.position));
            EditorUtility.SetDirty(pathingScript);
        }

        if (GUILayout.Button("Clear Waypoints"))
        {
            Undo.RecordObject(pathingScript, "Clear Waypoints");
            pathingScript.waypoints.Clear();
            EditorUtility.SetDirty(pathingScript);
        }
        EditorGUILayout.EndHorizontal();
    }

    private void DrawDirectionTools()
    {
        EditorGUILayout.LabelField("Direction Tools", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Add Direction"))
        {
            Undo.RecordObject(pathingScript, "Add Direction");
            var newDirection = new DirectionData(Vector2.right, 1f);

            // Calculate debug end point based on current transform position
            Vector2 startPos = pathingScript.useLocalPosition ?
                (Vector2)pathingScript.transform.localPosition :
                (Vector2)pathingScript.transform.position;
            newDirection.UpdateDebugEndPoint(startPos);
            pathingScript.directions.Add(newDirection);
            EditorUtility.SetDirty(pathingScript);
        }

        if (GUILayout.Button("Clear Directions"))
        {
            Undo.RecordObject(pathingScript, "Clear Directions");
            pathingScript.directions.Clear();
            EditorUtility.SetDirty(pathingScript);
        }
        EditorGUILayout.EndHorizontal();
    }

    private void OnSceneGUI()
    {
        if (pathingScript.pathingMode == PathingMode.Waypoints)
        {
            DrawWaypointHandles();
        }
        else if (pathingScript.pathingMode == PathingMode.Directions)
        {
            DrawDirectionHandles();
        }
    }

    private void DrawDirectionHandles()
    {
        if (pathingScript.directions.Count == 0) return;

        Vector2 currentPos = pathingScript.useLocalPosition ?
            (Vector2)pathingScript.transform.position :
            (Vector2)pathingScript.transform.position;

        for (int i = 0; i < pathingScript.directions.Count; i++)
        {
            // Update debug end point to match current direction/distance
            pathingScript.directions[i].UpdateDebugEndPoint(currentPos);

            Vector2 endPos = currentPos + (pathingScript.directions[i].direction * pathingScript.directions[i].distance);

            using (var cc = new EditorGUI.ChangeCheckScope())
            {
                Vector2 newEndPos = Handles.FreeMoveHandle(
                    endPos,
                    HandleUtility.GetHandleSize(endPos),
                    Vector2.one * 0.5f,
                    Handles.CircleHandleCap);

                if (cc.changed)
                {
                    Undo.RecordObject(pathingScript, "Move Direction Handle");

                    newEndPos.x = (float)System.Math.Round(newEndPos.x, 1);
                    newEndPos.y = (float)System.Math.Round(newEndPos.y, 1);
                    // Update debug end point and recalculate direction
                    pathingScript.directions[i].debugEndPoint = newEndPos;
                    pathingScript.directions[i].UpdateFromEndPoint(currentPos);

                    EditorUtility.SetDirty(pathingScript);
                }
            }

            currentPos = endPos;
        }
    }

    private void DrawWaypointHandles()
    {
        if (pathingScript.waypoints.Count == 0) return;

        Vector2 basePosition = pathingScript.useLocalPosition ? (Vector2)pathingScript.transform.position : Vector2.zero;

        for (int i = 0; i < pathingScript.waypoints.Count; i++)
        {
            Vector2 worldPos = pathingScript.useLocalPosition ?
                pathingScript.waypoints[i].position + basePosition :
                pathingScript.waypoints[i].position;

            using (var cc = new EditorGUI.ChangeCheckScope())
            {
                Vector2 newPos = Handles.FreeMoveHandle(
                    worldPos,
                    HandleUtility.GetHandleSize(worldPos),
                    Vector2.one * 0.5f,
                    Handles.CircleHandleCap);

                if (cc.changed)
                {
                    Undo.RecordObject(pathingScript, "Move Waypoint");

                    newPos.x = (float)System.Math.Round(newPos.x, 1);
                    newPos.y = (float)System.Math.Round(newPos.y, 1);

                    if (pathingScript.useLocalPosition)
                        pathingScript.waypoints[i].position = newPos - basePosition;
                    else
                        pathingScript.waypoints[i].position = newPos;

                    EditorUtility.SetDirty(pathingScript);
                }
            }
        }
    }
}
#endif