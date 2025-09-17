using UnityEngine;

/// <summary>
/// Simple script to move the IK target with mouse
/// </summary>
public class SimpleTargetMover : MonoBehaviour
{
    [Header("Movement Settings")]
    public float moveSpeed = 0.5f;
    public float mouseSensitivity = 0.01f;
    
    [Header("Limits")]
    public float maxDistance = 1.3f;
    public float minHeight = 0.5f;
    public float maxHeight = 2.5f;
    
    private Camera mainCamera;
    private bool isDragging = false;
    private Vector3 initialPosition;
    
    void Start()
    {
        mainCamera = Camera.main;
        if (mainCamera == null)
        {
            // Unity 2023 이상에서 권장되는 새로운 API 사용
            mainCamera = FindFirstObjectByType<Camera>();
        }
        
        initialPosition = transform.position;
        
        Debug.Log($"[SimpleTargetMover] Target initialized at position: {initialPosition}");
    }
    
    void Update()
    {
        HandleMouseInput();
        
        // Reset with R key
        if (Input.GetKeyDown(KeyCode.R))
        {
            transform.position = initialPosition;
            Debug.Log("[SimpleTargetMover] Position reset");
        }
        
        // Enforce limits
        EnforceLimits();
    }
    
    void HandleMouseInput()
    {
        // Left mouse button to drag
        if (Input.GetMouseButtonDown(0))
        {
            Ray ray = mainCamera.ScreenPointToRay(Input.mousePosition);
            Plane plane = new Plane(Vector3.up, transform.position);
            
            if (plane.Raycast(ray, out float distance))
            {
                Vector3 hitPoint = ray.GetPoint(distance);
                float distToTarget = Vector3.Distance(hitPoint, transform.position);
                
                if (distToTarget < 0.3f)
                {
                    isDragging = true;
                    Debug.Log("[SimpleTargetMover] Started dragging");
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
            if (isDragging)
            {
                isDragging = false;
                Debug.Log("[SimpleTargetMover] Stopped dragging");
            }
        }
        
        // Right mouse button for height
        if (Input.GetMouseButton(1))
        {
            float mouseY = Input.GetAxis("Mouse Y");
            transform.position += Vector3.up * mouseY * mouseSensitivity;
        }
        
        // Scroll wheel for forward/backward
        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (Mathf.Abs(scroll) > 0.01f)
        {
            Vector3 forward = mainCamera.transform.forward;
            forward.y = 0;
            forward.Normalize();
            transform.position += forward * scroll * moveSpeed;
        }
    }
    
    void EnforceLimits()
    {
        Vector3 pos = transform.position;
        
        // Height limits
        pos.y = Mathf.Clamp(pos.y, minHeight, maxHeight);
        
        // Distance from origin
        Vector3 horizontal = new Vector3(pos.x, 0, pos.z);
        if (horizontal.magnitude > maxDistance)
        {
            horizontal = horizontal.normalized * maxDistance;
            pos.x = horizontal.x;
            pos.z = horizontal.z;
        }
        
        transform.position = pos;
    }
    
    void OnDrawGizmos()
    {
        // Draw reach limits
        Gizmos.color = new Color(0, 1, 0, 0.2f);
        
        // Draw cylinder representing reach limits
        int segments = 32;
        float angleStep = 360f / segments;
        
        for (int i = 0; i < segments; i++)
        {
            float angle1 = i * angleStep * Mathf.Deg2Rad;
            float angle2 = (i + 1) * angleStep * Mathf.Deg2Rad;
            
            Vector3 p1 = new Vector3(Mathf.Cos(angle1) * maxDistance, minHeight, Mathf.Sin(angle1) * maxDistance);
            Vector3 p2 = new Vector3(Mathf.Cos(angle2) * maxDistance, minHeight, Mathf.Sin(angle2) * maxDistance);
            Vector3 p3 = new Vector3(Mathf.Cos(angle1) * maxDistance, maxHeight, Mathf.Sin(angle1) * maxDistance);
            Vector3 p4 = new Vector3(Mathf.Cos(angle2) * maxDistance, maxHeight, Mathf.Sin(angle2) * maxDistance);
            
            Gizmos.DrawLine(p1, p2);
            Gizmos.DrawLine(p3, p4);
            
            if (i % 4 == 0)
            {
                Gizmos.DrawLine(p1, p3);
            }
        }
        
        // Draw current position
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, 0.05f);
    }
}