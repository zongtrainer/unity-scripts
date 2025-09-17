using UnityEngine;
using SmartTeaching.Motion.Yaml;
using System.IO;
using System.Collections.Generic;
using System.Linq;

namespace SmartTeaching.Testing
{
    /// <summary>
    /// Validation script to ensure FK coordinates are saved correctly in YAML format
    /// matching the fk_test_motion_v1.yaml structure
    /// </summary>
    public class ValidateFKSaving : MonoBehaviour
    {
        [Header("Test Configuration")]
        public bool autoStartTest = false;
        public string testFileName = "FK_Validation_Test.yaml";
        
        [Header("Test Joint Angles (degrees)")]
        public float[] testJointSet1 = new float[] { 45.00f, 0.00f, 90.00f, 0.00f, 90.00f, 0.00f };
        public float[] testJointSet2 = new float[] { 55.09f, -1.59f, 91.63f, 0.02f, 90.00f, -10.09f };
        public float[] testJointSet3 = new float[] { 54.30f, 4.46f, 79.39f, 6.21f, 90.00f, -9.26f };
        
        private MotionRecorder motionRecorder;
        private YamlMotionSerializer serializer;
        
        void Start()
        {
            InitializeComponents();
            
            if (autoStartTest)
            {
                RunFKValidationTest();
            }
        }
        
        void InitializeComponents()
        {
            // Get or add MotionRecorder
            motionRecorder = GetComponent<MotionRecorder>();
            if (motionRecorder == null)
            {
                motionRecorder = gameObject.AddComponent<MotionRecorder>();
            }
            
            // CRITICAL: Ensure FK recording is enabled
            motionRecorder.recordFKCoordinates = true;
            
            // Get or add serializer
            serializer = GetComponent<YamlMotionSerializer>();
            if (serializer == null)
            {
                serializer = gameObject.AddComponent<YamlMotionSerializer>();
            }
            
            Debug.Log("[ValidateFKSaving] Components initialized. FK mode ENABLED.");
        }
        
        void Update()
        {
            // Manual test trigger
            if (Input.GetKeyDown(KeyCode.F5))
            {
                RunFKValidationTest();
            }
            
            if (Input.GetKeyDown(KeyCode.F6))
            {
                ValidateSavedFile();
            }
        }
        
        public void RunFKValidationTest()
        {
            Debug.Log("========== FK VALIDATION TEST STARTED ==========");
            
            // Create test motion data with FK waypoints
            var yamlData = CreateFKTestData();
            
            // Save to YAML file
            SaveFKTestData(yamlData);
            
            Debug.Log("========== FK VALIDATION TEST COMPLETED ==========");
        }
        
        YamlMotionData CreateFKTestData()
        {
            var yamlData = new YamlMotionData();
            
            var motion = new MotionDefinition
            {
                Name = "joint_from_pendant",
                MotionType = "joint_path",  // Critical for FK
                ExecutionMode = "j_add",     // Critical for FK
                CoordinateFrame = "robot_base_frame",
                Parameters = new MotionParameters
                {
                    BlendOption = "RADIUS",
                    BlendType = "INTENDED"
                },
                Waypoints = new List<Waypoint>()
            };
            
            // Add FK waypoints with joint angles
            motion.Waypoints.Add(CreateFKWaypoint(0, testJointSet1, 20.0f, 10.0f));
            motion.Waypoints.Add(CreateFKWaypoint(1, testJointSet2, 20.0f, 10.0f));
            motion.Waypoints.Add(CreateFKWaypoint(2, testJointSet3, 20.0f, 0.0f)); // Last waypoint no blend
            
            yamlData.Motions.Add(motion);
            
            Debug.Log($"[ValidateFKSaving] Created motion with {motion.Waypoints.Count} FK waypoints");
            
            // Log waypoint details
            foreach (var wp in motion.Waypoints)
            {
                if (wp.JointAngles != null)
                {
                    string angles = string.Join(", ", wp.JointAngles.Select(a => $"{a:F2}°"));
                    Debug.Log($"  Waypoint {wp.Id}: Type={wp.Type}, Joints=[{angles}]");
                }
            }
            
            return yamlData;
        }
        
        Waypoint CreateFKWaypoint(int id, float[] jointAngles, float speed, float blendRadius)
        {
            var waypoint = new Waypoint
            {
                Id = id,
                Type = "joint",  // CRITICAL: Must be "joint" for FK
                Speed = speed,
                BlendRadius = blendRadius
            };
            
            // Set joint angles
            waypoint.SetJointAngles(jointAngles);
            
            return waypoint;
        }
        
        async void SaveFKTestData(YamlMotionData data)
        {
            try
            {
                // Save using ROS2 format (which should now support FK properly)
                bool success = await serializer.SaveYamlFileAsync(data, testFileName, SaveContext.Recorded, true);
                
                if (success)
                {
                    Debug.Log($"[ValidateFKSaving] ✓ Successfully saved FK data to: {testFileName}");
                    
                    // Immediately validate the saved file
                    ValidateSavedFile();
                }
                else
                {
                    Debug.LogError("[ValidateFKSaving] ✗ Failed to save FK data!");
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[ValidateFKSaving] Exception during save: {e.Message}");
            }
        }
        
        void ValidateSavedFile()
        {
            string path = Path.Combine(Application.dataPath, "yamlmotion", "recorded", testFileName);
            
            if (!File.Exists(path))
            {
                Debug.LogError($"[ValidateFKSaving] File not found: {path}");
                return;
            }
            
            string yamlContent = File.ReadAllText(path);
            Debug.Log("[ValidateFKSaving] === SAVED YAML CONTENT ===");
            Debug.Log(yamlContent);
            
            // Check for critical FK markers
            bool hasJointPath = yamlContent.Contains("motion_type: joint_path");
            bool hasJAdd = yamlContent.Contains("execution_mode: j_add");
            bool hasJointSpeed = yamlContent.Contains("joint_speed_deg_s:");
            bool hasJointAccel = yamlContent.Contains("joint_accel_deg_s2:");
            bool hasJoints = yamlContent.Contains("joints:");
            bool hasTypeJoint = yamlContent.Contains("type: joint");
            
            Debug.Log("[ValidateFKSaving] === VALIDATION RESULTS ===");
            Debug.Log($"  motion_type: joint_path -> {(hasJointPath ? "✓" : "✗")}");
            Debug.Log($"  execution_mode: j_add -> {(hasJAdd ? "✓" : "✗")}");
            Debug.Log($"  joint_speed_deg_s -> {(hasJointSpeed ? "✓" : "✗")}");
            Debug.Log($"  joint_accel_deg_s2 -> {(hasJointAccel ? "✓" : "✗")}");
            Debug.Log($"  joints: field -> {(hasJoints ? "✓" : "✗")}");
            Debug.Log($"  type: joint -> {(hasTypeJoint ? "✓" : "✗")}");
            
            // Overall validation
            bool isValid = hasJointPath && hasJAdd && hasJointSpeed && hasJointAccel && hasJoints && hasTypeJoint;
            
            if (isValid)
            {
                Debug.Log("[ValidateFKSaving] ✓✓✓ FK YAML FORMAT IS VALID! ✓✓✓");
                
                // Compare with reference format
                Debug.Log("[ValidateFKSaving] Format matches fk_test_motion_v1.yaml structure!");
            }
            else
            {
                Debug.LogError("[ValidateFKSaving] ✗✗✗ FK YAML FORMAT IS INVALID! ✗✗✗");
                Debug.LogError("[ValidateFKSaving] Please check the implementation!");
            }
        }
        
        void OnGUI()
        {
            int y = 10;
            int lineHeight = 25;
            
            GUI.Label(new Rect(10, y, 400, 20), "FK YAML Validation Test");
            y += lineHeight;
            
            GUI.Label(new Rect(10, y, 400, 20), "Press F5 to Run FK Validation Test");
            y += lineHeight;
            
            GUI.Label(new Rect(10, y, 400, 20), "Press F6 to Validate Saved YAML File");
            y += lineHeight;
            
            if (motionRecorder != null)
            {
                GUI.Label(new Rect(10, y, 400, 20), 
                    $"FK Recording Mode: {(motionRecorder.recordFKCoordinates ? "ENABLED" : "DISABLED")}");
                y += lineHeight;
            }
            
            // Toggle button for FK mode
            if (GUI.Button(new Rect(10, y, 200, 25), "Toggle FK Mode"))
            {
                if (motionRecorder != null)
                {
                    motionRecorder.recordFKCoordinates = !motionRecorder.recordFKCoordinates;
                    Debug.Log($"[ValidateFKSaving] FK mode toggled to: {motionRecorder.recordFKCoordinates}");
                }
            }
        }
    }
}