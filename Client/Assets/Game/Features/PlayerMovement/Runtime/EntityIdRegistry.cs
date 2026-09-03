using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Room 내부 EntityId와 PlayerId의 대응표입니다.
/// </summary>
/// <remarks>
/// 명세 §8: Entity의 존재 여부는 <b>TCP Room 이벤트가 기준</b>이고 UDP는 이미 알려진
/// Entity의 상태만 갱신합니다. 그래서 이 표는 UDP를 보지 않고 방 상태만 봅니다.
/// UDP에서 처음 보는 EntityId는 여기에 없으므로 자동으로 버려집니다.
/// </remarks>
public interface IEntityIdRegistry
{
    /// <summary>지금 방에 있는 Entity 전부입니다.</summary>
    IReadOnlyList<ushort> EntityIdentifiers { get; }

    bool TryGetEntityIdentifier(ulong playerIdentifier, out ushort entityIdentifier);
    bool TryGetPlayerIdentifier(ushort entityIdentifier, out ulong playerIdentifier);
    bool IsKnown(ushort entityIdentifier);

    /// <summary>방 참가자가 바뀌어 표가 갱신됐을 때 발행됩니다.</summary>
    event Action Changed;
}

/// <summary>
/// <see cref="IRoomService"/>의 방 상태로부터 대응표를 만드는 구현입니다.
/// </summary>
/// <remarks>
/// <b>지금은 임시 규칙을 씁니다.</b> 서버가 방 입장 시 EntityId를 발급하기로 했지만
/// (Jira), 그 값을 실어 올 TCP 필드가 아직 계약에 없습니다. 그때까지
/// <see cref="DeriveInterimEntityIdentifier"/> 하나로 규칙을 가둬 두고, 필드가 생기면
/// 이 클래스의 그 메서드만 걷어내면 됩니다.
/// </remarks>
public sealed class RoomEntityIdRegistry : IEntityIdRegistry, IDisposable
{
    private readonly IRoomService _room;
    private readonly Dictionary<ulong, ushort> _entityIdentifiersByPlayer = new();
    private readonly Dictionary<ushort, ulong> _playerIdentifiersByEntity = new();
    private readonly List<ushort> _entityIdentifiers = new();

    /// <summary>갱신 전 명단을 담아 두고 실제로 달라졌는지 비교하는 데 씁니다.</summary>
    private readonly List<ushort> _previousEntityIdentifiers = new();
    private bool _disposed;

    public RoomEntityIdRegistry(IRoomService room)
    {
        _room = room ?? throw new ArgumentNullException(nameof(room));
        _room.Changed += OnRoomChanged;
        _room.Exited += OnRoomExited;
        Rebuild(_room.Current);
    }

    public IReadOnlyList<ushort> EntityIdentifiers => _entityIdentifiers;
    public event Action Changed;

    public bool TryGetEntityIdentifier(ulong playerIdentifier, out ushort entityIdentifier) =>
        _entityIdentifiersByPlayer.TryGetValue(playerIdentifier, out entityIdentifier);

    public bool TryGetPlayerIdentifier(ushort entityIdentifier, out ulong playerIdentifier) =>
        _playerIdentifiersByEntity.TryGetValue(entityIdentifier, out playerIdentifier);

    public bool IsKnown(ushort entityIdentifier) =>
        _playerIdentifiersByEntity.ContainsKey(entityIdentifier);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _room.Changed -= OnRoomChanged;
        _room.Exited -= OnRoomExited;
        ClearTables();
    }

    /// <summary>
    /// Q2 임시 규칙: 서버 <c>PlayerId</c>의 하위 16비트를 EntityId로 씁니다.
    /// </summary>
    /// <remarks>
    /// 서버 <c>PlayerManager</c>가 1부터 단조 증가하는 <c>uint64</c>를 발급하므로 6인
    /// 방에서는 충돌하지 않습니다. 서버를 한 번 띄운 채로 65536명이 로그인하면 깨지므로
    /// <b>실서버 연동 전에 반드시 걷어내야 합니다.</b>
    ///
    /// 0은 "없음"을 뜻하는 값으로 비워 둡니다.
    /// </remarks>
    private static bool DeriveInterimEntityIdentifier(ulong playerIdentifier, out ushort entityIdentifier)
    {
        entityIdentifier = unchecked((ushort)playerIdentifier);
        return entityIdentifier != 0;
    }

    private void OnRoomChanged(RoomSnapshot snapshot, RoomChange change) => Rebuild(snapshot);

    private void OnRoomExited(RoomExitedInfo info) => Rebuild(null);

    /// <summary>
    /// 방 참가자 목록에서 표를 통째로 다시 만듭니다.
    ///
    /// 증분 갱신(입장은 추가, 퇴장은 제거)이 더 빨라 보이지만 참가자가 최대 6명이라
    /// 차이가 없고, 중복 알림이나 순서가 뒤바뀐 알림에도 결과가 같아집니다.
    /// </summary>
    private void Rebuild(RoomSnapshot snapshot)
    {
        if (_disposed) return;

        _previousEntityIdentifiers.Clear();
        _previousEntityIdentifiers.AddRange(_entityIdentifiers);
        ClearTables();

        if (snapshot != null)
        {
            for (int i = 0; i < snapshot.Players.Count; i++)
            {
                RoomPlayer player = snapshot.Players[i];
                if (!DeriveInterimEntityIdentifier(player.Id, out ushort entityIdentifier))
                {
                    Debug.LogWarning(
                        $"[PlayerMovement] PlayerId {player.Id}에서 유효한 EntityId를 만들 수 없습니다. " +
                        "이 참가자는 이동 동기화에서 제외됩니다.");
                    continue;
                }

                if (_playerIdentifiersByEntity.ContainsKey(entityIdentifier))
                {
                    Debug.LogWarning(
                        $"[PlayerMovement] EntityId {entityIdentifier}가 중복됩니다 " +
                        $"(PlayerId {player.Id}). 임시 EntityId 규칙의 한계입니다.");
                    continue;
                }

                _entityIdentifiersByPlayer.Add(player.Id, entityIdentifier);
                _playerIdentifiersByEntity.Add(entityIdentifier, player.Id);
                _entityIdentifiers.Add(entityIdentifier);
            }
        }

        // 방 안에서 준비 상태나 스킨만 바뀌어도 RoomService.Changed가 오므로, 실제로
        // 명단이 달라졌을 때만 알립니다. 구독자(캐릭터 생성/제거)가 매번 헛돌지 않게
        // 하기 위한 것입니다.
        //
        // 개수만 비교하면 한 명이 나가고 한 명이 들어온 경우를 놓칩니다. 그러면 이미
        // 나간 사람의 캐릭터가 남고 새로 온 사람은 안 보입니다.
        if (!HasSameMembers(_previousEntityIdentifiers, _entityIdentifiers))
        {
            RaiseChanged();
        }
    }

    /// <summary>
    /// 순서까지 같은지 봅니다. 서버가 참가자 순서를 유지하므로 순서가 바뀌었다는 것은
    /// 명단이 바뀌었다는 뜻이고, 스폰 슬롯 배치도 순서를 쓰므로 알려야 합니다.
    /// </summary>
    private static bool HasSameMembers(List<ushort> left, List<ushort> right)
    {
        if (left.Count != right.Count) return false;
        for (int i = 0; i < left.Count; i++)
            if (left[i] != right[i]) return false;
        return true;
    }

    private void ClearTables()
    {
        _entityIdentifiersByPlayer.Clear();
        _playerIdentifiersByEntity.Clear();
        _entityIdentifiers.Clear();
    }

    private void RaiseChanged()
    {
        Action handlers = Changed;
        if (handlers == null) return;

        // 구독자 하나의 예외가 다른 구독자를 막지 않게 합니다.
        foreach (Action handler in handlers.GetInvocationList())
        {
            try { handler(); }
            catch (Exception exception) { Debug.LogException(exception); }
        }
    }
}
