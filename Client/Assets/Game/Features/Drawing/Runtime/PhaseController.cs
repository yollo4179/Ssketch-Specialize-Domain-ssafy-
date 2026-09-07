using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 낮(점심)-밤(저녁)-아침 페이즈 타이머 (완전판 §7.3: 절대 시간 = 비율 × 기준값, 기준값은
/// 문서 자체가 TBD). 씬 시작과 동시에 돌아야 하므로 자가 초기화 싱글턴입니다.
///
/// 낮이 끝날 때 완전판 §2.1 규칙("점심이 종료될 때, 플레이어와 플레이어의 그림이 집으로
/// 이동합니다")대로 진행 중이던 그리기 세션을 강제 종료하고, 아직 집에 없는 모든 그림을
/// 자동으로 집으로 보냅니다.
///
/// 매치 골격: 기본 3라운드를 돌고 나면 <see cref="IsMatchOver"/>가 되어 타이머가 멈추고
/// 최종 순위를 표시합니다. 라운드 점수 정산은 밤이 끝나는 시점에
/// <see cref="MatchDirector.ResolveRound"/>가 담당하고, 그 라운드의 그림들은 완전판 §3대로
/// 아침이 끝나는 즉시 폐기됩니다.
/// </summary>
public sealed class PhaseController : MonoBehaviour
{
    private static PhaseController _instance;

    public static PhaseController Instance
    {
        get
        {
            if (_instance == null)
            {
                GameObject go = new GameObject("PhaseController");
                _instance = go.AddComponent<PhaseController>();
            }

            return _instance;
        }
    }

    public GamePhase CurrentPhase { get; private set; } = GamePhase.Day;
    public bool NetworkControlled { get; set; }
    public void ApplyNetworkPhase(DrawingSessionPhase phase)
    {
        if (!NetworkControlled) return;
        if (phase != DrawingSessionPhase.Drawing && phase != DrawingSessionPhase.Chaos)
            foreach (var easel in FindObjectsByType<PaintingEasel>(FindObjectsSortMode.None)) easel.ForceFinishIfPainting();
        CurrentPhase = phase == DrawingSessionPhase.Drawing ? GamePhase.Day :
            phase == DrawingSessionPhase.Chaos ? GamePhase.Night : GamePhase.Morning;
        IsMatchOver = phase == DrawingSessionPhase.GameResult;
    }
    public int RoundNumber { get; private set; } = 1;
    public float TimeRemaining { get; private set; }

    /// <summary>마지막 라운드의 아침까지 끝나면 true가 되고, 이후 타이머와 페이즈 전환이
    /// 모두 멈춥니다.</summary>
    public bool IsMatchOver { get; private set; }

    /// <summary>참가자 명단과 누적 점수입니다. 페이즈 컨트롤러가 소유해 씬과 수명을
    /// 함께합니다 — static으로 두면 플레이 모드를 다시 시작해도 점수가 남아버립니다.</summary>
    public MatchDirector Match { get; } = new MatchDirector();

    public int TotalRounds => _totalRounds;

    // 이 값들은 PhaseConfig 에셋에서 주입됩니다(Configure). 에셋이 연결되지 않은 씬에서도
    // 페이즈가 돌아야 하므로 완전판 기본값을 그대로 들고 있습니다.
    private float _baseSecondsPerRatioUnit = 60f;
    private int _dayRatio = 2;
    private int _nightRatio = 3;
    private int _morningRatio = 1;
    private int _totalRounds = MatchDirector.DefaultTotalRounds;

    private UI_MorningReview _reviewView;

    /// <summary>InGameEntryPoint가 씬에 연결된 <see cref="PhaseConfig"/>를 넘겨줍니다.
    /// null이면 위의 완전판 기본값을 그대로 씁니다 — 설정 에셋이 없는 테스트 씬에서도
    /// 페이즈 자체는 정상 동작해야 하기 때문입니다. 이미 진행 중인 페이즈의 남은 시간도
    /// 새 길이에 맞춰 다시 계산합니다(보통 씬 시작 직후 한 번만 호출됨).</summary>
    public void Configure(PhaseConfig config)
    {
        if (config == null)
        {
            return;
        }

        _baseSecondsPerRatioUnit = config.BaseSecondsPerRatioUnit;
        _dayRatio = config.DayRatio;
        _nightRatio = config.NightRatio;
        _morningRatio = config.MorningRatio;
        _totalRounds = config.TotalRounds;

        TimeRemaining = DurationFor(CurrentPhase);
    }

    private void Awake()
    {
        _instance = this;
        TimeRemaining = DurationFor(CurrentPhase);
    }

    private void Update()
    {
        if (NetworkControlled) return;
        if (IsMatchOver)
        {
            return;
        }

        TimeRemaining -= Time.deltaTime;
        if (TimeRemaining <= 0f)
        {
            AdvancePhase();
        }
    }

    /// <summary>현재 페이즈를 즉시 끝내고 다음 페이즈로 넘어갑니다. 타이머가 0이 되면
    /// 자동 호출되고, DayNightButton도 수동 스킵으로 직접 호출합니다.</summary>
    public void AdvancePhase()
    {
        if (NetworkControlled) return;
        if (IsMatchOver)
        {
            return;
        }

        switch (CurrentPhase)
        {
            case GamePhase.Day:
                EndDayPhase();
                break;
            case GamePhase.Night:
                EndNightPhase();
                break;
            default:
                EndMorningPhase();
                break;
        }

        if (IsMatchOver)
        {
            // 마지막 아침이 끝났다 — 페이즈를 더 넘기지 않고 결과 화면으로 굳힌다.
            TimeRemaining = 0f;
            return;
        }

        CurrentPhase = Next(CurrentPhase);
        if (CurrentPhase == GamePhase.Day)
        {
            RoundNumber++;
        }

        TimeRemaining = DurationFor(CurrentPhase);
        SyncDayNightController();
    }

    private static GamePhase Next(GamePhase phase)
    {
        if (phase == GamePhase.Day) return GamePhase.Night;
        if (phase == GamePhase.Night) return GamePhase.Morning;
        return GamePhase.Day;
    }

    public string PeekNextPhaseLabel()
    {
        if (IsMatchOver)
        {
            return "종료됨";
        }

        if (CurrentPhase == GamePhase.Morning && RoundNumber >= _totalRounds)
        {
            return "최종 결과";
        }

        switch (Next(CurrentPhase))
        {
            case GamePhase.Day: return "낮";
            case GamePhase.Night: return "밤";
            default: return "아침";
        }
    }

    private float DurationFor(GamePhase phase)
    {
        int ratio = phase == GamePhase.Day ? _dayRatio
            : phase == GamePhase.Night ? _nightRatio
            : _morningRatio;
        return ratio * _baseSecondsPerRatioUnit;
    }

    private void EndDayPhase()
    {
        foreach (PaintingEasel easel in
            UnityEngine.Object.FindObjectsByType<PaintingEasel>(FindObjectsSortMode.None))
        {
            easel.ForceFinishIfPainting();
        }

        // 완전판 §6: '제출' 개념이 없고 백지 캔버스도 평가 대상이다. 한 번도 이젤을
        // 건드리지 않았어도 그 라운드의 캔버스를 그림으로 만들어 평가 리스트에 올린다.
        EnsureLocalPlayerPainting();

        // 아직 다른 플레이어가 없어 라이벌 3명은 그림을 그리지 않는다. 매 라운드 루프를
        // 끝까지 돌려보려면 훔칠 대상이 계속 있어야 하므로, 이 시점에 없는 만큼 채운다.
        // Rival paintings are no longer synthesized; participants draw their own.

        foreach (Painting painting in
            UnityEngine.Object.FindObjectsByType<Painting>(FindObjectsSortMode.None))
        {
            House house = House.FindByOwner(painting.OwnerLabel);
            if (house == null || painting.CurrentHouse == house)
            {
                continue;
            }

            house.ReceivePainting(painting);
        }
    }

    /// <summary>로컬 플레이어가 이번 라운드에 그림을 하나도 만들지 않았다면(이젤을 아예
    /// 건드리지 않은 경우) 백지 캔버스를 그대로 그림으로 만들어 줍니다.</summary>
    private static void EnsureLocalPlayerPainting()
    {
        foreach (Painting painting in
            UnityEngine.Object.FindObjectsByType<Painting>(FindObjectsSortMode.None))
        {
            if (painting.OwnerLabel == MatchDirector.LocalPlayerLabel)
            {
                return;
            }
        }

        foreach (PaintingEasel easel in
            UnityEngine.Object.FindObjectsByType<PaintingEasel>(FindObjectsSortMode.None))
        {
            if (easel.IsOwnedByPlayer)
            {
                easel.ProducePainting();
                return;
            }
        }
    }

    /// <summary>완전판 §3: 밤이 끝난 시점의 집 소유주가 그 그림의 점수를 가져갑니다.
    /// 여기서는 귀속만 확정하고, 실제 점수는 아침 상호 평가가 끝난 뒤 합산됩니다.</summary>
    private void EndNightPhase()
    {
        Match.LockOwnership();
        OpenMorningReview();
    }

    /// <summary>완전판 §3: 그 라운드의 그림은 아침 평가가 끝나는 즉시 전부 사라집니다
    /// (점수만 누적되고 그림 자체는 이월되지 않음).</summary>
    private void EndMorningPhase()
    {
        CloseMorningReview();
        Match.CommitRound();

        foreach (Painting painting in
            UnityEngine.Object.FindObjectsByType<Painting>(FindObjectsSortMode.None))
        {
            Destroy(painting.gameObject);
        }

        if (RoundNumber >= _totalRounds)
        {
            IsMatchOver = true;
        }
    }

    // ---------------------------------------------------------------------
    // 아침 상호 평가 화면 (밀레스톤 4)
    // ---------------------------------------------------------------------

    /// <summary>아침이 시작될 때 평가 화면을 띄웁니다. 아직 등록되지 않았으면 이때
    /// 프리팹을 만들어 UIManager에 등록합니다 — InGameEntryPoint가 상호작용 프롬프트를
    /// 다루는 것과 같은 절차(Prefab 생성 → RegisterAll → Open)입니다.</summary>
    private void OpenMorningReview()
    {
        AppServices services = GameInstance.Instance != null ? GameInstance.Instance.Services : null;
        if (services == null)
        {
            // 페이즈 로직 자체는 UI 없이도 계속 돌아야 한다(단독 테스트 씬 등).
            return;
        }

        if (_reviewView == null)
        {
            GameObject viewObject = services.Prefabs.Create(ePrefabId.MORNING_REVIEW);
            _reviewView = viewObject.GetComponent<UI_MorningReview>();
            if (_reviewView == null)
            {
                throw new InvalidOperationException(
                    "MORNING_REVIEW 프리팹에 UI_MorningReview 컴포넌트가 없습니다.");
            }

            services.UI.RegisterAll(new List<UIBase> { _reviewView });
            _reviewView.ReviewCompleted += OnReviewCompleted;
        }

        services.UI.Open<UI_MorningReview>();
        _reviewView.BeginReview(Match.CurrentRoundPaintings);
    }

    private void CloseMorningReview()
    {
        AppServices services = GameInstance.Instance != null ? GameInstance.Instance.Services : null;
        if (services == null || _reviewView == null || !_reviewView.IsOpen)
        {
            return;
        }

        services.UI.Close<UI_MorningReview>();
    }

    /// <summary>플레이어가 모든 그림 평가를 마쳤습니다. 아침 타이머가 끝나기를 기다리지 않고
    /// 바로 다음 페이즈로 넘어갑니다 — 평가가 아침의 유일한 할 일이기 때문입니다.</summary>
    private void OnReviewCompleted()
    {
        if (CurrentPhase == GamePhase.Morning && !IsMatchOver)
        {
            AdvancePhase();
        }
    }

    private void OnDestroy()
    {
        if (_reviewView != null)
        {
            _reviewView.ReviewCompleted -= OnReviewCompleted;
            _reviewView = null;
        }

        if (_instance == this)
        {
            _instance = null;
        }
    }

    private void SyncDayNightController()
    {
        DayNightController controller = DayNightController.Instance;
        if (controller == null)
        {
            return;
        }

        bool shouldBeNight = CurrentPhase == GamePhase.Night;
        if (controller.IsNight != shouldBeNight)
        {
            controller.Toggle();
        }
    }

    // ---------------------------------------------------------------------
    // 프로토타입 HUD — AGENTS.md 기준 OnGUI는 디버그/프로토타입 UI다. 실제 화면은
    // 밀레스톤 4(아침 상호 평가 UI)에서 UI_DEVELOPMENT_RULES.md 절차대로 다시 만든다.
    // ---------------------------------------------------------------------

    private void OnGUI()
    {
        if (IsMatchOver)
        {
            DrawFinalResults();
            return;
        }

        DrawPhaseBar();
    }

    private void DrawPhaseBar()
    {
        GUIStyle style = new GUIStyle(GUI.skin.box)
        {
            fontSize = 18,
            alignment = TextAnchor.MiddleCenter,
        };
        style.normal.textColor = PhaseColor();

        int totalSeconds = Mathf.Max(0, Mathf.CeilToInt(TimeRemaining));
        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;
        string label = "Round " + RoundNumber + "/" + _totalRounds + " · " + PhaseLabel() +
            " · " + minutes.ToString("0") + ":" + seconds.ToString("00");

        GUI.Box(new Rect(Screen.width * 0.5f - 210f, 10f, 420f, 42f), label, style);
    }

    private void DrawFinalResults()
    {
        GUIStyle titleStyle = new GUIStyle(GUI.skin.box)
        {
            fontSize = 22,
            alignment = TextAnchor.MiddleCenter,
        };
        titleStyle.normal.textColor = new Color(1f, 0.85f, 0.4f);

        GUIStyle bodyStyle = new GUIStyle(GUI.skin.box)
        {
            fontSize = 16,
            alignment = TextAnchor.UpperLeft,
            padding = new RectOffset(16, 16, 14, 14),
        };
        bodyStyle.normal.textColor = Color.white;

        MatchParticipant winner = Match.Winner;
        string title = winner != null
            ? "매치 종료 — 우승: " + winner.DisplayName
            : "매치 종료";

        float width = 460f;
        float left = Screen.width * 0.5f - width * 0.5f;
        GUI.Box(new Rect(left, 80f, width, 52f), title, titleStyle);

        System.Text.StringBuilder text = new System.Text.StringBuilder();
        text.AppendLine("― 최종 순위 (" + _totalRounds + "라운드 누적) ―");
        AppendStandings(text);
        text.AppendLine();
        text.AppendLine("동점 시: 마지막 라운드 점수 → 도둑질 횟수 순으로 판정");
        text.AppendLine("(완전판의 데스매치 타이브레이크는 밀레스톤 6)");

        GUI.Box(new Rect(left, 138f, width, 230f), text.ToString(), bodyStyle);
    }

    private void AppendStandings(System.Text.StringBuilder text)
    {
        List<MatchParticipant> standings = Match.Standings();
        for (int i = 0; i < standings.Count; i++)
        {
            MatchParticipant participant = standings[i];
            string you = participant.IsLocalPlayer ? "  ←" : string.Empty;
            text.AppendLine(
                (i + 1) + "위  " + participant.DisplayName +
                "   " + participant.TotalScore + "점" +
                "   (도둑질 " + participant.TheftCount + "회)" + you);
        }
    }

    private string PhaseLabel()
    {
        switch (CurrentPhase)
        {
            case GamePhase.Day: return "낮 (그리기)";
            case GamePhase.Night: return "밤 (도둑질)";
            default: return "아침 (평가)";
        }
    }

    private Color PhaseColor()
    {
        switch (CurrentPhase)
        {
            case GamePhase.Day: return new Color(1f, 0.85f, 0.4f);
            case GamePhase.Night: return new Color(0.62f, 0.72f, 1f);
            default: return new Color(1f, 0.65f, 0.75f);
        }
    }
}
