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
}
