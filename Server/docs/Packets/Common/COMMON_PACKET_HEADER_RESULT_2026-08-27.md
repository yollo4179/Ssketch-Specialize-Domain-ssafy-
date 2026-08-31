# 공통 PacketHeader 정의 결과 (2026-08-27)

## 구현 및 검증

| 항목 | 기준 | 판정 |
|---|---|---:|
| 위치 | `Packets\Common\PacketHeader.h` | O |
| 필드 순서 | `uint16 size`, `uint16 packetId`, `uint32 sequence` | O |
| Wire 정렬 | `#pragma pack(1)` | O |
| 전체 크기 | 8 bytes `static_assert` | O |
| RoomPacket 중복 Header | 제거 후 공통 Header include | O |
| 패킷 번호 | `PacketIdentifier.h`에서 단일 관리 | O |
| 패킷 결과 코드 | `PacketResultCode.h`에서 단일 관리 | O |

C# 대응 구조체는 `ushort size`, `ushort packetId`, `uint sequence` 순서를 유지하고 `Pack = 1`을 적용한다.

요청은 0이 아닌 `sequence`를 사용하고 응답은 같은 값을 돌려준다. Broad 알림은 `sequence = 0`을 사용한다. 별도 `RequestId` 필드는 두지 않는다.

## 트러블슈팅 및 캡처

- 다른 Packet 폴더에서 별도 Header를 다시 정의하면 타입 중복과 Wire 불일치가 발생할 수 있으므로 이 파일만 include한다.
- Solution Explorer에서 `Packets > Common > PacketHeader.h`와 `Packets > Room > RoomPacket.h`가 함께 보이는 화면을 캡처한다.
