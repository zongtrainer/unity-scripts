#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SmartTeaching.Motion.Yaml
{
    public class YamlMotionEditorWindow : EditorWindow
    {
        private Vector2 scrollPosition;
        private string selectedFileName = "";
        private string newFileName = "new_motion";
        
        // Component references
        private MotionRecorder recorder;
        private MotionEditor editor;
        private YamlMotionSerializer serializer;
        private ROS2YamlBridge ros2Bridge;
        
        // UI State
        private bool isRecording = false;
        private string yamlPreview = "";
        private bool showYamlPreview = false;
        
        [MenuItem("Window/YAML Motion System")]
        public static void ShowWindow()
        {
            var window = GetWindow<YamlMotionEditorWindow>("YAML Motion System");
            window.minSize = new Vector2(400, 600);
        }
        
        void OnEnable()
        {
            FindComponents();
        }
        
        void FindComponents()
        {
            GameObject yamlManager = GameObject.Find("YamlMotionManager");
            if (yamlManager == null)
            {
                yamlManager = new GameObject("YamlMotionManager");
            }
            
            recorder = yamlManager.GetComponent<MotionRecorder>();
            if (recorder == null)
                recorder = yamlManager.AddComponent<MotionRecorder>();
                
            editor = yamlManager.GetComponent<MotionEditor>();
            if (editor == null)
                editor = yamlManager.AddComponent<MotionEditor>();
                
            serializer = yamlManager.GetComponent<YamlMotionSerializer>();
            if (serializer == null)
                serializer = yamlManager.AddComponent<YamlMotionSerializer>();
                
            ros2Bridge = yamlManager.GetComponent<ROS2YamlBridge>();
            if (ros2Bridge == null)
                ros2Bridge = yamlManager.AddComponent<ROS2YamlBridge>();
        }
        
        void OnGUI()
        {
            scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
            
            DrawHeader();
            EditorGUILayout.Space(10);
            
            DrawRecordingSection();
            EditorGUILayout.Space(10);
            
            DrawEditingSection();
            EditorGUILayout.Space(10);
            
            DrawROS2Section();
            EditorGUILayout.Space(10);
            
            DrawFileManagementSection();
            EditorGUILayout.Space(10);
            
            if (showYamlPreview)
            {
                DrawYamlPreviewSection();
            }
            
            EditorGUILayout.EndScrollView();
        }
        
        void DrawHeader()
        {
            EditorGUILayout.LabelField("YAML Motion System", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Record, edit, and export robot motions in YAML format", EditorStyles.miniLabel);
            EditorGUILayout.Space(5);
        }
        
        void DrawRecordingSection()
        {
            EditorGUILayout.LabelField("Motion Recording", EditorStyles.boldLabel);
            
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Recording Interval:", GUILayout.Width(120));
                if (recorder != null)
                    recorder.recordingInterval = EditorGUILayout.FloatField(recorder.recordingInterval);
            }
            
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Blend Radius:", GUILayout.Width(120));
                if (recorder != null)
                    recorder.blendRadiusThreshold = EditorGUILayout.FloatField(recorder.blendRadiusThreshold);
            }
            
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("TCP Transform:", GUILayout.Width(120));
                if (recorder != null)
                    recorder.tcpTransform = (Transform)EditorGUILayout.ObjectField(recorder.tcpTransform, typeof(Transform), true);
            }
            
            EditorGUILayout.Space(5);
            
            using (new EditorGUILayout.HorizontalScope())
            {
                GUI.enabled = !isRecording && recorder != null;
                if (GUILayout.Button("Start Recording", GUILayout.Height(30)))
                {
                    StartRecording();
                }
                
                GUI.enabled = isRecording && recorder != null;
                if (GUILayout.Button("Stop Recording", GUILayout.Height(30)))
                {
                    StopRecording();
                }
                GUI.enabled = true;
            }
            
            if (recorder != null && recorder.recordedWaypointCount > 0)
            {
                EditorGUILayout.LabelField($"Recorded Waypoints: {recorder.recordedWaypointCount}");
            }
        }
        
        void DrawEditingSection()
        {
            EditorGUILayout.LabelField("Motion Editor", EditorStyles.boldLabel);
            
            if (editor != null)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("Show Gizmos:", GUILayout.Width(120));
                    editor.showGizmos = EditorGUILayout.Toggle(editor.showGizmos);
                }
                
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("Path Color:", GUILayout.Width(120));
                    editor.pathColor = EditorGUILayout.ColorField(editor.pathColor);
                }
                
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("Waypoint Color:", GUILayout.Width(120));
                    editor.waypointColor = EditorGUILayout.ColorField(editor.waypointColor);
                }
                
                if (!string.IsNullOrEmpty(editor.loadedMotionName))
                {
                    EditorGUILayout.LabelField($"Loaded Motion: {editor.loadedMotionName}");
                    EditorGUILayout.LabelField($"Waypoints: {editor.waypoints.Count}");
                }
                
                EditorGUILayout.Space(5);
                
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Add Waypoint"))
                    {
                        Vector3 pos = Vector3.zero;
                        Vector3 rot = Vector3.zero;
                        
                        if (SceneView.lastActiveSceneView != null && SceneView.lastActiveSceneView.camera != null)
                        {
                            pos = SceneView.lastActiveSceneView.camera.transform.position;
                            rot = SceneView.lastActiveSceneView.camera.transform.rotation.eulerAngles;
                        }
                        
                        editor.AddWaypoint(pos, rot);
                    }
                    
                    GUI.enabled = editor.GetSelectedWaypoint() != null;
                    if (GUILayout.Button("Remove Selected"))
                    {
                        editor.RemoveWaypoint(editor.waypoints.IndexOf(editor.GetSelectedWaypoint()));
                    }
                    GUI.enabled = true;
                }
            }
        }
        
        void DrawROS2Section()
        {
            EditorGUILayout.LabelField("ROS2 Connection", EditorStyles.boldLabel);
            
            if (ros2Bridge != null)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("ROS URL:", GUILayout.Width(120));
                    ros2Bridge.rosConnectionUrl = EditorGUILayout.TextField(ros2Bridge.rosConnectionUrl);
                }
                
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("Motion Topic:", GUILayout.Width(120));
                    ros2Bridge.yamlMotionTopic = EditorGUILayout.TextField(ros2Bridge.yamlMotionTopic);
                }
                
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("Status:", GUILayout.Width(120));
                    EditorGUILayout.LabelField(ros2Bridge.connectionStatus);
                }
                
                EditorGUILayout.Space(5);
                
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (!ros2Bridge.isConnected)
                    {
                        if (GUILayout.Button("Connect to ROS2"))
                        {
                            ros2Bridge.ConnectToROS2();
                        }
                    }
                    else
                    {
                        if (GUILayout.Button("Disconnect"))
                        {
                            ros2Bridge.Disconnect();
                        }
                        
                        GUI.enabled = editor != null && editor.waypoints.Count > 0;
                        if (GUILayout.Button("Publish Motion"))
                        {
                            PublishCurrentMotion();
                        }
                        GUI.enabled = true;
                    }
                }
            }
        }
        
        void DrawFileManagementSection()
        {
            EditorGUILayout.LabelField("File Management", EditorStyles.boldLabel);
            
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("File Name:", GUILayout.Width(120));
                newFileName = EditorGUILayout.TextField(newFileName);
            }
            
            EditorGUILayout.Space(5);
            
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Save"))
                {
                    SaveMotion();
                }
                
                if (GUILayout.Button("Load"))
                {
                    LoadMotion();
                }
                
                if (GUILayout.Button("Toggle YAML Preview"))
                {
                    showYamlPreview = !showYamlPreview;
                    if (showYamlPreview)
                    {
                        UpdateYamlPreview();
                    }
                }
            }
        }
        
        void DrawYamlPreviewSection()
        {
            EditorGUILayout.LabelField("YAML Preview", EditorStyles.boldLabel);
            
            using (var scrollView = new EditorGUILayout.ScrollViewScope(Vector2.zero, GUILayout.Height(200)))
            {
                EditorGUILayout.TextArea(yamlPreview, GUILayout.ExpandHeight(true));
            }
            
            if (GUILayout.Button("Update Preview"))
            {
                UpdateYamlPreview();
            }
        }
        
        void StartRecording()
        {
            if (recorder != null)
            {
                recorder.StartRecording();
                isRecording = true;
            }
        }
        
        void StopRecording()
        {
            if (recorder != null)
            {
                recorder.StopRecording();
                isRecording = false;
                
                // Convert to YAML and load into editor
                var yamlData = recorder.ConvertToYaml(newFileName);
                if (editor != null && yamlData != null && yamlData.Motions.Count > 0)
                {
                    editor.currentMotionData = yamlData;
                    editor.waypoints = new List<Waypoint>(yamlData.Motions[0].Waypoints);
                    editor.loadedMotionName = yamlData.Motions[0].Name;
                }
            }
        }
        
        async void SaveMotion()
        {
            if (editor != null)
            {
                bool success = await editor.SaveMotion(newFileName);
                if (success)
                {
                    EditorUtility.DisplayDialog("Success", $"Motion saved as {newFileName}.yaml", "OK");
                }
                else
                {
                    EditorUtility.DisplayDialog("Error", "Failed to save motion", "OK");
                }
            }
        }
        
        void LoadMotion()
        {
            string path = EditorUtility.OpenFilePanel("Load YAML Motion", Application.dataPath + "/yamlmotion", "yaml");
            if (!string.IsNullOrEmpty(path))
            {
                string fileName = System.IO.Path.GetFileName(path);
                if (editor != null)
                {
                    editor.LoadMotionFromYaml(fileName);
                }
            }
        }
        
        void PublishCurrentMotion()
        {
            if (editor != null && ros2Bridge != null)
            {
                string yaml = editor.GetYamlPreview();
                if (!string.IsNullOrEmpty(yaml))
                {
                    ros2Bridge.PublishYamlMotion(yaml);
                }
            }
        }
        
        void UpdateYamlPreview()
        {
            if (editor != null)
            {
                yamlPreview = editor.GetYamlPreview();
            }
        }
    }
}
#endif