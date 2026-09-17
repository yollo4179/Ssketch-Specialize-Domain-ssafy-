using UnityEngine;

/// <summary>
/// 평가 갤러리를 마을 한가운데에 세웁니다.
/// </summary>
/// <remarks>
/// 형상은 <b>프리팹 한 장</b>(<see cref="ePrefabId.EVALUATION_GALLERY"/>)에 들어 있습니다
/// (Docs/PREFAB_AUTHORING_RULES.md 2-1). 프리팹은
/// <c>Tools > Evaluation Gallery > 평가 갤러리 프리팹 만들기</c> 가 굽습니다. 그래서 이
/// 클래스가 하는 일은 <b>제자리에 놓는 것</b>뿐입니다.
///
/// 자리는 마을 원점(0,0,0) — 평가 기둥이 서던 그 자리입니다. 야외라 바닥을 깔지 않고
/// 마을 지면 위에 그대로 섭니다.
///
/// 라운드 그림을 걸고 점수·평을 띄우는 일은 여기서 하지 않습니다. 이 클래스는 공간만
/// 세웁니다.
///
/// <b>상설물이 아닙니다.</b> 아침 평가가 시작될 때 세우고 끝날 때 <see cref="Dismiss"/>로
/// 치웁니다 — 낮과 밤에 소파와 액자가 광장에 서 있지 않게 하기 위해서입니다. 세우는
/// 순간 그 자리에 사람이 있으면 벽에 갇히므로, 부르는 쪽이 먼저
/// <see cref="GalleryClearanceDirector"/>로 자리를 비웁니다.
/// </remarks>
public static class EvaluationGalleryBootstrap
{
    private const string RootName = "EvaluationGallery";

    /// <summary>
    /// 씬이 연결해 둔 설정입니다. 세우는 시점(평가 전환)과 설정을 쥔 곳(씬 진입점)이
    /// 달라서 여기 맡겨 둡니다 — 그러지 않으면 전환 때마다 설정을 실어 나르는 인자가
    /// <c>PhaseController</c>까지 줄줄이 따라붙습니다.
    /// </summary>
    private static EvaluationGalleryConfig _configuredConfig;

    /// <summary>씬 시작에 설정을 맡깁니다. 세우지는 않습니다.</summary>
    public static void Configure(EvaluationGalleryConfig config) => _configuredConfig = config;

    /// <summary>맡겨 둔 설정입니다. 없으면 기본값을 만들어 줍니다.</summary>
    public static EvaluationGalleryConfig ResolveConfig() =>
        _configuredConfig != null ? _configuredConfig : EvaluationGalleryConfig.CreateDefault();

    /// <summary>
    /// 전시를 접고 갤러리를 치웁니다. 서 있지 않으면 아무것도 하지 않습니다.
    /// </summary>
    /// <remarks>
    /// <b>걸려 있던 그림은 딸려가지 않습니다.</b> <see cref="ReviewGallery"/>가 자기
    /// 루트를 따로 만들고 그림은 그 아래 스탠드에 붙기 때문입니다(그 클래스 머리말).
    /// 그래도 <b>정산보다 먼저 부르면 안 됩니다</b> — 순서는 부르는 쪽이 지킵니다.
    /// </remarks>
    public static bool Dismiss()
    {
        GameObject existing = GameObject.Find(RootName);
        if (existing == null) return false;

        Object.Destroy(existing);

        // 벽 콜라이더가 이 프레임 안에 사라져야, 벽에 붙어 있던 사람이 다음 이동에서
        // 없어진 벽에 계속 막히지 않습니다.
        Physics.SyncTransforms();
        return true;
    }

    /// <summary>
    /// 이미 서 있으면 아무것도 하지 않습니다. 씬에 손으로 놓아 둔 것과 겹쳐 두 벌이
    /// 세워지는 것을 막습니다.
    /// </summary>
    public static GameObject EnsureBuilt(
        PrefabFactory prefabs, EvaluationGalleryConfig config = null)
    {
        GameObject existing = GameObject.Find(RootName);
        if (existing != null) return existing;

        if (prefabs == null)
        {
            LogPrinter.LogWarning("[EvaluationGallery] PrefabFactory 가 없어 갤러리를 세우지 않습니다.");
            return null;
        }

        // 설정 에셋을 연결하지 않은 씬에서도 뜨게 합니다(PREFAB_AUTHORING_RULES 2-2).
        if (config == null) config = ResolveConfig();

        GameObject gallery;
        try
        {
            gallery = prefabs.Create(
                ePrefabId.EVALUATION_GALLERY, config.Origin, Quaternion.identity);
        }
        catch (System.Exception exception)
        {
            LogPrinter.LogException(exception);
            return null;
        }

        if (gallery == null)
        {
            LogPrinter.LogWarning("[EvaluationGallery] EVALUATION_GALLERY 프리팹을 만들지 못했습니다. "
                + "PrefabCatalog 등록을 확인하십시오.");
            return null;
        }

        gallery.name = RootName;

        // 전시 벽 콜라이더가 바로 서 있어야 첫 프레임부터 부딪힘이 맞습니다.
        Physics.SyncTransforms();
        return gallery;
    }
}
