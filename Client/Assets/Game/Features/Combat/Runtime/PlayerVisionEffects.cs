using UnityEngine;

/// <summary>
/// 시야 방해를 화면에 그립니다 (ITM-014 연막탄·섬광탄).
///
/// 규칙을 들고 있는 것은 <see cref="VisionEffectState"/>이고 이 컴포넌트는 표현만
/// 합니다. <b>OnGUI는 프로토타입 UI</b>입니다(<c>Client/AGENTS.md</c>) — 포스트프로세싱
/// 볼륨이나 전용 셰이더가 붙으면 이 클래스만 교체하면 되고 회복 곡선은 그대로 씁니다.
///
/// 섬광은 화면 백화, 연막은 회색 감쇠로 구분합니다. 둘 다 걸리면 겹쳐 그립니다 —
/// 한쪽만 그리면 연막 속에서 섬광을 맞았을 때 아무 변화가 없어 보입니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class PlayerVisionEffects : MonoBehaviour
{
    /// <summary>섬광이 가장 셀 때의 화면 불투명도입니다. 1이면 완전히 하얘져
    /// 자기가 어디 있는지도 모르게 되므로 조금 남겨 둡니다.</summary>
    private const float MaxBlindAlpha = 0.92f;

    /// <summary>
    /// 연막이 가장 짙을 때의 화면 불투명도입니다.
    /// </summary>
    /// <remarks>
    /// 연막 <b>안에 들어간 사람은 앞이 안 보여야</b> 합니다. 예전 값(0.78)은 화면이 약간
    /// 뿌예질 뿐이라, 연기 속에서도 상대가 그대로 보여서 연막탄을 쓸 이유가 없었습니다.
    ///
    /// 그래도 1 로는 두지 않습니다. 완전히 막으면 자기가 어디 있는지도 몰라 연막 밖으로
    /// 나오는 것조차 운이 됩니다 — 윤곽 정도는 남겨 둡니다.
    /// </remarks>
    private const float MaxSmokeAlpha = 0.94f;

    private static readonly Color BlindColor = new Color(1f, 1f, 0.97f);
    private static readonly Color SmokeColor = new Color(0.70f, 0.72f, 0.74f);

    private readonly VisionEffectState _state = new VisionEffectState();
    private Texture2D _fill;

    /// <summary>
    /// 내 화면을 맡는 인스턴스입니다. 붙는 곳은 로컬 플레이어 하나뿐입니다.
    /// </summary>
    /// <remarks>
    /// 섬광처럼 <b>터진 자리만 알면 각자 계산할 수 있는</b> 효과가 매번 씬을 뒤지지
    /// 않도록 들고 있습니다. 씬을 옮기면 이전 플레이어가 파괴되므로 <c>OnDestroy</c>에서
    /// 반드시 비웁니다 — 안 그러면 파괴된 인스턴스를 가리킨 채 다음 판으로 넘어갑니다.
    /// </remarks>
    public static PlayerVisionEffects Local { get; private set; }

    public VisionEffectState State => _state;

    private void Awake()
    {
        Local = this;
    }

    /// <summary>섬광탄에 맞았습니다.</summary>
    public void ApplyBlind(float seconds) => _state.ApplyBlind(seconds, Time.time);

    /// <summary>연막 안에 있습니다. 구름이 매 프레임 갱신합니다.</summary>
    public void ApplySmoke(float seconds) => _state.ApplySmoke(seconds, Time.time);

    public void ClearEffects() => _state.Clear();

    private void OnDestroy()
    {
        if (Local == this) Local = null;

        if (_fill != null)
        {
            Destroy(_fill);
        }
    }

    private void OnGUI()
    {
        if (UIFonts.Legacy != null) GUI.skin.font = UIFonts.Legacy;
        float now = Time.time;
        if (!_state.HasAnyEffect(now))
        {
            return;
        }

        EnsureFill();

        Rect screen = new Rect(0f, 0f, Screen.width, Screen.height);
        Color previous = GUI.color;

        float smoke = _state.SmokeIntensity(now);
        if (smoke > 0f)
        {
            GUI.color = new Color(SmokeColor.r, SmokeColor.g, SmokeColor.b, smoke * MaxSmokeAlpha);
            GUI.DrawTexture(screen, _fill);
        }

        float blind = _state.BlindIntensity(now);
        if (blind > 0f)
        {
            GUI.color = new Color(BlindColor.r, BlindColor.g, BlindColor.b, blind * MaxBlindAlpha);
            GUI.DrawTexture(screen, _fill);
        }

        GUI.color = previous;
    }

    private void EnsureFill()
    {
        if (_fill != null)
        {
            return;
        }

        _fill = new Texture2D(1, 1);
        _fill.SetPixel(0, 0, Color.white);
        _fill.Apply();
    }
}
