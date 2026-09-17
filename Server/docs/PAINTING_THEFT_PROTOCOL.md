# 그림 훔치기 서버 규칙 및 연동

## 상태와 점수

- OriginalOwner는 원작자이며 변경하지 않는다. 서버 ArtworkId는 원작자 PlayerId이다.
- CurrentOwner는 마지막으로 그림이 들어간 집의 주인이다.
- Carrier는 운반자이며 CurrentOwner와 독립이다.
- 밤 시작 시 참가자별 그림(빈 그림 포함)을 원작자 소유로 초기화한다. 실제 위치 배치는 Client가 담당한다.
- 기존 2408 그림 commit 승인 시 Carried는 들기, WorldDynamic은 놓기로 적용한다. 들기/놓기는 소유권을 변경하지 않는다.
- 한 플레이어당 한 그림, 한 그림당 한 운반자만 허용한다. 자기 그림 들기와 자기 집 진입도 허용한다.
- 집 이탈은 2414의 HouseOwnerPlayerIdentifier=0으로 전송한다. 마지막 소유권은 유지하고 CurrentHouseOwner만 0으로 바꾼다.
- 밤 종료 시 운반만 해제한다. 평가 스냅샷과 누적 점수는 CurrentOwner 기준이다.
- 운반자 이탈 또는 그림 오브젝트 despawn도 운반만 해제하고 소유권을 유지한다.
- 게임 재시작/라운드 종료 시 오브젝트 연결과 운반/소유권 상태를 정리한다.

## 기존 패킷과의 연결

현재 그림 prefab definition은 646이다. 2400 스폰의 OwnerEntityIdentifier를 원작자의 PlayerId로 변환하여
ObjectEntityId → ArtworkId를 고정한다. 현재 라운드의 Night에서 참가자를 원작자로 한 스폰만 등록한다.
같은 라운드의 같은 원작자에게 두 개의 그림 오브젝트를 등록할 수 없다.
기존 PaintingIdentifier는 Client에서 월드 오브젝트 ID로 전송하므로 ArtworkId로 직접 해석하지 않는다.

2408은 PaintingIdentifier=ObjectEntityIdentifier로 보내며, 들기는 Mode=Carried,
놓기는 Mode=WorldDynamic이다. 요청·revision·호스트·epoch 검증과 운반 제약 검증을 모두 통과해야 적용한다.
Night 종료 이후 또는 이전 라운드의 오브젝트에는 적용하지 않는다.

## 집 진입·이탈: C2SArtworkHouseEntryRequest (2414)

집의 물리 영역 판정은 Client에 있다. 현재 Unity 호스트가 판정한 이벤트만 서버에 제출한다.
서버는 거리/좌표로 집 진입을 재판정하지 않는다. 게스트가 직접 보내는 소유권 변경은 거절한다.

TCP, little-endian, pack(1), 총 35바이트.

| 필드 | 형식 |
|---|---|
| size, packetId | uint16, uint16 |
| RoomIdentifier, WorldEpoch, AuthorityEpoch | uint32 각각 |
| GameLoopId | uint32 |
| Round | uint8 |
| ObjectEntityIdentifier | uint16 |
| HouseOwnerPlayerIdentifier | uint64, 집 안이면 집 주인 PlayerId, 집 밖이면 0 |
| Sequence | uint32 |

Sequence는 그림 오브젝트별 1부터 증가시키며 같은 스폰 수명 내에서 재사용하거나 되감지 않는다.
서버는 이전 값 이하를 거절한다. GameLoopId/round/epoch, 현재 호스트, Night 진행 상태,
등록된 그림 오브젝트, 방에 존재하는 집 주인을 검사한다.
운반자가 누구인지는 소유권 귀속에 영향을 주지 않는다. 놓인 그림의 집 진입도 호스트가 판정해 전송할 수 있다.

## 소유권 방송: S2CArtworkOwnershipNotification (2415)

TCP, little-endian, pack(1), 전체 스냅샷.
총 길이는 10 + ArtworkCount * 40 바이트이다. 기존 32바이트 항목에서 확장했으므로 Client 코덱을 함께 갱신해야 한다.

| 필드 | 형식 |
|---|---|
| size, packetId | uint16, uint16 |
| GameLoopId | uint32 |
| Round, ArtworkCount | uint8, uint8 |
| ArtworkIdentifier, OriginalOwner, CurrentOwner, Carrier, CurrentHouseOwner | uint64 각각, ArtworkCount회 반복 |

Carrier=0은 운반자 없음이다. 배열 순서는 의미가 없고 ArtworkIdentifier로 매핑한다.
밤 시작, 들기/놓기 확정, 집 진입, 밤 종료, 운반자 이탈, despawn 정리 시 방송한다.
Client는 현재 판·라운드에 맞는 스냅샷을 적용하고, OriginalOwner로 텍스처를 식별하며
CurrentOwner로 점수 귀속을 표시한다. 기존 2301에는 소유권 필드가 없으므로 2415를 함께 사용한다.

## 적용 범위와 후속 연동

Server만 수정했다. Client는 2414 집 진입·이탈 송신과 2415 소유권/현재 집 상태 수신을 추가해야 한다.

## 빛기둥과 위치 동기화 확인

빛기둥은 Client에서 그림의 자식으로 두고 Night 중 CurrentHouseOwner=0일 때만 활성화한다.
집에 재진입하면 숨기고, 밤 종료/평가/오브젝트 제거 시에도 숨긴다. 집 안팎 이벤트는 호스트가
그림 자체의 위치로 판정한다. 여러 집 콜라이더가 겹칠 때도 단일 현재 집을 결정해 순서대로 전송해야 한다.
서버는 위치를 추정하지 않고 2415를 모든 참가자에게 방송한다. 빛기둥 전용 좌표는 추가하지 않았다.

WorldSnapshot(2002/2003)에는 Bodies와 BodyStateRecord의 좌표·회전 필드가 있다.
하지만 현재 HostAuthorityWorldBridge.OnSnapshotCaptured는 Array.Empty<HostBodyStateRecord>()를 보내므로
실제 그림 위치가 이 경로로 전송되지는 않는다. WorldSnapshotService에는 Bodies 수신 저장 경로가 있다.
운반 중 PaintingNetworkBridge는 원격 캐릭터의 손에 붙이고, 바닥에서는 Detach만 실행한다.
WorldObjectService의 2409 변환도 좌표를 보존하지 않는다. 이후 Client에서 바닥 그림 위치 동기화를
연결해야 모든 참가자에게 그림과 자식 빛기둥이 동일한 위치에 보인다.
기존 들기/놓기 2408은 서버 상태에 연결했지만, 새 집 진입 이벤트를 송신하지 않으면
실제 게임의 CurrentOwner는 원작자에서 바뀌지 않는다. 위치·애니메이션·집 콜라이더는 변경하지 않았다.

보충 규칙으로 운반자 접속 종료 시 Carry만 해제하고 소유권은 유지하도록 구현했다.
퇴장한 집 주인의 기존 소유권은 보존하지만, 퇴장 후 새로 그 집에 들어가는 이벤트는 거절한다.
그림의 정확한 낙하 위치와 퇴장한 집 사용 정책을 바꾸려면 후속 규칙이 필요하다.
