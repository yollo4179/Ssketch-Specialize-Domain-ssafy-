# 소리 파일 두는 곳

배경음악과 효과음 원본을 여기 둡니다. 재생 코드는
`Assets/Game/Infrastructure/Audio/` 에 있습니다.

```
Shared/Audio/
├─ BGM/          배경음악
└─ SFX/
   ├─ UI/        버튼, 창 열고 닫기
   ├─ Player/    발소리, 점프, 착지
   ├─ Drawing/   붓질, 캔버스 완성
   ├─ Combat/    발사, 타격, 기절
   ├─ Interact/  줍기, 놓기, 문, 승강장
   ├─ Phase/     낮·밤·아침 전환, 평가
   └─ Duel/      결투 시작, 장외, 승부
```

갈래는 `eSfxId` 의 번호 구간과 같습니다 — 번호만 봐도 어느 폴더인지 압니다.

## 서드파티 곡은 여기 두지 않습니다

Asset Store 팩에서 고른 곡은 `Assets/ThirdPartyUsed/<팩 이름>/` 에 팩 구조를 유지해
둡니다(`Docs/THIRD_PARTY_ASSETS.md`). 여기는 **우리가 만든 소리**의 자리입니다.
카탈로그가 번호로 물고 있으니 어느 쪽에 있어도 재생 코드는 같습니다.

지금 흐르는 배경음악 6곡은 전부 `ThirdPartyUsed/Ultimate Game Music Collection/` 에
있고, 어느 화면·페이즈에서 어떤 곡이 흐르는지는
`Assets/Game/App/Runtime/Audio/BgmPlan.cs` 가 정합니다.

## 팩 소리를 가공해 쓴 것은 출처를 적습니다

서드파티 팩에서 가져다 **가공한** 소리는 팩에 없는 파일이라 `ThirdPartyUsed/` 에
두지 않고 여기 둡니다. 대신 **원본과 레시피를 남깁니다** — 원본 팩은 `.gitignore`
대상이라(`Docs/THIRD_PARTY_ASSETS.md` 규칙 3) 다른 PC 에는 아예 없고, 적어 두지
않으면 다시 만들 수 없습니다.

| 파일 | 원본 | eSfxId |
|---|---|---|
| `SFX/Combat/WeaponWhoosh.wav` | `Assets/Epic Toon FX/Sound/etfx_shoot_grenade.wav` | `WEAPON_FLIGHT_WHOOSH` |

원본은 때리고 사라지는 발사음이라 **피치만 낮추면 "휙" 이 아니라 둔한 총성**이 됩니다.
다가오는 구간(피치 0.78, 뒤집기)과 지나가는 구간(피치 0.64)을 크로스페이드해
도플러와 부풀림을 만들었습니다.

```bash
SRC="Assets/Epic Toon FX/Sound/etfx_shoot_grenade.wav"
F="lowpass=f=1900,highpass=f=170,atrim=0:0.30,asetpts=PTS-STARTPTS"
ffmpeg -i "$SRC" -af "asetrate=48000*0.78,aresample=48000,$F,areverse" -ac 1 -ar 44100 _r.wav
ffmpeg -i "$SRC" -af "asetrate=48000*0.64,aresample=48000,$F"          -ac 1 -ar 44100 _b.wav
ffmpeg -i _r.wav -i _b.wav -filter_complex \
  "[0][1]acrossfade=d=0.13:c1=tri:c2=tri[x];[x]silenceremove=start_periods=1:start_threshold=-50dB:start_silence=0.02,afade=t=in:st=0:d=0.07,areverse,silenceremove=start_periods=1:start_threshold=-50dB:start_silence=0.03,areverse,loudnorm=I=-15:TP=-2:LRA=11" \
  -ac 1 -ar 44100 -c:a pcm_s16le WeaponWhoosh.wav
```
## Resources 에 넣지 마십시오

`Infrastructure/Audio/Resources/` 에는 믹서와 `AudioCatalog` 에셋만 둡니다. 소리 파일을
`Resources` 에 넣으면 **쓰지 않는 것까지 전부 빌드에 실려** 용량이 불어납니다.
카탈로그가 참조하므로 여기 두면 됩니다.

## 파일 형태

| | BGM | 효과음 |
|---|---|---|
| 형식 | `.ogg` (또는 `.wav`) | `.wav` |
| 채널 | 스테레오 | **모노** |
| 길이 | 루프 가능한 구간 | 보통 2초 이내 |

**효과음은 모노로 넣습니다.** 월드 소리(`PlaySfxAt`)는 3D 로 재생되는데, 스테레오
클립은 3D 정위가 뭉개져 어디서 나는지 알 수 없게 됩니다. 원본이 스테레오면 임포트
설정에서 `Force To Mono` 를 켜십시오.

## 임포트 설정

둘의 요구가 정반대라 그대로 두면 메모리를 크게 낭비합니다.

| | Load Type | Compression |
|---|---|---|
| BGM | `Streaming` | `Vorbis` |
| 효과음 | `Decompress On Load` | `ADPCM` 또는 `PCM` |

BGM 을 통째로 메모리에 올리면 곡당 수십 MB 입니다. 반대로 짧은 효과음을
`Streaming` 으로 두면 재생마다 디스크를 읽어 **발사음이 한 박자 늦게 납니다.**

## 넣은 뒤에

파일만 넣는다고 울리지 않습니다. 세 가지가 필요합니다.

1. `eSfxId` 또는 `eBgmId` 에 번호를 추가합니다. **기존 번호는 바꾸지 마십시오** —
   카탈로그가 번호로 클립을 물고 있어 다시 매기면 소리가 조용히 뒤바뀝니다.
2. `Infrastructure/Audio/Resources/AudioCatalog.asset` 에 번호와 클립을 잇습니다.
3. 소리가 나야 하는 자리에서 `services.Audio.PlaySfx(...)` 를 부릅니다.
