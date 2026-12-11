using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>일반 로그는 태그별로 제어하고 경고, 오류, 예외는 항상 출력합니다.</summary>
public static class LogPrinter
{
    /// <summary>일반 로그 태그는 기본 false입니다. -log-rubber-banding으로 입력 계측을 켤 수 있습니다.</summary>
    public static readonly Dictionary<LogTag, bool> TagEnabled = new Dictionary<LogTag, bool>
    {
        // [Infra] 네트워크 메시지 처리와 패킷 송수신 정보
        { LogTag.Network, false },
        { LogTag.Wire, false },

        // [Infra] 호스트 권위, 이동 동기화 및 네트워크 캐릭터 생성
        { LogTag.HostAuthority, false },
        { LogTag.PlayerMovement, false },
        { LogTag.RubberBanding, Array.Exists(Environment.GetCommandLineArgs(),
            argument => string.Equals(argument, "-log-rubber-banding", StringComparison.OrdinalIgnoreCase)) },
        { LogTag.NetworkSpawner, false },

        // [Infra] 공격 판정과 월드 오브젝트 동기화
        { LogTag.HostAttack, false },
        { LogTag.HostObject, false },
        { LogTag.WorldObject, false },

        // [Infra] 게임 루프, 매치 진행 및 최종 정산
        { LogTag.GameLoop, false },
        { LogTag.InGame, false },
        { LogTag.Match, false },
        { LogTag.Ending, false },

        // [Infra] 평가 패킷 생성·수신 및 최종 점수 정보
        { LogTag.Evaluation, false },

        // 그림 제작, 평가 전시장 및 평가 컷신
        { LogTag.Drawing, false },
        { LogTag.EvaluationCutscene, false },
        { LogTag.EvaluationGallery, false },
        { LogTag.ReviewGallery, false },

        // 집과 그림 전시
        { LogTag.House, false },
        { LogTag.HousePaintingDisplay, false },

        // 전투, 무기 및 기절
        { LogTag.NightItem, false },
        { LogTag.전투, false },
        { LogTag.무기, false },
        { LogTag.Stun, false },

        // 대기실, 준비 패드 및 스킨 변경
        { LogTag.WaitingRoom, false },
        { LogTag.ReadyPad, false },
        { LogTag.SkinChangePad, false },
        { LogTag.SkinMirror, false },
        { LogTag.WaitingYard, false },
        { LogTag.WaitingYardConfig, false },

        // 순간이동 및 집으로 귀가
        { LogTag.Teleport, false },
        { LogTag.TeleportPad, false },
        { LogTag.귀가, false },

        // 맵 배치와 자연 환경
        { LogTag.MapLayoutConfig, false },
        { LogTag.CreekLounge, false },
        { LogTag.GrassField, false },
        { LogTag.LocalDaylightZone, false },
        { LogTag.VillagePath, false },
        { LogTag.WillowCreek, false },

        // 결투 스테이지
        { LogTag.DuelArena, false },

        // [Infra] 오디오 재생과 음성 채팅 서비스
        { LogTag.Audio, false },
        { LogTag.VoiceChat, false },

        // UI, 사용자 설정 및 폰트
        { LogTag.UI, false },
        { LogTag.Settings, false },
        { LogTag.Fonts, false },
        { LogTag.InGameMenu, false },

        // [Infra] 개발용 접속·네트워크 테스트 및 로컬 호스트
        { LogTag.DevPlaytest, false },
        { LogTag.DevStage, false },
        { LogTag.HostAuthorityPlaytest, false },
        { LogTag.LoopbackHost, false },
        { LogTag.NetworkTest, false },
        { LogTag.Playtest, false },
        { LogTag.DrawingSandbox, false },

        // 에디터 도구: 건물, 맵 및 환경 제작
        { LogTag.BuildingGallery, false },
        { LogTag.CottageInterior, false },
        { LogTag.CreekWaitingEnvironmentBuilder, false },
        { LogTag.HouseDoor, false },
        { LogTag.MainHouse, false },
        { LogTag.MainMapNature, false },
        { LogTag.MainMapWetlands, false },
        { LogTag.WaitingYardBuilder, false },

        // 에디터 도구: UI와 씬 제작
        { LogTag.MainPageUI, false },
        { LogTag.ReadyPadBuilder, false },
        { LogTag.RoomBrowserUIBuilder, false },
        { LogTag.SceneBuilder, false },
        { LogTag.SettingsIconGenerator, false },
        { LogTag.SettingsUIBuilder, false },

        // 에디터 도구: 캐릭터, 에셋 배치 및 전시
        { LogTag.ConceptCharacters, false },
        { LogTag.Showcase, false },
        { LogTag.ThirdPartyPackRelocator, false },

        // 기타 일반 로그
        { LogTag.General, false },
    };

    public static void Log(LogTag tag, object message, UnityEngine.Object context = null)
    {
        if (!TagEnabled.TryGetValue(tag, out bool enabled))
        {
            LogWarning($"[LogPrinter] (Tag Enabled 미등록) tag={tag}", context);
            Debug.Log(message, context);
            return;
        }

        if (enabled)
            Debug.Log(message, context);
    }

    /// <summary>
    /// 고빈도 진단 로그를 stack trace 없이 출력합니다. 호출 위치가 메시지 태그로 이미
    /// 구분되는 집계·tick 로그에 사용하며, 측정 자체가 프레임을 흔드는 일을 줄입니다.
    /// </summary>
    public static void LogNoStacktrace(
        LogTag tag,
        object message,
        UnityEngine.Object context = null)
    {
        if (!TagEnabled.TryGetValue(tag, out bool enabled))
        {
            LogWarning($"[LogPrinter] (Tag Enabled 미등록) tag={tag}", context);
            Debug.LogFormat(
                LogType.Log, LogOption.NoStacktrace, context, "{0}", message);
            return;
        }

        if (enabled)
        {
            Debug.LogFormat(
                LogType.Log, LogOption.NoStacktrace, context, "{0}", message);
        }
    }

    public static void LogWarning(object message) => Debug.LogWarning(message);
    public static void LogWarning(object message, UnityEngine.Object context) => Debug.LogWarning(message, context);

    public static void LogError(object message) => Debug.LogError(message);
    public static void LogError(object message, UnityEngine.Object context) => Debug.LogError(message, context);

    public static void LogException(Exception exception) => Debug.LogException(exception);
    public static void LogException(Exception exception, UnityEngine.Object context) => Debug.LogException(exception, context);
}
