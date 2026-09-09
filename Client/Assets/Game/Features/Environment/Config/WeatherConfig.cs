using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 날씨 목록입니다. 각 항목은 낮/밤이 만든 기준값(<see cref="EnvironmentLighting"/>) 위에
/// 곱하거나 더하는 보정과, 낮·밤 하늘 한 쌍을 가집니다. 절대값이 아니라 보정만 담는
/// 이유는, 절대값을 담으면 밤에 비가 오는 조합에서 낮 색이 되살아나기 때문입니다.
///
/// 날씨를 배열로 두는 것은 의도한 것입니다. enum에 switch를 세 군데 두면 날씨를 하나
/// 추가할 때마다 세 곳을 고쳐야 하고 하나를 빠뜨리면 조용히 기본값으로 떨어집니다.
/// 여기서는 목록에 항목을 더하기만 하면 버튼 순환·라벨·하늘이 전부 따라옵니다.
///
/// 값은 <c>BALANCE_TUNING.md</c>의 규칙을 따릅니다. Play Mode 중 인스펙터에서 바꾸면
/// 그 자리에서 반영되며, Play를 꺼도 에셋 수정은 남으므로 커밋 전에
/// <c>git diff -- "*.asset"</c>로 확인하세요.
/// </summary>
[CreateAssetMenu(fileName = "WeatherConfig", menuName = "Game/Environment/Weather Config")]
public sealed class WeatherConfig : ScriptableObject
{
    /// <summary>강수 종류입니다. 파티클의 속도·크기·모양이 달라집니다.</summary>
    public enum ePrecipitation
    {
        None = 0,
        Rain = 1,
        Snow = 2
    }

    /// <summary>날씨 한 종류의 전체 정의입니다.</summary>
    [Serializable]
    public struct WeatherEntry
    {
        [Tooltip("버튼 프롬프트에 표시되는 이름.")]
        public string Label;

        [Header("하늘 — AllSky의 Equirect 머티리얼(Skybox/Cubemap)")]
        [Tooltip("비워 두면 하늘을 갈아끼우지 않고 색 보정만 적용됩니다.")]
        public Material DaySky;

        [Tooltip("저녁(17.4~19.9시)과 새벽(5.6~7.8시)에 쓰는 하늘입니다. 해가 낮게 걸린 "
            + "하늘은 뜨든 지든 같은 그림이라 한 장을 양쪽에 씁니다. 비워 두면 DaySky 로 "
            + "대체합니다 — 노을·황혼·우주처럼 그 자체가 하나의 하늘인 날씨는 비워 두는 "
            + "것이 맞습니다. 시간대에 따라 바뀌면 안 되기 때문입니다.")]
        public Material DuskSky;

        public Material NightSky;

        [Header("조명 보정 — 낮/밤 기준값에 곱해집니다")]
        [Tooltip("하늘·지면 색의 채도 배율. 1이면 그대로, 낮출수록 잿빛이 됩니다.")]
        [Range(0f, 1f)] public float Saturation;

        [Tooltip("스카이박스 노출 배율. 낮추면 하늘이 어두워집니다.")]
        [Range(0.1f, 2f)] public float ExposureScale;

        [Tooltip("태양 강도 배율. 흐릴수록 그림자가 옅어집니다.")]
        [Range(0f, 2f)] public float SunIntensityScale;

        [Tooltip("대기 두께 가산값. 절차적 하늘에만 효과가 있습니다.")]
        [Range(-1f, 2f)] public float AtmosphereThicknessOffset;

        [Header("안개")]
        [Tooltip("0이면 안개를 끕니다. ExponentialSquared 기준이라 0.01만 넘어도 꽤 짙습니다.")]
        [Range(0f, 0.1f)] public float FogDensity;

        [Tooltip("안개 색. 하늘색과 너무 다르면 지평선이 띠처럼 끊겨 보입니다.")]
        public Color FogColor;

        [Header("강수")]
        public ePrecipitation Precipitation;

        [Tooltip("초당 입자 수. 0이면 끕니다.")]
        [Min(0f)] public float PrecipitationRate;
    }

    [Header("전환")]
    [Tooltip("날씨가 바뀔 때 보간에 걸리는 시간(초). 낮/밤 전환(기본 3초)과 별개입니다.")]
    [SerializeField, Min(0.01f)] private float _transitionDuration = 4f;

    [Header("날씨 목록 — 버튼이 위에서 아래로 순환합니다")]
    [SerializeField] private List<WeatherEntry> _weathers = new List<WeatherEntry>();

    [Header("강수 파티클")]
    [Tooltip("카메라를 따라다니는 방출 영역의 높이(m)와 반경(m).")]
    [SerializeField, Min(1f)] private float _precipitationHeight = 14f;
    [SerializeField, Min(1f)] private float _precipitationRadius = 16f;

    [Tooltip("비의 낙하 속도(m/s). 눈은 이 값의 일부만 씁니다.")]
    [SerializeField, Min(1f)] private float _rainFallSpeed = 22f;

    [Tooltip("눈의 낙하 속도가 비 대비 몇 배인지. 눈은 천천히 흩날려야 합니다.")]
    [SerializeField, Range(0.05f, 1f)] private float _snowSpeedScale = 0.12f;

    public float TransitionDuration => _transitionDuration;
    public float PrecipitationHeight => _precipitationHeight;
    public float PrecipitationRadius => _precipitationRadius;
    public float RainFallSpeed => _rainFallSpeed;
    public float SnowSpeedScale => _snowSpeedScale;

    /// <summary>등록된 날씨 개수입니다. 버튼 순환이 이 값을 씁니다.</summary>
    public int Count => _weathers.Count;

    public bool HasAny => _weathers.Count > 0;

    /// <summary>목록 범위를 벗어난 인덱스는 순환시켜 안전하게 만듭니다.</summary>
    public int Wrap(int index) => _weathers.Count == 0 ? 0 : ((index % _weathers.Count) + _weathers.Count) % _weathers.Count;

    public WeatherEntry Get(int index)
    {
        if (_weathers.Count == 0) return Fallback;
        return _weathers[Wrap(index)];
    }

    public string LabelOf(int index) =>
        _weathers.Count == 0 ? "맑음" : (string.IsNullOrEmpty(Get(index).Label) ? "이름 없음" : Get(index).Label);

    /// <summary>
    /// 해당 날씨의 시간대별 하늘입니다. 비어 있으면 낮 하늘로 대체하고, 낮 하늘마저
    /// 비면 남은 아무 쪽이나 씁니다 — 하늘이 아예 사라지는 것보다 낫습니다. 전부 비면
    /// null이고, 그때는 스카이박스를 바꾸지 않고 지금 하늘의 색만 보정합니다.
    ///
    /// 저녁을 낮으로 대체하는 것은 의도한 기본값입니다. 노을·황혼·우주처럼 그 자체가
    /// 하나의 하늘인 날씨는 시간대에 따라 하늘이 바뀌면 안 되므로, DuskSky 를 비워 두면
    /// 하루 종일 자기 하늘을 유지합니다.
    /// </summary>
    public Material SkyOf(int index, SkyClock.eSkyPhase phase)
    {
        WeatherEntry entry = Get(index);

        Material chosen;
        switch (phase)
        {
            case SkyClock.eSkyPhase.Night: chosen = entry.NightSky; break;
            case SkyClock.eSkyPhase.Dusk: chosen = entry.DuskSky; break;
            default: chosen = entry.DaySky; break;
        }

        if (chosen != null) return chosen;
        if (entry.DaySky != null) return entry.DaySky;
        return entry.NightSky != null ? entry.NightSky : entry.DuskSky;
    }

    /// <summary>목록이 비었을 때 쓰는 무보정 기본값입니다.</summary>
    private static WeatherEntry Fallback => new WeatherEntry
    {
        Label = "맑음",
        Saturation = 1f,
        ExposureScale = 1f,
        SunIntensityScale = 1f,
        AtmosphereThicknessOffset = 0f,
        FogDensity = 0f,
        FogColor = new Color(0.75f, 0.82f, 0.88f),
        Precipitation = ePrecipitation.None,
        PrecipitationRate = 0f
    };

    /// <summary>
    /// 전환 중에는 두 날씨 사이 값을 씁니다. 하늘 머티리얼과 강수 종류는 섞을 수 없어
    /// 보간 대상이 아니며, <see cref="WeatherController"/>가 중간 지점에서 한 번에
    /// 갈아끼웁니다.
    /// </summary>
    public static WeatherEntry Blend(WeatherEntry from, WeatherEntry to, float t) =>
        new WeatherEntry
        {
            Label = t >= 0.5f ? to.Label : from.Label,
            DaySky = t >= 0.5f ? to.DaySky : from.DaySky,
            NightSky = t >= 0.5f ? to.NightSky : from.NightSky,
            Saturation = Mathf.Lerp(from.Saturation, to.Saturation, t),
            ExposureScale = Mathf.Lerp(from.ExposureScale, to.ExposureScale, t),
            SunIntensityScale = Mathf.Lerp(from.SunIntensityScale, to.SunIntensityScale, t),
            AtmosphereThicknessOffset =
                Mathf.Lerp(from.AtmosphereThicknessOffset, to.AtmosphereThicknessOffset, t),
            FogDensity = Mathf.Lerp(from.FogDensity, to.FogDensity, t),
            FogColor = Color.Lerp(from.FogColor, to.FogColor, t),

            // 강수는 종류가 바뀌면 섞을 수 없으므로, 중간 지점에서 갈아탄다.
            // 같은 종류끼리는 양만 보간해 비가 서서히 굵어지거나 잦아든다.
            Precipitation = t >= 0.5f ? to.Precipitation : from.Precipitation,
            PrecipitationRate = from.Precipitation == to.Precipitation
                ? Mathf.Lerp(from.PrecipitationRate, to.PrecipitationRate, t)
                : (t >= 0.5f
                    ? Mathf.Lerp(0f, to.PrecipitationRate, (t - 0.5f) * 2f)
                    : Mathf.Lerp(from.PrecipitationRate, 0f, t * 2f))
        };
}
