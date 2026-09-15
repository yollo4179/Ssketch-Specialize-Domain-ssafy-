using UnityEngine;

/// <summary>
/// 평가 라운지를 마을 지하에 세웁니다.
/// </summary>
/// <remarks>
/// 형상은 <b>프리팹 한 장</b>(<see cref="ePrefabId.EVALUATION_LOUNGE"/>)에 들어 있습니다
/// (Docs/PREFAB_AUTHORING_RULES.md 2-1). 프리팹은
/// <c>Tools > Evaluation Lounge > 평가 라운지 프리팹 만들기</c> 가 굽습니다. 그래서 이
/// 클래스가 하는 일은 <b>제자리에 놓는 것</b>뿐입니다.
///
/// <see cref="DuelArenaBootstrap"/> 과 같은 자리 규칙입니다 — 마을과 같은 XZ 원점에
/// y 만 내려 둡니다.
///
/// 라운드 결과를 보여 주는 일(캐릭터를 앉히고 그림을 걸고 점수를 띄우는 것)은 여기서
/// 하지 않습니다. 이 클래스는 공간만 세웁니다.
/// </remarks>
public static class EvaluationLoungeBootstrap
{
    private const string RootName = "EvaluationLounge";

    /// <summary>
    /// 이미 서 있으면 아무것도 하지 않습니다. 씬에 손으로 놓아 둔 것과 겹쳐 두 벌이
    /// 세워지는 것을 막습니다.
    /// </summary>
    public static GameObject EnsureBuilt(PrefabFactory prefabs, EvaluationLoungeConfig config)
    {
        GameObject existing = GameObject.Find(RootName);
        if (existing != null) return existing;

        if (prefabs == null)
        {
            Debug.LogWarning("[EvaluationLounge] PrefabFactory 가 없어 라운지를 세우지 않습니다.");
            return null;
        }

        // 설정 에셋을 연결하지 않은 씬에서도 뜨게 합니다(PREFAB_AUTHORING_RULES 2-2).
        if (config == null) config = EvaluationLoungeConfig.CreateDefault();

        GameObject lounge;
        try
        {
            lounge = prefabs.Create(
                ePrefabId.EVALUATION_LOUNGE, config.Origin, Quaternion.identity);
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception);
            return null;
        }

        if (lounge == null)
        {
            Debug.LogWarning("[EvaluationLounge] EVALUATION_LOUNGE 프리팹을 만들지 못했습니다. "
                + "PrefabCatalog 등록을 확인하십시오.");
            return null;
        }

        lounge.name = RootName;

        // 바닥 콜라이더가 바로 서 있어야 첫 프레임부터 캐릭터가 바닥을 딛습니다.
        Physics.SyncTransforms();
        return lounge;
    }
}
