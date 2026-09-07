# Project Documentation Index

`Client/Docs/Project/`는 **제품 기획과 프로젝트 전체 진행 상태**를 담습니다.
코드 구조 문서는 각 코드 옆에 있습니다 — 아래 "다른 곳에 있는 문서"를 보십시오.

## 여기서 시작

- [프로젝트 개요](PROJECT_OVERVIEW.md) — 제품 목표, 저장소 구조, 기술 스택, 씬 목록
- [현재 구현 상태](Dev/CURRENT_STATE.md) — **무엇이 실제로 있는가**
- [최신 작업 핸드오프](Dev/HANDOFF.md)
- [개발 변경 로그](Dev/DEV_LOG.md)

작업 시작 전 규칙은 저장소 루트 [`AGENTS.md`](../../AGENTS.md)에 있습니다.

## 기획 문서

- [게임플레이 명세 (작업용 스펙)](Design/GAMEPLAY_SPEC.md)
- [SSketch 게임 기획서 (완전판) — 1차 원본, 2026-08-26](Design/%5B%EC%99%84%EC%A0%84%ED%8C%90%5D%20SSketch%20%E2%80%94%20%EA%B2%8C%EC%9E%84%20%EA%B8%B0%ED%9A%8D%EC%84%9C.md)
- [BlackCat 모델링 제작 명세](Design/BLACKCAT_MODELING.md)

`.docx` 원본과 레퍼런스 이미지는 저장소 크기 때문에 이관하지 않았습니다.
원본 위치: `specialized_project/ProjectDocs/Design/`, `.../References/`.

## 기술 문서

- [에셋·프리팹 분류 기준](Technical/ASSET_%EB%B6%84%EB%A5%98%EA%B8%B0%EC%A4%80%EB%AC%B8%EC%84%9C.md)

## 재사용 템플릿

- [기능 명세 템플릿](Templates/FEATURE_SPEC_TEMPLATE.md)
- [AI 핸드오프 템플릿](Templates/AI_HANDOFF_TEMPLATE.md)
- [아트 레퍼런스 템플릿](Templates/ART_REFERENCE_TEMPLATE.md)

## 다른 곳에 있는 문서 (여기에 복사하지 마십시오)

| 주제 | 위치 |
|---|---|
| 패킷 / 와이어 규격 | [`PACKET_SPEC.md`](../../../PACKET_SPEC.md) — 코드보다 우선하는 원본 |
| 클라이언트 아키텍처·규칙 | [`Client/Docs/`](../) |
| 클라이언트 네트워크 사용법 | [`Client/Docs/Network/`](../Network/) |
| 서버 설계·계획·결과 | [`Server/docs/`](../../../Server/docs/) (규칙: [`Server/AGENTS.md`](../../../Server/AGENTS.md)) |

## 아카이브

[`Archive/Prototype/`](Archive/Prototype/) — 팀 저장소 이전 단독 프로토타입 시절 문서.
**경로와 클래스 이름이 이 저장소와 다릅니다.** 결정 이력을 찾을 때만 참고하고,
현재 코드를 찾는 데 쓰지 마십시오.

---

문서는 상대 링크를 씁니다. 내용을 바꿀 때는 **소유 문서를 먼저 고치고**, 그 다음
`Dev/HANDOFF.md`에 요약하십시오.
