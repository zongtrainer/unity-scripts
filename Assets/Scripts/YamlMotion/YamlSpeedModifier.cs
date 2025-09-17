using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace SmartTeaching.Motion.Yaml
{
    /// <summary>
    /// Utility to modify speed parameters in existing YAML motion files
    /// </summary>
    public class YamlSpeedModifier : MonoBehaviour
    {
        [Header("Speed Modification Settings")]
        [Tooltip("Target speed for waypoints")]
        [Range(10f, 2000f)]
        public float targetWaypointSpeed = 800f;
        
        [Tooltip("Target joint speed (deg/s)")]
        [Range(10f, 1000f)]
        public float targetJointSpeedDegS = 400f;
        
        [Tooltip("Target joint acceleration (deg/s²)")]
        [Range(20f, 5000f)]
        public float targetJointAccelDegS2 = 1600f;
        
        [Tooltip("Final waypoint speed for stopping")]
        [Range(5f, 200f)]
        public float finalWaypointSpeed = 100f;
        
        [Tooltip("Penultimate waypoint speed for deceleration")]
        [Range(10f, 400f)]
        public float penultimateWaypointSpeed = 300f;
        
        [Header("File Selection")]
        public string inputFilePath = "motion_20250828_200021.yaml";
        public string outputFilePath = "motion_20250828_200021_fast.yaml";
        
        [Header("Options")]
        public bool createBackup = true;
        public bool preserveOriginalStructure = true;
        
        /// <summary>
        /// Modify speed in YAML file using direct text replacement
        /// </summary>
        [ContextMenu("Modify YAML File Speed")]
        public void ModifyYamlFileSpeed()
        {
            try
            {
                string fullInputPath = GetFullPath(inputFilePath);
                
                if (!File.Exists(fullInputPath))
                {
                    Debug.LogError($"[YamlSpeedModifier] File not found: {fullInputPath}");
                    Debug.LogError($"[YamlSpeedModifier] Searched in the following locations:");
                    string[] searchPaths = GetSearchPaths(inputFilePath);
                    foreach (var path in searchPaths)
                    {
                        Debug.LogError($"  - {path}");
                    }
                    return;
                }
                
                Debug.Log($"[YamlSpeedModifier] Modifying speeds in: {fullInputPath}");
                
                // Create backup if requested
                if (createBackup)
                {
                    string backupPath = fullInputPath.Replace(".yaml", "_backup.yaml");
                    File.Copy(fullInputPath, backupPath, true);
                    Debug.Log($"[YamlSpeedModifier] Backup created: {backupPath}");
                }
                
                // Read file content
                string yamlContent = File.ReadAllText(fullInputPath);
                
                // Modify the content
                string modifiedContent = ModifyYamlContent(yamlContent);
                
                // Save to output file
                string fullOutputPath = GetFullPath(outputFilePath);
                
                // Ensure directory exists
                string outputDir = Path.GetDirectoryName(fullOutputPath);
                if (!Directory.Exists(outputDir))
                {
                    Directory.CreateDirectory(outputDir);
                    Debug.Log($"[YamlSpeedModifier] Created directory: {outputDir}");
                }
                
                // Write the file
                File.WriteAllText(fullOutputPath, modifiedContent);
                
                // Verify the file was written
                if (File.Exists(fullOutputPath))
                {
                    Debug.Log($"[YamlSpeedModifier] ✅ Modified file saved successfully to: {fullOutputPath}");
                    Debug.Log($"[YamlSpeedModifier] File size: {new FileInfo(fullOutputPath).Length} bytes");
                    Debug.Log($"[YamlSpeedModifier] Speed changes applied:");
                    Debug.Log($"  - Waypoint speed: 40 → {targetWaypointSpeed}");
                    Debug.Log($"  - Joint speed: 20 → {targetJointSpeedDegS}");
                    Debug.Log($"  - Joint acceleration: 40 → {targetJointAccelDegS2}");
                    
                    // Force Unity to refresh
                    #if UNITY_EDITOR
                    UnityEditor.AssetDatabase.Refresh();
                    #endif
                }
                else
                {
                    Debug.LogError($"[YamlSpeedModifier] ❌ Failed to save file to: {fullOutputPath}");
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[YamlSpeedModifier] Error modifying YAML file: {e.Message}");
                Debug.LogError($"[YamlSpeedModifier] Stack trace: {e.StackTrace}");
            }
        }
        
        /// <summary>
        /// Modify YAML content with new speed values
        /// </summary>
        private string ModifyYamlContent(string content)
        {
            // Modify global parameters
            content = Regex.Replace(content, 
                @"joint_speed_deg_s:\s*\d+\.?\d*", 
                $"joint_speed_deg_s: {targetJointSpeedDegS}");
            
            content = Regex.Replace(content, 
                @"joint_accel_deg_s2:\s*\d+\.?\d*", 
                $"joint_accel_deg_s2: {targetJointAccelDegS2}");
            
            // Count waypoints to identify last ones
            var waypointMatches = Regex.Matches(content, @"- id:\s*(\d+)");
            int totalWaypoints = waypointMatches.Count;
            
            if (totalWaypoints > 0)
            {
                // Get last waypoint IDs
                int lastId = totalWaypoints - 1;
                int penultimateId = totalWaypoints - 2;
                
                // Split content into lines for processing
                string[] lines = content.Split('\n');
                List<string> modifiedLines = new List<string>();
                
                int currentWaypointId = -1;
                bool inWaypoint = false;
                
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    
                    // Check if we're entering a waypoint
                    var idMatch = Regex.Match(line, @"^\s*- id:\s*(\d+)");
                    if (idMatch.Success)
                    {
                        currentWaypointId = int.Parse(idMatch.Groups[1].Value);
                        inWaypoint = true;
                    }
                    
                    // Modify speed based on waypoint position
                    if (inWaypoint && line.Contains("speed:"))
                    {
                        if (currentWaypointId == lastId)
                        {
                            // Last waypoint - slow speed for stopping
                            line = Regex.Replace(line, @"speed:\s*\d+\.?\d*", $"speed: {finalWaypointSpeed}");
                        }
                        else if (currentWaypointId == penultimateId)
                        {
                            // Second to last - deceleration speed
                            line = Regex.Replace(line, @"speed:\s*\d+\.?\d*", $"speed: {penultimateWaypointSpeed}");
                        }
                        else
                        {
                            // Normal waypoints - target speed
                            line = Regex.Replace(line, @"speed:\s*\d+\.?\d*", $"speed: {targetWaypointSpeed}");
                        }
                    }
                    
                    // Check if we're leaving a waypoint
                    if (inWaypoint && (line.TrimStart().StartsWith("- id:") || !line.TrimStart().StartsWith(" ")))
                    {
                        if (!line.TrimStart().StartsWith("- id:"))
                            inWaypoint = false;
                    }
                    
                    modifiedLines.Add(line);
                }
                
                content = string.Join("\n", modifiedLines);
            }
            else
            {
                // Fallback: Simple replacement if waypoint structure is different
                content = Regex.Replace(content, @"speed:\s*40\.?\d*", $"speed: {targetWaypointSpeed}");
                content = Regex.Replace(content, @"speed:\s*15\.?\d*", $"speed: {penultimateWaypointSpeed}");
                content = Regex.Replace(content, @"speed:\s*10\.?\d*", $"speed: {finalWaypointSpeed}");
            }
            
            return content;
        }
        
        /// <summary>
        /// Get search paths for a file
        /// </summary>
        private string[] GetSearchPaths(string fileName)
        {
            return new string[]
            {
                Path.Combine(Application.dataPath, "yamlmotion", "recorded", fileName),
                Path.Combine(Application.dataPath, "yamlmotion", fileName),
                Path.Combine(Application.dataPath, "StreamingAssets", "yamlmotion", fileName),
                Path.Combine(Application.dataPath, fileName),
                Path.Combine(Application.persistentDataPath, "yamlmotion", fileName),
                Path.Combine(Application.persistentDataPath, fileName)
            };
        }
        
        /// <summary>
        /// Get full path for a file
        /// </summary>
        private string GetFullPath(string fileName)
        {
            // Check if it's already a full path
            if (Path.IsPathRooted(fileName))
            {
                Debug.Log($"[YamlSpeedModifier] Using absolute path: {fileName}");
                return fileName;
            }
            
            // Try different locations
            string[] searchPaths = GetSearchPaths(fileName);
            
            foreach (var path in searchPaths)
            {
                if (File.Exists(path))
                {
                    Debug.Log($"[YamlSpeedModifier] Found file at: {path}");
                    return path;
                }
            }
            
            // Default to recorded folder - ensure it exists
            string defaultPath = Path.Combine(Application.dataPath, "yamlmotion", "recorded", fileName);
            string defaultDir = Path.GetDirectoryName(defaultPath);
            
            if (!Directory.Exists(defaultDir))
            {
                try
                {
                    Directory.CreateDirectory(defaultDir);
                    Debug.Log($"[YamlSpeedModifier] Created default directory: {defaultDir}");
                }
                catch (System.Exception e)
                {
                    Debug.LogError($"[YamlSpeedModifier] Failed to create directory {defaultDir}: {e.Message}");
                }
            }
            
            return defaultPath;
        }
        
        /// <summary>
        /// Batch process multiple files
        /// </summary>
        [ContextMenu("Batch Modify All YAML Files")]
        public void BatchModifyAllYamlFiles()
        {
            string recordedPath = Path.Combine(Application.dataPath, "yamlmotion", "recorded");
            
            if (!Directory.Exists(recordedPath))
            {
                Debug.LogWarning($"[YamlSpeedModifier] Directory not found: {recordedPath}");
                Debug.Log($"[YamlSpeedModifier] Creating directory: {recordedPath}");
                Directory.CreateDirectory(recordedPath);
            }
            
            string[] yamlFiles = Directory.GetFiles(recordedPath, "*.yaml");
            
            if (yamlFiles.Length == 0)
            {
                Debug.LogWarning($"[YamlSpeedModifier] No YAML files found in: {recordedPath}");
                return;
            }
            
            Debug.Log($"[YamlSpeedModifier] Found {yamlFiles.Length} YAML files to process");
            
            int processedCount = 0;
            foreach (var file in yamlFiles)
            {
                if (file.Contains("_fast") || file.Contains("_backup"))
                    continue; // Skip already processed or backup files
                
                string fileName = Path.GetFileName(file);
                string outputName = fileName.Replace(".yaml", "_fast.yaml");
                
                inputFilePath = fileName;
                outputFilePath = outputName;
                
                Debug.Log($"[YamlSpeedModifier] Processing file {processedCount + 1}: {fileName}");
                ModifyYamlFileSpeed();
                processedCount++;
            }
            
            Debug.Log($"[YamlSpeedModifier] Batch processing complete! Processed {processedCount} files.");
        }
        
        /// <summary>
        /// Quick preset applications
        /// </summary>
        [ContextMenu("Apply Production Speed Preset")]
        public void ApplyProductionSpeedPreset()
        {
            targetWaypointSpeed = 800f;
            targetJointSpeedDegS = 400f;
            targetJointAccelDegS2 = 1600f;
            finalWaypointSpeed = 100f;
            penultimateWaypointSpeed = 300f;
            Debug.Log("[YamlSpeedModifier] Production speed preset applied (800 deg/s)");
        }
        
        [ContextMenu("Apply Ultra Fast Preset")]
        public void ApplyUltraFastPreset()
        {
            targetWaypointSpeed = 1500f;
            targetJointSpeedDegS = 750f;
            targetJointAccelDegS2 = 3000f;
            finalWaypointSpeed = 200f;
            penultimateWaypointSpeed = 600f;
            Debug.Log("[YamlSpeedModifier] Ultra fast preset applied (1500 deg/s)");
        }
        
        [ContextMenu("Apply Safe Speed Preset")]
        public void ApplySafeSpeedPreset()
        {
            targetWaypointSpeed = 100f;
            targetJointSpeedDegS = 50f;
            targetJointAccelDegS2 = 200f;
            finalWaypointSpeed = 20f;
            penultimateWaypointSpeed = 50f;
            Debug.Log("[YamlSpeedModifier] Safe speed preset applied (100 deg/s)");
        }
    }
}