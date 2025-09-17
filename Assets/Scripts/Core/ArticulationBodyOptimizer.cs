using UnityEngine;
using System.Collections.Generic;

namespace SmartTeaching.Core
{
    /// <summary>
    /// ArticulationBody 설정을 최적화하여 부드러운 트래커 추적을 구현
    /// </summary>
    [RequireComponent(typeof(ArticulationBody))]
    public class ArticulationBodyOptimizer : MonoBehaviour
    {
        [Header("Drive Settings")]
        [SerializeField] private float stiffness = 20000f;
        [SerializeField] private float damping = 200f;
        [SerializeField] private float forceLimit = 100000f;
        
        private ArticulationBody articulationBody;
        
        void Awake()
        {
            articulationBody = GetComponent<ArticulationBody>();
            ApplyOptimalSettings();
        }
        
        void Start()
        {
            // 시작 시 한 번 더 적용 (안전을 위해)
            ApplyOptimalSettings();
        }
        
        public void ApplyOptimalSettings()
        {
            if (articulationBody == null) return;
            
            if (articulationBody.jointType == ArticulationJointType.RevoluteJoint ||
                articulationBody.jointType == ArticulationJointType.SphericalJoint)
            {
                var xDrive = articulationBody.xDrive;
                xDrive.stiffness = stiffness;
                xDrive.damping = damping;
                xDrive.forceLimit = forceLimit;
                xDrive.driveType = ArticulationDriveType.Force;
                articulationBody.xDrive = xDrive;
                
                // Y, Z 드라이브도 설정 (필요한 경우)
                if (articulationBody.jointType == ArticulationJointType.SphericalJoint)
                {
                    var yDrive = articulationBody.yDrive;
                    yDrive.stiffness = stiffness;
                    yDrive.damping = damping;
                    yDrive.forceLimit = forceLimit;
                    yDrive.driveType = ArticulationDriveType.Force;
                    articulationBody.yDrive = yDrive;
                    
                    var zDrive = articulationBody.zDrive;
                    zDrive.stiffness = stiffness;
                    zDrive.damping = damping;
                    zDrive.forceLimit = forceLimit;
                    zDrive.driveType = ArticulationDriveType.Force;
                    articulationBody.zDrive = zDrive;
                }
                
                Debug.Log($"[ArticulationBodyOptimizer] {gameObject.name} 설정 적용 완료 - Stiffness: {stiffness}, Damping: {damping}, ForceLimit: {forceLimit}");
            }
        }
    }
}