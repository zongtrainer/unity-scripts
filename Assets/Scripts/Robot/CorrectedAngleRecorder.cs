using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using SmartTeaching.Motion.Yaml;
using SmartTeaching.Motion.Yaml.Recording;
using YamlDotNet.Serialization;

namespace SmartTeaching.Robot
{
    /// <summary>
    /// Motion recorder with Link3 angle correction applied
    /// Ensures angles beyond 90° are recorded correctly
    /// </summary>
    public class CorrectedAngleRecorder : MonoBehaviour
    {
        [Header("Recording Settings")]
        public float recordingInterval = 0.3f;
        public bool recordFKCoordinates = true;
        public bool isRecording = false;
        
        [Header("Link3 Correction")]
        [Tooltip("Enable Link3 angle correction")]
        public bool enableLink3Correction = true;
        
        [Tooltip("Reference to Link3 angle corrector")]
        public Link3AngleCorrector link3Corrector;
        
        [Tooltip("Apply correction method")]
        public CorrectionApplication correctionMethod = CorrectionApplication.ReplaceLink3Only;
        
        [Header("Debug Info")]
        public int recordedWaypointCount = 0;
        public float lastLink3Raw = 0f;
        public float lastLink3Corrected = 0f;
        
        // Recording data
        private List<Waypoint> recordedWaypoints = new List<Waypoint>();
        private Coroutine recordingCoroutine;
        private float recordingStartTime;
        
        // Joint references
        private List<ArticulationBody> jointBodies = new List<ArticulationBody>();
        private List<AdvancedJointReader> jointReaders = new List<AdvancedJointReader>();
        private Transform robotRoot;
        
        public enum CorrectionApplication
        {
            ReplaceLink3Only,      // Only replace Link3 angle
            AddAsOffset,           // Add correction as offset
            ValidateAndCorrect     // Validate all angles and correct if needed
        }
        
        void Start()
        {
            InitializeJoints();
            SetupLink3Corrector();
        }
        
        void InitializeJoints()
        {
            // Find robot root
            GameObject robot = GameObject.Find("rb10_1300e");
            if (robot != null)
            {
                robotRoot = robot.transform;
            }
            else
            {
                Debug.LogError("[CorrectedAngleRecorder] Robot not found!");
                return;
            }
            
            // Find all joint bodies
            jointBodies.Clear();
            jointReaders.Clear();
            
            string[] jointNames = { "base", "link1", "link2", "link3", "link4", "link5", "link6" };
            
            foreach (string jointName in jointNames)
            {
                Transform joint = FindDeepChild(robotRoot, jointName);
                if (joint != null)
                {
                    ArticulationBody body = joint.GetComponent<ArticulationBody>();
                    if (body != null)
                    {
                        jointBodies.Add(body);
                        
                        // Get or add AdvancedJointReader
                        AdvancedJointReader reader = joint.GetComponent<AdvancedJointReader>();
                        if (reader == null)
                        {
                            reader = joint.gameObject.AddComponent<AdvancedJointReader>();
                            Debug.Log($"[CorrectedAngleRecorder] Added AdvancedJointReader to {jointName}");
                        }
                        jointReaders.Add(reader);
                    }
                }
            }
            
            Debug.Log($"[CorrectedAngleRecorder] Initialized with {jointBodies.Count} joints");
        }
        
        void SetupLink3Corrector()
        {
            if (link3Corrector == null)
            {
                // Try to find existing corrector
                link3Corrector = FindObjectOfType<Link3AngleCorrector>();
                
                // Create one if not found
                if (link3Corrector == null && robotRoot != null)
                {
                    Transform link3 = FindDeepChild(robotRoot, "link3");
                    if (link3 != null)
                    {
                        link3Corrector = link3.gameObject.AddComponent<Link3AngleCorrector>();
                        link3Corrector.enableCorrection = true;
                        link3Corrector.correctionMethod = Link3AngleCorrector.CorrectionMethod.AutoDetect;
                        Debug.Log("[CorrectedAngleRecorder] Created Link3AngleCorrector");
                    }
                }
            }
            
            if (link3Corrector == null)
            {
                Debug.LogWarning("[CorrectedAngleRecorder] Link3AngleCorrector not found! Correction will not be applied.");
            }
        }
        
        public void StartRecording()
        {
            if (isRecording) return;
            
            recordedWaypoints.Clear();
            recordedWaypointCount = 0;
            isRecording = true;
            recordingStartTime = Time.time;
            
            recordingCoroutine = StartCoroutine(RecordingCoroutine());
            
            Debug.Log($"[CorrectedAngleRecorder] Recording started with Link3 correction: {enableLink3Correction}");
        }
        
        public void StopRecording()
        {
            if (!isRecording) return;
            
            isRecording = false;
            
            if (recordingCoroutine != null)
            {
                StopCoroutine(recordingCoroutine);
                recordingCoroutine = null;
            }
            
            float duration = Time.time - recordingStartTime;
            Debug.Log($"[CorrectedAngleRecorder] Recording stopped. {recordedWaypointCount} waypoints in {duration:F2}s");
            
            // Log Link3 correction summary
            if (enableLink3Correction && link3Corrector != null)
            {
                Debug.Log($"[CorrectedAngleRecorder] Last Link3: Raw={lastLink3Raw:F2}° → Corrected={lastLink3Corrected:F2}°");
            }
        }
        
        IEnumerator RecordingCoroutine()
        {
            while (isRecording)
            {
                CaptureWaypoint();
                yield return new WaitForSeconds(recordingInterval);
            }
        }
        
        void CaptureWaypoint()
        {
            if (jointReaders.Count < 6) return;
            
            float[] angles = GetCurrentJointAngles();
            
            // Apply Link3 correction if enabled
            if (enableLink3Correction && link3Corrector != null && angles.Length > 2)
            {
                lastLink3Raw = angles[2];
                
                switch (correctionMethod)
                {
                    case CorrectionApplication.ReplaceLink3Only:
                        // Replace Link3 angle with corrected value
                        angles[2] = link3Corrector.GetCorrectedAngle();
                        break;
                        
                    case CorrectionApplication.AddAsOffset:
                        // Add correction as offset
                        float raw = angles[2];
                        float corrected = link3Corrector.GetCorrectedAngle();
                        float offset = corrected - raw;
                        angles[2] += offset;
                        break;
                        
                    case CorrectionApplication.ValidateAndCorrect:
                        // Get fully corrected angles
                        angles = link3Corrector.GetCorrectedAnglesForRecording(angles);
                        break;
                }
                
                lastLink3Corrected = angles[2];
                
                // Log significant corrections
                if (Mathf.Abs(lastLink3Corrected - lastLink3Raw) > 5f)
                {
                    Debug.Log($"[CorrectedAngleRecorder] Link3 corrected: {lastLink3Raw:F2}° → {lastLink3Corrected:F2}°");
                }
            }
            
            // Create waypoint
            Waypoint waypoint = new Waypoint
            {
                Id = recordedWaypointCount + 1,
                Type = "joint",
                JointAngles = angles,
                Speed = 50f,
                BlendRadius = 10f
            };
            
            recordedWaypoints.Add(waypoint);
            recordedWaypointCount++;
        }
        
        float[] GetCurrentJointAngles()
        {
            float[] angles = new float[jointReaders.Count];
            
            for (int i = 0; i < jointReaders.Count && i < angles.Length; i++)
            {
                if (jointReaders[i] != null)
                {
                    angles[i] = jointReaders[i].GetJointAngle();
                }
            }
            
            // Skip base (index 0) for 6-DOF robot
            if (angles.Length > 6)
            {
                float[] sixDofAngles = new float[6];
                System.Array.Copy(angles, 1, sixDofAngles, 0, 6);
                return sixDofAngles;
            }
            
            return angles;
        }
        
        public MotionDefinition ConvertToYaml(string motionName)
        {
            MotionDefinition motion = new MotionDefinition
            {
                Name = motionName,
                MotionType = recordFKCoordinates ? "pb_add_path" : "pb_add_path",
                ExecutionMode = "pb_add",
                CoordinateFrame = "robot_base_frame",
                Waypoints = recordedWaypoints
            };
            
            return motion;
        }
        
        public async System.Threading.Tasks.Task<bool> SaveRecordingAsYaml(string fileName)
        {
            if (recordedWaypoints.Count == 0)
            {
                Debug.LogWarning("[CorrectedAngleRecorder] No waypoints to save!");
                return false;
            }
            
            MotionDefinition motion = ConvertToYaml(fileName);
            
            // Create YamlMotionData wrapper
            YamlMotionData yamlData = new YamlMotionData();
            yamlData.Motions.Add(motion);
            
            // Save to file
            var serializer = new YamlDotNet.Serialization.SerializerBuilder()
                .WithNamingConvention(YamlDotNet.Serialization.NamingConventions.UnderscoredNamingConvention.Instance)
                .Build();
            string yaml = serializer.Serialize(yamlData);
            string path = System.IO.Path.Combine(Application.dataPath, "Resources", "YamlMotions", fileName + ".yaml");
            
            try
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                System.IO.File.WriteAllText(path, yaml);
                Debug.Log($"[CorrectedAngleRecorder] Saved to {path}");
                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[CorrectedAngleRecorder] Failed to save: {e.Message}");
                return false;
            }
        }
        
        Transform FindDeepChild(Transform parent, string name)
        {
            if (parent == null) return null;
            
            foreach (Transform child in parent)
            {
                if (child.name.ToLower().Contains(name.ToLower()))
                    return child;
                
                Transform result = FindDeepChild(child, name);
                if (result != null)
                    return result;
            }
            return null;
        }
        
        // Test methods
        [ContextMenu("Test Angle Recording")]
        public void TestAngleRecording()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[CorrectedAngleRecorder] Test can only run in Play mode!");
                return;
            }
            
            StartCoroutine(TestRecordingCoroutine());
        }
        
        IEnumerator TestRecordingCoroutine()
        {
            Debug.Log("[CorrectedAngleRecorder] Starting test recording for 3 seconds...");
            
            StartRecording();
            yield return new WaitForSeconds(3f);
            StopRecording();
            
            Debug.Log($"[CorrectedAngleRecorder] Test complete. Recorded {recordedWaypointCount} waypoints");
            
            // Show some sample waypoints
            if (recordedWaypoints.Count > 0)
            {
                var first = recordedWaypoints[0];
                var last = recordedWaypoints[recordedWaypoints.Count - 1];
                
                Debug.Log($"First waypoint Link3: {first.JointAngles[2]:F2}°");
                Debug.Log($"Last waypoint Link3: {last.JointAngles[2]:F2}°");
            }
        }
    }
}