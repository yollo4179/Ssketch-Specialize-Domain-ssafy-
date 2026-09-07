using System;
using UnityEngine;

/// <summary>
/// 모든 참가자가 같은 풍경을 보도록 장식 배치용 난수를 고정합니다.
/// </summary>
/// <remarks>
/// <c>MapDressingBootstrap</c>은 나무·산의 위치·종류·회전·크기를 <c>Random.Range</c>로
/// 정합니다. 그대로 두면 <b>네 명이 서로 다른 숲을 봅니다</b> — 내 화면엔 나무가 있는
/// 자리가 남의 화면엔 비어 있고, 콜라이더가 달라 이동까지 어긋납니다.
///
/// 이걸 동기화로 풀지 않는 이유는, 나무는 만질 수도 없고 변하지도 않기 때문입니다.
/// 수백 개에 EntityId를 붙여 얻는 게 없습니다. <b>시작점만 같으면 각자 계산해도 같은
/// 결과가 나온다</b>는 성질을 쓰면 숫자 하나로 끝납니다.
///
/// 시드는 서버가 <see cref="GameStartInfo.RandomSeed"/>로 알려줍니다. 방 안에서는 게임이
/// 아직 시작되지 않아 그 값이 없으므로 RoomId를 씁니다 — 모두가 아는 값이고 방마다
/// 다릅니다.
///
/// <b>전역 난수 상태를 되돌립니다.</b> <c>Random.InitState</c>는 Unity의 전역 난수를
/// 바꾸므로, 복원하지 않으면 그 뒤의 무기 탄퍼짐·이펙트까지 결정론적으로 바뀝니다.
/// </remarks>
public static class WorldSeed
{
    /// <summary>서버가 시드를 주지 않을 때 쓰는 값입니다.</summary>
    public const int FallbackSeed = 1521204;

    /// <summary>같은 시드에서도 용도별로 다른 배열을 얻기 위한 구분자입니다.</summary>
    public const int WaitingRoomDressing = 0x5741_4954;   // "WAIT"

    /// <inheritdoc cref="WaitingRoomDressing"/>
    public const int InGameDressing = 0x494E_4741;        // "INGA"

    /// <summary>지금 쓰는 시드입니다.</summary>
    public static int Current { get; private set; } = FallbackSeed;

    /// <summary>서버나 방에서 받은 시드를 쓰고 있으면 true입니다.</summary>
    public static bool IsBound { get; private set; }

    /// <summary>
    /// 시드를 정합니다. 0은 "서버가 아직 정하지 않음"으로 보고 기본값을 씁니다.
    /// </summary>
    public static void Bind(uint seed)
    {
        if (seed == 0)
        {
            Clear();
            return;
        }

        Current = unchecked((int)seed);
        IsBound = true;
    }

    public static void Clear()
    {
        Current = FallbackSeed;
        IsBound = false;
    }

    /// <summary>
    /// 고정된 난수로 <paramref name="build"/>를 실행하고, 끝나면 전역 난수 상태를
    /// 원래대로 되돌립니다.
    /// </summary>
    /// <param name="salt">
    /// 용도 구분자입니다. 대기실 지형과 인게임 지형이 같은 시드에서도 다른 배열을 갖게
    /// 합니다 — 같은 값을 쓰면 두 곳의 나무가 똑같은 자리에 섭니다.
    /// </param>
    public static void Run(int salt, Action build)
    {
        if (build == null) throw new ArgumentNullException(nameof(build));

        // System과 UnityEngine 양쪽에 Random이 있어 이름만 쓰면 모호합니다.
        // 이웃한 DevWaitingRoomStage와 같은 방식으로 전부 한정해 씁니다.
        UnityEngine.Random.State previous = UnityEngine.Random.state;
        try
        {
            UnityEngine.Random.InitState(Current ^ salt);
            build();
        }
        finally
        {
            UnityEngine.Random.state = previous;
        }
    }
}
