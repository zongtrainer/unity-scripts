using UnityEngine;
using UnityEditor;
using System.Reflection;
using System;

namespace SmartTeaching.Editor
{
    /// <summary>
    /// Unity MCP 연결 관리자
    /// Unity Editor와 VS Code 간의 MCP 연결을 관리합니다.
    /// </summary>
    public class MCPConnectionManager : EditorWindow
    {
        private static bool isConnected = false;
        private static int currentPort = 0;
        private static string connectionStatus = "Not Connected";
        
        [MenuItem("Smart Teaching/MCP/Connection Manager")]
        public static void ShowWindow()
        {
            var window = GetWindow<MCPConnectionManager>("MCP Connection Manager");
            window.minSize = new Vector2(400, 300);
            window.Show();
        }
        
        [MenuItem("Smart Teaching/MCP/Auto Connect")]
        public static void AutoConnect()
        {
            try
            {
                // MCPForUnityBridge 타입 찾기
                var mcpBridgeType = GetMCPBridgeType();
                if (mcpBridgeType == null)
                {
                    Debug.LogError("MCP Bridge not found. Please ensure Unity MCP package is installed.");
                    return;
                }
                
                // StartAutoConnect 메서드 호출
                var startAutoConnectMethod = mcpBridgeType.GetMethod("StartAutoConnect", 
                    BindingFlags.Public | BindingFlags.Static);
                    
                if (startAutoConnectMethod != null)
                {
                    startAutoConnectMethod.Invoke(null, null);
                    Debug.Log("MCP Auto Connect initiated successfully!");
                    UpdateConnectionStatus();
                }
                else
                {
                    Debug.LogError("StartAutoConnect method not found in MCP Bridge.");
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to auto connect MCP: {e.Message}");
            }
        }
        
        [MenuItem("Smart Teaching/MCP/Start Server")]
        public static void StartMCPServer()
        {
            try
            {
                var mcpBridgeType = GetMCPBridgeType();
                if (mcpBridgeType == null)
                {
                    Debug.LogError("MCP Bridge not found. Please ensure Unity MCP package is installed.");
                    return;
                }
                
                // Start 메서드 호출
                var startMethod = mcpBridgeType.GetMethod("Start", 
                    BindingFlags.Public | BindingFlags.Static);
                    
                if (startMethod != null)
                {
                    startMethod.Invoke(null, null);
                    Debug.Log("MCP Server started successfully!");
                    UpdateConnectionStatus();
                }
                else
                {
                    Debug.LogError("Start method not found in MCP Bridge.");
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to start MCP server: {e.Message}");
            }
        }
        
        [MenuItem("Smart Teaching/MCP/Stop Server")]
        public static void StopMCPServer()
        {
            try
            {
                var mcpBridgeType = GetMCPBridgeType();
                if (mcpBridgeType == null)
                {
                    Debug.LogError("MCP Bridge not found.");
                    return;
                }
                
                // Stop 메서드 호출
                var stopMethod = mcpBridgeType.GetMethod("Stop", 
                    BindingFlags.Public | BindingFlags.Static);
                    
                if (stopMethod != null)
                {
                    stopMethod.Invoke(null, null);
                    Debug.Log("MCP Server stopped.");
                    UpdateConnectionStatus();
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to stop MCP server: {e.Message}");
            }
        }
        
        [MenuItem("Smart Teaching/MCP/Check Connection Status")]
        public static void CheckConnectionStatus()
        {
            UpdateConnectionStatus();
            Debug.Log($"MCP Connection Status: {connectionStatus}");
            if (isConnected)
            {
                Debug.Log($"Connected on port: {currentPort}");
            }
        }
        
        private static void UpdateConnectionStatus()
        {
            try
            {
                var mcpBridgeType = GetMCPBridgeType();
                if (mcpBridgeType == null)
                {
                    connectionStatus = "MCP Bridge not found";
                    isConnected = false;
                    return;
                }
                
                // IsRunning 프로퍼티 확인
                var isRunningProp = mcpBridgeType.GetProperty("IsRunning", 
                    BindingFlags.Public | BindingFlags.Static);
                    
                if (isRunningProp != null)
                {
                    isConnected = (bool)isRunningProp.GetValue(null);
                }
                
                // GetCurrentPort 메서드 호출
                var getPortMethod = mcpBridgeType.GetMethod("GetCurrentPort", 
                    BindingFlags.Public | BindingFlags.Static);
                    
                if (getPortMethod != null)
                {
                    currentPort = (int)getPortMethod.Invoke(null, null);
                }
                
                if (isConnected)
                {
                    connectionStatus = $"Connected (Port: {currentPort})";
                }
                else
                {
                    connectionStatus = "Disconnected";
                }
            }
            catch (Exception e)
            {
                connectionStatus = $"Error: {e.Message}";
                isConnected = false;
            }
        }
        
        private static System.Type GetMCPBridgeType()
        {
            // MCPForUnityBridge 타입을 리플렉션으로 찾기
            foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies())
            {
                var type = assembly.GetType("MCPForUnity.Editor.MCPForUnityBridge");
                if (type != null)
                {
                    return type;
                }
            }
            return null;
        }
        
        private void OnGUI()
        {
            EditorGUILayout.Space(10);
            
            // 타이틀
            GUILayout.Label("Unity MCP Connection Manager", EditorStyles.boldLabel);
            
            EditorGUILayout.Space(10);
            
            // 연결 상태 표시
            UpdateConnectionStatus();
            
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("Status:", connectionStatus);
            
            if (isConnected)
            {
                EditorGUILayout.LabelField("Port:", currentPort.ToString());
                GUI.color = Color.green;
                EditorGUILayout.LabelField("● Connected", EditorStyles.boldLabel);
                GUI.color = Color.white;
            }
            else
            {
                GUI.color = Color.red;
                EditorGUILayout.LabelField("● Disconnected", EditorStyles.boldLabel);
                GUI.color = Color.white;
            }
            EditorGUILayout.EndVertical();
            
            EditorGUILayout.Space(10);
            
            // 컨트롤 버튼
            EditorGUILayout.BeginHorizontal();
            
            if (GUILayout.Button("Auto Connect", GUILayout.Height(30)))
            {
                AutoConnect();
            }
            
            if (GUILayout.Button("Refresh Status", GUILayout.Height(30)))
            {
                UpdateConnectionStatus();
                Repaint();
            }
            
            EditorGUILayout.EndHorizontal();
            
            EditorGUILayout.Space(5);
            
            EditorGUILayout.BeginHorizontal();
            
            GUI.enabled = !isConnected;
            if (GUILayout.Button("Start Server", GUILayout.Height(30)))
            {
                StartMCPServer();
                Repaint();
            }
            
            GUI.enabled = isConnected;
            if (GUILayout.Button("Stop Server", GUILayout.Height(30)))
            {
                StopMCPServer();
                Repaint();
            }
            
            GUI.enabled = true;
            EditorGUILayout.EndHorizontal();
            
            EditorGUILayout.Space(10);
            
            // 도움말
            EditorGUILayout.HelpBox(
                "Unity MCP Bridge를 사용하여 Unity Editor와 VS Code를 연결합니다.\n" +
                "1. 'Auto Connect'를 클릭하여 자동 연결\n" +
                "2. VS Code에서 Unity 프로젝트 작업 가능\n" +
                "3. 연결이 끊어지면 'Start Server'로 재시작",
                MessageType.Info);
            
            EditorGUILayout.Space(10);
            
            // VS Code 설정 확인
            if (GUILayout.Button("Open VS Code Settings"))
            {
                OpenVSCodeSettings();
            }
        }
        
        private void OpenVSCodeSettings()
        {
            var userProfile = Environment.GetEnvironmentVariable("USERPROFILE");
            var vsCodeSettingsPath = System.IO.Path.Combine(userProfile, ".vscode", "claude", "settings", "mcp.json");
            
            if (System.IO.File.Exists(vsCodeSettingsPath))
            {
                EditorUtility.RevealInFinder(vsCodeSettingsPath);
                Debug.Log($"VS Code MCP settings location: {vsCodeSettingsPath}");
            }
            else
            {
                Debug.LogWarning($"VS Code MCP settings not found at: {vsCodeSettingsPath}");
            }
        }
        
        // 에디터 시작 시 자동 연결 시도
        [InitializeOnLoadMethod]
        private static void InitializeOnLoad()
        {
            EditorApplication.delayCall += () =>
            {
                // Unity 에디터가 완전히 로드된 후 자동 연결 시도
                if (!isConnected)
                {
                    Debug.Log("Attempting MCP auto-connect on Unity startup...");
                    AutoConnect();
                }
            };
        }
    }
}