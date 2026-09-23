#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// 호스트 권위 이동·공격을 <b>인게임에서 바로</b> 시험하는 개발 전용 도구입니다.
/// </summary>
/// <remarks>
/// C++ 서버와 Unity 호스트가 올라오기 전에도 실제 소켓으로 관통 검증할 수 있게 합니다.
/// 켜면 <see cref="HostAuthorityLoopbackHost"/>를 띄우고 클라이언트를 거기에 붙입니다.
/// 그 뒤로는 평소처럼 조작하면 되고, 화면에 뜨는 수치가 wire가 도는 증거입니다.
///
/// <b>로비도 방도 거치지 않습니다.</b> 호스트 권위 경로는 2502 권위 구성만 있으면
/// 성립하도록 만들어져 있어서, 로그인·방 흐름과 독립적으로 시험할 수 있습니다. 그
/// 독립성 자체가 검증 대상이기도 합니다 — 서버가 붙었을 때 방 흐름이 바뀌어도 이동
/// 계층은 그대로여야 합니다.
///
/// 2인 이상을 보려면 이 러너를 켠 창을 하나 띄우고(호스트 포함), 두 번째 창은
/// <see cref="_startLoopbackHost"/>를 끈 채로 띄우면 같은 루프백에 붙습니다.
///
/// 씬에 직렬화해 두지 마십시오. 릴리스 빌드에서는 컴파일되지 않아 "Missing script"가
/// 됩니다. <see cref="Bootstrap"/>이 실행 시점에 스스로 붙습니다.
/// </remarks>
[DisallowMultipleComponent]
public sealed class HostAuthorityPlaytestRunner : MonoBehaviour
{
    private const string EnabledKey = "SSketch.HostAuthorityPlaytest.Enabled";
    private const string HostKey = "SSketch.HostAuthorityPlaytest.StartHost";
    private const string AddressKey = "SSketch.HostAuthorityPlaytest.Address";

    [Tooltip("이 창이 가짜 호스트를 함께 띄울지입니다. 두 번째 창에서는 꺼야 합니다.")]
    [SerializeField] private bool _startLoopbackHost = true;

    [SerializeField] private string _address = "127.0.0.1";
    [SerializeField] private int _tcpPort = 31000;
    [SerializeField] private int _udpPort = 31001;

    private AppServices _services;
    private HostAuthorityLoopbackHost _host;
    private CancellationTokenSource _cancellation;
    private string _status = "대기";

    /// <summary>
    /// 부팅 시점에 스스로 붙습니다.
    /// </summary>
    /// <remarks>
    /// <c>RuntimeInitializeOnLoadMethod</c>를 쓰는 것은 씬 에셋을 건드리지 않기 위해서입니다.
    /// 씬에 컴포넌트를 넣어 두면 그 씬이 커밋되고, 릴리스 빌드에서 깨집니다.
    ///
    /// 에디터에서는 Host Authority Playtest 창이 남긴 설정을, 빌드에서는 실행 인자를
    /// 봅니다. 둘 다 없으면 아무 일도 하지 않으므로 평소 Play에는 영향이 없습니다
    /// (<see cref="DevAutoConnectRunner"/>와 같은 방식입니다).
    /// </remarks>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (!TryReadConfiguration(out bool startLoopbackHost, out string address)) return;
        if (FindFirstObjectByType<HostAuthorityPlaytestRunner>() != null) return;

        GameObject holder = new GameObject("@" + nameof(HostAuthorityPlaytestRunner));
        DontDestroyOnLoad(holder);

        HostAuthorityPlaytestRunner runner = holder.AddComponent<HostAuthorityPlaytestRunner>();
        runner._startLoopbackHost = startLoopbackHost;
        runner._address = address;
    }

    private static bool TryReadConfiguration(out bool startLoopbackHost, out string address)
    {
        startLoopbackHost = true;
        address = "127.0.0.1";

        // 두 번째 창을 빌드로 띄워 붙일 때 씁니다. 가짜 호스트는 한쪽만 띄워야 하므로
        // 참가하는 쪽은 -nohost를 줍니다.
        //   Client.exe -hostauthoritytest -nohost -address 127.0.0.1
        string[] arguments = Environment.GetCommandLineArgs();
        bool fromCommandLine = false;
        for (int i = 0; i < arguments.Length; i++)
        {
            switch (arguments[i])
            {
                case "-hostauthoritytest": fromCommandLine = true; break;
                case "-nohost": startLoopbackHost = false; break;
                case "-address" when i + 1 < arguments.Length: address = arguments[++i]; break;
            }
        }

        if (fromCommandLine) return true;

#if UNITY_EDITOR
        if (!UnityEditor.EditorPrefs.GetBool(EnabledKey, false)) return false;
        startLoopbackHost = UnityEditor.EditorPrefs.GetBool(HostKey, true);
        address = UnityEditor.EditorPrefs.GetString(AddressKey, address);
        return true;
#else
        return false;
#endif
    }

#if UNITY_EDITOR
    public static void WriteEditorConfiguration(bool enabled, bool startLoopbackHost, string address)
    {
        UnityEditor.EditorPrefs.SetBool(EnabledKey, enabled);
        UnityEditor.EditorPrefs.SetBool(HostKey, startLoopbackHost);
        UnityEditor.EditorPrefs.SetString(AddressKey, address);
    }

    public static bool ReadEditorEnabled() => UnityEditor.EditorPrefs.GetBool(EnabledKey, false);
    public static bool ReadEditorStartHost() => UnityEditor.EditorPrefs.GetBool(HostKey, true);

    public static string ReadEditorAddress() =>
        UnityEditor.EditorPrefs.GetString(AddressKey, "127.0.0.1");
#endif

    private void Start()
    {
        _cancellation = new CancellationTokenSource();
        _ = RunAsync(_cancellation.Token);
    }

    private void OnDestroy()
    {
        DetachRoundDriver();

        _cancellation?.Cancel();
        _cancellation?.Dispose();
    }

    /// <summary>
    /// 방 없이 띄운 플레이테스트에서도 라운드와 평가가 돌아가게 합니다.
    /// </summary>
    /// <remarks>
    /// <see cref="InGameEntryPoint"/>는 <c>Room.Current</c>가 있을 때만 페이즈를 호스트에
    /// 넘깁니다. 이 창은 방을 만들지 않고 소켓만 붙이므로, 그대로 두면 오프라인 타이머가
    /// 돌아 <b>정작 검사하려는 경로가 실행되지 않습니다.</b> 방이 있으면 손대지 않습니다 —
    /// 두 번 구독하면 라운드 정산이 두 번 일어납니다.
    /// </remarks>
    private void AttachRoundDriverIfUnowned()
    {
        if (_services.Room.Current != null) return;

        PhaseController.Instance.NetworkControlled = true;
        _services.WorldEvents.PhaseChanged += OnHostPhaseChanged;
        _services.WorldEvents.ReviewConfirmed += OnHostReviewConfirmed;

        _reviews = new ReviewService(SendReviewAsync);
        PhaseController.Instance.ReviewSubmitter = SubmitReview;

        _ownsRoundDriver = true;
    }

    private void DetachRoundDriver()
    {
        if (!_ownsRoundDriver || _services == null) return;

        _services.WorldEvents.PhaseChanged -= OnHostPhaseChanged;
        _services.WorldEvents.ReviewConfirmed -= OnHostReviewConfirmed;

        // Instance 를 쓰면 이미 파괴된 컨트롤러를 새로 만들면서 성적표를 비웁니다.
        if (PhaseController.Current != null)
        {
            PhaseController.Current.ReviewSubmitter = null;
        }

        _reviews = null;
        _ownsRoundDriver = false;
    }

    private static void OnHostPhaseChanged(ConfirmedPhase phase)
    {
        PhaseController controller = PhaseController.Current;
        if (controller == null) return;

        controller.ApplyNetworkPhase(
            phase.Phase, phase.RoundIndex, phase.SecondsRemaining, phase.RuleRevision);
    }

    private void OnHostReviewConfirmed(ConfirmedReview review)
    {
        PhaseController controller = PhaseController.Current;
        if (controller == null || controller.Match == null) return;

        controller.Match.ApplyConfirmedReview(
            review.ArtworkIdentifier, review.CurrentRound, review.AverageScore,
            review.Comments, controller.RoundNumber);
    }

    private void SubmitReview(PaintingReview review)
    {
        if (_reviews == null || review == null || !review.HasLocalReview) return;

        PhaseController controller = PhaseController.Current;
        if (controller == null) return;

        uint gameLoopId = _services.GameLoop.Current?.GameLoopId ?? 1u;
        int currentRound = controller.RoundNumber;
        if (currentRound < 1) return;

        _ = _reviews.SubmitAsync(
            review, gameLoopId, currentRound, review.LocalScore,
            _cancellation != null ? _cancellation.Token : default);
    }

    /// <summary>
    /// 라운드·평가가 실제로 동작하는지 볼 수 있는 줄들입니다.
    /// </summary>
    /// <remarks>
    /// 게임 화면의 페이즈 바는 <c>GamePhase</c>가 3단계라 <c>evaluation</c>과
    /// <c>roundresult</c>가 둘 다 "아침"으로 보입니다. <b>그 둘의 경계가 바로 라운드
    /// 정산 시점</b>이라, 눈으로 확인하려면 호스트가 준 6단계 값을 봐야 합니다.
    ///
    /// "호스트 페이즈: 못 받음"이면 kind 10을 아무도 발행하지 않는 것이고, 그 상태에서는
    /// 타이머가 로컬 값을 0까지 세고 멈춥니다 — 지금 실서버의 상태입니다.
    /// </remarks>
    private void DrawRoundDiagnostics()
    {
        // 이 러너는 DontDestroyOnLoad 라 엔딩 씬에서도 OnGUI 가 돕니다. Instance 로
        // 받으면 매 프레임 파괴된 컨트롤러를 새로 만들고, 그 Awake 가 MatchResult 를
        // 비워 엔딩이 "결과가 없습니다"로 뜹니다.
        PhaseController phase = PhaseController.Current;
        if (phase == null) return;

        GUILayout.Space(6f);

        if (!phase.HasNetworkPhase)
        {
            GUILayout.Label("호스트 페이즈: 못 받음 (kind 10 발행자 없음 — 타이머만 흐르고 멈춥니다)");
        }
        else
        {
            GUILayout.Label(
                $"호스트 페이즈 {phase.NetworkPhase} / 라운드 {phase.RoundNumber}" +
                $" (index {phase.NetworkRoundIndex}) / 남은 {phase.TimeRemaining:F1}초" +
                $"{(phase.IsMatchOver ? " / 매치 종료" : string.Empty)}");
        }

        var paintings = phase.Match != null ? phase.Match.CurrentRoundPaintings : null;
        if (paintings != null && paintings.Count > 0)
        {
            int confirmed = 0, registered = 0;
            for (int i = 0; i < paintings.Count; i++)
            {
                if (paintings[i].HasConfirmedScore) confirmed++;
                if (paintings[i].TargetPlayerIdentifier != 0) registered++;
            }

            GUILayout.Label(
                $"이번 라운드 그림 {paintings.Count}점 / 네트워크 등록 {registered}" +
                $" / 호스트 확정 {confirmed}");
        }

        if (_reviews != null)
        {
            GUILayout.Label(
                $"평가 제출: 보냄 {_reviews.SentCount} / 실패 {_reviews.FailedCount}" +
                $" / 대기 {_reviews.PendingCount}");
        }

        if (phase.IsMatchOver && phase.Match != null)
        {
            GUILayout.Label(
                phase.Match.RequiresDeathmatch
                    ? $"결과: 최상위 동점 {phase.Match.TopTied().Count}명 — 데스매치 필요"
                    : $"결과: 1위 {(phase.Match.Winner != null ? phase.Match.Winner.Label : "없음")}");
        }

        // 평가 전시와 컷신도 라운드를 통째로 돌려야 보입니다. 그림 넷이 있어야 성립하는
        // 경로라 혼자서는 띄울 수 없어, 가짜 그림을 만들어 정식 경로에 태웁니다.
        if (GUILayout.Button("평가 전시 열기 (개발용 — 가짜 그림)"))
        {
            SpawnTestPaintings(phase);
            if (!phase.ForceBuildEvaluationForPlaytestRunner())
            {
                LogPrinter.LogWarning("[Playtest] 평가 전시를 열지 못했습니다. 명단에 그림이 "
                    + "귀속되지 않았거나 마을에 전시장이 없습니다.");
            }
        }

        if (GUILayout.Button("평가 끝내고 컷신 (개발용)"))
        {
            phase.ForceEndEvaluationForTesting();
        }

        // 결투장은 "최종 점수 동점"으로만 열립니다. 그 조건을 손으로 만들기가 사실상
        // 불가능해서, 개발 빌드에서는 여기서 바로 내려갈 수 있게 둡니다.
        if (GUILayout.Button("결투장 열기 (개발용 — 점수 무시)"))
        {
            if (!phase.ForceStartDeathmatchForTesting())
            {
                LogPrinter.LogWarning("[DuelArena] 결투를 시작하지 못했습니다. 명단이 2명 미만이거나 "
                    + "PrefabCatalog 에 DUEL_ARENA 가 없습니다.");
            }
        }
    }


    /// <summary>
    /// 평가 제출을 서버로 보냅니다 (전용 패킷 2300).
    /// </summary>
    /// <remarks>
    /// 응답을 기다리지 않습니다 — 서버가 집계를 갱신하면 방 전체에 2301로 오고, 그
    /// 경로가 점수를 반영합니다. 여기서는 <b>보냈는지</b>만 돌려줍니다.
    /// </remarks>
    private async System.Threading.Tasks.Task<bool> SendReviewAsync(
        SubmitReviewRequest request, System.Threading.CancellationToken cancellationToken)
    {
        if (_services == null) return false;

        try
        {
            await _services.Network.SendAsync(request, cancellationToken);
            return true;
        }
        catch (System.OperationCanceledException)
        {
            return false;
        }
        catch (System.Exception)
        {
            // 연결이 끊긴 경우입니다. 부르는 쪽은 "닿지 않았다"만 알면 됩니다.
            return false;
        }
    }

    private ReviewService _reviews;
    private bool _ownsRoundDriver;

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            if (_startLoopbackHost)
            {
                _host = gameObject.AddComponent<HostAuthorityLoopbackHost>();
                _status = "가짜 호스트 기동";

                // 소켓이 열릴 한 프레임을 줍니다.
                await Task.Yield();
            }

            GameInstance instance = GameInstance.Instance;
            if (instance == null || instance.Services == null)
            {
                _status = "GameInstance가 없습니다";
                return;
            }

            _services = instance.Services;

            // 연결보다 먼저 구독합니다. 가짜 호스트는 TCP 접속을 받는 순간 PhaseChange를
            // 보내고, 그 뒤 UDP 연결을 기다리는 사이에 프레임이 돌면서 TCP가 pump됩니다.
            // 구독을 뒤로 두면 그 첫 PhaseChange가 구독자 없이 버려지고, 다음 것은 페이즈
            // 경계(수십 초 뒤)까지 오지 않습니다 — HUD에 "호스트 페이즈: 못 받음"으로
            // 보이던 원인입니다. 여기 쓰는 것은 전부 앱 수명 서비스라 연결이 필요 없습니다.
            AttachRoundDriverIfUnowned();

            _status = "TCP 연결 중";
            await _services.Network.ConnectAsync(
                new NetworkEndpoint(_address, _tcpPort), cancellationToken);

            _status = "UDP 연결 중";
            await _services.UdpNetwork.ConnectAsync(
                new NetworkEndpoint(_address, _udpPort), cancellationToken);

            _status = "권위 구성 대기";
        }
        catch (OperationCanceledException)
        {
            _status = "취소됨";
        }
        catch (Exception exception)
        {
            _status = "실패: " + exception.Message;
            LogPrinter.LogWarning($"[HostAuthorityPlaytest] {exception}");
        }
    }

    /// <summary>
    /// 진단 수치를 띄웁니다.
    /// </summary>
    /// <remarks>
    /// 화면에 보이는 것과 wire에서 도는 것이 같은지 확인하는 것이 이 도구의 목적입니다.
    /// 캐릭터가 움직이는데 <c>보낸 batch</c>가 늘지 않으면 예측만 돌고 있는 것이고,
    /// <c>재조정</c>이 매 프레임 크게 튀면 예측 규칙이 호스트와 어긋난 것입니다.
    /// </remarks>
    private void OnGUI()
    {
        if (UIFonts.Legacy != null) GUI.skin.font = UIFonts.Legacy;
        if (_services == null)
        {
            GUI.Label(new Rect(10f, 10f, 600f, 20f), $"[호스트 권위 시험] {_status}");
            return;
        }

        IHostAuthoritySession session = _services.HostSession;
        HostAuthorityDiagnostics diagnostics = session.Diagnostics;

        GUILayout.BeginArea(new Rect(10f, 10f, 460f, 300f), GUI.skin.box);
        GUILayout.Label($"[호스트 권위 시험] {_status}");
        GUILayout.Label(
            $"월드 {(session.HasWorld ? session.World.ToString() : "없음")}");
        GUILayout.Label(
            $"내 Entity {session.SelfEntityIdentifier} / 시뮬레이션 " +
            $"{(session.IsSimulating ? "진행" : "정지")}");
        GUILayout.Label(
            $"추정 tick {session.EstimatedHostTick} / 다음 입력 tick {session.NextInputTick}");
        GUILayout.Label(
            $"왕복 {(session.HasClock ? diagnostics.RoundTripMilliseconds.ToString("F1") + "ms" : "측정 전")}" +
            $" (probe {diagnostics.ClockProbesSent} / 응답 {diagnostics.ClockRepliesApplied}" +
            $" / 버림 {diagnostics.ClockRepliesDropped})");
        GUILayout.Space(6f);
        GUILayout.Label(
            $"입력 batch {diagnostics.InputBatchesSent} / 명령 {diagnostics.InputCommandsSent}" +
            $" / 미확정 {diagnostics.UnresolvedCommands}" +
            $" / tick 제한 {diagnostics.InputTicksClamped}" +
            $" / history 넘침 {diagnostics.InputHistoryOverflows}");
        GUILayout.Label(
            $"스냅샷 {diagnostics.SnapshotPartsApplied} / 오래됨 {diagnostics.RecordsDroppedStale}" +
            $" / 모르는 Entity {diagnostics.UnknownEntityRecords}" +
            $" / 세대 불일치 {diagnostics.SnapshotsDroppedWrongEpoch}");
        GUILayout.Label(
            $"트랜잭션 {diagnostics.TransactionsApplied} / 누락 {diagnostics.TransactionGaps}" +
            $" / 중복 넉백 차단 {diagnostics.MotionEffectsAlreadyApplied}");
        GUILayout.Label($"원격 캐릭터 {_services.WorldSnapshots.Remotes.Count}명");

        if (_host != null) GUILayout.Label($"가짜 호스트: 피어 {_host.PeerCount} / tick {_host.HostTick}");

        DrawRoundDiagnostics();

        HostAuthorityLocalCharacter local = FindFirstObjectByType<HostAuthorityLocalCharacter>();
        if (local != null)
        {
            GUILayout.Label(
                $"재조정 {local.ReconcileCount}회 / 마지막 보정 " +
                $"{local.LastCorrectionDistance:F3}m");
        }

        GUILayout.EndArea();
    }
    /// <summary>
    /// 참가자마다 가짜 그림을 한 점씩 만듭니다. <b>개발 전용</b>입니다.
    /// </summary>
    /// <remarks>
    /// 전시와 컷신을 보려면 <see cref="Painting"/> 이 실제로 있어야 합니다
    /// (<c>ReviewGallery</c> 가 그림 없는 평가는 걸지 않습니다). 캔버스에 색을 달리한
    /// 판을 붙여, 컷신이 그림마다 다른 것을 지나는지 눈으로 구분되게 합니다.
    ///
    /// 이미 이번 라운드 그림이 있으면 만들지 않습니다 — 같은 사람의 그림이 둘이 되면
    /// <c>MatchDirector</c> 가 중복으로 걸러 내며 경고를 찍습니다.
    /// </remarks>
    private static void SpawnTestPaintings(PhaseController phase)
    {
        if (phase == null || phase.Match == null) return;

        var existing = new System.Collections.Generic.HashSet<string>();
        foreach (Painting painting in
            FindObjectsByType<Painting>(FindObjectsSortMode.None))
        {
            if (painting != null && painting.RoundNumber == phase.RoundNumber)
                existing.Add(painting.OwnerLabel);
        }

        Color[] tints =
        {
            new Color(0.85f, 0.35f, 0.35f), new Color(0.35f, 0.65f, 0.85f),
            new Color(0.45f, 0.80f, 0.45f), new Color(0.90f, 0.78f, 0.35f),
        };

        int index = 0;
        foreach (MatchParticipant participant in phase.Match.Participants)
        {
            string label = participant.Label;
            if (!existing.Add(label)) { index++; continue; }

            var frame = new GameObject("TestFrame_" + label);
            var canvas = new GameObject("TestCanvas_" + label);

            // 보이는 판을 하나 붙입니다 — 없으면 컷신에 빈 액자만 지나갑니다.
            GameObject face = GameObject.CreatePrimitive(PrimitiveType.Quad);
            face.name = "TestFace";
            face.transform.SetParent(canvas.transform, false);
            face.transform.localScale = new Vector3(0.9f, 1.15f, 1f);
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", tints[index % tints.Length]);
            face.GetComponent<Renderer>().sharedMaterial = material;
            Destroy(face.GetComponent<Collider>());

            Painting created = Painting.CreateFromCanvas(
                frame.transform, canvas.transform, label, enableLocalTouchUp: false);
            created.AssignRound(phase.RoundNumber);
            index++;
        }
    }
}
#endif
