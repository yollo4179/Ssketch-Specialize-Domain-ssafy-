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
    private const float CottageRadius = 42f;
    private const float StationRadius = 3.2f;
    private const int HouseCount = 4;

    private static readonly string[] DirectionNames = { "East", "North", "West", "South" };

    // 플레이어 스폰(원점, +Z 바라봄) 바로 앞 — 캔버스 정면이 플레이어를 보도록 배치.
    private static readonly Vector3 OwnedStationPosition = new Vector3(0f, 0f, 1.6f);

    private static readonly Vector3 DayNightConsolePosition = new Vector3(-5.66f, 0f, -5.66f); // radius 8, 225도

    public static void EnsureBuilt(PrefabFactory prefabs, PhaseConfig phaseConfig = null)
    {
        // 씬 시작과 동시에 타이머가 돌기 시작하도록 미리 접근해 생성하고, 기획이 조정하는
        // 값(페이즈 길이/라운드 수)을 주입한다. phaseConfig가 null이면 기본값으로 돈다.
        PhaseController.Instance.Configure(phaseConfig);

        if (Object.FindFirstObjectByType<House>() == null)
        {
            BuildVillage(prefabs);
        }

        if (Object.FindFirstObjectByType<PaintingEasel>() == null)
        {
            BuildPaintingRing(prefabs);
        }

        if (Object.FindFirstObjectByType<DayNightController>() == null)
        {
            prefabs.Create(ePrefabId.DAY_NIGHT_CONSOLE, DayNightConsolePosition,
                Quaternion.LookRotation(-DayNightConsolePosition.normalized, Vector3.up));
        }

        // 1라운드 밤에 훔칠 대상이 있어야 하므로 시작 시점에도 한 번 채운다.
        EnsureRivalPaintings();
    }

    /// <summary>인덱스 0 = 동쪽(+X) = 플레이어 소유 — 그림 스테이션 0(+X)과 같은
    /// 방향으로 맞춰, "내 스테이션과 같은 방향의 집이 내 집" 규칙을 그대로 따른다.
    /// 나머지 3채는 MatchDirector 참가자 명단의 라이벌 3명에게 배정된다 — 점수 귀속이
    /// "밤이 끝난 시점 그림이 있던 집의 주인"이라, 집에 주인이 없으면 그 집에 있던 그림은
    /// 아무에게도 정산되지 않기 때문이다.</summary>
    private static void BuildVillage(PrefabFactory prefabs)
    {
        IReadOnlyList<MatchParticipant> participants =
            PhaseController.Instance.Match.Participants;

        for (int i = 0; i < HouseCount; i++)
        {
            float angle = i * (360f / HouseCount) * Mathf.Deg2Rad;
            Vector3 position = new Vector3(
                Mathf.Cos(angle) * CottageRadius, 0f, Mathf.Sin(angle) * CottageRadius);

            // 오두막 정면(Door, 로컬 -Z)이 중심을 보도록 회전 — LookRotation은 로컬 +Z를
            // 인자 방향으로 돌리므로, -Z(Door)가 중심(원점)을 보게 하려면 +Z는 중심의
            // 반대 방향(position.normalized)을 봐야 한다. (이전엔 부호가 반대라 문이
            // 중심을 등지고 있었다.)
            Quaternion rotation = Quaternion.LookRotation(position.normalized, Vector3.up);

            GameObject cottage = prefabs.Create(ePrefabId.COTTAGE, position, rotation);
            cottage.name = "Cottage_" + DirectionNames[i];

            House house = cottage.GetComponent<House>();
            house.SetOwner(i < participants.Count ? participants[i].Label : string.Empty);
        }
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

            Painting painting = BuildTestPainting(participant.Label, TestAccentColor(i - 1));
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

    private static void BuildPaintingRing(PrefabFactory prefabs)
    {
        for (int i = 0; i < HouseCount; i++)
        {
            bool isOwned = i == 0;
            Vector3 position = isOwned
                ? OwnedStationPosition // 플레이어 소유 캔버스는 링이 아니라 스폰 바로 앞.
                : RingPosition(i);

            // 캔버스 정면(로컬 +Z, CanvasPainter가 조준 레이를 받는 쪽)이 중심(플레이어가
            // 서 있는 스폰 지점)을 보도록 — 플레이어는 항상 중심 쪽에서 접근하므로, 링
            // 바깥쪽을 보게 하면 안쪽에서 다가온 플레이어가 캔버스 뒷면과 마주치게 된다.
            Quaternion rotation = Quaternion.LookRotation(-position.normalized, Vector3.up);

            GameObject station = prefabs.Create(ePrefabId.PAINTING_STATION, position, rotation);
            station.name = "PaintingStation_" + (i + 1);

            PaintingEasel easel = station.GetComponent<PaintingEasel>();
            easel.Configure("Player", isOwnedByPlayer: isOwned);
        }
    }

    private static Vector3 RingPosition(int index)
    {
        float angle = index * (360f / HouseCount) * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(angle) * StationRadius, 0f, Mathf.Sin(angle) * StationRadius);
    }

    private static Painting BuildTestPainting(string ownerLabel, Color accentColor)
    {
        GameObject rig = new GameObject("TempCanvasRig");

        GameObject frame = AddBox(rig, "CanvasFrame",
            RuntimeMaterial(new Color(0.62f, 0.47f, 0.30f)),
            new Vector3(0f, 0.62f, 0f), new Vector3(0.92f, 1.16f, 0.05f));
        GameObject canvas = AddBox(rig, "Canvas",
            RuntimeMaterial(new Color(0.96f, 0.93f, 0.85f)),
            new Vector3(0f, 0.62f, 0.03f), new Vector3(0.82f, 1.06f, 0.02f));

        AddStamp(canvas.transform, new Vector3(-0.15f, 0.15f, 0f), accentColor);
        AddStamp(canvas.transform, new Vector3(0.12f, -0.1f, 0f), Color.Lerp(accentColor, Color.white, 0.4f));
        AddStamp(canvas.transform, new Vector3(0f, -0.02f, 0f), Color.Lerp(accentColor, Color.black, 0.3f));

        Painting painting = Painting.CreateFromCanvas(frame.transform, canvas.transform, ownerLabel);
        Object.Destroy(rig);
        return painting;
    }

    private static Color TestAccentColor(int index)
    {
        Color[] accentColors =
        {
            new Color(0.82f, 0.18f, 0.16f),
            new Color(0.3f, 0.5f, 0.85f),
            new Color(0.36f, 0.6f, 0.32f),
        };
        return accentColors[index % accentColors.Length];
    }

    /// <summary>캔버스 앞면보다 살짝 앞에 물감 자국을 찍습니다 — <see cref="CanvasPainter"/>가
    /// 실제 플레이어 붓질에 쓰는 것과 같은 방식(월드 좌표로 배치 후 worldPositionStays=true로
    /// 부모화)입니다.
    ///
    /// 로컬 좌표로 붙이면 안 됩니다: 캔버스는 (0.82 x 1.06 x 0.02)로 비균등 스케일돼 있어
    /// localPosition z=0이면 자국이 두께 0.02 판 안쪽 정중앙에 완전히 파묻혀 게임에서도,
    /// 아침 평가 미리보기에서도 보이지 않습니다(실제로 그런 상태였습니다).</summary>
    private static void AddStamp(Transform canvasTransform, Vector3 canvasOffset, Color color)
    {
        GameObject stamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        stamp.name = "PaintStamp";
        Object.Destroy(stamp.GetComponent<Collider>());
        stamp.GetComponent<Renderer>().sharedMaterial = RuntimeMaterial(color);

        float surfaceOffset = canvasTransform.lossyScale.z * 0.5f + 0.01f;
        stamp.transform.position = canvasTransform.position
            + canvasTransform.forward * surfaceOffset
            + canvasTransform.right * canvasOffset.x
            + canvasTransform.up * canvasOffset.y;
        stamp.transform.rotation = canvasTransform.rotation;
        stamp.transform.SetParent(canvasTransform, true);
        stamp.transform.localScale = Vector3.one * 0.09f;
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
