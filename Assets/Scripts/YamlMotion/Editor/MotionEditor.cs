using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace SmartTeaching.Motion.Yaml
{
    public class MotionEditor : MonoBehaviour
    {
        [Header("Editor Settings")]
        public bool showGizmos = true;
        public Color pathColor = Color.cyan;
        public Color waypointColor = Color.yellow;
        public float waypointSize = 0.02f;
        
        [Header("Current Motion")]
        public string loadedMotionName = "";
        public List<Waypoint> waypoints = new List<Waypoint>();
        
        public YamlMotionData currentMotionData;
        private int selectedWaypointIndex = -1;
        private bool isDirty = false;
        
        private YamlMotionSerializer serializer;
        private YamlPresetAdapter adapter;
        
        void Start()
        {
            serializer = GetComponent<YamlMotionSerializer>();
            if (serializer == null)
                serializer = gameObject.AddComponent<YamlMotionSerializer>();
                
            adapter = GetComponent<YamlPresetAdapter>();
            if (adapter == null)
                adapter = gameObject.AddComponent<YamlPresetAdapter>();
        }
        
        public async Task LoadMotionFromYaml(string fileName)
        {
            var data = await serializer.LoadYamlFileAsync(fileName);
            
            if (data != null && data.Motions != null && data.Motions.Count > 0)
            {
                currentMotionData = data;
                var motion = data.Motions[0];
                loadedMotionName = motion.Name;
                waypoints = new List<Waypoint>(motion.Waypoints);
                
                Debug.Log($"[MotionEditor] Loaded motion: {loadedMotionName} with {waypoints.Count} waypoints");
            }
        }
        
        public void LoadMotionFromPreset(MotionPreset preset)
        {
            var yamlData = adapter.ConvertPresetToYaml(preset);
            
            if (yamlData != null && yamlData.Motions != null && yamlData.Motions.Count > 0)
            {
                currentMotionData = yamlData;
                var motion = yamlData.Motions[0];
                loadedMotionName = motion.Name;
                waypoints = new List<Waypoint>(motion.Waypoints);
                
                Debug.Log($"[MotionEditor] Loaded preset: {loadedMotionName} as YAML");
            }
        }
        
        public void AddWaypoint(Vector3 position, Vector3 rotation)
        {
            var newWaypoint = new Waypoint
            {
                Id = waypoints.Count,
                Type = "cartesian"
            };
            
            newWaypoint.SetPositionFromMeters(position);
            newWaypoint.SetRotation(Quaternion.Euler(rotation));
            newWaypoint.Speed = 40.0f;
            newWaypoint.BlendRadius = 10.0f;
            
            waypoints.Add(newWaypoint);
            isDirty = true;
        }
        
        public void AddWaypointWithJointAngles(float[] jointAngles)
        {
            var newWaypoint = new Waypoint
            {
                Id = waypoints.Count,
                Type = "joint"
            };
            
            newWaypoint.SetJointAngles(jointAngles);
            newWaypoint.Speed = 40.0f;
            newWaypoint.BlendRadius = 10.0f;
            
            waypoints.Add(newWaypoint);
            isDirty = true;
        }
        
        public void RemoveWaypoint(int index)
        {
            if (index >= 0 && index < waypoints.Count)
            {
                waypoints.RemoveAt(index);
                
                // Re-index waypoints
                for (int i = 0; i < waypoints.Count; i++)
                {
                    waypoints[i].Id = i;
                }
                
                isDirty = true;
            }
        }
        
        public void UpdateWaypoint(int index, Waypoint updatedWaypoint)
        {
            if (index >= 0 && index < waypoints.Count)
            {
                waypoints[index] = updatedWaypoint;
                isDirty = true;
            }
        }
        
        public async Task<bool> SaveMotion(string fileName)
        {
            if (currentMotionData == null)
            {
                currentMotionData = new YamlMotionData();
            }
            
            if (currentMotionData.Motions.Count == 0)
            {
                currentMotionData.Motions.Add(new MotionDefinition
                {
                    Name = loadedMotionName,
                    MotionType = "pb_add_path",
                    ExecutionMode = "pb_add",
                    CoordinateFrame = "robot_base_frame",
                    Parameters = new MotionParameters()
                });
            }
            
            currentMotionData.Motions[0].Waypoints = waypoints;
            
            // 편집된 모션은 edited 폴더에 저장
            bool success = await serializer.SaveYamlFileAsync(currentMotionData, fileName, SaveContext.Edited);
            if (success)
            {
                isDirty = false;
                Debug.Log($"[MotionEditor] Saved motion to edited folder: {fileName}");
            }
            
            return success;
        }
        
        public string GetYamlPreview()
        {
            if (currentMotionData == null) return "";
            
            if (currentMotionData.Motions.Count > 0)
                currentMotionData.Motions[0].Waypoints = waypoints;
                
            return serializer.SerializeToYaml(currentMotionData);
        }
        
        public void SelectWaypoint(int index)
        {
            if (index >= 0 && index < waypoints.Count)
            {
                selectedWaypointIndex = index;
            }
            else
            {
                selectedWaypointIndex = -1;
            }
        }
        
        public Waypoint GetSelectedWaypoint()
        {
            if (selectedWaypointIndex >= 0 && selectedWaypointIndex < waypoints.Count)
            {
                return waypoints[selectedWaypointIndex];
            }
            return null;
        }
        
        public bool HasUnsavedChanges()
        {
            return isDirty;
        }
        
        void OnDrawGizmos()
        {
            if (!showGizmos || waypoints == null || waypoints.Count == 0)
                return;
            
            // Draw waypoints
            Gizmos.color = waypointColor;
            foreach (var wp in waypoints)
            {
                Vector3 pos = Vector3.zero;
                string label = $"WP{wp.Id}";
                
                if (wp.Type == "joint")
                {
                    // For FK waypoints, draw at a fixed position or skip visualization
                    // Since we can't easily convert FK to position without forward kinematics
                    label += " [FK]";
                    
                    // If we have a pose saved for visualization, use it
                    if (wp.Pose != null && wp.Pose.Position != null)
                    {
                        pos = wp.GetPositionInMeters();
                    }
                    else
                    {
                        continue; // Skip visualization if no position available
                    }
                }
                else
                {
                    // For IK waypoints, use cartesian position
                    pos = wp.GetPositionInMeters();
                    label += " [IK]";
                }
                
                Gizmos.DrawWireSphere(pos, waypointSize);
                
                // Draw waypoint ID with type
                #if UNITY_EDITOR
                UnityEditor.Handles.Label(pos + Vector3.up * 0.05f, label);
                #endif
            }
            
            // Draw path
            if (waypoints.Count > 1)
            {
                Gizmos.color = pathColor;
                for (int i = 0; i < waypoints.Count - 1; i++)
                {
                    Vector3 start = waypoints[i].GetPositionInMeters();
                    Vector3 end = waypoints[i + 1].GetPositionInMeters();
                    
                    Gizmos.DrawLine(start, end);
                    
                    // Draw blend radius
                    if (waypoints[i].BlendRadius > 0)
                    {
                        Gizmos.color = new Color(pathColor.r, pathColor.g, pathColor.b, 0.3f);
                        Gizmos.DrawWireSphere(start, waypoints[i].BlendRadius / 1000f);
                        Gizmos.color = pathColor;
                    }
                }
            }
            
            // Highlight selected waypoint
            if (selectedWaypointIndex >= 0 && selectedWaypointIndex < waypoints.Count)
            {
                var selected = waypoints[selectedWaypointIndex];
                Vector3 selectedPos = selected.GetPositionInMeters();
                
                Gizmos.color = Color.red;
                Gizmos.DrawWireSphere(selectedPos, waypointSize * 1.5f);
            }
        }
    }
}