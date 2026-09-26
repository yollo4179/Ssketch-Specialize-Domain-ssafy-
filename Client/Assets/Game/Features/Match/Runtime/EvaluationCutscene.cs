using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 평가가 끝난 뒤, 카메라가 걸린 그림을 하나씩 천천히 지나며 점수를 보여 줍니다.
/// </summary>
/// <remarks>
/// <para>
/// 예전에는 평가가 끝나도 전시장이 그대로 서 있을 뿐이라 <b>점수가 공개되는 순간이
/// 화면에서 드러나지 않았습니다</b>. 결과 페이즈를 이 컷신으로 채웁니다.
/// </para>
/// <para>
/// <b>카메라를 따로 세웁니다.</b> 플레이어 카메라를 빼앗아 움직이면 끝나고 되돌릴 때
/// 추적 대상·각도·커서 잠금을 전부 복구해야 하고, 하나라도 빠뜨리면 조작이 이상해집니다.
/// 깊이가 더 높은 카메라를 새로 띄워 그 위에 그리고, 끝나면 지웁니다 — 원래 카메라는
/// 건드리지 않았으므로 복구할 것이 없습니다.
/// </para>
/// <para>
/// 마지막 그림으로 넘기면 직접 닫을 수 있습니다. 서버가 다음 페이즈를 알리면
/// <see cref="MorningReviewStage.Close"/>가 남아 있는 컷신과 패널을 정리합니다.
/// </para>
/// <para>
/// 2301에 포함된 평균 점수와 한줄평을 함께 보여 줍니다. 한줄평이 없는 작품은 점수만
/// 표시합니다.
/// </para>
/// <para>
/// <b>A/D(또는 ←/→)를 누르면 직접 돌아봅니다.</b> 첫 작품으로 이동한 뒤에는 자동으로
/// 넘기지 않습니다. 한줄평을 읽는 시간을 클라이언트 타이머가 제한하지 않으며, 양 끝에서
/// 더 눌러도 화면은 닫히지 않습니다.
/// </para>
/// <para>
/// 결과 패널이 열린 동안에는 <see cref="PlayerActionGate.IsCutscenePlaying"/>이 켜집니다
/// (<see cref="IsBrowsing"/>). 패널 버튼이나 A/D가 캐릭터 조작으로 함께 처리되면 컷신이
/// 끝났을 때 엉뚱한 자리에 서거나 무기가 발사될 수 있기 때문입니다.
/// </para>
/// </remarks>
[DisallowMultipleComponent]
public sealed class EvaluationCutscene : MonoBehaviour
{
    /// <summary>그림 앞 얼마에서 볼지(m). 액자가 화면을 채우되 잘리지 않는 거리입니다.</summary>
    private const float ViewDistance = 2.4f;

    /// <summary>그림보다 얼마나 위에서 볼지(m). 살짝 위에서 내려다봐야 벽이 덜 보입니다.</summary>
    private const float ViewHeightOffset = 0.15f;

    /// <summary>그림에서 그림으로 옮겨 가는 시간(초).</summary>
    private const float TravelSeconds = 1.1f;

    /// <summary>직접 넘길 때 옮겨 가는 시간(초). 누른 사람은 기다리는 중이 아니라
    /// 찾는 중이라, 자동 진행과 같은 1.1초면 조작이 굼떠 보입니다.</summary>
    private const float ManualTravelSeconds = 0.45f;

#if UNITY_EDITOR
    private const string ResultPanelEditorPath =
        "Assets/Game/UI/Prefabs/UI_EvaluationResultPanel.prefab";
#endif

    private readonly List<ReviewStand> _stands = new List<ReviewStand>();

    private Camera _camera;
    private EvaluationResultPanel _resultPanel;
    private int _roomPlayerCount;
    private int _index = -1;
    private float _elapsed;
    private bool _traveling;
    private Vector3 _fromPosition;
    private Quaternion _fromRotation;
    private bool _manual;

    private static EvaluationCutscene _active;

    /// <summary>
    /// 지금 결과 전시를 보는 중입니까. 조작을 막는 쪽
    /// (<see cref="PlayerActionGate"/>)이 봅니다.
    /// </summary>
    /// <remarks>
    /// <b>깃발을 따로 둡니다.</b> <c>PlayerActionGate.IsCutscenePlaying</c>에 직접 대입하면
    /// 페이즈 전환 컷신이 그 사이에 끝나면서 우리 것까지 내려 버립니다(그 프로퍼티 머리말의
    /// "소유자가 다르면 깃발도 달라야 합니다"). 물어보게 두면 켜고 끄는 시점을 우리만
    /// 압니다.
    /// </remarks>
    public static bool IsBrowsing => _active != null;

    public static bool CanClose =>
        _active != null && _active._resultPanel != null && _active._resultPanel.CanClose;

    /// <summary>평가 결과 패널이 실제로 생성되어 화면에 표시되고 있습니까.</summary>
    public static bool IsResultPanelVisible =>
        _active != null && _active._resultPanel != null &&
        _active._resultPanel.gameObject.activeInHierarchy;

    /// <summary>지금 쓰는 이동 시간입니다. 직접 넘길 때만 짧아집니다.</summary>
    private float CurrentTravelSeconds => _manual ? ManualTravelSeconds : TravelSeconds;

    /// <summary>
    /// 컷신을 시작합니다. 걸린 그림이 없으면 아무것도 하지 않고 스스로 사라집니다.
    /// </summary>
    public event System.Action CloseRequested;

    public static EvaluationCutscene Play(
        IReadOnlyList<ReviewStand> stands,
        int roomPlayerCount,
        ReviewStand startingStand = null)
    {
        if (stands == null || stands.Count == 0) return null;

        var host = new GameObject("EvaluationCutscene");
        var cutscene = host.AddComponent<EvaluationCutscene>();
        cutscene._roomPlayerCount = Mathf.Max(0, roomPlayerCount);

        foreach (ReviewStand stand in stands)
        {
            if (stand != null && stand.Review != null) cutscene._stands.Add(stand);
        }

        if (cutscene._stands.Count == 0)
        {
            Destroy(host);
            return null;
        }

        _active = cutscene;
        cutscene.BeginCamera();
        cutscene.BeginResultPanel();
        int startingIndex = startingStand != null ? cutscene._stands.IndexOf(startingStand) : 0;
        cutscene.StepTo(Mathf.Max(0, startingIndex));
        return cutscene;
    }

    /// <summary>서버가 다음 페이즈를 알렸을 때 결과 화면을 정리합니다.</summary>
    public void Stop()
    {
        if (this != null) Destroy(gameObject);
    }

    /// <summary>
    /// 컷신이 사라지면 조작을 돌려줍니다. 서버 페이즈 전환과 씬 파괴가 모두 여기를
    /// 지나므로, 놓는 자리는 한 곳입니다.
    /// </summary>
    private void OnDestroy()
    {
        if (_active == this) _active = null;

        ReleaseResultPanel();

        PlayerCameraController.SuppressCursorLock = false;
        PlayerCameraController.RestoreGameplayCursor();
    }

    private void BeginResultPanel()
    {
        GameObject prefab = ResolveResultPanelPrefab();
        if (prefab == null)
        {
            LogPrinter.LogError(
                "[EvaluationCutscene] EVALUATION_RESULT_PANEL 프리팹을 찾지 못했습니다.");
            return;
        }

        Transform windowRoot = ResolveWindowRoot();
        GameObject panelObject = Instantiate(
            prefab,
            windowRoot != null ? windowRoot : transform,
            false);
        if (windowRoot != null)
            AttachToWindowRoot(panelObject);

        _resultPanel = panelObject.GetComponent<EvaluationResultPanel>();
        if (_resultPanel == null)
        {
            Destroy(panelObject);
            LogPrinter.LogError(
                $"[EvaluationCutscene] {prefab.name} 프리팹에 " +
                $"{nameof(EvaluationResultPanel)} 컴포넌트가 없습니다.");
            return;
        }

        _resultPanel.PreviousRequested += MoveToPrevious;
        _resultPanel.NextRequested += MoveToNextManually;
        _resultPanel.CloseRequested += RequestClose;

        PlayerCameraController.SuppressCursorLock = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private static GameObject ResolveResultPanelPrefab()
    {
        AppServices services = GameInstance.Current != null
            ? GameInstance.Current.Services
            : null;
        if (services != null &&
            services.Prefabs.TryGetPrefab(ePrefabId.EVALUATION_RESULT_PANEL, out GameObject prefab))
        {
            return prefab;
        }

#if UNITY_EDITOR
        // 독립 프리뷰 씬에는 GameInstance/AppServices가 없으므로 에디터 자산을 직접 읽습니다.
        return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(ResultPanelEditorPath);
#else
        return null;
#endif
    }

    /// <summary>
    /// 평가 결과는 일반 화면과 같은 Window 레이어에서 그립니다. 컷신 호스트는 씬에
    /// 남겨 카메라 수명을 소유하고, 화면만 영속 UIRoot 아래로 보냅니다.
    /// </summary>
    private static Transform ResolveWindowRoot()
    {
        return GameInstance.Current?.Services?.UI?.Root?.WindowRoot;
    }

    /// <summary>
    /// 이 프리팹은 과거에 독립 ScreenSpaceOverlay Canvas로 만들어졌습니다. WindowRoot
    /// 아래에서는 부모 Canvas의 배율과 형제 순서를 따라야 하므로 독립 정렬을 끄고 화면을
    /// 가득 채웁니다. 독립 프리뷰에서는 이 경로를 타지 않아 기존 Canvas를 그대로 씁니다.
    /// </summary>
    private static void AttachToWindowRoot(GameObject panelObject)
    {
        if (panelObject == null) return;

        if (panelObject.transform is RectTransform rect)
        {
            rect.localScale = Vector3.one;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        Canvas canvas = panelObject.GetComponent<Canvas>();
        if (canvas != null)
        {
            canvas.overrideSorting = false;
            canvas.sortingOrder = 0;
        }

        CanvasScaler scaler = panelObject.GetComponent<CanvasScaler>();
        if (scaler != null) scaler.enabled = false;
    }

    private void ReleaseResultPanel()
    {
        EvaluationResultPanel panel = _resultPanel;
        _resultPanel = null;
        if (panel == null) return;

        panel.PreviousRequested -= MoveToPrevious;
        panel.NextRequested -= MoveToNextManually;
        panel.CloseRequested -= RequestClose;
        Destroy(panel.gameObject);
    }

    /// <summary>
    /// 플레이어 카메라를 건드리지 않고 그 위에 그릴 카메라를 띄웁니다.
    /// </summary>
    private void BeginCamera()
    {
        Camera main = Camera.main;

        var host = new GameObject("EvaluationCutsceneCamera");
        host.transform.SetParent(transform, false);
        _camera = host.AddComponent<Camera>();

        if (main != null)
        {
            _camera.clearFlags = main.clearFlags;
            _camera.backgroundColor = main.backgroundColor;
            _camera.cullingMask = main.cullingMask;
            _camera.fieldOfView = main.fieldOfView;
            _camera.nearClipPlane = main.nearClipPlane;
            _camera.farClipPlane = main.farClipPlane;

            // 원래 카메라보다 나중에 그려야 그 위를 덮습니다.
            _camera.depth = main.depth + 1f;
            _fromPosition = main.transform.position;
            _fromRotation = main.transform.rotation;
        }

        _camera.transform.SetPositionAndRotation(_fromPosition, _fromRotation);
    }

    private void Update()
    {
        if (_camera == null || _index < 0 || _index >= _stands.Count) return;

        Keyboard keyboard = Keyboard.current;

        // 한줄평을 크게 보는 중이면 Esc 는 그것부터 닫습니다.
        if (_resultPanel != null && _resultPanel.IsCommentZoomed && keyboard != null &&
            keyboard.escapeKey.wasPressedThisFrame)
        {
            _resultPanel.SetCommentZoom(false);
            return;
        }

        if (_resultPanel != null && _resultPanel.CanClose && keyboard != null &&
            keyboard.escapeKey.wasPressedThisFrame)
        {
            RequestClose();
            return;
        }

        // 넘겼으면 이 프레임은 여기서 끝냅니다 — 바로 아래에서 시간을 더하면 새 이동이
        // 한 프레임 앞선 자리에서 시작합니다.
        if (ReadManualStep()) return;

        ReadCommentStep();

        if (_traveling)
        {
            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / CurrentTravelSeconds);

            // 등속으로 밀면 멈추는 순간이 뚝 끊깁니다. 양끝을 부드럽게 합니다.
            float eased = Mathf.SmoothStep(0f, 1f, t);
            Frame(_index, out Vector3 to, out Quaternion look);
            _camera.transform.SetPositionAndRotation(
                Vector3.Lerp(_fromPosition, to, eased),
                Quaternion.Slerp(_fromRotation, look, eased));

            if (t < 1f) return;

            _traveling = false;
            _elapsed = 0f;
            RefreshResultPanel();
            return;
        }

        // 첫 작품에 도착한 뒤에는 서버가 다음 페이즈를 알리거나 사용자가 작품을
        // 직접 넘길 때까지 그대로 유지합니다.
    }

    /// <summary>
    /// A/D(또는 ←/→)로 앞뒤 그림으로 옮깁니다. 옮겼으면 true 입니다.
    /// </summary>
    /// <remarks>
    /// 양 끝에서 더 눌러 제자리여도 <see cref="_manual"/>은 켭니다 — 누른 사람은 이미
    /// 자동 진행을 놓겠다고 말한 것입니다.
    /// </remarks>
    private bool ReadManualStep()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return false;

        int step = 0;
        if (keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame)
            step = 1;
        else if (keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame)
            step = -1;

        if (step == 0) return false;

        _manual = true;

        // 다른 그림으로 넘어가면 크게 보던 한줄평은 바로 닫습니다(카메라 이동을 기다리지 않음).
        _resultPanel?.SetCommentZoom(false);

        int next = Mathf.Clamp(_index + step, 0, _stands.Count - 1);
        if (next == _index) return false;

        StepTo(next);
        return true;
    }

    /// <summary>
    /// W/S(또는 ↑/↓)로 한줄평을 골라 펼쳐 봅니다. 그림을 넘기는 A/D 와 따로 갑니다.
    /// </summary>
    private void ReadCommentStep()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || _resultPanel == null) return;

        bool down = keyboard.sKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame;
        bool up = keyboard.wKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame;
        // 크게 보기는 Space 만 씁니다. Enter 는 UI 의 제출 키라, 결과 창 버튼에 포커스가 있으면
        // 크게 보기와 버튼(닫기 등)이 한 번에 눌립니다.
        bool zoom = keyboard.spaceKey.wasPressedThisFrame;
        if (!down && !up && !zoom) return;

        // 한줄평을 다루는 동안에는 UI 포커스를 풉니다. 방향키·Space 가 포커스 받은 버튼으로도
        // 가면 한 번 눌러 두 가지가 일어납니다.
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);

        if (down)
            _resultPanel.MoveCommentSelection(1);
        else if (up)
            _resultPanel.MoveCommentSelection(-1);
        else
            _resultPanel.ToggleCommentZoom();
    }

    /// <summary>지금 카메라가 있는 자리에서 그 그림으로 옮겨 갑니다.</summary>
    private void StepTo(int index)
    {
        if (_camera != null)
        {
            // 이동 중에 또 눌렀을 수 있습니다. 목표가 아니라 지금 보이는 자리에서
            // 출발해야 화면이 뒤로 튀지 않습니다.
            _fromPosition = _camera.transform.position;
            _fromRotation = _camera.transform.rotation;
        }

        _index = index;
        _elapsed = 0f;
        _traveling = true;
        RefreshResultPanel();
    }

    private void MoveToPrevious()
    {
        _manual = true;
        if (_index > 0) StepTo(_index - 1);
    }

    private void MoveToNextManually()
    {
        _manual = true;
        if (_index + 1 < _stands.Count) StepTo(_index + 1);
    }

    private void RequestClose()
    {
        if (_index != _stands.Count - 1 || _resultPanel == null || !_resultPanel.CanClose)
            return;

        if (CloseRequested != null) CloseRequested.Invoke();
        else Stop();
    }

    /// <summary>다음 그림으로 넘어갑니다. 마지막에서는 닫지 않고 그대로 머뭅니다.</summary>
    private void MoveToNext()
    {
        if (_camera != null)
        {
            _fromPosition = _camera.transform.position;
            _fromRotation = _camera.transform.rotation;
        }

        _index++;
        if (_index >= _stands.Count)
        {
            _index = _stands.Count - 1;
            return;
        }

        _elapsed = 0f;
        _traveling = true;
        RefreshResultPanel();
    }

    private void RefreshResultPanel()
    {
        if (_resultPanel == null || _index < 0 || _index >= _stands.Count) return;
        _resultPanel.ShowResult(
            _stands[_index],
            _index,
            _stands.Count,
            _roomPlayerCount);
    }

    /// <summary>그림 하나를 정면에서 보는 카메라 자리와 각도입니다.</summary>
    private void Frame(int index, out Vector3 position, out Quaternion rotation)
    {
        Transform stand = _stands[index].transform;

        // 걸이의 정면(forward)이 관객 쪽입니다. 그 앞으로 물러나 그림을 마주 봅니다.
        position = stand.position + stand.forward * ViewDistance + Vector3.up * ViewHeightOffset;
        rotation = Quaternion.LookRotation(-stand.forward, Vector3.up);
    }

}
