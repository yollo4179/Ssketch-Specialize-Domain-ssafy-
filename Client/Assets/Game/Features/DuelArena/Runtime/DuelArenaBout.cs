using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 결투 한 판의 승부 판정입니다. <b>장외로 떨어지면 진다</b>는 규칙 하나만 봅니다.
/// </summary>
/// <remarks>
/// <b>왜 따로 떼어 놨는가.</b> 판정을 <see cref="DuelArenaStage"/> 안에 두면 캐릭터를
/// 세우고 옮기는 코드와 섞여 테스트할 수 없습니다. 여기는 Unity 오브젝트를 모르고
/// <b>"지금 이 사람이 어디 있는가"</b>만 대리자로 받으므로 EditMode 테스트가 좌표를
/// 직접 먹여 검증할 수 있습니다.
///
/// <b>동시 탈락은 승부가 아닙니다.</b> 남은 둘이 같은 프레임에 떨어지면 아무도
/// 이기지 않은 것이므로 <see cref="NeedsRematch"/>로 알리고 <b>누구도 탈락시키지
/// 않습니다</b>. 마지막에 떨어진 쪽을 임의로 이기게 하면, 동점을 조용히 가리지 않기로
/// 한 팀 결정 d6을 결투장에서 다시 어기는 셈입니다.
///
/// <b>사라진 사람은 바로 지지 않습니다.</b> 원격 캐릭터는 방을 잠깐 나가거나 스킨을
/// 갈아끼우는 동안 한두 프레임 비어 있습니다. 그 순간을 장외로 세면 멀쩡히 서 있던
/// 사람이 집니다. 그래서 <see cref="MissingGraceSeconds"/> 만큼은 기다리고, 그보다
/// 오래 비면 그때 탈락시킵니다 — 아예 안 세면 나가 버린 사람 때문에 판이 끝나지
/// 않습니다.
/// </remarks>
public sealed class DuelArenaBout
{
    /// <summary>결투 참가자 한 명입니다.</summary>
    public sealed class Fighter
    {
        /// <param name="position">
        /// 지금 이 사람의 위치입니다. <b>null 이면 "모른다"</b>는 뜻이고 장외가
        /// 아닙니다 — 캐릭터가 아직 안 섰거나 잠깐 사라진 상태입니다.
        /// </param>
        public Fighter(string label, string displayName, bool isLocalPlayer, Func<Vector3?> position)
        {
            Label = label;
            DisplayName = displayName;
            IsLocalPlayer = isLocalPlayer;
            Position = position ?? (() => null);
        }

        /// <summary>참가자 식별자입니다(<see cref="MatchIdentity.LabelFor"/>).</summary>
        public string Label { get; }

        /// <summary>화면에 띄울 이름입니다.</summary>
        public string DisplayName { get; }

        public bool IsLocalPlayer { get; }

        internal Func<Vector3?> Position { get; }

        /// <summary>장외로 떨어져 탈락했습니까.</summary>
        public bool IsOut { get; internal set; }

        /// <summary>위치를 모르는 채 흐른 시간(초)입니다.</summary>
        internal float MissingSeconds { get; set; }
    }

    private readonly List<Fighter> _fighters;
    private readonly List<Fighter> _eliminated = new List<Fighter>();
    private readonly List<Fighter> _fallingThisTick = new List<Fighter>();

    /// <param name="missingGraceSeconds">
    /// 위치를 모르는 상태를 얼마나 봐줄지(초). 0 이하면 모르는 즉시 탈락입니다.
    /// </param>
    public DuelArenaBout(IEnumerable<Fighter> fighters, float missingGraceSeconds = 3f)
    {
        _fighters = new List<Fighter>(fighters ?? Array.Empty<Fighter>());
        MissingGraceSeconds = missingGraceSeconds;
    }

    public float MissingGraceSeconds { get; }

    /// <summary>시작할 때 들어온 참가자 전원입니다. 탈락해도 목록에 남습니다.</summary>
    public IReadOnlyList<Fighter> Fighters => _fighters;

    /// <summary>떨어진 순서입니다. 앞쪽이 먼저 떨어진 사람입니다.</summary>
    public IReadOnlyList<Fighter> Eliminated => _eliminated;

    /// <summary>아직 원판 위에 남은 사람 수입니다.</summary>
    public int StandingCount
    {
        get
        {
            int count = 0;
            for (int index = 0; index < _fighters.Count; index++)
                if (!_fighters[index].IsOut) count++;

            return count;
        }
    }

    /// <summary>승부가 났습니까. 났으면 <see cref="Winner"/>가 채워집니다.</summary>
    public bool IsSettled { get; private set; }

    /// <summary>마지막까지 남은 사람입니다. 승부가 나기 전에는 null 입니다.</summary>
    public Fighter Winner { get; private set; }

    /// <summary>
    /// 남은 전원이 같은 순간에 떨어져 승자를 가리지 못했습니까. 부르는 쪽이 이 값을
    /// 보고 다시 세워 재대결을 시킵니다.
    /// </summary>
    public bool NeedsRematch { get; private set; }

    /// <summary>
    /// 한 프레임 판정합니다.
    /// </summary>
    /// <param name="eliminationY">이 높이보다 아래면 장외입니다(절대 좌표).</param>
    /// <param name="deltaSeconds">직전 판정에서 흐른 시간입니다.</param>
    public void Tick(float eliminationY, float deltaSeconds)
    {
        if (IsSettled || NeedsRematch) return;

        // 혼자 남은 판은 판정할 것이 없습니다. 동점자가 둘 이상일 때만 결투장에
        // 들어오지만, 들어온 뒤 한 명이 나가면 이 상태가 됩니다.
        if (StandingCount <= 1)
        {
            SettleWithLastStanding();
            return;
        }

        _fallingThisTick.Clear();

        for (int index = 0; index < _fighters.Count; index++)
        {
            Fighter fighter = _fighters[index];
            if (fighter.IsOut) continue;

            Vector3? position = fighter.Position();
            if (position == null)
            {
                fighter.MissingSeconds += deltaSeconds;
                if (fighter.MissingSeconds > MissingGraceSeconds) _fallingThisTick.Add(fighter);
                continue;
            }

            fighter.MissingSeconds = 0f;
            if (position.Value.y < eliminationY) _fallingThisTick.Add(fighter);
        }

        if (_fallingThisTick.Count == 0) return;

        // 남은 전원이 한꺼번에 떨어지면 승자가 없습니다. 마지막 한 명을 임의로
        // 살리지 않고 판 자체를 다시 세웁니다.
        if (_fallingThisTick.Count >= StandingCount)
        {
            NeedsRematch = true;
            return;
        }

        for (int index = 0; index < _fallingThisTick.Count; index++)
        {
            _fallingThisTick[index].IsOut = true;
            _eliminated.Add(_fallingThisTick[index]);
        }

        if (StandingCount == 1) SettleWithLastStanding();
    }

    /// <summary>
    /// 재대결을 위해 판을 되돌립니다. 참가자와 탈락 기록을 처음 상태로 지웁니다.
    /// </summary>
    public void Reset()
    {
        for (int index = 0; index < _fighters.Count; index++)
        {
            _fighters[index].IsOut = false;
            _fighters[index].MissingSeconds = 0f;
        }

        _eliminated.Clear();
        IsSettled = false;
        NeedsRematch = false;
        Winner = null;
    }

    private void SettleWithLastStanding()
    {
        for (int index = 0; index < _fighters.Count; index++)
        {
            if (_fighters[index].IsOut) continue;

            Winner = _fighters[index];
            IsSettled = true;
            return;
        }

        // 아무도 남지 않았습니다. 위의 동시 탈락 검사가 막고 있으므로 여기까지 오면
        // 판정 밖에서 목록이 바뀐 것입니다 — 조용한 무승부보다 재대결이 낫습니다.
        NeedsRematch = true;
    }
}
