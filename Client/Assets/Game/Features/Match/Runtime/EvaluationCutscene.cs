using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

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
/// <b>페이즈가 먼저 끝나면 잘립니다.</b> 결과 페이즈의 길이를 정하는 쪽은 호스트이고
/// 지금은 5초로 박혀 있어, 그림 넷을 다 지나기 전에 다음 페이즈가 올 수 있습니다.
/// 클라이언트가 늘릴 수 없으므로 잘리는 것 자체는 받아들이되, <b>몇 장을 못 보고
/// 잘렸는지 로그로 남깁니다</b> — 나중에 페이즈 길이를 정할 때 "몇 초가 필요한가"를
/// 실측으로 답하기 위해서입니다.
/// </para>
/// <para>
/// 2301에 포함된 평균 점수와 한줄평을 함께 보여 줍니다. 한줄평이 없는 작품은 점수만
/// 표시합니다.
/// </para>
/// <para>
/// <b>A/D(또는 ←/→)를 누르면 직접 돌아봅니다.</b> 자동 진행은 그대로 기본값이고, 키를
/// 한 번 누른 사람만 수동으로 넘어갑니다 — 남의 그림을 다시 보거나 한줄평을 끝까지 읽고
/// 싶은데 한 장에 머무는 시간이 정해져 있어 카메라가 먼저 떠나 버리기 때문입니다.
/// 한 번 잡으면 컷신이 끝날 때까지 수동으로 남습니다. 자동으로 되돌리면 "보던 그림에서
/// 카메라가 저절로 떠나는" 일이 다시 생겨 잡은 이유가 사라집니다. 양 끝에서 더 누르면
/// 멈출 뿐 컷신을 끝내지 않습니다 — 마지막 장에서 D 를 누르다 화면이 꺼지면 사고로
/// 보입니다.
/// </para>
/// <para>
/// 수동으로 잡은 동안에는 <see cref="PlayerActionGate.IsCutscenePlaying"/>이 켜집니다
/// (<see cref="IsBrowsing"/>). A/D 가 그림을 넘기면서 캐릭터를 함께 좌우로 걷게 하면
/// 컷신이 끝났을 때 엉뚱한 자리에 서 있습니다. 자동 진행만 보는 사람의 조작은
/// 건드리지 않습니다 — 지금까지와 같습니다.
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

    /// <summary>한 그림 앞에 머무는 시간(초).</summary>
    private const float HoldSeconds = 1.9f;

    private readonly List<ReviewStand> _stands = new List<ReviewStand>();

    private Camera _camera;
    private int _index = -1;
    private float _elapsed;
    private bool _traveling;
    private Vector3 _fromPosition;
    private Quaternion _fromRotation;
    private bool _manual;

    private static EvaluationCutscene _active;

    /// <summary>
    /// 지금 누군가 A/D 로 전시를 직접 돌아보는 중입니까. 조작을 막는 쪽
    /// (<see cref="PlayerActionGate"/>)이 봅니다.
    /// </summary>
    /// <remarks>
    /// <b>깃발을 따로 둡니다.</b> <c>PlayerActionGate.IsCutscenePlaying</c>에 직접 대입하면
    /// 페이즈 전환 컷신이 그 사이에 끝나면서 우리 것까지 내려 버립니다(그 프로퍼티 머리말의
    /// "소유자가 다르면 깃발도 달라야 합니다"). 물어보게 두면 켜고 끄는 시점을 우리만
    /// 압니다.
    /// </remarks>
    public static bool IsBrowsing => _active != null && _active._manual;

    /// <summary>지금 쓰는 이동 시간입니다. 직접 넘길 때만 짧아집니다.</summary>
    private float CurrentTravelSeconds => _manual ? ManualTravelSeconds : TravelSeconds;

    /// <summary>
    /// 컷신을 시작합니다. 걸린 그림이 없으면 아무것도 하지 않고 스스로 사라집니다.
    /// </summary>
    public static EvaluationCutscene Play(IReadOnlyList<ReviewStand> stands)
    {
        if (stands == null || stands.Count == 0) return null;

        var host = new GameObject("EvaluationCutscene");
        var cutscene = host.AddComponent<EvaluationCutscene>();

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
        cutscene.MoveToNext();
        return cutscene;
    }

    /// <summary>
    /// 컷신을 끊습니다. 다 보지 못하고 끊겼으면 남은 장수를 남깁니다.
    /// </summary>
    public void Stop()
    {
        // 직접 돌아보던 중이면 남은 장수는 "못 보고 잘린 양"이 아닙니다 — 보고 싶은
        // 것만 골라 본 것이라, 페이즈 길이의 실측으로 쓸 수 없습니다.
        int remaining = _manual ? 0 : Mathf.Max(0, _stands.Count - (_index + 1));
        if (remaining > 0)
        {
            LogPrinter.LogWarning(
                $"[EvaluationCutscene] 그림 {remaining}장을 못 보고 잘렸습니다 "
                + $"({_index + 1}/{_stands.Count}). 결과 페이즈가 컷신보다 짧습니다 — "
                + $"한 장에 {TravelSeconds + HoldSeconds:0.0}초가 드니 "
                + $"{_stands.Count * (TravelSeconds + HoldSeconds):0.0}초쯤 필요합니다.");
        }

        if (this != null) Destroy(gameObject);
    }

    /// <summary>
    /// 컷신이 사라지면 조작을 돌려줍니다. 스스로 끝나는 길
    /// (<see cref="MoveToNext"/>의 <c>Destroy</c>)과 잘리는 길(<see cref="Stop"/>)이
    /// 둘 다 여기를 지나므로, 놓는 자리는 한 곳입니다.
    /// </summary>
    private void OnDestroy()
    {
        if (_active == this) _active = null;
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

        // 넘겼으면 이 프레임은 여기서 끝냅니다 — 바로 아래에서 시간을 더하면 새 이동이
        // 한 프레임 앞선 자리에서 시작합니다.
        if (ReadManualStep()) return;

        _elapsed += Time.deltaTime;

        if (_traveling)
        {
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
            return;
        }

        // 직접 잡은 뒤에는 저절로 넘어가지 않습니다. 다음 그림은 누르는 사람이 정합니다.
        if (_manual) return;

        if (_elapsed < HoldSeconds) return;

        MoveToNext();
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

        int next = Mathf.Clamp(_index + step, 0, _stands.Count - 1);
        if (next == _index) return false;

        StepTo(next);
        return true;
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
    }

    /// <summary>다음 그림으로 넘어갑니다. 마지막이면 컷신을 끝냅니다.</summary>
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
            // 다 보여 줬습니다. 여기서 끝내는 것은 정상이라 경고를 남기지 않습니다.
            _index = _stands.Count - 1;
            Destroy(gameObject);
            return;
        }

        _elapsed = 0f;
        _traveling = true;
    }

    /// <summary>그림 하나를 정면에서 보는 카메라 자리와 각도입니다.</summary>
    private void Frame(int index, out Vector3 position, out Quaternion rotation)
    {
        Transform stand = _stands[index].transform;

        // 걸이의 정면(forward)이 관객 쪽입니다. 그 앞으로 물러나 그림을 마주 봅니다.
        position = stand.position + stand.forward * ViewDistance + Vector3.up * ViewHeightOffset;
        rotation = Quaternion.LookRotation(-stand.forward, Vector3.up);
    }

    private GUIStyle _title;
    private GUIStyle _line;
    private GUIStyle _comments;
    private GUIStyle _hint;

    private void OnGUI()
    {
        if (_index < 0 || _index >= _stands.Count) return;

        EnsureStyles();

        ReviewStand stand = _stands[_index];
        PaintingReview review = stand != null ? stand.Review : null;
        if (review == null) return;

        GUI.Label(
            new Rect(0f, Screen.height * 0.25f, Screen.width, 40f),
            stand.SlotLabel, _title);

        GUI.Label(
            new Rect(0f, Screen.height * 0.72f, Screen.width, 30f),
            ScoreLine(review), _line);

        string comments = CommentLines(review);
        if (!string.IsNullOrEmpty(comments))
        {
            GUI.Label(
                new Rect(Screen.width * 0.15f, Screen.height * 0.77f,
                    Screen.width * 0.7f, Screen.height * 0.2f),
                comments, _comments);
        }

        // 안내를 띄우지 않으면 아무도 A/D 를 눌러 볼 이유가 없어, 기능이 없는 것과
        // 같습니다. 잡은 뒤에는 몇 번째 그림인지로 바꿉니다 — 자동 진행이 멈춘 것이
        // 고장이 아니라는 표시이기도 합니다.
        GUI.Label(
            new Rect(0f, Screen.height - 48f, Screen.width, 28f),
            _manual
                ? $"< A      {_index + 1} / {_stands.Count}      D >"
                : "A / D — 그림 사이를 직접 돌아볼 수 있습니다",
            _hint);
    }

    /// <summary>
    /// 점수 한 줄입니다. 호스트가 확정하기 전에는 그 사실을 그대로 보여 줍니다 —
    /// 0점으로 그리면 <b>아무도 안 준 것</b>과 구분되지 않습니다.
    /// </summary>
    private static string ScoreLine(PaintingReview review)
    {
        if (!review.HasConfirmedScore) return "집계 중...";

        return $"{review.RoundScore}점";
    }

    private static string CommentLines(PaintingReview review)
    {
        if (!review.HasConfirmedScore || review.ConfirmedComments == null ||
            review.ConfirmedComments.Count == 0)
            return string.Empty;

        var lines = new System.Text.StringBuilder();
        for (int i = 0; i < review.ConfirmedComments.Count; i++)
        {
            string comment = review.ConfirmedComments[i];
            if (string.IsNullOrWhiteSpace(comment)) continue;
            if (lines.Length > 0) lines.Append('\n');
            lines.Append("“").Append(comment).Append("”");
        }
        return lines.ToString();
    }

    private void EnsureStyles()
    {
        if (_title != null) return;

        _title = new GUIStyle(GUI.skin.label)
        {
            fontSize = 30,
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold,
        };
        _title.normal.textColor = new Color(1f, 0.88f, 0.45f);

        _line = new GUIStyle(GUI.skin.label)
        {
            fontSize = 22,
            alignment = TextAnchor.MiddleCenter,
        };
        _line.normal.textColor = Color.white;

        _comments = new GUIStyle(GUI.skin.label)
        {
            fontSize = 17,
            alignment = TextAnchor.UpperCenter,
            wordWrap = true,
        };
        _comments.normal.textColor = new Color(0.9f, 0.9f, 0.9f);

        _hint = new GUIStyle(GUI.skin.label)
        {
            fontSize = 16,
            alignment = TextAnchor.MiddleCenter,
        };
        _hint.normal.textColor = new Color(0.85f, 0.85f, 0.8f, 0.85f);
    }
}
