using UnityEngine;
using System.Collections.Generic;

namespace SmartTeaching.Tests
{
    /// <summary>
    /// ArticulationBody의 jointPosition을 직접 읽어서 확인하는 스크립트
    /// </summary>
    public class DirectJointReader : MonoBehaviour
    {
        private List<ArticulationBody> joints = new List<ArticulationBody>();
        
        void Start()
        {
            FindJoints();
            InvokeRepeating(nameof(ReadJointPositions), 0.5f, 0.5f);
        }
        
        void FindJoints()
        {
            GameObject robot = GameObject.Find("rb10_1300e");
            if (robot == null) return;
            
            for (int i = 1; i <= 6; i++)
            {
                Transform link = FindDeepChild(robot.transform, $"link{i}");
                if (link != null)
                {
                    ArticulationBody ab = link.GetComponent<ArticulationBody>();
                    if (ab != null)
                    {
                        joints.Add(ab);
                    }
                }
            }
            
            Debug.Log($"[DirectJointReader] Found {joints.Count} joints");
        }
        
        void ReadJointPositions()
        {
            if (joints.Count == 0) return;
            
            string positions = "";
            string targets = "";
            
            for (int i = 0; i < joints.Count; i++)
            {
                var ab = joints[i];
                if (ab != null && ab.jointType == ArticulationJointType.RevoluteJoint)
                {
                    // ArticulationBody.jointPosition은 라디안 단위
                    float posRad = 0f;
                    if (ab.jointPosition.dofCount > 0)
                    {
                        posRad = ab.jointPosition[0];
                    }
                    float posDeg = posRad * Mathf.Rad2Deg;
                    
                    float target = ab.xDrive.target;
                    
                    positions += $"J{i+1}:{posDeg:F1}° ";
                    targets += $"J{i+1}:{target:F1}° ";
                }
            }
            
            Debug.Log($"[DirectJointReader] Positions: {positions}");
            Debug.Log($"[DirectJointReader] Targets: {targets}");
            
            // 차이 확인
            for (int i = 0; i < joints.Count; i++)
            {
                var ab = joints[i];
                if (ab != null && ab.jointType == ArticulationJointType.RevoluteJoint)
                {
                    float posRad = ab.jointPosition.dofCount > 0 ? ab.jointPosition[0] : 0f;
                    float posDeg = posRad * Mathf.Rad2Deg;
                    float target = ab.xDrive.target;
                    float diff = Mathf.Abs(posDeg - target);
                    
                    if (diff > 1.0f)
                    {
                        Debug.LogWarning($"[DirectJointReader] Joint {i+1}: Position ({posDeg:F1}°) != Target ({target:F1}°), Diff: {diff:F1}°");
                    }
                }
            }
        }
        
        Transform FindDeepChild(Transform parent, string name)
        {
            foreach (Transform child in parent)
            {
                if (child.name.ToLower().Contains(name.ToLower()))
                    return child;
                
                Transform result = FindDeepChild(child, name);
                if (result != null)
                    return result;
            }
            return null;
        }
        
        [ContextMenu("Force Read Now")]
        public void ForceReadNow()
        {
            ReadJointPositions();
        }
    }
}