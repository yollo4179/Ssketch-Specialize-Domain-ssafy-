using System;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// 그림이 집에 들어가고 나가는 것을 서버에 알립니다.
/// </summary>
/// <remarks>
/// <b><see cref="House"/>에 네트워크 배선을 넣지 않기 위한 자리입니다.</b> House 는
/// 깃발 색과 전시 슬롯을 다루는 표현 계층이고, 여기서 서비스를 더듬으면 그 클래스가
/// 조립·세션·EntityId 를 전부 알아야 합니다. <c>WeaponAudio</c> 와 같은 모양입니다.
///
/// <b>호스트가 아니면 아무것도 보내지 않습니다.</b> 서버가 현재 호스트가 보낸 것만
/// 받아들이므로(<c>Room::AcceptArtworkHouseEntry</c>), 게스트가 보내면 버려지고 우리
/// 쪽엔 로그도 안 남아 "보냈는데 왜 안 되지"로 시간을 씁니다. 호스트의 씬에는 모든
/// 참가자와 그들이 든 그림이 있으므로 호스트 하나로 전원분을 관측할 수 있습니다.
/// </remarks>
public static class ArtworkHouseReporter
{
    private static PaintingNetworkBridge _bridge;

    /// <summary>그림이 이 집의 존에 들어왔습니다.</summary>
    public static void ReportEntered(House house, Painting painting) =>
        Report(house, painting, entering: true);

    /// <summary>그림이 이 집의 존에서 나갔습니다. 집주인 0으로 보냅니다.</summary>
    public static void ReportExited(House house, Painting painting) =>
        Report(house, painting, entering: false);

    /// <summary>
    /// 그림이 <b>어느 집에도 없게</b> 되었습니다 — 누가 들어 올린 순간입니다.
    /// </summary>
    /// <remarks>
    /// 집 트리거만으로는 이 순간을 잡을 수 없습니다. 그림을 들면
    /// <c>PaintingNetworkBridge.AttachTo</c> 가 <b>콜라이더를 꺼</b> 버려서, 들고 집
    /// 밖으로 걸어 나가도 <c>OnTriggerExit</c> 가 발생하지 않습니다. 서버는 그림이 계속
    /// 그 집에 있다고 믿게 되고, 그러면 소유권이 유지되는 것은 물론 "밖에 떨어진 그림"
    /// 판정(빛기둥)도 영영 성립하지 않습니다.
    /// </remarks>
    public static void ReportLeftAnyHouse(Painting painting) =>
        Report(house: null, painting, entering: false);

    private static void Report(House house, Painting painting, bool entering)
    {
        // 집은 <b>들어갈 때만</b> 필요합니다. 나감은 "어느 집에서"를 싣지 않으므로
        // (서버는 집 안인지 아닌지만 기억합니다) 집 없이도 보낼 수 있습니다 —
        // 들어 올려서 어느 집에도 없게 된 경우가 그렇습니다.
        if (painting == null) return;
        if (entering && house == null) return;

        AppServices services = ResolveServices();
        if (services == null) return;

        ArtworkOwnershipService ownership = services.ArtworkOwnership;
        if (ownership == null || !ownership.IsLocalHost) return;

        if (!TryResolvePaintingEntity(painting, out ushort objectEntityIdentifier)) return;

        // 나감은 "어느 집에서" 를 싣지 않습니다 — 서버는 그림이 지금 집 안인지만
        // 기억하므로 0 하나로 충분합니다.
        ulong houseOwnerPlayerIdentifier = 0UL;
        if (entering &&
            !TryResolveHouseOwner(services, house, out houseOwnerPlayerIdentifier))
        {
            return;
        }

        // 결과를 기다리지 않습니다. 서버는 2414에 응답을 주지 않고, 바뀐 소유권은
        // 2415로 방 전체에 옵니다 — 여기서 기다리면 트리거 콜백이 물립니다.
        Forget(
            ownership.ReportHouseEntryAsync(objectEntityIdentifier, houseOwnerPlayerIdentifier),
            objectEntityIdentifier,
            houseOwnerPlayerIdentifier);
    }

    /// <summary>
    /// 기다리지 않을 전송입니다. 실패는 <b>삼키지 않고 남깁니다.</b>
    /// </summary>
    /// <remarks>
    /// 그냥 호출만 하면(CS4014) 끊긴 소켓이나 인코딩 오류가 <b>아무 데도 안 남고
    /// 사라집니다</b> — 소유권이 안 넘어가는데 화면에도 로그에도 아무 일이 없어,
    /// 서버가 거부한 것인지 애초에 안 나간 것인지 구분할 수 없습니다.
    ///
    /// <c>async void</c> 지만 본문 전체가 try 안이라 밖으로 새는 예외가 없습니다.
    /// 여기서 던지면 잡을 사람이 없어 그대로 프로세스로 올라갑니다.
    /// </remarks>
    private static async void Forget(
        ValueTask<bool> pending, ushort objectEntityIdentifier, ulong houseOwnerPlayerIdentifier)
    {
        try
        {
            await pending;
        }
        catch (Exception exception)
        {
            LogPrinter.LogWarning(
                $"[Artwork] 2414 전송이 실패했습니다 — object={objectEntityIdentifier} " +
                $"house={houseOwnerPlayerIdentifier}: {exception.Message}");
        }
    }

    private static AppServices ResolveServices()
    {
        // UnityEngine.Object 는 파괴된 뒤에도 ?. 에 null 로 안 잡힙니다.
        GameInstance instance = GameInstance.Instance;
        return instance != null ? instance.Services : null;
    }

    private static bool TryResolvePaintingEntity(Painting painting, out ushort entityIdentifier)
    {
        entityIdentifier = 0;

        if (_bridge == null)
        {
            // System 을 쓰게 되면서 Object 가 모호해졌습니다. 한정해 둡니다.
            _bridge = UnityEngine.Object.FindFirstObjectByType<PaintingNetworkBridge>();
        }

        return _bridge != null && _bridge.TryGetEntityIdentifier(painting, out entityIdentifier);
    }

    /// <summary>
    /// 집주인의 PlayerId 입니다.
    /// </summary>
    /// <remarks>
    /// 집은 주인을 <b>라벨</b>로 들고 있고(<c>House.OwnerLabel</c>), 네트워크 라벨은
    /// EntityId 를 품고 있습니다(<see cref="PaintingActors"/>). 서버는 PlayerId 로
    /// 받으므로 한 번 더 풉니다 — 못 풀면 보내지 않습니다. 엉뚱한 사람에게 그림이
    /// 넘어가는 것보다 아무 일도 안 일어나는 쪽이 낫습니다.
    /// </remarks>
    private static bool TryResolveHouseOwner(
        AppServices services, House house, out ulong playerIdentifier)
    {
        playerIdentifier = 0UL;

        uint ownerActorIdentifier = house.HouseId;
        if (ownerActorIdentifier == 0u || ownerActorIdentifier > ushort.MaxValue) return false;

        return services.EntityIds.TryGetPlayerIdentifier(
            (ushort)ownerActorIdentifier, out playerIdentifier) && playerIdentifier != 0UL;
    }
}
