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
/// </remarks>
public static class EvaluationGalleryBootstrap
{
    private const string RootName = "EvaluationGallery";

    /// <summary>
    /// 이미 서 있으면 아무것도 하지 않습니다. 씬에 손으로 놓아 둔 것과 겹쳐 두 벌이
    /// 세워지는 것을 막습니다.
    /// </summary>
    public static GameObject EnsureBuilt(PrefabFactory prefabs, EvaluationGalleryConfig config)
    {
        GameObject existing = GameObject.Find(RootName);
        if (existing != null) return existing;

        if (prefabs == null)
        {
            Debug.LogWarning("[EvaluationGallery] PrefabFactory 가 없어 갤러리를 세우지 않습니다.");
            return null;
        }

        // 설정 에셋을 연결하지 않은 씬에서도 뜨게 합니다(PREFAB_AUTHORING_RULES 2-2).
        if (config == null) config = EvaluationGalleryConfig.CreateDefault();

        GameObject lounge;
        try
        {
            lounge = prefabs.Create(
                ePrefabId.EVALUATION_GALLERY, config.Origin, Quaternion.identity);
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception);
            return null;
        }

        if (lounge == null)
        {
            Debug.LogWarning("[EvaluationGallery] EVALUATION_GALLERY 프리팹을 만들지 못했습니다. "
                + "PrefabCatalog 등록을 확인하십시오.");
            return null;
        }

        lounge.name = RootName;

        // 전시 벽 콜라이더가 바로 서 있어야 첫 프레임부터 부딪힘이 맞습니다.
        Physics.SyncTransforms();
        return lounge;
    }
}
