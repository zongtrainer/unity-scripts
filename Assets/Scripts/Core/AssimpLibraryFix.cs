using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace SmartTeaching.Core
{
    /// <summary>
    /// Fix for Assimp library loading issues on Linux
    /// </summary>
    [DefaultExecutionOrder(-1000)] // Execute before other scripts
    public class AssimpLibraryFix : MonoBehaviour
    {
        // Native library loading functions for Linux
        [DllImport("dl", EntryPoint = "dlopen")]
        private static extern IntPtr dlopen_linux(string filename, int flags);
        
        [DllImport("libdl.so.2", EntryPoint = "dlopen")]
        private static extern IntPtr dlopen_linux2(string filename, int flags);
        
        private const int RTLD_NOW = 2;
        private const int RTLD_GLOBAL = 0x00100;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void InitializeLibraryFix()
        {
            #if UNITY_EDITOR_LINUX || UNITY_STANDALONE_LINUX
            try
            {
                // Try to preload libdl.so.2
                string[] libPaths = new string[]
                {
                    "/lib/x86_64-linux-gnu/libdl.so.2",
                    "/usr/lib/x86_64-linux-gnu/libdl.so.2",
                    "libdl.so.2",
                    "libdl.so"
                };

                foreach (string path in libPaths)
                {
                    try
                    {
                        IntPtr handle = dlopen_linux2(path, RTLD_NOW | RTLD_GLOBAL);
                        if (handle != IntPtr.Zero)
                        {
                            Debug.Log($"[AssimpLibraryFix] Successfully loaded: {path}");
                            break;
                        }
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning($"[AssimpLibraryFix] Failed to load {path}: {e.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[AssimpLibraryFix] Error initializing library fix: {ex.Message}");
            }
            #endif
        }

        void Awake()
        {
            // Additional initialization if needed
            #if UNITY_EDITOR_LINUX || UNITY_STANDALONE_LINUX
            Debug.Log("[AssimpLibraryFix] Library fix component initialized");
            #endif
        }
    }
}