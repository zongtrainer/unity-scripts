using UnityEngine;

/// <summary>
/// 고정된 타겟 컨트롤러 - 카메라 움직임과 무관
/// Inspector에서만 위치 조정 가능
/// </summary>
public class FixedTargetController : MonoBehaviour
{
    [Header("Target Position Control")]
    [Tooltip("타겟 위치 (Inspector에서 조정)")]
    public Vector3 targetPosition = new Vector3(0.3f, 2.0f, 0.3f);
    
    [Header("Position Limits")]
    public float maxReachDistance = 1.3f;
    public float minHeight = 0.5f;
    public float maxHeight = 2.5f;
    
    [Header("Debug")]
    public bool showDebugInfo = true;
    
    private Vector3 lastPosition;
    
    void Start()
    {
        // 초기 위치 설정
        transform.position = targetPosition;
        lastPosition = targetPosition;
        
        Debug.Log($"[FixedTargetController] Target initialized at: {targetPosition}");
    }
    
    void Update()
    {
        // Inspector에서 위치가 변경되었는지 확인
        if (targetPosition != lastPosition)
        {
            // 제한 범위 내로 조정
            targetPosition = EnforceLimits(targetPosition);
            
            // 위치 적용
            transform.position = targetPosition;
            lastPosition = targetPosition;
            
            if (showDebugInfo)
            {
                Debug.Log($"[FixedTargetController] Target moved to: {targetPosition}");
            }
        }
    }
    
    Vector3 EnforceLimits(Vector3 pos)
    {
        // 높이 제한
        pos.y = Mathf.Clamp(pos.y, minHeight, maxHeight);
        
        // 수평 거리 제한
        Vector3 horizontal = new Vector3(pos.x, 0, pos.z);
        if (horizontal.magnitude > maxReachDistance)
        {
            horizontal = horizontal.normalized * maxReachDistance;
            pos.x = horizontal.x;
            pos.z = horizontal.z;
        }
        
        return pos;
    }
    
    void OnDrawGizmos()
    {
        // 도달 범위 시각화
        Gizmos.color = new Color(0, 1, 0, 0.2f);
        
        // 원통형 도달 범위 그리기
        int segments = 32;
        float angleStep = 360f / segments;
        
        for (int i = 0; i < segments; i++)
        {
            float angle1 = i * angleStep * Mathf.Deg2Rad;
            float angle2 = (i + 1) * angleStep * Mathf.Deg2Rad;
            
            Vector3 p1 = new Vector3(Mathf.Cos(angle1) * maxReachDistance, minHeight, Mathf.Sin(angle1) * maxReachDistance);
            Vector3 p2 = new Vector3(Mathf.Cos(angle2) * maxReachDistance, minHeight, Mathf.Sin(angle2) * maxReachDistance);
            Vector3 p3 = new Vector3(Mathf.Cos(angle1) * maxReachDistance, maxHeight, Mathf.Sin(angle1) * maxReachDistance);
            Vector3 p4 = new Vector3(Mathf.Cos(angle2) * maxReachDistance, maxHeight, Mathf.Sin(angle2) * maxReachDistance);
            
            // 하단 원
            Gizmos.DrawLine(p1, p2);
            // 상단 원
            Gizmos.DrawLine(p3, p4);
            
            // 수직선
            if (i % 4 == 0)
            {
                Gizmos.DrawLine(p1, p3);
            }
        }
        
        // 현재 타겟 위치
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, 0.05f);
        
        // 축 표시
        Gizmos.color = Color.red;
        Gizmos.DrawRay(transform.position, transform.right * 0.1f);
        Gizmos.color = Color.green;
        Gizmos.DrawRay(transform.position, transform.up * 0.1f);
        Gizmos.color = Color.blue;
        Gizmos.DrawRay(transform.position, transform.forward * 0.1f);
    }
    
    [ContextMenu("Reset to Default Position")]
    public void ResetPosition()
    {
        targetPosition = new Vector3(0.3f, 2.0f, 0.3f);
        transform.position = targetPosition;
        Debug.Log("[FixedTargetController] Reset to default position");
    }
}