using UnityEngine;

public class DriveMonitor : MonoBehaviour
{
    public ArticulationBody[] joints;
    float[] lastK, lastD;

    void Awake()
    {
        if (joints == null) return;
        lastK = new float[joints.Length];
        lastD = new float[joints.Length];
        for (int i = 0; i < joints.Length; i++)
        {
            var ab = joints[i];
            if (!ab) continue;
            var d = ab.xDrive;
            lastK[i] = d.stiffness;
            lastD[i] = d.damping;
        }
    }

    void FixedUpdate()
    {
        for (int i = 0; i < joints.Length; i++)
        {
            var ab = joints[i];
            if (!ab) continue;
            var d = ab.xDrive;

            if (!Mathf.Approximately(lastK[i], d.stiffness) || !Mathf.Approximately(lastD[i], d.damping))
            {
                Debug.Log($"[DriveMonitor] {ab.name} changed: K {lastK[i]} -> {d.stiffness}, D {lastD[i]} -> {d.damping}");
                lastK[i] = d.stiffness;
                lastD[i] = d.damping;
            }
        }
    }
}

