using UnityEngine;

/// <summary>Directions are relative to the actor, independent of any character mesh.</summary>
[CreateAssetMenu(menuName="Game/Match/Ending Pose")]
public sealed class EndingPoseProfile : ScriptableObject
{
    [Min(.1f)] public float HipHeight=.95f;
    public Vector3 Torso=Vector3.up;
    public Vector3 UpperLeg=Vector3.forward;
    public Vector3 LowerLeg=Vector3.down;
    public Vector3 UpperArm=Vector3.down;
    public Vector3 LowerArm=Vector3.forward;
    public float HeadBow;
    [Min(.1f)] public float ThighLength=.42f;

    [Tooltip("이 자세가 바닥을 딛고 있습니까. 켜면 자세를 잡은 뒤 발이 앵커 높이에 닿도록 "
        + "모델을 내립니다. 의자에 앉는 자세는 발이 떠 있는 것이 맞으므로 꺼 둡니다 — "
        + "켜 두면 앉은 캐릭터가 방석 아래로 가라앉습니다.")]
    public bool RestsOnFloor=true;
}
