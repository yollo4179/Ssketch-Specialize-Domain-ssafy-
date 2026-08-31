using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 붓질 한 번(마우스를 누르고 떼기까지)의 <b>벡터 표현</b>입니다.
///
/// 완전판 §2.1은 저장 포맷을 "스트로크 리스트(벡터), 래스터 미저장"으로 못박고, 그 이유로
/// <b>동기화 · Undo 필터링 · 사보타주 판정 · 재접속 복구가 전부 이 구조에 의존</b>한다고
/// 적었습니다. 화면에 보이는 텍스처는 이 리스트를 다시 그린 결과일 뿐이고, 진짜 원본은
/// 언제나 이 데이터입니다.
///
/// 좌표는 캔버스 UV(0~1)입니다 — 캔버스 해상도가 바뀌어도, 다른 사람 화면에서 다시 그려도
/// 같은 그림이 나옵니다.
/// </summary>
[Serializable]
public sealed class PaintStroke
{
    /// <summary>이 붓질을 한 사람입니다. 완전판 §2.1의 "스트로크 소유권 분리형 제한 Undo"
    /// — 내가 그린 스트로크만 취소할 수 있다 — 가 이 값으로 성립합니다.</summary>
    public string OwnerLabel;

    /// <summary>남의 캔버스에 한 훼손 붓질(완전판 §2.2.1-A)인지 여부입니다. true면
    /// 캔버스 주인은 물론 훼손한 본인도 Undo로 지울 수 없습니다 — 완전판 §2.1이
    /// "사보타주 스트로크는 Undo 대상에서 제외"로 정했습니다.</summary>
    public bool IsSabotage;

    public eBrushType Brush;

    /// <summary>팔레트 인덱스입니다. 색 자체가 아니라 인덱스로 들고 다닙니다 —
    /// 완전판 §2.1의 "색 수 제한(네트워크 전송량 감소 목적)"이 이 형태를 전제합니다.</summary>
    public int ColorIndex;

    /// <summary>UV 기준 굵기입니다. 완전판 §2.1대로 <b>스트로크 시작 시점에 고정</b>되며,
    /// 그리는 도중 휠을 돌려도 이 값은 변하지 않습니다(이미 그린 선이 굵어지는 문제 방지).</summary>
    public float Width;

    public bool IsEraser;

    /// <summary>스프레이의 난수를 재현하기 위한 시드입니다. Undo나 재접속으로 캔버스를
    /// 처음부터 다시 그릴 때 시드가 없으면 알갱이가 매번 다른 자리에 찍혀 "같은 그림"이
    /// 아니게 됩니다.</summary>
    public int RandomSeed;

    public List<Vector2> Points = new List<Vector2>();

    public bool IsEmpty => Points == null || Points.Count == 0;

    /// <summary>이 붓질을 그 사람이 Undo할 수 있는지 — 본인 것이면서 사보타주가 아닐 때만입니다.</summary>
    public bool CanBeUndoneBy(string ownerLabel)
    {
        return !IsSabotage
            && !string.IsNullOrEmpty(ownerLabel)
            && OwnerLabel == ownerLabel;
    }

    public PaintStroke Clone()
    {
        return new PaintStroke
        {
            OwnerLabel = OwnerLabel,
            IsSabotage = IsSabotage,
            Brush = Brush,
            ColorIndex = ColorIndex,
            Width = Width,
            IsEraser = IsEraser,
            RandomSeed = RandomSeed,
            Points = new List<Vector2>(Points),
        };
    }
}
