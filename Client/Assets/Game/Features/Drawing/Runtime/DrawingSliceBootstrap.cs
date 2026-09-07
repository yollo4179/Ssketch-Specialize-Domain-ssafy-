using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// specialized_project의 KeyArtVillageStagingBuilder(Editor 전용, 씬에 직접 배치)를
/// 런타임 구성으로 이식합니다. InGameScene 에셋 자체는 건드리지 않고
/// InGameEntryPoint.Start()에서 한 번 호출됩니다 — CreateGroundIfMissing과 같은 자리.
///
/// ASSET_분류기준문서: 집/그림 스테이션/낮밤 콘솔은 "한 번 또는 드물게 생성"되는
/// 오브젝트라 PoolScope가 아니라 PrefabFactory.Create()로 만듭니다 — LOCAL_PLAYER와
/// 같은 분류입니다. 실제 Prefab 에셋(PF_Cottage/PF_PaintingStation/PF_DayNightConsole)에
/// House/PaintingEasel+CanvasPainter/DayNightController+DayNightButton이 이미 구워져
/// 있으므로, 여기서는 인스턴스별로 달라지는 값(소유주 등)만 Configure합니다.
///
/// 마을 구성: 집 4채(House)를 중심에서 42m 떨어진 사방(동서남북)에, 도둑질 테스트용
/// 그림 스테이션 3개를 중심 반경 3.2m 링에 배치합니다. 플레이어가 실제로 그림을 그릴
/// 자기 소유 스테이션은 링이 아니라 스폰 지점(원점) 바로 앞에 따로 둡니다 — 링 위
/// 4개가 전부 똑같이 생겨 "이게 내 캔버스인지" 구분이 안 되던 문제 때문입니다. 집은
/// 인덱스 0(+X, 동쪽)이 플레이어 소유입니다. 나머지 3채에는 테스트용 완성 그림을
/// 미리 놓아 도둑질 로직을 바로 시험할 수 있게 합니다.
/// </summary>
public static class DrawingSliceBootstrap
{
    private static readonly string[] DirectionNames = { "East", "North", "West", "South" };

    /// <summary>드로잉 도구 수치입니다. EnsureRivalPaintings가 라운드마다 따로 불리므로
    /// (PhaseController가 낮 종료 시 호출) EnsureBuilt에서 받은 값을 들고 있어야 합니다.</summary>
    private static DrawingConfig _drawingConfig;

    /// <remarks>집 링·스테이션 링·콘솔 위치는 <see cref="MapLayoutConfig"/>가 들고 있습니다.
    /// 예전에는 이 파일의 const와 직교좌표로 굳어 있어, 콘솔을 반경 8에서 10으로 옮기려면
    /// 사인/코사인을 손으로 계산해야 했습니다.</remarks>
    public static void EnsureBuilt(
        PrefabFactory prefabs,
        MapLayoutConfig layout,
        PhaseConfig phaseConfig = null,
        DrawingConfig drawingConfig = null,
        PromptConfig promptConfig = null)
    {
        _drawingConfig = drawingConfig;

        // 씬을 다시 들어올 때 이전 매치의 그림 원장이 남아 있으면 안 됩니다 — ID가 계속
        // 커지고 사라진 그림의 기록이 점수 귀속에 섞입니다. 마을을 세우기 전에 비웁니다.
        if (Object.FindFirstObjectByType<House>() == null)
        {
            PaintingAuthorityService.Reset();
        }

        // 씬 시작과 동시에 타이머가 돌기 시작하도록 미리 접근해 생성하고, 기획이 조정하는
        // 값(페이즈 길이/라운드 수/주제 단어)을 주입한다. 설정이 null이면 기본값으로 돈다.
        PhaseController.Instance.Configure(phaseConfig, promptConfig);

        if (Object.FindFirstObjectByType<House>() == null)
        {
            BuildVillage(prefabs, layout);
        }

        if (Object.FindFirstObjectByType<PaintingEasel>() == null)
        {
            BuildPaintingRing(prefabs, layout);
        }

        if (Object.FindFirstObjectByType<DayNightController>() == null)
        {
            Vector3 consolePosition = MapLayoutConfig.PositionOnRing(
                layout.DayNightConsoleRadius, layout.DayNightConsoleAngleDeg);
            prefabs.Create(ePrefabId.DAY_NIGHT_CONSOLE, consolePosition,
                Quaternion.LookRotation(-consolePosition.normalized, Vector3.up));
        }

        // 잠금장치는 문 옆 작은 앵커라 눈에 보이는 것이 없습니다. 확인용 오버레이를
        // 함께 세워 둡니다(기본은 꺼져 있고 F9로 켭니다).
        DoorLockDebugOverlay.Ensure();

        // 1라운드 밤에 훔칠 대상이 있어야 하므로 시작 시점에도 한 번 채운다.
        EnsureRivalPaintings();
    }

    /// <summary>인덱스 0 = 동쪽(+X) = 플레이어 소유 — 그림 스테이션 0(+X)과 같은
    /// 방향으로 맞춰, "내 스테이션과 같은 방향의 집이 내 집" 규칙을 그대로 따른다.
    /// 나머지 3채는 MatchDirector 참가자 명단의 라이벌 3명에게 배정된다 — 점수 귀속이
    /// "밤이 끝난 시점 그림이 있던 집의 주인"이라, 집에 주인이 없으면 그 집에 있던 그림은
    /// 아무에게도 정산되지 않기 때문이다.</summary>
    private static void BuildVillage(PrefabFactory prefabs, MapLayoutConfig layout)
    {
        IReadOnlyList<MatchParticipant> participants =
            PhaseController.Instance.Match.Participants;

        float[] houseAngles = layout.HouseAnglesDeg;

        for (int i = 0; i < houseAngles.Length; i++)
        {
            Vector3 position = MapLayoutConfig.PositionOnRing(
                layout.HouseRingRadius, houseAngles[i]);

            // 오두막 정면(Door, 로컬 -Z)이 중심을 보도록 회전 — LookRotation은 로컬 +Z를
            // 인자 방향으로 돌리므로, -Z(Door)가 중심(원점)을 보게 하려면 +Z는 중심의
            // 반대 방향(position.normalized)을 봐야 한다. (이전엔 부호가 반대라 문이
            // 중심을 등지고 있었다.)
            Quaternion rotation = Quaternion.LookRotation(position.normalized, Vector3.up);

            GameObject cottage = prefabs.Create(ePrefabId.COTTAGE, position, rotation);
            cottage.name = "Cottage_" + DirectionNames[i];

            House house = cottage.GetComponent<House>();
            string ownerLabel = i < participants.Count ? participants[i].Label : string.Empty;
            house.SetOwner(ownerLabel);

            InstallDoorLock(cottage, ownerLabel, i);
        }
    }

    /// <summary>
    /// 집 문에 잠금장치를 답니다 (ITM-009 / CHS-016 / CHS-017).
    ///
    /// <b>테스트 픽스처입니다.</b> 정식 규칙은 저녁 아이템 드래프트에서 자물쇠·도어락을
    /// 뽑은 사람이 직접 설치하는 것인데(ITM-001), 드래프트 경로가 아직 없어 밤에 상대할
    /// 잠금장치가 하나도 없습니다. <c>EnsureRivalPaintings</c>가 라이벌 그림을 대신
    /// 채워 주는 것과 같은 이유이며, 드래프트가 붙으면 함께 사라집니다.
    ///
    /// 로컬 플레이어 집은 잠그지 않습니다 — 자기 집에 드나들 때마다 해제를 시키면
    /// 검증하려는 것(남의 집 침입)이 아니라 자기 집 출입만 번거로워집니다.
    /// 라이벌 집은 자물쇠와 도어락을 번갈아 달아 두 난이도를 모두 눌러 볼 수 있게 합니다.
    /// </summary>
    private static void InstallDoorLock(GameObject cottage, string ownerLabel, int index)
    {
        if (string.IsNullOrEmpty(ownerLabel))
        {
            return;
        }

        DoorLock doorLock = cottage.GetComponentInChildren<DoorLock>();
        if (doorLock == null)
        {
            doorLock = CreateDoorLockAnchor(cottage);
        }

        if (ownerLabel == MatchDirector.LocalPlayerLabel)
        {
            doorLock.Configure(ownerLabel, eDoorLockKind.None);
            return;
        }

        doorLock.Configure(
            ownerLabel,
            index % 2 == 0 ? eDoorLockKind.Padlock : eDoorLockKind.Doorlock);
    }

    /// <summary>
    /// 잠금장치를 <b>문 위치</b>에 세웁니다.
    ///
    /// 오두막 루트에 붙이면 상호작용이 잡히지 않습니다. 문은 루트에서 약 1.9m 떨어져
    /// 있는데 <see cref="DoorLock.InteractionRange"/>가 2.5m라, 문 앞에 선 플레이어는
    /// 루트까지 3m 안팎이 되어 <c>CanInteract</c>에서 걸러집니다.
    ///
    /// 전용 앵커에 트리거 콜라이더를 함께 답니다. <c>PlayerInteractor</c>가
    /// <c>Physics.OverlapSphere</c> 뒤에 <c>GetComponentInParent</c>로 대상을 찾는데,
    /// 오두막의 콜라이더는 루트와 Body에만 있어서 앵커에 콜라이더가 없으면 아예
    /// 후보에 오르지 못합니다.
    /// </summary>
    private static DoorLock CreateDoorLockAnchor(GameObject cottage)
    {
        GameObject anchor = new GameObject("DoorLockAnchor");
        anchor.transform.SetParent(cottage.transform, false);

        // 문짝을 매단 경첩이 곧 문 위치입니다. 프리팹 구조가 바뀌어 경첩을 못 찾으면
        // 오두막 정면(로컬 -Z) 쪽으로 물러난 지점을 씁니다.
        HouseDoor hinge = cottage.GetComponentInChildren<HouseDoor>();
        anchor.transform.position = hinge != null
            ? hinge.transform.position
            : cottage.transform.TransformPoint(new Vector3(0f, 0f, -1.9f));

        SphereCollider zone = anchor.AddComponent<SphereCollider>();
        zone.isTrigger = true;
        zone.radius = 1.2f;
        zone.center = new Vector3(0f, 1f, 0f);

        return anchor.AddComponent<DoorLock>();
    }

    /// <summary>라이벌 3명의 집에 그림이 없으면 채웁니다. 아직 다른 플레이어가 없어 이들은
    /// 실제로 그림을 그리지 않으므로, 매 라운드 낮이 끝날 때 PhaseController가 이걸 호출해
    /// "라이벌들도 그렸다" 상태를 만들어 줍니다 — 이게 없으면 그림이 아침마다 폐기되는
    /// 규칙 때문에 2라운드부터 훔칠 대상이 하나도 없어집니다. 실제 멀티플레이가 붙으면
    /// 통째로 사라질 테스트 픽스처입니다.</summary>
    public static void EnsureRivalPaintings()
    {
        IReadOnlyList<MatchParticipant> participants =
            PhaseController.Instance.Match.Participants;
        Painting[] existing = Object.FindObjectsByType<Painting>(FindObjectsSortMode.None);

        for (int i = 0; i < participants.Count; i++)
        {
            MatchParticipant participant = participants[i];
            if (participant.IsLocalPlayer)
            {
                continue;
            }

            House house = House.FindByOwner(participant.Label);
            if (house == null || HasPaintingIn(existing, house))
            {
                continue;
            }

            Painting painting = BuildTestPainting(participant.Label, TestColorIndex(i - 1));
            house.ReceivePainting(painting);
        }
    }

    private static bool HasPaintingIn(Painting[] paintings, House house)
    {
        foreach (Painting painting in paintings)
        {
            if (painting != null && painting.CurrentHouse == house)
            {
                return true;
            }
        }

        return false;
    }

    private static void BuildPaintingRing(PrefabFactory prefabs, MapLayoutConfig layout)
    {
        // 스테이션은 집과 같은 개수·같은 각도에 선다 — 위 BuildVillage 주석의
        // "내 스테이션과 같은 방향의 집이 내 집" 규칙이 성립하려면 어긋나면 안 된다.
        float[] angles = layout.HouseAnglesDeg;

        for (int i = 0; i < angles.Length; i++)
        {
            // 예전에는 내 캔버스만 스폰 바로 앞(0,0,1.6)에 두어 링에서 빼냈지만, 그러면
            // 시작하자마자 캔버스에 파묻히고 중앙이 꽉 찬다. 이제 넷 다 같은 링에 서고
            // 중앙(스폰 지점)은 비워 둔다 — 내 것은 깃발 색이 같은 방향의 집으로 찾는다.
            bool isOwned = i == 0;
            Vector3 position = MapLayoutConfig.PositionOnRing(layout.StationRingRadius, angles[i]);

            // 캔버스 정면(로컬 +Z, CanvasPainter가 조준 레이를 받는 쪽)이 중심(플레이어가
            // 서 있는 스폰 지점)을 보도록 — 플레이어는 항상 중심 쪽에서 접근하므로, 링
            // 바깥쪽을 보게 하면 안쪽에서 다가온 플레이어가 캔버스 뒷면과 마주치게 된다.
            Quaternion rotation = Quaternion.LookRotation(-position.normalized, Vector3.up);

            GameObject station = prefabs.Create(ePrefabId.PAINTING_STATION, position, rotation);
            station.name = "PaintingStation_" + (i + 1);

            PaintingEasel easel = station.GetComponent<PaintingEasel>();
            easel.Configure(
                isOwned ? MatchDirector.LocalPlayerLabel : "Painter" + (i + 1),
                isOwnedByPlayer: isOwned);

            // 드로잉 도구 수치를 넘겨야 캔버스에 그리기 면(PaintingSurface)이 만들어진다.
            station.GetComponent<CanvasPainter>().Configure(_drawingConfig);
        }
    }

    private static Painting BuildTestPainting(string ownerLabel, int colorIndex)
    {
        GameObject rig = new GameObject("TempCanvasRig");

        GameObject frame = AddBox(rig, "CanvasFrame",
            RuntimeMaterial(new Color(0.62f, 0.47f, 0.30f)),
            new Vector3(0f, 0.62f, 0f), new Vector3(0.92f, 1.16f, 0.05f));
        GameObject canvas = AddBox(rig, "Canvas",
            RuntimeMaterial(CanvasBaseColor()),
            new Vector3(0f, 0.62f, 0.03f), new Vector3(0.82f, 1.06f, 0.02f));

        PaintingSurface surface = PaintingSurface.Ensure(canvas.transform, _drawingConfig);
        if (surface != null)
        {
            PaintTestStrokes(surface, ownerLabel, colorIndex);
        }

        Painting painting = Painting.CreateFromCanvas(frame.transform, canvas.transform, ownerLabel);
        Object.Destroy(rig);
        return painting;
    }

    /// <summary>라이벌 그림에 눈에 보이는 붓질을 몇 개 넣습니다. 실제 플레이어와 똑같이
    /// <see cref="PaintingSurface"/>의 스트로크 API를 거치므로, 이 그림도 벡터 원본을
    /// 가진 진짜 그림입니다 — 훔쳐서 아침 평가에 올려도 그대로 보입니다.</summary>
    private static void PaintTestStrokes(PaintingSurface surface, string ownerLabel, int colorIndex)
    {
        for (int stroke = 0; stroke < 3; stroke++)
        {
            surface.BeginStroke(
                ownerLabel, eBrushType.Normal, colorIndex, 0.05f,
                isEraser: false, isSabotage: false);

            float baseHeight = 0.28f + stroke * 0.22f;
            for (int i = 0; i <= 12; i++)
            {
                float t = i / 12f;
                float wobble = Mathf.Sin(t * 6f + stroke) * 0.08f;
                surface.AppendPoint(new Vector2(0.15f + t * 0.7f, Mathf.Clamp01(baseHeight + wobble)));
            }

            surface.EndStroke();
        }
    }

    private static int TestColorIndex(int index)
    {
        // 팔레트 기준 빨강 / 파랑 / 초록 자리.
        int[] colorIndices = { 1, 5, 4 };
        return colorIndices[index % colorIndices.Length];
    }

    private static Color CanvasBaseColor()
    {
        return _drawingConfig != null
            ? _drawingConfig.CanvasBaseColor
            : new Color(0.96f, 0.93f, 0.85f);
    }

    private static GameObject AddBox(GameObject parent, string name, Material material,
        Vector3 position, Vector3 scale)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        Object.Destroy(box.GetComponent<Collider>());
        box.GetComponent<Renderer>().sharedMaterial = material;
        box.transform.SetParent(parent.transform, false);
        box.transform.localPosition = position;
        box.transform.localScale = scale;
        return box;
    }

    private static Material RuntimeMaterial(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        Material material = new Material(shader);
        material.SetColor("_BaseColor", color);
        return material;
    }
}
