using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Reflection;

public class RobotIKSetup : MonoBehaviour
{
    [Header("Robot Configuration")]
    public Transform robotBase;
    public Transform endEffector;
    public Transform targetTransform;
    
    [Header("Joint Chain")]
    public Transform[] jointChain;
    
    [Header("IK Settings")]
    [Range(0.01f, 1f)]
    public float positionTolerance = 0.01f;
    [Range(0.1f, 5f)]
    public float rotationTolerance = 1f;
    [Range(1, 50)]
    public int maxIterations = 20;
    public float jointLimitStrength = 1f;
    
    private Component hybridIK;
    
    void Start()
    {
        SetupHybridIK();
    }
    
    void SetupHybridIK()
    {
        // Find HybridIK component by type name
        Component[] components = GetComponents<Component>();
        foreach (var comp in components)
        {
            if (comp != null && comp.GetType().Name == "_HybridIK")
            {
                hybridIK = comp;
                break;
            }
        }
        
        if (hybridIK == null)
        {
            // Try to add the component dynamically
            System.Type ikType = System.Type.GetType("_HybridIK");
            if (ikType == null)
            {
                // Try with assembly qualified name
                foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies())
                {
                    ikType = assembly.GetType("_HybridIK");
                    if (ikType != null) break;
                }
            }
            
            if (ikType != null)
            {
                hybridIK = gameObject.AddComponent(ikType);
            }
        }
        
        if (hybridIK == null)
        {
            Debug.LogWarning("Could not find or add _HybridIK component!");
            return;
        }
        
        // Configure HybridIK settings
        ConfigureIKSettings();
        
        // Set target
        if (targetTransform != null)
        {
            SetIKTarget(targetTransform);
        }
        
        // Process the chain to initialize joints
        InitializeIKChain();
        
        Debug.Log("HybridIK setup completed for robot: " + gameObject.name);
    }
    
    void ConfigureIKSettings()
    {
        if (hybridIK == null) return;
        
        // Use reflection to set properties if they exist
        var ikType = hybridIK.GetType();
        
        // Try to enable the component
        if (hybridIK is Behaviour)
        {
            ((Behaviour)hybridIK).enabled = true;
        }
        
        // Set ikActive field
        SetFieldValue(ikType, hybridIK, "ikActive", true);
        
        // Set tolerance and iteration settings
        SetFieldValue(ikType, hybridIK, "positionTolerance", positionTolerance);
        SetFieldValue(ikType, hybridIK, "rotationTolerance", rotationTolerance);
        SetFieldValue(ikType, hybridIK, "maxIterations", maxIterations);
        SetFieldValue(ikType, hybridIK, "jointLimitStrength", jointLimitStrength);
    }
    
    void SetFieldValue(System.Type type, object obj, string fieldName, object value)
    {
        var field = type.GetField(fieldName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (field != null)
        {
            field.SetValue(obj, value);
        }
        else
        {
            // Try property
            var property = type.GetProperty(fieldName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (property != null && property.CanWrite)
            {
                property.SetValue(obj, value);
            }
        }
    }
    
    void SetIKTarget(Transform target)
    {
        if (hybridIK == null || target == null) return;
        
        SetFieldValue(hybridIK.GetType(), hybridIK, "targetTransform", target);
    }
    
    void InitializeIKChain()
    {
        if (hybridIK == null) return;
        
        var ikType = hybridIK.GetType();
        
        // Try to call ResetAll method
        var resetMethod = ikType.GetMethod("ResetAll", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (resetMethod != null)
        {
            resetMethod.Invoke(hybridIK, null);
        }
        
        // Try to call ProcessChain method
        var processMethod = ikType.GetMethod("ProcessChain", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (processMethod != null)
        {
            processMethod.Invoke(hybridIK, null);
        }
    }
    
    public void UpdateTarget(Transform newTarget)
    {
        if (newTarget != null)
        {
            targetTransform = newTarget;
            SetIKTarget(newTarget);
        }
    }
    
    public void EnableIK(bool enable)
    {
        if (hybridIK != null)
        {
            SetFieldValue(hybridIK.GetType(), hybridIK, "ikActive", enable);
            
            if (hybridIK is Behaviour)
            {
                ((Behaviour)hybridIK).enabled = enable;
            }
        }
    }
    
    void OnValidate()
    {
        if (hybridIK != null && Application.isPlaying)
        {
            ConfigureIKSettings();
        }
    }
}