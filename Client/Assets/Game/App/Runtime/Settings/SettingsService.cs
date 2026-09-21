using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public enum SettingsTab
{
    Display,
    Controls,
    Audio,
    Gameplay
}

/// <summary>
/// 설정 창과 실제 적용 경로가 공유하는 앱 수명 상태입니다. current/saved/defaults를
/// 분리해 미리보기 취소와 화면 설정 15초 복원을 지원합니다.
/// </summary>
public sealed class SettingsService : IDisposable
{
    private readonly LocalSettingsStore _store;
    private readonly SettingsValues _defaults;
    private SettingsValues _saved;
    private SettingsValues _current;
    private bool _disposed;
    private IVivoxSdkGateway _vivox;
    private IVoiceChatService _voiceChat;
    private AudioManager _audio;

    public event Action Changed;
    public event Action Applied;

    public SettingsValues Defaults => _defaults.Copy();
    public SettingsValues Saved => _saved.Copy();
    public SettingsValues Current => _current.Copy();
    public bool AnyDirty => !Same(_current, _saved);
    /// <summary>
    /// 되돌리기 확인이 필요한 변경인지입니다. <b>화면 모드와 해상도만</b> 해당합니다.
    /// </summary>
    /// <remarks>
    /// 이 둘은 잘못 고르면 화면이 안 보여서 되돌릴 방법이 없어지므로 15초 확인을 겁니다.
    /// 수직동기화와 그래픽 품질은 화면이 계속 보이니 확인 없이 바로 적용합니다 —
    /// 품질을 한 단계 올릴 때마다 확인창이 뜨면 그게 더 성가십니다.
    /// </remarks>
    public bool HasScreenCriticalChanges =>
        _current.display.windowMode != _saved.display.windowMode
        || _current.display.resolutionWidth != _saved.display.resolutionWidth
        || _current.display.resolutionHeight != _saved.display.resolutionHeight;
    public IReadOnlyList<string> VoiceOutputDeviceNames => _vivox?.OutputDeviceNames ?? Array.Empty<string>();
    public IReadOnlyList<string> VoiceInputDeviceNames => _vivox?.InputDeviceNames ?? Array.Empty<string>();

    // 50은 기존 카메라 기본값 0.06에 정확히 대응한다.
    public static float MapMouseSensitivity(int value) => value <= 50
        ? Mathf.Lerp(0.02f, 0.06f, Mathf.InverseLerp(1f, 50f, value))
        : Mathf.Lerp(0.06f, 0.14f, Mathf.InverseLerp(50f, 100f, value));

    public SettingsService() : this(new LocalSettingsStore(), SettingsValues.CreateDefaults()) { }

    /// <summary>
    /// 설정 파일 경로를 직접 지정하는 판입니다. <b>테스트와 도구 전용</b>입니다 — 게임은
    /// 매개변수 없는 생성자를 써서 실제 저장 위치(<c>&lt;프로젝트&gt;/json/gameSettings.json</c>)를
    /// 공유해야 합니다. 테스트가 실제 파일을 건드리면 개발자가 켜 둔 설정이 지워집니다.
    /// </summary>
    public SettingsService(string settingsFilePath, SettingsValues defaults)
        : this(new LocalSettingsStore(settingsFilePath), defaults) { }

    internal SettingsService(LocalSettingsStore store, SettingsValues defaults)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _defaults = defaults?.Copy() ?? throw new ArgumentNullException(nameof(defaults));
        _saved = _store.TryLoad(out SettingsValues loaded) ? loaded : _defaults.Copy();
        Normalize(_saved);
        _current = _saved.Copy();
        Application.focusChanged += OnApplicationFocusChanged;
        ApplyPreview();
        ApplyDeferred(_saved);
    }

    public void SetDisplay(int windowMode, int resolutionWidth, int resolutionHeight,
        bool vsync, string graphicPreset)
    {
        _current.display.windowMode = ClampWindowMode(windowMode);
        _current.display.resolutionWidth = Mathf.Max(640, resolutionWidth);
        _current.display.resolutionHeight = Mathf.Max(480, resolutionHeight);
        _current.display.vsync = vsync;
        _current.display.graphicPreset = NormalizePreset(graphicPreset);
        Changed?.Invoke();
    }

    public void SetAudio(int master, int bgm, int sfx, int voice,
        string voiceOutputDevice, string voiceInputDevice, bool micMuted,
        bool muteBackground)
    {
        _current.audio.master = Mathf.Clamp(master, 0, 100);
        _current.audio.bgm = Mathf.Clamp(bgm, 0, 100);
        _current.audio.sfx = Mathf.Clamp(sfx, 0, 100);
        _current.audio.voice = Mathf.Clamp(voice, 0, 100);
        _current.audio.voiceOutputDevice = voiceOutputDevice ?? string.Empty;
        _current.audio.voiceInputDevice = voiceInputDevice ?? string.Empty;
        _current.audio.micMuted = micMuted;
        _current.audio.muteBackground = muteBackground;
        ApplyPreview();
        Changed?.Invoke();
    }

    public void SetGameplay(int mouseSens, int fov, bool profanityFilter)
    {
        _current.gameplay.mouseSens = Mathf.Clamp(mouseSens, 1, 100);
        _current.gameplay.fov = Mathf.Clamp(fov, 60, 110);
        _current.gameplay.profanityFilter = profanityFilter;
        ApplyPreview();
        Changed?.Invoke();
    }

    /// <summary>
    /// 바꾼 키 배치를 받습니다. 값은 InputSystem 의
    /// <c>SaveBindingOverridesAsJson()</c> 결과를 그대로 넘기면 됩니다.
    /// </summary>
    public void SetInputOverrides(string json)
    {
        string value = NormalizeOverrides(json);
        if (_current.inputOverrides == value)
            return;
        _current.inputOverrides = value;
        Changed?.Invoke();
    }

    /// <summary>
    /// 바꾼 키가 하나도 없으면 빈 문자열로 맞춥니다. 공백만 든 문자열이 저장되면
    /// <see cref="AnyDirty"/>가 괜히 켜져 "변경됨"이 뜹니다.
    /// </summary>
    /// <remarks>
    /// <b>내용을 뜯어보고 거르지 마십시오.</b> 예전에는 여기서 <c>"overridePath"</c>라는
    /// 키가 들어 있는지 보고 없으면 통째로 버렸는데, InputSystem 이 실제로 쓰는 키는
    /// <c>"path"</c>입니다. 그래서 <b>바꾼 키가 전부 조용히 사라졌습니다</b> — 설정 창에서는
    /// 새 키가 보이는데 게임에서는 예전 키로 움직였습니다.
    ///
    /// 거를 필요도 없습니다. <c>SaveBindingOverridesAsJson()</c>은 오버라이드가 없으면
    /// 이미 빈 문자열을 돌려줍니다(확인함). 형식 판별은 불러오는 쪽
    /// (<c>LoadBindingOverridesFromJson</c>)에 맡깁니다.
    /// </remarks>
    private static string NormalizeOverrides(string json) =>
        string.IsNullOrWhiteSpace(json) ? string.Empty : json;

    public void AttachVoice(IVivoxSdkGateway vivox, IVoiceChatService voiceChat)
    {
        if (_voiceChat != null)
            _voiceChat.Changed -= OnVoiceStateChanged;
        _vivox = vivox;
        _voiceChat = voiceChat;
        if (_voiceChat != null)
            _voiceChat.Changed += OnVoiceStateChanged;
        ApplyVoicePreview();
    }

    public void AttachAudio(AudioManager audio)
    {
        _audio = audio;
        ApplyAudioPreview();
    }

    public void Reset(SettingsTab tab)
    {
        switch (tab)
        {
            case SettingsTab.Display:
                _current.display = _defaults.display.Copy();
                break;
            case SettingsTab.Controls:
                _current.inputOverrides = _defaults.inputOverrides;
                break;
            case SettingsTab.Audio:
                _current.audio = _defaults.audio.Copy();
                break;
            case SettingsTab.Gameplay:
                _current.gameplay = _defaults.gameplay.Copy();
                break;
        }
        ApplyPreview();
        Changed?.Invoke();
    }

    /// <summary>화면 변경이 있으면 먼저 실제 화면에 미리 적용하고 확인을 기다립니다.</summary>
    public bool Apply()
    {
        if (!AnyDirty)
            return false;
        if (HasScreenCriticalChanges)
        {
            ApplyDisplay(_current.display);
            return true;
        }
        SaveCurrent();
        return false;
    }

    public void ConfirmDisplay() => SaveCurrent();

    public void ApplyCurrentGraphicsToCameras() => ApplyCameraAntialiasing(_current.display.graphicPreset);

    /// <summary>
    /// 화면 모드와 해상도만 저장된 값으로 되돌립니다. 함께 바꾼 수직동기화·그래픽 품질은
    /// 확인 대상이 아니었으므로 건드리지 않고 바뀐 채로 둡니다(저장은 아직 안 된 상태).
    /// </summary>
    public void RevertDisplay()
    {
        _current.display.windowMode = _saved.display.windowMode;
        _current.display.resolutionWidth = _saved.display.resolutionWidth;
        _current.display.resolutionHeight = _saved.display.resolutionHeight;
        ApplyDisplay(_current.display);
        Changed?.Invoke();
    }

    public void Discard()
    {
        _current = _saved.Copy();
        ApplyPreview();
        ApplyDeferred(_saved);
        Changed?.Invoke();
        Applied?.Invoke();
    }

    public void SaveCurrent()
    {
        SettingsValues next = _current.Copy();
        _store.Save(next);
        _saved = next;
        ApplyDeferred(_saved);
        Changed?.Invoke();
        Applied?.Invoke();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Application.focusChanged -= OnApplicationFocusChanged;
        if (_voiceChat != null)
            _voiceChat.Changed -= OnVoiceStateChanged;
        Changed = null;
        Applied = null;
    }

    private void ApplyPreview()
    {
        ApplyAudioPreview();
        AudioListener.pause = !Application.isFocused && _current.audio.muteBackground;
        SettingsValues.GameplayValues gameplay = _current.gameplay;
        PlayerCameraController.Local?.ApplyUserSettings(
            MapMouseSensitivity(gameplay.mouseSens), gameplay.fov);
        ApplyVoicePreview();
    }

    private void ApplyAudioPreview()
    {
        _audio?.SetVolumes(_current.audio.master, _current.audio.bgm, _current.audio.sfx);
        // 믹서가 생성되기 전의 개발 씬에서도 전체 음량은 안전하게 동작합니다.
        AudioListener.volume = _audio != null && _audio.IsAvailable
            ? 1f : Mathf.Clamp01(_current.audio.master / 100f);
    }

    private void ApplyDeferred(SettingsValues settings)
    {
        ApplyDisplay(settings.display);
        ApplySavedVoice(settings.audio);
    }

    private void ApplySavedVoice(SettingsValues.AudioValues audio)
    {
        if (_vivox != null && _vivox.IsInitialized)
        {
            _vivox.SetInputMuted(audio.micMuted);
            _ = ApplyVoiceDevicesAsync(audio);
        }
    }

    private void ApplyVoicePreview()
    {
        if (_vivox != null && _vivox.IsInitialized)
            _vivox.SetOutputVolume(_current.audio.voice);
    }

    private void OnVoiceStateChanged(VoiceChatSnapshot _)
    {
        ApplyVoicePreview();
        if (_vivox != null && _vivox.IsInitialized)
            ApplySavedVoice(_saved.audio);
    }

    private async System.Threading.Tasks.Task ApplyVoiceDevicesAsync(SettingsValues.AudioValues audio)
    {
        try
        {
            await _vivox.SetOutputDeviceAsync(audio.voiceOutputDevice);
            await _vivox.SetInputDeviceAsync(audio.voiceInputDevice);
        }
        catch (Exception exception)
        {
            LogPrinter.LogWarning($"음성 장치를 적용하지 못했습니다: {exception.Message}");
        }
    }

    private static void ApplyDisplay(SettingsValues.DisplayValues display)
    {
        string[] levels = QualitySettings.names;
        int qualityIndex = Array.IndexOf(levels, display.graphicPreset);
        if (qualityIndex >= 0)
            QualitySettings.SetQualityLevel(qualityIndex, true);

        // 수직동기화는 <b>품질 레벨을 바꾼 뒤에</b> 걸어야 합니다. vSyncCount 는 전역이
        // 아니라 품질 레벨마다 저장되는 값이라, SetQualityLevel 이 그 레벨에 적혀 있던
        // 값(우리 프로젝트는 세 레벨 모두 0)으로 덮어씁니다. 순서가 반대였을 때는
        // 수직동기화를 켜도 항상 0 으로 눌렸습니다 — 빌드 로그로 확인했습니다.
        QualitySettings.vSyncCount = display.vsync ? 1 : 0;

        ApplyCameraAntialiasing(display.graphicPreset);

        // 여기서부터는 빌드에서만 돕니다. 에디터에서 Screen.SetResolution을 부르면 Game
        // 뷰가 아니라 에디터 창 자체를 흔들어서 작업을 방해합니다. 즉 <b>에디터에서는
        // 화면 모드와 해상도가 눌러도 아무 일도 일어나지 않는 것이 정상</b>이고, 위의
        // 수직동기화·그래픽 품질만 에디터에서도 즉시 반영됩니다. 이 둘을 실제로 확인하려면
        // 빌드로 확인하십시오.
        if (Application.isEditor)
            return;
        // ExclusiveFullScreen 은 쓰지 않습니다. 그 모드는 Windows 디스플레이 모드를 실제로
        // 바꿔서 바탕화면 아이콘 크기와 배치가 흐트러지고, 게임을 꺼도 되돌아오지 않습니다.
        // 값이 0인 예전 파일이 들어와도 테두리 없는 창으로 떨어지게 default 로 받습니다.
        FullScreenMode mode = display.windowMode == 2
            ? FullScreenMode.Windowed
            : FullScreenMode.FullScreenWindow;

        // 테두리 없는 창은 바탕화면 해상도를 그대로 씁니다 — 설정 창도 그렇게 안내하며
        // 해상도 행을 잠급니다. 저장된 해상도를 그대로 넘기면 안내와 달리 더 작은 화면이
        // 바탕화면 크기로 늘어난 채 표시됩니다.
        int width = display.resolutionWidth;
        int height = display.resolutionHeight;
        if (mode == FullScreenMode.FullScreenWindow)
        {
            // 모니터 네이티브입니다. Screen.currentResolution 은 빌드에서 "지금 실행 중인
            // 해상도"라, 전체화면 1280×720 에서 테두리 없는 창으로 바꾸면 바탕화면이
            // 아니라 1280×720 으로 눌러앉습니다.
            DisplayResolutions.NativeSize(out int desktopWidth, out int desktopHeight);
            if (desktopWidth > 0 && desktopHeight > 0)
            {
                width = desktopWidth;
                height = desktopHeight;
            }
        }

        Screen.SetResolution(width, height, mode);

        // 무엇을 실제로 걸었는지 남깁니다. 화면 설정은 "눌렀는데 적용이 됐는지" 밖에서
        // 확인할 방법이 마땅치 않습니다 — 에디터는 이 구간을 통째로 건너뛰고, 빌드는
        // 들여다볼 수가 없어서 팀이 같은 질문을 반복했습니다.
        //
        // <b>보려면 LogPrinter 의 LogTag.Settings 를 true 로 켜고 개발 빌드를 만드십시오.</b>
        // 기본은 꺼짐입니다 — 이 태그는 설정 창이 탭을 그릴 때마다도 찍어서 평소에는
        // 시끄럽습니다. 빌드의 Player.log 는
        // %USERPROFILE%\AppData\LocalLow\TeamSSketch\SSketch\Player.log 에 있습니다.
        LogPrinter.Log(LogTag.Settings,
            $"[Settings] 화면 적용: {width}×{height} / {mode} / 수직동기화 {QualitySettings.vSyncCount} / " +
            $"품질 {QualitySettings.names[QualitySettings.GetQualityLevel()]}");
    }

    private static void ApplyCameraAntialiasing(string preset)
    {
        AntialiasingMode mode = preset == "높음" ? AntialiasingMode.SubpixelMorphologicalAntiAliasing
            : preset == "보통" ? AntialiasingMode.FastApproximateAntialiasing
            : AntialiasingMode.None;
        Camera[] cameras = Camera.allCameras;
        for (int i = 0; i < cameras.Length; i++)
            cameras[i].GetUniversalAdditionalCameraData().antialiasing = mode;
    }

    private void OnApplicationFocusChanged(bool focused)
    {
        AudioListener.pause = !focused && _current.audio.muteBackground;
    }

    private static void Normalize(SettingsValues values)
    {
        // 0(전체화면)이 든 예전 파일은 여기서 테두리 없는 창으로 이관됩니다.
        values.display.windowMode = ClampWindowMode(values.display.windowMode);
        values.display.resolutionWidth = Mathf.Max(640, values.display.resolutionWidth);
        values.display.resolutionHeight = Mathf.Max(480, values.display.resolutionHeight);

        // 해상도 행이 고를 수 있는 값은 16:9 표준 몇 개뿐입니다(DisplayResolutions).
        // 목록에 없는 값이 저장된 채로 남으면 슬라이더가 가리키는 칸과 저장값이 어긋나
        // "변경됨"이 뜨지 않는데 화면은 다른 크기로 떠서 원인을 찾기 어렵습니다.
        // 그래서 불러온 값을 목록 안의 가장 가까운 값으로 맞춰 둡니다.
        DisplayResolutions.Snap(values.display);

        values.display.graphicPreset = NormalizePreset(values.display.graphicPreset);
        values.audio.master = Mathf.Clamp(values.audio.master, 0, 100);
        values.audio.bgm = Mathf.Clamp(values.audio.bgm, 0, 100);
        values.audio.sfx = Mathf.Clamp(values.audio.sfx, 0, 100);
        values.audio.voice = Mathf.Clamp(values.audio.voice, 0, 100);
        values.gameplay.mouseSens = Mathf.Clamp(values.gameplay.mouseSens, 1, 100);
        values.gameplay.fov = Mathf.Clamp(values.gameplay.fov, 60, 110);
        values.inputOverrides ??= string.Empty;
    }

    /// <summary>
    /// 고를 수 있는 화면 모드는 1(테두리 없는 창)과 2(창 모드)뿐입니다. 0(전체화면)이나
    /// 범위 밖 값은 1로 떨어집니다.
    /// </summary>
    private static int ClampWindowMode(int windowMode) => windowMode == 2 ? 2 : 1;

    private static string NormalizePreset(string preset) =>
        preset == "낮음" || preset == "높음" ? preset : "보통";

    private static bool Same(object a, object b) =>
        JsonUtility.ToJson(a) == JsonUtility.ToJson(b);
}
