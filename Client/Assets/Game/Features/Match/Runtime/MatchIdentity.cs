/// <summary>
/// "이 라벨이 나인가"를 판정하는 한 곳입니다.
/// </summary>
/// <remarks>
/// <see cref="House.OwnerLabel"/>과 <see cref="Painting.OwnerLabel"/>은 문자열 라벨로
/// 주인을 표시하고, 게임 곳곳이 그 값을 <b>상수 <c>"Player"</c>와 비교</b>해 "내 것"을
/// 판정하고 있었습니다. 싱글 프로토타입에서는 로컬 플레이어가 언제나 <c>"Player"</c>
/// 하나였으니 성립했지만, 실제 방에 넷이 들어오면 내 라벨은 방마다 달라집니다.
///
/// 그래서 판정을 여기로 모읍니다. 호출부는 <see cref="IsLocal"/>만 부르고, 라벨이 무엇인지는
/// 이 클래스만 압니다.
///
/// <b>static인 이유:</b> 판정하는 쪽이 <see cref="House"/>, <see cref="Painting"/>,
/// <c>PlayerInteractor</c>처럼 부트스트랩이 만들어 내는 MonoBehaviour들이라 의존성을
/// 넣어 줄 자리가 없습니다. 이 저장소가 <c>PlayerActionGate</c>,
/// <c>PlayerCameraController.SuppressCursorLock</c>에서 쓰는 것과 같은 방식입니다.
///
/// 씬을 벗어날 때 <see cref="ResetToOffline"/>을 부르지 않으면 다음 플레이에 이전 방의
/// 라벨이 남습니다.
/// </remarks>
public static class MatchIdentity
{
    /// <summary>
    /// 방 없이 도는 싱글/샌드박스에서 쓰는 로컬 라벨입니다. 기존 프로토타입이 쓰던
    /// 값 그대로라, 네트워크가 붙지 않은 씬은 동작이 바뀌지 않습니다.
    /// </summary>
    public const string OfflineLocalLabel = "Player";

    /// <summary>지금 이 클라이언트를 가리키는 라벨입니다.</summary>
    public static string LocalLabel { get; private set; } = OfflineLocalLabel;

    /// <summary>방 참가자에서 라벨을 받아 온 상태면 true입니다.</summary>
    public static bool IsNetworked { get; private set; }

    /// <summary>
    /// 이 라벨이 로컬 플레이어의 것인지 봅니다. 빈 라벨(주인 없는 집)은 항상 false입니다.
    /// </summary>
    public static bool IsLocal(string label) =>
        !string.IsNullOrEmpty(label) && label == LocalLabel;

    /// <summary>방에 들어갔을 때 서버가 준 정체성으로 갈아 끼웁니다.</summary>
    public static void BindLocal(string label)
    {
        if (string.IsNullOrEmpty(label))
        {
            ResetToOffline();
            return;
        }

        LocalLabel = label;
        IsNetworked = true;
    }

    /// <summary>방을 나가거나 씬을 벗어날 때 싱글 기준으로 되돌립니다.</summary>
    public static void ResetToOffline()
    {
        LocalLabel = OfflineLocalLabel;
        IsNetworked = false;
    }

    /// <summary>
    /// Room 내부 EntityId로 참가자 라벨을 만듭니다.
    /// </summary>
    /// <remarks>
    /// PlayerId가 아니라 EntityId를 쓰는 이유는 두 가지입니다. 방 안에서만 유효한
    /// 작은 번호라 라벨이 짧고, 앞으로 공용 오브젝트도 같은 EntityId 공간으로 지목할
    /// 예정이라 소유자와 오브젝트가 같은 체계 위에 놓입니다.
    /// </remarks>
    public static string LabelFor(ushort entityIdentifier) => "E" + entityIdentifier;

    /// <summary>
    /// <see cref="LabelFor"/>가 만든 라벨에서 EntityId를 되돌립니다.
    ///
    /// 라벨 형식을 아는 곳이 여기뿐이므로 파싱도 여기에 둡니다. 이 값이 있어야
    /// 원장·캔버스 식별자를 <b>명단 순서가 아니라 EntityId</b>로 잡을 수 있습니다 —
    /// 순서는 클라이언트마다 다를 수 있어서(EntityId가 아직 없는 참가자는 명단에서
    /// 빠집니다) 같은 캔버스를 서로 다른 사람 것으로 보게 됩니다.
    /// </summary>
    public static bool TryParseEntityId(string label, out ushort entityIdentifier)
    {
        entityIdentifier = 0;
        if (string.IsNullOrEmpty(label) || label[0] != 'E') return false;

        return ushort.TryParse(
            label.Substring(1),
            System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture,
            out entityIdentifier) && entityIdentifier != 0;
    }
}
