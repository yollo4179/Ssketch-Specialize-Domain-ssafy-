using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 샌드박스에서 <b>직접 그린 그림</b>을 판정기에 보내 점수를 받아 보는 개발용 도구입니다.
/// <c>G</c> 키를 누르면 지금 캔버스를 그대로 보냅니다.
///
/// 이것이 필요한 이유는 지금까지의 측정(<c>AiService/eval/</c>)이 전부 <b>코드로 그린
/// 낙서</b>였기 때문입니다. 사람이 마우스로 그린 그림은 선이 떨리고 비율이 무너지고 색이
/// 섞여서 판정이 더 어렵습니다. 그 차이를 확인하지 않고 점수 기준을 확정하면, 실제
/// 플레이에서 전혀 다른 점수가 나옵니다.
///
/// 판정한 그림은 <c>AiService/eval/samples/</c>에 주제·점수를 파일 이름에 담아 저장합니다.
/// 쓸 만한 것을 골라 측정 케이스로 승격시키면 됩니다.
///
/// <see cref="OnGUI"/>를 쓰는 것은 의도한 것입니다 — 규칙대로 디버그 오버레이는 프로토타입
/// UI로 취급하며, 이 도구는 최종 화면 계층이 아닙니다.
/// </summary>
public sealed class ArtworkEvaluationProbe : MonoBehaviour
{
    [Header("판정 서버")]
    [Tooltip("설정 에셋을 넣으면 주소·제한 시간·해상도를 거기서 가져옵니다. " +
             "비워 두면 아래 기본값을 씁니다.")]
    [SerializeField] private ArtworkEvaluationConfig _config;

    [SerializeField] private string _fallbackBaseUrl = "http://127.0.0.1:8765";

    [Header("주제")]
    [Tooltip("비워 두면 PromptConfig에서 뽑습니다. 없으면 아래 문장을 씁니다.")]
    [SerializeField] private PromptConfig _promptConfig;

    [SerializeField] private string _promptText = "새콤한 고양이";

    [Header("표본 저장")]
    [Tooltip("판정한 그림을 AiService/eval/samples/에 남깁니다. " +
             "실제 손그림으로 측정 케이스를 늘리는 데 씁니다.")]
    [SerializeField] private bool _saveSamples = true;

    private PaintingEasel _easel;
    private BackendApiClient _client;
    private IArtworkEvaluationService _service;
    private CancellationTokenSource _cancellation;

    private Task<ArtworkVerdict> _pending;
    private ArtworkVerdict _lastVerdict;
    private string _status = "G: 지금 캔버스를 판정";
    private string _lastSamplePath = string.Empty;
    private int _judgeCount;

    /// <summary>부트스트랩이 이젤을 정해 줍니다. 씬 파일을 고치지 않고 붙일 수 있도록
    /// 직렬화 참조 대신 메서드로 받습니다.</summary>
    public void Attach(PaintingEasel easel, PromptConfig promptConfig = null)
    {
        _easel = easel;
        if (promptConfig != null)
        {
            _promptConfig = promptConfig;
        }
    }

    private void Start()
    {
        if (_easel == null)
        {
            _easel = FindAnyObjectByType<PaintingEasel>();
        }

        if (_promptConfig != null)
        {
            var prompt = new RoundPrompt(_promptConfig);
            prompt.Roll();
            if (prompt.Text != RoundPrompt.MissingPoolText)
            {
                _promptText = prompt.Text;
            }
        }

        TimeSpan timeout = _config != null ? _config.RequestTimeout : TimeSpan.FromSeconds(15);
        _client = new BackendApiClient(timeout);
        _cancellation = new CancellationTokenSource();

        bool useRemote = _config == null || _config.UseRemoteEvaluation;
        _service = useRemote
            ? (IArtworkEvaluationService)new BackendArtworkEvaluationService(_client, BaseUrl)
            : new CoverageArtworkEvaluationService();

        _status = useRemote
            ? $"G: 판정 · 서버 {BaseUrl}"
            : "G: 판정 · 설정이 원격을 끔 → 대체 채점(칠한 넓이)";
    }

    private string BaseUrl => _config != null ? _config.BaseUrl : _fallbackBaseUrl;

    private void OnDestroy()
    {
        _cancellation?.Cancel();
        _cancellation?.Dispose();
        _client?.Dispose();
    }

    private void Update()
    {
        // 끝난 판정을 거둬 갑니다. Task를 await하지 않고 여기서 확인하는 이유는,
        // async void가 예외를 삼켜 버리고 이 오브젝트가 사라진 뒤에도 계속 돌기
        // 때문입니다. Update에서 보면 수명이 이 컴포넌트에 묶입니다.
        if (_pending != null && _pending.IsCompleted)
        {
            if (_pending.IsFaulted)
            {
                _status = "판정 실패 (예외): " + _pending.Exception?.GetBaseException().Message;
                _lastVerdict = null;
            }
            else if (!_pending.IsCanceled)
            {
                _lastVerdict = _pending.Result;
                _status = _lastVerdict.IsSuccess
                    ? $"판정 {_judgeCount}회"
                    : "판정 실패: " + _lastVerdict.FailureReason;

                if (_saveSamples && _lastVerdict.IsSuccess)
                {
                    SaveSample(_lastPng, _promptText, _lastVerdict.Score);
                }
            }

            _pending = null;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        if (keyboard.gKey.wasPressedThisFrame)
        {
            RequestJudge();
        }

        // 요청한 프레임에 바로 보내지 않고 한 프레임 미룹니다. PaintingSurface는
        // 바뀐 픽셀을 LateUpdate에서 텍스처로 올리므로(PaintingSurface.cs LateUpdate),
        // 붓질과 같은 프레임에 인코딩하면 **직전 붓질이 빠진 그림**이 전송됩니다.
        // 실제로 이 경로에서 백지가 전송돼 0점이 나온 적이 있습니다(2026-09-18).
        if (_judgeQueuedFrame > 0 && Time.frameCount > _judgeQueuedFrame)
        {
            _judgeQueuedFrame = 0;
            SendJudge();
        }

        // R: 주제만 새로 뽑습니다. 같은 그림에 주제를 바꿔 넣어 점수가 움직이는지
        // 보는 것이 형용사 확인의 기본 동작입니다.
        if (keyboard.rKey.wasPressedThisFrame && _promptConfig != null)
        {
            var prompt = new RoundPrompt(_promptConfig);
            prompt.Roll();
            _promptText = prompt.Text;
        }
    }

    private byte[] _lastPng;
    private int _judgeQueuedFrame;

    /// <summary>판정을 예약합니다. 실제 전송은 다음 프레임의 <see cref="SendJudge"/>가
    /// 합니다 — 이유는 <see cref="Update"/>의 주석에 있습니다.</summary>
    private void RequestJudge()
    {
        if (_pending != null)
        {
            _status = "이미 판정 중입니다";
            return;
        }

        _judgeQueuedFrame = Time.frameCount;
        _status = "판정 준비 중…";
    }

    private void SendJudge()
    {
        if (_pending != null)
        {
            _status = "이미 판정 중입니다";
            return;
        }

        PaintingSurface surface = FindSurface();
        if (surface == null || surface.Texture == null)
        {
            _status = "캔버스를 찾지 못했습니다";
            return;
        }

        int maximumSize = _config != null ? _config.MaximumImageSize : ArtworkPngEncoder.DefaultMaximumSize;

        // 인코딩은 메인 스레드에서 끝냅니다 — 텍스처 읽기는 여기서만 됩니다.
        _lastPng = ArtworkPngEncoder.Encode(surface.Texture, maximumSize);
        if (_lastPng == null)
        {
            _status = "캔버스를 PNG로 만들 수 없습니다";
            return;
        }

        _judgeCount++;
        _lastVerdict = null;
        _status = $"판정 중… ({_lastPng.Length / 1024f:0.0}KB 전송)";

        var request = new ArtworkEvaluationRequest(_promptText, _lastPng, (ulong)_judgeCount, 1);
        _pending = _service.EvaluateAsync(request, _cancellation.Token);
    }

    /// <summary>지금 이젤에 올라 있는 캔버스를 찾습니다. <c>F</c>로 그림을 떼어내면
    /// 캔버스가 새로 만들어지므로 매번 다시 찾습니다.</summary>
    private PaintingSurface FindSurface()
    {
        if (_easel != null)
        {
            PaintingSurface own = _easel.GetComponentInChildren<PaintingSurface>(true);
            if (own != null)
            {
                return own;
            }
        }

        return FindAnyObjectByType<PaintingSurface>();
    }

    /// <summary>판정한 그림을 저장소의 <c>AiService/eval/samples/</c>에 남깁니다.
    /// 파일 이름에 주제와 점수가 들어가므로, 나중에 측정 케이스로 옮길 때 기대 점수를
    /// 다시 매기지 않아도 됩니다.</summary>
    private void SaveSample(byte[] png, string promptText, int score)
    {
        if (png == null)
        {
            return;
        }

        try
        {
            // Application.dataPath = <저장소>/Client/Assets
            DirectoryInfo assets = new DirectoryInfo(Application.dataPath);
            string repositoryRoot = assets.Parent?.Parent?.FullName;
            if (string.IsNullOrEmpty(repositoryRoot))
            {
                return;
            }

            string directory = Path.Combine(repositoryRoot, "AiService", "eval", "samples");
            Directory.CreateDirectory(directory);

            string safePrompt = promptText.Replace(' ', '_');
            foreach (char invalid in Path.GetInvalidFileNameChars())
            {
                safePrompt = safePrompt.Replace(invalid, '_');
            }

            string fileName = $"{DateTime.Now:yyyyMMdd-HHmmss}_{safePrompt}_{score}점.png";
            string path = Path.Combine(directory, fileName);
            File.WriteAllBytes(path, png);
            _lastSamplePath = path;
        }
        catch (Exception error)
        {
            // 표본 저장은 부수 기능입니다. 실패해도 판정을 방해하지 않습니다.
            _lastSamplePath = "저장 실패: " + error.Message;
        }
    }

    private void OnGUI()
    {
        if (UIFonts.Legacy != null) GUI.skin.font = UIFonts.Legacy;
        var style = new GUIStyle(GUI.skin.box)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 13,
            wordWrap = true,
            padding = new RectOffset(10, 10, 8, 8),
        };

        float width = 380f;
        var area = new Rect(Screen.width - width - 16f, 16f, width, 250f);
        GUI.Box(area, GUIContent.none, style);

        GUILayout.BeginArea(new Rect(area.x + 10f, area.y + 8f, area.width - 20f, area.height - 16f));

        GUILayout.Label("<b>AI 판정</b>  ·  G: 판정   R: 주제 다시 뽑기",
            new GUIStyle(GUI.skin.label) { richText = true, fontSize = 13 });

        GUILayout.Space(4f);
        GUILayout.Label("주제");
        _promptText = GUILayout.TextField(_promptText);

        GUILayout.Space(4f);
        GUILayout.Label(_status, new GUIStyle(GUI.skin.label) { wordWrap = true });

        if (_lastVerdict != null && _lastVerdict.IsSuccess)
        {
            GUILayout.Space(2f);
            GUILayout.Label($"<b>{_lastVerdict.Score} / {EvaluationProtocol.MaximumScore}</b>"
                    + $"   {(_lastVerdict.Matched ? "주제 일치" : "주제 불일치")}"
                    + $"   [{_lastVerdict.Source}] {_lastVerdict.ElapsedMilliseconds}ms",
                new GUIStyle(GUI.skin.label) { richText = true, fontSize = 15 });

            if (!string.IsNullOrEmpty(_lastVerdict.Seen))
            {
                GUILayout.Label("본 것: " + _lastVerdict.Seen,
                    new GUIStyle(GUI.skin.label) { wordWrap = true });
            }

            GUILayout.Label("한 줄 평: " + _lastVerdict.Comment,
                new GUIStyle(GUI.skin.label) { wordWrap = true });
        }

        if (!string.IsNullOrEmpty(_lastSamplePath))
        {
            GUILayout.Space(2f);
            GUILayout.Label("표본: " + Path.GetFileName(_lastSamplePath),
                new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true });
        }

        GUILayout.EndArea();
    }
}
