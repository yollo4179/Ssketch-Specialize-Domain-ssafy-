using UnityEngine;

/// <summary>
/// 낮(점심)-밤(저녁)-아침 페이즈 타이머 (완전판 §7.3: 절대 시간 = 비율 × 기준값, 기준값은
/// 문서 자체가 TBD). 씬 시작과 동시에 돌아야 하므로 자가 초기화 싱글턴입니다.
///
/// 낮이 끝날 때 완전판 §2.1 규칙("점심이 종료될 때, 플레이어와 플레이어의 그림이 집으로
/// 이동합니다")대로 진행 중이던 그리기 세션을 강제 종료하고, 아직 집에 없는 모든 그림을
/// 자동으로 집으로 보냅니다.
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
    public int RoundNumber { get; private set; } = 1;
    public float TimeRemaining { get; private set; }

    [Header("Timing (완전판 §7.3: 절대 시간 = 비율 * 기준값, 기준값 자체는 미정)")]
    [SerializeField] private float _baseSecondsPerRatioUnit = 60f;
    [SerializeField] private int _dayRatio = 2;
    [SerializeField] private int _nightRatio = 3;
    [SerializeField] private int _morningRatio = 1;

    private void Awake()
    {
        _instance = this;
        TimeRemaining = DurationFor(CurrentPhase);
    }

    private void Update()
    {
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
        if (CurrentPhase == GamePhase.Day)
        {
            EndDayPhase();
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
        foreach (PaintingEasel easel in Object.FindObjectsByType<PaintingEasel>(FindObjectsSortMode.None))
        {
            easel.ForceFinishIfPainting();
        }

        foreach (Painting painting in Object.FindObjectsByType<Painting>(FindObjectsSortMode.None))
        {
            House house = House.FindByOwner(painting.OwnerLabel);
            if (house == null || painting.CurrentHouse == house)
            {
                continue;
            }

            house.ReceivePainting(painting);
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

    private void OnGUI()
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
        string label = "Round " + RoundNumber + " · " + PhaseLabel() +
            " · " + minutes.ToString("0") + ":" + seconds.ToString("00");

        GUI.Box(new Rect(Screen.width * 0.5f - 190f, 10f, 380f, 42f), label, style);
    }

    private string PhaseLabel()
    {
        switch (CurrentPhase)
        {
            case GamePhase.Day: return "낮 (그리기)";
            case GamePhase.Night: return "밤 (도둑질)";
            default: return "아침 (평가 — 미구현)";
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
