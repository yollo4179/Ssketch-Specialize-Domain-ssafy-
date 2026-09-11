using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 마을의 자리 하나입니다. 집·이젤의 <b>실제 pose</b>와 그 자리의 주인을 담습니다.
///
/// seed가 아니라 좌표를 담는 이유: seed만 보내면 각 클라이언트가 자기 RNG와 로딩 순서로
/// 다시 배치하게 되고, 한 명이라도 다른 결과를 내면 "내 집이 남의 집"이 됩니다.
/// 호스트가 고른 값을 그대로 전달해야 전원이 같은 마을을 봅니다.
///
/// <b>주인 없는 자리도 하나의 자리입니다.</b> 마을은 인원과 무관하게 Anchor 수만큼
/// 지어지고, 남는 집은 <see cref="OwnerLabel"/>이 비어 있습니다. 인원이 적다고 집을
/// 덜 지으면 마을이 휑해지고, 다음 라운드에 사람이 늘 때 배치가 통째로 바뀝니다.
///
/// <see cref="OwnerLabel"/>은 기존 <c>House.SetOwner</c>·<c>PaintingEasel.Configure</c>가
/// 이미 쓰는 식별자라 그대로 재사용합니다. 새 식별 체계를 만들지 않습니다.
/// </summary>
[Serializable]
public readonly struct HomeBinding
{
    public HomeBinding(
        int slotIndex,
        string ownerLabel,
        Vector3 housePosition,
        Quaternion houseRotation,
        Vector3 easelPosition,
        Quaternion easelRotation)
    {
        SlotIndex = slotIndex;
        OwnerLabel = ownerLabel ?? string.Empty;
        HousePosition = housePosition;
        HouseRotation = houseRotation;
        EaselPosition = easelPosition;
        EaselRotation = easelRotation;
    }

    /// <summary>마을에서 몇 번째 자리인지입니다. Anchor 순서와 같습니다.</summary>
    public int SlotIndex { get; }

    /// <summary>집·이젤 소유자 라벨입니다. 빈 문자열이면 주인 없는 자리입니다.</summary>
    public string OwnerLabel { get; }

    public Vector3 HousePosition { get; }
    public Quaternion HouseRotation { get; }
    public Vector3 EaselPosition { get; }
    public Quaternion EaselRotation { get; }

    public bool HasOwner => !string.IsNullOrEmpty(OwnerLabel);
}

/// <summary>
/// 호스트가 확정한 한 라운드의 공간 배치입니다. 클라이언트는 이것을 <b>그대로</b> 적용하고,
/// 스스로 다시 계산하지 않습니다.
///
/// <see cref="Revision"/>은 같은 Layout을 두 번 받았을 때 중복 적용을 막습니다.
/// <see cref="MapHash"/>는 서로 다른 맵에서 좌표를 적용하는 사고를 막습니다 — 좌표만
/// 맞춰 놓고 지형이 다르면 집이 산에 박힙니다.
/// </summary>
public sealed class WorldLayout
{
    private readonly HomeBinding[] _bindings;

    public WorldLayout(uint revision, ulong mapHash, HomeBinding[] bindings)
    {
        if (bindings == null) throw new ArgumentNullException(nameof(bindings));

        Revision = revision;
        MapHash = mapHash;

        // 밖에서 배열을 고쳐 적용 중인 Layout이 바뀌는 일이 없도록 복사해 둡니다.
        _bindings = (HomeBinding[])bindings.Clone();
    }

    public uint Revision { get; }
    public ulong MapHash { get; }
    public IReadOnlyList<HomeBinding> Bindings => _bindings;

    /// <summary>자리 수입니다. 참가자 수가 아니라 <b>Anchor 수</b>입니다.</summary>
    public int Count => _bindings.Length;

    /// <summary>주인이 있는 자리 수입니다.</summary>
    public int OwnedCount
    {
        get
        {
            int owned = 0;
            for (int i = 0; i < _bindings.Length; i++)
            {
                if (_bindings[i].HasOwner) owned++;
            }

            return owned;
        }
    }

    public bool TryGetBySlot(int slotIndex, out HomeBinding binding)
    {
        if (slotIndex >= 0 && slotIndex < _bindings.Length)
        {
            binding = _bindings[slotIndex];
            return true;
        }

        binding = default;
        return false;
    }

    /// <summary>소유자 라벨로 자리를 찾습니다. "내 집이 어디냐"에 답하는 경로입니다.</summary>
    public bool TryGetByOwner(string ownerLabel, out HomeBinding binding)
    {
        if (!string.IsNullOrEmpty(ownerLabel))
        {
            for (int i = 0; i < _bindings.Length; i++)
            {
                if (!string.Equals(_bindings[i].OwnerLabel, ownerLabel, StringComparison.Ordinal))
                    continue;

                binding = _bindings[i];
                return true;
            }
        }

        binding = default;
        return false;
    }
}
