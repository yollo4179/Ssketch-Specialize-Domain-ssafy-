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
/// <b>호스트가 동점자 전원을 내려보냅니다.</b> 예전에는 각자 자기 캐릭터만 옮겼는데,
/// 위치는 호스트 권위라 게스트가 스스로 옮겨도 다음 snapshot 이 마을로 도로 끌고
/// 갑니다 — 2026-09-16 에 3명 동점에서 <b>호스트만 결투장에 서고 나머지 둘은 마을에
/// 남는</b> 것으로 드러났습니다. 로컬 이동은 성공으로 보고돼서 로그만 보면 전원이
/// 내려간 것처럼 보이는 것이 함정이었습니다. 자세한 것은
/// <see cref="MoveFightersToSlots"/> 를 보세요.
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

    /// <summary>이미 관중석으로 올린 사람들입니다. 매 프레임 다시 올리지 않기 위해서입니다.</summary>
    private readonly HashSet<string> _seated = new HashSet<string>();
    private readonly Dictionary<string, float> _fallStartedAt = new Dictionary<string, float>();

    private DuelArenaBout _bout;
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
    public string LastDefeatedLabel { get; private set; }

    /// <summary>
    /// 떨어진 순서입니다 — 먼저 떨어진 사람이 앞입니다. 결투 전이면 비어 있습니다.
    /// </summary>
    /// <remarks>
    /// 서버에 제출할 최종 순서(2303)를 만들 때 씁니다. <b>승부가 난 시점에 복사해
    /// 둡니다</b> — <see cref="Close"/>가 판을 버리고 나면 원본을 읽을 수 없는데,
    /// <see cref="Settled"/>를 받는 쪽은 그 뒤에 불립니다.
    /// </remarks>
    public IReadOnlyList<DuelArenaBout.Fighter> EliminationOrder => _eliminationOrder;

    private readonly List<DuelArenaBout.Fighter> _eliminationOrder =
        new List<DuelArenaBout.Fighter>();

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
            LogPrinter.LogWarning("[DuelArena] 결투장을 세우지 못해 결투를 시작하지 않습니다. "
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
        LastDefeatedLabel = null;
        _eliminationOrder.Clear();
        _settledSeconds = 0f;
        DuelCombatEscalation.Begin(_config);

        CloseArenaGates();
        _localIsFighting = MoveFightersToSlots();

        // 화면 위 안내(DuelArenaHud)는 일부러 띄우지 않습니다. 결투는 자유 시점 카메라로
        // 무대 전체를 내려다보는 화면이라, 누가 남았고 누가 떨어졌는지가 화면에 이미
        // 다 보입니다. 그 위에 글자를 얹으니 읽을 것이 없는 자막만 남았습니다.
        // 되살리려면 DuelArenaHud 를 붙인 GameObject 를 만들어 Bind 하면 됩니다 —
        // 클래스는 그대로 있습니다.
        ApplyMood();
        ApplyLocalRole();

        LogPrinter.Log(LogTag.DuelArena, $"[DuelArena] 동점 {tied.Count}명으로 결투를 시작합니다 "
            + $"(장외 기준 y={_config.EliminationY:F1}, 내 차례 {(_localIsFighting ? "있음" : "없음")}).");
        return true;
    }

    /// <summary>한 프레임 돌립니다. <see cref="PhaseController"/>가 매 프레임 부릅니다.</summary>
    public void Tick(float deltaSeconds)
    {
        if (_bout == null) return;

        // 시간이 갈수록 맨손 밀침이 세지고 기절시킬 때 더 높이 띄웁니다. 맨손이
        // 걷기(4m/s)보다 느려 장외가 성립하지 않는 것을, 피격 경직 없이 푸는
        // 방법입니다(DuelCombatEscalation).
        DuelCombatEscalation.Tick(deltaSeconds);

        // 반드시 아래 IsSettled 반환보다 위입니다. 마지막 한 명이 떨어지면 그 프레임에
        // 승부가 나는데, 진 사람의 낙하 연출과 관중석 이동은 그 뒤 결과 대기 시간
        // 동안에 일어납니다. 아래로 내리면 마지막 탈락자만 연출 없이 멈춰 섭니다.
        UpdateFallingFighters();

        if (_bout.IsSettled)
        {
            // 승자를 알리고 바로 씬을 넘기면 아무도 결과를 못 봅니다. 잠깐 세워 둡니다.
            _settledSeconds += deltaSeconds;
            if (_settledSeconds < Mathf.Max(_config.ResultHoldSeconds,
                FallTransitionPresenter.FallSeconds + FallTransitionPresenter.RevealSeconds + .3f)) return;

            DuelArenaBout.Fighter winner = _bout.Winner;
            LastDefeatedLabel = _bout.Eliminated.Count > 0
                ? _bout.Eliminated[_bout.Eliminated.Count - 1].Label : null;
            _eliminationOrder.Clear();
            _eliminationOrder.AddRange(_bout.Eliminated);
            Close();
            Settled?.Invoke(winner);
            return;
        }

        _bout.Tick(_config.EliminationY, deltaSeconds);

        if (_bout.NeedsRematch)
        {
            // 남은 전원이 같은 순간에 떨어졌습니다. 아무나 이겼다고 하지 않고 다시 세웁니다.
            LogPrinter.Log(LogTag.DuelArena, "[DuelArena] 동시 장외로 승자가 없어 다시 세웁니다.");
            _bout.Reset();
            _seated.Clear();
            _fallStartedAt.Clear();
            FallTransitionPresenter.CancelDuelFall();
            _localIsFighting = MoveFightersToSlots();
            ApplyLocalRole();
        }
    }

    /// <summary>결투를 접습니다. 결투장은 그대로 둡니다 — 씬이 끝나면 함께 사라집니다.</summary>
    public void Close()
    {
        // 가열이 결투장 밖으로 새어 나가면 안 됩니다 — 맨손 타격은 밤 페이즈와
        // 공용이라, 켜진 채 씬을 넘으면 밤에 주먹이 점점 세집니다.
        DuelCombatEscalation.Reset();

        if (_mood != null)
        {
            // 되돌리기를 파괴에 맡기지 않습니다. OnDestroy 는 이 프레임 끝에 오는데,
            // 그 사이에 엔딩 씬이 열리면 어두운 채로 넘어간 것처럼 보입니다.
            _mood.Restore();
            UnityEngine.Object.Destroy(_mood.gameObject);
            _mood = null;
        }

        OpenArenaGates();
        DuelArenaSpectatorCamera.End();
        DuelArenaSpectatorStand.Dismiss();
        _seated.Clear();
        _fallStartedAt.Clear();
        FallTransitionPresenter.CancelDuelFall();
        _bout = null;
        _localIsFighting = false;
    }

    /// <summary>
    /// 장외로 떨어진 사람을 관중석으로 올립니다.
    /// </summary>
    /// <remarks>
    /// <b>호스트만 옮깁니다.</b> 게스트가 스스로 올라가면 다음 snapshot 이 떨어진 자리로
    /// 도로 끌고 갑니다 — <see cref="MoveFightersToSlots"/> 와 같은 이유입니다.
    /// 오프라인에서는 권위가 따로 없으니 로컬을 직접 올립니다.
    ///
    /// 한 번 올린 사람은 <see cref="_seated"/> 로 기억해 다시 옮기지 않습니다. 매 프레임
    /// 올리면 관중석에서 움직일 수 없습니다.
    ///
    /// 떨어진 사람을 그대로 두면 무한히 낙하하고, 승부가 난 뒤 낙하 그물이 다시 켜지면
    /// <b>무대 한가운데</b>로 돌아옵니다 — 이미 진 사람이 무대에 서 있으면 누가 싸우는
    /// 중인지 헷갈립니다.
    /// </remarks>
    private void SeatEliminatedFighters()
    {
        if (_bout == null) return;

        IReadOnlyList<DuelArenaBout.Fighter> fighters = _bout.Fighters;
        DuelArenaSpectatorStand stand = null;

        var bridge = UnityEngine.Object.FindFirstObjectByType<HostAuthorityWorldBridge>();
        bool isHost = bridge != null && bridge.IsLocalAuthorityHost;
        bool networked = PhaseController.Current != null && PhaseController.Current.NetworkControlled;

        for (int index = 0; index < fighters.Count; index++)
        {
            DuelArenaBout.Fighter fighter = fighters[index];
            if (fighter == null || !fighter.IsOut) continue;
            if (_seated.Contains(fighter.Label)) continue;
            if (!_fallStartedAt.TryGetValue(fighter.Label, out float startedAt) ||
                Time.unscaledTime - startedAt < FallTransitionPresenter.FallSeconds) continue;

            if (stand == null)
            {
                stand = DuelArenaSpectatorStand.EnsureBuilt(_config, fighters.Count);
                if (stand == null) return;
            }

            Vector3 seat = stand.SeatPoint(index);
            float yaw = stand.SeatYaw(seat, _config.Origin);

            if (isHost)
            {
                if (!MatchIdentity.TryParseEntityId(fighter.Label, out ushort entityId)) continue;
                if (!bridge.TryGetActor(entityId, out HostAuthoritativeCharacter actor)
                    || actor == null) continue;

                actor.TeleportTo(seat, yaw);
                _seated.Add(fighter.Label);
                LogPrinter.Log(LogTag.DuelArena, $"[DuelArena] 탈락한 {fighter.DisplayName} 을(를) 관중석으로 올렸습니다.");
                continue;
            }

            if (networked) continue;   // 게스트는 호스트가 올려 줍니다.

            if (!fighter.IsLocalPlayer) continue;
            if (_locator.MoveLocalPlayerTo(seat)) _seated.Add(fighter.Label);
        }
    }

    private void UpdateFallingFighters()
    {
        foreach (var fighter in _bout.Fighters)
        {
            if (!fighter.IsOut) continue;
            if (!_fallStartedAt.TryGetValue(fighter.Label, out float startedAt))
            {
                startedAt = Time.unscaledTime;
                _fallStartedAt.Add(fighter.Label, startedAt);
                if (fighter.IsLocalPlayer) FallTransitionPresenter.BeginDuelFall();
            }
            if (fighter.IsLocalPlayer && _localIsFighting &&
                Time.unscaledTime - startedAt >= FallTransitionPresenter.FallSeconds)
            {
                _localIsFighting = false;
                ApplyLocalRole();
            }
        }
        SeatEliminatedFighters();
    }

    /// <summary>
    /// 로컬이 지금 싸우는 쪽인지 구경하는 쪽인지에 맞춰 조작과 시점을 맞춥니다.
    /// </summary>
    /// <remarks>
    /// <b>싸우는 사람은 움직일 수 있어야 합니다.</b> 이동은 서버 페이즈가 시작될 때만
    /// 켜지는데(<c>InGamePhaseCoordinator</c>), 결투는 게임 루프가 끝난 뒤(2901) 열려서
    /// 그 뒤로 페이즈 시작이 오지 않습니다. 여기서 켜 주지 않으면 결투장에 서서 화면만
    /// 돌리게 됩니다.
    ///
    /// <b>구경하는 사람은 자유 시점으로 넘깁니다.</b> 동점이 아니어서 끼지 못한 사람과
    /// 장외로 떨어진 사람 둘 다입니다. 몸은 옮기지 않고 카메라만 가져갑니다 —
    /// <see cref="DuelArenaSpectatorCamera"/> 머리말을 보세요.
    /// </remarks>
    private void ApplyLocalRole()
    {
        if (_localIsFighting)
        {
            DuelArenaSpectatorCamera.End();
            SetLocalMovementEnabled(true);
            return;
        }

        SetLocalMovementEnabled(false);
        DuelArenaSpectatorCamera.Begin(_config.Origin, _config.ArenaRadius);
    }

    /// <summary>
    /// 로컬 조작을 켜고 끕니다.
    /// </summary>
    /// <remarks>
    /// 호스트 권위 세션이면 로컬 캐릭터가, 오프라인이면 오프라인 조작기가 대상입니다 —
    /// <c>InGameEntryPoint.SetLocalMovementEnabled</c>와 같은 구분입니다. 그쪽 콜백을
    /// 여기까지 실어 오려면 <see cref="PhaseController"/>를 거쳐야 해서, 같은 판단을
    /// 씬에서 직접 찾아 합니다.
    /// </remarks>
    private static void SetLocalMovementEnabled(bool enabled)
    {
        var hostLocal = UnityEngine.Object.FindFirstObjectByType<HostAuthorityLocalCharacter>();
        if (hostLocal != null)
        {
            hostLocal.SetMovementEnabled(enabled);
            return;
        }

        var offline = UnityEngine.Object.FindFirstObjectByType<OfflinePlayerController>();
        if (offline != null) offline.enabled = enabled;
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
            LogPrinter.Log(LogTag.DuelArena, $"[DuelArena] 결투 중 빠져나갈 길 {_closedGates.Count}개를 닫았습니다.");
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
    /// 동점자들을 각자 시작 자리로 내려보냅니다. 로컬이 싸우는 쪽이면 true 입니다.
    /// </summary>
    /// <remarks>
    /// <b>호스트가 전원을 옮깁니다.</b> 예전에는 각자 자기 캐릭터만 옮겼는데, 그러면
    /// <b>호스트만 결투장에 남고 나머지는 마을로 도로 끌려갑니다</b> — 위치는 호스트
    /// 권위라 게스트가 스스로 옮겨도 다음 snapshot 이 그것을 오차로 보고 되돌립니다
    /// (<see cref="HomecomingDirector"/> 머리말과 같은 이유). 로컬 이동은 성공으로
    /// 보고되기 때문에 로그만 보면 전원이 내려간 것처럼 보이는 것이 함정이었습니다.
    ///
    /// 그래서 셋으로 가릅니다.
    /// <list type="bullet">
    /// <item>권위 호스트 — 동점자 전원을 <c>TeleportTo</c> 로 내려보냅니다.</item>
    /// <item>게스트 — 아무도 옮기지 않습니다. 호스트가 보낸 snapshot 이 내려보냅니다.</item>
    /// <item>오프라인 — 옮길 권위가 따로 없으니 로컬을 직접 옮깁니다.</item>
    /// </list>
    ///
    /// 자리 번호는 <b>명단 순서</b>입니다. 명단은 서버가 준 방 순서를 그대로 쓰므로
    /// (<see cref="MatchDirector.CreateFromRoom"/>) 어디서 계산해도 서로 겹치지
    /// 않습니다 — 각자 0번에 서면 한 점에 겹쳐 서로를 밀어냅니다.
    /// </remarks>
    private bool MoveFightersToSlots()
    {
        IReadOnlyList<DuelArenaBout.Fighter> fighters = _bout.Fighters;
        bool localIsFighter = false;
        for (int index = 0; index < fighters.Count; index++)
            if (fighters[index].IsLocalPlayer) { localIsFighter = true; break; }

        var bridge = UnityEngine.Object.FindFirstObjectByType<HostAuthorityWorldBridge>();
        if (bridge != null && bridge.IsLocalAuthorityHost)
        {
            TeleportFightersAsHost(bridge, fighters);
            return localIsFighter;
        }

        // 방에 붙어 있는데 권위 호스트가 아니면 게스트입니다. 손대면 되돌려집니다.
        if (PhaseController.Current != null && PhaseController.Current.NetworkControlled)
            return localIsFighter;

        MoveLocalPlayerToSlot();
        return localIsFighter;
    }

    /// <summary>호스트만 부릅니다. 동점자 전원의 권위 위치를 시작 자리로 옮깁니다.</summary>
    private void TeleportFightersAsHost(
        HostAuthorityWorldBridge bridge, IReadOnlyList<DuelArenaBout.Fighter> fighters)
    {
        int moved = 0;
        for (int index = 0; index < fighters.Count; index++)
        {
            if (!TryResolveSlot(index, fighters.Count, out Vector3 grounded)) continue;
            if (!MatchIdentity.TryParseEntityId(fighters[index].Label, out ushort entityId))
                continue;
            if (!bridge.TryGetActor(entityId, out HostAuthoritativeCharacter actor) || actor == null)
                continue;

            // 무대 한가운데를 보고 섭니다 — 등지고 서면 상대를 찾느라 첫 순간을 버립니다.
            Vector3 toCenter = _config.Origin - grounded;
            toCenter.y = 0f;
            float yaw = toCenter.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(toCenter.normalized, Vector3.up).eulerAngles.y
                : 0f;

            actor.TeleportTo(grounded, yaw);
            moved++;
        }

        LogPrinter.Log(LogTag.DuelArena, $"[DuelArena] 호스트가 동점자 {moved}/{fighters.Count}명을 결투장으로 내려보냈습니다.");
    }

    /// <summary>자리 번호의 발밑 좌표를 찾습니다.</summary>
    private bool TryResolveSlot(int index, int count, out Vector3 grounded)
    {
        Vector3 spawn = _config.SpawnPoint(index, count);
        if (DuelArenaBootstrap.TryGround(spawn, _config, out grounded)) return true;

        LogPrinter.LogWarning(
            $"[DuelArena] 시작 자리 {index} 의 발밑을 찾지 못했습니다 ({spawn:F1}). "
            + "시작 링 반지름이 섬을 벗어났는지 확인하십시오.");
        return false;
    }

    /// <summary>
    /// 오프라인 전용. 로컬 플레이어를 자기 시작 자리로 내려보냅니다.
    /// </summary>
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
                LogPrinter.LogWarning(
                    $"[DuelArena] 시작 자리 {index} 의 발밑을 찾지 못했습니다 "
                    + $"({spawn:F1}). 시작 링 반지름이 섬을 벗어났는지 확인하십시오.");
                return false;
            }

            return _locator.MoveLocalPlayerTo(grounded);
        }

        // 동점자가 아닌 사람은 결투에 끼지 않습니다. 마을에 그대로 두고 결과만 기다립니다.
        return false;
    }
}
