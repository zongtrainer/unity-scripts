using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class TargetVisualizer : MonoBehaviour
{
    [Header("Visual Settings")]
    public bool showGizmos = true;
    public Color targetColor = Color.yellow;
    public float gizmoSize = 0.1f;
    public bool showConnectionLine = true;
    public Color lineColor = Color.red;
    
    [Header("Robot Reference")]
    public Transform endEffector; // Will be set to tcp
    
    private Vector3 lastPosition;
    
    void Start()
    {
        // Auto-find end effector if not set
        if (endEffector == null)
        {
            GameObject robot = GameObject.Find("rb10_1300e");
            if (robot != null)
            {
                Transform link6 = robot.transform.Find("link0/link1/link2/link3/link4/link5/link6");
                if (link6 != null)
                {
                    endEffector = link6.Find("tcp");
                }
            }
        }
        
        lastPosition = transform.position;
    }
    
    void Update()
    {
        // Detect if target has moved (for debug purposes)
        if (Vector3.Distance(transform.position, lastPosition) > 0.001f)
        {
            Debug.Log($"Target moved to: {transform.position}");
            lastPosition = transform.position;
        }
    }
    
    void OnDrawGizmos()
    {
        if (!showGizmos) return;
        
        // Draw target position
        Gizmos.color = targetColor;
        Gizmos.DrawWireSphere(transform.position, gizmoSize);
        
        // Draw coordinate axes
        Gizmos.color = Color.red;
        Gizmos.DrawLine(transform.position, transform.position + transform.right * gizmoSize * 3);
        Gizmos.color = Color.green;
        Gizmos.DrawLine(transform.position, transform.position + transform.up * gizmoSize * 3);
        Gizmos.color = Color.blue;
        Gizmos.DrawLine(transform.position, transform.position + transform.forward * gizmoSize * 3);
        
        // Draw connection line to end effector
        if (showConnectionLine && endEffector != null)
        {
            Gizmos.color = lineColor;
            Gizmos.DrawLine(endEffector.position, transform.position);
        }
    }
    
    void OnDrawGizmosSelected()
    {
        if (!showGizmos) return;
        
        // Draw more detailed info when selected
        Gizmos.color = targetColor;
        Gizmos.DrawWireCube(transform.position, Vector3.one * gizmoSize * 2);
    }
}