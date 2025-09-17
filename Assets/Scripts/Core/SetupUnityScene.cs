using UnityEngine;
using UnityEditor;
using SmartTeaching.Communication;
using SmartTeaching.Core;
using SmartTeaching.Visualization;
using SmartTeaching.UI;

public class SetupUnityScene : EditorWindow
{
    [MenuItem("Tools/Setup Robot Control Scene")]
    public static void SetupScene()
    {
        // Create main system object
        GameObject ros2System = new GameObject("ROS2System");
        
        // Add core components
        ros2System.AddComponent<SmartTeaching.Communication.ROS2Bridge>();
        ros2System.AddComponent<SmartTeaching.Core.PointCloudManager>();
        ros2System.AddComponent<SmartTeaching.Visualization.PointCloudRenderer>();
        ros2System.AddComponent<SmartTeaching.Core.RobotControlManager>();
        ros2System.AddComponent<SmartTeaching.Communication.UnityMainThreadDispatcher>();
        
        // Create UI Canvas
        GameObject canvas = new GameObject("UICanvas");
        Canvas canvasComp = canvas.AddComponent<Canvas>();
        canvasComp.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.AddComponent<UnityEngine.UI.CanvasScaler>();
        canvas.AddComponent<UnityEngine.UI.GraphicRaycaster>();
        
        // Add UI Manager
        canvas.AddComponent<SmartTeaching.UI.UIManager>();
        
        // Create Camera if needed
        if (Camera.main == null)
        {
            GameObject camera = new GameObject("Main Camera");
            camera.AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(0, 2, -5);
            camera.transform.LookAt(Vector3.zero);
        }
        
        // Create lighting
        GameObject light = new GameObject("Directional Light");
        Light lightComp = light.AddComponent<Light>();
        lightComp.type = LightType.Directional;
        lightComp.transform.rotation = Quaternion.Euler(45f, -30f, 0);
        
        Debug.Log("Scene setup complete!");
    }
}
