using System;
using UnityEngine;

/// <summary>
/// WillowCreek 개울 숲의 배치표입니다. 무엇을 어디에 세울지만 담고, 메쉬는 담지 않습니다.
///
/// 원래 이 풍경은 <c>PF_WillowCreek_Reference.prefab</c> 하나에 전부 구워져 있었습니다.
/// 그 프리팹이 끌고 다니던 <c>Meadow_Batch_0~8.asset</c>은 합쳐서 <b>967MB</b>였고,
/// <c>.asset</c>은 <c>.gitattributes</c>에서 LFS를 타지 않으므로 그대로 커밋하면 git
/// 오브젝트로 직접 들어갑니다. 그런데 안을 열어 보니 나무·바위 209개는 전부 이미
/// 저장소에 있는 Synty 프리팹이었고, 정점 246만 개짜리 "묻힌 메쉬" 45개도 원본을
/// 복사한 것이었습니다. 그래서 <b>좌표만 남기고 메쉬는 원본을 가리키게</b> 바꿉니다.
///
/// 풀밭은 아예 담지 않습니다. 마을은 이미 <see cref="MapLayoutConfig"/>에 13,000포기짜리
/// 런타임 스캐터를 갖고 있어서, 구운 풀을 들고 올 이유가 없습니다.
///
/// 좌표는 전부 <b>루트 기준 로컬</b>입니다. 그래야 이 숲을 마을 어디에 놓든,
/// 몇 개를 놓든 같은 표를 재사용할 수 있습니다.
/// </summary>
[CreateAssetMenu(fileName = "WillowCreekLayout", menuName = "Game/Environment/WillowCreek Layout")]
public sealed class WillowCreekLayout : ScriptableObject
{
    /// <summary>한 그루 · 한 덩이의 배치입니다.</summary>
    [Serializable]
    public struct Placement
    {
        [Tooltip("세울 원본. Synty 프리팹이거나 우리가 뜬 작은 프리팹입니다.")]
        public GameObject Source;

        public Vector3 LocalPosition;
        public Vector3 LocalEuler;
        public Vector3 LocalScale;

        /// <summary>
        /// 원본과 다른 머티리얼을 쓸 때만 채웁니다. 분홍 수양버들이 대표적인 예로,
        /// 메쉬는 Synty 원본이지만 잎 재질만 <c>Rose_Leaves_Willow_01</c>로 갈아 끼운
        /// 것입니다. 비어 있으면 원본 프리팹의 재질을 그대로 씁니다.
        /// </summary>
        public Material[] MaterialOverrides;
    }

    [Header("지형")]
    [Tooltip("개울과 굴곡이 새겨진 Terrain 데이터입니다. 40x40m, heightmap 257.")]
    [SerializeField] private TerrainData _terrain;

    [SerializeField] private Vector3 _terrainLocalPosition;

    [SerializeField] private Material _terrainMaterial;

    [Header("검증된 대기방 환경")]
    [SerializeField] private GameObject _environmentPrefab;
    public GameObject EnvironmentPrefab => _environmentPrefab;

    [Header("배치")]
    [SerializeField] private Placement[] _placements = Array.Empty<Placement>();

    [Header("물")]
    [Tooltip("개울 수면입니다. 시각 요소일 뿐 수영·물 상호작용 로직은 없습니다.")]
    [SerializeField] private Mesh _waterMesh;

    [SerializeField] private Material _waterMaterial;
    [SerializeField] private Vector3 _waterLocalPosition;
    [SerializeField] private Vector3 _waterLocalEuler;
    [SerializeField] private Vector3 _waterLocalScale = Vector3.one;

    public TerrainData Terrain => _terrain;
    public Vector3 TerrainLocalPosition => _terrainLocalPosition;
    public Material TerrainMaterial => _terrainMaterial;
    public Placement[] Placements => _placements;
    public Mesh WaterMesh => _waterMesh;
    public Material WaterMaterial => _waterMaterial;
    public Vector3 WaterLocalPosition => _waterLocalPosition;
    public Vector3 WaterLocalEuler => _waterLocalEuler;
    public Vector3 WaterLocalScale => _waterLocalScale;

    /// <summary>추출 도구가 채웁니다. 런타임에는 쓰지 않습니다.</summary>
    public void Fill(
        TerrainData terrain,
        Vector3 terrainLocalPosition,
        Material terrainMaterial,
        Placement[] placements,
        Mesh waterMesh,
        Material waterMaterial,
        Vector3 waterLocalPosition,
        Vector3 waterLocalEuler,
        Vector3 waterLocalScale)
    {
        _terrain = terrain;
        _terrainLocalPosition = terrainLocalPosition;
        _terrainMaterial = terrainMaterial;
        _placements = placements ?? Array.Empty<Placement>();
        _waterMesh = waterMesh;
        _waterMaterial = waterMaterial;
        _waterLocalPosition = waterLocalPosition;
        _waterLocalEuler = waterLocalEuler;
        _waterLocalScale = waterLocalScale;
    }
}
