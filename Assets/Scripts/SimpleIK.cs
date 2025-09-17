using UnityEngine;

public class SimpleIK : MonoBehaviour
{
    [Header("Robot")]
    public ArticulationBody[] joints;     // link1 ~ link6 (순서 중요)
    public Transform endEffector;          // tcp
    public Transform target;               // 따라갈 목표

    [Header("Solver")]
    [Range(0.05f, 1f)] public float step = 0.3f;   // 0.2~0.4 권장
    public float threshold = 0.005f;               // EE-타깃 거리 허용
    [Range(1, 60)] public int maxIterations = 20;

    [Header("Debug / Setup")]
    public bool autoConfigureDrives = true;        // 시작 시 드라이브 자동 세팅(테스트용)
    public float testLower = -180f, testUpper = 180f;
    public float testStiffness = 10000f, testDamping = 300f, testForce = 10000f;

    void Start()
    {
        if (autoConfigureDrives && joints != null)
        {
            foreach (var j in joints)
            {
                if (!j) continue;
                // Revolute + Limited + XDrive 세팅이 들어가 있어야 움직임
                var d = j.xDrive;
                d.lowerLimit = testLower;
                d.upperLimit = testUpper;
                d.stiffness  = testStiffness;
                d.damping    = testDamping;
                d.forceLimit = testForce;
                d.target     = 0f;
                j.xDrive = d;

                j.useGravity = false; // 테스트 안정화
            }
        }
    }

    void FixedUpdate()
    {
        if (!target || !endEffector || joints == null || joints.Length == 0) return;

        for (int it = 0; it < maxIterations; it++)
        {
            Vector3 toTarget = target.position - endEffector.position;
            if (toTarget.magnitude < threshold) return;

            for (int i = joints.Length - 1; i >= 0; i--)
            {
                var jointTf = joints[i].transform;

                // Revolute 축은 URDF Importer가 로컬 X로 정렬해둠
                // 하지만 TCP 정면이 X축, 로봇 정면이 Z축이므로 Z축 기준으로 계산
                Vector3 axis = jointTf.TransformDirection(Vector3.forward);

                Vector3 toEnd = endEffector.position - jointTf.position;
                Vector3 toTar = target.position     - jointTf.position;

                float angle = Vector3.SignedAngle(toEnd, toTar, axis);
                if (Mathf.Abs(angle) < 0.01f) continue;    // 미세 변화 무시

                var d = joints[i].xDrive;
                d.target += angle * step;                   // 보정량 누적
                d.target  = Mathf.Clamp(d.target, d.lowerLimit, d.upperLimit);
                joints[i].xDrive = d;
            }
        }
    }

    // 시각 디버그
    void OnDrawGizmos()
    {
        if (!target || !endEffector) return;
        Gizmos.color = Color.green;  Gizmos.DrawSphere(target.position, 0.02f);
        Gizmos.color = Color.yellow; Gizmos.DrawSphere(endEffector.position, 0.02f);
        Debug.DrawLine(endEffector.position, target.position, Color.cyan);
    }
}
