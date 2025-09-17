#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using System.Collections.Generic;

namespace SmartTeaching.Editor
{
    public class PackageInstaller : EditorWindow
    {
        private static AddRequest yamlDotNetRequest;
        private static AddRequest rosSharpRequest;
        private static ListRequest listRequest;
        
        [MenuItem("Tools/Install Required Packages")]
        public static void ShowWindow()
        {
            var window = GetWindow<PackageInstaller>("Package Installer");
            window.minSize = new Vector2(400, 200);
        }
        
        void OnEnable()
        {
            CheckInstalledPackages();
        }
        
        void CheckInstalledPackages()
        {
            listRequest = Client.List();
            EditorApplication.update += CheckListProgress;
        }
        
        void CheckListProgress()
        {
            if (listRequest.IsCompleted)
            {
                EditorApplication.update -= CheckListProgress;
                
                if (listRequest.Status == StatusCode.Success)
                {
                    bool hasYamlDotNet = false;
                    bool hasRosSharp = false;
                    
                    foreach (var package in listRequest.Result)
                    {
                        if (package.name.Contains("yamldotnet"))
                            hasYamlDotNet = true;
                        if (package.name.Contains("ros-sharp") || package.name.Contains("rossharp"))
                            hasRosSharp = true;
                    }
                    
                    if (!hasYamlDotNet)
                    {
                        Debug.LogWarning("YamlDotNet is not installed. Please install it manually from NuGet or Asset Store.");
                    }
                    
                    if (!hasRosSharp)
                    {
                        Debug.LogWarning("RosSharp is not installed. Please install it manually from: https://github.com/siemens/ros-sharp");
                    }
                }
            }
        }
        
        void OnGUI()
        {
            EditorGUILayout.LabelField("Required Package Installation", EditorStyles.boldLabel);
            EditorGUILayout.Space(10);
            
            EditorGUILayout.HelpBox("The following packages are required for the YAML Motion System:", MessageType.Info);
            EditorGUILayout.Space(10);
            
            // YamlDotNet
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("1. YamlDotNet", GUILayout.Width(150));
                if (GUILayout.Button("Install from Asset Store", GUILayout.Width(200)))
                {
                    Application.OpenURL("https://assetstore.unity.com/packages/tools/integration/yamldotnet-for-unity-36292");
                }
            }
            
            EditorGUILayout.HelpBox("Alternative: Install via NuGet for Unity", MessageType.Info);
            
            EditorGUILayout.Space(10);
            
            // RosSharp
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("2. RosSharp", GUILayout.Width(150));
                if (GUILayout.Button("Download from GitHub", GUILayout.Width(200)))
                {
                    Application.OpenURL("https://github.com/siemens/ros-sharp/releases");
                }
            }
            
            EditorGUILayout.Space(20);
            
            // Manual installation instructions
            EditorGUILayout.LabelField("Manual Installation Instructions:", EditorStyles.boldLabel);
            EditorGUILayout.TextArea(
                "YamlDotNet:\n" +
                "1. Open Package Manager (Window > Package Manager)\n" +
                "2. Click '+' and select 'Add package from git URL'\n" +
                "3. Or download from Asset Store\n\n" +
                "RosSharp:\n" +
                "1. Download the latest release from GitHub\n" +
                "2. Import the .unitypackage file\n" +
                "3. Or clone the repository into your Assets folder",
                GUILayout.Height(150)
            );
            
            EditorGUILayout.Space(10);
            
            if (GUILayout.Button("Create Stub Classes (Temporary Fix)", GUILayout.Height(30)))
            {
                CreateStubClasses();
            }
        }
        
        void CreateStubClasses()
        {
            // Create temporary stub classes to resolve compilation errors
            CreateYamlDotNetStubs();
            CreateRosSharpStubs();
            AssetDatabase.Refresh();
            Debug.Log("Stub classes created. Please install the actual packages for full functionality.");
        }
        
        void CreateYamlDotNetStubs()
        {
            string stubPath = "Assets/Scripts/Stubs/YamlDotNet/";
            System.IO.Directory.CreateDirectory(Application.dataPath + "/../" + stubPath);
            
            // Create YamlMember attribute stub
            string yamlMemberStub = @"
namespace YamlDotNet.Serialization
{
    public class YamlMemberAttribute : System.Attribute
    {
        public string Alias { get; set; }
        public YamlMemberAttribute() { }
        public YamlMemberAttribute(System.Type type) { }
    }
    
    public class YamlIgnoreAttribute : System.Attribute { }
    
    public interface ISerializer
    {
        string Serialize(object obj);
    }
    
    public interface IDeserializer
    {
        T Deserialize<T>(string input);
        object Deserialize(string input);
    }
    
    public class SerializerBuilder
    {
        public SerializerBuilder() { }
        public SerializerBuilder WithNamingConvention(INamingConvention convention) { return this; }
        public ISerializer Build() { return new DummySerializer(); }
    }
    
    public class DeserializerBuilder
    {
        public DeserializerBuilder() { }
        public DeserializerBuilder WithNamingConvention(INamingConvention convention) { return this; }
        public IDeserializer Build() { return new DummyDeserializer(); }
    }
    
    public interface INamingConvention { }
    
    internal class DummySerializer : ISerializer
    {
        public string Serialize(object obj) { return string.Empty; }
    }
    
    internal class DummyDeserializer : IDeserializer
    {
        public T Deserialize<T>(string input) { return default(T); }
        public object Deserialize(string input) { return null; }
    }
}

namespace YamlDotNet.Serialization.NamingConventions
{
    public class UnderscoredNamingConvention : YamlDotNet.Serialization.INamingConvention
    {
        public static readonly UnderscoredNamingConvention Instance = new UnderscoredNamingConvention();
    }
}";
            
            System.IO.File.WriteAllText(Application.dataPath + "/../" + stubPath + "YamlDotNetStubs.cs", yamlMemberStub);
        }
        
        void CreateRosSharpStubs()
        {
            string stubPath = "Assets/Scripts/Stubs/RosSharp/";
            System.IO.Directory.CreateDirectory(Application.dataPath + "/../" + stubPath);
            
            string rosSharpStub = @"
namespace RosSharp.RosBridgeClient
{
    public class RosSocket
    {
        public RosSocket(object protocol) { }
        public string Advertise<T>(string topic) { return string.Empty; }
        public string Subscribe<T>(string topic, System.Action<T> callback) { return string.Empty; }
        public void Publish(string id, object message) { }
        public void Unadvertise(string id) { }
        public void Unsubscribe(string id) { }
        public void Close() { }
    }
}

namespace RosSharp.RosBridgeClient.Protocols
{
    public class WebSocketNetProtocol
    {
        public WebSocketNetProtocol(string url) { }
    }
}

namespace RosSharp.RosBridgeClient.MessageTypes.Std
{
    public class String
    {
        public string data { get; set; }
    }
}";
            
            System.IO.File.WriteAllText(Application.dataPath + "/../" + stubPath + "RosSharpStubs.cs", rosSharpStub);
        }
    }
    
    [InitializeOnLoad]
    public static class PackageChecker
    {
        static PackageChecker()
        {
            EditorApplication.delayCall += () =>
            {
                CheckRequiredPackages();
            };
        }
        
        static void CheckRequiredPackages()
        {
            var listRequest = Client.List();
            
            while (!listRequest.IsCompleted)
            {
                System.Threading.Thread.Sleep(10);
            }
            
            if (listRequest.Status == StatusCode.Success)
            {
                bool hasYamlDotNet = false;
                bool hasRosSharp = false;
                
                foreach (var package in listRequest.Result)
                {
                    if (package.name.Contains("yamldotnet"))
                        hasYamlDotNet = true;
                    if (package.name.Contains("ros-sharp") || package.name.Contains("rossharp"))
                        hasRosSharp = true;
                }
                
                if (!hasYamlDotNet || !hasRosSharp)
                {
                    Debug.LogWarning("Required packages missing! Open Tools > Install Required Packages to install them.");
                }
            }
        }
    }
}
#endif