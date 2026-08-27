# DummyClient TCP 패킷 파서 구현 결과 (2026-08-27)

## 0. 범위

| 항목 | 결과 | 비고 |
|---|---:|---|
| TCP recv 반복 호출 | O | 서버 종료 또는 오류까지 수신 |
| TCP stream 누적 버퍼 | O | 분할/결합 수신 처리 |
| 패킷 헤더 파싱 | O | totalSize, packetId |
| CMD 출력 | O | ID와 크기만 출력 |
| 서버 ClientSession 수정 | X | 역할 경계상 수정하지 않음 |
| 패킷별 payload 구조 파싱 | X | 공통 패킷 명세가 아직 없음 |

## 1. 임시 패킷 계약

| 오프셋 | 크기 | 필드 | 인코딩 |
|---:|---:|---|---|
| 0 | 2 bytes | totalSize | little-endian uint16 |
| 2 | 2 bytes | packetId | little-endian uint16 |
| 4 | 가변 | payload | 패킷별 정의 예정 |

- 최소 패킷 크기: 4 bytes
- 최대 패킷 크기: 4,096 bytes
- TCP recv 한 번과 패킷 하나가 일치한다고 가정하지 않는다.
- 현재 계약은 임시이며 역할 A의 PacketHeader가 확정되면 동일 정의를 공유해야 한다.

## 2. 출력 기준

정상 패킷은 다음 형태로 CMD에 출력한다.

`[Recv Packet] id=100, size=12, payload=8 bytes`

payload 원문과 hex dump는 비밀번호 등 민감 정보 노출을 막기 위해 출력하지 않는다.

## 3. 검증 기준

| ID | 항목 | 합격 기준 | 현재 |
|---|---|---|---:|
| DCP-01 | 완전한 패킷 | 한 번 Push에서 한 패킷 출력 | O |
| DCP-02 | 분할 패킷 | 여러 Push 후 정확히 한 패킷 출력 | O |
| DCP-03 | 결합 패킷 | 한 Push에서 여러 패킷 순서대로 출력 | O |
| DCP-04 | 잘못된 크기 | 4 미만 또는 4096 초과 거절 | O |
| DCP-05 | x64 Debug 빌드 | DummyClient 빌드 성공 | O |
| DCP-06 | x64 Release 빌드 | DummyClient 빌드 성공 | O |

### 실행 결과

- 파서 독립 테스트: `packet_parser_test_exit_code=0`
- x64 Debug 전체 빌드: `packet_debug_build_exit_code=0`
- x64 Release 전체 빌드: `packet_release_build_exit_code=0`
- 테스트 실행 파일과 목적 파일은 검증 후 제거했다.

## 4. 트러블슈팅 포인트

### 서버 패킷 명세 부재

- 현상: 저장소에 PacketHeader, packetId, payload 구조가 아직 없다.
- 대응: DummyClient 내부에 4바이트 임시 헤더를 정의했다.
- 후속: 역할 A의 공통 패킷 헤더가 생기면 중복 정의를 제거하고 공통 헤더를 include한다.

### 기존 Hello 송신

- 현재 DummyClient는 연결 직후 헤더가 없는 `Hello` 5바이트를 서버로 보낸다.
- 서버가 패킷 프레이밍을 적용하면 이 송신도 정식 패킷으로 교체해야 한다.
- 이번 작업은 서버에서 DummyClient로 오는 수신 파싱만 대상으로 하므로 기존 송신은 유지했다.

### CMD 대기

- 현재 서버가 응답 패킷을 보내지 않으면 DummyClient는 정상적으로 blocking recv에서 대기한다.
- CMD에 패킷을 표시하려면 서버가 위 임시 계약 또는 추후 확정 계약으로 패킷을 보내야 한다.

## 5. 캡처할 이미지

1. 서버 연결 후 `[Recv Packet]`이 표시된 DummyClient CMD
2. 분할 패킷과 결합 패킷 테스트 결과
3. 잘못된 size를 거절하는 `[Packet Error]` 화면
4. Debug/Release DummyClient 빌드 성공 화면

비밀번호와 payload 원문은 캡처하지 않는다.
