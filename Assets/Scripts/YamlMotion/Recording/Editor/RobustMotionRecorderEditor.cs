using UnityEditor;
using UnityEngine;

namespace SmartTeaching.Motion.Yaml.Editor
{
    [CustomEditor(typeof(RobustMotionRecorder))]
    public class RobustMotionRecorderEditor : UnityEditor.Editor
    {
        private SerializedProperty useAngleCache;
        private SerializedProperty maxRetries;
        private SerializedProperty retryDelay;
        private SerializedProperty recordingInterval;
        private SerializedProperty blendRadiusThreshold;
        private SerializedProperty angleThreshold;
        private SerializedProperty recordFKCoordinates;
        private SerializedProperty useTransformOffsets;
        
        private RobustMotionRecorder recorder;
        
        void OnEnable()
        {
            recorder = (RobustMotionRecorder)target;
            
            // Find properties
            useAngleCache = serializedObject.FindProperty("useAngleCache");
            maxRetries = serializedObject.FindProperty("maxRetries");
            retryDelay = serializedObject.FindProperty("retryDelay");
            recordingInterval = serializedObject.FindProperty("recordingInterval");
            blendRadiusThreshold = serializedObject.FindProperty("blendRadiusThreshold");
            angleThreshold = serializedObject.FindProperty("angleThreshold");
            recordFKCoordinates = serializedObject.FindProperty("recordFKCoordinates");
            useTransformOffsets = serializedObject.FindProperty("useTransformOffsets");
        }
        
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            
            // Title
            EditorGUILayout.LabelField("Robust Motion Recorder", EditorStyles.boldLabel);
            EditorGUILayout.Space();
            
            // Recording Status
            GUI.color = recorder.isRecording ? Color.red : Color.green;
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Status:", GUILayout.Width(60));
            EditorGUILayout.LabelField(recorder.isRecording ? "RECORDING" : "IDLE", EditorStyles.boldLabel);
            EditorGUILayout.EndHorizontal();
            GUI.color = Color.white;
            
            if (recorder.isRecording)
            {
                EditorGUILayout.LabelField($"Recorded Waypoints: {recorder.recordedWaypointCount}");
            }
            
            EditorGUILayout.Space();
            
            // Recording Settings
            EditorGUILayout.LabelField("Recording Settings", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(recordingInterval, new GUIContent("Recording Interval (s)"));
            EditorGUILayout.PropertyField(blendRadiusThreshold, new GUIContent("Blend Radius"));
            EditorGUILayout.PropertyField(angleThreshold, new GUIContent("Angle Threshold (deg)"));
            
            EditorGUILayout.Space();
            
            // Recording Mode
            EditorGUILayout.LabelField("Recording Mode", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(recordFKCoordinates, new GUIContent("Record FK (Joint) Coordinates"));
            EditorGUILayout.PropertyField(useTransformOffsets, new GUIContent("Use Transform Offsets"));
            
            EditorGUILayout.Space();
            
            // Robust Recording Settings
            EditorGUILayout.LabelField("Robust Recording Settings", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(useAngleCache, new GUIContent("Use Angle Cache"));
            
            if (useAngleCache.boolValue)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.HelpBox("Enhanced caching with confidence scoring and expiry is active. " +
                    "Zero values will NOT be cached. Cache expires after 1 second.", MessageType.Info);
                EditorGUI.indentLevel--;
            }
            
            EditorGUILayout.PropertyField(maxRetries, new GUIContent("Max Retries"));
            EditorGUILayout.PropertyField(retryDelay, new GUIContent("Retry Delay (s)"));
            
            EditorGUILayout.Space();
            
            // Zero Value Prevention
            EditorGUILayout.LabelField("Zero Value Prevention", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "3-Layer Protection System:\n" +
                "1. Skip waypoints with 4+ zero joints\n" +
                "2. Enhanced cache with confidence scoring\n" +
                "3. Post-processing filter removes invalid waypoints",
                MessageType.Info);
            
            EditorGUILayout.Space();
            
            // Control Buttons
            if (Application.isPlaying)
            {
                EditorGUILayout.BeginHorizontal();
                
                GUI.enabled = !recorder.isRecording;
                if (GUILayout.Button("Start Recording", GUILayout.Height(30)))
                {
                    recorder.StartRecording();
                }
                
                GUI.enabled = recorder.isRecording;
                if (GUILayout.Button("Stop Recording", GUILayout.Height(30)))
                {
                    recorder.StopRecording();
                }
                
                GUI.enabled = true;
                EditorGUILayout.EndHorizontal();
                
                if (!recorder.isRecording && recorder.recordedWaypointCount > 0)
                {
                    EditorGUILayout.Space();
                    
                    if (GUILayout.Button("Save Recording as YAML", GUILayout.Height(25)))
                    {
                        SaveRecording();
                    }
                    
                    EditorGUILayout.HelpBox($"Ready to save {recorder.recordedWaypointCount} waypoints. " +
                        "Invalid waypoints will be automatically filtered.", MessageType.Info);
                }
            }
            else
            {
                EditorGUILayout.HelpBox("Enter Play Mode to start recording.", MessageType.Warning);
            }
            
            serializedObject.ApplyModifiedProperties();
        }
        
        private async void SaveRecording()
        {
            string timestamp = System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string fileName = $"motion_{timestamp}.yaml";
            
            bool success = await recorder.SaveRecordingAsYaml(fileName);
            
            if (success)
            {
                EditorUtility.DisplayDialog("Success", 
                    $"Motion saved successfully as {fileName}\n" +
                    "Invalid waypoints have been filtered out.", 
                    "OK");
            }
            else
            {
                EditorUtility.DisplayDialog("Error", 
                    "Failed to save motion recording.", 
                    "OK");
            }
        }
    }
}