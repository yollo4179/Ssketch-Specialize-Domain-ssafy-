# 입력 tick backfill 적용 후 러버밴딩 로그 분석

- 분석일: 2026-09-18
- 브랜치: `fix/resolve-rubber-banding`
- 신규 로그: `Client/Build/host.log`, `guest2.log`, `guest3.log`, `guest4.log`
- 비교 로그: 바탕화면 `DOCS`의 이전 `guest2`/`host` 로그
- 빌드 확인: `Assembly-CSharp.dll` 수정 시각 15:35, 신규 로그 시작 15:36

## 1. 결론

중간 입력 tick backfill 수정은 신규 빌드에 포함됐다. 자기 화면에서 발생하는 일반 위치
보정은 감소했지만 완전히 없어지지는 않았다. 신규 `guest2`와 `guest3`의 일반 보정 125건은
모두 호스트의 같은 tick 또는 직전 tick fallback과 일치했다.

상대 화면에서 내 캐릭터가 끊겨 보이는 현상은 로컬 prediction/reconciliation과 다른
`HostAuthorityRemoteCharacter` 경로에서 발생한다. 현재 로그에는 원격 스냅샷 도착 간격과
보간/외삽 상태가 없어 직접 확정할 수는 없지만, 코드상 수신 시각 기반 보간과 상세 로그
부하가 스냅샷을 같은 프레임에 몰리게 할 가능성이 높다.

## 2. 로컬 보정 전후 비교

일반 이동의 `mode=smooth`만 집계했으며 순간이동은 제외했다.

| 실행 | 일반 보정 | 관찰 구간 | 초당 보정 | 평균 거리 | 중앙값 | 95백분위 | 최대 |
|---|---:|---:|---:|---:|---:|---:|---:|
| 이전 guest2 | 179건 | 130.38초 | 1.365회 | 0.063m | 0.066m | 0.067m | 0.133m |
| 신규 guest2 | 59건 | 100.99초 | 0.574회 | 0.052m | 0.051m | 0.102m | 0.172m |
| 신규 guest3 | 66건 | 55.59초 | 1.169회 | 0.049m | 0.051m | 0.081m | 0.105m |

이전 guest2와 신규 guest2를 비교하면 보정 빈도는 약 58% 감소했고 평균·중앙값도 작아졌다.
신규 guest3은 이전 guest2보다 약 14% 낮은 빈도다. 다만 신규 guest2에서는 드물게
10~17cm 보정이 남아 있어 작은 보정만 줄고 큰 꼬리 구간은 완전히 제거되지 않았다.

## 3. 잔여 보정과 호스트 fallback의 관계

| 로그 | 일반 보정 | 같은 ack tick fallback | 직전 tick만 fallback | ±2 tick 안에 fallback 없음 |
|---|---:|---:|---:|---:|
| guest2 | 59 | 30 | 29 | 0 |
| guest3 | 66 | 35 | 31 | 0 |

스냅샷은 30Hz이고 물리는 60Hz이므로 홀수 tick fallback이 다음 짝수 tick 스냅샷의 보정으로
나타날 수 있다. 잔여 로컬 러버밴딩의 직접 원인은 여전히 권위 호스트가 정확한 tick 입력을
받지 못해 이전 입력 또는 중립 입력으로 확정한 것이다.

## 4. 신규 호스트 fallback 통계

| Entity | 관찰 tick | Received | Held | Neutral | fallback 비율 | 이동 중 Held |
|---:|---:|---:|---:|---:|---:|---:|
| 1 (호스트) | 12,667 | 9,787 | 2,857 | 23 | 22.74% | 10 |
| 2 (guest2) | 12,667 | 10,420 | 2,075 | 172 | 17.74% | 800 |
| 3 (guest3) | 12,338 | 9,753 | 2,385 | 200 | 20.95% | 538 |
| 4 (guest4) | 12,668 | 9,839 | 2,495 | 334 | 22.33% | 0 |

이전 실행과 비교하면 entity 2는 19.13%에서 17.74%, entity 3은 25.16%에서 20.95%,
entity 4는 35.29%에서 22.33%로 감소했다. entity 1은 8.77%에서 22.74%로 증가했지만
이동 중 HeldFallback은 10건뿐이고 대부분 정지 입력이었다.

guest2와 guest3에는 이동 중 fallback이 남아 있다. HeldFallback은 직전 이동을 계속하므로
직선 이동에서는 눈에 잘 띄지 않지만 방향 전환 시 이전 방향으로 한두 tick 더 진행한 뒤
새 방향으로 바뀔 수 있다. 로컬 prediction은 이를 숨겼다가 확정 스냅샷으로 보정하고,
다른 클라이언트는 호스트가 확정한 궤적을 그대로 보게 된다.

## 5. 상대 화면 끊김의 별도 경로

상대 캐릭터는 로컬 prediction/reconciliation을 사용하지 않는다.

```text
호스트 60Hz 물리
  -> 2 tick마다 30Hz snapshot 전송
  -> 수신 클라이언트 Update에서 UDP queue pump
  -> snapshot에 로컬 ReceivedAt 기록
  -> 80ms 과거 위치 보간
  -> 최신 snapshot 이후 최대 150ms 외삽
```

현재 `HostSnapshotBuffer`는 `HostTick`을 순서 판정에만 사용하고 보간 시간축에는 수신 측의
`ReceivedAt`을 사용한다. UDP pump는 한 프레임에 최대 200개 메시지를 처리한다. 여러
스냅샷이 같은 Unity 프레임에 처리되면 `Time.unscaledTime`이 같아질 수 있고,
`Normalize()`는 시간 간격이 0 이하일 때 `t=1`을 반환한다.

따라서 다음 현상이 가능하다.

```text
정상 보간
  -> 호스트 프레임 정체 또는 네트워크 burst
  -> 스냅샷 두 개 이상이 같은 수신 프레임에 처리됨
  -> 두 상태 사이의 시간 폭이 0이 되어 최신 위치로 즉시 이동
  -> 다음 snapshot 전까지 외삽
```

이 경로는 “내 화면은 부드러운데 상대 화면의 내 캐릭터만 간헐적으로 끊김”과 일치한다.
다만 현재 로그에는 `ReceivedAt` 간격이나 `t > 1` 비율이 없어 아직 코드 기반 가설이다.

## 6. 계측 로그 자체의 영향

신규 host 로그에는 전체 11,417개의 fallback 이벤트가 있고 파일 크기는 22,389,469바이트다.
이벤트 하나당 약 1,961바이트이며 매 이벤트에 Unity 전체 스택 트레이스가 붙는다.

월드 5에서는 211.12초 동안 10,541건, 초당 약 49.9건과 약 98KB의 텍스트를 기록했다.
`FixedUpdate`에서 반복되는 스택 생성과 파일 출력은 호스트 프레임 정체를 만들고, 30Hz
스냅샷이 한 렌더 프레임에 몰려 송수신되는 현상을 증폭할 수 있다. 따라서 이 상세 로그가
활성화된 상태의 원격 부드러움은 최종 성능으로 판단하면 안 된다.

## 7. 다음 실행에서 추가할 저비용 지표

fallback을 매 tick 출력하지 말고 1초 단위 집계와 no-stacktrace 출력으로 바꾼다.

| 위치 | 1초 집계 값 | 판정 목적 |
|---|---|---|
| 호스트 입력 | entity별 Received/Held/Neutral, 이동 중 fallback | 잔여 입력 확정 오류 |
| 호스트 snapshot | 전송 수, 같은 렌더 프레임 전송 수, hostTick 간격 | 호스트 프레임 정체·burst |
| 수신 snapshot | 수신 수, 도착 간격 avg/p95/max, 같은 frame 수신 수 | 네트워크 및 pump burst |
| 원격 렌더 | 보간 프레임, `t > 1` 외삽 프레임, 150ms 제한 도달 | 화면 끊김 직접 측정 |
| 화면 이동 | entity별 프레임 위치 변화 avg/p95/max | 실제 보이는 순간 이동 크기 |

## 8. 다음 실행 절차와 판정

1. 상세 fallback 로그를 경량 집계 로그로 교체한다.
2. 원격 snapshot·보간 지표를 추가한다.
3. 호스트와 guest2~4를 각각 별도 로그 파일로 실행한다.
4. 한 명은 좌우 왕복과 급격한 방향 전환을 반복하고 다른 화면에서 그 캐릭터를 관찰한다.
5. 끊긴 시각의 `sameFrameSnapshots`, 도착 간격, 외삽 비율, 이동 중 fallback을 비교한다.

| 결과 | 다음 수정 방향 |
|---|---|
| 같은 frame snapshot 또는 도착 간격 분산이 큼 | `HostTick` 기반의 단조로운 재생 시간축과 jitter buffer 적용 |
| 외삽 비율·150ms 도달이 큼 | snapshot 전달 지연과 호스트 프레임 정체 우선 해결 |
| 방향 전환 직전 이동 중 fallback이 반복 | 입력 lead/도착 마감과 호스트 처리 순서 보완 |
| 경량 로그에서 현상이 사라짐 | 기존 상세 로그 부하가 주요 증폭 원인 |

## 9. 이번 로그의 범위

- `NullReferenceException`, `MissingReferenceException`, `ArgumentException`은 발견되지 않았다.
- 각 프로세스에 미처리 packet 로그가 1건씩 있으나 현재 이동 packet과 직접 연결된 근거는 없다.
- 신규 빌드의 평균 렌더 FPS는 보정 이벤트 구간 기준 guest2 약 91.4, guest3 약 78.8이었다.
- 현재 자료만으로 원격 보간 문제를 확정할 수는 없다. 다음 실행에서 위 지표를 추가해야 한다.

## 10. 원격 렌더 계측 적용

`HostAuthorityRemoteCharacter`에 엔티티별 1초 집계 로그를 추가했다. 캐릭터 위치와 보간
결과는 변경하지 않고 이미 결정된 snapshot과 화면 위치를 관찰하기만 한다.

```text
[rubber-banding][remote-render]
```

| 필드 | 의미 | 정상 기대값 |
|---|---|---|
| `snapshots` | 1초 동안 관찰한 새 snapshot | 약 30 |
| `arrivalAvgMs` | 평균 도착 간격 | 약 33ms |
| `arrivalP95Ms`, `arrivalMaxMs` | 도착 지터와 긴 공백 | 낮을수록 좋음 |
| `sameArrival` | 같은 수신 시각으로 들어온 연속 snapshot | 0 |
| `tickGapMax` | 연속 snapshot의 최대 host tick 차이 | snapshot stride 기준 2 |
| `interpolation` | 앞뒤 상태 사이를 정상 보간한 frame | 대부분의 frame |
| `extrapolation` | 최신 상태보다 미래를 추정한 frame | 적을수록 좋음 |
| `extrapolationCapped` | 150ms 외삽 상한에 걸린 frame | 0 |
| `oldestHeld` | 버퍼가 부족해 가장 오래된 위치에 고정된 frame | 0 |
| `zeroSpan` | 보간 상태 두 개의 수신 시각 차이가 0인 frame | 0 |
| `movingFrozen` | 권위 속도는 있는데 화면 이동이 1mm 이하인 frame | 0에 가까움 |
| `visualStepAvgCm`, `visualStepMaxCm` | 프레임당 평균·최대 화면 이동 거리 | 최대값이 반복적으로 튀지 않아야 함 |

한 Update에서 여러 snapshot이 처리되는 경우를 놓치지 않도록 최신값 하나만 보는 대신
8칸 snapshot 버퍼에 남은 새 항목을 오래된 순서로 모두 집계한다. `guest-reconcile`,
`host-input`, `remote-render`는 stack trace 없이 출력해 진단 로그가 프레임을 흔드는 영향을
줄였다.

## 11. 수신·렌더 진단으로 확인한 수정 전 원인

수정 전 4클라이언트 로그(`*-before-tick-interpolation-20260918-165436.log`)에서 소켓은
대체로 30Hz 주기를 유지했지만 Unity pump가 한 프레임에 여러 snapshot을 처리했다.
연속 snapshot의 `tickGapMax`는 정상 stride인 2였으므로 일반적인 packet 유실이 원인은
아니었다. 문제 클라이언트에서는 다음과 같은 큰 화면 이동이 반복됐다.

```text
step=72.88cm, fromTick=..., toTick=..., t=3.409
step=73.47cm, fromTick=..., toTick=..., t=2.401
```

기존 보간은 각 snapshot의 로컬 `ReceivedAt` 차이를 시간 폭으로 사용했다. 같은 pump에서
snapshot이 몰리면 호스트상 2tick(33.3ms) 간격인 상태가 로컬에서는 8~16ms 간격으로
기록됐다. 화면 시계는 정상 속도로 진행하는데 보간 구간만 짧아져 `t`가 2~3을 넘었고,
그 결과 두 호스트 상태 사이를 몇 배 빠르게 재생했다. 이것이 상대 화면에서 보인
“뒤로 끌렸다가 앞으로 튀는” 현상의 직접 원인이다.

## 12. HostTick 시간축 수정

원격 화면 시계를 packet 도착 시각과 분리했다.

```text
세션 EstimatedHostTick
  -> 로컬 프레임 시간으로 소수 tick을 연속 진행
  -> 80ms에 해당하는 tick만큼 과거를 renderTick으로 선택
  -> HostSnapshotBuffer를 HostTick 기준으로 샘플링
  -> 최신 HostTick 이후일 때만 실제 외삽
```

- `HostSnapshotBuffer.TrySampleHostTick`: `HostAuthorityModels.cs`
- `HostTickRenderClock`: `HostAuthorityModels.cs`
- 실제 적용: `HostAuthorityRemoteCharacter.LateUpdate`
- 세션 시계 전달: `HostAuthorityCharacterSpawner`

`HostTickRenderClock`은 세션의 정수 tick 사이를 로컬 프레임 시간으로 연속 진행한다.
정수 내림으로 생기는 1tick 이내 차이는 무시하고, 작은 시계 오차는 초당 최대 2tick만
보정한다. 0.5초 이상 벌어진 월드 전환·재동기화만 즉시 맞춘다. uint wrap-around도
현재 render tick에 가장 가까운 연속 값으로 펼쳐 처리한다.

외삽 시간도 `renderTime - ReceivedAt`이 아니라 `(renderTick - latestHostTick) / SimulationHz`
로 계산한다. 따라서 Unity pump가 늦게 실행됐다는 이유만으로 외삽 시간이 늘어나지 않는다.

## 13. 수정 전후 동일 이동 구간 비교

수정 후 로그는 `*-after-hosttick-20260918-172004.log`이다. 로딩과 결투장 전환을 제외하고,
entity 4가 약 21초 동안 연속 이동한 구간을 비교했다.

| 구분 | 관찰 클라이언트 | 평균 FPS | arrival p95 | sameArrival | 외삽 frame | movingFrozen | 평균 step | 최대 step | 25cm 이상 step |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 수정 전 | host 이름 로그 | 45.7 | 69.1ms | 28 | 3/971 | 7 | 7.92cm | **73.47cm** | **37회** |
| 수정 전 | guest3 | 48.0 | 54.1ms | 16 | 0/1,023 | 7 | 7.50cm | 24.91cm | 0회 |
| 수정 후 | guest3 | 41.7 | 65.7ms | **76** | 1/887 | 0 | 8.71cm | **23.06cm** | **0회** |
| 수정 후 | guest4 | 42.5 | 63.9ms | **67** | 1/861 | 0 | 8.63cm | **21.32cm** | **0회** |

수정 후가 FPS는 더 낮고 같은 pump에서 처리된 snapshot 수는 더 많았다. 그럼에도 두 관찰
클라이언트 모두 25cm 이상 큰 step이 0회였다. `tickGapMax=2`도 전후 동일했다. 따라서
개선은 packet 유실이나 실행 환경이 좋아진 결과가 아니라 HostTick 시간축 적용의 결과로
판단한다.

수정 전 큰 step 37회 중 `t > 1`로 기록된 최악 구간은 최대 `t=3.409`였다. 수정 후 동일
이동 구간에는 large-step 로그 자체가 없었다. 별도의 두 번째 이동 구간에서 28.41cm step이
한 번 있었으며, 이는 실제 snapshot 공백으로 37.4ms 외삽한 경우(`t=2.122`)였다.

## 14. fallback과 로컬 reconciliation 비교

동일 21초 구간에서 entity 4의 호스트 입력 fallback은 다음과 같다.

| 구분 | fallback | 60Hz tick 대비 | 이동 입력 fallback |
|---|---:|---:|---:|
| 수정 전 | 182 | 14.4% | 134 |
| 수정 후 | 233 | 18.5% | 207 |

fallback은 오히려 증가했지만 원격 화면의 25cm 이상 step은 37회에서 0회로 줄었다. 따라서
fallback은 방향 전환 궤적을 다소 부자연스럽게 만들 수 있는 별도 문제이지만, 이번에 관찰한
큰 순간 가속의 직접 원인은 아니었다.

로컬 entity 4의 reconciliation은 수정 전 10회, 수정 후 31회였다. 평균 보정 거리는
5.16cm에서 4.49cm로 감소했고 최대는 5.70cm에서 10.40cm로 증가했다. 모든 보정은
`smooth`였고 `distance-snap`은 0회였다. 즉 로컬 캐릭터가 즉시 확정 위치로 순간이동한
사례는 없으며 기존 0.15초 visual offset 감쇠가 적용됐다.

## 15. 결투장 이후와 남은 현상

월드 전환 시각 약 169초에는 캐릭터들이 40m 떨어진 결투장 spawn으로 이동해 38~41m
step이 기록됐다. 이것은 의도된 위치 전환이므로 이동 러버밴딩 통계에서 제외했다.

전환 직후 안정화 구간을 제외한 결투장 이동에서는 최대 step이 관찰자별 약 30.41cm와
31.96cm였다. 이때 FPS는 약 37~41이고 large-step의 보간계수는 모두 `t <= 1`이었다.
기존처럼 packet 도착 간격을 압축 재생한 것이 아니라, 한 PC에서 비활성 창 4개를 동시에
실행한 낮은 FPS와 빠른 이동·점프가 합쳐진 프레임 간 이동이다.

추가로 한 비활성 클라이언트에서 정지 중 `tickGapMax=28`, `arrivalMax=701.8ms`가 한 번
관찰됐다. 해당 1초의 entity 4 화면 이동은 0cm였고 동일 이동 재현 구간에서는
`tickGapMax=2`였으므로 이번 끊김과 직접 연결되지는 않는다. 실제 여러 PC 환경에서도
반복된다면 네트워크 또는 비활성 창 scheduling을 별도로 조사해야 한다.

## 16. 최종 판정

- 수신 시각 기반 보간이 만든 급가속·되감기형 원격 러버밴딩: **해결 확인**
- 중간 입력 tick backfill: 유지, 서버 변경 없음
- 방향 전환 때의 HeldFallback: 일부 남음, 별도 최적화 대상
- 한 PC 4창의 저FPS 프레임 step: 남음, 네트워크 보간 문제와 구분 필요
- Unity EditMode 관련 테스트: develop 병합 후 **22/22 통과**
- 적용 커밋: `7c871d1d fix: 원격 캐릭터 러버밴딩 보간 안정화`
