using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class IKTargetController : MonoBehaviour
{
    [Header("Movement Settings")]
    [Range(0.1f, 10f)]
    public float moveSpeed = 2f;
    [Range(10f, 180f)]
    public float rotationSpeed = 45f;
    
    [Header("Input Settings")]
    public bool useKeyboardInput = true;
    public bool useMouseInput = true;
    
    [Header("Movement Limits")]
    public bool useLimits = true;
    public Vector3 minPosition = new Vector3(-2f, 0f, -2f);
    public Vector3 maxPosition = new Vector3(2f, 3f, 2f);
    
    [Header("Gizmo Settings")]
    public bool showGizmos = true;
    public Color gizmoColor = Color.yellow;
    public float gizmoSize = 0.1f;
    
    private Vector3 initialPosition;
    private Quaternion initialRotation;
    
    void Start()
    {
        // Store initial transform
        initialPosition = transform.position;
        initialRotation = transform.rotation;
    }
    
    void Update()
    {
        if (useKeyboardInput)
        {
            HandleKeyboardInput();
        }
        
        if (useMouseInput && Input.GetMouseButton(1)) // Right mouse button
        {
            HandleMouseInput();
        }
        
        // Apply position limits
        if (useLimits)
        {
            Vector3 pos = transform.position;
            pos.x = Mathf.Clamp(pos.x, minPosition.x, maxPosition.x);
            pos.y = Mathf.Clamp(pos.y, minPosition.y, maxPosition.y);
            pos.z = Mathf.Clamp(pos.z, minPosition.z, maxPosition.z);
            transform.position = pos;
        }
    }
    
    void HandleKeyboardInput()
    {
        // Position control
        Vector3 moveDirection = Vector3.zero;
        
        // Horizontal movement (X-Z plane)
        if (Input.GetKey(KeyCode.W)) moveDirection += Vector3.forward;
        if (Input.GetKey(KeyCode.S)) moveDirection += Vector3.back;
        if (Input.GetKey(KeyCode.A)) moveDirection += Vector3.left;
        if (Input.GetKey(KeyCode.D)) moveDirection += Vector3.right;
        
        // Vertical movement
        if (Input.GetKey(KeyCode.Q)) moveDirection += Vector3.up;
        if (Input.GetKey(KeyCode.E)) moveDirection += Vector3.down;
        
        // Apply movement
        if (moveDirection != Vector3.zero)
        {
            transform.position += moveDirection.normalized * moveSpeed * Time.deltaTime;
        }
        
        // Rotation control (with Shift key)
        if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
        {
            float rotX = 0f;
            float rotY = 0f;
            float rotZ = 0f;
            
            if (Input.GetKey(KeyCode.UpArrow)) rotX = -1f;
            if (Input.GetKey(KeyCode.DownArrow)) rotX = 1f;
            if (Input.GetKey(KeyCode.LeftArrow)) rotY = -1f;
            if (Input.GetKey(KeyCode.RightArrow)) rotY = 1f;
            if (Input.GetKey(KeyCode.Z)) rotZ = 1f;
            if (Input.GetKey(KeyCode.X)) rotZ = -1f;
            
            Vector3 rotation = new Vector3(rotX, rotY, rotZ) * rotationSpeed * Time.deltaTime;
            transform.Rotate(rotation);
        }
        
        // Reset position (R key)
        if (Input.GetKeyDown(KeyCode.R))
        {
            ResetTarget();
        }
    }
    
    void HandleMouseInput()
    {
        // Mouse drag to move in screen space
        float mouseX = Input.GetAxis("Mouse X");
        float mouseY = Input.GetAxis("Mouse Y");
        
        if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))
        {
            // Control + Right Click: Move in X-Y plane
            Vector3 movement = new Vector3(mouseX, mouseY, 0f) * moveSpeed * 0.5f;
            transform.position += movement;
        }
        else
        {
            // Right Click only: Move in X-Z plane
            Vector3 movement = new Vector3(mouseX, 0f, mouseY) * moveSpeed * 0.5f;
            transform.position += movement;
        }
    }
    
    public void ResetTarget()
    {
        transform.position = initialPosition;
        transform.rotation = initialRotation;
    }
    
    public void SetPosition(Vector3 position)
    {
        transform.position = position;
    }
    
    public void SetRotation(Quaternion rotation)
    {
        transform.rotation = rotation;
    }
    
    void OnDrawGizmos()
    {
        if (!showGizmos) return;
        
        // Draw target position
        Gizmos.color = gizmoColor;
        Gizmos.DrawWireSphere(transform.position, gizmoSize);
        
        // Draw coordinate axes
        Gizmos.color = Color.red;
        Gizmos.DrawLine(transform.position, transform.position + transform.right * gizmoSize * 3);
        Gizmos.color = Color.green;
        Gizmos.DrawLine(transform.position, transform.position + transform.up * gizmoSize * 3);
        Gizmos.color = Color.blue;
        Gizmos.DrawLine(transform.position, transform.position + transform.forward * gizmoSize * 3);
        
        // Draw movement limits
        if (useLimits)
        {
            Gizmos.color = new Color(1f, 1f, 0f, 0.3f);
            Vector3 center = (minPosition + maxPosition) / 2f;
            Vector3 size = maxPosition - minPosition;
            Gizmos.DrawWireCube(center, size);
        }
    }
    
    void OnDrawGizmosSelected()
    {
        if (!showGizmos) return;
        
        // Draw more detailed info when selected
        Gizmos.color = gizmoColor;
        Gizmos.DrawWireCube(transform.position, Vector3.one * gizmoSize * 2);
    }
}