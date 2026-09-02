# 서드파티 에셋 목록

> 작성일: 2026-09-02
> 도입 정책·반입 절차는 [THIRD_PARTY_ASSETS.md](THIRD_PARTY_ASSETS.md) 참고.
> 이 목록은 **구매/보유한 팩** 전체다. 그중 실제로 골라 써서 저장소에 올라간 파일은
> [THIRD_PARTY_USED_LIST.md](THIRD_PARTY_USED_LIST.md)에 따로 정리한다.

양식:

```
Asset - Category Name
Link
description
ScreenShot 또는 참고자료
```

---

## Asset - Music

### Casual & Mobile Music and Sounds Pack — $29.99

https://assetstore.unity.com/packages/audio/music/casual-mobile-music-and-sounds-pack-292853

bgm + 효과음 세트

*(스크린샷 / 참고자료: )*

---

### Town Music Pack Volume 2

https://assetstore.unity.com/packages/audio/music/town-music-pack-volume-2-209185

*(설명: )*

*(스크린샷 / 참고자료: )*

---

### Ultimate Game Music Collection

https://assetstore.unity.com/packages/audio/music/orchestral/ultimate-game-music-collection-37351

*(설명: )*

*(스크린샷 / 참고자료: )*

---

## Asset - Character

### Cute Humanoid Animals — $19.99

https://assetstore.unity.com/packages/3d/characters/cute-humanoid-animals-230024

리깅되어있는 휴머노이드-동물 세트, 특정 행위 잡기, 숨기, 인사하기, 옆으로 걷기등 구현되어 있음

*(스크린샷 / 참고자료: )*

---

## Asset - Map or Pack

### 로우 폴리 최상의 팩 (Low Poly Ultimate Pack) — $150

https://assetstore.unity.com/packages/3d/props/low-poly-ultimate-pack-54733

종합 맵, 오브젝트 등 모든거 세트, 사람 리깅 포함되어 있으나 마네킹수준

*(스크린샷 / 참고자료: )*

---

### POLYGON - Meadow Forest - Nature Biomes - 3D Environment Art by Synty

https://assetstore.unity.com/packages/3d/vegetation/trees/polygon-meadow-forest-nature-biomes-3d-environment-art-by-synty-234255

최상급 환경팩, 기후까지 구현

*(스크린샷 / 참고자료: )*

---

### POLYGON - Nature Pack - Art by Synty

https://assetstore.unity.com/packages/3d/vegetation/trees/polygon-nature-pack-art-by-synty-120152

최상급 환경팩, 기후까지 구현

*(스크린샷 / 참고자료: )*

---

### POLYGON - Ancient Empire Pack - Art by Synty

https://assetstore.unity.com/packages/3d/environments/historic/polygon-ancient-empire-pack-art-by-synty-224020

로마 종합 세트

*(스크린샷 / 참고자료: )*

---

### POLYGON - Tropical Jungle - Nature Biomes - 3D Environment Art by Synty

https://assetstore.unity.com/packages/3d/environments/landscapes/polygon-tropical-jungle-nature-biomes-3d-environment-art-by-synt-234253

이거 밤 표현 괜찮은듯합니다

*(스크린샷 / 참고자료: )*

---

### Arctic - Low Poly 3D Models Pack

https://assetstore.unity.com/packages/3d/environments/arctic-low-poly-3d-models-pack-226358

오로라 효과 괜찮은듯

*(스크린샷 / 참고자료: )*

---

## Asset - FX

### POLYGON - Particle FX Pack - Art by Synty

https://assetstore.unity.com/packages/vfx/particles/polygon-particle-fx-pack-art-by-synty-168372

여러 이펙트, 효과들

*(스크린샷 / 참고자료: )*

---

## Asset - GUI

### Ultimate Clean GUI Pack

https://assetstore.unity.com/packages/2d/gui/ultimate-clean-gui-pack-154574

*(설명: )*

*(스크린샷 / 참고자료: )*

---

## 부록 — 현재 프로젝트 반입 상태 (2026-09-02 기준)

원본 목록에는 없던 내용이다. 확인해서 덧붙였으니 필요 없으면 이 절만 지우면 된다.

| 에셋 | 반입 여부 | 경로 |
|---|---|---|
| Cute Humanoid Animals | 반입됨 | `Assets/ThirdParty/Cute Humanoid Animals/` |
| Low Poly Ultimate Pack | 반입됨 | `Assets/ThirdParty/polyperfect/` |
| POLYGON Meadow Forest | 반입됨 | `Assets/ThirdParty/Synty/PolygonNatureBiomes/PNB_Meadow_Forest/` |
| POLYGON Nature Pack | 반입됨 | `Assets/ThirdParty/Synty/PolygonNature/` |
| POLYGON Ancient Empire | 반입됨 | `Assets/ThirdParty/Synty/PolygonAncientEmpire/` |
| POLYGON Tropical Jungle | 반입됨 | `Assets/ThirdParty/Synty/PolygonNatureBiomes/PNB_Tropical_Jungle/` |
| Arctic Low Poly | 반입됨 | `Assets/ThirdParty/ithappy/Arctic/` |
| POLYGON Particle FX | 반입됨 | `Assets/ThirdParty/Synty/PolygonParticleFX/` |
| Town Music Pack Volume 2 | 반입됨 | `Assets/ThirdParty/Town Music Pack Volume 2/` |
| Casual & Mobile Music and Sounds Pack | **미반입** | — |
| Ultimate Game Music Collection | **미반입** | — |
| Ultimate Clean GUI Pack | **미반입** | — |

반입된 팩들은 전부 `.gitignore` 대상이라 **원본은 저장소에 올라가지 않는다.** 각자 Asset Store에서
받아 같은 경로에 임포트해야 한다. 실제로 쓰기로 정한 파일만 `Assets/ThirdPartyUsed/`로 옮겨
커밋한다(절차는 [THIRD_PARTY_ASSETS.md](THIRD_PARTY_ASSETS.md) "재추출 절차").
