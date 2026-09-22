# Separate Humanoid players

The legacy player prefabs and their Animator Controllers stay in their existing locations. In the Unity Editor, run **Tools > Player > Create Separate Humanoid Players And Connect To Game**. The tool copies the five gameplay player prefabs to `Assets/Game/Features/Player/Prefabs/ConceptCharacters/Humanoid`, puts the matching Humanoid model in each copy, and creates shared default, bat, and gun controllers under `Assets/Game/Features/Player/Animations/Humanoid`.

The tool changes the five player entries (IDs 103–107) in `PrefabCatalog` to point to the new copies. It adds mappings for the three new controllers to `CharacterModeCatalog` while retaining all legacy mappings. It assigns the Humanoid upper-body mask to the copied controllers. `PlayerAnimationConfig` and the legacy prefabs and controllers remain unchanged. The Humanoid player copies have their own hit and stun clips on `PlayerAnimatorDriver`.

After running the menu, inspect the five new prefabs, three new controllers, and two catalog changes. In Play Mode check all five skins: idle/walk, carrying/drawing, bat and gun attacks, hit/stun, weapon attachment, first-person hiding, collision height, and camera framing. Visual inspection may reveal a need to tune per-character attachment positions or framing.

The C# project builds. Unity asset generation and Play Mode have not run because this project was already open in another Unity process when batch mode was attempted.

## Implemented item animation showcase

Run **Tools > Player > Build Implemented Item Animation Showcase** to generate and open `Assets/Game/Tools/Scenes/HumanoidItemAnimationShowcase.unity`. Press Play to compare the five separate Humanoid player visuals with the seven items currently supplied by `NightItemEquipmentBinder`. Select an item and idle, walk, or attack, or cycle through the seven attacks automatically.

The scene is an animation and item attachment preview. It does not fire projectiles, apply damage, or connect to the network. Only the bat and pistol currently have dedicated attack Controller mappings in `CharacterModeCatalog`; the other items appear with their default holding pose and are explicitly marked as having no dedicated attack animation. The electric shocker currently has no model asset, so the scene shows a placeholder shape for it.

## 아이템 플레이 테스트 씬

`Assets/Game/Tools/Scenes/HumanoidItemGameplay{Pig,Dog,Cat,Chick,Bunny}.unity`는
`InGameSandbox`의 맵과 실제 `InGameEntryPoint`를 사용한다. 각 씬의
`_playerCharacter`만 해당 Humanoid 프리팹 ID로 지정했다. Legacy 플레이어와
일반 인게임 씬은 변경하지 않는다.

Play Mode에서 WASD 이동, Shift 달리기, E 줍기, G 버리기, 좌클릭 사용,
우클릭 원거리 조준, R 재장전, 1 맨손/2 다시 들기를 확인한다. 시작 시
`CombatSliceBootstrap.EnsurePistolAndClubTestBuilt`가 구현된 7종을 맵의
`MapLayoutConfig.ItemPickupPosition(2..8)`에 배치한다. 샌드박스 씬은
오프라인 테스트 전용으로 낮에도 장착 아이템 사용이 가능하다. G 버리기는
이 씬의 오프라인 모드에서만 동작한다. 멀티플레이에서는 기존 호스트 권위
버리기 제한을 유지한다.

Unity에서 씬을 열고 Play Mode로 이동·줍기·버리기·사용을 직접 확인해야 한다.
이 파일 생성 시에는 C# 컴파일만 확인했다.

### Humanoid 손 장착 방향

Humanoid 프리팹 5종의 `CharacterRig > Item Grip Correction Euler`는
`(0, 0, 180)`이다. 손 본에 붙는 총·근접 아이템 소켓에만 이 회전을 더해
상하가 뒤집힌 장착 방향을 보정한다. 원격 플레이어 소켓과 아이템 애니메이션
쇼케이스에도 같은 회전을 적용했다. Legacy 리그의 기본값은 `(0, 0, 0)`이다.
프리팹을 다시 생성해도 `HumanoidPlayerMigration`이 보정값을 지정한다.
Unity Play Mode에서 5종의 3인칭 장착 모습을 확인하고, 필요한 미세 조정은
각 프리팹의 이 값에서 수행한다.
