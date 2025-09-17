# Unity Robot Control Interface

Unity 기반 실시간 로봇 제어 및 포인트 클라우드 시각화 시스템

## 📋 목차

1. [개요](#개요)
2. [주요 기능](#주요-기능)
3. [시스템 요구사항](#시스템-요구사항)
4. [설치 가이드](#설치-가이드)
5. [프로젝트 구조](#프로젝트-구조)
6. [사용 방법](#사용-방법)
7. [API 문서](#api-문서)
8. [문제 해결](#문제-해결)

## 개요

이 프로젝트는 ROS2 기반 로봇 시스템을 Unity 환경에서 제어하고 시각화하는 통합 인터페이스입니다.
Intel RealSense D455 카메라의 포인트 클라우드 데이터를 실시간으로 렌더링하고,
Rainbow Robotics RB10-1300 로봇을 제어할 수 있습니다.

### 주요 특징
- ✅ 실시간 포인트 클라우드 시각화 (1M+ points @ 30FPS)
- ✅ ROS2-Unity 브릿지 통신
- ✅ 6축 로봇 제어 인터페이스
- ✅ GPU 기반 고성능 렌더링
- ✅ 역기구학 계산
- ✅ 안전 시스템 및 충돌 감지

## 주요 기능

### 1. 포인트 클라우드 처리
- **실시간 스트리밍**: RealSense D455 데이터 처리
- **필터링**: Voxel Grid, Statistical Outlier Removal, Radius Outlier Removal
- **렌더링 모드**: Points, Mesh, Voxels, Billboards
- **색상 모드**: RGB, Depth, Height, Normal, Uniform
- **LOD 시스템**: 거리 기반 자동 품질 조절

### 2. 로봇 제어
- **모션 제어**: 위치/관절 기반 제어
- **역기구학**: RB10-1300 전용 계산
- **안전 시스템**: 작업공간 제한, 속도 제한, 비상정지
- **모드**: Manual, Auto, Remote

### 3. UI/UX
- **연결 관리**: ROS2 연결 상태 모니터링
- **상태 디스플레이**: 로봇 위치, 관절각, 속도
- **시각화 옵션**: 포인트 클라우드, 로봇 모델, 경로
- **성능 모니터링**: FPS, 메모리, 지연시간

## 시스템 요구사항

### 최소 사양
- **OS**: Windows 10/11, Ubuntu 20.04+
- **Unity**: 2021.3 LTS 이상
- **RAM**: 8GB
- **GPU**: DirectX 11 지원, 2GB VRAM
- **CPU**: Intel i5 이상

### 권장 사양
- **RAM**: 16GB
- **GPU**: NVIDIA GTX 1060 이상, 4GB VRAM
- **CPU**: Intel i7 이상
- **Network**: Gigabit Ethernet

### 의존성
- ROS2 Humble
- RealSense SDK 2.0+
- Unity ROS-TCP-Connector

## 설치 가이드

### 1. Unity 프로젝트 설정

```bash
# 1. Unity Hub에서 새 프로젝트 생성 (3D URP Template)
# 2. Package Manager에서 manifest.json 내용 적용
# 3. 스크립트 복사
cp -r unity_scripts/* [Unity프로젝트]/Assets/Scripts/
```

### 2. ROS2 환경 설정

```bash
# ROS2 TCP Endpoint 설치
sudo apt install ros-humble-rosbridge-suite
pip3 install ros-tcp-endpoint

# RealSense 패키지 설치
sudo apt install ros-humble-realsense2-camera
```

### 3. Unity 패키지 설치

Unity Package Manager에서:
1. Window > Package Manager 열기
2. Add package from git URL
3. `https://github.com/Unity-Technologies/ROS-TCP-Connector.git`

### 4. 프로젝트 임포트

```bash
# Assets 폴더 구조 생성
Assets/
├── Scripts/          # 이 저장소의 스크립트 복사
├── Prefabs/         # 프리팹 저장
├── Materials/       # 머테리얼 및 셰이더
├── Resources/       # 설정 파일
└── StreamingAssets/ # 로봇 URDF 파일
```

## 프로젝트 구조

```
unity_scripts/
├── Core/
│   ├── Communication/
│   │   ├── ROS2Bridge.cs         # ROS2 통신 관리
│   │   ├── MessageTypes.cs       # 메시지 타입 정의
│   │   └── DataSerializer.cs     # 데이터 직렬화
│   ├── Managers/
│   │   ├── PointCloudManager.cs  # 포인트 클라우드 처리
│   │   └── RobotControlManager.cs # 로봇 제어 로직
│   └── Utils/
│       ├── CoordinateTransform.cs # 좌표계 변환
│       └── UnityMainThreadDispatcher.cs
├── Visualization/
│   └── PointCloudRenderer.cs     # GPU 렌더링
├── UI/
│   └── UIManager.cs              # UI 제어
├── Data/
│   └── (데이터 모델 클래스들)
└── Shaders/
    └── PointCloudShader.shader   # 포인트 클라우드 셰이더
```

## 사용 방법

### 1. ROS2 실행

```bash
# Terminal 1: ROS2 Bridge
ros2 run ros_tcp_endpoint default_server_endpoint --ros-args -p ROS_IP:=0.0.0.0

# Terminal 2: RealSense 카메라
ros2 launch realsense2_camera rs_launch.py \
    enable_pointcloud:=true \
    enable_color:=true \
    enable_depth:=true

# Terminal 3: 로봇 제어 노드 (있는 경우)
ros2 run robot_control robot_control_node
```

### 2. Unity 실행

1. Unity 프로젝트 열기
2. Play 버튼 클릭
3. UI에서 Connect 클릭
4. IP: ROS2 PC IP 주소 입력
5. Port: 10000 (기본값)

### 3. 기본 조작

#### 연결
- **Connect**: ROS2 연결
- **Disconnect**: 연결 해제

#### 로봇 제어
- **Home**: 홈 위치로 이동
- **Stop**: 모션 정지
- **E-Stop**: 비상 정지
- **Reset**: 시스템 리셋

#### 시각화
- **Point Cloud**: 포인트 클라우드 표시/숨김
- **Color Mode**: RGB/Depth/Height 선택
- **Point Size**: 포인트 크기 조절

## API 문서

### ROS2Bridge

```csharp
// 연결 설정
ros2Bridge.UpdateConnectionSettings(ip, port);

// 메시지 구독
ros2Bridge.OnPointCloudReceived += HandlePointCloud;
ros2Bridge.OnRobotPoseReceived += HandleRobotPose;

// 명령 발행
ros2Bridge.PublishRobotCommand(jointTrajectory);
```

### PointCloudManager

```csharp
// 포인트 클라우드 설정
pointCloudManager.SetMaxPoints(1000000);
pointCloudManager.SetVoxelSize(0.005f);
pointCloudManager.ToggleFiltering(true);

// 이벤트 구독
pointCloudManager.OnPointCloudProcessed += UpdateVisualization;
```

### RobotControlManager

```csharp
// 로봇 제어
robotControlManager.MoveToPosition(position, rotation, speed);
robotControlManager.ExecuteMotion(waypointList);
robotControlManager.EmergencyStop();

// 역기구학
float[] joints = robotControlManager.CalculateInverseKinematics(pos, rot);
```

## 성능 최적화

### 포인트 클라우드 최적화
- Voxel Grid Filter 사용 (voxelSize: 0.005m)
- LOD 시스템 활성화
- GPU Instancing 사용
- Frustum Culling 활성화

### 통신 최적화
- 메시지 압축 사용
- 프레임 스킵 (30 FPS)
- 이중 버퍼링
- 비동기 처리

### 메모리 관리
- Object Pooling 사용
- Native Collections 활용
- Job System 병렬 처리
- Burst Compiler 최적화

## 문제 해결

### 연결 문제
- **증상**: "Connection Failed" 메시지
- **해결**: 
  - ROS2 bridge 실행 확인
  - 방화벽 설정 확인
  - IP/Port 설정 확인

### 성능 문제
- **증상**: FPS < 30
- **해결**:
  - 포인트 수 줄이기 (maxPointCount)
  - Voxel Size 늘리기
  - LOD 거리 조정
  - 렌더링 모드 변경

### 로봇 제어 문제
- **증상**: 로봇이 움직이지 않음
- **해결**:
  - 로봇 전원 확인
  - E-Stop 상태 확인
  - 작업공간 제한 확인
  - 관절 한계 확인

## 라이선스

MIT License

## 기여

버그 리포트 및 개선 제안은 Issue를 통해 제출해 주세요.

## 연락처

- 프로젝트 관리자: [이메일]
- 기술 지원: [이메일]