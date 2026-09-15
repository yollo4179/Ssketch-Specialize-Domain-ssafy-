using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 동점으로 끝난 판을 결투장으로 내려보내고, 장외패가 날 때까지 돌립니다.
/// </summary>
/// <remarks>
/// <b>씬을 바꾸지 않습니다.</b> 결투장은 마을 지하 -1200m 에 있는 같은 씬의 다른 자리라
/// (<see cref="DuelArenaConfig.OriginY"/>), 내려가는 일은 좌표 이동입니다. 무대는 개울 숲
/// 대기방과 같은 지형에서 막이만 걷어낸 것입니다. 씬을 새로
/// 열면 지금까지의 성적표·방 연결·호스트 권위 상태를 전부 다시 세워야 하는데, 결투는
/// 그 위에서 이어져야 합니다.
///
/// <b>각자 자기 캐릭터만 내려갑니다.</b> 원격 캐릭터의 위치는 호스트가 확정하므로 남을
/// 옮길 수 없습니다 — 동점자 넷이 각자 내려가면 넷 다 결투장에 섭니다.
///
/// <b>판정은 모든 클라이언트가 각자 합니다.</b> 서버에 결투 패킷이 없어서입니다. 보는
/// 좌표는 호스트가 확정해 뿌린 값이라 넷이 같은 것을 보고, 장외 기준도 지형 최저점보다
/// 5m 넘게 아래라 경계에서 갈릴 여지가 거의 없습니다. 그래도 <b>이것은 호스트 권위가 아닙니다</b> —
/// 정식으로는 호스트가 탈락·승자를 패킷으로 확정해야 하고, 그 전까지 이 방식의 한계는
/// 이 주석이 유일한 기록입니다.
///
/// <see cref="MorningReviewStage"/>와 같은 부류입니다 — <see cref="PhaseController"/>가
/// 만들고, 열고, 매 프레임 돌리고, 끝나면 결과를 받아 갑니다.
/// </remarks>
public sealed class DuelArenaStage
{
    private readonly DuelArenaConfig _config;
    private readonly WillowCreekLayout _creekLayout;
    private readonly DuelArenaFighterLocator _locator = new DuelArenaFighterLocator();
    private readonly List<GameObject> _closedGates = new List<GameObject>();

    private DuelArenaBout _bout;
    private DuelArenaHud _hud;
    private DuelArenaMood _mood;
    private float _settledSeconds;
    private bool _localIsFighting;

    public DuelArenaStage(DuelArenaConfig config, WillowCreekLayout creekLayout)
    {
        _config = config != null ? config : DuelArenaConfig.CreateDefault();
        _creekLayout = creekLayout;
    }

    /// <summary>결투가 진행 중입니까. 진행 중이면 매치는 아직 끝나지 않은 것입니다.</summary>
    public bool IsRunning => _bout != null;

    /// <summary>승부가 났습니다. 이긴 사람의 라벨을 들고 옵니다.</summary>
    public event Action<DuelArenaBout.Fighter> Settled;

    /// <summary>
    /// 동점자들을 결투장으로 내려보냅니다.
    /// </summary>
    /// <returns>
    /// 결투를 시작했으면 true 입니다. false 면 부르는 쪽이 <b>평소대로 엔딩으로</b>
    /// 가야 합니다 — 동점자가 둘 미만이거나 결투장을 세우지 못한 경우입니다.
    /// </returns>
    public bool TryOpen(IReadOnlyList<MatchParticipant> tied)
    {
        if (IsRunning) return true;

        if (tied == null || tied.Count < 2)
        {
            // 혼자서는 겨룰 수 없습니다. 동점이 아닌데 불린 것이므로 조용히 넘깁니다.
            return false;
        }

        GameObject arena = DuelArenaBootstrap.EnsureBuilt(_creekLayout, _config);
        if (arena == null)
        {
            // 공간이 없으면 결투를 흉내 내지 않습니다. 허공에서 판정하면 전원이
            // 장외로 잡혀 아무 근거 없는 우승자가 나옵니다.
            Debug.LogWarning("[DuelArena] 결투장을 세우지 못해 결투를 시작하지 않습니다. "
                + "엔딩이 동점 사실만 알립니다.");
            return false;
        }

        var fighters = new List<DuelArenaBout.Fighter>(tied.Count);
        for (int index = 0; index < tied.Count; index++)
        {
            MatchParticipant participant = tied[index];
            string label = participant.Label;
            fighters.Add(new DuelArenaBout.Fighter(
                label,
                participant.DisplayName,
                participant.IsLocalPlayer,
                () => _locator.PositionOf(label)));
        }

        _bout = new DuelArenaBout(fighters, _config.MissingGraceSeconds);
        _settledSeconds = 0f;

        CloseArenaGates();
        _localIsFighting = MoveLocalPlayerToSlot();
        ShowHud();
        ApplyMood();

        Debug.Log($"[DuelArena] 동점 {tied.Count}명으로 결투를 시작합니다 "
            + $"(장외 기준 y={_config.EliminationY:F1}, 내 차례 {(_localIsFighting ? "있음" : "없음")}).");
        return true;
    }

    /// <summary>한 프레임 돌립니다. <see cref="PhaseController"/>가 매 프레임 부릅니다.</summary>
    public void Tick(float deltaSeconds)
    {
        if (_bout == null) return;

        if (_bout.IsSettled)
        {
            // 승자를 알리고 바로 씬을 넘기면 아무도 결과를 못 봅니다. 잠깐 세워 둡니다.
            _settledSeconds += deltaSeconds;
            if (_settledSeconds < _config.ResultHoldSeconds) return;

            DuelArenaBout.Fighter winner = _bout.Winner;
            Close();
            Settled?.Invoke(winner);
            return;
        }

        _bout.Tick(_config.EliminationY, deltaSeconds);

        if (_bout.NeedsRematch)
        {
            // 남은 전원이 같은 순간에 떨어졌습니다. 아무나 이겼다고 하지 않고 다시 세웁니다.
            Debug.Log("[DuelArena] 동시 장외로 승자가 없어 다시 세웁니다.");
            _bout.Reset();
            MoveLocalPlayerToSlot();
        }

        if (_hud != null) _hud.Bind(_bout, _localIsFighting);
    }

    /// <summary>결투를 접습니다. 결투장은 그대로 둡니다 — 씬이 끝나면 함께 사라집니다.</summary>
    public void Close()
    {
        if (_hud != null)
        {
            UnityEngine.Object.Destroy(_hud.gameObject);
            _hud = null;
        }

        if (_mood != null)
        {
            // 되돌리기를 파괴에 맡기지 않습니다. OnDestroy 는 이 프레임 끝에 오는데,
            // 그 사이에 엔딩 씬이 열리면 어두운 채로 넘어간 것처럼 보입니다.
            _mood.Restore();
            UnityEngine.Object.Destroy(_mood.gameObject);
            _mood = null;
        }

        OpenArenaGates();
        _bout = null;
        _localIsFighting = false;
    }

    /// <summary>화면과 소리를 불길하게 바꿉니다. 결투가 끝나면 <see cref="Close"/>가 되돌립니다.</summary>
    private void ApplyMood()
    {
        if (_mood != null) return;

        var host = new GameObject("DuelArenaMood");
        _mood = host.AddComponent<DuelArenaMood>();
        _mood.Apply(_config);
    }

    /// <summary>
    /// 결투 중에는 무대를 벗어나는 길을 전부 닫습니다 — <b>장외패가 유일한 출구</b>여야
    /// 합니다.
    /// </summary>
    /// <remarks>
    /// 닫는 것은 둘입니다.
    ///
    /// <b>복귀 승강장</b> — 마을에서 걸어 내려올 수 있도록 무대 위에 서 있는데
    /// (<see cref="TeleportNetworkConfig"/>의 <c>duelarena</c> 노선), 열어 두면 밀릴 것
    /// 같을 때 밟고 빠져나갑니다.
    ///
    /// <b>낙하 그물</b>(<see cref="DuelArenaFallCatcher"/>) — 떨어진 사람을 무대 위로
    /// 돌려놓습니다. 결투 중에 이것이 살아 있으면 장외패가 성립하지 않고, 이미 탈락한
    /// 사람이 남은 사람을 밀 수 있게 됩니다.
    ///
    /// 둘 다 지우지 않고 껐다 켭니다. 결투가 끝난 뒤 이 공간을 다시 걸어 다닐 수 있어야
    /// 하기 때문입니다.
    ///
    /// 고르는 기준은 <b>자리</b>입니다. 이름으로 찾으면 노선표에서 Id를 바꾼 순간 조용히
    /// 안 닫히고, 그 고장은 화면상 정상으로 보입니다.
    /// </remarks>
    private void CloseArenaGates()
    {
        _closedGates.Clear();

        TeleportPad[] pads = UnityEngine.Object.FindObjectsByType<TeleportPad>(FindObjectsSortMode.None);
        for (int index = 0; index < pads.Length; index++)
        {
            TeleportPad pad = pads[index];
            if (pad != null && StandsOnArena(pad.transform.position)) CloseGate(pad.gameObject);
        }

        DuelArenaFallCatcher[] catchers =
            UnityEngine.Object.FindObjectsByType<DuelArenaFallCatcher>(FindObjectsSortMode.None);
        for (int index = 0; index < catchers.Length; index++)
        {
            if (catchers[index] != null) CloseGate(catchers[index].gameObject);
        }

        if (_closedGates.Count > 0)
            Debug.Log($"[DuelArena] 결투 중 빠져나갈 길 {_closedGates.Count}개를 닫았습니다.");
    }

    /// <summary>결투장 무대 위에 서 있는 물건입니까.</summary>
    private bool StandsOnArena(Vector3 position)
    {
        Vector3 offset = position - _config.Origin;

        // 다른 맵의 물건입니다. 지하 맵끼리 300m 씩 떨어져 있으므로 이 정도면 결투장
        // 것만 걸립니다.
        if (Mathf.Abs(offset.y) > 30f) return false;

        return new Vector2(offset.x, offset.z).magnitude <= _config.ArenaRadius + 2f;
    }

    private void CloseGate(GameObject gate)
    {
        if (gate == null || !gate.activeSelf) return;

        gate.SetActive(false);
        _closedGates.Add(gate);
    }

    private void OpenArenaGates()
    {
        for (int index = 0; index < _closedGates.Count; index++)
        {
            GameObject gate = _closedGates[index];
            if (gate != null) gate.SetActive(true);
        }

        _closedGates.Clear();
    }

    /// <summary>
    /// 로컬 플레이어를 자기 시작 자리로 내려보냅니다.
    /// </summary>
    /// <remarks>
    /// 자리 번호는 <b>명단 순서</b>입니다. 명단은 서버가 준 방 순서를 그대로 쓰므로
    /// (<see cref="MatchDirector.CreateFromRoom"/>) 넷이 각자 계산해도 서로 겹치지
    /// 않습니다 — 각자 0번에 서면 넷이 한 점에 겹쳐 서로를 밀어냅니다.
    /// </remarks>
    private bool MoveLocalPlayerToSlot()
    {
        IReadOnlyList<DuelArenaBout.Fighter> fighters = _bout.Fighters;
        for (int index = 0; index < fighters.Count; index++)
        {
            if (!fighters[index].IsLocalPlayer) continue;

            Vector3 spawn = _config.SpawnPoint(index, fighters.Count);

            // 설정은 XZ 만 정합니다 — 기복 있는 지형이라 발밑 높이를 여기서 찾습니다.
            // 못 찾으면 섬 밖이라는 뜻이라, 그대로 두면 허공에서 떨어지며 시작합니다.
            if (!DuelArenaBootstrap.TryGround(spawn, _config, out Vector3 grounded))
            {
                Debug.LogWarning(
                    $"[DuelArena] 시작 자리 {index} 의 발밑을 찾지 못했습니다 "
                    + $"({spawn:F1}). 시작 링 반지름이 섬을 벗어났는지 확인하십시오.");
                return false;
            }

            return _locator.MoveLocalPlayerTo(grounded);
        }

        // 동점자가 아닌 사람은 결투에 끼지 않습니다. 마을에 그대로 두고 결과만 기다립니다.
        return false;
    }

    private void ShowHud()
    {
        var host = new GameObject("DuelArenaHud");
        _hud = host.AddComponent<DuelArenaHud>();
        _hud.Bind(_bout, _localIsFighting);
    }
}
