using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Controls the target transform for RB10 robot IK
/// Allows interactive movement of the target in Play mode
/// </summary>
public class RB10IKTargetController : MonoBehaviour
{
    [Header("Movement Settings")]
    [Tooltip("Movement speed in meters per second")]
    public float moveSpeed = 0.5f;
    
    [Tooltip("Rotation speed in degrees per second")]
    public float rotationSpeed = 90f;
    
    [Tooltip("Use mouse for target control")]
    public bool useMouseControl = true;
    
    [Tooltip("Mouse sensitivity")]
    public float mouseSensitivity = 0.01f;
    
    [Header("Movement Limits")]
    [Tooltip("Maximum distance from robot base")]
    public float maxReachDistance = 1.5f;
    
    [Tooltip("Minimum height above ground")]
    public float minHeight = 0.1f;
    
    [Tooltip("Maximum height")]
    public float maxHeight = 2.0f;
    
    
    [Header("Visual Feedback")]
    public bool showTrail = true;
    public float trailDuration = 2f;
    
    [Header("References")]
    public Transform robotBase;
    
    private Vector3 initialPosition;
    private Quaternion initialRotation;
    private Camera mainCamera;
    private TrailRenderer trailRenderer;
    private bool isDragging = false;
    
    void Start()
    {
        // Store initial transform
        initialPosition = transform.position;
        initialRotation = transform.rotation;
        
        // Get main camera
        mainCamera = Camera.main;
        if (mainCamera == null)
        {
            // Unity 2023 이상에서 권장되는 새로운 API 사용
            mainCamera = FindFirstObjectByType<Camera>();
        }
        
        // Find robot base if not assigned
        if (robotBase == null)
        {
            GameObject robot = GameObject.Find("rb10_1300e");
            if (robot == null) robot = GameObject.Find("RB10");
            if (robot != null)
            {
                Transform link0 = robot.transform.Find("link0");
                if (link0 != null)
                    robotBase = link0;
                else
                    robotBase = robot.transform;
            }
        }
        
        // Add trail renderer for visual feedback
        if (showTrail && GetComponent<TrailRenderer>() == null)
        {
            trailRenderer = gameObject.AddComponent<TrailRenderer>();
            trailRenderer.time = trailDuration;
            trailRenderer.startWidth = 0.01f;
            trailRenderer.endWidth = 0.001f;
            trailRenderer.material = new Material(Shader.Find("Sprites/Default"));
            trailRenderer.startColor = Color.yellow;
            trailRenderer.endColor = new Color(1f, 1f, 0f, 0f);
        }
        
        // Add visual indicator
        CreateVisualIndicator();
    }
    
    void Update()
    {
        if (useMouseControl)
        {
            HandleMouseInput();
        }
        
        // Enforce limits
        EnforceMovementLimits();
        
        // Reset position with R key
        if (Input.GetKeyDown(KeyCode.R))
        {
            ResetPosition();
        }
    }
    
    void HandleMouseInput()
    {
        // Left mouse button to drag in XZ plane
        if (Input.GetMouseButtonDown(0))
        {
            Ray ray = mainCamera.ScreenPointToRay(Input.mousePosition);
            Plane plane = new Plane(Vector3.up, transform.position);
            
            if (plane.Raycast(ray, out float distance))
            {
                Vector3 hitPoint = ray.GetPoint(distance);
                float distToTarget = Vector3.Distance(hitPoint, transform.position);
                
                if (distToTarget < 0.2f) // Within grab distance
                {
                    isDragging = true;
                }
            }
        }
        
        if (Input.GetMouseButton(0) && isDragging)
        {
            Ray ray = mainCamera.ScreenPointToRay(Input.mousePosition);
            Plane plane = new Plane(Vector3.up, transform.position);
            
            if (plane.Raycast(ray, out float distance))
            {
                Vector3 hitPoint = ray.GetPoint(distance);
                Vector3 newPos = new Vector3(hitPoint.x, transform.position.y, hitPoint.z);
                transform.position = Vector3.Lerp(transform.position, newPos, 0.3f);
            }
        }
        
        if (Input.GetMouseButtonUp(0))
        {
            isDragging = false;
        }
        
        // Right mouse button to adjust height
        if (Input.GetMouseButton(1))
        {
            float mouseY = Input.GetAxis("Mouse Y");
            Vector3 pos = transform.position;
            pos.y += mouseY * mouseSensitivity;
            transform.position = pos;
        }
        
        // Middle mouse button to rotate
        if (Input.GetMouseButton(2))
        {
            float mouseX = Input.GetAxis("Mouse X");
            transform.Rotate(Vector3.up, mouseX * rotationSpeed * Time.deltaTime);
        }
        
        // Scroll wheel to move forward/backward
        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (Mathf.Abs(scroll) > 0.01f)
        {
            Vector3 forward = mainCamera.transform.forward;
            forward.y = 0;
            forward.Normalize();
            transform.position += forward * scroll * moveSpeed;
        }
    }
    
    void EnforceMovementLimits()
    {
        Vector3 pos = transform.position;
        
        // Height limits
        pos.y = Mathf.Clamp(pos.y, minHeight, maxHeight);
        
        // Distance from base limit
        if (robotBase != null)
        {
            Vector3 toTarget = pos - robotBase.position;
            toTarget.y = 0; // Only consider horizontal distance
            
            if (toTarget.magnitude > maxReachDistance)
            {
                toTarget = toTarget.normalized * maxReachDistance;
                pos.x = robotBase.position.x + toTarget.x;
                pos.z = robotBase.position.z + toTarget.z;
            }
        }
        
        transform.position = pos;
    }
    
    void CreateVisualIndicator()
    {
        // Add a small sphere as visual indicator if not present
        if (transform.childCount == 0)
        {
            GameObject indicator = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            indicator.name = "TargetIndicator";
            indicator.transform.SetParent(transform);
            indicator.transform.localPosition = Vector3.zero;
            indicator.transform.localScale = Vector3.one * 0.05f;
            
            // Set material
            Renderer renderer = indicator.GetComponent<Renderer>();
            renderer.material = new Material(Shader.Find("Standard"));
            renderer.material.color = new Color(1f, 0.8f, 0f, 0.8f);
            renderer.material.SetFloat("_Metallic", 0.5f);
            renderer.material.SetFloat("_Glossiness", 0.8f);
            
            // Remove collider or make it trigger
            Collider col = indicator.GetComponent<Collider>();
            if (col != null)
            {
                col.isTrigger = true;
            }
            
            // Add coordinate axes
            CreateAxisIndicator(indicator.transform, Vector3.right, Color.red, "X");
            CreateAxisIndicator(indicator.transform, Vector3.up, Color.green, "Y");
            CreateAxisIndicator(indicator.transform, Vector3.forward, Color.blue, "Z");
        }
    }
    
    void CreateAxisIndicator(Transform parent, Vector3 direction, Color color, string name)
    {
        GameObject axis = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        axis.name = $"Axis_{name}";
        axis.transform.SetParent(parent);
        axis.transform.localPosition = direction * 0.5f;
        axis.transform.localScale = new Vector3(0.1f, 0.5f, 0.1f);
        axis.transform.up = direction;
        
        Renderer renderer = axis.GetComponent<Renderer>();
        renderer.material = new Material(Shader.Find("Standard"));
        renderer.material.color = color;
        
        Destroy(axis.GetComponent<Collider>());
    }
    
    public void ResetPosition()
    {
        transform.position = initialPosition;
        transform.rotation = initialRotation;
    }
    
    void OnDrawGizmos()
    {
        // Draw reach limits
        if (robotBase != null)
        {
            Gizmos.color = new Color(0f, 1f, 0f, 0.2f);
            DrawWireCylinder(robotBase.position, maxReachDistance, maxHeight - minHeight, minHeight);
        }
        
        // Draw current position
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, 0.03f);
        
        // Draw orientation
        Gizmos.color = Color.red;
        Gizmos.DrawRay(transform.position, transform.right * 0.1f);
        Gizmos.color = Color.green;
        Gizmos.DrawRay(transform.position, transform.up * 0.1f);
        Gizmos.color = Color.blue;
        Gizmos.DrawRay(transform.position, transform.forward * 0.1f);
    }
    
    void DrawWireCylinder(Vector3 center, float radius, float height, float baseHeight)
    {
        int segments = 32;
        float angleStep = 360f / segments;
        
        Vector3 bottomCenter = center + Vector3.up * baseHeight;
        Vector3 topCenter = bottomCenter + Vector3.up * height;
        
        // Draw circles
        for (int i = 0; i < segments; i++)
        {
            float angle1 = i * angleStep * Mathf.Deg2Rad;
            float angle2 = (i + 1) * angleStep * Mathf.Deg2Rad;
            
            Vector3 p1 = new Vector3(Mathf.Cos(angle1) * radius, 0, Mathf.Sin(angle1) * radius);
            Vector3 p2 = new Vector3(Mathf.Cos(angle2) * radius, 0, Mathf.Sin(angle2) * radius);
            
            // Bottom circle
            Gizmos.DrawLine(bottomCenter + p1, bottomCenter + p2);
            // Top circle
            Gizmos.DrawLine(topCenter + p1, topCenter + p2);
            
            // Vertical lines
            if (i % 4 == 0)
            {
                Gizmos.DrawLine(bottomCenter + p1, topCenter + p1);
            }
        }
    }
}