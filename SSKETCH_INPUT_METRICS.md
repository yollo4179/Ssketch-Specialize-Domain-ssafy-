# SSketch 입력 소비율과 UDP 재전송 분석

Pre-Tick Pump를 적용한 동일 PC 4인 실행에서 게스트의 실제 입력 소비율은 **76.99% → 95.96%**로 높아졌다. 호스트가 이전 입력을 재사용한 Held fallback은 **18.81% → 3.37%**, 중립 입력으로 채운 Neutral fallback은 **4.20% → 0.67%**로 줄었다. 개선 후에도 실제 입력을 쓰지 못한 **1,497틱**이 남았다. 이 틱의 원인을 파악하려면 입력이 생성됐는지, 패킷에 실렸는지, 호스트에 언제 도착했는지, Resolve에서 어떤 값이 선택됐는지를 연결해야 한다.

## 호스트가 각 틱에 사용한 입력

9월 19일에 같은 PC에서 호스트 1개와 게스트 3개를 띄워 수동으로 비교했다. 수정 전은 Jump 조기 송신 빌드, 수정 후는 2001 입력 패킷을 Resolve 직전에 처리하는 Pre-Tick Pump 빌드다. 각 실행에서 네 명이 참가한 최종 월드의 유효하고 완결된 1초 요약 창을 합산했다. 수정 전은 170개 창, 수정 후는 204개 창이다. 부분 창과 이전 월드는 제외했고 최종 월드의 첫 완결 창은 포함했다. 별도의 고정 길이 워밍업을 잘라내지는 않았다.

표의 분모는 각 게스트에 대해 호스트가 확정한 틱 수다. 합계는 세 게스트의 건수와 틱 수를 각각 더해 계산했다.

| 빌드 | 게스트 | 호스트 틱 수 | 실제 입력 슬롯 | Held fallback 슬롯 | Neutral fallback 슬롯 |
| --- | --- | ---: | ---: | ---: | ---: |
| 수정 전 | Entity 2 | 10,310 | 8,047 (78.05%) | 1,842 (17.87%) | 421 (4.08%) |
| 수정 전 | Entity 3 | 10,310 | 7,945 (77.06%) | 1,920 (18.62%) | 445 (4.32%) |
| 수정 전 | Entity 4 | 10,310 | 7,821 (75.86%) | 2,056 (19.94%) | 433 (4.20%) |
| 수정 전 | 합계 | 30,930 | 23,813 (76.99%) | 5,818 (18.81%) | 1,299 (4.20%) |
| 수정 후 | Entity 2 | 12,354 | 11,789 (95.43%) | 475 (3.84%) | 90 (0.73%) |
| 수정 후 | Entity 3 | 12,354 | 11,804 (95.55%) | 446 (3.61%) | 104 (0.84%) |
| 수정 후 | Entity 4 | 12,354 | 11,972 (96.91%) | 329 (2.66%) | 53 (0.43%) |
| 수정 후 | 합계 | 37,062 | 35,565 (95.96%) | 1,250 (3.37%) | 247 (0.67%) |

Held는 이전 명령의 이동·조준·지속 버튼을 유지하며 Jump와 Fire 같은 단발 입력은 반복하지 않는다. 기본 한도는 연속 2틱이다. 이전에 적용한 입력이 없거나 Held 한도를 넘기면 Neutral이 선택된다. Neutral은 이동과 버튼을 중립으로 만들며 이전 입력이 있을 때는 마지막 조준 방향을 유지한다. 수정 후 **Held와 Neutral을 합친 최대 연속 fallback**은 Entity 2·3·4에서 각각 **18·14·20틱**이었다. 기존 요약은 연속 구간의 최댓값을 남겼고 구간별 길이, 평균, Held→Neutral 전환 건수는 남기지 않았다.

별도 9월 25일 2PC 실험의 블로그 기록에서는 경과 30~205초 사이의 완결 창 약 173.936초 동안 **30,633 / 31,308틱(97.8440%)**에 실제 입력이 적용됐다. 최초 삽입 시도 기준으로, 수신 경계에서 이미 stale이었던 비율은 게스트별 **2.0222~2.1752%**, 수신 시점에는 유효했지만 삽입할 때 stale이 된 비율은 **0.0096~0.0288%**였다. 위 전후 비교와 실행 환경과 창 선택 기준이 다르므로 이 수치는 2PC 실험 결과로 읽는다.

## 개선 후 남은 입력을 로그에서 추적한 결과

| 게스트 | 최초 삽입 시도 | 최초 삽입 stale | 수신 뒤 확정 경계가 전진한 stale | 대상 틱 확정 전 수신을 직접 확인 |
| --- | ---: | ---: | ---: | ---: |
| Entity 2 | 12,136 | 346 | 4 | 4 |
| Entity 3 | 12,080 | 275 | 17 | 13 |
| Entity 4 | 12,241 | 268 | 32 | 28 |
| 합계 | 36,457 | 889 (2.44%) | 53 (0.15%) | 45 (0.12%) |

백분율의 분모는 해당 실행에서 호스트가 관측한 고유 입력의 최초 삽입 시도다. 최초 삽입 시도는 호스트에서 처음 본 사본의 처리 기록이다. 클라이언트가 처음 보낸 사본인지, 재전송한 사본인지는 이 집계에서 식별할 수 없다.

`queuedBeforeResolveStale` 53건은 수신 큐 진입 시각과 삽입 직전의 마지막 Resolve 시각을 비교한 값이다. 그중 **45건**은 삽입 직전의 마지막 확정 틱이 바로 대상 틱이어서, **대상 틱 확정 전에 큐에 들어왔지만 삽입할 때는 이미 마감이 지난 경우**로 확인됐다. 나머지 8건은 삽입 전에 호스트가 이미 더 뒤의 틱까지 확정했다. 대상 틱 자체가 수신 전후 어느 쪽에서 확정됐는지는 이 기록으로 판정할 수 없다. 최초 삽입 stale 889건 중 실제로 수신 자체가 마감 뒤였던 입력의 전체 비율도 확정할 수 없다.

전체 입력 사본 삽입 시도 **78,517건** 중 **35,568건(45.30%)**은 버퍼에 받아들여졌고, **24,748건(31.52%)**은 버퍼에 남아 있던 동일 입력으로 판정됐으며, **18,201건(23.18%)**은 이미 확정된 틱을 대상으로 해 stale 처리됐다. 여기서 한 UDP 배치에 든 명령은 각각 한 건으로 센다. 수용은 삽입 시점의 결과이며, 실제 소비는 이후 Resolve에서 별도로 센다. 같은 틱의 입력 사본도 확정 뒤에 오면 stale 검사가 먼저 실행되므로 기존 Duplicate 수치에는 포함되지 않는다. 충돌, 유효성 검사 거절, 버퍼 용량 거절은 이 구간에서 각각 **0건** 기록됐다. 충돌 0건은 당시 버퍼에 남아 있던 입력과 비교한 결과에 한한다.

수정 전 로그에서는 fallback과 실제 입력의 차이를 직접 확인할 수 있었다. Entity 3의 3519틱과 Entity 2의 4996틱은 Neutral로, Entity 2의 6499틱은 Held로 확정됐다. 세 틱 모두 확정 뒤 Jump가 포함된 입력을 버퍼에 삽입하려다 stale로 거절했다. Held와 Neutral 모두 Jump를 발생시키지 않으므로 **세 사례에서 실제 입력의 Jump와 호스트에 적용된 입력이 달랐다.** 당시 기록으로 확인할 수 있는 시점은 삽입 시도다. 전체 fallback의 불일치율을 계산하는 데 필요한 전수 기록은 남아 있지 않다.

## 다음 계측에서 기록할 지표

고유 입력을 방·월드·권위 세대·플레이어·`InputTick`으로 식별한다. 각 입력에 클라이언트 생성, 원본 및 재전송 사본의 송신, 호스트 수신 큐 진입, 버퍼 삽입, 대상 틱 Resolve를 연결한다. 송신 스트림, 패킷 순번과 배치 내 명령 위치를 함께 남겨 하나의 명령이 여러 UDP 배치에 실리는 경우도 구분한다. 수신과 Resolve의 앞뒤는 같은 호스트의 단조 시각이나 이벤트 순서로 판정한다.

| 우선순위 | 지표 | 집계 기준과 분모 |
| --- | --- | --- |
| 1 | 미송신·미도착·지각 도착 | 생성했으나 어느 송신 패킷에도 실리지 않은 입력, 송신은 관측됐으나 호스트 수신 경계에서 어느 사본도 관측되지 않은 입력, 관측된 사본이 모두 대상 틱 Resolve 뒤에 도착한 입력을 각각 센다. 고유 생성 입력을 공통 분모로 쓰고, 송신 후 미도착률을 따로 제시할 때는 고유 송신 입력을 분모로 쓴다. 송신 API 호출만 보였다면 송신 요청으로 표기한다. 수신이 누락된 구간은 미도착 확정 대신 판정 불가로 둔다. 중계 서버의 수신·송신을 연결하면 어느 구간까지 도달했는지 좁힐 수 있다. |
| 2 | Fallback 확정 뒤 실제 입력 도착과 값 비교 | Held 또는 Neutral로 확정한 틱에 대해, 대상 Resolve 뒤에 처음 도착한 입력과 Resolve 전에 수신됐지만 뒤늦게 삽입된 입력을 각각 센다. 호스트가 실제로 사용한 명령과 늦게 확인된 명령을 이동·조준·지속 버튼·Jump/Fire 등 시뮬레이션에 쓰인 값으로 비교한다. 도착률의 분모는 fallback 틱, 일치율과 불일치율의 분모는 비교 가능한 fallback 틱이다. 일치는 해당 틱에서 비교한 입력값이 같았다는 뜻이다. |
| 3 | 너무 이른 입력과 용량 거절 | 수신·삽입 시점의 `InputTick − 마지막 확정 Tick`, 당시 버퍼 점유, 거절 결과를 함께 남긴다. 현재 버퍼는 미확정 입력 수가 용량에 도달하면 거절하고, 게스트의 선행 틱 제한은 별도로 동작한다. 호스트 용량 거절률은 삽입 시도 사본 수, 선행 제한 발생률은 게스트의 틱 배정 시도 수를 분모로 쓴다. 앞서 왔지만 정상적으로 예약된 입력도 구분한다. |
| 4 | Held 연속 길이와 전체 fallback 연속 길이 | 연속 Held 구간과 Held·Neutral을 합친 전체 fallback 구간을 각각 기록한다. 길이별 건수, 평균과 최대를 제시한다. 평균의 분모는 완결된 구간 수다. 1초 창 경계를 넘어가는 구간은 같은 구간으로 이어 세며 종료까지 끝나지 않은 구간은 따로 표시한다. |
| 5 | Held→Neutral 전환 | 같은 플레이어의 연속 누락 구간에서 Held 다음 틱에 처음 Neutral이 적용될 때 한 번 센다. 첫 입력이 오기 전부터 Neutral인 경우는 별도로 센다. 전환율을 제시할 때는 Held가 있었던 연속 누락 구간 수를 분모로 쓴다. |
| 6 | 재전송 복구와 동일·충돌 중복 | 원본과 이후 송신 사본을 식별한다. 재전송본이 버퍼 수용에 그치지 않고 Resolve에서 실제로 선택된 경우를 복구로 센다. 이미 수용됐거나 확정된 입력의 나머지 사본은 동일 내용 중복과 내용 충돌로 나누고, stale 여부는 별도 속성으로 남긴다. 재전송본 처리 비율의 분모는 관측한 재전송 사본 수다. 동일·충돌 비율은 내용 비교가 가능했던 후속 사본 수를 분모로 쓴다. 첫 삽입이 늦어 폐기된 입력 중 사본이 한 번만 수신된 입력도 수신 유예 구간까지 확인해 별도로 센다. |
| 7 | UDP 패킷 순서 뒤바뀜 | 같은 송신 스트림의 헤더 순번을 비교한다. 지금까지 본 최신 순번보다 앞선 새 패킷이 도착한 경우를 역순으로 센다. 순번이 최댓값에서 0으로 돌아가는 경우를 고려하고, 같은 순번의 재수신은 따로 센다. 분모는 순번 확인이 가능한 고유 수신 패킷 수다. 한 배치에 과거 입력 틱이 다시 실리는 것은 정상 재전송이므로 패킷 역순 집계에 영향을 주지 않는다. |

고유 입력의 최종 결과는 **실제 적용 / 미적용 / 판정 불가**로 한 번만 집계한다. 미적용의 원인은 첫 유효 수신과 삽입 결과를 함께 보고 분류한다. 예를 들어 첫 사본이 버퍼 용량으로 거절된 뒤 다른 사본이 마감 전에 적용됐다면 고유 입력은 `실제 적용`, 최초 사본은 `용량 거절`, 적용된 사본은 `재전송 복구`다. 각 지표는 입력, 입력 사본, 패킷, Resolve 틱 중 무엇을 세는지 표제에 적는다.

새 실험에서는 모든 게스트가 참가한 뒤 워밍업 제외 기준을 먼저 정하고, 같은 권위 세대의 `InputTick` 범위를 클라이언트와 호스트 양쪽에서 대조한다. 본 집계를 닫은 뒤에도 정해진 수신 유예 구간 동안 해당 범위의 패킷을 계속 기록한다. 그래야 끝에 걸친 지각 도착을 미도착으로 잘못 세는 일을 줄일 수 있다. 실행마다 워밍업 기준, 포함한 첫·마지막 틱, 유예 길이, 부분 창 및 로그 누락 여부를 수치와 함께 남긴다.

## 1단계 계측과 F10 입력 재생

- 호스트는 Held와 Neutral을 적용한 틱을 따로 기억한다. 이후 해당 틱의 첫 입력 사본을 관측하면 대상 틱의 Resolve 시각과 수신 큐 진입 시각을 비교한다. 확정 뒤 수신, 확정 전 수신 후 삽입 지연, 확정 전 이미 관측, 시각 불명, 아직 미관측으로 나눈다. 미관측 항목은 다음 요약 창까지 유지돼 늦게 도착하면 해당 분류로 이동한다.
- `-log-rubber-banding -disable-rubber-banding-detail`로 틱별 상세 출력 대신 요약 위주로 기록할 수 있다. `host-fallback-input-summary`는 게스트 actor와 권위 월드 수명 동안 누적된 값이다. Held의 지각률은 `heldLate / heldTicks`로 계산한다. `heldNotObserved`는 관측 종료 시점까지 입력이 보이지 않은 수이므로 게스트 송신 기록 없이 네트워크 유실로 확정할 수 없다.
- Editor와 Development Player에서 인게임에 진입하면 F10으로 이동만, 이동 중 점프, 제자리 점프, 정지를 섞은 8.75초 패턴을 반복한다. 같은 점프 구간에서 점프 입력은 한 번만 발생한다. F10을 다시 누르거나 시뮬레이션을 종료하면 멈춘다. `-test-movement-input`을 주면 인게임에서 이동이 가능해진 뒤 약 5초 워밍업을 거쳐 자동으로 시작한다.
- 호스트의 `host-benchmark-input-summary`는 F10 시작 시점부터 호스트 틱 **12,407개**를 모집단에 포함한다. 종료 경계는 시작 틱을 포함하고 그 뒤 12,407번째 틱 직전까지다. 게스트별 틱 수와 게스트 수를 함께 기록하며, 전체 분모는 `호스트 틱 수 × 측정 구간의 게스트 수`로 계산한다.
- 서버 로그의 현지 시각은 UTC로 환산해 호스트 요약과 게스트의 `[test-input]` 로그를 맞춘다. 수신과 확정의 선후 자체는 호스트 프로세스의 단조 시계로 판정한다.

12월 9일의 앞선 대기실 실행은 2인 접속과 자동 재생을 점검한 기록이다. 26.25초 동안 생성한 점프 9건 모두 호스트 버퍼에 수용됐다. 성능 비교에는 아래의 별도 4인 인게임 실행을 사용한다.

## 12월 9일 4인 인게임 재측정

로컬 C++ 서버에 같은 PC의 호스트 1명과 게스트 3명을 연결했다. 서버의 인게임 준비 완료와 네 클라이언트의 인게임 시뮬레이션을 확인한 뒤 호스트 창에 F10을 눌렀다. KST 16:15:10.745에 측정을 시작해 호스트 틱 **12,407개**를 집계했다. 측정 구간 내내 권위 월드와 게스트 3명을 유지했다. 수신 관측은 종료 뒤 5초 더 이어갔으며, 집계 분모는 다음과 같이 고정된다. 게스트별 괄호 비율은 각 12,407 입력 슬롯 기준이고 합계 비율은 37,221 입력 슬롯 기준이다.

- 측정 구간: 호스트 틱 12,407개
- 분모: 12,407 × 게스트 3명 = 37,221 입력 슬롯
- 비율: 실제 입력 98.91%, Held 1.04%, Neutral 0.05%는 모두 이 슬롯 기준

| 게스트 | 호스트 틱 수 | 실제 입력 슬롯 | Held fallback 슬롯 | Neutral fallback 슬롯 |
| --- | ---: | ---: | ---: | ---: |
| Entity 2 | 12,407 | 12,304 (99.17%) | 102 | 1 |
| Entity 3 | 12,407 | 12,325 (99.34%) | 73 | 9 |
| Entity 4 | 12,407 | 12,186 (98.22%) | 212 | 9 |
| 합계 | 12,407 호스트 틱 × 3명 | 36,815/37,221 (98.91%) | 387/37,221 (1.04%) | 19/37,221 (0.05%) |

| 적용한 fallback | 전체 | 확정 뒤 수신 | 확정 전 수신 후 삽입 지연 | 관측 종료까지 미도착 |
| --- | ---: | ---: | ---: | ---: |
| Held | 387 | 224 (57.88%) | 39 (10.08%) | 124 (32.04%) |
| Neutral | 19 | 8 | 0 | 11 |

이번 실행에서는 Held를 쓴 틱의 절반 이상에서 호스트 확정 뒤 같은 틱의 입력을 받았다. 별도 39틱은 호스트 수신 큐에는 마감 전에 들어왔으나 입력 버퍼에 반영할 때 늦었다. 미도착 124틱은 호스트 수신 경계의 관측 결과이며, 게스트 송신 기록과 틱별로 조인하기 전에는 유실률을 확정할 수 없다.

호스트 물리 스텝은 인게임 완결 창 204개에서 평균 **60.00Hz**, 호스트 Update는 평균 **53.90Hz**, 최대 프레임 시간은 **86.2ms**였다. 게스트 움직임은 세 클라이언트에서 확인했으며, 호스트 측정 구간 안에서 로그에 잡힌 게스트 Jump 최초 삽입 165건은 모두 수용됐다. 게스트의 자동 패턴은 호스트 F10보다 약 7.34초 늦게 시작했다.

과거 수정 후 기록과 참가 방식, 인게임 단계, 206.7906초 길이를 맞췄다. 과거 장비는 Core Ultra 7 155H와 RTX 4050 Laptop GPU였고, 이번 장비는 i7-13620H와 RTX 4060 Laptop GPU였다. 과거는 수동 조작과 Direct3D 12 환경이었다. 이번은 자동 입력과 Direct3D 11 환경이며, Unity Editor 라이선스 오류로 기존 Development Player 자산에 계측 코드를 다시 컴파일해 실행했다. 두 기록의 입력률 차이를 코드 변경의 효과로 단독 귀속할 수 없다.

[이번 집계 JSON](Client/Build/fallback-arrival/run-1209071448/summary.json) · [호스트 원본 로그](Client/Build/fallback-arrival/run-1209071448/host.log) · [서버 원본 로그](Client/Build/fallback-arrival/run-1209071448/Utils/logs/server.log) · [실행 타임라인](Client/Build/fallback-arrival/run-1209071448/timeline.log)

## 미관측 Held 틱의 구간별 추적

위 실행의 미관측 Held 124틱은 전체 37,221 입력 슬롯의 **0.33%**다. Entity 2·3·4에 각각 **49·36·39틱**이 있었고, 각 게스트의 확정 틱 수는 12,407로 동일했다. 호스트 최대 프레임 시간 86.2ms를 기록한 요약 창에서 미관측 누계는 세 게스트 합계 5틱 순증했다. 17.5ms 프레임을 최댓값으로 기록한 창에서도 한 게스트의 누계가 6틱 순증했다. 당시 로그는 미관측 틱 번호를 보관하지 않았으므로 순증의 크기로 연속 누락 길이나 개별 프레임과의 겹침을 계산할 수 없다.

후속 계측은 각 플레이어에 고유한 경로를 `-input-path-trace <파일>`로 지정해 사용한다. 클라이언트에서 생성한 모든 입력 틱, UDP 송신 완료 또는 실패와 배치에 든 틱 목록, 호스트의 소켓 수신과 역직렬화, 삽입 결과, 측정 구간의 fallback을 같은 형식으로 기록한다. 같은 입력이 다른 배치에 재전송되면 시퀀스별로 남는다. 중계 서버는 2000과 2001에 서로 다른 시퀀스를 사용하므로 프로세스 간 대조에는 방·월드·권위 세대·Entity·입력 틱을 사용한다. 각 시퀀스는 해당 UDP 구간의 사본을 가리킨다.

송신 완료는 게스트 소켓의 전송 API가 데이터그램 전체를 수용한 시점이다. 송신 완료가 있고 호스트 소켓 수신이 없는 경우는 게스트에서 중계를 거쳐 호스트로 가는 경로까지 특정할 수 있다. OS 버퍼 유실과 중계 실패를 세분하려면 중계 서버의 틱별 수신·전달 기록이 필요하다. 소켓에는 수신됐으나 디코딩이나 삽입 로그가 없으면 해당 호스트 단계까지 대상을 좁힐 수 있다.

상세 기록은 시뮬레이션과 네트워크 경계에서 비동기 파일 쓰기 큐에 넣는다. 집계할 때는 로그 드롭 기록을 확인하고, 측정 종료 뒤 수신 유예를 포함한 같은 구간을 네 로그에 적용한다. 호스트는 F10 구간의 fallback과 Unity Update에 같은 프레임 번호를 남기므로, 새 실험에서는 연속 누락과 프레임 지연을 틱 단위로 대조할 수 있다.

### 틱별 추적을 켜고 다시 실행한 결과

같은 PC에서 C++ 서버와 호스트 1개·게스트 3개를 실행했다. 인게임에서 호스트 F10으로 **206.7906초**를 측정하고 종료 뒤 5초 더 수신을 관측했다. 호스트 12,408틱 × 게스트 3명 = 37,224 입력 슬롯 중 미관측 Held는 **93틱(0.25%)**이었다. 네 파일의 로그 드롭은 모두 0건이었다.

| 게스트 | 새 미관측 Held | 입력 미생성 | 생성했으나 성공한 UDP 송신 없음 | 송신 후 호스트 소켓 미도착 | 호스트 소켓 이후 삽입 전 미관측 |
| --- | ---: | ---: | ---: | ---: | ---: |
| Entity 2 | 28 | 2 | 26 | 0 | 0 |
| Entity 3 | 43 | 3 | 40 | 0 | 0 |
| Entity 4 | 22 | 4 | 18 | 0 | 0 |
| 합계 | 93 | 9 | 84 | 0 | 0 |

생성됐지만 송신되지 않은 84틱 중 61틱은 Backfill로 만들어졌다. 84틱 모두 호스트가 해당 틱을 확정하기 약 2.5~54.4ms 전에 생성됐다. 각 게스트에서 그 생성 시점 이후 처음 송신을 완료한 배치는 대상 틱의 Resolve 뒤에 기록됐고 이미 더 최신 틱만 담고 있었다. 대상 틱을 담은 소켓 오류 기록도 없었다. 송신 예약이나 확정 Ack로 인한 입력 이력 제거 중 어느 경계에서 명령이 배치 밖으로 빠졌는지는 이 추적으로 확정할 수 없다.

연속 미관측은 **단발 79개, 2틱 연속 7개**였고 최대 길이는 2틱이었다. 호스트 Update가 33.3ms 이상 걸린 같은 프레임에 **10틱**, 그 바로 다음 프레임에 **2틱**이 확정됐다. 최대 프레임 **71.351ms**에는 총 5틱이 겹쳤으며, 두 게스트의 1785틱은 생성 후 미송신, 세 게스트의 1786틱은 미생성이었다. 이는 이번 실행에서 프레임 지연과 겹친 사례이며, 과거 124틱의 원인을 소급 분류한 값은 아니다.

[분류 집계](Client/Build/fallback-arrival/run-1209073722/input-path-result.json) · [미관측 틱별 기록](Client/Build/fallback-arrival/run-1209073722/held-unobserved-ticks.json) · [호스트 입력 경로 TSV](Client/Build/fallback-arrival/run-1209073722/host-input-path.tsv)

## 근거

- [MyBlog SSketch 입력 deadline 글](../MyBlog/_details/16-ssketch-input-deadline.md)
- [동일 PC 4인 실행의 원래 집계와 구간 정의](Server/docs/troubleshooting/FOUR_PLAYER_HOST_LOAD_RESULT_AND_GOALS_2026-09-19.md)
- [수정 전 호스트 원본 로그](../MyBlog/docs/logs/2026-09-19-input-pipeline/03-jump-early-send/host.log)
- [수정 후 호스트 원본 로그](../MyBlog/docs/logs/2026-09-19-input-pipeline/04-player-input-pre-tick/host.log)
- [HostInputBuffer 구현](Client/Assets/Game/Features/PlayerMovement/Runtime/HostInputBuffer.cs) · [fallback 입력 모델](Client/Assets/Game/Features/PlayerMovement/Runtime/HostInputModels.cs) · [최초 삽입과 연속 fallback 계측](Client/Assets/Game/Features/PlayerMovement/Runtime/HostAuthorityWorldBridge.cs)

## 송신 주기와 입력 리드 대조

서버 코드의 기본 시뮬레이션은 **60Hz**, 입력 송신은 **30Hz**다. 따라서 일반 입력 배치의 목표 간격은 약 **33.33ms**, 호스트 틱 두 개에 해당한다. `HostAuthoritySession.DefaultInputLeadTicks`도 2틱(약 33.33ms)이다. 다만 실제 입력 목표는 `EstimatedHostTick + ceil(RTT / 2 × SimulationHz) + 2`이므로, 2틱은 RTT 보정 전 기본 리드다. 재측정 게스트 로그의 `nextLead`는 대부분 3틱, 일부 4틱으로 기록되어 RTT 보정이 더해진 상태였다. 이 값만으로 송신 주기 대기가 마감을 놓친다고 단정할 수는 없지만, 기본 리드와 한 배치 주기가 같은 시간인 점은 안전 여유가 작을 수 있는 근거다.

84개의 생성 후 미송신 틱을 기존 Jump 로그와 게스트 UTC 집계 로그에 대조했다. Jump 최초 송신 요청 시각과 Held fallback 시각의 차이가 250ms 이내인 틱은 **2/84**였다(Entity 2: 0/26, Entity 3: 0/40, Entity 4: 2/18). 따라서 이번 84틱이 Jump 즉시 송신 직후에 집중됐다는 증거는 없다. 시각은 1초 간격 UTC 로그 사이를 보간해 맞췄으므로 수백 ms 단위의 근사치다.

틱별 `created`, 주기 예정까지 남은 시간, `sendQueued`, `socketSend`, 소켓 완료 `sent`를 한 실행에서 기록했다. 호스트 확정 전에 입력 이력이 제거된 경우도 `removedBeforeSend`로 기록해, 2026-12-09 재측정의 실제 결과를 아래 절에 정리했다.
### 생성 시각과 호스트 확정 시각의 차이

기존 `run-1209073722` 로그에서 미관측 Held 84틱은 전부 게스트 `created`와 호스트 `fallback` 시각을 틱 번호로 짝지을 수 있었다. 부호는 **Δ = 호스트 확정 시각 − 입력 생성 시각**으로 정의한다. Δ가 양수면 생성이 먼저였고, 음수면 호스트가 먼저 확정했다. 84틱 모두 생성이 먼저였으며, 생성부터 확정까지 여유는 **3~55ms**였다. Backfill 61틱은 **3~31ms**, 일반 입력 23틱은 **13~55ms**였다. 전체 중 **80/84틱**은 여유가 33.3ms 이하(30Hz 배치 한 주기), **22/84틱**은 16.7ms 이하였다. 따라서 이 84틱은 호스트가 확정한 뒤 생성된 것이 아니라, 입력은 확정 전에 만들어졌지만 남은 여유가 짧아 그 사이 호스트에 전달되지 못한 사례다. 이 결과만으로 전송 주기 대기와 게스트 프레임 지연의 기여도를 서로 분리하지는 못한다.

## 생성 시 송신 예정 시각과 실제 제출 대조

새 계측을 포함해 4인 모두 인게임에 들어간 뒤 호스트 F10으로 **206.7906초**를 다시 측정했다. `actualF10=true`, 호스트 집중 창 204/204, 시뮬레이션 60.002Hz였다. 새 trace의 생성 `created` 상세에는 그 순간의 다음 주기 송신 예정까지 남은 `periodicDueInMs`를 넣고, 배치 제출 `sendQueued`, UDP 소켓 호출 직전 `socketSend`, 완료 `sent`, 호스트 ACK로 첫 송신 전 이력을 제거한 `removedBeforeSend`를 함께 기록했다. 네 trace는 모두 정상 종료됐고 로그 드롭은 0이었다.

이번 실행의 미관측 Held는 **91틱**이었다. 그중 81틱은 생성됐고 10틱은 생성 기록이 없었다. 생성된 81틱 모두 호스트 확정 **1~30ms 전**에 만들어졌다. 생성 시점의 주기 예정 시각은 78틱에서 호스트 확정 전 또는 같은 시각이었고, 3틱에서는 확정 뒤였다. 그런데 81틱 모두 확정 전에 `sendQueued` 기록이 없었고, 모두 첫 송신 요청 전에 ACK 확정으로 입력 이력에서 제거됐다. 제거는 호스트 확정 뒤 **1~41ms**에 기록됐다.

따라서 78틱은 단순히 “다음 배치 예정 시각 자체가 마감 뒤였다”기보다, 예정 시각은 마감 전이었는데 실제 배치 제출 전에 호스트가 확정하고 게스트 이력을 제거한 경우다. 이는 게스트가 주기 타이머를 실행하는 Update에 도달하기 전 ACK가 처리된 순서/프레임 지연과 부합한다. 3틱은 예정 시각 자체가 확정 뒤라 송신 주기 대기만으로도 마감을 놓칠 수 있었다. 다만 1초 단위 게스트 update 빈도 로그만으로 개별 지연이 렌더 프레임 히치였는지 Update 순서 경쟁이었는지는 더 분해되지 않는다.

전체 실제 입력은 **36,867/37,221 = 99.05%**였다. 앞선 비교 실행의 98.91%와 거의 같고, 직전 trace 실행의 99.07%와도 가깝다. 추가 계측 실행에서 전체 지표가 크게 흔들리지는 않았다. 결과 파일은 [요약](Client/Build/fallback-arrival/run-1209085507/summary.json), [틱 경로 분류](Client/Build/fallback-arrival/run-1209085507/input-path-result.json), [호스트 trace](Client/Build/fallback-arrival/run-1209085507/host-input-path.tsv) 및 게스트별 trace다.

## ACK 이후 미송신 입력 보존 실험

호스트는 `HostWorldSimulation.Step`에서 해당 tick의 `ResolveTick(N)`을 호출해 실제 입력 또는 fallback을 확정한 다음, 같은 `N`을 `LastResolvedTick`으로 snapshot에 넣는다. 클라이언트 `WorldSnapshotService`는 받은 `snapshot.State.LastResolvedInputTick`을 `PlayerInputStream.MarkResolved`에 전달한다. 확인한 실행 순서는 **확정 → snapshot ACK 값 기록 → 게스트 수신 후 이력 정리**다. ACK가 진행 중인 tick보다 한 칸 앞선 경우는 발견되지 않았다.

ACK된 미송신 입력을 첫 배치 제출까지 보존하는 실험을 같은 4인 인게임 F10 206.7906초 조건으로 실행했다(run-1209091946). Held unseen은 **91→11**로 줄었지만, 11개는 모두 입력 미생성이었다. 반면 보존된 77개는 호스트가 이미 fallback을 확정한 뒤 제출되어 전부 **`RejectedStale`**로 거절됐다. 전체 Held fallback은 **347→343**으로 4틱만 줄었고, 실제 입력은 **36,867/37,221(99.05%)→36,871/37,221(99.06%)**였다. 이전 99.05%와 사실상 같다. Held late는 236→306, Resolve 직전 큐에서 확인된 Held는 20→26으로 늘었다. 즉 unseen 80틱 감소 대부분은 늦은 stale 입력을 보내 unseen을 late 관측으로 바꾼 결과이며, 이미 확정된 시뮬레이션을 복구하지 못했다. 실험 변경은 되돌리고 기존 ACK 이력 정리를 유지했다.

실험 중 최대 호스트 프레임 시간은 99.7ms로 직전 실행의 59.0ms와 달랐다. 4틱의 Held 감소를 실험 변경의 개선 효과로 해석할 수 없고, 전체 입력률도 유의미하게 바뀌지 않았다. 결과는 [실험 요약](Client/Build/fallback-arrival/run-1209091946/summary.json), [입력 경계 분류](Client/Build/fallback-arrival/run-1209091946/input-path-result.json), [호스트 삽입 로그](Client/Build/fallback-arrival/run-1209091946/host-input-path.tsv)에서 확인할 수 있다.
### 실험 로그 완전성 및 계측 부하 메모

run-1209091946의 호스트·게스트 TSV는 모두 `closed` 값 0으로 정상 종료됐고 `dropped` 기록은 없어 trace 레코드는 전부 저장됐다. 다만 실험 변경이 호스트 로컬 입력 stream에도 적용되어 호스트 trace에 `ackDeferredUnsent`가 **424,597건** 기록됐고 파일 크기가 약 **61MB**였다. 이 대량 진단 이벤트가 프레임 타이밍에 부하를 줬을 수 있으므로 347→343의 Held 변화와 실행 간 전체 입력률 비교는 변경 효과 판정에 쓰지 않는다. 77개 stale rejection 및 unseen→late 전환은 패킷/틱 로그에서 확인한 분류 결과다. 실험 변경은 소스에서 되돌렸고, 런타임도 되돌린 코드로 다시 컴파일했다.
## 12월 9일 호스트 틱 종료 조건 검증

앞선 98.91% 기록의 표기는 위에 명시한 대로 호스트 틱 수와 입력 슬롯을 분리한다. 별도로 F10 종료 경계를 초가 아닌 호스트 틱으로 고정한 창 모드 실행을 확인했다(run-1209110410). 호스트 1명과 게스트 3명 모두 인게임에 진입한 뒤 F10을 눌렀고, 측정 종료 뒤 5초간 수신 로그를 더 모았다.

- 측정 구간: 호스트 틱 12,407개 (시작 79, 종료 경계 12,486, 종료 틱은 미포함)
- 분모: 12,407 × 게스트 3명 = 37,221 입력 슬롯
- 실제 입력: 36,838/37,221 = 98.97%
- Held fallback: 370/37,221 = 0.99%
- Neutral fallback: 13/37,221 = 0.03%

각 게스트도 12,407 슬롯을 채워 합계가 분모와 일치했다. 호스트 시뮬레이션은 204개 완결 창에서 59.998Hz였고, 최대 기록 프레임은 59.4ms였다. 이 실행의 비율은 앞선 실행의 98.91%를 덮어쓰지 않는 별도 표본이다.

[틱 범위 집계 JSON](Client/Build/fallback-arrival/run-1209110410/summary.json) · [호스트 로그](Client/Build/fallback-arrival/run-1209110410/host.log) · [실행 타임라인](Client/Build/fallback-arrival/run-1209110410/timeline.log)
## 12월 9일 배치 송신 프레임 경계 보정

앞선 `run-1209110410` trace에서 ACK 전에 처음 송신되지 못한 입력 93개를 확인했다. 그중 82개는 입력 생성 시 다음 정기 배치 예정까지 9ms 이내였다. 이에 입력 송신 주파수나 ACK 정리 정책은 바꾸지 않고, 다음 Publish 프레임까지 남은 시간이 반 프레임 이하로 예상되면 현재 프레임에서 정기 배치를 제출하도록 했다.

같은 창 모드 4인 인게임 조건에서 F10 측정을 다시 수행했다(`run-1209112512`). 호스트 틱 범위는 `[60, 12,467)`으로 12,407틱이며, 게스트 3명 기준 분모는 37,221 입력 슬롯이다.

| 지표 | 경계 보정 전 | 경계 보정 후 |
| --- | ---: | ---: |
| 실제 입력 | 36,838/37,221 (98.97%) | 36,862/37,221 (99.04%) |
| Held fallback | 370 (0.99%) | 354 (0.95%) |
| Neutral fallback | 13 (0.03%) | 5 (0.01%) |
| Held 미관측 | 99 | 57 |
| 최초 송신 전 ACK 이력 제거 trace | 93 | 55 |
| 정기 배치 평균 간격 | 33.63~33.64ms | 33.62~33.65ms |

측정 종료 뒤 5초 관측을 유지했다. 두 실행 모두 호스트 시뮬레이션은 약 60Hz였고 최대 프레임은 각각 59.4ms, 61.5ms였다. 정기 배치 평균 간격은 약 33.6ms로 유지돼 평균 30Hz 송신 주파수는 사실상 바뀌지 않았다.

Held 미관측은 42틱 줄었지만 Held fallback 전체는 16틱 감소했고, Held의 늦은 수신은 234에서 256으로 늘었다. 따라서 미관측 감소분 전부를 실제 입력 적용 개선으로 보지 않는다. 총 실제 입력은 24슬롯 늘었다. 이 한 번의 비교는 개선 방향을 보였지만, 실행 간 변동을 배제하는 반복 측정은 아직 없다.

[경계 보정 후 요약](Client/Build/fallback-arrival/run-1209112512/summary.json) · [호스트 trace](Client/Build/fallback-arrival/run-1209112512/host-input-path.tsv) · [실행 타임라인](Client/Build/fallback-arrival/run-1209112512/timeline.log)
## RejectedStale 원인 분리

기존 `HostInputBuffer.Insert`는 `InputTick <= LastResolvedTick`이면 전부 `RejectedStale`로만 집계했다. 이제 기존 합계 `stale`를 유지하면서 다음 수치를 함께 기록한다.

- `staleAfterFallback`: fallback으로 이미 확정된 입력 틱에 늦게 도착한 첫 패킷 수. 목표는 0이다.
- `staleDuplicate`: 실제 입력으로 이미 소비된 틱의 재전송 또는 같은 fallback 틱의 첫 지각 패킷 이후 추가 재전송 수.
- `staleUnclassified`: 최근 4,096개 확정 tick 추적 범위보다 오래돼 원인을 확정할 수 없는 stale 수. 추측해서 duplicate로 합치지 않는다.

기존 `stale`는 세 분류 합계다. 첫 fallback 후 지각 도착 여부는 최근 fallback tick을 기준으로 기억하고, 같은 tick의 두 번째 이후 도착은 중복 stale로 센다.

분류 계측을 적용한 창 모드 4인 F10 실행은 호스트 `[68, 12,475)` 구간 12,407틱, 게스트 3명, 37,221 슬롯이었다(run-1209114704). 실제 입력은 36,958(99.29%), Held는 258(0.69%), Neutral은 5(0.01%)였다. 호스트의 1초 요약에서 F10 시작 경계와 겹치는 첫 창을 제외한 게스트별 204개 창(합산 `windowMs=205.927초`)을 집계했다. 각 요약 줄에서 `stale = staleAfterFallback + staleDuplicate + staleUnclassified`가 모두 성립했고, 게스트별 합계는 다음과 같다.

| 게스트 | stale 합계 | fallback 후 첫 지각 | 중복 stale | 미분류 |
| --- | ---: | ---: | ---: | ---: |
| Entity 2 | 3,699 | 76 | 3,623 | 0 |
| Entity 3 | 4,227 | 22 | 4,205 | 0 |
| Entity 4 | 3,535 | 77 | 3,458 | 0 |
| 합계 | 11,461 | 175 | 11,286 | 0 |

이 카운터는 206.783초 F10 시간 구간에 가까운 호스트 시간 창 집계다. 입력 tick 자체를 `[68, 12,475)`로 필터한 stale 수는 아니므로, 입력 슬롯 비율이나 틱 구간별 수치와 같은 분모로 비교하지 않는다.

이 stale 수치는 패킷 삽입 시도 횟수다. `staleAfterFallback`은 fallback 확정 뒤 처음 관측된 고유 입력 tick 수이고, `staleDuplicate`는 이미 소비된 입력의 재전송 및 지각 stale의 후속 재전송 횟수다. 입력 슬롯 비율과 분모가 다르므로 fallback 비율에 더하지 않는다.
별도로 같은 실행의 fallback 틱을 호스트·게스트별 trace에서 `(world, authority, entity, inputTick)`으로 대조했다. Held 미관측 85틱 중 **78틱은 클라이언트에서 생성됐지만 ACK가 첫 송신 요청 전에 이력을 지운 기록(`removedBeforeSend`)이 있었고, 7틱은 생성 기록 자체가 없었다.** Neutral 미관측 3틱은 모두 생성 기록이 없었다. 따라서 이번 85 Held 미관측은 호스트 수신 로그만 놓고 네트워크 유실이라고 부를 수 없고, trace상 78틱은 ACK 선제 삭제 경로, 7틱은 클라이언트 입력 생성 경로로 나뉜다. 호스트·게스트 trace 4개 모두 `closed=0`, dropped 0으로 종료됐다. [fallback별 교차 대조](Client/Build/fallback-arrival/run-1209114704/fallback-path-result.json)

[분류 실행 요약](Client/Build/fallback-arrival/run-1209114704/summary.json) · [호스트 로그](Client/Build/fallback-arrival/run-1209114704/host.log)
## 2026-12-09: first-stale slack and guest frame timing

A four-player windowed run recorded the exact host tick interval `[80, 12487)` (12,407 ticks; 37,221 guest input slots). After filtering to the in-game world/authority and matching each fallback tick to its later insertion, 171 inputs arrived late. All 171 had `insertSlackTicks=0`: the input tick equaled the host's last resolved tick at insertion. The earlier 175 count for this run was an overcount because the first query included waiting-room world rows. The distinct earlier run `run-1209114704` did have 175 late fallback arrivals in its own tick interval; the matching number was not the same execution.

| Host entity | Late fallback arrivals | Slack histogram |
| --- | ---: | --- |
| 2 | 38 | 0: 38 |
| 3 | 39 | 0: 39 |
| 4 | 94 | 0: 94 |
| Total | 171 | 0: 171 |

The entity-to-client mapping from the run logs is Entity 2 = guest 2, Entity 3 = guest 3, and Entity 4 = guest 1. Frame intervals measured during the same F10 window:

| Entity | p50 | p95 | p99 | Max | >33.3ms | >50ms | >100ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 2 | 16.617ms | 30.762ms | 32.867ms | 83.172ms | 90/11,383 | 2 | 0 |
| 3 | 16.510ms | 30.693ms | 31.250ms | 100.849ms | 36/11,749 | 7 | 1 |
| 4 | 16.529ms | 30.762ms | 32.867ms | 101.624ms | 102/11,510 | 9 | 1 |

Entity 3 does not have a frame-time outlier in this run; it has the fewest intervals above 33.3ms and the lowest p99. Entity 4 has more late fallback arrivals, but this single run does not establish frame stalls as the cause. The 171 late arrivals are at the host resolution boundary, so a one-tick lead comparison is the useful next experiment.

The traces for host and all three guests closed with zero dropped rows. Analysis: [slack and frame analyzer](Client/Build/fallback-arrival/analyze-slack-frames.cjs), [host trace](Client/Build/fallback-arrival/run-1209123505/host-input-path.tsv), [host log](Client/Build/fallback-arrival/run-1209123505/host.log), [guest 1 trace](Client/Build/fallback-arrival/run-1209123505/guest1-input-path.tsv), [guest 2 trace](Client/Build/fallback-arrival/run-1209123505/guest2-input-path.tsv), [guest 3 trace](Client/Build/fallback-arrival/run-1209123505/guest3-input-path.tsv).

## Input lead sweep: 2, 3, and 4 ticks

Each setting was measured three times with four clients, windowed mode, F10 in-game measurement, and exactly 12,407 host ticks per run (37,221 guest input slots). The test build's configured lead changed between runs; the project source default remains 2 ticks. The test runtime was rebuilt back to 2 ticks after the sweep.

| Configured lead | Run IDs | Fallback slots per run | Late fallback arrivals per run | Effective `nextLead` min / mean / max per run |
| ---: | --- | --- | --- | --- |
| 2 | [1209114704](Client/Build/fallback-arrival/run-1209114704/host.log), [1209123505](Client/Build/fallback-arrival/run-1209123505/host.log), [1209131314](Client/Build/fallback-arrival/run-1209131314/host.log) | 263, 240, 277 | 175, 171, 166 | 3/3.044/5, 3/3.034/4, 3/3.031/5 ticks |
| 3 | [1209124345](Client/Build/fallback-arrival/run-1209124345/host.log), [1209132226](Client/Build/fallback-arrival/run-1209132226/host.log), [1209133545](Client/Build/fallback-arrival/run-1209133545/host.log) | 20, 22, 13 | 9, 12, 5 | 4/4.037/5, 4/4.033/5, 4/4.026/5 ticks |
| 4 | [1209125020](Client/Build/fallback-arrival/run-1209125020/host.log), [1209132918](Client/Build/fallback-arrival/run-1209132918/host.log), [1209134130](Client/Build/fallback-arrival/run-1209134130/host.log) | 3, 0, 6 | 2, 0, 1 | 5/5.026/6, 5/5.041/7, 5/5.037/6 ticks |

Across three runs per setting, late fallback arrivals totaled 512/780 fallback slots at lead 2, 26/55 at lead 3, and 3/9 at lead 4. Their non-late remainder was separately traced: lead 2 had 189 ACK removals and 79 ticks with no client creation record; lead 3 had 17 ACK removals and 12 no-creation records; lead 4 had 1 ACK removal and 5 no-creation records. Thus the non-late count is no longer inferred by subtraction alone. The trend supports the lead-time hypothesis, while the small number of residual fallback slots at lead 4 still needs more runs before claiming a zero rate. No lead change was applied to project source or retained in the test runtime.

The detailed late-arrival slack rows available from the instrumented runs were: lead 2, 337 rows with slack 0: 329, -1: 7, -2: 1 (the first of its three runs predates per-insert slack tracing); lead 3, 26 rows with slack 0: 25, -1: 1; lead 4, 3 rows with slack 0: 3. No observed late arrival was more than two ticks behind the resolved boundary.

The per-run traces were checked for clean close and zero dropped trace records. The same filtering/reporting is in [analyze-slack-frames.cjs](Client/Build/fallback-arrival/analyze-slack-frames.cjs).

Fallback totals from the same tick-filtered host traces complete the slot comparison (every F10 run logged `complete=1`):

| Lead | Actual inputs | Held | Neutral | Slot rates (actual / Held / Neutral) |
| ---: | ---: | ---: | ---: | --- |
| 2 | 110,883 | 733 | 47 | 99.3015% / 0.6564% / 0.0421% |
| 3 | 111,608 | 50 | 5 | 99.9507% / 0.0448% / 0.0045% |
| 4 | 111,654 | 9 | 0 | 99.9919% / 0.0081% / 0.0000% |

The denominator for these three-run totals is `37,221 × 3 = 111,663` slots per configured lead. Counts come from in-game host resolution traces, with actual input computed as total slots minus Held and Neutral. These are repeated local runs under the same setup, not a guarantee for other machines or network conditions.

### Effective lead and input application delay

The client log's `nextLead` is the effective lead after the session's RTT correction, not just the configured base. Across 615 one-second guest windows per run, configured leads 2, 3, and 4 averaged 3.036, 4.032, and 5.035 effective ticks respectively (minimums 3, 4, 5; maxima 5, 5, 7). The measured p50 from client `created` to host `resolvedInput` was 42.581ms at lead 2 (one instrumented run), 58.379–59.080ms at lead 3 (two runs), and 75.649–75.868ms at lead 4 (two runs). Per-step increases were about 16.6ms, as expected at 60Hz. p95 ranges were 57.125ms, 77.013–79.280ms, and 91.638–93.762ms respectively. Cross-process monotonic timestamps have different origins, so these durations use the UTC timestamps stored on both traces.

The three runs per setting are separate executions. For example, `run-1209114704` and `run-1209123505` are not the same log: their UTC intervals and host tick ranges differ. The repeated counts are now tied to each run ID and filtered to in-game world/authority.

Detailed path classification and latency analysis: [analyze-input-outcomes.cjs](Client/Build/fallback-arrival/analyze-input-outcomes.cjs), [analyze-nextlead.cjs](Client/Build/fallback-arrival/analyze-nextlead.cjs), and [analyze-slack-frames.cjs](Client/Build/fallback-arrival/analyze-slack-frames.cjs). The five newly instrumented runs are [baseline 2 ticks](Client/Build/fallback-arrival/run-1209131314/host-input-path.tsv), [3 ticks](Client/Build/fallback-arrival/run-1209132226/host-input-path.tsv), [4 ticks](Client/Build/fallback-arrival/run-1209132918/host-input-path.tsv), [3 ticks repeat](Client/Build/fallback-arrival/run-1209133545/host-input-path.tsv), and [4 ticks repeat](Client/Build/fallback-arrival/run-1209134130/host-input-path.tsv).
