# Drawing 클라이언트-서버 연동 점검 및 추가 작업

점검일: 2026-09-11  
점검 범위: `Client/Assets/Game/Features/Drawing`, 클라이언트 TCP protocol/entry point, `Server/Server/Handler/Draw`, 서버 Drawing model/phase 흐름

## 결론

현재 Drawing 기능은 **패킷 직렬화와 실시간 붓질 중계까지는 연결되어 있지만, 완전한 서버 연동 상태는 아니다.**

- 2100~2105 ID, 4바이트 TCP header, payload field 순서와 크기는 Client/Server가 일치한다.
- Client codec/registry/TCP 송수신과 Server handler 등록, 권한·chunk 순서 검증, room broadcast는 연결되어 있다.
- InGame에서 `DrawingService`가 생성되고 각 이젤이 owner `PlayerId`로 `NetworkCanvasBinding`에 연결된다.
- 그러나 서버 페이즈와 클라이언트의 송신 허용 상태가 분리되어 있고, 서버 거부를 송신자가 알 수 없으며, 온라인 완성 그림 생성 경로가 끊겨 있다.
- 재접속 복원, 라운드별 초기화, 실제 다중 클라이언트 E2E 검증도 없다.

따라서 아래 P0 작업 전에는 "Drawing이 서버와 완전히 연결되었다"고 판단하면 안 된다.

## 현재 연결되어 있는 부분

| 구간 | 상태 | 근거 |
|---|---|---|
| 패킷 ID | 연결됨 | Client `PacketId.Draw*`와 Server `PacketIdentifier::C2S/S2CDraw*`가 2100~2105로 일치 |
| wire layout | 연결됨 | Client `DrawingMessages.cs`와 Server `DrawPacket.h`의 PlayerId, strokeId, sequence, flags, color, brushSize, pointCount 순서 및 크기 일치 |
| codec/registry | 연결됨 | `MessageRegistry.CreateDefault()`에 6개 메시지가 TCP로 등록됨 |
| 서버 진입점 | 연결됨 | `PacketHandler::RegisterDraw()`가 stroke/clear/undo request handler 등록 |
| 서버 권한 | 연결됨 | `Room::CanDraw/CanUndo/CanClear`가 Phase1~3 및 대상 PlayerId 기준으로 검사 |
| chunk 원장 | 연결됨 | Server `DrawingBoard`가 `(drawerPlayerId, strokeId)`, sequence, begin/end를 검증하고 저장 |
| 클라이언트 표시 | 부분 연결 | 원격 2101/2103/2105를 `DrawingService`가 원장에 반영하고 `NetworkCanvasBinding`이 재렌더링 |
| InGame 조립 | 연결됨 | `AppServices.Drawing`을 `InGameEntryPoint`가 `DrawingSliceBootstrap.EnsureBuilt(... networkService: _drawing)`로 전달 |

## P0 — 출시/통합 전에 반드시 구현

### 1. 서버 2800 페이즈를 `DrawingService.CanEdit`의 단일 기준으로 연결

현재 `InGameEntryPoint.OnServerPhaseChanged()`는 2800을 `PhaseController`에만 적용한다. 반면 실제 패킷 송신 허용 여부는 `DrawingService.CanEdit`가 `DrawingService.Phase`로 판단한다. `DrawingService.Phase`는 2600 수신 시 `Drawing`으로 설정되고, 구형 2710 transaction이 오지 않으면 2800의 Night/Morning을 따라가지 않는다.

영향:

- 화면은 Night/Morning인데 `NetworkCanvasBinding.CanDraw`는 계속 true일 수 있다.
- 클라이언트는 2100 전송을 성공으로 판단하지만 서버 `Room::CanDraw`는 거부한다.
- 송신자 로컬 원장만 갱신되어 참가자별 그림이 달라질 수 있다.

필요 작업:

- 2800을 `DrawingService`에 직접 구독시키거나 `ApplyServerPhase(...)` API로 전달한다.
- `PhaseController`와 `DrawingService`가 서로 다른 phase source를 갖지 않도록 단일 상태 소유자를 정한다.
- Night/Morning 진입 시 진행 중 stroke를 종료 또는 취소하고 이후 2100/2102/2104 송신을 차단한다.
- 2600은 simulation 시작만 표시하고 Drawing phase를 임의로 확정하지 않도록 정리한다.

완료 조건:

- 2800 Phase1/2/3 각각에 대해 Client의 `CanEdit`와 Server의 `CanDraw/CanUndo/CanClear` 기대값을 대조하는 테스트가 통과한다.
- phase 경계에서 마우스를 누른 채 전환해도 양쪽 원장이 같아야 한다.

### 2. 온라인 낮 종료 시 완성 `Painting` snapshot 생성

`PhaseController.EndDayPhase()`는 `PaintingEasel.ProducePainting()`으로 완성 그림을 만든 뒤 집 배치와 2400~2409 오브젝트 동기화를 진행한다. 그러나 온라인 캔버스는 `CanvasPainter.FinishPainting()`의 `if (NetworkBinding != null) return null;`에서 끝난다.

영향:

- 온라인에서 완성 `Painting` 오브젝트가 생성되지 않는다.
- `PaintingNetworkBridge.RequestNewPaintingSpawns()`가 탐색할 대상이 없어 2400 spawn이 발생하지 않는다.
- 집 배치, 밤 운반/훔치기, 아침 평가가 Drawing 결과와 이어지지 않는다.

필요 작업:

- 낮 종료 시 `DrawingCanvasSnapshot`을 불변 `Painting` snapshot으로 복제하는 온라인 경로를 만든다.
- live canvas/binding을 파괴하거나 옮기지 말고, 확정 원장으로 새 `PaintingSurface`를 재구성한다.
- owner PlayerId ↔ participant/entity/label 매핑과 painting entity 발급 주체를 하나로 정한다.
- 모든 클라이언트가 동일한 stroke 원장으로 같은 완성 그림을 만들고, authority host의 2400/2401 결과에 동일 object를 bind하게 한다.
- 백지 캔버스도 한 라운드의 평가 대상으로 생성한다.

완료 조건:

- 2클라이언트에서 A/B가 각각 그린 뒤 Day→Night 전환 시 두 화면에 같은 두 `Painting`이 생성된다.
- 생성된 그림이 집에 배치되고 2400/2401 entity에 bind되며, 운반 후에도 픽셀이 유지된다.

### 3. 서버 승인/거부 결과를 송신자에게 되돌리고 authoritative echo만 확정

현재 2100과 2102 broadcast는 요청자를 제외한다. Client `SendAsync` 완료는 socket write 완료일 뿐 서버 승인 완료가 아니다. 그럼에도 Client는 2100 전송 후 `RecordLocalStroke`, 2102 전송 후 local ledger clear를 즉시 수행한다. Server는 phase/target/sequence/권한 오류를 응답 없이 버린다.

필요 작업(권장):

- Server가 성공 notification을 요청자에게도 broadcast한다.
- Client는 local preview만 즉시 표시하고, 2101/2103 authoritative echo 수신 후 원장을 확정한다.
- `(drawerPlayerId, strokeId, chunkSequence)`로 중복을 제거한다.
- 거부 사유가 UX/진단에 필요하면 별도 response/result packet 또는 공통 error response를 추가한다.
- timeout/connection loss 시 preview를 제거하고 재동기화를 요청한다.

완료 조건:

- 잘못된 대상, 잘못된 phase, sequence gap, 중복 strokeId를 보냈을 때 송신자 화면에 확정 데이터가 남지 않는다.
- 정상 stroke/clear/undo 이후 모든 참가자의 원장 hash가 같다.

### 4. 서버 phase/round lifecycle과 Drawing 원장 초기화 완성

현재 서버 phase duration은 모두 `3초 // TODO`이고 Phase3 이후에는 멈춘다. `DrawingState.ClearAll()`은 구현되어 있으나 호출되지 않는다. Client `DrawingService`의 canvas 원장도 room exit/reset 외에는 라운드 경계에서 비워지지 않는다.

필요 작업:

- 실제 Day/Night/Morning duration과 round count를 서버 room 설정에 연결한다.
- Phase3 이후 다음 round 또는 game result로 전환한다.
- 새 round 시작 시 Server/Client 원장을 동일한 authoritative event로 초기화한다.
- 이전 라운드 완성 `Painting` snapshot은 평가 종료까지 유지하되 live canvas 원장과 분리한다.

완료 조건:

- 최소 2라운드를 연속 실행했을 때 이전 라운드 stroke가 새 이젤에 나타나지 않는다.
- 서버 장부가 무한 누적되지 않고 양쪽 round 번호/phase/원장 상태가 일치한다.

## P1 — 안정적인 멀티플레이를 위해 필요

### 5. 재접속/상태 복원 protocol 추가

Server는 `DrawingBoard.GetStrokes()`로 데이터를 보관하지만 이를 Client에 snapshot/replay하는 packet과 handler가 없다. Client는 연결 해제 시 `DrawingService.Reset()`으로 원장을 비운다. 따라서 진행 중 재접속 시 기존 그림을 복원할 수 없다.

- canvas snapshot request/response 또는 room rejoin 시 stroke replay를 추가한다.
- 큰 그림은 packet size 한도에 맞게 part index/count와 revision을 가진 chunk snapshot으로 나눈다.
- snapshot 적용 중 실시간 2101과의 순서를 보장하고 최종 ledger hash/revision을 검증한다.

### 6. brush 표현 손실 여부를 기획과 확정

현재 wire에는 brush type, spray seed, eraser flag가 없다. 원격에서는 모든 brush를 Normal로 표시하고, eraser는 canvas base color와의 동일성으로 추론한다.

- 원격에서도 스프레이/스테디펜/지우개 의미가 보존되어야 한다면 양쪽 `DrawPacket`과 `PACKET_SPEC.md`를 함께 확장한다.
- 표현 차이를 허용한다면 해당 제한을 QA 기준에 명시한다.

### 7. 서버 자원 한도와 rate limit 추가

Server Drawing 원장은 canvas별 stroke/point 총량 제한이 없고, 완료되지 않은 stroke도 누적될 수 있다. Client의 4096 제한만 신뢰하면 변조 Client를 막을 수 없다.

- player/room당 초당 chunk 수, stroke당 총 point 수, board당 stroke/byte 수를 서버에서 제한한다.
- 연결 종료·phase 종료 시 미완성 stroke를 정리한다.

### 8. 자동화된 통합 테스트 추가

현재 Client `DrawingProtocolTests`는 wire codec 중심이고 Server `DummyClient/Test/Draw`는 수동 송수신 중심이다.
또한 `Tools/WireCheck/WireCheck.csproj`와 `DrawingChecks.cs`는 삭제된
`Features/Drawing/Runtime/HostCanvasAuthority.cs`를 아직 참조해 현재 실행되지 않는다.
서버 중계형 2100~2105 계약에 맞게 이 도구부터 갱신해야 한다.

필수 시나리오:

1. 2 clients: own canvas stroke 동기화
2. Phase2: 타인 canvas sabotage 및 undo 권한
3. Phase3: draw/undo/clear 거부와 local rollback
4. 64-point chunk 분할, sequence gap, duplicate begin
5. clear/undo 후 전원 ledger hash 일치
6. Day 종료 snapshot → 2400/2401 bind → Night 운반 → Morning 평가
7. reconnect 후 snapshot + live delta 합류

## 문서 정리

- `PACKET_SPEC.md`의 2100~2105 정의는 현재 코드와 대체로 일치한다.
- `Docs/Project/Dev/CURRENT_STATE.md`에는 2100~2105가 8바이트 header라는 오래된 설명이 남아 있지만 실제 Client/Server 구현은 4바이트 header다. 구현 수정 시 해당 문서도 함께 갱신해야 한다.
- `InGameEntryPoint`의 "그림 편집 프로토콜은 현재 작업 범위가 아니다/폐기된 WorldCommandRequest" 주석은 실제로 `_drawing`을 전달하는 현재 코드와 반대이므로 제거 또는 수정한다.

## 검증 메모

- 정적 대조 완료: packet ID, header 선택, payload layout, codec registry, InGame service 조립, server handler/model/phase permission, 완성 그림 생성 경로.
- `dotnet run --project Tools/WireCheck/WireCheck.csproj`는 삭제된 `HostCanvasAuthority.cs` 참조 때문에 `CS2001`로 실패했다. 현재 wire 검증 도구는 회귀 검증에 사용할 수 없다.
- Server build 시도는 현재 환경에 Visual C++ `Microsoft.Cpp.Default.props`가 없어 실행하지 못했다. 코드 불일치로 인한 실패가 아니라 빌드 도구 부재다.
- Unity Editor/Test Runner 및 실제 2-client + Server Play Mode E2E는 이번 점검 환경에서 실행하지 못했다.
- 기존 작업 트리의 UI PNG 변경 사항은 건드리지 않았다.
