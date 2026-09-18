using UnityEngine;
[CreateAssetMenu(menuName="Game/Match/Ending Celebration")]
public sealed class EndingCelebrationConfig : ScriptableObject
{
    [Min(3)] public float CameraSeconds=18f;
    public Vector3 CameraStart=new Vector3(-6,4,-13);
    public Vector3 CameraFinish=new Vector3(1.5f,3.2f,-12);
    public Vector3 LookAt=new Vector3(0,2,1);
    [Range(30,75)] public float FieldOfView=48;
    public float ConfettiSpeed=.65f;
    [Header("무대에 세울 캐릭터")]
    [Tooltip("게임이 쓰는 스킨 표입니다. 이것만 연결하면 엔딩에도 인게임과 같은 캐릭터가 섭니다.")]
    public CharacterSkinCatalog SkinCatalog;

    [Tooltip("스킨 표가 가리키는 캐릭터 프리팹을 꺼내는 표입니다.")]
    public PrefabCatalog Characters;

    [Tooltip("위 두 표로 풀리지 않는 스킨만 여기서 직접 지정합니다. 보통 비워 둡니다 — "
        + "표를 두 벌 관리하면 인게임과 엔딩의 캐릭터가 갈립니다.")]
    public EndingCharacterModel[] CharacterModels=new EndingCharacterModel[0];

    [Tooltip("표로도 직접 지정으로도 캐릭터를 못 찾았을 때 세울 기본 캐릭터입니다.")]
    public ePrefabId FallbackCharacter=ePrefabId.LOCAL_PLAYER_PIG;
    public EndingPoseProfile SeatedPose, KneelingPose, ChairPose;
}

[System.Serializable]
public sealed class EndingCharacterModel
{
    public GameObject Prefab;
    [Min(.1f)] public float Height=1.8f;
    public Vector3 SeatedOffset, KneelingOffset, ChairOffset;
}

/// <summary>
/// 스킨 번호를 엔딩 무대에 세울 캐릭터 프리팹으로 옮깁니다.
/// </summary>
/// <remarks>
/// <b>표를 새로 만들지 않고 게임이 쓰는 것을 그대로 씁니다.</b>
/// <see cref="CharacterSkinCatalog"/>가 스킨 번호를 <see cref="ePrefabId"/>로,
/// <see cref="PrefabCatalog"/>가 그것을 프리팹으로 옮깁니다 — 인게임에서 캐릭터를 세우는
/// <see cref="RoomCharacterResolver"/>와 같은 경로입니다.
///
/// 엔딩이 자기 표(<see cref="EndingCelebrationConfig.CharacterModels"/>)를 따로 들고 있으면
/// 캐릭터가 늘어날 때마다 두 곳을 고쳐야 하고, 한쪽을 잊으면 <b>인게임에서는 고양이였던
/// 사람이 엔딩에서는 다른 모습으로</b> 섭니다. 그래서 직접 지정은 예외로만 둡니다.
/// </remarks>
public static class EndingCharacterResolver
{
    public static GameObject Resolve(EndingCelebrationConfig config, uint skinIdentifier)
    {
        if (config == null) return null;

        // 직접 지정이 있으면 그것이 우선입니다 — 표를 못 고치는 상황의 탈출구입니다.
        EndingCharacterModel direct = ModelFor(config, skinIdentifier);
        if (direct != null && direct.Prefab != null) return direct.Prefab;

        if (config.Characters == null) return null;

        ePrefabId character = config.SkinCatalog != null
            ? config.SkinCatalog.Resolve(skinIdentifier)
            : ePrefabId.NONE;
        if (character == ePrefabId.NONE) character = config.FallbackCharacter;

        return config.Characters.TryGet(character, out GameObject prefab) ? prefab : null;
    }

    /// <summary>직접 지정 항목입니다. 없으면 null 입니다.</summary>
    public static EndingCharacterModel ModelFor(
        EndingCelebrationConfig config, uint skinIdentifier)
    {
        if (config == null || config.CharacterModels == null) return null;
        return skinIdentifier < config.CharacterModels.Length
            ? config.CharacterModels[skinIdentifier]
            : null;
    }
}
