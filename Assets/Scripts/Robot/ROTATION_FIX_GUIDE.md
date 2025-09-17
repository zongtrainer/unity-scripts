# RB10 로봇 회전 문제 해결 가이드

## 🔴 문제 진단

### 현재 상황
- OptimizedRB10IKController에서 수정을 계속 했지만 link4, link6 회전이 적용되지 않음
- TargetTransform의 X축 → link4 회전 (반전), Y축 → link6 회전이 작동하지 않음

### 가능한 원인들

#### 1. **스크립트 충돌**
- 여러 IK 컨트롤러가 동시에 활성화되어 서로 덮어쓰기
- 확인 방법: rb10_1300e GameObject의 컴포넌트 확인
- 해결: 다른 IK 컨트롤러들 비활성화

#### 2. **컴포넌트 설정 오류**
- Force Wrist Override = OFF
- Use Direct Transform Control = OFF
- Target Transform이 할당되지 않음
- 해결: Inspector에서 모든 체크박스 확인

#### 3. **초기화 실패**
- initialRotationCaptured = false
- articulationJoints 배열이 비어있음
- 해결: Play 후 Context Menu에서 수동 초기화

#### 4. **물리 시스템 간섭**
- ArticulationBody가 Transform 변경을 무시
- Physics 업데이트 주기와 불일치
- 해결: 직접 Transform 제어 사용

## ✅ 해결 방법

### 방법 1: 새로운 간단한 컨트롤러 사용

#### Step 1: 기존 컨트롤러 비활성화
```
1. Hierarchy에서 rb10_1300e 선택
2. Inspector에서 다음 컴포넌트들 비활성화 (체크 해제):
   - OptimizedRB10IKController
   - RB10HybridIKController  
   - HybridIKController
   - 기타 IK 관련 스크립트
```

#### Step 2: 새 컨트롤러 추가
```
1. rb10_1300e GameObject 선택
2. Add Component → Scripts → RB10DirectRotationController
3. 스크립트가 자동으로 추가됨
```

#### Step 3: Inspector 설정
```
=== DIAGNOSTICS ===
✅ Enable Diagnostics = ON
✅ Verbose Logging = ON (처음에만)

=== TARGET CONFIGURATION ===
Y Axis Baseline = 45
X Axis Baseline = 0

=== JOINT REFERENCES ===
✅ Auto Find Joints = ON

=== CONTROL SETTINGS ===
✅ Enable Control = ON
Rotation Multiplier = 2.0
✅ Invert Link4 = ON
```

#### Step 4: Play Mode 테스트
```
1. Play 버튼 클릭
2. Console 창 확인 - 다음 메시지들이 나와야 함:
   [RB10Direct] === RB10DirectRotationController Starting ===
   [RB10Direct] Found TargetTransform at (x,y,z)
   [RB10Direct] Found link4 at (x,y,z)
   [RB10Direct] Found link6 at (x,y,z)
   [RB10Direct] === Initialization Complete ===
```

#### Step 5: 수동 테스트
```
1. Inspector에서:
   ✅ Test Mode = ON 체크
   Manual Link4 Rotation 슬라이더 움직이기 → link4가 회전해야 함
   Manual Link6 Rotation 슬라이더 움직이기 → link6가 회전해야 함

2. 작동하지 않으면:
   Context Menu → Log Current Status 클릭
   Console에서 상태 확인
```

#### Step 6: 정상 작동 테스트
```
1. Test Mode = OFF
2. Scene View에서 TargetTransform 선택
3. Rotate Tool (E)로 회전:
   - X축 회전 → link4가 반대로 회전
   - Y축 회전 → link6가 같은 방향 회전
```

### 방법 2: 기존 컨트롤러 디버깅

#### 진단 스크립트 실행
```cs
// Console 창에서 확인할 사항
1. Play Mode 시작
2. rb10_1300e 선택
3. OptimizedRB10IKController → Context Menu → Log Debug Info
4. 다음 확인:
   - Force Override: ENABLED 인지
   - 실제 Delta 값이 변하는지
   - Link4, Link6 Target 값이 변하는지
```

## 🔍 검증 체크리스트

### 1. GameObject 구조 확인
```
rb10_1300e (또는 Robot Root)
├── link0
├── link1
├── link2
├── link3
├── link4  ← 이것이 있어야 함
├── link5
└── link6  ← 이것이 있어야 함
```

### 2. ArticulationBody 확인
```
link4와 link6에 ArticulationBody 컴포넌트가 있는지 확인
- Joint Type = Revolute Joint
- XDrive가 설정되어 있는지
```

### 3. Transform 직접 확인
```
Play Mode에서:
1. Hierarchy에서 link4 선택
2. Inspector의 Transform → Rotation → X 값 확인
3. TargetTransform 회전시 이 값이 변하는지 확인
```

## 💡 자주 발생하는 문제

### 문제 1: "Found TargetTransform but joints not moving"
**원인**: Transform은 찾았지만 적용이 안됨
**해결**: 
- Test Mode로 수동 회전 테스트
- ArticulationBody의 Lock 상태 확인

### 문제 2: "Link4/Link6 not found"
**원인**: GameObject 이름이 다름
**해결**:
- Hierarchy에서 실제 이름 확인
- 스크립트에서 직접 드래그 앤 드롭으로 할당

### 문제 3: "Rotations apply but snap back"
**원인**: 다른 스크립트가 덮어쓰기
**해결**: 
- 모든 다른 IK 스크립트 비활성화
- LateUpdate에서 적용하도록 수정

## 📊 성공 확인

정상 작동시 Console 출력:
```
[RB10Direct] Target: X=0.0° Y=45.0° | Delta: ΔX=0.0° ΔY=0.0° | Applied: L4=0.0° L6=0.0°
[RB10Direct] Target: X=30.0° Y=45.0° | Delta: ΔX=30.0° ΔY=0.0° | Applied: L4=-60.0° L6=0.0°
[RB10Direct] Target: X=0.0° Y=90.0° | Delta: ΔX=0.0° ΔY=45.0° | Applied: L4=0.0° L6=90.0°
```

## 🚀 빠른 해결법

### 가장 간단한 테스트:
```cs
1. 새 스크립트(RB10DirectRotationController) 추가
2. Play Mode
3. Test Mode ON
4. 슬라이더로 수동 회전
5. 작동하면 → TargetTransform 연결 문제
6. 안 작동하면 → Unity 설정 문제
```

## 📝 최종 점검

✅ RB10DirectRotationController 활성화됨  
✅ 다른 IK 컨트롤러들 비활성화됨  
✅ Console에 에러 없음  
✅ Test Mode에서 수동 회전 작동함  
✅ TargetTransform 회전이 link4, link6에 반영됨  

이 모든 것이 확인되면 정상 작동해야 합니다!