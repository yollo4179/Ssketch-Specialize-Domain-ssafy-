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
    [Tooltip("교체할 캐릭터의 시각 전용 Humanoid 프리팹. 비어 있으면 중립 마네킹으로 연출을 확인합니다.")]
    public EndingCharacterModel[] CharacterModels=new EndingCharacterModel[0];
    public EndingPoseProfile SeatedPose, KneelingPose, ChairPose;
}

[System.Serializable]
public sealed class EndingCharacterModel
{
    public GameObject Prefab;
    [Min(.1f)] public float Height=1.8f;
    public Vector3 SeatedOffset, KneelingOffset, ChairOffset;
}
