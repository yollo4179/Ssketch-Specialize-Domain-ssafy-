using UnityEngine;
using UnityEngine.InputSystem;
using System;

/// <summary>
/// 엔딩 화면입니다 — 3일이 끝난 뒤 우승자와 우승작을 보여 줍니다.
///
/// 성적표는 <see cref="MatchResult"/>에 담겨 씬을 건너옵니다(인게임 오브젝트는 씬 전환에
/// 파괴되므로, 액자에 걸 그림은 사진 한 장으로 떠서 들고 옵니다).
///
/// 액자에 걸리는 그림은 <b>매치 최고점 그림</b>이고, 순위표의 1등과 다를 수 있습니다 —
/// 순위는 세 라운드 누적 점수이기 때문입니다.
///
/// 연출은 페이드 인 → 우승작 액자가 커지며 등장 → 순위표 순으로 이어집니다. 영상 파일
/// 없이 진행하기로 해서, 카메라 대신 화면 연출로 대신합니다.
/// </summary>
public sealed class EndingEntryPoint : MonoBehaviour
{
    [SerializeField] private EndingCelebration _celebration;
    [Header("Navigation Art")]
    [SerializeField] private Texture2D _returnToWaitingRoomTexture;
    [SerializeField] private Texture2D _returnToMainMenuTexture;

    private const float FadeInSeconds = 0.8f;
    private const float PaintingGrowSeconds = 1.0f;
    private const float RankingDelay = 1.6f;

    /// <summary>이 시간 동안은 돌아가기 입력을 받지 않습니다(직전 입력이 흘러드는 것 방지).</summary>
    private const float InputLockSeconds = 1.5f;

    // 다른 화면의 CanvasScaler와 같은 1920 x 1080 기준입니다. 원본 버튼 크기에
    // ButtonScale을 적용하고 우측 하단 기준점은 그대로 유지합니다.
    private const float ReferenceWidth = 1920f;
    private const float ReferenceHeight = 1080f;
    private const float ButtonWidth = 512f;
    private const float ButtonHeight = 148f;
    private const float ButtonScale = 0.75f;
    private const float ButtonRightMargin = 48f;
    private const float ButtonBottomMargin = 24f;
    private const float ButtonGap = 8f;

    // 원본 PNG의 투명 여백을 제외한 실제 버튼 영역입니다. 파일은 수정하지 않고 그릴 때만
    // 잘라, 보이는 그림과 클릭 영역이 일치하게 합니다(Y는 Unity의 좌하단 기준).
    private static readonly Rect WaitingRoomTextureUv = new Rect(
        224f / 2172f, 122f / 724f, 1723f / 2172f, 496f / 724f);
    private static readonly Rect MainMenuTextureUv = new Rect(
        198f / 2172f, 116f / 724f, 1777f / 2172f, 508f / 724f);

    /// <summary>순위표 한 줄의 높이입니다. 인원수만큼 패널이 세로로 길어집니다.</summary>
    private const float RankingRowHeight = 24f;

    private float _elapsed;

    /// <summary>대기실로 넘어가는 중입니다. 씬이 실제로 바뀌기까지 한 프레임이 더 돌 수 있어,
    /// 그 사이에 두 번 요청하지 않도록 잠급니다.</summary>
    private bool _leaving;

    private Texture2D _white;
    private GUIStyle _title;
    private GUIStyle _line;
    private GUIStyle _small;

    private void Start()
    {
        // 엔딩에서는 마우스를 쓰므로 커서를 풀어 둡니다.
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Application.runInBackground = true;
        if (_celebration != null) _celebration.Initialize();
    }

    private void Update()
    {
        _elapsed += Time.deltaTime;

        // 키 입력은 여기서 봅니다. OnGUI는 GUI를 다시 그리는 프레임에만 도는데
        // wasPressedThisFrame은 눌린 그 프레임에만 참이라, 두 프레임이 어긋나면 Enter가
        // 통째로 씹힙니다(에디터가 포커스를 잃은 상태에서는 거의 항상 씹혔습니다).
        if (AcceptsInput && Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame)
        {
            ReturnToWaitingRoom();
        }
    }

    private void OnDestroy()
    {
        if (_white != null)
        {
            Destroy(_white);
        }
    }

    /// <summary>돌아가기 입력을 받을 때가 됐는지입니다.</summary>
    private bool AcceptsInput => _elapsed >= InputLockSeconds && !_leaving;

    private void OnGUI()
    {
        if (UIFonts.Legacy != null) GUI.skin.font = UIFonts.Legacy;
        EnsureStyles();
        if (_celebration != null)
        {
            float opacity = 1f - Mathf.Clamp01(_elapsed / FadeInSeconds);
            if (opacity > 0) DrawRect(new Rect(0,0,Screen.width,Screen.height),new Color(0,0,0,opacity));

            // 연출 화면에서도 두 버튼을 다 그립니다. 예전에는 여기서 "대기실로
            // 돌아가기" 하나만 그려, 축제 연출이 붙은 뒤로 <b>메인 화면으로 나가는 길이
            // 사라졌습니다</b> — 아래 일반 경로에는 계속 있었지만 연출이 켜지면 그쪽을
            // 아예 그리지 않기 때문입니다.
            ButtonRects(out Rect celebrationWaitingRoom, out Rect celebrationMainMenu);
            DrawNavigationButtons(celebrationWaitingRoom, celebrationMainMenu);
            return;
        }

        // 배경 — 어두운 화면에서 서서히 밝아집니다.
        float fade = Mathf.Clamp01(_elapsed / FadeInSeconds);
        DrawRect(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0.06f, 0.06f, 0.09f, 1f));

        ButtonRects(out Rect waitingRoomButtonRect, out Rect mainMenuButtonRect);

        MatchResult.Entry winner = MatchResult.Winner;
        if (winner == null)
        {
            GUI.Label(
                new Rect(0f, Screen.height * 0.45f, Screen.width, 40f),
                "결과가 없습니다 (게임을 끝까지 진행하지 않았습니다)", _line);
            DrawNavigationButtons(waitingRoomButtonRect, mainMenuButtonRect);
            return;
        }

        // 세로 배치는 맨 아래 버튼에서부터 거꾸로 잡습니다. 순위표는 인원수만큼 길어지는데
        // 높이는 픽셀이고 위치만 화면 비율이라, 창이 낮으면 마지막 등수가 버튼에 가려졌습니다.
        Rect panelRect = RankingPanelRect(waitingRoomButtonRect);
        float captionY = panelRect.y - 26f;
        Rect paintingSlot = PaintingSlot(captionY);

        DrawBestPainting(paintingSlot, fade);
        DrawTexts(winner, fade, captionY);

        if (_elapsed >= RankingDelay)
        {
            DrawRanking(panelRect);
        }

        DrawNavigationButtons(waitingRoomButtonRect, mainMenuButtonRect);
    }

    // 연출 화면 전용이던 단일 버튼(ButtonRect/DrawBackButton)은 지웠습니다. 두 경로가
    // 서로 다른 버튼을 그리는 바람에 연출이 켜진 화면에서만 "메인화면으로"가 사라졌고,
    // 그 상태로 한동안 아무도 눈치채지 못했습니다. 이제 양쪽 다 ButtonRects/
    // DrawNavigationButtons 하나만 씁니다.

    private static void ButtonRects(out Rect waitingRoom, out Rect mainMenu)
    {
        // CanvasScaler.ScaleWithScreenSize의 MatchWidthOrHeight = 0.5와 같은 기하 평균
        // 배율이라, 16:9가 아닌 창에서도 버튼 크기와 여백의 균형이 유지됩니다.
        float scale = Mathf.Sqrt(
            Screen.width / ReferenceWidth * (Screen.height / ReferenceHeight));
        float width = ButtonWidth * ButtonScale * scale;
        float height = ButtonHeight * ButtonScale * scale;
        float x = Screen.width - ButtonRightMargin * scale - width;
        float mainY = Screen.height - ButtonBottomMargin * scale - height;

        mainMenu = new Rect(x, mainY, width, height);
        waitingRoom = new Rect(x, mainY - ButtonGap * scale - height, width, height);
    }

    /// <summary>순위표 패널 자리입니다. 기본은 화면 60% 지점이고, 인원이 많거나 창이 낮으면
    /// 버튼을 덮지 않도록 그만큼 위로 올립니다.</summary>
    private static Rect RankingPanelRect(Rect buttonRect)
    {
        float height = 30f + MatchResult.Ranking.Count * RankingRowHeight;
        float top = Mathf.Min(Screen.height * 0.60f, buttonRect.y - 10f - height);
        return new Rect(Screen.width * 0.5f - 190f, top, 380f, height);
    }

    /// <summary>액자가 쓸 수 있는 자리입니다. 위 여백은 그대로 두고 최고작 캡션 위까지만
    /// 차지하므로, 순위표가 위로 올라오면 액자가 그만큼 작아집니다.</summary>
    private static Rect PaintingSlot(float captionY)
    {
        Texture2D painting = MatchResult.BestPainting;
        float top = Screen.height * 0.20f;
        float height = Mathf.Max(0f, Mathf.Min(Screen.height * 0.34f, captionY - 8f - top));

        float width = painting != null && painting.height > 0
            ? height * painting.width / painting.height
            : height;

        return new Rect((Screen.width - width) * 0.5f, top, width, height);
    }

    /// <summary>우승작 사진을 화면 가운데 액자처럼 띄웁니다. 처음엔 작게 시작해 커집니다.</summary>
    private void DrawBestPainting(Rect slot, float fade)
    {
        Texture2D painting = MatchResult.BestPainting;
        if (painting == null || slot.height <= 0f)
        {
            return;
        }

        // 자리는 고정해 두고 그 안에서 가운데를 기준으로 커집니다.
        float grow = Mathf.SmoothStep(0.85f, 1f, Mathf.Clamp01(_elapsed / PaintingGrowSeconds));
        float height = slot.height * grow;
        float width = slot.width * grow;

        var rect = new Rect(
            (Screen.width - width) * 0.5f,
            slot.y + (slot.height - height) * 0.5f,
            width,
            height);

        // 액자 — 그림보다 조금 크게.
        DrawRect(Grow(rect, 10f), new Color(0.62f, 0.47f, 0.30f, fade));

        Color previous = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, fade);
        GUI.DrawTexture(rect, painting);
        GUI.color = previous;
    }

    private void DrawTexts(MatchResult.Entry winner, float fade, float captionY)
    {
        _title.normal.textColor = new Color(1f, 0.88f, 0.45f, fade);
        GUI.Label(
            new Rect(0f, Screen.height * 0.04f, Screen.width, 44f),
            MatchResult.TotalRounds + "일이 지났습니다", _title);

        // 동점을 결투장에서 가렸으면 그 결과를 발표합니다. 점수 1위가 아니라 장외패로
        // 살아남은 사람이 우승자입니다 — 점수만 보고 발표하면 결투를 한 의미가 없습니다.
        if (MatchResult.DeathmatchWinner != null)
        {
            _line.normal.textColor = new Color(1f, 0.88f, 0.45f, fade);
            GUI.Label(
                new Rect(0f, Screen.height * 0.13f, Screen.width, 30f),
                "결투 우승 — " + MatchResult.DeathmatchWinner.Label + "   (동점 " +
                MatchResult.TiedAtTopCount + "명, " +
                ScoreText(MatchResult.DeathmatchWinner.Score) + "점)",
                _line);
        }
        // 최상위가 동점인데 결투를 못 한 경우입니다 (결투장을 세우지 못했거나 단독 씬).
        // 조용히 1위를 발표하면 데스매치를 해야 하는 판이 그냥 끝나고 아무도 모릅니다.
        else if (MatchResult.RequiresDeathmatch)
        {
            _line.normal.textColor = new Color(1f, 0.72f, 0.4f, fade);
            GUI.Label(
                new Rect(0f, Screen.height * 0.13f, Screen.width, 30f),
                "동점 " + MatchResult.TiedAtTopCount + "명 — 데스매치로 가립니다   (" +
                ScoreText(winner.Score) + "점)", _line);
        }
        else
        {
            _line.normal.textColor = new Color(1f, 1f, 1f, fade);
            GUI.Label(
                new Rect(0f, Screen.height * 0.13f, Screen.width, 30f),
                "우승 — " + winner.Label + "   (" + ScoreText(winner.Score) + "점)", _line);
        }

        if (MatchResult.BestPainting != null)
        {
            _small.normal.textColor = new Color(0.85f, 0.85f, 0.88f, fade);
            GUI.Label(
                new Rect(0f, captionY, Screen.width, 24f),
                "최고작 — " + MatchResult.BestPaintingArtist +
                "   (" + ScoreText(MatchResult.BestPaintingScore) + " / 5점)", _small);
        }
    }

    private static string ScoreText(float score) => score.ToString("0.##");

    private void DrawRanking(Rect panel)
    {
        DrawRect(panel, new Color(0f, 0f, 0f, 0.45f));
        _small.normal.textColor = Color.white;
        GUI.Label(new Rect(panel.x, panel.y + 4f, panel.width, 20f), "순위", _small);

        for (int i = 0; i < MatchResult.Ranking.Count; i++)
        {
            MatchResult.Entry entry = MatchResult.Ranking[i];
            _small.normal.textColor = entry.IsLocalPlayer
                ? new Color(0.45f, 0.9f, 0.55f)
                : new Color(0.85f, 0.85f, 0.88f);

            GUI.Label(
                new Rect(panel.x, panel.y + 26f + i * RankingRowHeight, panel.width, 22f),
                (entry.Rank != 0 ? entry.Rank : i + 1) + "위   " + entry.Label + "   —   " + ScoreText(entry.Score) + "점",
                _small);
        }
    }

    private void DrawNavigationButtons(Rect waitingRoomRect, Rect mainMenuRect)
    {
        // 게임이 끝나는 순간 누르고 있던 키/클릭이 그대로 흘러들어와 엔딩이 한 프레임 만에
        // 넘어가 버립니다. 잠깐은 입력을 받지 않습니다.
        bool acceptsInput = AcceptsInput;

        // 제공된 버튼 그림에는 키 안내가 없지만, 기존 Enter 복귀 동작은 그대로 둡니다.
        DrawNavigationButton(
            waitingRoomRect, _returnToWaitingRoomTexture, WaitingRoomTextureUv,
            "대기방으로", acceptsInput, ReturnToWaitingRoom);
        DrawNavigationButton(
            mainMenuRect, _returnToMainMenuTexture, MainMenuTextureUv,
            "메인화면으로", acceptsInput, ReturnToMainMenu);
    }

    private void DrawNavigationButton(
        Rect rect, Texture2D texture, Rect textureUv, string fallbackLabel,
        bool acceptsInput, Action action)
    {
        Color previous = GUI.color;
        GUI.color = acceptsInput ? Color.white : new Color(1f, 1f, 1f, 0.55f);

        if (texture != null)
        {
            GUI.DrawTextureWithTexCoords(rect, texture, textureUv, true);
        }
        else
        {
            DrawRect(rect, new Color(0.2f, 0.2f, 0.26f, acceptsInput ? 0.95f : 0.5f));
            _small.normal.textColor = acceptsInput
                ? Color.white
                : new Color(1f, 1f, 1f, 0.5f);
            GUI.Label(rect, fallbackLabel, _small);
        }

        GUI.color = previous;

        // Enter는 Update가 봅니다 — 여기서는 클릭만 받습니다.
        if (acceptsInput && GUI.Button(rect, GUIContent.none, GUIStyle.none))
        {
            action();
        }
    }

    /// <summary>
    /// 엔딩을 닫고 <b>대기실로 바로</b> 돌아갑니다.
    /// </summary>
    /// <remarks>
    /// 예전에는 로비 씬을 거쳤습니다. 그런데 <c>LobbyScene</c> 이 하는 일은 버튼을 하나
    /// 그려 누르면 대기실을 여는 것뿐이고(<see cref="LobbyEntryPoint"/>), 방 목록·방
    /// 참가는 메인 메뉴에 있습니다. 즉 사람이 뜻 없는 클릭을 한 번 더 하는 화면이었습니다.
    ///
    /// 방은 살아 있습니다 — <c>RoomService.LeaveAsync</c> 를 부르는 곳은 대기실의
    /// "방 나가기" 버튼뿐이라, 매치가 끝나도 방 명단이 그대로 남습니다.
    ///
    /// <b>다만 지금은 여기서 다음 판을 시작할 수 없습니다.</b> 서버가 게임을 시작할 때
    /// 방을 <c>RoomState::Playing</c> 으로 바꾸고 <b>되돌리지 않아서</b>, 준비·게임
    /// 시작·스킨 변경·강퇴·재입장이 모두 <c>InvalidState</c> 로 거부됩니다. 이건 서버에서
    /// 고쳐야 하는 부분이고, 이 화면을 로비로 되돌린다고 풀리는 문제가 아닙니다.
    /// </remarks>
    private void ReturnToWaitingRoom()
    {
        if (_leaving)
        {
            return;
        }

        GameInstance instance = FindFirstObjectByType<GameInstance>();
        if (instance == null || instance.Services == null)
        {
            // 엔딩 씬만 단독으로 띄운 경우입니다 — 게임 흐름이 없으니 돌아갈 곳도 없습니다.
            LogPrinter.LogWarning("[Ending] GameInstance가 없어 대기실로 돌아갈 수 없습니다.");
            return;
        }

        _leaving = true;

        // 다음 판을 위해 성적표를 비웁니다 — 안 그러면 이전 결과가 그대로 남습니다.
        MatchResult.Clear("엔딩을 닫고 대기실로 돌아감");
        instance.Services.SceneFlow.Load(eSceneId.WaitingRoom);
    }

    /// <summary>방과 로그인 세션을 정리하고 메인 화면으로 돌아갑니다.</summary>
    private async void ReturnToMainMenu()
    {
        if (_leaving)
        {
            return;
        }

        GameInstance instance = GameInstance.Instance;
        if (instance == null || instance.Services == null)
        {
            LogPrinter.LogWarning("[Ending] GameInstance가 없어 메인 화면으로 돌아갈 수 없습니다.");
            return;
        }

        _leaving = true;
        AppServices services = instance.Services;

        try
        {
            if (services.Room.Current != null)
            {
                RoomCommandResult result = await services.Room.LeaveAsync(
                    services.ProjectConfig.RequestTimeout, destroyCancellationToken);
                if (!result.IsSuccess)
                {
                    LogPrinter.LogWarning($"[Ending] 방 퇴장 요청 실패: {result.Result}");
                }
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception exception)
        {
            // 퇴장 응답을 받지 못해도 연결을 끊으면 서버가 세션과 방 참가 상태를 정리합니다.
            LogPrinter.LogException(exception);
        }

        try
        {
            await services.Login.DisconnectAsync(DisconnectReason.UserRequested);
        }
        catch (Exception exception)
        {
            LogPrinter.LogException(exception);
        }

        if (this == null)
        {
            return;
        }

        MatchResult.Clear("엔딩을 닫고 메인 화면으로 돌아감");
        services.SceneFlow.Load(eSceneId.Start);
    }

    private static Rect Grow(Rect rect, float amount)
    {
        return new Rect(
            rect.x - amount, rect.y - amount, rect.width + amount * 2f, rect.height + amount * 2f);
    }

    private void DrawRect(Rect rect, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, _white);
        GUI.color = previous;
    }

    private void EnsureStyles()
    {
        if (_white == null)
        {
            _white = new Texture2D(1, 1);
            _white.SetPixel(0, 0, Color.white);
            _white.Apply();
        }

        if (_title != null)
        {
            return;
        }

        _title = new GUIStyle(GUI.skin.label)
        {
            font = UIFonts.LegacyBold,
            alignment = TextAnchor.MiddleCenter,
            fontSize = 30,
            fontStyle = FontStyle.Normal,
        };

        _line = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 20,
        };

        _small = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 15,
        };
    }
}
