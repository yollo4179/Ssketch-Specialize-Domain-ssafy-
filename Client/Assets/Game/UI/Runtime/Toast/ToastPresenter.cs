using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// <see cref="ToastQueue"/>를 화면에 그리는 프로토타입 표시 계층입니다.
///
/// <b>OnGUI는 최종 인터페이스가 아닙니다</b>(<c>Client/AGENTS.md</c> 엔지니어링 규칙).
/// 정식 <see cref="UIToast"/> 프리팹이 생기면 이 클래스만 교체하면 되고, 큐와 병합
/// 규칙(<see cref="ToastQueue"/>)은 그대로 씁니다 — 그러라고 둘을 나눴습니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class ToastPresenter : MonoBehaviour
{
    private const float BannerWidth = 520f;
    private const float BannerHeight = 44f;
    private const float BannerGap = 6f;
    private const float TopMargin = 62f;

    private static ToastPresenter _instance;

    private readonly List<ToastMessage> _visible = new List<ToastMessage>();
    private GUIStyle _style;

    /// <summary>전역 큐입니다. 알림을 넣는 쪽은 <see cref="AlarmToast"/>처럼 이 큐만 씁니다.</summary>
    public static ToastQueue Queue { get; } = new ToastQueue();

    /// <summary>
    /// 표시 계층을 보장합니다. 씬에 미리 배치하지 않아도 첫 알림에서 스스로 만들어집니다 —
    /// 알림을 띄우는 쪽(무기, 상호작용, 문)이 UI 조립 순서를 몰라도 되게 하기 위한 것입니다.
    /// </summary>
    public static void Ensure()
    {
        if (_instance != null)
        {
            return;
        }

        GameObject host = new GameObject(nameof(ToastPresenter));
        _instance = host.AddComponent<ToastPresenter>();
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(this);
            return;
        }

        _instance = this;
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            _instance = null;
        }
    }

    private void Update()
    {
        Queue.Tick(Time.time);
    }

    private void OnGUI()
    {
        if (UIFonts.Legacy != null) GUI.skin.font = UIFonts.Legacy;
        Queue.CollectVisible(_visible);
        if (_visible.Count == 0)
        {
            return;
        }

        EnsureStyle();

        float x = Screen.width * 0.5f - BannerWidth * 0.5f;
        for (int i = 0; i < _visible.Count; i++)
        {
            float y = TopMargin + i * (BannerHeight + BannerGap);
            GUI.Box(
                new Rect(x, y, BannerWidth, BannerHeight),
                _visible[i].DisplayText,
                _style);
        }
    }

    private void EnsureStyle()
    {
        if (_style != null)
        {
            return;
        }

        _style = new GUIStyle(GUI.skin.box)
        {
            fontSize = 19,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true,
        };
        _style.normal.textColor = new Color(1f, 0.42f, 0.38f);
    }
}
