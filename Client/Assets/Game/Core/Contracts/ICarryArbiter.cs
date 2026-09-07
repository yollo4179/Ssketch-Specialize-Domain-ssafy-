/// <summary>
/// 물건을 집고 놓는 판정을 누가 하는지 정하는 중재 지점입니다.
/// </summary>
/// <remarks>
/// 싱글 프로토타입에서는 <c>PlayerInteractor</c>가 그 자리에서 판정하고 바로 집었습니다.
/// 여러 명이 같은 그림을 노리는 순간 그 방식은 성립하지 않습니다 — 둘 다 자기 화면에서
/// 집었다고 믿게 됩니다. 그래서 판정을 밖으로 뺄 수 있게 이음매를 둡니다.
///
/// <see cref="CarryArbiter.Current"/>가 비어 있으면 예전처럼 로컬에서 즉시 처리하므로,
/// 네트워크가 붙지 않은 씬(샌드박스, 싱글)은 동작이 바뀌지 않습니다.
/// </remarks>
public interface ICarryArbiter
{
    /// <summary>
    /// 집기 요청을 가로챕니다.
    /// </summary>
    /// <returns>
    /// <c>true</c>면 중재자가 처리했으니 호출자는 <b>로컬에서 집지 않습니다</b>.
    /// 실제로 손에 들어오는 것은 서버가 확정한 뒤입니다.
    /// <c>false</c>면 중재자가 관여하지 않으니 예전처럼 즉시 집습니다.
    /// </returns>
    bool HandleGrabRequest(CarryableObject candidate);

    /// <summary>
    /// 내려놓기 요청을 가로챕니다. 반환값 의미는 <see cref="HandleGrabRequest"/>와 같습니다.
    /// </summary>
    bool HandleReleaseRequest(CarryableObject held);
}

/// <summary>
/// 지금 유효한 중재자입니다.
/// </summary>
/// <remarks>
/// <c>PlayerInteractor</c>는 부트스트랩이 만들어 내는 MonoBehaviour라 의존성을 넣어 줄
/// 자리가 없습니다. 이 저장소가 <c>PlayerActionGate</c>, <see cref="MatchIdentity"/>에서
/// 쓰는 것과 같은 방식으로 static 이음매를 둡니다.
///
/// 씬을 벗어날 때 <see cref="Clear"/>를 부르지 않으면 다음 플레이에 죽은 중재자가 남습니다.
/// </remarks>
public static class CarryArbiter
{
    /// <summary>비어 있으면 로컬에서 즉시 판정합니다.</summary>
    public static ICarryArbiter Current { get; private set; }

    public static void Bind(ICarryArbiter arbiter) => Current = arbiter;

    public static void Clear() => Current = null;

    /// <summary>중재자가 처리했으면 true — 호출자는 로컬 처리를 건너뜁니다.</summary>
    public static bool HandleGrab(CarryableObject candidate) =>
        Current != null && candidate != null && Current.HandleGrabRequest(candidate);

    /// <summary>중재자가 처리했으면 true — 호출자는 로컬 처리를 건너뜁니다.</summary>
    public static bool HandleRelease(CarryableObject held) =>
        Current != null && held != null && Current.HandleReleaseRequest(held);
}
