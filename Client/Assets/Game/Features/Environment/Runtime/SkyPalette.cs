using UnityEngine;

/// <summary>
/// 하루의 한 시점에서의 하늘·빛 값입니다. <see cref="EnvironmentLighting"/>과 항목이
/// 겹치지만 일부러 분리했습니다 — 이쪽은 "시각이 정하는 기준값"이고, 저쪽은 "날씨까지
/// 얹은 이번 프레임의 최종값"입니다. 하나로 합치면 날씨가 팔레트를 덮어써서 다음 시각
/// 보간이 어긋납니다.
/// </summary>
public struct SkyPaletteKey
{
    /// <summary>이 값이 정확히 나타나는 시각(0~24)입니다.</summary>
    public float Hour;

    public Color SkyTint;
    public Color GroundColor;
    public float Exposure;
    public float AtmosphereThickness;

    /// <summary>지평선 위에 있는 천체(낮에는 해, 밤에는 달)의 색과 세기입니다.
    /// 두 천체가 값을 나눠 갖지 않는 이유는, 해와 달이 동시에 밝을 일이 없기
    /// 때문입니다 — 하나가 지면서 다른 하나가 뜹니다.</summary>
    public Color SunColor;
    public float SunIntensity;

    public Color FillColor;
    public float FillIntensity;
    public Color AmbientColor;

    public Color FogColor;
    public float FogStart;
    public float FogEnd;

    public static SkyPaletteKey Lerp(SkyPaletteKey a, SkyPaletteKey b, float t) => new SkyPaletteKey
    {
        Hour = Mathf.Lerp(a.Hour, b.Hour, t),
        SkyTint = Color.Lerp(a.SkyTint, b.SkyTint, t),
        GroundColor = Color.Lerp(a.GroundColor, b.GroundColor, t),
        Exposure = Mathf.Lerp(a.Exposure, b.Exposure, t),
        AtmosphereThickness = Mathf.Lerp(a.AtmosphereThickness, b.AtmosphereThickness, t),
        SunColor = Color.Lerp(a.SunColor, b.SunColor, t),
        SunIntensity = Mathf.Lerp(a.SunIntensity, b.SunIntensity, t),
        FillColor = Color.Lerp(a.FillColor, b.FillColor, t),
        FillIntensity = Mathf.Lerp(a.FillIntensity, b.FillIntensity, t),
        AmbientColor = Color.Lerp(a.AmbientColor, b.AmbientColor, t),
        FogColor = Color.Lerp(a.FogColor, b.FogColor, t),
        FogStart = Mathf.Lerp(a.FogStart, b.FogStart, t),
        FogEnd = Mathf.Lerp(a.FogEnd, b.FogEnd, t),
    };
}

/// <summary>
/// 시각 → 하늘 값. 낮과 밤 사이를 직선으로 잇지 않고 중간 시각에 열쇠를 박아 둡니다.
/// 새벽과 저녁이 "어두운 낮"이 아니기 때문입니다 — 해가 대기를 비스듬히 통과하면서
/// 파란빛이 흩어져 없어지고 주황·보라만 남는데, 낮 파랑과 밤 남색을 그냥 섞으면
/// 그 색이 어디에서도 나오지 않습니다.
///
/// 낮과 밤 열쇠는 <see cref="DayNightController"/>가 직렬화해 둔 값을 그대로 받습니다.
/// MR 107 에서 팩 데모와 대조해 맞춘 값이라 여기서 다시 정하면 두 벌이 갈라집니다.
/// 이 파일이 새로 정하는 것은 그 사이의 네 시점뿐입니다.
/// </summary>
public sealed class SkyPalette
{
    private readonly SkyPaletteKey[] _keys;

    /// <summary>시각 오름차순이어야 합니다. 마지막 열쇠 다음은 첫 열쇠로 이어집니다.</summary>
    public SkyPalette(SkyPaletteKey[] keys)
    {
        _keys = keys;
    }

    public SkyPaletteKey Evaluate(float hour)
    {
        if (_keys == null || _keys.Length == 0)
        {
            return default(SkyPaletteKey);
        }

        if (_keys.Length == 1)
        {
            return _keys[0];
        }

        hour = SkyClock.Normalize(hour);

        // 마지막 열쇠 뒤(혹은 첫 열쇠 앞)는 자정을 넘어 첫 열쇠로 이어집니다.
        int lower = -1;
        for (int i = 0; i < _keys.Length; i++)
        {
            if (_keys[i].Hour <= hour) lower = i;
        }

        SkyPaletteKey a;
        SkyPaletteKey b;
        float span;
        float offset;

        if (lower < 0)
        {
            // 첫 열쇠보다 이른 시각 — 어젯밤 마지막 열쇠에서 이어져 옵니다.
            a = _keys[_keys.Length - 1];
            b = _keys[0];
            span = b.Hour + SkyClock.HoursPerDay - a.Hour;
            offset = hour + SkyClock.HoursPerDay - a.Hour;
        }
        else if (lower == _keys.Length - 1)
        {
            a = _keys[lower];
            b = _keys[0];
            span = b.Hour + SkyClock.HoursPerDay - a.Hour;
            offset = hour - a.Hour;
        }
        else
        {
            a = _keys[lower];
            b = _keys[lower + 1];
            span = b.Hour - a.Hour;
            offset = hour - a.Hour;
        }

        float t = span <= 0.0001f ? 0f : Mathf.Clamp01(offset / span);

        // 열쇠 사이를 직선으로 지나면 열쇠에 닿을 때마다 변화 속도가 꺾여 눈에 띕니다.
        return SkyPaletteKey.Lerp(a, b, Mathf.SmoothStep(0f, 1f, t));
    }

    private static Color Rgb(float r, float g, float b)
    {
        return new Color(r / 255f, g / 255f, b / 255f);
    }

    /// <summary>
    /// 기본 하루입니다. 낮·밤은 넘겨받은 값을 그대로 쓰고, 그 사이 다섯 시점만 여기서
    /// 정합니다. 시각은 <see cref="SkyClock"/>의 페이즈 구간과 맞춰 두었습니다 —
    /// <b>저녁(17.8·19.2시)은 페이즈가 아니라 낮→밤 전환 컷씬이 지나가는 구간</b>이고,
    /// 새벽(5.2시)은 밤→아침 컷씬, 일출(6.6시)은 아침 페이즈 안에 있습니다. 밤 열쇠는 <see cref="SkyClock.NightSkyStartHour"/>보다
    /// 앞이어야 합니다 — 이유는 그 상수 쪽에 적어 두었습니다.
    /// </summary>
    public static SkyPalette BuildDefault(SkyPaletteKey day, SkyPaletteKey night)
    {
        // 새벽 05:12 — 해는 아직 지평선 아래입니다. 남색이 걷히고 보라가 돌기 시작합니다.
        SkyPaletteKey dawn = night;
        dawn.Hour = 5.2f;
        dawn.SkyTint = Rgb(58f, 48f, 92f);
        dawn.GroundColor = Rgb(30f, 26f, 42f);
        dawn.Exposure = 0.45f;
        dawn.AtmosphereThickness = 1.05f;
        dawn.SunColor = Rgb(150f, 126f, 190f);
        dawn.SunIntensity = 0.42f;
        dawn.FillColor = Rgb(96f, 108f, 170f);
        dawn.FillIntensity = 0.22f;
        dawn.AmbientColor = Rgb(92f, 88f, 118f);
        dawn.FogColor = Rgb(74f, 66f, 104f);
        dawn.FogStart = 22f;
        dawn.FogEnd = 240f;

        // 일출 06:36 — 해가 막 올라와 지면을 낮은 각도로 훑습니다. 가장 붉은 순간입니다.
        SkyPaletteKey sunrise = dawn;
        sunrise.Hour = 6.6f;
        sunrise.SkyTint = Rgb(224f, 142f, 116f);
        sunrise.GroundColor = Rgb(140f, 112f, 92f);
        sunrise.Exposure = 0.95f;
        sunrise.AtmosphereThickness = 1.15f;
        sunrise.SunColor = Rgb(255f, 164f, 106f);
        sunrise.SunIntensity = 1.05f;
        sunrise.FillColor = Rgb(126f, 150f, 210f);
        sunrise.FillIntensity = 0.42f;
        sunrise.AmbientColor = Rgb(136f, 124f, 130f);
        sunrise.FogColor = Rgb(226f, 168f, 138f);
        sunrise.FogStart = 28f;
        sunrise.FogEnd = 320f;

        // 아침 09:00 — 붉은 기가 빠지고 낮 색으로 들어섭니다. 낮 값에서 살짝만 따뜻하게
        // 두어 일출에서 넘어오는 흐름이 끊기지 않게 합니다.
        SkyPaletteKey morning = day;
        morning.Hour = 9f;
        morning.Exposure = day.Exposure * 0.92f;
        morning.SunColor = Color.Lerp(day.SunColor, Rgb(255f, 196f, 150f), 0.35f);
        morning.SunIntensity = day.SunIntensity * 0.92f;
        morning.FogColor = Color.Lerp(day.FogColor, Rgb(238f, 208f, 186f), 0.35f);

        // 낮 12:00 — 넘겨받은 값 그대로입니다.
        day.Hour = 12f;

        // 늦은 오후 16:00 — 아직 낮입니다. 낮 값을 붙들어 두는 열쇠라, 정오에서 저녁까지
        // 한 번에 보간되어 오후 내내 노을이 지는 것처럼 보이는 일을 막습니다.
        SkyPaletteKey afternoon = day;
        afternoon.Hour = 16f;

        // 저녁 황금빛 17:48 — 해가 낮아 빛이 길고 따뜻합니다. 낮 페이즈는 16시에
        // 끝나므로 이 색은 전환 컷씬 안에서만 보입니다.
        SkyPaletteKey golden = day;
        golden.Hour = 17.8f;
        golden.SkyTint = Rgb(232f, 176f, 120f);
        golden.GroundColor = Rgb(150f, 128f, 88f);
        golden.Exposure = day.Exposure * 0.85f;
        golden.AtmosphereThickness = 0.95f;
        golden.SunColor = Rgb(255f, 190f, 118f);
        golden.SunIntensity = day.SunIntensity * 0.85f;
        golden.FillColor = Rgb(140f, 162f, 214f);
        golden.FillIntensity = 0.46f;
        golden.AmbientColor = Rgb(134f, 126f, 126f);
        golden.FogColor = Rgb(240f, 198f, 148f);
        golden.FogStart = 34f;
        golden.FogEnd = 360f;

        // 일몰 19:12 — 해가 지평선 아래로 내려간 직후입니다. 빛은 거의 없는데 하늘만
        // 붉게 남는, 저녁에서 가장 눈에 띄는 구간입니다.
        SkyPaletteKey sunset = golden;
        sunset.Hour = 19.2f;
        sunset.SkyTint = Rgb(196f, 96f, 84f);
        sunset.GroundColor = Rgb(84f, 60f, 62f);
        sunset.Exposure = 0.55f;
        sunset.AtmosphereThickness = 1.2f;
        sunset.SunColor = Rgb(226f, 122f, 96f);
        sunset.SunIntensity = 0.62f;
        sunset.FillColor = Rgb(104f, 122f, 186f);
        sunset.FillIntensity = 0.3f;
        sunset.AmbientColor = Rgb(112f, 100f, 112f);
        sunset.FogColor = Rgb(190f, 122f, 108f);
        sunset.FogStart = 26f;
        sunset.FogEnd = 290f;

        // 밤 19:48 — 넘겨받은 값 그대로입니다. 밤 페이즈(21시)가 시작하기 전이라
        // 플레이어는 이 열쇠를 전환 컷씬의 끝자락에서 지나칩니다.
        //
        // 20.8시가 아니라 19.8시인 이유는 하늘 사진 때문입니다. SkyClock.NightSkyStartHour
        // 가 밤 사진을 켜는 시점이고, 그 전에 팔레트가 밤에 닿아 있어야 별 사진에 일몰의
        // 주황 틴트가 곱해지지 않습니다.
        night.Hour = 19.8f;

        // 자정 23:30 — 하루에서 가장 어두운 때입니다.
        //
        // <b>이 열쇠가 없으면 밤이 갈수록 밝아집니다.</b> 밤(19.8시) 다음 열쇠가 새벽
        // (5.2시)뿐이면 그 사이가 통째로 보간되어, 밤 페이즈(21~26시)가 새벽 쪽으로
        // 꾸준히 올라갑니다 — 한밤중에 들어설수록 화면이 밝아지는 셈입니다.
        //
        // 값은 밤 열쇠를 눌러 만듭니다. 달빛(SunIntensity)을 0으로 떨어뜨리지 않는 것은
        // 밤이 보강·사보타주를 하는 <b>플레이 구간</b>이기 때문입니다 — 형태가 안 보이면
        // 어두운 게 아니라 못 하는 게 됩니다. 더 어둡게/밝게는 이 배율만 만지면 됩니다.
        SkyPaletteKey midnight = night;
        midnight.Hour = 23.5f;
        midnight.SkyTint = night.SkyTint * 0.7f;
        midnight.GroundColor = night.GroundColor * 0.6f;
        midnight.Exposure = night.Exposure * 0.62f;
        midnight.SunIntensity = night.SunIntensity * 0.45f;
        midnight.FillIntensity = night.FillIntensity * 0.5f;
        midnight.AmbientColor = night.AmbientColor * 0.55f;
        midnight.FogColor = night.FogColor * 0.6f;

        return new SkyPalette(new SkyPaletteKey[]
        {
            dawn, sunrise, morning, day, afternoon, golden, sunset, night, midnight,
        });
    }
}
