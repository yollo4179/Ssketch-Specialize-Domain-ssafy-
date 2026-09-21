using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 설정 창 "해상도" 행이 고를 수 있는 후보 목록입니다.
///
/// 예전에는 <c>Screen.resolutions</c>를 그대로 썼습니다. 그러면 이 개발 PC만 해도
/// 27칸(4:3·5:4·16:10이 뒤섞인)이 나와서, 어느 값을 골라야 하는지 알 수 없고 화살표를
/// 스무 번 눌러야 원하는 칸에 닿았습니다. 그래서 <b>16:9 표준 해상도 다섯 개</b>만
/// 남기고, 슬라이더 한 번에 끝에서 끝까지 갈 수 있게 바꿨습니다.
///
/// 목록은 항상 폭 오름차순이라 슬라이더 왼쪽이 낮은 해상도, 오른쪽이 높은 해상도입니다.
/// </summary>
/// <remarks>
/// 16:9가 아닌 모니터(이 개발 PC는 2880×1800, 16:10)에서 표준만 남기면 네이티브
/// 해상도를 고를 수 없게 됩니다. 그래서 바탕화면 해상도가 표준 목록에 없을 때만
/// <b>한 칸</b>을 맨 뒤에 덧붙입니다. "표준 몇 개"라는 원칙을 깨지 않으면서
/// 늘어나거나 잘리지 않는 네이티브 선택지를 남기는 타협입니다.
/// </remarks>
public static class DisplayResolutions
{
    /// <summary>바탕화면 네이티브 해상도가 표준 목록에 없을 때 붙는 꼬리표입니다.</summary>
    public const string NativeTier = "모니터 기본";

    /// <summary>해상도 한 칸입니다. 저장은 인덱스가 아니라 실제 폭·높이로 합니다 —
    /// 모니터가 바뀌면 인덱스가 다른 해상도를 가리킵니다.</summary>
    public readonly struct Option
    {
        public readonly int Width;
        public readonly int Height;

        /// <summary>등급 이름입니다(HD / HD+ / FHD / QHD / UHD / 모니터 기본).</summary>
        public readonly string Tier;

        public Option(int width, int height, string tier)
        {
            Width = width;
            Height = height;
            Tier = tier;
        }

        public bool IsNativeFallback => Tier == NativeTier;

        /// <summary>"1920 × 1080" 형태입니다. 곱셈 기호는 프로토타입 표기를 따릅니다.</summary>
        public string SizeText => $"{Width} × {Height}";

        /// <summary>"1920 × 1080 (FHD)" 형태입니다. 드롭다운 한 칸에 찍는 문구입니다.</summary>
        public string FullText => $"{SizeText} ({Tier})";

        public bool Matches(int width, int height) => Width == width && Height == height;
    }

    /// <summary>
    /// 16:9 표준 해상도입니다. <b>여기가 목록의 유일한 원본입니다</b> — 칸을 늘리거나
    /// 줄이려면 이 배열만 고치면 됩니다. 폭 오름차순을 유지하십시오.
    /// </summary>
    private static readonly Option[] Standards =
    {
        new Option(1280, 720, "HD"),
        new Option(1600, 900, "HD+"),
        new Option(1920, 1080, "FHD"),
        new Option(2560, 1440, "QHD"),
        new Option(3840, 2160, "UHD")
    };

    /// <summary>지금 이 모니터에서 고를 수 있는 해상도 목록입니다.</summary>
    public static List<Option> Build()
    {
        NativeSize(out int width, out int height);
        return Build(width, height);
    }

    /// <summary>
    /// 이 모니터가 낼 수 있는 <b>가장 큰 해상도</b>입니다. 목록의 상한이자 "테두리 없는 창"이
    /// 쓸 크기입니다.
    /// </summary>
    /// <remarks>
    /// <b><see cref="Screen.currentResolution"/>을 쓰면 안 됩니다.</b> 에디터에서는
    /// 바탕화면 해상도를 돌려주지만 <b>빌드에서는 "지금 실행 중인 해상도"</b>입니다.
    /// 그래서 빌드에서 1280×720으로 한 번 내려가면 그다음부터 상한이 1280×720이 되어
    /// 목록이 HD 한 칸으로 줄고, <b>사용자가 해상도를 다시 올릴 방법이 없어집니다.</b>
    /// 저장값까지 <see cref="Snap"/>으로 끌려 내려가 그 상태로 굳습니다.
    ///
    /// <see cref="Screen.resolutions"/>는 모니터가 지원하는 전체화면 해상도 목록이고
    /// 실행 중 해상도와 무관하게 고정이므로, 그 최댓값을 네이티브로 씁니다.
    /// </remarks>
    public static void NativeSize(out int width, out int height)
    {
        width = 0;
        height = 0;

        Resolution[] supported = Screen.resolutions;
        for (int i = 0; i < supported.Length; i++)
        {
            if (supported[i].width < width) continue;
            if (supported[i].width == width && supported[i].height <= height) continue;
            width = supported[i].width;
            height = supported[i].height;
        }

        // 목록이 빈 환경(일부 가상 디스플레이·헤드리스)에서는 차선책으로 내려갑니다.
        if (width > 0 && height > 0) return;
        Resolution current = Screen.currentResolution;
        width = current.width > 0 ? current.width : Screen.width;
        height = current.height > 0 ? current.height : Screen.height;
    }

    /// <summary>
    /// 바탕화면 크기를 직접 넘기는 판입니다(테스트용). 바탕화면보다 큰 표준은 빼고,
    /// 바탕화면 해상도가 표준에 없으면 맨 뒤에 한 칸 덧붙입니다.
    /// </summary>
    public static List<Option> Build(int desktopWidth, int desktopHeight)
    {
        var result = new List<Option>(Standards.Length + 1);

        // 바탕화면 크기를 못 읽는 상황(헤드리스·배치 빌드)에서는 거르지 않습니다.
        // 빈 목록을 돌려주면 설정 창이 해상도 행을 만들 수 없습니다.
        bool unknownDesktop = desktopWidth <= 0 || desktopHeight <= 0;
        foreach (Option standard in Standards)
        {
            if (unknownDesktop ||
                (standard.Width <= desktopWidth && standard.Height <= desktopHeight))
                result.Add(standard);
        }

        // 바탕화면이 가장 작은 표준보다도 작으면 위 필터가 전부 걸러냅니다. 그래도
        // 고를 값은 하나 있어야 하므로 HD를 남깁니다.
        if (result.Count == 0)
            result.Add(Standards[0]);

        if (!unknownDesktop && !Contains(result, desktopWidth, desktopHeight))
            result.Add(new Option(desktopWidth, desktopHeight, NativeTier));

        // 슬라이더 왼쪽이 항상 낮은 해상도여야 합니다. 덧붙인 네이티브 칸이 HD보다 작은
        // 모니터(1024×768 등)에서는 추가 순서만으로는 오름차순이 깨집니다.
        result.Sort((a, b) => a.Width != b.Width
            ? a.Width.CompareTo(b.Width)
            : a.Height.CompareTo(b.Height));

        return result;
    }

    /// <summary>
    /// 저장된 폭·높이에 가장 가까운 칸입니다. 모니터를 바꿨거나 옛 설정 파일이
    /// 목록에 없는 값을 들고 있을 때 쓰입니다. 목록이 비어 있으면 -1입니다.
    /// </summary>
    public static int FindClosestIndex(IReadOnlyList<Option> options, int width, int height)
    {
        if (options == null || options.Count == 0)
            return -1;

        int best = 0;
        int bestScore = int.MaxValue;
        for (int i = 0; i < options.Count; i++)
        {
            int score = Mathf.Abs(options[i].Width - width) +
                Mathf.Abs(options[i].Height - height);
            if (score >= bestScore)
                continue;
            bestScore = score;
            best = i;
        }

        return best;
    }

    /// <summary>
    /// 저장값을 목록 안의 값으로 맞춥니다. 목록에 없는 값이 저장된 채로 남으면
    /// <b>슬라이더가 가리키는 칸과 실제 저장값이 어긋나</b> "변경됨" 표시가 뜨지 않는데
    /// 화면은 다른 크기로 떠서 원인을 찾기 어렵습니다.
    /// </summary>
    public static void Snap(SettingsValues.DisplayValues display)
    {
        if (display == null)
            return;

        List<Option> options = Build();
        int index = FindClosestIndex(options, display.resolutionWidth, display.resolutionHeight);
        if (index < 0)
            return;

        display.resolutionWidth = options[index].Width;
        display.resolutionHeight = options[index].Height;
    }

    private static bool Contains(List<Option> options, int width, int height)
    {
        for (int i = 0; i < options.Count; i++)
            if (options[i].Matches(width, height))
                return true;
        return false;
    }
}
