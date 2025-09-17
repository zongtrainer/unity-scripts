using UnityEngine;

public class DriveGuard : MonoBehaviour
{
    public ArticulationBody[] joints;
    public float stiffness = 15000f, damping = 800f, forceLimit = 100000f;
    public bool setOnEnable = true;
    public bool enforceEveryFixedUpdate = true;

    void OnEnable() { if (setOnEnable) Apply(); }
    void FixedUpdate() { if (enforceEveryFixedUpdate) ApplyIfZero(); }

    [ContextMenu("Apply Now")]
    // Core part of DriveGuard.cs
    void Apply()
    {
        foreach (var ab in joints)
        {
            if (!ab) continue;

            // Drive tuning
            var d = ab.xDrive;
            d.stiffness = stiffness;
            d.damping   = damping;
            d.forceLimit= Mathf.Max(forceLimit, d.forceLimit);
            ab.xDrive   = d;

            // Usually disable gravity
            ab.useGravity = false;

            // ★ Apply immovable only to root
            if (ab.isRoot) ab.immovable = true;
        }
    }


    void ApplyIfZero()
    {
        foreach (var ab in joints)
        {
            if (!ab) continue;
            var d = ab.xDrive;
            if (d.stiffness <= 0f || d.damping < 0f)
            {
                d.stiffness = stiffness;
                d.damping = damping;
                d.forceLimit = Mathf.Max(forceLimit, d.forceLimit);
                ab.xDrive = d;
                Debug.Log($"[DriveGuard] Restored zeroed drive on {ab.name}");
            }
        }
    }
}
