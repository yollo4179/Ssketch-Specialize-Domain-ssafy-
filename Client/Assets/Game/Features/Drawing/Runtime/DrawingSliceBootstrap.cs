using System.Collections.Generic;
using UnityEngine;

/// <summary>인게임 집과 이젤을 구성합니다. 실제 참가자 순서에 따라 소유권을 배정하고 온라인 캔버스를 연결합니다.</summary>
public static class DrawingSliceBootstrap
{
    private static readonly string[] DirectionNames = { "East", "North", "West", "South" };

    /// <summary>드로잉 도구 수치입니다. EnsureRivalPaintings가 라운드마다 따로 불리므로
    /// (PhaseController가 낮 종료 시 호출) EnsureBuilt에서 받은 값을 들고 있어야 합니다.</summary>
    private static DrawingConfig _drawingConfig;
    private static DrawingService _networkService;

    /// <remarks>집 링·스테이션 링·콘솔 위치는 <see cref="MapLayoutConfig"/>가 들고 있습니다.
    /// 예전에는 이 파일의 const와 직교좌표로 굳어 있어, 콘솔을 반경 8에서 10으로 옮기려면
    /// 사인/코사인을 손으로 계산해야 했습니다.</remarks>
    public static void EnsureBuilt(
        PrefabFactory prefabs,
        MapLayoutConfig layout,
        PhaseConfig phaseConfig = null,
        DrawingConfig drawingConfig = null,
        PromptConfig promptConfig = null,
        DrawingService networkService = null)
    {
        _drawingConfig = drawingConfig;
        _networkService = networkService;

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
            house.SetOwner(i < participants.Count ? participants[i].Label : string.Empty);
        }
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
            var participants = PhaseController.Instance.Match.Participants;
            bool isOwned = i < participants.Count && participants[i].IsLocalPlayer;
            Vector3 position = MapLayoutConfig.PositionOnRing(layout.StationRingRadius, angles[i]);

            // 캔버스 정면(로컬 +Z, CanvasPainter가 조준 레이를 받는 쪽)이 중심(플레이어가
            // 서 있는 스폰 지점)을 보도록 — 플레이어는 항상 중심 쪽에서 접근하므로, 링
            // 바깥쪽을 보게 하면 안쪽에서 다가온 플레이어가 캔버스 뒷면과 마주치게 된다.
            Quaternion rotation = Quaternion.LookRotation(-position.normalized, Vector3.up);

            GameObject station = prefabs.Create(ePrefabId.PAINTING_STATION, position, rotation);
            station.name = "PaintingStation_" + (i + 1);

            PaintingEasel easel = station.GetComponent<PaintingEasel>();
            easel.Configure(
                i < participants.Count ? participants[i].Label : string.Empty,
                isOwnedByPlayer: isOwned);

            // 드로잉 도구 수치를 넘겨야 캔버스에 그리기 면(PaintingSurface)이 만들어진다.
            var painter = station.GetComponent<CanvasPainter>();
            painter.Configure(_drawingConfig);
            if (_networkService != null)
                painter.BindNetwork(_networkService, (uint)(i + 1), (uint)(i + 1));
        }
    }

}
