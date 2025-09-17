using UnityEngine;
using UnityEngine.UI;
using SmartTeaching.CameraControl;

public class UIControlPanel : MonoBehaviour
{
    private Button resetCameraButton;
    private Button toggleRobotButton;
    private CameraController cameraController;
    private GameObject robotObject;
    private Vector3 initialCameraPosition;
    private Quaternion initialCameraRotation;
    
    void Start()
    {
        // 버튼 찾기
        Button[] buttons = GetComponentsInChildren<Button>();
        foreach (var button in buttons)
        {
            if (button.name.Contains("Reset"))
            {
                resetCameraButton = button;
                resetCameraButton.onClick.AddListener(ResetCamera);
            }
            else if (button.name.Contains("Toggle"))
            {
                toggleRobotButton = button;
                toggleRobotButton.onClick.AddListener(ToggleRobot);
            }
        }
        
        // 카메라 컨트롤러 찾기
        GameObject mainCamera = GameObject.FindWithTag("MainCamera");
        if (mainCamera != null)
        {
            cameraController = mainCamera.GetComponent<CameraController>();
            initialCameraPosition = mainCamera.transform.position;
            initialCameraRotation = mainCamera.transform.rotation;
        }
        
        // 로봇 찾기
        robotObject = GameObject.Find("rb10_1300e");
    }
    
    void ResetCamera()
    {
        if (cameraController != null)
        {
            cameraController.transform.position = initialCameraPosition;
            cameraController.transform.rotation = initialCameraRotation;
        }
    }
    
    void ToggleRobot()
    {
        if (robotObject != null)
        {
            robotObject.SetActive(!robotObject.activeSelf);
        }
    }
}