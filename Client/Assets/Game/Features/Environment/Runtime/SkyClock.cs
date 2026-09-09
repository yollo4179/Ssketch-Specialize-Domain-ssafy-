using UnityEngine;

/// <summary>
/// 게임 페이즈를 24시간 시계로 옮기는 계산입니다. 씬을 건드리지 않는 순수 함수만 두어
/// 어디서 불러도 같은 값이 나옵니다 — 이게 중요한 이유는 시간이 네트워크로 오가지 않기
/// 때문입니다. 모든 클라이언트가 같은 페이즈와 같은 진행률에서 같은 시각을 계산해 내면
/// 따로 동기화할 것이 없습니다.
///
/// 페이즈가 시계 구간을 <b>빈틈없이</b> 나눠 갖는 것이 핵심입니다. 낮을 08~17시,
/// 밤을 19~05시로 잡는 식으로 사이를 비워 두면 페이즈가 바뀌는 순간 시각이 17시에서
/// 19시로 튀어 일몰이 통째로 사라집니다. 그래서 밤 페이즈가 17시에 시작합니다 —
/// 저녁·일몰이 밤의 앞부분이고, 새벽이 아침의 앞부분입니다.
///
/// 기본 설정(비율 2:3:1, 기준 60초) 기준으로 실제 초는 이렇습니다.
/// <list type="bullet">
/// <item>아침 60초 = 05~08시 → 20초/시간. 일출(06시)이 시작 20초 뒤</item>
/// <item>낮 120초 = 08~17시 → 13.3초/시간. 정오가 시작 53초 뒤</item>
/// <item>밤 180초 = 17~29시 → 15초/시간. 저녁(17~19시)이 30초, 일몰이 그 한가운데</item>
/// </list>
/// </summary>
public static class SkyClock
{
    public const float HoursPerDay = 24f;

    /// <summary>아침 페이즈가 시작하는 시각입니다. 일출(06시)보다 앞이라 새벽부터 엽니다.</summary>
    public const float MorningStartHour = 5f;

    /// <summary>낮 페이즈가 시작하는 시각입니다.</summary>
    public const float DayStartHour = 8f;

    /// <summary>밤 페이즈가 시작하는 시각입니다. 아직 해가 떠 있습니다 — 저녁이 밤
    /// 페이즈의 앞부분이어야 일몰을 볼 시간이 생깁니다.</summary>
    public const float NightStartHour = 17f;

    /// <summary>밤 페이즈가 끝나는 시각입니다. 자정을 넘기므로 29시(= 다음 날 05시)로
    /// 적습니다. 5로 적으면 구간이 거꾸로라 보간이 하루를 되감습니다.</summary>
    public const float NightEndHour = 29f;

    /// <summary>해가 지평선에 걸리는 시각입니다. 일출·일몰 판정에만 씁니다.</summary>
    public const float SunriseHour = 6f;
    public const float SunsetHour = 18f;

    /// <summary>밤 하늘 사진으로 갈아끼우는 구간입니다. 해가 지는 순간(18시)이 아니라
    /// 노을이 걷힌 뒤에 바뀝니다 — 일몰 직후의 하늘은 밤하늘이 아니라 아직 밝은 하늘이고,
    /// 그때 별이 뜬 사진으로 바뀌면 땅은 저녁인데 하늘만 한밤중이 됩니다.
    ///
    /// <b>팔레트의 밤 열쇠(19.8시)보다 뒤여야 합니다.</b> 사진 하늘은 팔레트의 틴트와
    /// 노출을 그대로 곱해 받으므로, 팔레트가 아직 일몰(노출 0.55·주황 틴트)인 동안
    /// 밤 사진을 켜면 별 사진에 어두운 주황이 곱해져 하늘이 통째로 검게 죽습니다.
    /// 18.9시로 두었을 때 실제로 그렇게 나왔습니다 — 하늘만 새까맣고 산등성이는
    /// 주황으로 남는 화면이었습니다.</summary>
    public const float NightSkyStartHour = 19.9f;
    public const float NightSkyEndHour = 5.6f;

    /// <summary>
    /// 저녁 노을 사진이 들어오는 시각입니다.
    ///
    /// <b>사진 교체는 크로스페이드가 아니라 한 프레임 컷입니다.</b> 그래서 두 사진이
    /// 가장 비슷해 보이는 순간에 잘라야 합니다. 17.4시로 두었을 때는 땅이 아직 한낮이라
    /// 파란 낮 하늘에서 호박색 노을 하늘로 확 튀었습니다. 18.6시면 팔레트가 이미 일몰
    /// 쪽으로 내려와(노출 0.7 언저리) 두 사진이 둘 다 어둑해서 바뀐 것이 거의 안 보입니다.
    ///
    /// 대신 황금빛(17.8시) 동안에는 낮 사진이 따뜻한 틴트를 받은 채로 남습니다. 해를
    /// 등지고 보면 실제로도 그때 하늘은 파랗기 때문에 이쪽이 더 자연스럽습니다.
    /// </summary>
    public const float DuskSkyStartHour = 18.6f;

    /// <summary>
    /// 낮 사진으로 돌아오는 시각입니다. 이 앞(5.6~6.2시)이 새벽 노을이고, 저녁과 같은
    /// 사진을 씁니다 — 해가 낮게 걸린 하늘은 뜨든 지든 같은 그림입니다.
    ///
    /// 저녁과 대칭입니다. 저녁은 해가 <b>진 뒤</b>(18.0시 → 18.6시)에 노을 사진으로
    /// 바꾸므로, 아침은 해가 <b>뜨기 전</b>(6.2시 → 6.0시)에 낮 사진으로 돌아옵니다.
    /// 6.9시로 두었을 때는 하늘이 이미 밝아진 뒤라 어두운 호박색에서 밝은 파랑으로
    /// 확 튀었습니다.
    /// </summary>
    public const float DaySkyStartHour = 6.2f;

    /// <summary>하늘 <b>사진</b>을 고르는 시간대입니다. 조명·색을 정하는 팔레트와 달리
    /// 사진은 섞을 수 없어 셋 중 하나로 딱 끊깁니다.</summary>
    public enum eSkyPhase
    {
        Day,
        Dusk,
        Night
    }

    /// <summary>지금 어느 하늘 사진을 써야 하는지입니다. 밤 구간이 자정을 가로지르므로
    /// 부등호 두 개를 그냥 이어 붙이면 항상 거짓이 됩니다 — 그것부터 먼저 가릅니다.</summary>
    public static eSkyPhase SkyPhaseOf(float hour)
    {
        hour = Normalize(hour);

        if (hour >= NightSkyStartHour || hour < NightSkyEndHour)
        {
            return eSkyPhase.Night;
        }

        // 밤이 아니라면 남은 것은 새벽(5.6~7.8)·낮(7.8~17.4)·저녁(17.4~19.9)뿐입니다.
        return hour < DaySkyStartHour || hour >= DuskSkyStartHour
            ? eSkyPhase.Dusk
            : eSkyPhase.Day;
    }

    /// <summary>페이즈가 맡은 시계 구간입니다. 끝 시각이 24를 넘을 수 있습니다.</summary>
    public static void SpanFor(GamePhase phase, out float startHour, out float endHour)
    {
        switch (phase)
        {
            case GamePhase.Morning:
                startHour = MorningStartHour;
                endHour = DayStartHour;
                break;
            case GamePhase.Day:
                startHour = DayStartHour;
                endHour = NightStartHour;
                break;
            default:
                startHour = NightStartHour;
                endHour = NightEndHour;
                break;
        }
    }

    /// <summary>페이즈 진행률(0=시작, 1=끝)을 시각으로 옮깁니다.</summary>
    public static float HourFor(GamePhase phase, float progress01)
    {
        SpanFor(phase, out float start, out float end);
        return Mathf.Lerp(start, end, Mathf.Clamp01(progress01));
    }

    /// <summary>0~24 범위로 되돌립니다. 29시는 5시가 됩니다.</summary>
    public static float Normalize(float hour)
    {
        hour %= HoursPerDay;
        return hour < 0f ? hour + HoursPerDay : hour;
    }

    /// <summary>두 시각 사이의 최단 거리입니다. 23시와 1시는 22시간이 아니라 2시간
    /// 떨어져 있습니다 — 시계가 자정에서 이어져야 시각을 부드럽게 따라갈 수 있습니다.</summary>
    public static float DeltaHours(float from, float to)
    {
        float delta = Normalize(to) - Normalize(from);
        if (delta > HoursPerDay * 0.5f) delta -= HoursPerDay;
        if (delta < -HoursPerDay * 0.5f) delta += HoursPerDay;
        return delta;
    }

    /// <summary>지금 시각으로 <paramref name="current"/>를 <paramref name="target"/> 쪽으로
    /// 옮깁니다. 자정을 가로질러도 하루를 되감지 않습니다.</summary>
    public static float MoveTowards(float current, float target, float maxDeltaHours)
    {
        float delta = DeltaHours(current, target);
        float step = Mathf.Clamp(delta, -maxDeltaHours, maxDeltaHours);
        return Normalize(current + step);
    }

    /// <summary>
    /// 해가 있는 방향(원점에서 해를 바라보는 단위 벡터)입니다.
    ///
    /// 해는 06시에 지평선에서 떠 12시에 가장 높고 18시에 반대편 지평선으로 집니다.
    /// <paramref name="arcTiltDeg"/>는 그 궤도를 눕히는 각도라, 0이면 해가 천정을 정확히
    /// 지나갑니다 — 그러면 정오에 빛이 수직으로 내리꽂혀 그림자가 사라지고 로우폴리 면이
    /// 다 같은 밝기가 됩니다. 기본값 38도는 정오 고도를 52도로 낮춰
    /// MR !107에서 맞춘 고정 태양(고도 50도)의 화면을 정오에 그대로 재현합니다.
    /// </summary>
    public static Vector3 SunDirection(float hour, float azimuthDeg, float arcTiltDeg)
    {
        // 06시에 0이 되도록 90도를 뺍니다. 그래야 sin이 곧 지평선 위 높이가 됩니다.
        float theta = (Normalize(hour) / HoursPerDay * 360f - 90f) * Mathf.Deg2Rad;
        float tilt = arcTiltDeg * Mathf.Deg2Rad;

        // 눕히지 않은 궤도는 XY 평면 위의 원입니다. 이걸 동서축(X) 둘레로 기울여
        // 천정을 비켜 가게 한 뒤, 통째로 방위각만큼 돌립니다.
        float sinTheta = Mathf.Sin(theta);
        Vector3 local = new Vector3(
            Mathf.Cos(theta),
            sinTheta * Mathf.Cos(tilt),
            sinTheta * Mathf.Sin(tilt));

        return Quaternion.Euler(0f, azimuthDeg, 0f) * local;
    }

    /// <summary>달은 해의 정반대입니다. 그래서 해가 지는 순간 달이 뜨고 해가 뜨는 순간
    /// 집니다 — 늘 보름달인 셈인데, 밤이 한 페이즈로 끝나는 이 게임에는 이게 맞습니다.
    /// 달의 위상까지 돌리면 어떤 밤은 달이 거의 안 보입니다.</summary>
    public static Vector3 MoonDirection(float hour, float azimuthDeg, float arcTiltDeg) =>
        -SunDirection(hour, azimuthDeg, arcTiltDeg);

    /// <summary>방향광의 회전입니다. 빛이 나아가는 쪽이 <c>forward</c>이므로 천체가 있는
    /// 방향의 반대를 봅니다.</summary>
    public static Quaternion LightRotationFor(Vector3 bodyDirection) =>
        Quaternion.LookRotation(-bodyDirection, Vector3.up);

    /// <summary>지평선 위로 얼마나 떴는지입니다(-1 = 발밑, 0 = 지평선, 1 = 천정).</summary>
    public static float HeightOf(Vector3 bodyDirection) => bodyDirection.y;

    /// <summary>
    /// 그 천체가 조명을 얼마나 맡는지입니다. 지평선 근처에서만 갈립니다.
    ///
    /// 딱 잘라 0/1로 나누지 않는 이유는 일몰 때문입니다. 해가 지평선을 스치는 순간
    /// 그림자 방향이 180도 뒤집히는데, 두 천체가 겹치는 구간을 조금 두면 그 사이에
    /// 빛이 가장 약해져(저녁 팔레트) 뒤집히는 것이 눈에 띄지 않습니다.
    /// </summary>
    public static float LitWeight(float height, float horizonSoftness)
    {
        float softness = Mathf.Max(0.0001f, horizonSoftness);
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-softness, softness, height));
    }
}
