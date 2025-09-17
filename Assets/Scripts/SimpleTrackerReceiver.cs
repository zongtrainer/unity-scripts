using UnityEngine;
using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;

public class SimpleTrackerReceiver : MonoBehaviour
{
    [Header("네트워크 설정")]
    public int port = 8051;
    
    [Header("캘리브레이션")]
    public KeyCode calibrateKey = KeyCode.Space;
    
    [Header("스무딩")]
    public bool enableSmoothing = true;
    [Range(0.01f, 1f)] public float smoothingFactor = 0.2f;
    
    [Header("디버그")]
    public bool showDebugLog = true;
    
    private Thread receiveThread;
    private UdpClient udpClient;
    private bool isRunning = true;
    
    private double[] receivedData;
    private object dataLock = new object();
    private bool hasNewData = false;
    
    private Vector3 calibrationPosition = Vector3.zero;
    private Quaternion calibrationRotation = Quaternion.identity;
    private bool isCalibrated = false;
    
    void Start()
    {
        receivedData = new double[7];
        
        // UDP 수신 스레드 시작
        receiveThread = new Thread(new ThreadStart(ReceiveData));
        receiveThread.IsBackground = true;
        receiveThread.Start();
        
        Debug.Log($"[SimpleTracker] UDP 리시버 시작 - 포트: {port}");
        Debug.Log($"[SimpleTracker] 캘리브레이션: {calibrateKey} 키를 누르세요");
    }
    
    void Update()
    {
        // 캘리브레이션
        if (Input.GetKeyDown(calibrateKey))
        {
            PerformCalibration();
        }
        
        // 데이터 처리
        lock (dataLock)
        {
            if (!hasNewData) return;
            hasNewData = false;
            
            // OpenVR 좌표계에서 Unity 좌표계로 변환
            // OpenVR: X=right, Y=up, Z=backward
            // Unity: X=right, Y=up, Z=forward
            Vector3 trackerPos = new Vector3(
                (float)receivedData[0],     // X는 동일
                (float)receivedData[1],     // Y는 동일
                -(float)receivedData[2]     // Z는 반전 (backward -> forward)
            );
            
            // 쿼터니언 (w, x, y, z)
            Quaternion trackerRot = new Quaternion(
                (float)receivedData[4],     // x
                (float)receivedData[5],     // y
                (float)receivedData[6],     // z
                (float)receivedData[3]      // w
            );
            
            // 초기 캘리브레이션
            if (!isCalibrated)
            {
                calibrationPosition = trackerPos;
                calibrationRotation = trackerRot;
                isCalibrated = true;
                Debug.Log("[SimpleTracker] 자동 캘리브레이션 완료");
            }
            
            // 상대 위치/회전 계산
            Vector3 relativePos = trackerPos - calibrationPosition;
            Quaternion relativeRot = trackerRot * Quaternion.Inverse(calibrationRotation);
            
            // 적용
            if (enableSmoothing)
            {
                transform.position = Vector3.Lerp(transform.position, relativePos, smoothingFactor);
                transform.rotation = Quaternion.Slerp(transform.rotation, relativeRot, smoothingFactor);
            }
            else
            {
                transform.position = relativePos;
                transform.rotation = relativeRot;
            }
            
            // 디버그 출력
            if (showDebugLog && Time.frameCount % 30 == 0)
            {
                Debug.Log($"[SimpleTracker] Tracker: {trackerPos:F3} | Object: {transform.position:F3}");
                Debug.Log($"[SimpleTracker] Rotation: {trackerRot.eulerAngles:F1}°");
            }
        }
    }
    
    void PerformCalibration()
    {
        lock (dataLock)
        {
            if (hasNewData)
            {
                Vector3 trackerPos = new Vector3(
                    (float)receivedData[0],
                    (float)receivedData[1],
                    -(float)receivedData[2]
                );
                
                Quaternion trackerRot = new Quaternion(
                    (float)receivedData[4],
                    (float)receivedData[5],
                    (float)receivedData[6],
                    (float)receivedData[3]
                );
                
                calibrationPosition = trackerPos;
                calibrationRotation = trackerRot;
                
                // 오브젝트를 원점으로 리셋
                transform.position = Vector3.zero;
                transform.rotation = Quaternion.identity;
                
                Debug.Log($"[SimpleTracker] 수동 캘리브레이션 완료!");
                Debug.Log($"[SimpleTracker] 캘리브레이션 위치: {calibrationPosition:F3}");
            }
        }
    }
    
    private void ReceiveData()
    {
        try
        {
            udpClient = new UdpClient(port);
            IPEndPoint anyIP = new IPEndPoint(IPAddress.Any, port);
            
            Debug.Log("[SimpleTracker] UDP 수신 시작");
            
            while (isRunning)
            {
                try
                {
                    byte[] data = udpClient.Receive(ref anyIP);
                    
                    if (data.Length >= 56) // 7 doubles * 8 bytes
                    {
                        lock (dataLock)
                        {
                            for (int i = 0; i < 7; i++)
                            {
                                receivedData[i] = BitConverter.ToDouble(data, i * 8);
                            }
                            hasNewData = true;
                        }
                    }
                }
                catch (SocketException e)
                {
                    if (isRunning)
                    {
                        Debug.LogWarning($"[SimpleTracker] Socket 오류: {e.Message}");
                    }
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"[SimpleTracker] 수신 오류: {e.Message}");
        }
        finally
        {
            udpClient?.Close();
        }
    }
    
    void OnDestroy()
    {
        isRunning = false;
        udpClient?.Close();
        receiveThread?.Join(500);
        Debug.Log("[SimpleTracker] UDP 리시버 종료");
    }
    
    void OnApplicationQuit()
    {
        isRunning = false;
        udpClient?.Close();
    }
}