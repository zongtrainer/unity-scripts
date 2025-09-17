# Render Graph Migration Guide

## 경고 메시지
```
The project currently uses the compatibility mode where the Render Graph API is disabled. 
Support for this mode will be removed in future Unity versions.
```

## 해결 방법

### 옵션 1: Render Graph 활성화 (권장)
1. **Edit > Project Settings > Graphics** 열기
2. **Scriptable Render Pipeline Settings** 섹션 찾기
3. **Render Graph** 옵션을 **Enabled** 로 변경
4. Unity Editor 재시작

### 옵션 2: 호환성 모드 유지 (임시)
현재는 호환성 모드로 작동하지만 향후 Unity 버전에서는 지원이 중단됩니다.

1. 경고를 무시하고 현재 상태 유지
2. 향후 Unity 업데이트 전에 마이그레이션 계획 수립

### 옵션 3: URP Asset 재설정
1. **Project Settings > Graphics** 열기
2. **Scriptable Render Pipeline Settings** 에서 현재 URP Asset 확인
3. 새로운 URP Asset 생성:
   - **Assets > Create > Rendering > Universal Render Pipeline > Pipeline Asset**
4. 새 Asset을 Graphics Settings에 할당
5. Render Graph 활성화

## 주의사항
- Render Graph를 활성화하면 일부 커스텀 렌더 패스가 작동하지 않을 수 있습니다
- 프로젝트의 모든 렌더 기능을 테스트해야 합니다
- 백업을 먼저 수행하는 것을 권장합니다

## 테스트 체크리스트
- [ ] 기본 렌더링 정상 작동
- [ ] 포스트 프로세싱 효과 확인
- [ ] 커스텀 셰이더 동작 확인
- [ ] 성능 비교 테스트