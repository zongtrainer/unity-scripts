using UnityEngine;

public class InputDebugger : MonoBehaviour
{
    public bool showDebugInfo = true;
    public float logInterval = 0.5f;
    
    private float timer = 0f;
    private string lastStatus = "";
    
    void Update()
    {
        if (!showDebugInfo) return;
        
        timer += Time.deltaTime;
        if (timer >= logInterval)
        {
            timer = 0f;
            LogInputStatus();
        }
        
        // 즉시 반응 테스트
        if (Input.GetKeyDown(KeyCode.Q))
            Debug.Log("[InputDebugger] Q KEY PRESSED DOWN!");
        if (Input.GetKeyDown(KeyCode.E))
            Debug.Log("[InputDebugger] E KEY PRESSED DOWN!");
        if (Input.GetMouseButtonDown(1))
            Debug.Log("[InputDebugger] RIGHT MOUSE PRESSED!");
        if (Input.GetMouseButtonDown(2))
            Debug.Log("[InputDebugger] MIDDLE MOUSE PRESSED!");
    }
    
    void LogInputStatus()
    {
        string status = "INPUT STATUS:\n";
        status += "Q=" + Input.GetKey(KeyCode.Q) + " ";
        status += "E=" + Input.GetKey(KeyCode.E) + " ";
        status += "RMB=" + Input.GetMouseButton(1) + " ";
        status += "MMB=" + Input.GetMouseButton(2) + " ";
        status += "MX=" + Input.GetAxis("Mouse X").ToString("F2") + " ";
        status += "MY=" + Input.GetAxis("Mouse Y").ToString("F2") + " ";
        status += "Scroll=" + Input.GetAxis("Mouse ScrollWheel").ToString("F2");
        
        if (status != lastStatus)
        {
            Debug.Log("[InputDebugger] " + status);
            lastStatus = status;
        }
    }
}