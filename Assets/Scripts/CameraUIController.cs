using UnityEngine;
using UnityEngine.UI;
using SmartTeaching.CameraControl;

public class CameraUIController : MonoBehaviour
{
    private CameraController cameraController;
    public Button resetButton;
    
    void Start()
    {
        SetupCameraController();
        SetupResetButton();
    }
    
    void SetupCameraController()
    {
        GameObject mainCamera = GameObject.FindWithTag("MainCamera");
        if (mainCamera != null)
        {
            cameraController = mainCamera.GetComponent<CameraController>();
            if (cameraController == null)
            {
                Debug.LogError("[CameraUI] CameraController not found on Main Camera!");
            }
            else
            {
                Debug.Log("[CameraUI] CameraController found and connected");
            }
        }
        else
        {
            Debug.LogError("[CameraUI] Main Camera not found!");
        }
    }
    
    void SetupResetButton()
    {
        if (resetButton == null)
        {
            Transform buttonTransform = transform.Find("ResetCameraButton");
            if (buttonTransform != null)
            {
                resetButton = buttonTransform.GetComponent<Button>();
            }
            
            if (resetButton == null)
            {
                resetButton = GetComponentInChildren<Button>();
            }
        }
        
        if (resetButton != null)
        {
            resetButton.onClick.RemoveAllListeners();
            resetButton.onClick.AddListener(OnResetCameraClick);
            Debug.Log("[CameraUI] Reset Camera button connected");
        }
        else
        {
            Debug.LogWarning("[CameraUI] Reset button not found");
        }
    }
    
    public void OnResetCameraClick()
    {
        if (cameraController != null)
        {
            cameraController.ResetCamera();
            Debug.Log("[CameraUI] Camera reset executed");
        }
        else
        {
            Debug.LogError("[CameraUI] Camera controller is null!");
        }
    }
    
    public void ResetCamera()
    {
        OnResetCameraClick();
    }
}