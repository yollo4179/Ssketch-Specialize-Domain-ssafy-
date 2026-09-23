using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 그림 스테이션 하나만 띄워 놓고 바로 그려볼 수 있게 하는 개발용 씬 부트스트랩입니다.
///
/// 정식 흐름(StartScene → Lobby → WaitingRoom → InGame)은 ProjectConfig와 네트워크가
/// 있어야 돌기 때문에, 이젤 룩이나 그리기 감각만 확인하려 할 때 쓰기엔 무겁습니다.
/// 이 스크립트는 <c>DrawingSliceBootstrap</c>이 해주던 것 중 딱 두 가지만 대신합니다.
/// - <see cref="CanvasPainter.Configure"/>에 설정을 넘겨 그리기 면을 만들게 하는 것
/// - 이젤 주인을 정하는 것(주인이 아니면 모든 붓질이 사보타주로 기록되어 Undo가 안 됩니다)
///
/// 붓질 자체는 공통 편집 세션(<see cref="CanvasPainter.BeginEditing"/>)으로 켜고 시작합니다 —
/// 이 씬에는 이젤에 다가가 상호작용할 플레이어가 없기 때문입니다.
/// </summary>
public sealed class DrawingSandboxBootstrap : MonoBehaviour
{
    [SerializeField] private DrawingConfig _config;
    [SerializeField] private PaintingEasel _easel;

    [Header("AI 판정 (G 키)")]
    [Tooltip("그린 그림을 판정기에 보내 점수를 받아 보는 개발용 도구를 함께 붙입니다. " +
             "켜면 G 키가 외부 판정기를 호출합니다(크레딧을 씁니다). " +
             "기본은 꺼짐 — 판정기를 띄워 둔 사람만 켭니다.")]
    [SerializeField] private bool _attachEvaluationProbe;

    [Tooltip("판정에 쓸 주제를 뽑을 단어 목록입니다. 비워 두면 프로브의 기본 문장을 씁니다.")]
    [SerializeField] private PromptConfig _promptConfig;

    /// <summary>완성한 그림을 옆으로 치워 세울 자리입니다. 새 빈 캔버스와 나란히 보입니다.</summary>
    [SerializeField] private Vector3 _finishedPaintingSpot = new Vector3(1.6f, 1.4f, 0.1f);

    private CanvasPainter _painter;
    private int _finishedCount;

    private void Start()
    {
        // 자유 커서로 조준합니다(CanvasPainter는 Camera.main + 마우스 위치를 씁니다).
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (_easel == null)
        {
            _easel = FindAnyObjectByType<PaintingEasel>();
        }

        if (_easel == null)
        {
            LogPrinter.LogError("[DrawingSandbox] 씬에 PaintingEasel이 없습니다.");
            enabled = false;
            return;
        }

        _easel.Configure(MatchIdentity.LocalLabel, isOwnedByPlayer: true);

        _painter = _easel.GetComponent<CanvasPainter>();
        _painter.Configure(_config);

        // 이 씬에는 이젤에 접근해 Interact를 걸어 줄 플레이어가 없으므로 직접 켭니다.
        if (!_painter.BeginEditing())
        {
            LogPrinter.LogError("[DrawingSandbox] 그림 편집 세션을 시작할 수 없습니다.");
            enabled = false;
            return;
        }

        if (_attachEvaluationProbe)
        {
            // 씬에 오브젝트를 새로 넣지 않고 이 오브젝트에 붙입니다 — 샌드박스 씬
            // 파일을 고치지 않기 위해서입니다(여러 세션이 같은 저장소를 씁니다).
            ArtworkEvaluationProbe probe = gameObject.GetComponent<ArtworkEvaluationProbe>()
                ?? gameObject.AddComponent<ArtworkEvaluationProbe>();
            probe.Attach(_easel, _promptConfig);
        }
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        // F: 지금 그린 것을 그림으로 떼어내고 이젤에 새 빈 캔버스를 세웁니다.
        if (keyboard.fKey.wasPressedThisFrame)
        {
            FinishAndDisplay();
        }
    }

    private void FinishAndDisplay()
    {
        _painter.EndEditing();
        Painting painting = _painter.FinishPainting(MatchIdentity.LocalLabel);
        if (painting == null)
        {
            LogPrinter.LogWarning("[DrawingSandbox] 떼어낼 캔버스가 없습니다.");
            _painter.BeginEditing();
            return;
        }

        // 완성작을 옆으로 옮겨 세웁니다. 여러 장 만들면 옆으로 나란히 늘어놓습니다.
        painting.transform.position =
            _finishedPaintingSpot + new Vector3(_finishedCount * 1.1f, 0f, 0f);
        painting.transform.rotation = Quaternion.identity;
        _finishedCount++;

        _painter.PrepareBlankCanvas();
        if (!_painter.BeginEditing())
        {
            LogPrinter.LogError("[DrawingSandbox] 새 캔버스 편집 세션을 시작할 수 없습니다.");
            enabled = false;
        }
    }

    private void OnGUI()
    {
        if (UIFonts.Legacy != null) GUI.skin.font = UIFonts.Legacy;
        const string help =
            "좌클릭 드래그: 그리기   |   1~8: 색   |   B: 붓 바꾸기(일반/스프레이/스테디펜)\n" +
            "X: 지우개   |   Ctrl+Z: 내 붓질 되돌리기   |   휠: 굵기\n" +
            "F: 그림 완성 → 옆에 세우고 이젤에 새 빈 캔버스";

        var style = new GUIStyle(GUI.skin.box)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 13,
            wordWrap = true,
        };

        // 캔버스는 화면 가운데를 차지하므로 안내는 위쪽에 둡니다 — 아래에 두면 캔버스
        // 왼쪽 아래를 가려서 그 자리에 그린 게 안 보입니다(입력은 통과하지만 헷갈립니다).
        GUI.Box(new Rect(16f, 16f, 560f, 80f), help, style);
    }
}
