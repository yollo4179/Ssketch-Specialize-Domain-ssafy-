using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 결투장 위에 뜬 관중석입니다. 탈락한 사람이 여기로 올라와 남은 승부를 봅니다.
/// </summary>
/// <remarks>
/// <b>왜 필요한가.</b> 장외로 떨어진 사람은 갈 곳이 없습니다. 낙하 그물은 결투 중에
/// 꺼져 있고(<see cref="DuelArenaStage"/>), 승부가 난 뒤 다시 켜지면 무대 한가운데로
/// 돌려놓습니다 — 이미 진 사람이 무대 위에 서 있으면 누가 싸우는 중인지 헷갈립니다.
/// 그래서 <b>무대 밖 위쪽</b>에 설 자리를 따로 만듭니다.
///
/// <b>무대 위가 아니라 바깥 위입니다.</b> 무대 바로 위에 얹으면 떨어지는 사람이 관중석
/// 바닥에 걸려 장외가 안 납니다. 무대 반경 바깥에 세우고, 난간으로 다시 떨어지는 것을
/// 막습니다.
///
/// <b>눈에는 보이지 않습니다.</b> 발판과 난간은 콜라이더뿐이고 그리는 부분이 없습니다 —
/// 왜 그렇게 두었는지는 <see cref="Box"/> 를 보세요.
///
/// 형상은 코드로 세웁니다. 결투장 자체가 지형에서 깎여 나오는 물건이라 프리팹 한 장으로
/// 두기 어렵고, 자리는 <see cref="DuelArenaConfig"/>의 반경에서 따라야 합니다.
/// </remarks>
[DisallowMultipleComponent]
public sealed class DuelArenaSpectatorStand : MonoBehaviour
{
    private const string RootName = "DuelArenaSpectatorStand";

    /// <summary>무대 가장자리에서 바깥으로 얼마나 물러나 세울지(m).</summary>
    private const float OutwardMargin = 6f;

    /// <summary>무대 바닥에서 얼마나 띄울지(m).</summary>
    private const float Height = 9f;

    private readonly List<Vector3> _seats = new List<Vector3>();

    /// <summary>지금 서 있는 관중석입니다. 없으면 null 입니다.</summary>
    public static DuelArenaSpectatorStand Current { get; private set; }

    /// <summary>앉을 수 있는 자리 수입니다.</summary>
    public int SeatCount => _seats.Count;

    /// <summary>
    /// 관중석을 세웁니다. 이미 서 있으면 그대로 돌려줍니다.
    /// </summary>
    /// <param name="seatCount">만들 자리 수입니다. 참가 인원만큼 잡으면 충분합니다.</param>
    public static DuelArenaSpectatorStand EnsureBuilt(DuelArenaConfig config, int seatCount)
    {
        if (Current != null) return Current;
        if (config == null) return null;

        GameObject existing = GameObject.Find(RootName);
        if (existing != null)
        {
            Current = existing.GetComponent<DuelArenaSpectatorStand>();
            if (Current != null) return Current;
            Object.Destroy(existing);
        }

        var root = new GameObject(RootName);
        var stand = root.AddComponent<DuelArenaSpectatorStand>();
        stand.Build(config, Mathf.Max(1, seatCount));
        Current = stand;
        return stand;
    }

    /// <summary>관중석을 치웁니다.</summary>
    public static void Dismiss()
    {
        if (Current == null) return;

        Object.Destroy(Current.gameObject);
        Current = null;
    }

    /// <summary>
    /// 자리 번호의 좌표입니다. 자리가 없으면 관중석 한가운데를 돌려줍니다.
    /// </summary>
    public Vector3 SeatPoint(int index)
    {
        if (_seats.Count == 0) return transform.position;
        return _seats[((index % _seats.Count) + _seats.Count) % _seats.Count];
    }

    /// <summary>그 자리에서 무대를 보는 방향(yaw)입니다.</summary>
    public float SeatYaw(Vector3 seatPoint, Vector3 arenaCenter)
    {
        Vector3 toCenter = arenaCenter - seatPoint;
        toCenter.y = 0f;
        if (toCenter.sqrMagnitude < 0.0001f) return 0f;
        return Quaternion.LookRotation(toCenter.normalized, Vector3.up).eulerAngles.y;
    }

    private void Build(DuelArenaConfig config, int seatCount)
    {
        float radius = config.ArenaRadius + OutwardMargin;
        Vector3 center = config.Origin + Vector3.up * Height;
        transform.position = center;

        // 바닥은 관중이 설 판입니다. 무대를 향한 쪽이 열려 있어야 아래가 보입니다.
        float deckDepth = 4f;
        float deckWidth = Mathf.Max(6f, radius * 0.9f);

        // 자리를 원주에 고르게 흩고, 자리마다 발판과 난간을 세웁니다. 한 덩어리로 두르면
        // 인원이 적을 때 텅 빈 원형 복도가 됩니다.
        for (int index = 0; index < seatCount; index++)
        {
            float angle = (index / (float)seatCount) * Mathf.PI * 2f;
            Vector3 outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3 deckCenter = center + outward * radius;

            Quaternion facing = Quaternion.LookRotation(-outward, Vector3.up);

            Box("Deck_" + index, deckCenter, facing,
                new Vector3(deckWidth, 0.4f, deckDepth));

            // 난간은 무대 반대쪽(바깥)에 둡니다 — 무대 쪽을 막으면 승부가 안 보입니다.
            Box("Rail_" + index,
                deckCenter - outward * (deckDepth * 0.5f - 0.15f) + Vector3.up * 0.7f,
                facing, new Vector3(deckWidth, 1.2f, 0.25f));

            // 설 자리는 발판 위, 난간에서 무대 쪽으로 조금 나온 지점입니다.
            _seats.Add(deckCenter + Vector3.up * 0.2f + outward * -0.6f);
        }
    }

    /// <summary>
    /// 발판 한 장입니다. <b>보이지 않습니다</b> — 콜라이더만 세웁니다.
    /// </summary>
    /// <remarks>
    /// 예전에는 <c>CreatePrimitive</c> 로 회색 상자를 세웠습니다. 그런데 결투장 조명은
    /// 살구색 태양(<see cref="DuelArenaConfig.MoodSunColor"/>, RGB 0.88/0.43/0.36)이라
    /// 그 회색이 <b>분홍색으로 읽혔습니다</b>. 기둥도 그림자도 없이 붉은 하늘에 분홍
    /// 널판만 세 장 떠 있어서, 보는 사람에게는 정체를 알 수 없는 물건이었습니다.
    ///
    /// 색을 고치는 대신 아예 지웁니다. 탈락자는 <see cref="DuelArenaSpectatorCamera"/>
    /// 자유 시점으로 결투를 보기 때문에 <b>자기 몸도 발판도 볼 일이 없고</b>, 발판이
    /// 실제로 하는 일은 무한 낙하를 막는 것 하나뿐입니다. 그 일은 콜라이더만으로 됩니다.
    ///
    /// <b>콜라이더까지 지우면 안 됩니다.</b> 결투 중에는 낙하 그물이 꺼져 있어서
    /// (<see cref="DuelArenaStage"/>), 받아 줄 것이 없으면 탈락자가 끝없이 떨어집니다.
    /// 승부가 난 뒤 그물이 켜져도 이미 그물보다 한참 아래라 영영 걸리지 않습니다.
    /// </remarks>
    private void Box(string name, Vector3 position, Quaternion rotation, Vector3 scale)
    {
        var part = new GameObject(name);
        part.transform.SetParent(transform, worldPositionStays: true);
        part.transform.SetPositionAndRotation(position, rotation);
        part.transform.localScale = scale;
        part.AddComponent<BoxCollider>();
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;
    }
}
