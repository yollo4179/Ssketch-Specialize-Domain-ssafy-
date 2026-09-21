using System;
using UnityEngine;

/// <summary>적용·저장 시 복사해 사용하는 설정 값입니다. JsonUtility가 읽을 수 있는 필드만 둡니다.</summary>
[Serializable]
public sealed class SettingsValues
{
    public int version = 2;
    public DisplayValues display = new DisplayValues();
    public AudioValues audio = new AudioValues();
    public GameplayValues gameplay = new GameplayValues();
    public string inputOverrides = string.Empty;

    [Serializable]
    public sealed class DisplayValues
    {
        /// <summary>
        /// 1 = 테두리 없는 창, 2 = 창 모드입니다.
        /// <b>0(전체화면)은 더 이상 고를 수 없습니다</b> — 고르면 Windows 디스플레이 모드가
        /// 바뀌어 바탕화면 아이콘 크기와 배치까지 흐트러지고 게임을 꺼도 그대로 남습니다.
        /// 예전 설정 파일의 0은 불러올 때 1로 이관합니다(SettingsService.Normalize).
        /// </summary>
        public int windowMode = 1;
        public int resolutionWidth = 1920;
        public int resolutionHeight = 1080;
        public bool vsync;
        public string graphicPreset = "보통";

        public DisplayValues Copy() => new DisplayValues
        {
            windowMode = windowMode,
            resolutionWidth = resolutionWidth,
            resolutionHeight = resolutionHeight,
            vsync = vsync,
            graphicPreset = graphicPreset
        };
    }

    [Serializable]
    public sealed class AudioValues
    {
        public int master = 80;
        public int bgm = 70;
        public int sfx = 85;
        public int voice = 90;
        public string voiceOutputDevice = string.Empty;
        public string voiceInputDevice = string.Empty;
        public bool micMuted;
        public bool muteBackground = true;

        public AudioValues Copy() => new AudioValues
        {
            master = master,
            bgm = bgm,
            sfx = sfx,
            voice = voice,
            voiceOutputDevice = voiceOutputDevice,
            voiceInputDevice = voiceInputDevice,
            micMuted = micMuted,
            muteBackground = muteBackground
        };
    }

    [Serializable]
    public sealed class GameplayValues
    {
        public int mouseSens = 50;
        public int fov = 85;
        public bool profanityFilter = true;

        public GameplayValues Copy() => new GameplayValues
        {
            mouseSens = mouseSens,
            fov = fov,
            profanityFilter = profanityFilter
        };
    }

    /// <summary>
    /// 기본값입니다. 해상도 기본값은 바탕화면 해상도이고, 설정 창이 고를 수 있는 값
    /// (16:9 표준 + 바탕화면 네이티브, <see cref="DisplayResolutions"/>)으로 맞춥니다 —
    /// 기본값이 목록에 없으면 "기본값으로 되돌리기"가 슬라이더에 없는 칸을 가리킵니다.
    /// </summary>
    public static SettingsValues CreateDefaults()
    {
        var result = new SettingsValues();

        // Screen.currentResolution 이 아니라 모니터 네이티브입니다. 빌드에서는
        // currentResolution 이 "지금 실행 중인 해상도"라, 낮은 해상도로 실행 중일 때
        // 기본값이 그 낮은 값으로 굳습니다(DisplayResolutions.NativeSize 주석 참고).
        DisplayResolutions.NativeSize(out int width, out int height);
        result.display.resolutionWidth = width;
        result.display.resolutionHeight = height;
        DisplayResolutions.Snap(result.display);
        return result;
    }

    public SettingsValues Copy() => new SettingsValues
    {
        version = version,
        display = display.Copy(),
        audio = audio.Copy(),
        gameplay = gameplay.Copy(),
        inputOverrides = inputOverrides ?? string.Empty
    };
}
