# RB10-1300E 초기 자세 문제 해결 가이드

## 문제 진단

초기 자세가 적용되지 않는 주요 원인:

1. **ArticulationBody 계층 구조 문제**
   - URDF 임포트 시 ArticulationBody가 올바르게 설정되지 않음
   - Joint 타입이 FixedJoint로 설정되어 움직이지 않음

2. **Drive 설정 문제**
   - ArticulationDrive의 stiffness가 너무 낮음
   - ForceLimit이 충분하지 않음
   - Target 값이 제대로 적용되지 않음

3. **스크립트 실행 순서**
   - 다른 컨트롤러가 먼저 실행되어 설정을 덮어씀
   - Physics 초기화 전에 자세를 설정함

## 해결 방법

### 방법 1: Unity Inspector에서 직접 설정

1. **기존 컴포넌트 제거**
   - rb10_1300e 오브젝트 선택
   - Inspector에서 RB10InitialPoseController 컴포넌트 제거 (우클릭 → Remove Component)

2. **새 컴포넌트 추가**
   - Add Component → Scripts → SmartTeaching.Robot → RB10InitialPoseControllerFixed
   - 또는 스크립트 파일을 직접 드래그&드롭

3. **컴포넌트 설정**
   ```
   ✓ Auto Find Robot: 체크
   ✓ Apply On Start: 체크
   ✓ Apply In Edit Mode: 체크
   Start Delay: 0.5
   
   Joint Angles:
   - Joint1 Base: 45
   - Joint2 Shoulder: 0
   - Joint3 Elbow: 90
   - Joint4 Wrist1: 0
   - Joint5 Wrist2: 90
   - Joint6 Wrist3: 0
   
   Joint Control:
   - Joint Stiffness: 10000
   - Joint Damping: 100
   - Joint Force Limit: 1000
   
   ✓ Debug Mode: 체크
   ✓ Show Current Angles: 체크
   ```

### 방법 2: ArticulationBody 직접 확인

1. **rb10_1300e의 자식 오브젝트 확인**
   - Hierarchy에서 rb10_1300e 확장
   - 각 link 오브젝트가 ArticulationBody를 가지고 있는지 확인

2. **각 Joint의 ArticulationBody 설정 확인**
   ```
   link1 → ArticulationBody
   - Joint Type: Revolute Joint (NOT Fixed Joint)
   - Anchor Rotation: 확인
   - X Drive:
     - Stiffness: 10000
     - Damping: 100
     - Force Limit: 1000
     - Target: 45 (Base joint의 경우)
   ```

3. **Joint 순서 확인**
   - link1: Base (Joint1) → 45°
   - link2: Shoulder (Joint2) → 0°
   - link3: Elbow (Joint3) → 90°
   - link4: Wrist1 (Joint4) → 0°
   - link5: Wrist2 (Joint5) → 90°
   - link6: Wrist3 (Joint6) → 0°

### 방법 3: 런타임 테스트

1. **Play 모드에서 테스트**
   ```csharp
   // Console 창에서 실행 (또는 별도 테스트 스크립트)
   GameObject robot = GameObject.Find("rb10_1300e");
   var controller = robot.GetComponent<RB10InitialPoseControllerFixed>();
   controller.ApplyDefaultPose();
   ```

2. **컴포넌트 Context Menu 사용**
   - Inspector에서 RB10InitialPoseControllerFixed 컴포넌트
   - 컴포넌트 헤더 우클릭
   - "Apply Default Pose" 선택

3. **키보드 단축키 사용**
   - TestRB10InitialPose 스크립트 추가
   - Play 모드에서:
     - P: 초기 자세 적용
     - R: 리셋
     - C: 커스텀 자세

### 방법 4: 스크립트 실행 순서 조정

1. **Edit → Project Settings → Script Execution Order**
2. **다음 순서로 설정:**
   ```
   RobotPhysicsController: -100
   RB10InitialPoseControllerFixed: 100
   OptimizedRB10IKController: 200
   ```

### 방법 5: URDF 재임포트 (최후의 수단)

1. **현재 설정 백업**
   - rb10_1300e 프리팹 저장
   - 현재 씬 저장

2. **URDF 재임포트**
   - Assets/rb10_1300e_urdf/rb10_1300e.urdf 우클릭
   - "Import Robot from URDF"
   - Import Settings:
     - ✓ Use Articulation Bodies
     - Joint Type: Revolute
     - ✓ Generate Unique Colliders

## 디버깅 체크리스트

### Console 로그 확인
```
[RB10InitialPoseFixed] Found X ArticulationBody components
[RB10InitialPoseFixed] Found X movable joints
[RB10InitialPoseFixed] Set joint_name target to X°
```

### 확인 사항
- [ ] ArticulationBody가 모든 link에 있는가?
- [ ] Joint Type이 RevoluteJoint인가?
- [ ] Stiffness가 충분한가? (10000 이상)
- [ ] Force Limit이 충분한가? (1000 이상)
- [ ] 다른 스크립트가 간섭하지 않는가?
- [ ] Physics 설정이 올바른가?

## 추가 팁

1. **Edit 모드에서 테스트**
   - RB10InitialPoseControllerFixed의 "Apply In Edit Mode" 체크
   - Inspector에서 값 변경 시 즉시 적용

2. **Visual Debugging**
   - Scene 뷰에서 Gizmos 활성화
   - Joint 각도 시각화 확인

3. **Physics Debugger**
   - Window → Analysis → Physics Debugger
   - ArticulationBody 상태 실시간 확인

## 문제가 지속될 경우

1. **로그 수집**
   - Console의 모든 에러/경고 메시지
   - RB10InitialPoseFixed 관련 로그

2. **상태 캡처**
   - Hierarchy 구조 스크린샷
   - Inspector 설정 스크린샷
   - ArticulationBody 설정 스크린샷

3. **대안 솔루션**
   - Animation으로 초기 자세 설정
   - Timeline으로 자세 제어
   - 수동으로 각 Joint 설정