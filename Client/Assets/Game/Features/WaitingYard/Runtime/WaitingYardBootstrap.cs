using UnityEngine;

/// <summary>
/// 마을 아래에 대기 마당을 세우고 거울·승강장을 연결합니다.
///
/// 마당의 형상(바닥·산 링·화판·거울·돌아가는 승강장)은 <b>프리팹 한 장</b>
/// (<see cref="ePrefabId.WAITING_YARD"/>)에 들어 있습니다. 절차적으로 조립하지 않는
/// 이유는 Docs/PREFAB_AUTHORING_RULES.md 2-1 — 시각 요소는 프리팹으로 빼야 Project 창
/// 썸네일에서 눈으로 검증됩니다. 프리팹 자체는
/// <c>Tools > Waiting Yard > 대기 마당 프리팹 다시 만들기</c>가 만듭니다.
///
/// 그래서 이 클래스가 하는 일은 셋뿐입니다.
/// 1) 프리팹을 마당 원점(마을 지하 <see cref="WaitingYardConfig.OriginY"/>)에 놓는다
/// 2) 거울마다 담당 캐릭터와 설정을 넣어 준다 — 프리팹에는 넣어 둘 수 없는 값입니다
///    (설정 에셋은 EntryPoint가 들고 있습니다)
/// 3) 마을 쪽 승강장을 세운다 — 마당 프리팹 바깥, 마을 좌표에 서는 것이라 프리팹에
///    포함될 수 없습니다
///
/// <b>승강장은 임시입니다.</b> 정식 흐름에서 대기 마당은 씬 전환으로 들어갑니다.
/// 지금은 혼자 확인하기 위한 지름길이며, 정식 대기실이 붙으면
/// <see cref="BuildVillagePad"/>와 <see cref="TeleportPad"/>를 지우면 됩니다.
/// </summary>
public static class WaitingYardBootstrap
{
    private const string YardRootName = "WaitingYard";
    private const string VillagePadName = "WaitingYardPad_Village";

    public static void EnsureBuilt(
        PrefabFactory prefabs,
        WaitingYardConfig config,
        PlayerAnimationConfig animationConfig,
        PlayerMovementConfig movementConfig,
        CharacterSkinCatalog skinCatalog = null)
    {
        if (prefabs == null)
        {
            LogPrinter.LogWarning("[WaitingYard] PrefabFactory 가 없어 마당을 세우지 않습니다.");
            return;
        }

        if (GameObject.Find(YardRootName) != null) return;

        if (config == null)
        {
            // 설정 에셋을 연결하지 않은 씬에서도 뜨게 합니다(PREFAB_AUTHORING_RULES 2-2).
            config = WaitingYardConfig.CreateDefault();
        }

        GameObject yard = prefabs.Create(ePrefabId.WAITING_YARD, config.Origin, Quaternion.identity);
        if (yard == null)
        {
            LogPrinter.LogWarning("[WaitingYard] WAITING_YARD 프리팹을 만들지 못했습니다. "
                + "PrefabCatalog 등록을 확인하십시오.");
            return;
        }

        yard.name = YardRootName;

        WireMirrors(prefabs, yard, config, animationConfig, movementConfig, skinCatalog);
        WireReturnPad(yard, config);
        BuildVillagePad(prefabs, config);
    }

    /// <summary>거울마다 담당 캐릭터를 넣습니다. 프리팹의 거울 순서와
    /// <see cref="WaitingYardConfig.MirrorSkins"/>의 순서가 1:1입니다.</summary>
    private static void WireMirrors(
        PrefabFactory prefabs,
        GameObject yard,
        WaitingYardConfig config,
        PlayerAnimationConfig animationConfig,
        PlayerMovementConfig movementConfig,
        CharacterSkinCatalog skinCatalog)
    {
        SkinMirror[] mirrors = yard.GetComponentsInChildren<SkinMirror>(true);
        ePrefabId[] skins = config.MirrorSkins;

        if (skins == null || skins.Length == 0)
        {
            LogPrinter.LogWarning("[WaitingYard] 설정에 거울용 캐릭터가 없습니다.");
            return;
        }

        if (mirrors.Length != skins.Length)
        {
            LogPrinter.LogWarning($"[WaitingYard] 거울 {mirrors.Length}개인데 설정의 캐릭터는 "
                + $"{skins.Length}종입니다. 적은 쪽에 맞춥니다 — 프리팹을 다시 만들거나 "
                + "설정을 맞추십시오.");
        }

        int count = Mathf.Min(mirrors.Length, skins.Length);
        for (int i = 0; i < count; i++)
        {
            mirrors[i].Configure(
                prefabs, skins[i], DisplayNameOf(skins[i]),
                animationConfig, movementConfig, skinCatalog);
        }
    }

    /// <summary>마당 안의 승강장이 마을로 돌아가게 합니다. 목적지는 마을 좌표라
    /// 프리팹에 넣어 둘 수 없습니다.</summary>
    private static void WireReturnPad(GameObject yard, WaitingYardConfig config)
    {
        TeleportPad pad = yard.GetComponentInChildren<TeleportPad>(true);
        if (pad == null)
        {
            LogPrinter.LogWarning("[WaitingYard] 마당 프리팹에 돌아가는 승강장이 없습니다.");
            return;
        }

        pad.Configure(config.VillageArrivalPosition, "마을");
    }

    /// <summary><b>임시.</b> 마을에서 마당으로 내려가는 승강장입니다.</summary>
    private static void BuildVillagePad(PrefabFactory prefabs, WaitingYardConfig config)
    {
        if (GameObject.Find(VillagePadName) != null) return;

        GameObject pad = prefabs.Create(
            ePrefabId.TELEPORT_PAD, config.VillagePadPosition, Quaternion.identity);
        if (pad == null)
        {
            LogPrinter.LogWarning("[WaitingYard] TELEPORT_PAD 프리팹을 만들지 못했습니다.");
            return;
        }

        pad.name = VillagePadName;
        pad.GetComponent<TeleportPad>().Configure(config.YardArrivalPosition, "대기 마당");
    }

    /// <summary>거울 안내 문구에 쓰는 이름입니다. 프리팹 ID를 그대로 보여 주면
    /// "LOCAL_PLAYER_CAT 모습으로 바꾸기"가 되어 읽기 어렵습니다.</summary>
    private static string DisplayNameOf(ePrefabId skin)
    {
        switch (skin)
        {
            case ePrefabId.LOCAL_PLAYER: return "기본";
            case ePrefabId.LOCAL_PLAYER_CAT: return "고양이";
            case ePrefabId.LOCAL_PLAYER_BLACKCAT: return "검은 고양이";
            case ePrefabId.LOCAL_PLAYER_DOG: return "강아지";
            case ePrefabId.LOCAL_PLAYER_BUNNY: return "토끼";
            case ePrefabId.LOCAL_PLAYER_BUNNY_CONCEPT: return "토끼";
            case ePrefabId.LOCAL_PLAYER_CHICK: return "병아리";
            case ePrefabId.LOCAL_PLAYER_PIG: return "돼지";
            default: return skin.ToString();
        }
    }
}
