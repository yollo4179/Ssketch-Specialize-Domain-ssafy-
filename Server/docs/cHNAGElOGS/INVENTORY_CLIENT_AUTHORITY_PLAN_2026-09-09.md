# 인벤토리·소유권 클라이언트 변경 기록 — 2026-09-09

## 확정한 책임 경계

| 관심사 | 담당 |
| --- | --- |
| 전체 아이템 Entity, 소유권, mode, revision의 진실값 | Unity Host 원장 |
| 세션·방·epoch·현재 Host 출처 검증 및 relay | C++ 서버 |
| 자신의 무기/그림 목록과 선택 상태의 로컬 복제 | 소유자 클라이언트 |
| 다른 플레이어가 현재 들고 있는 무기·운반 그림 표현 | 관찰자 클라이언트 |
| 슬롯·아이콘·선택 테두리 표시 | Inventory UI |

아이템이 인벤토리에 들어가도 entity id는 바뀌지 않는다. 인벤토리는 entity id를 보관하는 컨테이너이고, ObjectState의 ownership/mode 변경은 Host commit만 확정할 수 있다.

## Client 구현 현황

- `Client/Assets/Game/Features/Player/Session/Inventory/PlayerInventoryContainer.cs`를 추가했다.
- 카테고리는 현재 `Weapon`, `Painting`만 지원한다.
- `SelectedWeaponEntityIdentifier`는 현재 손에 표시·사용할 무기, `CarriedPaintingEntityIdentifier`는 운반 중인 그림을 가리킨다.
- `Apply()`는 commit/baseline 상태를 검증한 후 한 번에 반영하며, 유효하지 않은 선택 entity가 포함되면 기존 상태를 유지한다.
- `Changed` 이벤트와 `PlayerInventoryPresenter`/`IPlayerInventoryView`를 추가했다. Presenter는 컨테이너 변경을 구독해 UI에 읽기 전용 스냅샷을 전달한다.
- Editor test는 무기 선택, 제거 시 선택 해제, 카테고리 분리, 실패한 Apply의 원자성, presenter 갱신을 확인한다.

## 공개 범위

- 소유자에게만 전체 `InventoryContainer` 목록을 전달한다.
- 다른 클라이언트에는 상대의 전체 인벤토리 목록을 보내지 않는다.
- 관찰자에게 필요한 것은 공개 `EquipmentState.SelectedWeaponEntityId`, `EquipmentState.CarriedPaintingEntityId`와 해당 entity의 공개 ObjectState뿐이다.

## 다음 작업

1. Host commit codec이 확정되면 Object/Equipment/Inventory record를 container와 EquipmentPresenter에 원자 적용한다.
2. UI prefab/slot 정책이 정해지면 Weapon/Painting 목록과 선택 상태를 표시하는 `InventoryUI`가 `IPlayerInventoryView`를 구현하게 한다.
3. 실제 Unity Host에서 pickup·무기 선택·그림 운반·drop commit을 검증한다.
