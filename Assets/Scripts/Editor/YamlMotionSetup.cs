#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using SmartTeaching.Motion.Yaml;
using SmartTeaching.UI;

namespace SmartTeaching.Editor
{
    public class YamlMotionSetup : EditorWindow
    {
        [MenuItem("Tools/Setup YAML Motion System")]
        public static void ShowWindow()
        {
            GetWindow<YamlMotionSetup>("YAML Motion Setup");
        }
        
        void OnGUI()
        {
            GUILayout.Label("YAML Motion System Setup", EditorStyles.boldLabel);
            
            if (GUILayout.Button("Setup YamlMotionManager"))
            {
                SetupYamlMotionManager();
            }
            
            if (GUILayout.Button("Find and Assign TCP Transform"))
            {
                FindAndAssignTCP();
            }
            
            if (GUILayout.Button("Verify Setup"))
            {
                VerifySetup();
            }
        }
        
        void SetupYamlMotionManager()
        {
            var manager = YamlMotionManager.Instance;
            if (manager == null)
            {
                Debug.LogError("YamlMotionManager not found!");
                return;
            }
            
            // Force initialize components
            manager.InitializeComponents();
            
            // Find TCP
            Transform tcp = FindTCPTransform();
            if (tcp != null && manager.recorder != null)
            {
                manager.recorder.tcpTransform = tcp;
                EditorUtility.SetDirty(manager.recorder);
                Debug.Log($"[Setup] TCP assigned to MotionRecorder: {tcp.name}");
            }
            
            Debug.Log("[Setup] YamlMotionManager setup completed");
        }
        
        Transform FindTCPTransform()
        {
            // Try to find robot and TCP
            string[] robotNames = { "rb10_1300e", "RB10-1300e", "Robot", "UR5" };
            
            foreach (var robotName in robotNames)
            {
                GameObject robot = GameObject.Find(robotName);
                if (robot != null)
                {
                    // Try different TCP paths
                    Transform tcp = robot.transform.Find("tcp");
                    if (tcp != null) return tcp;
                    
                    tcp = robot.transform.Find("TCP");
                    if (tcp != null) return tcp;
                    
                    tcp = robot.transform.Find("link6/tcp");
                    if (tcp != null) return tcp;
                    
                    tcp = robot.transform.Find("link6/TCP");
                    if (tcp != null) return tcp;
                    
                    // Search recursively
                    tcp = FindChildRecursive(robot.transform, "tcp");
                    if (tcp != null) return tcp;
                    
                    tcp = FindChildRecursive(robot.transform, "TCP");
                    if (tcp != null) return tcp;
                }
            }
            
            Debug.LogWarning("[Setup] TCP transform not found automatically");
            return null;
        }
        
        Transform FindChildRecursive(Transform parent, string name)
        {
            foreach (Transform child in parent)
            {
                if (child.name.Equals(name, System.StringComparison.OrdinalIgnoreCase))
                    return child;
                    
                Transform found = FindChildRecursive(child, name);
                if (found != null)
                    return found;
            }
            return null;
        }
        
        void FindAndAssignTCP()
        {
            var manager = YamlMotionManager.Instance;
            if (manager == null || manager.recorder == null)
            {
                Debug.LogError("YamlMotionManager or MotionRecorder not found!");
                return;
            }
            
            Transform tcp = FindTCPTransform();
            if (tcp != null)
            {
                manager.recorder.tcpTransform = tcp;
                EditorUtility.SetDirty(manager.recorder);
                Debug.Log($"[Setup] TCP assigned: {tcp.name} (path: {GetGameObjectPath(tcp.gameObject)})");
            }
            else
            {
                Debug.LogError("[Setup] TCP not found. Please assign manually in the inspector.");
            }
        }
        
        void VerifySetup()
        {
            Debug.Log("===== YAML Motion System Verification =====");
            
            var manager = YamlMotionManager.Instance;
            if (manager == null)
            {
                Debug.LogError("❌ YamlMotionManager not found!");
                return;
            }
            
            Debug.Log($"✅ YamlMotionManager found");
            Debug.Log($"  - Recorder: {(manager.recorder != null ? "✅" : "❌")}");
            Debug.Log($"  - Editor: {(manager.editor != null ? "✅" : "❌")}");
            Debug.Log($"  - Serializer: {(manager.serializer != null ? "✅" : "❌")}");
            Debug.Log($"  - Adapter: {(manager.adapter != null ? "✅" : "❌")}");
            Debug.Log($"  - ROS2 Bridge: {(manager.ros2Bridge != null ? "✅" : "❌")}");
            
            if (manager.recorder != null)
            {
                Debug.Log($"  - TCP Transform: {(manager.recorder.tcpTransform != null ? "✅ " + manager.recorder.tcpTransform.name : "❌ Not assigned!")}");
            }
            
            // Check RecordingUI
            var recordingUI = GameObject.FindObjectOfType<RecordingUI>();
            if (recordingUI != null)
            {
                Debug.Log($"✅ RecordingUI found");
                Debug.Log($"  - Auto-save toggle: {(recordingUI.autoSaveYamlToggle != null ? "✅" : "❌")}");
                Debug.Log($"  - Filename input: {(recordingUI.yamlFileNameInput != null ? "✅" : "❌")}");
                Debug.Log($"  - Save button: {(recordingUI.saveAsYamlButton != null ? "✅" : "❌")}");
            }
            else
            {
                Debug.LogWarning("⚠️ RecordingUI not found in scene");
            }
            
            // Check directories
            string yamlPath = System.IO.Path.Combine(Application.dataPath, "yamlmotion");
            Debug.Log($"Directories:");
            Debug.Log($"  - yamlmotion: {(System.IO.Directory.Exists(yamlPath) ? "✅" : "❌")}");
            Debug.Log($"  - recorded: {(System.IO.Directory.Exists(System.IO.Path.Combine(yamlPath, "recorded")) ? "✅" : "❌")}");
            Debug.Log($"  - edited: {(System.IO.Directory.Exists(System.IO.Path.Combine(yamlPath, "edited")) ? "✅" : "❌")}");
            Debug.Log($"  - exported: {(System.IO.Directory.Exists(System.IO.Path.Combine(yamlPath, "exported")) ? "✅" : "❌")}");
            
            Debug.Log("===== End Verification =====");
        }
        
        string GetGameObjectPath(GameObject obj)
        {
            string path = obj.name;
            while (obj.transform.parent != null)
            {
                obj = obj.transform.parent.gameObject;
                path = obj.name + "/" + path;
            }
            return path;
        }
    }
}
#endif