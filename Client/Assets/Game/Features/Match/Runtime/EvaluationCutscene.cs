using System.Collections.Generic;
using UnityEngine;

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

    /// <summary>한 그림 앞에 머무는 시간(초).</summary>
    private const float HoldSeconds = 1.9f;

    private readonly List<ReviewStand> _stands = new List<ReviewStand>();

    private Camera _camera;
    private int _index = -1;
    private float _elapsed;
    private bool _traveling;
    private Vector3 _fromPosition;
    private Quaternion _fromRotation;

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

        cutscene.BeginCamera();
        cutscene.MoveToNext();
        return cutscene;
    }

    /// <summary>
    /// 컷신을 끊습니다. 다 보지 못하고 끊겼으면 남은 장수를 남깁니다.
    /// </summary>
    public void Stop()
    {
        int remaining = Mathf.Max(0, _stands.Count - (_index + 1));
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

        _elapsed += Time.deltaTime;

        if (_traveling)
        {
            float t = Mathf.Clamp01(_elapsed / TravelSeconds);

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

        if (_elapsed < HoldSeconds) return;

        MoveToNext();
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

    private void OnGUI()
    {
        if (_index < 0 || _index >= _stands.Count) return;

        EnsureStyles();

        ReviewStand stand = _stands[_index];
        PaintingReview review = stand != null ? stand.Review : null;
        if (review == null) return;

        GUI.Label(
            new Rect(0f, Screen.height * 0.06f, Screen.width, 40f),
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
    }
}
