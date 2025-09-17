using UnityEngine;
using UnityEditor;
using System.Linq;

namespace SmartTeaching.Editor
{
    public class JointAngleTest : EditorWindow
    {
        private ArticulationBody[] jointBodies = new ArticulationBody[6];
        private float[] currentAngles = new float[6];
        private float[] targetAngles = new float[6];
        private float[] positionAngles = new float[6];
        
        [MenuItem("Tools/Joint Angle Test")]
        public static void ShowWindow()
        {
            GetWindow<JointAngleTest>("Joint Angle Test");
        }
        
        void OnGUI()
        {
            GUILayout.Label("Joint Angle Test Tool", EditorStyles.boldLabel);
            
            if (GUILayout.Button("Find Robot Joints"))
            {
                FindJoints();
            }
            
            if (GUILayout.Button("Read Current Angles"))
            {
                ReadAngles();
            }
            
            EditorGUILayout.Space();
            GUILayout.Label("Joint Angles:", EditorStyles.boldLabel);
            
            for (int i = 0; i < 6; i++)
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label($"Joint {i+1}:", GUILayout.Width(60));
                
                if (jointBodies[i] != null)
                {
                    GUILayout.Label($"Pos: {positionAngles[i]:F2}°", GUILayout.Width(100));
                    GUILayout.Label($"Target: {targetAngles[i]:F2}°", GUILayout.Width(100));
                }
                else
                {
                    GUILayout.Label("Not found");
                }
                
                EditorGUILayout.EndHorizontal();
            }
            
            // Auto-refresh in play mode
            if (Application.isPlaying)
            {
                Repaint();
                ReadAngles();
            }
        }
        
        void FindJoints()
        {
            // Find all ArticulationBodies
            var allBodies = GameObject.FindObjectsOfType<ArticulationBody>();
            Debug.Log($"Found {allBodies.Length} ArticulationBodies in scene");
            
            // Find link1 through link6
            for (int i = 1; i <= 6; i++)
            {
                string linkName = $"link{i}";
                var link = allBodies.FirstOrDefault(ab => ab.name.Equals(linkName, System.StringComparison.OrdinalIgnoreCase));
                
                if (link != null)
                {
                    jointBodies[i-1] = link;
                    Debug.Log($"Found {linkName}: {link.name}");
                }
                else
                {
                    Debug.LogWarning($"Could not find {linkName}");
                }
            }
        }
        
        void ReadAngles()
        {
            for (int i = 0; i < 6; i++)
            {
                if (jointBodies[i] != null)
                {
                    // Read jointPosition
                    if (jointBodies[i].jointPosition.dofCount > 0)
                    {
                        float radians = jointBodies[i].jointPosition[0];
                        positionAngles[i] = radians * Mathf.Rad2Deg;
                    }
                    
                    // Read xDrive.target
                    targetAngles[i] = jointBodies[i].xDrive.target;
                    
                    Debug.Log($"Joint {i+1}: Position={positionAngles[i]:F4}°, Target={targetAngles[i]:F4}°");
                }
            }
            
            // Log as single line
            string posStr = string.Join(", ", positionAngles.Select(a => a.ToString("F2")));
            Debug.Log($"[JointAngleTest] All positions: [{posStr}]");
        }
    }
}