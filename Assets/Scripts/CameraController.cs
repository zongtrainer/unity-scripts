using UnityEngine;
using UnityEngine.EventSystems;

namespace SmartTeaching.CameraControl
{
    public class CameraController : MonoBehaviour
    {
        [Header("Movement Settings")]
        public float moveSpeed = 5f;
        public float rotationSpeed = 100f;
        public float panSpeed = 2f;
        public float verticalSpeed = 3f;
        public float zoomSpeed = 10f;
        
        [Header("Camera Reset")]
        public Vector3 initialPosition;
        public Quaternion initialRotation;
        
        [Header("Debug")]
        public bool enableDebugLogs = true;
        
        private bool isInitialized = false;
        
        void Start()
        {
            SaveInitialTransform();
            Debug.Log("[CameraControl] Started on " + gameObject.name);
        }
        
        void Update()
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;
            
            HandleAllInputs();
        }
        
        void HandleAllInputs()
        {
            // Q/E 상하 이동
            if (Input.GetKey(KeyCode.Q))
            {
                transform.position += Vector3.down * verticalSpeed * Time.deltaTime;
                if (enableDebugLogs && Time.frameCount % 30 == 0)
                    Debug.Log("[CameraControl] Q: Moving Down");
            }
            if (Input.GetKey(KeyCode.E))
            {
                transform.position += Vector3.up * verticalSpeed * Time.deltaTime;
                if (enableDebugLogs && Time.frameCount % 30 == 0)
                    Debug.Log("[CameraControl] E: Moving Up");
            }
            
            // 우클릭 회전
            if (Input.GetMouseButton(1))
            {
                float mx = Input.GetAxis("Mouse X") * rotationSpeed * Time.deltaTime;
                float my = Input.GetAxis("Mouse Y") * rotationSpeed * Time.deltaTime;
                transform.Rotate(0, mx, 0, Space.World);
                transform.Rotate(-my, 0, 0, Space.Self);
                if (enableDebugLogs && Time.frameCount % 30 == 0)
                    Debug.Log("[CameraControl] Right Mouse: Rotating");
            }
            
            // 휠버튼 패닝
            if (Input.GetMouseButton(2))
            {
                float mx = Input.GetAxis("Mouse X") * panSpeed * Time.deltaTime;
                float my = Input.GetAxis("Mouse Y") * panSpeed * Time.deltaTime;
                transform.Translate(-mx, -my, 0, Space.Self);
                if (enableDebugLogs && Time.frameCount % 30 == 0)
                    Debug.Log("[CameraControl] Middle Mouse: Panning");
            }
            
            // 마우스 휠 줌
            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (scroll != 0)
            {
                transform.position += transform.forward * scroll * zoomSpeed;
                if (enableDebugLogs)
                    Debug.Log("[CameraControl] Scroll: " + scroll);
            }
            
            // WASD 이동
            float h = Input.GetAxis("Horizontal");
            float v = Input.GetAxis("Vertical");
            if (h != 0 || v != 0)
            {
                Vector3 move = transform.forward * v + transform.right * h;
                transform.position += move.normalized * moveSpeed * Time.deltaTime;
            }
        }
        
        public void SaveInitialTransform()
        {
            initialPosition = transform.position;
            initialRotation = transform.rotation;
            isInitialized = true;
        }
        
        public void ResetCamera()
        {
            if (isInitialized)
            {
                transform.position = initialPosition;
                transform.rotation = initialRotation;
                Debug.Log("[CameraControl] Camera Reset");
            }
        }
    }
}