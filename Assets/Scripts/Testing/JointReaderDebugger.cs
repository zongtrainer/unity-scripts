using UnityEngine;
using SmartTeaching.Motion.Yaml.Recording;
using System.Collections.Generic;
using System.Linq;

namespace SmartTeaching.Testing
{
    /// <summary>
    /// Debug tool to diagnose why joint angles are reading as zero
    /// </summary>
    public class JointReaderDebugger : MonoBehaviour
    {
        [Header("Robot References")]
        public GameObject robotRoot;
        public List<ArticulationBody> jointBodies = new List<ArticulationBody>();
        public List<AdvancedJointReader> jointReaders = new List<AdvancedJointReader>();
        public UltimateMotionRecorder ultimateRecorder;
        
        [Header("Debug Settings")]
        public bool autoDebug = true;
        public float debugInterval = 1f;
        
        [Header("Current Values")]
        [SerializeField] private float[] currentAngles = new float[6];
        [SerializeField] private float[] xDriveTargets = new float[6];
        [SerializeField] private float[] transformAngles = new float[6];
        [SerializeField] private bool[] hasValidReaders = new bool[6];
        
        private float lastDebugTime;
        
        void Start()
        {
            FindComponents();
        }
        
        void FindComponents()
        {
            // Find robot
            if (robotRoot == null)
            {
                robotRoot = GameObject.Find("rb10_1300e");
            }
            
            if (robotRoot == null)
            {
                Debug.LogError("[JointReaderDebugger] Robot not found!");
                return;
            }
            
            // Find joint bodies and readers
            jointBodies.Clear();
            jointReaders.Clear();
            
            for (int i = 1; i <= 6; i++)
            {
                string linkName = $"link{i}";
                Transform linkTransform = FindDeepChild(robotRoot.transform, linkName);
                
                if (linkTransform != null)
                {
                    ArticulationBody body = linkTransform.GetComponent<ArticulationBody>();
                    jointBodies.Add(body);
                    
                    AdvancedJointReader reader = linkTransform.GetComponent<AdvancedJointReader>();
                    jointReaders.Add(reader);
                    
                    hasValidReaders[i-1] = (reader != null);
                    
                    Debug.Log($"[JointReaderDebugger] Link{i}: Body={body != null}, Reader={reader != null}");
                }
                else
                {
                    Debug.LogError($"[JointReaderDebugger] Link{i} not found!");
                }
            }
            
            // Find UltimateMotionRecorder
            if (ultimateRecorder == null)
            {
                ultimateRecorder = FindObjectOfType<UltimateMotionRecorder>();
            }
            
            Debug.Log($"[JointReaderDebugger] Setup complete: {jointBodies.Count} bodies, {jointReaders.Count(r => r != null)} readers");
        }
        
        void Update()
        {
            if (autoDebug && Time.time - lastDebugTime > debugInterval)
            {
                DebugJointValues();
                lastDebugTime = Time.time;
            }
        }
        
        [ContextMenu("Debug Joint Values")]
        public void DebugJointValues()
        {
            Debug.Log("=== JOINT READER DEBUGGER ===");
            
            // Force physics sync
            Physics.SyncTransforms();
            
            for (int i = 0; i < 6; i++)
            {
                if (i < jointBodies.Count && jointBodies[i] != null)
                {
                    ArticulationBody body = jointBodies[i];
                    
                    // Method 1: GetJointPositions
                    List<float> positions = new List<float>();
                    body.GetJointPositions(positions);
                    float positionAngle = positions.Count > 0 ? positions[0] * Mathf.Rad2Deg : 0f;
                    
                    // Method 2: xDrive.target
                    float driveTarget = body.xDrive.target;
                    xDriveTargets[i] = driveTarget;
                    
                    // Method 3: Transform rotation
                    Vector3 localEuler = body.transform.localRotation.eulerAngles;
                    float transformAngle = localEuler.x;
                    if (transformAngle > 180f) transformAngle -= 360f;
                    transformAngles[i] = transformAngle;
                    
                    // Method 4: AdvancedJointReader
                    float readerAngle = 0f;
                    if (i < jointReaders.Count && jointReaders[i] != null)
                    {
                        readerAngle = jointReaders[i].GetJointAngle();
                    }
                    
                    currentAngles[i] = readerAngle;
                    
                    Debug.Log($"Joint {i+1} ({body.name}):");
                    Debug.Log($"  - GetJointPositions: {positionAngle:F2}° (count: {positions.Count})");
                    Debug.Log($"  - xDrive.target: {driveTarget:F2}°");
                    Debug.Log($"  - Transform: {transformAngle:F2}° (raw euler.x: {localEuler.x:F2})");
                    Debug.Log($"  - AdvancedJointReader: {readerAngle:F2}° (exists: {jointReaders[i] != null})");
                    
                    // Special check for Link3
                    if (i == 2)
                    {
                        Debug.Log($"  - Link3 Transform Y,Z: {localEuler.y:F1}, {localEuler.z:F1}");
                    }
                }
            }
            
            // Test UltimateMotionRecorder
            if (ultimateRecorder != null)
            {
                float[] recorderAngles = ultimateRecorder.GetCurrentJointAngles();
                string angleStr = string.Join(", ", recorderAngles.Select(a => a.ToString("F2")));
                Debug.Log($"UltimateMotionRecorder angles: [{angleStr}]");
            }
            
            Debug.Log("=== END DEBUG ===");
        }
        
        [ContextMenu("Fix Missing Components")]
        public void FixMissingComponents()
        {
            Debug.Log("[JointReaderDebugger] Attempting to fix missing components...");
            
            for (int i = 0; i < jointBodies.Count; i++)
            {
                if (jointBodies[i] != null)
                {
                    // Ensure AdvancedJointReader exists
                    if (jointReaders[i] == null)
                    {
                        AdvancedJointReader reader = jointBodies[i].gameObject.AddComponent<AdvancedJointReader>();
                        jointReaders[i] = reader;
                        Debug.Log($"[JointReaderDebugger] Added AdvancedJointReader to {jointBodies[i].name}");
                    }
                    
                    // Force initialization
                    if (jointReaders[i] != null)
                    {
                        jointReaders[i].enabled = false;
                        jointReaders[i].enabled = true;
                    }
                }
            }
            
            // Re-initialize UltimateMotionRecorder
            if (ultimateRecorder != null)
            {
                ultimateRecorder.jointReaders = jointReaders.Where(r => r != null).ToList();
                Debug.Log($"[JointReaderDebugger] Updated UltimateMotionRecorder with {ultimateRecorder.jointReaders.Count} readers");
            }
        }
        
        Transform FindDeepChild(Transform parent, string name)
        {
            if (parent == null) return null;
            
            foreach (Transform child in parent)
            {
                if (child.name.ToLower() == name.ToLower())
                    return child;
                
                Transform result = FindDeepChild(child, name);
                if (result != null)
                    return result;
            }
            return null;
        }
    }
}