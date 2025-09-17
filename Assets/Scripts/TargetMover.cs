using UnityEngine;

public class TargetMover : MonoBehaviour
{
    public Transform robotIKTarget; // Bio IK가 따라갈 타겟 오브젝트
    public Transform destination;   // 최종 목적지
    public float moveSpeed = 1.0f;  // 이동 속도

    void Update()
    {
        // IK 타겟을 목적지까지 부드럽게 이동시킵니다.
        robotIKTarget.position = Vector3.MoveTowards(robotIKTarget.position, destination.position, moveSpeed * Time.deltaTime);
    }
}
