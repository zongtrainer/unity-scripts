#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using SmartTeaching.MotionSystem.Migration;
using SmartTeaching.MotionSystem.Export;
using SmartTeaching.MotionSystem.Serialization;
using SmartTeaching.MotionSystem.IK;

namespace SmartTeaching.MotionSystem.Editor
{
    /// <summary>
    /// Unity Editor 메뉴 통합 - Motion System Refactoring 도구 모음
    /// </summary>
    public static class MotionSystemMenu
    {
        private const string MENU_ROOT = "Tools/Motion System/";
        
        // ===== Migration Tools =====
        
        [MenuItem(MENU_ROOT + "Migration/YAML to JSON Migrator", false, 100)]
        public static void OpenYamlToJsonMigrator()
        {
            var window = EditorWindow.GetWindow<YamlToJsonMigratorWindow>("YAML→JSON Migrator");
            window.minSize = new Vector2(400, 300);
            window.Show();
        }
        
        [MenuItem(MENU_ROOT + "Migration/Migrate All YAML Files", false, 101)]
        public static async void MigrateAllYamlFiles()
        {
            if (!EditorUtility.DisplayDialog("Migrate All YAML Files",
                "This will convert all YAML motion files to JSON format.\n\n" +
                "Original files will be backed up.\n\n" +
                "Continue?", "Yes", "Cancel"))
            {
                return;
            }
            
            GameObject migratorObj = new GameObject("_TempMigrator");
            var migrator = migratorObj.AddComponent<YamlToJsonMigrator>();
            
            EditorUtility.DisplayProgressBar("Migration", "Starting migration...", 0);
            
            try
            {
                migrator.OnProgressChanged += (progress) =>
                {
                    EditorUtility.DisplayProgressBar("Migration", 
                        $"Converting files... {progress:P0}", progress);
                };
                
                await migrator.MigrateAllFiles();
                
                EditorUtility.DisplayDialog("Success", 
                    "YAML to JSON migration completed successfully!", "OK");
            }
            catch (System.Exception e)
            {
                EditorUtility.DisplayDialog("Error", 
                    $"Migration failed: {e.Message}", "OK");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                Object.DestroyImmediate(migratorObj);
            }
        }
        
        // ===== IK/FK Tools =====
        
        [MenuItem(MENU_ROOT + "IK System/Setup Enhanced IK Solver", false, 200)]
        public static void SetupEnhancedIKSolver()
        {
            var robot = Selection.activeGameObject;
            if (robot == null)
            {
                EditorUtility.DisplayDialog("No Selection", 
                    "Please select the robot GameObject first.", "OK");
                return;
            }
            
            // Check for required components
            var articulationBodies = robot.GetComponentsInChildren<ArticulationBody>();
            if (articulationBodies.Length < 7)
            {
                EditorUtility.DisplayDialog("Invalid Robot", 
                    "Selected object doesn't have enough ArticulationBody components.", "OK");
                return;
            }
            
            // Add Enhanced IK Solver
            var solver = robot.GetComponent<EnhancedIKSolver>();
            if (solver == null)
            {
                solver = robot.AddComponent<EnhancedIKSolver>();
            }
            
            // Auto-configure
            solver.rootJoint = robot.transform.Find("link0");
            solver.endEffector = robot.transform.Find("tcp") ?? robot.transform.Find("link6/tcp");
            
            // Create IK target if needed
            if (solver.ikTarget == null)
            {
                GameObject targetObj = new GameObject("IK_Target");
                targetObj.transform.parent = robot.transform.parent;
                targetObj.transform.position = solver.endEffector.position;
                targetObj.transform.rotation = solver.endEffector.rotation;
                solver.ikTarget = targetObj.transform;
                
                // Add visual gizmo
                var gizmo = targetObj.AddComponent<IKTargetGizmo>();
            }
            
            EditorUtility.SetDirty(solver);
            Debug.Log("[Motion System] Enhanced IK Solver setup complete!");
        }
        
        [MenuItem(MENU_ROOT + "IK System/Add IK/FK Converter", false, 201)]
        public static void AddIKFKConverter()
        {
            GameObject converterObj = GameObject.Find("MotionSystemManager");
            if (converterObj == null)
            {
                converterObj = new GameObject("MotionSystemManager");
            }
            
            var converter = converterObj.GetComponent<IKFKConverter>();
            if (converter == null)
            {
                converter = converterObj.AddComponent<IKFKConverter>();
            }
            
            // Link IK solver if available
            var solver = Object.FindObjectOfType<EnhancedIKSolver>();
            if (solver != null)
            {
                converter.ikSolver = solver;
            }
            
            EditorUtility.SetDirty(converter);
            Debug.Log("[Motion System] IK/FK Converter added!");
        }
        
        // ===== Export Tools =====
        
        [MenuItem(MENU_ROOT + "Export/Motion Export Manager", false, 300)]
        public static void OpenMotionExportManager()
        {
            var window = EditorWindow.GetWindow<MotionExportWindow>("Motion Export");
            window.minSize = new Vector2(450, 400);
            window.Show();
        }
        
        [MenuItem(MENU_ROOT + "Export/Quick Export Current Motion", false, 301)]
        public static async void QuickExportCurrentMotion()
        {
            // Find current motion data
            var serializer = JsonMotionSerializer.Instance;
            var files = serializer.GetAvailableJsonFiles();
            
            if (files.Length == 0)
            {
                EditorUtility.DisplayDialog("No Motion Data", 
                    "No JSON motion files found.", "OK");
                return;
            }
            
            // Select file
            string selectedFile = files[0];
            if (files.Length > 1)
            {
                int selected = EditorUtility.DisplayDialogComplex("Select Motion File",
                    $"Found {files.Length} motion files. Select one:",
                    files[0], "Cancel", files.Length > 1 ? files[1] : "");
                
                if (selected == 1) return; // Cancel
                if (selected == 2 && files.Length > 1) selectedFile = files[1];
            }
            
            // Load and export
            string path = System.IO.Path.Combine(Application.dataPath, "MotionData/JSON", selectedFile + ".json");
            var motionData = await serializer.LoadMotionFile(path);
            
            if (motionData != null)
            {
                var exporter = MotionExportManager.Instance;
                string exportPath = EditorUtility.SaveFilePanel(
                    "Export Motion Data",
                    Application.dataPath + "/MotionData/Exports",
                    selectedFile + "_export",
                    "json"
                );
                
                if (!string.IsNullOrEmpty(exportPath))
                {
                    var result = await exporter.ExportMotion(motionData, exportPath, null);
                    
                    if (result.success)
                    {
                        EditorUtility.DisplayDialog("Export Success",
                            $"Motion exported successfully!\n\n" +
                            $"File: {System.IO.Path.GetFileName(exportPath)}\n" +
                            $"Size: {result.fileSize / 1024f:F2} KB\n" +
                            $"Frames: {result.frameCount}",
                            "OK");
                    }
                }
            }
        }
        
        // ===== Validation Tools =====
        
        [MenuItem(MENU_ROOT + "Validation/Validate All Motion Files", false, 400)]
        public static void ValidateAllMotionFiles()
        {
            var serializer = JsonMotionSerializer.Instance;
            var files = serializer.GetAvailableJsonFiles();
            
            int validCount = 0;
            int invalidCount = 0;
            var errors = new System.Collections.Generic.List<string>();
            
            foreach (var file in files)
            {
                string path = System.IO.Path.Combine(Application.dataPath, "MotionData/JSON", file + ".json");
                
                try
                {
                    string json = System.IO.File.ReadAllText(path);
                    var data = serializer.DeserializeMotion(json);
                    
                    if (data != null && data.Validate())
                    {
                        validCount++;
                    }
                    else
                    {
                        invalidCount++;
                        errors.Add($"{file}: Validation failed");
                    }
                }
                catch (System.Exception e)
                {
                    invalidCount++;
                    errors.Add($"{file}: {e.Message}");
                }
            }
            
            string message = $"Validation Complete!\n\n" +
                           $"Valid files: {validCount}\n" +
                           $"Invalid files: {invalidCount}";
            
            if (errors.Count > 0)
            {
                message += "\n\nErrors:\n" + string.Join("\n", errors.GetRange(0, System.Math.Min(5, errors.Count)));
                if (errors.Count > 5)
                {
                    message += $"\n... and {errors.Count - 5} more";
                }
            }
            
            EditorUtility.DisplayDialog("Validation Results", message, "OK");
        }
        
        [MenuItem(MENU_ROOT + "Validation/Test IK/FK Conversion", false, 401)]
        public static void TestIKFKConversion()
        {
            var converter = IKFKConverter.Instance;
            
            // Test position
            var testIK = new SmartTeaching.MotionSystem.Core.IKData(
                new Vector3(0.5f, 0.3f, 0.2f),
                Quaternion.identity
            );
            
            Debug.Log("[Test] Starting IK/FK conversion test...");
            
            // IK → FK
            var fkData = converter.ConvertIKToFK(testIK);
            if (fkData != null)
            {
                Debug.Log($"[Test] IK→FK: {string.Join(", ", fkData.jointAngles)}");
                
                // FK → IK
                var reconvertedIK = converter.ConvertFKToIK(fkData);
                if (reconvertedIK != null)
                {
                    Debug.Log($"[Test] FK→IK: Pos({reconvertedIK.position.x:F3}, {reconvertedIK.position.y:F3}, {reconvertedIK.position.z:F3})");
                    
                    // Validate
                    bool valid = converter.ValidateConversion(testIK, 0.01f);
                    Debug.Log($"[Test] Validation: {(valid ? "PASSED" : "FAILED")}");
                }
            }
        }
        
        // ===== Settings =====
        
        [MenuItem(MENU_ROOT + "Settings/Motion System Settings", false, 500)]
        public static void OpenMotionSystemSettings()
        {
            var window = EditorWindow.GetWindow<MotionSystemSettingsWindow>("Motion System Settings");
            window.minSize = new Vector2(400, 500);
            window.Show();
        }
        
        [MenuItem(MENU_ROOT + "Settings/Clear All Caches", false, 501)]
        public static void ClearAllCaches()
        {
            if (EditorUtility.DisplayDialog("Clear Caches",
                "This will clear all cached data in the Motion System.\n\n" +
                "Continue?", "Yes", "Cancel"))
            {
                IKFKConverter.Instance.ClearCache();
                Debug.Log("[Motion System] All caches cleared!");
            }
        }
        
        // ===== Help =====
        
        [MenuItem(MENU_ROOT + "Help/Documentation", false, 600)]
        public static void OpenDocumentation()
        {
            Application.OpenURL("file://" + Application.dataPath + "/Documentation/MotionSystemRefactoring/README.md");
        }
        
        [MenuItem(MENU_ROOT + "Help/About", false, 601)]
        public static void ShowAbout()
        {
            EditorUtility.DisplayDialog("Motion System Refactoring",
                "Motion System Refactoring v2.0\n\n" +
                "Features:\n" +
                "• JSON-based motion data format\n" +
                "• IK coordinate system\n" +
                "• Motion export functionality\n" +
                "• Replay system\n\n" +
                "© 2025 Smart Teaching",
                "OK");
        }
    }
    
    /// <summary>
    /// IK Target Gizmo for visualization
    /// </summary>
    public class IKTargetGizmo : MonoBehaviour
    {
        void OnDrawGizmos()
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(transform.position, 0.05f);
            
            Gizmos.color = Color.red;
            Gizmos.DrawRay(transform.position, transform.right * 0.15f);
            
            Gizmos.color = Color.green;
            Gizmos.DrawRay(transform.position, transform.up * 0.15f);
            
            Gizmos.color = Color.blue;
            Gizmos.DrawRay(transform.position, transform.forward * 0.15f);
            
            #if UNITY_EDITOR
            Handles.Label(transform.position + Vector3.up * 0.2f, "IK Target");
            #endif
        }
        
        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0, 1, 0, 0.2f);
            Gizmos.DrawSphere(transform.position, 0.1f);
        }
    }
    
    // Placeholder window classes (implement as needed)
    public class YamlToJsonMigratorWindow : EditorWindow { }
    public class MotionExportWindow : EditorWindow { }
    public class MotionSystemSettingsWindow : EditorWindow { }
}
#endif