using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 씬에 있는 잠금장치의 위치·종류·상태를 화면에 표시하는 <b>확인용 오버레이</b>입니다.
///
/// 잠금장치는 문 옆에 붙은 작은 앵커라 눈에 보이는 것이 없습니다. 그래서 "설치가 됐는지,
/// 어디로 가야 하는지, 지금 상호작용 범위 안인지"를 알 수 없어 확인이 막힙니다.
/// 이 오버레이는 그 세 가지만 알려 줍니다.
///
/// <b>프로토타입 도구입니다.</b> <c>Client/AGENTS.md</c>가 OnGUI를 최종 인터페이스로
/// 취급하지 말라고 규정하고 있으며, 이것은 화면에 아무것도 없어서 검증이 불가능한
/// 상태를 푸는 용도입니다. 기본은 꺼져 있고 <c>F9</c>로 토글합니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class DoorLockDebugOverlay : MonoBehaviour
{
    private const float RefreshInterval = 1f;

    private static readonly Color LockedColor = new Color(1f, 0.45f, 0.4f);
    private static readonly Color OpenColor = new Color(0.4f, 0.85f, 0.5f);
    private static readonly Color ClosedColor = new Color(0.85f, 0.85f, 0.9f);
    private static readonly Color InRangeColor = new Color(1f, 0.86f, 0.32f);

    private readonly List<DoorLock> _locks = new List<DoorLock>();
    private float _nextRefresh;
    private bool _visible;
    private GUIStyle _style;
    private Transform _player;

    /// <summary>씬에 하나 보장합니다. 인게임 조립에서 한 번 부릅니다.</summary>
    public static void Ensure()
    {
        if (FindAnyObjectByType<DoorLockDebugOverlay>() != null)
        {
            return;
        }

        new GameObject(nameof(DoorLockDebugOverlay)).AddComponent<DoorLockDebugOverlay>();
    }

    private void Update()
    {
        if (UnityEngine.InputSystem.Keyboard.current != null
            && UnityEngine.InputSystem.Keyboard.current.f9Key.wasPressedThisFrame)
        {
            _visible = !_visible;
        }

        if (!_visible || Time.time < _nextRefresh)
        {
            return;
        }

        _nextRefresh = Time.time + RefreshInterval;
        _locks.Clear();
        _locks.AddRange(FindObjectsByType<DoorLock>(FindObjectsSortMode.None));

        if (_player == null)
        {
            PlayerInteractor interactor = FindAnyObjectByType<PlayerInteractor>();
            _player = interactor != null ? interactor.transform : null;
        }
    }

    private void OnGUI()
    {
        EnsureStyle();
        
        if (!_visible)
        {
            GUI.Label(new Rect(12f, 12f, 360f, 22f), "F9 : 잠금장치 디버그 표시", _style);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            GUI.Label(new Rect(12f, 34f, 360f, 22f), "F3 : 디버깅용 평가 화면 열기", _style);
#endif
            return;
        }

        float y = 12f;
        GUI.color = Color.white;
        GUI.Label(new Rect(12f, y, 460f, 22f),
            $"잠금장치 {_locks.Count}개   (F9로 끄기)", _style);
        y += 22f;

        if (_locks.Count == 0)
        {
            GUI.color = LockedColor;
            GUI.Label(new Rect(12f, y, 520f, 22f),
                "씬에 DoorLock이 없습니다 — 마을이 아직 세워지지 않았거나 설치가 실패했습니다.",
                _style);
            GUI.color = Color.white;
            return;
        }

        for (int i = 0; i < _locks.Count; i++)
        {
            DoorLock item = _locks[i];
            if (item == null)
            {
                continue;
            }

            float distance = _player != null
                ? Vector3.Distance(_player.position, item.transform.position)
                : -1f;

            bool inRange = distance >= 0f && distance <= item.InteractionRange;

            GUI.color = inRange ? InRangeColor
                : item.IsLocked ? LockedColor
                : item.State == eDoorLockState.Open ? OpenColor : ClosedColor;

            string owner = string.IsNullOrEmpty(item.OwnerLabel) ? "(주인 없음)" : item.OwnerLabel;
            string range = distance < 0f ? "거리 ?" : $"{distance:0.0}m";

            GUI.Label(new Rect(12f, y, 640f, 22f),
                $"{owner}  ·  {DoorLockKinds.DisplayNameOf(item.Kind)}  ·  {item.State}"
                + $"  ·  {range}{(inRange ? "  ← 범위 안" : string.Empty)}"
                + $"  ·  {item.Phase}",
                _style);
            y += 20f;
        }

        GUI.color = Color.white;
    }

    private void EnsureStyle()
    {
        if (_style != null)
        {
            return;
        }

        _style = new GUIStyle(GUI.skin.label)
        {
            fontSize = 14,
            alignment = TextAnchor.MiddleLeft,
        };
    }
}
