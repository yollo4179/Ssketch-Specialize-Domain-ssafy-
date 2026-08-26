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

    public static void EnsureBuilt(PrefabFactory prefabs)
    {
        // 씬 시작과 동시에 타이머가 돌기 시작하도록 미리 접근해 생성.
        _ = PhaseController.Instance;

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
    }

    /// <summary>인덱스 0 = 동쪽(+X) = 플레이어 소유 — 그림 스테이션 0(+X)과 같은
    /// 방향으로 맞춰, "내 스테이션과 같은 방향의 집이 내 집" 규칙을 그대로 따른다.</summary>
    private static void BuildVillage(PrefabFactory prefabs)
    {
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

            bool isPlayerHouse = i == 0;
            House house = cottage.GetComponent<House>();
            house.SetOwner(isPlayerHouse ? "Player" : "");

            if (!isPlayerHouse)
            {
                Painting painting = BuildTestPainting(
                    "Cottage_" + DirectionNames[i], TestAccentColor(i));
                house.ReceivePainting(painting);
            }
        }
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

    private static void AddStamp(Transform canvasTransform, Vector3 localPos, Color color)
    {
        GameObject stamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        stamp.name = "PaintStamp";
        Object.Destroy(stamp.GetComponent<Collider>());
        stamp.GetComponent<Renderer>().sharedMaterial = RuntimeMaterial(color);
        stamp.transform.SetParent(canvasTransform, false);
        stamp.transform.localPosition = localPos;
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
