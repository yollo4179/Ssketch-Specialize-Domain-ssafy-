using System;
using UnityEngine;

/// <summary>호스트가 여러 tick 동안 유지할 수 있는 입력 비트입니다.</summary>
[Flags]
public enum HostHeldButtons : ushort
{
    None = 0,
    Sprint = 1 << 0,
    InteractHold = 1 << 1,

    /// <summary>조준 중입니다. <see cref="HeldInputButtons"/>와 <b>비트값이 같아야</b>
    /// 합니다 — 두 enum은 codec 경계에서 직접 캡스트로 변환됩니다.</summary>
    Aiming = 1 << 2,

    /// <summary>이 계약이 정의한 비트 전부입니다.
    ///
    /// <b>검증하는 쪽은 직접 나열하지 말고 이 값을 쓰십시오.</b> 예전에 같은 마스크가
    /// 여러 곳에 손으로 복사돼 있어서, 버튼을 하나 추가했을 때 한 곳이 누락되어
    /// 입력이 조용히 거부되는 버그가 났습니다.</summary>
    Known = Sprint | InteractHold | Aiming,
}

/// <summary>정확히 한 tick에서만 소비해야 하는 입력 edge입니다.</summary>
[Flags]
public enum HostPressedButtons : ushort
{
    None = 0,
    Jump = 1 << 0,
    Fire = 1 << 1,
}

/// <summary>
/// 호스트 시간축의 한 tick에 대응하는 불변 입력입니다.
/// Wire 후보의 <c>InputCommand</c>와 같은 값을 가지지만 패킷 ID나 codec에는 의존하지
/// 않습니다. 실제 Wire ID가 합의되면 codec 경계에서 이 타입으로 변환합니다.
/// </summary>
public readonly struct HostInputCommand : IEquatable<HostInputCommand>
{
    private const float QuantizedAxisMaximum = 127f;
    private const float YawScale = 360f / 65536f;

    public HostInputCommand(
        uint inputTick,
        sbyte moveX,
        sbyte moveZ,
        ushort aimYaw,
        short aimPitch,
        HostHeldButtons heldButtons,
        HostPressedButtons pressedButtons,
        uint shotIdentifier = 0,
        uint viewTick = 0,
        uint equippedObjectEntityIdentifier = 0,
        uint equipmentRevision = 0,
        short viewOriginX = 0,
        short viewOriginY = 0,
        short viewOriginZ = 0)
    {
        InputTick = inputTick;
        MoveX = moveX;
        MoveZ = moveZ;
        AimYaw = aimYaw;
        AimPitch = aimPitch;
        HeldButtons = heldButtons;
        PressedButtons = pressedButtons;
        ShotIdentifier = shotIdentifier;
        ViewTick = viewTick;
        EquippedObjectEntityIdentifier = equippedObjectEntityIdentifier;
        EquipmentRevision = equipmentRevision;
        ViewOriginX = viewOriginX;
        ViewOriginY = viewOriginY;
        ViewOriginZ = viewOriginZ;
    }

    public uint InputTick { get; }
    public sbyte MoveX { get; }
    public sbyte MoveZ { get; }
    public ushort AimYaw { get; }
    public short AimPitch { get; }
    public HostHeldButtons HeldButtons { get; }
    public HostPressedButtons PressedButtons { get; }
    public uint ShotIdentifier { get; }
    public uint ViewTick { get; }
    public uint EquippedObjectEntityIdentifier { get; }
    public uint EquipmentRevision { get; }

    /// <summary>월드 XZ 입력을 -1..1로 복원하고 대각선 길이를 1로 제한합니다.</summary>
    public Vector2 Move => Vector2.ClampMagnitude(
        new Vector2(MoveX / QuantizedAxisMaximum, MoveZ / QuantizedAxisMaximum),
        1f);

    public float AimYawDegrees => AimYaw * YawScale;
    public float AimPitchDegrees => AimPitch * 0.01f;

    public bool IsSprinting => (HeldButtons & HostHeldButtons.Sprint) != 0;

    /// <summary>이 tick에 조준 중이었습니다. 호스트는 이 값이 true일 때만 캐릭터를
    /// <see cref="AimYawDegrees"/> 쪽으로 돌립니다.</summary>
    public bool IsAiming => (HeldButtons & HostHeldButtons.Aiming) != 0;

    public short ViewOriginX { get; }
    public short ViewOriginY { get; }
    public short ViewOriginZ { get; }

    /// <summary>조준선이 나가는 원점의 캐릭터 기준 오프셋(m)입니다.
    /// 캐릭터 position에 더하면 그 tick의 카메라 위치가 됩니다.</summary>
    public Vector3 ViewOriginOffset => new Vector3(
        HostAuthorityProtocol.DecodeViewOrigin(ViewOriginX),
        HostAuthorityProtocol.DecodeViewOrigin(ViewOriginY),
        HostAuthorityProtocol.DecodeViewOrigin(ViewOriginZ));
    public bool JumpPressed => (PressedButtons & HostPressedButtons.Jump) != 0;
    public bool FirePressed => (PressedButtons & HostPressedButtons.Fire) != 0;

    /// <summary>
    /// 누락된 tick에 지속 입력만 잠시 유지합니다. Jump/Fire와 shot 정보는 재사용하지
    /// 않습니다.
    /// </summary>
    internal HostInputCommand AsHeldFallback(uint inputTick) => new HostInputCommand(
        inputTick,
        MoveX,
        MoveZ,
        AimYaw,
        AimPitch,
        HeldButtons,
        HostPressedButtons.None,
        0,
        0,
        0,
        0);

    /// <summary>이동·버튼은 중립으로 만들되 마지막 조준 방향은 유지합니다.</summary>
    internal HostInputCommand AsNeutralFallback(uint inputTick) => new HostInputCommand(
        inputTick,
        0,
        0,
        AimYaw,
        AimPitch,
        HostHeldButtons.None,
        HostPressedButtons.None,
        0,
        0,
        0,
        0);

    internal static HostInputCommand Neutral(uint inputTick) =>
        new HostInputCommand(
            inputTick, 0, 0, 0, 0,
            HostHeldButtons.None, HostPressedButtons.None);

    public bool Equals(HostInputCommand other) =>
        InputTick == other.InputTick
        && MoveX == other.MoveX
        && MoveZ == other.MoveZ
        && AimYaw == other.AimYaw
        && AimPitch == other.AimPitch
        && HeldButtons == other.HeldButtons
        && PressedButtons == other.PressedButtons
        && ShotIdentifier == other.ShotIdentifier
        && ViewTick == other.ViewTick
        && EquippedObjectEntityIdentifier == other.EquippedObjectEntityIdentifier
        && EquipmentRevision == other.EquipmentRevision;

    public override bool Equals(object obj) =>
        obj is HostInputCommand other && Equals(other);

    public override int GetHashCode()
    {
        unchecked
        {
            int hash = (int)InputTick;
            hash = (hash * 397) ^ MoveX;
            hash = (hash * 397) ^ MoveZ;
            hash = (hash * 397) ^ AimYaw;
            hash = (hash * 397) ^ AimPitch;
            hash = (hash * 397) ^ (ushort)HeldButtons;
            hash = (hash * 397) ^ (ushort)PressedButtons;
            hash = (hash * 397) ^ (int)ShotIdentifier;
            hash = (hash * 397) ^ (int)ViewTick;
            hash = (hash * 397) ^ (int)EquippedObjectEntityIdentifier;
            hash = (hash * 397) ^ (int)EquipmentRevision;
            return hash;
        }
    }

    public static bool operator ==(HostInputCommand left, HostInputCommand right) =>
        left.Equals(right);

    public static bool operator !=(HostInputCommand left, HostInputCommand right) =>
        !left.Equals(right);
}

public enum HostInputInsertResult
{
    Accepted,
    Duplicate,
    RejectedConflict,
    RejectedStale,
    RejectedInvalid,
    RejectedCapacity,
}

public enum HostInputResolutionSource
{
    Received,
    HeldFallback,
    NeutralFallback,
}

/// <summary>한 actor에 대해 호스트가 실제로 확정하여 소비한 한 tick의 입력입니다.</summary>
public readonly struct HostResolvedInput
{
    public HostResolvedInput(
        HostInputCommand command,
        HostInputResolutionSource source)
    {
        Command = command;
        Source = source;
    }

    public HostInputCommand Command { get; }
    public HostInputResolutionSource Source { get; }
    public bool UsedFallback => Source != HostInputResolutionSource.Received;
}

/// <summary>batch 삽입 결과입니다. 한 datagram이 오래됐다는 이유로 전체를 버리지 않습니다.</summary>
public readonly struct HostInputBatchResult
{
    public HostInputBatchResult(int accepted, int duplicate, int rejected)
    {
        Accepted = accepted;
        Duplicate = duplicate;
        Rejected = rejected;
    }

    public int Accepted { get; }
    public int Duplicate { get; }
    public int Rejected { get; }
}

/// <summary>호스트 입력 경로의 bounded 진단 수치입니다.</summary>
public sealed class HostInputDiagnostics
{
    public int Accepted { get; internal set; }
    public int Duplicates { get; internal set; }
    public int Conflicts { get; internal set; }
    public int Stale { get; internal set; }
    public int StaleAfterFallback { get; internal set; }
    public int StaleDuplicate { get; internal set; }
    public int StaleUnclassified { get; internal set; }
    public int Invalid { get; internal set; }
    public int CapacityRejected { get; internal set; }
    public int ReceivedResolved { get; internal set; }
    public int HeldFallbacks { get; internal set; }
    public int NeutralFallbacks { get; internal set; }
}
