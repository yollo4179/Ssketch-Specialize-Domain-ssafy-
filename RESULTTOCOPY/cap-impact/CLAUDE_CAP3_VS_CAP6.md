# Claude handoff: Backfill cap 3 vs 6 impact

## 목적

즉시 송신을 유지하면서 Backfill 상한 3과 6을 비교했다. 확인 항목은 (1) 최대 8개 입력 batch 때문에 새 입력의 첫 송신이 다음 batch로 밀리는지, (2) 로컬 예측 재조정 로그의 횟수와 보정 거리다.

## 실험 조건

- 조건별 3회, 각 실행은 호스트 12,407틱, 게스트 3명이다. 조건당 호스트 구간은 총 37,221틱, 게스트 입력 슬롯은 111,663개다.
- 로컬 C++ 중계 서버 1개, Unity 호스트 1개, 렌더링 게스트 3개를 한 PC에서 실행했다.
- 리드 2와 3 각각, 게스트 1600×900 창, `vSyncCount=0`, `Application.targetFrameRate=60`, 즉시 송신을 고정했다. cap 3 실험은 cap 6과 같은 runner와 입력 trace를 사용했다.
- cap 3은 기존 즉시 송신 실행 assembly의 Backfill 상수만 Mono.Cecil로 6에서 3으로 바꾼 임시 변형이다. 제품 소스는 수정하지 않았다. 실험 뒤 런타임 `Assembly-CSharp.dll`을 복구했고 SHA-256은 `3DB0DE3D59E737A0BB891BA3B356AF60A68DE53464A7FF2363DCAB2C4E4D4951`로 원본과 일치했다.
- cap 3 각 실행은 완료 표식, 12,407틱, 게스트 60fps 설정, 즉시 송신, trace drop 0을 검사했다. 여섯 실행 모두 통과했다.

## 결과

| 리드 | 상한 | 실행 | 생성 입력 수 | cap 8 때문에 첫 송신 지연 | 로그된 부드러운 보정 >2cm | 111,663 슬롯당 | 보정 거리 p50 / p95 |
|---:|---:|---:|---:|---:|---:|---:|---:|
| 2 | 3 | 3 | 106,057 | **0** | 2,097 | 1.878% | 0.067m / 0.178m |
| 2 | 6 | 3 | 111,636 | **0** | 176 | 0.158% | 0.086m / 0.274m |
| 3 | 3 | 3 | 108,652 | **0** | 1,227 | 1.099% | 0.067m / 0.176m |
| 3 | 6 | 3 | 111,650 | **0** | 175 | 0.157% | 0.069m / 0.262m |

첫 송신 지연은 cap 8 선택 때문에 첫 batch에서 빠졌지만 이후 batch에서 송신된 명령의 수로 정의했다. 모든 조건에서 0건이었다. 8개가 실린 batch는 cap 3 리드 2/3에서 각각 2,384 / 1,401개, cap 6에서 0 / 16개 관찰됐다. batch가 8개로 찼다는 사실 자체는 새 입력의 첫 송신 지연을 뜻하지 않는다. 각 조건의 첫 송신 지연 분포는 p50 0.202–0.213ms, p95 0.364–0.399ms였다.

재조정 결과는 **전체 재조정 횟수가 아니다.** `HostAuthorityLocalCharacter`는 Debug 빌드에서 authoritative teleport 또는 보정 거리 0.02m 초과일 때만 `[guest-reconcile]` 행을 기록한다. 따라서 표에는 기록된 부드러운 보정(거리 >2cm)만 세었고, 2cm 이하 이벤트는 포함하지 않았다. 로그된 teleport/snap도 별도로 관찰됐다: cap 3 리드 2/3은 15/12건, cap 6은 9/9건. 부드러운 거리 p50/p95에서 teleport/snap은 제외했다.

cap 3 실행에서 >2cm 부드러운 보정 횟수가 cap 6보다 높았다. 반복별 cap 3 결과는 변동이 컸다(리드 2: 110, 1,126, 861건; 리드 3: 106, 93, 1,028건). cap 6은 리드 2에서 59, 60, 57건, 리드 3에서 60, 64, 51건이었다. cap 6에서 로그된 이벤트의 횟수는 낮지만, **전체 `ReconcileCount`와 모든 보정 거리 분포는 이 로그만으로 확정할 수 없다.**

## 해석 / 채택 판단

- 로컬 60fps 즉시 송신 실행에서 Backfill 상한 6 때문에 8개 batch가 새 입력의 첫 송신을 밀어낸 사례는 관찰되지 않았다. 그래서 현재 자료는 상한 6의 이 특정 부작용을 뒷받침하지 않는다.
- 기록된 2cm 초과 부드러운 보정은 cap 6이 cap 3보다 적었다. 방향은 일관되지만 cap 3의 반복 간 변동이 크고, 2cm 이하 재조정은 빠져 있다. 이것만으로 모든 환경에서 cap 6이 더 낫다고 일반화하지 않는다.
- **기본값 채택 전 남은 계측:** 측정 구간 동안의 실제 `ReconcileCount` 증가량, 보정 거리 합/평균/p50/p95/최대, teleport 횟수를 주기 로그로 남겨 동일한 3회 비교를 다시 집계한다. 기존 공개 `ReconcileCount`와 `LastCorrectionDistance`를 1초 진단 로그에 넣으면 전체 횟수와 직전 보정 거리는 확보할 수 있지만 분포를 내려면 거리 histogram 또는 별도 표본이 필요하다.

## Claude가 참고할 산출물

- 전체 run/guest별 집계와 거리 분포: `summary.json`
- Claude 전달 폴더 안의 원자료 발췌: `raw/`. 실행별 호스트 측정 경계, 게스트 설정/경계 로그, F10 구간의 `created`/`sent` 행, 2cm 초과 `guest-reconcile` 행을 담았다.
- 저장소 내 전체 원본 run 로그: `../../Client/Build/fallback-arrival/cap-impact-suite/` 및 `../../Client/Build/fallback-arrival/rendering-control-suite/`
- 집계 스크립트: `../analysis/compare-cap-impact.cjs`
- cap 3 임시 assembly 생성 및 실행 스크립트: `../../Client/Build/fallback-arrival/cap-impact-suite/prepare-cap3-immediate.ps1`, `run-cap3-suite.ps1`
