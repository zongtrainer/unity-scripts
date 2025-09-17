# TargetTransform Smoothing Setup Guide

## Overview
트래커와 연결된 TargetTransform의 움직임이 너무 민감할 때, 이를 부드럽고 안정적으로 만들기 위한 스무딩 시스템입니다.

## 문제 해결
- **해결된 문제**: 트래커 입력의 지터(떨림)와 과도한 민감도
- **주요 기능**: 다양한 스무딩 알고리즘과 적응형 필터링
- **결과**: 안정적이고 부드러운 로봇 움직임

## 시스템 구성

### 1. TargetTransformSmoother
메인 스무딩 컴포넌트 - 실제 필터링 수행

### 2. SmoothingPresetManager  
프리셋 관리자 - 쉬운 설정 변경

## 빠른 설정 가이드

### Step 1: 컴포넌트 추가
1. TargetTransform GameObject 선택
2. 다음 컴포넌트 추가:
   - `TargetTransformSmoother`
   - `SmoothingPresetManager`

### Step 2: 기본 설정
```
TargetTransformSmoother:
- Target Transform: [자동 감지됨]
- Input Source: [트래커 GameObject 할당]
- Smoothing Mode: ExponentialMovingAverage (권장)
```

### Step 3: 프리셋 선택
```
SmoothingPresetManager:
- Current Preset: Balanced (권장 시작점)
- Auto Apply On Start: ✓
```

## 프리셋 설명

### 🎯 권장 프리셋

#### **Balanced** (균형잡힌 설정)
- 대부분의 상황에 적합
- 적당한 반응성과 안정성
- 지터 감소 포함

#### **Heavy** (강한 스무딩)
- 매우 떨리는 입력에 적합
- 느리지만 매우 부드러운 움직임
- 정밀 작업에 적합

#### **Light** (가벼운 스무딩)
- 빠른 반응이 필요할 때
- 약간의 지터는 허용
- 실시간 추적에 적합

### 전체 프리셋 목록
| 프리셋 | 용도 | 반응성 | 안정성 |
|--------|------|---------|---------|
| None | 스무딩 없음 | ⭐⭐⭐⭐⭐ | ⭐ |
| Minimal | 최소 스무딩 | ⭐⭐⭐⭐ | ⭐⭐ |
| Light | 가벼운 스무딩 | ⭐⭐⭐ | ⭐⭐⭐ |
| **Balanced** | **균형 (권장)** | **⭐⭐⭐** | **⭐⭐⭐⭐** |
| Heavy | 강한 스무딩 | ⭐⭐ | ⭐⭐⭐⭐ |
| UltraSmooth | 최대 스무딩 | ⭐ | ⭐⭐⭐⭐⭐ |
| Precision | 정밀 작업 | ⭐⭐ | ⭐⭐⭐⭐ |
| Fast | 빠른 움직임 | ⭐⭐⭐⭐ | ⭐⭐ |

## 세부 설정 조정

### Position 스무딩 조정
```csharp
Position Smoothing:
- Smoothing Factor: 0.15 (낮을수록 부드러움)
- Dead Zone: 0.005m (작은 움직임 무시)
- Max Delta: 0.1m (프레임당 최대 이동)
```

**조정 가이드**:
- 너무 떨림 → Smoothing Factor 감소 (0.05-0.1)
- 너무 느림 → Smoothing Factor 증가 (0.2-0.4)
- 미세한 떨림 → Dead Zone 증가 (0.01-0.02)

### Rotation 스무딩 조정
```csharp
Rotation Smoothing:
- Smoothing Factor: 0.2 (낮을수록 부드러움)
- Dead Zone: 0.5° (작은 회전 무시)
- Max Delta: 10°/frame (프레임당 최대 회전)
```

**조정 가이드**:
- 회전 떨림 → Smoothing Factor 감소
- 반응 느림 → Max Delta 증가

## 스무딩 알고리즘

### 1. **ExponentialMovingAverage** (권장)
- 지수 이동 평균
- 최근 값에 더 많은 가중치
- 균형잡힌 성능

### 2. **KalmanFilter** (정밀)
- 고급 노이즈 필터링
- 예측 기반 스무딩
- CPU 사용량 높음

### 3. **MovingAverage** (안정적)
- 단순 이동 평균
- 매우 부드러운 결과
- 지연 시간 있음

### 4. **AdaptiveSmoothing** (동적)
- 속도 기반 적응형
- 느릴 때 강한 스무딩
- 빠를 때 약한 스무딩

## 실시간 조정

### 런타임 중 조정
1. Play 모드에서 Inspector 열기
2. SmoothingPresetManager 컴포넌트:
   - **Quick Smoothing Level**: 슬라이더로 즉시 조정
   - **Global Intensity**: 전체 스무딩 강도
   - **Position/Rotation Sensitivity**: 민감도 조정

### 컨텍스트 메뉴 사용
Inspector에서 우클릭:
- "Apply Light Smoothing" - 가벼운 스무딩
- "Apply Balanced Smoothing" - 균형 스무딩
- "Apply Heavy Smoothing" - 강한 스무딩
- "Cycle Presets" - 프리셋 순환

## 문제 해결

### 🔧 여전히 떨림이 심할 때
```
1. Heavy 또는 UltraSmooth 프리셋 사용
2. Smoothing Factor를 0.05까지 감소
3. Dead Zone을 0.01-0.02로 증가
4. Jitter Reduction 활성화 확인
5. KalmanFilter 모드 시도
```

### 🔧 반응이 너무 느릴 때
```
1. Light 또는 Fast 프리셋 사용
2. Smoothing Factor를 0.3-0.5로 증가
3. Dead Zone을 0.001-0.003으로 감소
4. Max Delta 값 증가
5. LinearInterpolation 모드 시도
```

### 🔧 특정 상황별 설정

**VR 트래킹 (일반)**:
- Preset: Balanced
- Jitter Reduction: ON
- Dead Zone: 0.005m / 0.5°

**정밀 작업 (수술 시뮬레이션 등)**:
- Preset: Precision
- Mode: KalmanFilter
- Dead Zone: 0.002m / 0.2°

**빠른 동작 (스포츠 등)**:
- Preset: Fast
- Mode: AdaptiveSmoothing
- Max Delta: 높게 설정

**매우 노이즈가 많은 환경**:
- Preset: UltraSmooth
- Mode: KalmanFilter
- Average Samples: 20-30

## 고급 설정

### Jitter 감지 및 제거
```
Jitter Reduction:
- Enable: ✓
- Threshold: 0.01 (지터로 판단할 변화량)
- Window Size: 5 (연속 샘플 수)
```

### 적응형 스무딩
```
Adaptive Smoothing:
- Low Velocity Threshold: 0.05 m/s
- High Velocity Threshold: 1.0 m/s
- Low Velocity Smoothing: 0.05 (강함)
- High Velocity Smoothing: 0.5 (약함)
```

### 범위 제한
```
Output Limits:
- Clamp Position: ✓ (작업 공간 제한)
- Position Bounds: 설정된 영역
- Clamp Rotation: ✓ (각도 제한)
- Min/Max Rotation: -180° to 180°
```

## 성능 최적화

### CPU 사용량 줄이기
1. MovingAverage 대신 LinearInterpolation 사용
2. Average Samples를 10 이하로 설정
3. Jitter Reduction 비활성화 (필요 없으면)

### 품질 우선
1. KalmanFilter 모드 사용
2. Average Samples 20-30
3. Jitter Reduction 활성화

## 테스트 방법

### 스무딩 효과 확인
1. Play 모드 진입
2. Scene 뷰에서 Gizmos 활성화
3. 확인 사항:
   - 녹색 구체: 스무딩된 위치
   - 빨간 구체: 원본 입력
   - 노란 선: 입력과 출력 차이

### 설정 테스트
1. Inspector → 우클릭
2. "Test Smoothing Modes" 실행
3. 콘솔에서 각 모드별 효과 확인

## 통합 체크리스트

- [ ] TargetTransformSmoother 추가됨
- [ ] SmoothingPresetManager 추가됨
- [ ] Input Source 연결됨 (트래커)
- [ ] 적절한 프리셋 선택됨
- [ ] Position/Rotation 스무딩 활성화됨
- [ ] Dead Zone 값 조정됨
- [ ] Jitter Reduction 설정됨
- [ ] 테스트 완료

## 추가 팁

1. **시작은 Balanced 프리셋으로** - 대부분의 경우 충분
2. **실시간 조정 활용** - Play 모드에서 값 조정
3. **Debug 시각화 사용** - Gizmos로 효과 확인
4. **점진적 조정** - 한 번에 하나씩 변경
5. **프리셋 저장** - Custom 프리셋으로 저장 가능

스무딩 시스템이 제대로 설정되면 TargetTransform의 움직임이 훨씬 부드럽고 안정적으로 변합니다.