using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

public sealed class SettingsServiceTests
{
    [TestCase(0, -80f)]
    [TestCase(100, 0f)]
    public void 음량을_dB로_변환한다(int percent, float expected)
    {
        Assert.AreEqual(expected, AudioManager.ToDecibels(percent), .001f);
    }

    [Test]
    public void 감도50은_기존_기본값에_정확히_대응한다()
    {
        Assert.AreEqual(.06f, SettingsService.MapMouseSensitivity(50), .0001f);
    }

    [Test]
    public void 비속어_필터는_표시문자열만_가린다()
    {
        ProfanityWordList list = ScriptableObject.CreateInstance<ProfanityWordList>();
        var serialized = new SerializedObject(list);
        SerializedProperty words = serialized.FindProperty("_words");
        words.arraySize = 1;
        words.GetArrayElementAtIndex(0).stringValue = "나쁜말";
        serialized.ApplyModifiedPropertiesWithoutUndo();
        const string source = "여기에 나쁜말이 있어요";

        string masked = list.Mask(source);

        Assert.AreEqual("여기에 ●●●이 있어요", masked);
        Assert.AreEqual("여기에 나쁜말이 있어요", source);
        UnityEngine.Object.DestroyImmediate(list);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 해상도 목록 (DisplayResolutions)
    //
    // 예전에는 Screen.resolutions를 그대로 써서 이 개발 PC만 해도 27칸(4:3·5:4·16:10
    // 혼재)이 나왔습니다. 이제 16:9 표준 다섯 개 + (필요하면) 바탕화면 네이티브 한 칸만
    // 씁니다.
    // ─────────────────────────────────────────────────────────────────────────

    [Test]
    public void 해상도_목록은_16대9_표준만_담는다()
    {
        List<DisplayResolutions.Option> options = DisplayResolutions.Build(3840, 2160);

        Assert.AreEqual(5, options.Count, "UHD 모니터에서는 표준 다섯 개가 모두 보여야 합니다.");
        foreach (DisplayResolutions.Option option in options)
        {
            Assert.IsFalse(option.IsNativeFallback,
                option.FullText + "는 표준인데 네이티브 꼬리표가 붙었습니다.");
            Assert.AreEqual(16d / 9d, (double)option.Width / option.Height, 0.001d,
                option.FullText + "가 16:9가 아닙니다.");
        }

        Assert.AreEqual("HD", options[0].Tier);
        Assert.AreEqual("UHD", options[4].Tier);
    }

    [Test]
    public void 해상도_목록은_바탕화면보다_큰_값을_뺀다()
    {
        List<DisplayResolutions.Option> options = DisplayResolutions.Build(1920, 1080);

        Assert.AreEqual(3, options.Count);
        Assert.AreEqual("FHD", options[options.Count - 1].Tier,
            "FHD 모니터에 QHD·UHD가 남아 있으면 고를 수 없는 값을 보여 주는 것입니다.");
    }

    [TestCase(2560, 1600)]
    [TestCase(1366, 768)]
    [TestCase(1024, 768)]
    public void 표준이_아닌_모니터는_네이티브_한_칸을_덧붙인다(int width, int height)
    {
        List<DisplayResolutions.Option> options = DisplayResolutions.Build(width, height);

        int nativeCount = 0;
        bool found = false;
        foreach (DisplayResolutions.Option option in options)
        {
            if (!option.IsNativeFallback) continue;
            nativeCount++;
            found |= option.Matches(width, height);
        }

        Assert.AreEqual(1, nativeCount, "네이티브 칸은 정확히 하나여야 합니다.");
        Assert.IsTrue(found,
            width + "×" + height + "를 고를 수 있어야 16:10 노트북 화면이 늘어나지 않습니다.");
    }

    [TestCase(3840, 2160)]
    [TestCase(2560, 1600)]
    [TestCase(1024, 768)]
    [TestCase(0, 0)]
    public void 해상도_목록은_항상_폭_오름차순이다(int width, int height)
    {
        List<DisplayResolutions.Option> options = DisplayResolutions.Build(width, height);

        Assert.IsNotEmpty(options, "고를 값이 없으면 설정 창이 해상도 행을 만들 수 없습니다.");
        for (int i = 1; i < options.Count; i++)
        {
            // 폭이 같은 두 칸이 나올 수 있습니다 — 2560×1600 모니터에서는 QHD(2560×1440)와
            // 네이티브(2560×1600)가 폭이 같습니다. 그때는 높이로 순서가 정해집니다.
            bool ascending = options[i - 1].Width < options[i].Width ||
                (options[i - 1].Width == options[i].Width &&
                 options[i - 1].Height < options[i].Height);
            Assert.IsTrue(ascending,
                "슬라이더 왼쪽이 항상 낮은 해상도여야 합니다: " +
                options[i - 1].FullText + " 뒤에 " + options[i].FullText);
        }
    }

    [Test]
    public void 목록에_없는_저장값은_가장_가까운_칸으로_스냅된다()
    {
        List<DisplayResolutions.Option> uhd = DisplayResolutions.Build(3840, 2160);

        // 1366×768은 16:9에 가깝지만 표준이 아닙니다 — HD로 떨어져야 합니다.
        Assert.AreEqual("HD", uhd[DisplayResolutions.FindClosestIndex(uhd, 1366, 768)].Tier);

        var display = new SettingsValues.DisplayValues
        {
            resolutionWidth = 1366,
            resolutionHeight = 768
        };
        DisplayResolutions.Snap(display);

        List<DisplayResolutions.Option> here = DisplayResolutions.Build();
        int index = DisplayResolutions.FindClosestIndex(
            here, display.resolutionWidth, display.resolutionHeight);
        Assert.IsTrue(here[index].Matches(display.resolutionWidth, display.resolutionHeight),
            "스냅한 값은 이 모니터의 목록에 그대로 있어야 합니다.");
    }

    [Test]
    public void 목록_상한은_실행_중_해상도가_아니라_모니터_네이티브다()
    {
        // 빌드에서 Screen.currentResolution 은 "지금 실행 중인 해상도"다. 그것을 상한으로
        // 쓰면 1280×720 으로 한 번 내려간 사용자는 목록이 HD 한 칸으로 줄어 다시 올라올
        // 방법이 없어진다. 상한은 Screen.resolutions 의 최댓값이어야 한다.
        DisplayResolutions.NativeSize(out int width, out int height);

        int maxWidth = 0, maxHeight = 0;
        foreach (Resolution supported in Screen.resolutions)
        {
            if (supported.width < maxWidth) continue;
            if (supported.width == maxWidth && supported.height <= maxHeight) continue;
            maxWidth = supported.width;
            maxHeight = supported.height;
        }

        if (maxWidth > 0)
        {
            Assert.AreEqual(maxWidth, width, "상한 폭이 모니터가 지원하는 최대 폭과 달라졌습니다.");
            Assert.AreEqual(maxHeight, height, "상한 높이가 모니터가 지원하는 최대 높이와 달라졌습니다.");
        }

        Assert.Greater(width, 0);
        Assert.Greater(height, 0);
        Assert.GreaterOrEqual(width, Screen.width,
            "상한이 지금 창보다 작으면 해상도를 다시 올릴 수 없게 됩니다.");
    }

    [Test]
    public void 낮은_해상도로_실행_중이어도_목록이_한_칸으로_줄지_않는다()
    {
        // NativeSize 가 실행 중 해상도를 따라가면 이 목록이 HD 하나로 줄어든다.
        List<DisplayResolutions.Option> here = DisplayResolutions.Build();

        Assert.GreaterOrEqual(here.Count, 2,
            "고를 칸이 하나뿐이면 해상도를 바꿀 방법이 없습니다. 상한 계산을 의심하십시오.");
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 적용 대상이 프로젝트에 실제로 있는가
    // ─────────────────────────────────────────────────────────────────────────

    [Test]
    public void 그래픽_품질_이름_3종이_프로젝트에_실제로_있다()
    {
        // SettingsService는 품질 프리셋을 이름으로 찾습니다(Array.IndexOf). Quality
        // Settings에서 이름이 하나라도 바뀌면 그 프리셋은 조용히 무시됩니다.
        string[] names = QualitySettings.names;
        foreach (string preset in new[] { "낮음", "보통", "높음" })
        {
            Assert.Contains(preset, names,
                "품질 프리셋 '" + preset + "'이 QualitySettings에 없어 설정이 조용히 무시됩니다.");
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // SettingsService — 저장·적용·되돌리기
    //
    // 실제 설정 파일(<프로젝트>/json/gameSettings.json)을 건드리지 않도록 임시 경로를 쓰는
    // 생성자를 씁니다. 생성자가 QualitySettings와 AudioListener를 실제로 만지므로
    // SetUp/TearDown에서 원래 값으로 되돌립니다.
    // ─────────────────────────────────────────────────────────────────────────

    private string _tempPath;
    private int _savedQualityLevel;

    /// <summary>
    /// 품질 <b>레벨마다</b> 따로 기억합니다. <c>QualitySettings.vSyncCount</c>는 현재
    /// 레벨에 저장되는 값이라, 하나만 기억하면 테스트가 "높음"으로 바꿔 놓은
    /// 수직동기화가 그 레벨에 남아 <c>ProjectSettings/QualitySettings.asset</c>이
    /// 더러워집니다 — 테스트를 돌릴 때마다 커밋할 것이 생깁니다.
    /// </summary>
    private int[] _savedVSyncCounts;
    private float _savedListenerVolume;
    private bool _savedListenerPause;

    [SetUp]
    public void 설정_테스트_준비()
    {
        _tempPath = Path.Combine(Path.GetTempPath(), "SSketchSettingsTests",
            Guid.NewGuid().ToString("N") + ".json");
        _savedQualityLevel = QualitySettings.GetQualityLevel();
        _savedVSyncCounts = new int[QualitySettings.names.Length];
        for (int i = 0; i < _savedVSyncCounts.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            _savedVSyncCounts[i] = QualitySettings.vSyncCount;
        }
        QualitySettings.SetQualityLevel(_savedQualityLevel, false);
        _savedListenerVolume = AudioListener.volume;
        _savedListenerPause = AudioListener.pause;
    }

    [TearDown]
    public void 설정_테스트_정리()
    {
        for (int i = 0; i < _savedVSyncCounts.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            QualitySettings.vSyncCount = _savedVSyncCounts[i];
        }
        QualitySettings.SetQualityLevel(_savedQualityLevel, true);
        AudioListener.volume = _savedListenerVolume;
        AudioListener.pause = _savedListenerPause;
        LogAssert.ignoreFailingMessages = false;

        string directory = Path.GetDirectoryName(_tempPath);
        if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory)) return;
        try { Directory.Delete(directory, true); }
        catch (IOException) { /* 같은 폴더를 쓰는 다른 실행이 있으면 남겨 둡니다. */ }
    }

    /// <summary>
    /// 이 모니터에서 실제로 고를 수 있는 칸을 기본값으로 씁니다. 해상도를 하드코딩하면
    /// 목록이 다른 PC에서 스냅 때문에 테스트가 깨집니다.
    /// </summary>
    private static SettingsValues Defaults()
    {
        List<DisplayResolutions.Option> options = DisplayResolutions.Build();
        var values = new SettingsValues();
        values.display.windowMode = 1;
        values.display.resolutionWidth = options[0].Width;
        values.display.resolutionHeight = options[0].Height;
        values.display.vsync = false;
        values.display.graphicPreset = "보통";
        return values;
    }

    private static DisplayResolutions.Option OtherResolution()
    {
        List<DisplayResolutions.Option> options = DisplayResolutions.Build();
        return options[options.Count - 1];
    }

    [Test]
    public void 저장한_설정은_다음_실행에_그대로_돌아온다()
    {
        DisplayResolutions.Option other = OtherResolution();
        using (var first = new SettingsService(_tempPath, Defaults()))
        {
            first.SetDisplay(2, other.Width, other.Height, true, "높음");
            first.SetAudio(33, 44, 55, 66, string.Empty, string.Empty, true, false);
            first.SetGameplay(72, 99, false);
            if (first.Apply()) first.ConfirmDisplay();
        }

        using (var second = new SettingsService(_tempPath, Defaults()))
        {
            SettingsValues saved = second.Saved;
            Assert.AreEqual(2, saved.display.windowMode);
            Assert.AreEqual(other.Width, saved.display.resolutionWidth);
            Assert.AreEqual(other.Height, saved.display.resolutionHeight);
            Assert.IsTrue(saved.display.vsync);
            Assert.AreEqual("높음", saved.display.graphicPreset);
            Assert.AreEqual(33, saved.audio.master);
            Assert.AreEqual(66, saved.audio.voice);
            Assert.IsTrue(saved.audio.micMuted);
            Assert.AreEqual(72, saved.gameplay.mouseSens);
            Assert.AreEqual(99, saved.gameplay.fov);
            Assert.IsFalse(saved.gameplay.profanityFilter);
            Assert.IsFalse(second.AnyDirty, "불러온 직후에는 변경됨 표시가 뜨지 않아야 합니다.");
        }
    }

    [Test]
    public void 화면모드와_해상도만_15초_확인을_요구한다()
    {
        using var settings = new SettingsService(_tempPath, Defaults());
        SettingsValues.DisplayValues d = settings.Current.display;

        settings.SetDisplay(d.windowMode, d.resolutionWidth, d.resolutionHeight, !d.vsync, "높음");
        Assert.IsTrue(settings.AnyDirty);
        Assert.IsFalse(settings.HasScreenCriticalChanges,
            "수직동기화·품질은 화면이 계속 보이므로 확인창 없이 적용합니다.");
        Assert.IsFalse(settings.Apply(), "확인이 필요 없으면 Apply가 곧바로 저장합니다.");
        Assert.IsFalse(settings.AnyDirty);

        DisplayResolutions.Option other = OtherResolution();
        settings.SetDisplay(d.windowMode, other.Width, other.Height, true, "높음");
        Assert.IsTrue(settings.HasScreenCriticalChanges);
        Assert.IsTrue(settings.Apply(), "해상도를 바꾸면 되돌리기 확인이 필요합니다.");
        Assert.IsTrue(settings.AnyDirty, "확인 전에는 아직 저장되지 않은 상태입니다.");
    }

    [Test]
    public void 되돌리기는_화면모드와_해상도만_되돌린다()
    {
        using var settings = new SettingsService(_tempPath, Defaults());
        SettingsValues before = settings.Saved;
        DisplayResolutions.Option other = OtherResolution();

        settings.SetDisplay(2, other.Width, other.Height, true, "높음");
        Assert.IsTrue(settings.Apply());
        settings.RevertDisplay();

        SettingsValues.DisplayValues now = settings.Current.display;
        Assert.AreEqual(before.display.windowMode, now.windowMode);
        Assert.AreEqual(before.display.resolutionWidth, now.resolutionWidth);
        Assert.AreEqual(before.display.resolutionHeight, now.resolutionHeight);
        Assert.IsTrue(now.vsync, "확인 대상이 아니었던 수직동기화는 바뀐 채로 남습니다.");
        Assert.AreEqual("높음", now.graphicPreset);
    }

    [Test]
    public void 저장하지_않고_버리면_저장값으로_돌아온다()
    {
        using var settings = new SettingsService(_tempPath, Defaults());
        SettingsValues before = settings.Saved;

        settings.SetAudio(1, 2, 3, 4, string.Empty, string.Empty, true, false);
        settings.SetGameplay(11, 61, false);
        Assert.IsTrue(settings.AnyDirty);

        settings.Discard();

        Assert.IsFalse(settings.AnyDirty);
        Assert.AreEqual(JsonUtility.ToJson(before), JsonUtility.ToJson(settings.Current));
    }

    [Test]
    public void 탭별_기본값_되돌리기는_그_탭만_건드린다()
    {
        using var settings = new SettingsService(_tempPath, Defaults());

        settings.SetAudio(1, 2, 3, 4, string.Empty, string.Empty, true, false);
        settings.SetGameplay(11, 61, false);
        settings.Reset(SettingsTab.Gameplay);

        SettingsValues current = settings.Current;
        SettingsValues defaults = settings.Defaults;
        Assert.AreEqual(defaults.gameplay.mouseSens, current.gameplay.mouseSens);
        Assert.AreEqual(defaults.gameplay.fov, current.gameplay.fov);
        Assert.IsTrue(current.gameplay.profanityFilter);
        Assert.AreEqual(1, current.audio.master, "소리 탭은 건드리지 않아야 합니다.");
    }

    [Test]
    public void 범위를_벗어난_값은_경계로_잘린다()
    {
        using var settings = new SettingsService(_tempPath, Defaults());

        settings.SetGameplay(-50, 500, true);
        settings.SetAudio(-10, 900, 50, 50, null, null, false, false);
        settings.SetDisplay(9, 10, 10, false, "없는품질");

        SettingsValues current = settings.Current;
        Assert.AreEqual(1, current.gameplay.mouseSens);
        Assert.AreEqual(110, current.gameplay.fov);
        Assert.AreEqual(0, current.audio.master);
        Assert.AreEqual(100, current.audio.bgm);
        // 화면 모드는 1(테두리 없는 창)과 2(창 모드)뿐이라 범위 밖은 1로 떨어진다.
        Assert.AreEqual(1, current.display.windowMode);

        Assert.AreEqual(640, current.display.resolutionWidth);
        Assert.AreEqual(480, current.display.resolutionHeight);
        Assert.AreEqual("보통", current.display.graphicPreset);
    }

    [TestCase(true, 1)]
    [TestCase(false, 0)]
    public void 수직동기화는_품질_레벨에_덮어써지지_않는다(bool vsync, int expected)
    {
        // vSyncCount 는 전역이 아니라 품질 레벨마다 저장되는 값이다. 그래서
        // SetQualityLevel 을 vSyncCount 를 건 뒤에 부르면 레벨에 적혀 있던 값(이 프로젝트는
        // 세 레벨 모두 0)이 우리 설정을 덮어썼고, 수직동기화를 켜도 항상 꺼졌다.
        using var settings = new SettingsService(_tempPath, Defaults());
        SettingsValues.DisplayValues d = settings.Current.display;

        settings.SetDisplay(d.windowMode, d.resolutionWidth, d.resolutionHeight, vsync, "높음");
        if (settings.Apply()) settings.ConfirmDisplay();

        Assert.AreEqual(expected, QualitySettings.vSyncCount,
            "품질 레벨을 바꾸면서 수직동기화 설정이 덮어써졌습니다.");
        Assert.AreEqual("높음", QualitySettings.names[QualitySettings.GetQualityLevel()],
            "품질 레벨도 함께 적용돼야 합니다.");
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 바꾼 키 배치(inputOverrides)
    //
    // 예전에는 저장 직전에 JSON 안에 "overridePath" 가 있는지 보고 없으면 통째로
    // 버렸다. InputSystem 이 실제로 쓰는 키는 "path" 라서 바꾼 키가 전부 사라졌다 —
    // 설정 창에는 새 키가 보이는데 게임은 예전 키로 움직였다.
    // ─────────────────────────────────────────────────────────────────────────

    [Test]
    public void 바꾼_키_배치가_저장되고_다음_실행에_돌아온다()
    {
        InputActionAsset asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(
            "Assets/Game/Features/Player/Input/PlayerControls.inputactions");
        Assert.IsNotNull(asset, "PlayerControls.inputactions 를 찾지 못했습니다.");

        var authored = UnityEngine.Object.Instantiate(asset);
        InputAction jump = authored.FindActionMap("Player", true).FindAction("Jump", true);
        jump.ApplyBindingOverride(0, "<Keyboard>/j");
        string json = authored.SaveBindingOverridesAsJson();
        Assert.IsNotEmpty(json, "오버라이드를 걸었는데 JSON 이 비었습니다.");

        using (var first = new SettingsService(_tempPath, Defaults()))
        {
            first.SetInputOverrides(json);
            Assert.IsTrue(first.AnyDirty, "키를 바꿨으면 '변경됨'이 떠야 합니다.");
            if (first.Apply()) first.ConfirmDisplay();
        }

        string saved;
        using (var second = new SettingsService(_tempPath, Defaults()))
        {
            saved = second.Saved.inputOverrides;
        }
        Assert.IsNotEmpty(saved, "저장 과정에서 바꾼 키가 버려졌습니다.");

        // 게임 쪽(PlayerInputReader)이 하는 일을 그대로 해서 실제로 먹는지 본다.
        var applied = UnityEngine.Object.Instantiate(asset);
        applied.LoadBindingOverridesFromJson(saved);
        InputAction appliedJump = applied.FindActionMap("Player", true).FindAction("Jump", true);
        Assert.AreEqual("<Keyboard>/j", appliedJump.bindings[0].effectivePath,
            "저장된 값을 게임에 실으면 바꾼 키가 나와야 합니다.");

        UnityEngine.Object.DestroyImmediate(authored);
        UnityEngine.Object.DestroyImmediate(applied);
    }

    [Test]
    public void 바꾼_키가_없으면_변경됨이_뜨지_않는다()
    {
        using var settings = new SettingsService(_tempPath, Defaults());

        // 오버라이드가 없을 때 InputSystem 이 주는 값이 빈 문자열이다.
        settings.SetInputOverrides(string.Empty);
        Assert.AreEqual(string.Empty, settings.Current.inputOverrides);
        Assert.IsFalse(settings.AnyDirty);

        settings.SetInputOverrides(null);
        Assert.IsFalse(settings.AnyDirty);

        settings.SetInputOverrides("   ");
        Assert.IsFalse(settings.AnyDirty, "공백만 든 값이 변경으로 잡히면 안 됩니다.");
    }

    [TestCase(0, 1, TestName = "전체화면(0)은 테두리 없는 창으로 이관된다")]
    [TestCase(1, 1, TestName = "테두리 없는 창(1)은 그대로다")]
    [TestCase(2, 2, TestName = "창 모드(2)는 그대로다")]
    [TestCase(9, 1, TestName = "범위 밖은 테두리 없는 창으로 떨어진다")]
    public void 화면_모드는_테두리없는창과_창모드_둘뿐이다(int input, int expected)
    {
        using var settings = new SettingsService(_tempPath, Defaults());
        SettingsValues.DisplayValues d = settings.Current.display;

        settings.SetDisplay(input, d.resolutionWidth, d.resolutionHeight, d.vsync, d.graphicPreset);

        Assert.AreEqual(expected, settings.Current.display.windowMode,
            "전체화면은 Windows 디스플레이 모드를 바꿔 바탕화면 아이콘까지 흐트러뜨립니다.");
    }

    [Test]
    public void 전체화면이_저장된_예전_파일은_불러올_때_이관된다()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_tempPath));
        SettingsValues old = Defaults();
        old.display.windowMode = 0;   // 예전 "전체화면"
        File.WriteAllText(_tempPath, JsonUtility.ToJson(old, true));

        using var settings = new SettingsService(_tempPath, Defaults());

        Assert.AreEqual(1, settings.Saved.display.windowMode);
        Assert.IsFalse(settings.AnyDirty, "이관은 조용히 끝나야 합니다 — '변경됨'이 뜨면 안 됩니다.");
    }

    [Test]
    public void 손상된_설정_파일은_기본값으로_열리고_파일을_지우지_않는다()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_tempPath));
        const string broken = "{ 이건 json이 아닙니다";
        File.WriteAllText(_tempPath, broken);
        LogAssert.ignoreFailingMessages = true;

        using (var settings = new SettingsService(_tempPath, Defaults()))
        {
            Assert.AreEqual(JsonUtility.ToJson(Defaults()), JsonUtility.ToJson(settings.Saved));
            Assert.IsFalse(settings.AnyDirty);
        }

        Assert.AreEqual(broken, File.ReadAllText(_tempPath),
            "읽지 못한 파일을 말없이 덮어쓰면 사용자가 되살릴 방법이 없습니다.");
    }

    [Test]
    public void 버전이_다른_설정_파일은_기본값으로_열린다()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_tempPath));
        SettingsValues old = Defaults();
        old.version = 1;
        old.audio.master = 7;
        File.WriteAllText(_tempPath, JsonUtility.ToJson(old, true));
        LogAssert.ignoreFailingMessages = true;

        using var settings = new SettingsService(_tempPath, Defaults());

        Assert.AreEqual(Defaults().audio.master, settings.Saved.audio.master);
        Assert.AreEqual(2, settings.Saved.version);
    }
}
