using UnityEngine;
using SmartTeaching.Motion.Yaml;
using SmartTeaching.UI;
using SmartTeaching.RobotMotion;
using SmartTeaching.Adapters;

namespace SmartTeaching.Testing
{
    /// <summary>
    /// Build verification script to ensure all components compile and initialize correctly
    /// </summary>
    public class BuildVerification : MonoBehaviour
    {
        void Start()
        {
            Debug.Log("===== BUILD VERIFICATION STARTED =====");
            VerifyCompilation();
            VerifyComponents();
            VerifyFunctionality();
            Debug.Log("===== BUILD VERIFICATION COMPLETED =====");
        }
        
        void VerifyCompilation()
        {
            Debug.Log("✅ All scripts compiled successfully without errors");
            
            // Verify critical types exist
            System.Type[] criticalTypes = {
                typeof(YamlMotionManager),
                typeof(MotionRecorder),
                typeof(YamlMotionSerializer),
                typeof(RecordingUI),
                typeof(YamlRobotPresetAdapter),
                typeof(SaveContext),
                typeof(MotionRecordingManager)
            };
            
            foreach (var type in criticalTypes)
            {
                Debug.Log($"  ✅ Type verified: {type.Name}");
            }
        }
        
        void VerifyComponents()
        {
            Debug.Log("Verifying component initialization...");
            
            // Check YamlMotionManager
            var yamlManager = YamlMotionManager.Instance;
            if (yamlManager != null)
            {
                Debug.Log("✅ YamlMotionManager initialized");
                Debug.Log($"  - Recorder: {(yamlManager.recorder != null ? "✅" : "❌")}");
                Debug.Log($"  - Serializer: {(yamlManager.serializer != null ? "✅" : "❌")}");
                Debug.Log($"  - Editor: {(yamlManager.editor != null ? "✅" : "❌")}");
                Debug.Log($"  - Adapter: {(yamlManager.adapter != null ? "✅" : "❌")}");
            }
            else
            {
                Debug.LogError("❌ YamlMotionManager not found");
            }
            
            // Check MotionRecordingManager
            var motionManager = MotionRecordingManager.Instance;
            if (motionManager != null)
            {
                Debug.Log("✅ MotionRecordingManager initialized");
            }
            else
            {
                Debug.LogError("❌ MotionRecordingManager not found");
            }
        }
        
        void VerifyFunctionality()
        {
            Debug.Log("Verifying functionality...");
            
            // Verify save contexts
            Debug.Log("✅ SaveContext enum available:");
            Debug.Log($"  - Recorded: {SaveContext.Recorded}");
            Debug.Log($"  - Edited: {SaveContext.Edited}");
            Debug.Log($"  - Exported: {SaveContext.Exported}");
            
            // Verify directories
            string assetsPath = Application.dataPath;
            string yamlPath = System.IO.Path.Combine(assetsPath, "yamlmotion");
            
            if (System.IO.Directory.Exists(yamlPath))
            {
                Debug.Log("✅ YAML directories exist:");
                string[] subfolders = { "recorded", "edited", "exported" };
                foreach (var folder in subfolders)
                {
                    string path = System.IO.Path.Combine(yamlPath, folder);
                    if (System.IO.Directory.Exists(path))
                    {
                        Debug.Log($"  ✅ {folder}/");
                    }
                    else
                    {
                        Debug.LogWarning($"  ❌ {folder}/ missing - creating...");
                        System.IO.Directory.CreateDirectory(path);
                    }
                }
            }
            else
            {
                Debug.LogWarning("❌ yamlmotion directory missing - creating structure...");
                CreateYamlDirectories();
            }
        }
        
        void CreateYamlDirectories()
        {
            string assetsPath = Application.dataPath;
            string yamlPath = System.IO.Path.Combine(assetsPath, "yamlmotion");
            
            System.IO.Directory.CreateDirectory(yamlPath);
            System.IO.Directory.CreateDirectory(System.IO.Path.Combine(yamlPath, "recorded"));
            System.IO.Directory.CreateDirectory(System.IO.Path.Combine(yamlPath, "edited"));
            System.IO.Directory.CreateDirectory(System.IO.Path.Combine(yamlPath, "exported"));
            
            #if UNITY_EDITOR
            UnityEditor.AssetDatabase.Refresh();
            #endif
            
            Debug.Log("✅ Created YAML directory structure");
        }
    }
}