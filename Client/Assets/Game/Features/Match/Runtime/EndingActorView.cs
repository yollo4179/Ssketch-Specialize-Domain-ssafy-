using UnityEngine;

/// <summary>Replaceable visual model, reusable Humanoid pose, neutral stand-in until a model is assigned.</summary>
public sealed class EndingActorView : MonoBehaviour
{
    public Transform Mannequin;
    public Transform[] Segments;
    public Transform Head, Pelvis;
    [Min(.1f)] public float ModelHeight=1.8f;
    public Vector3 ModelOffset;
    private GameObject _model;

    public void Configure(GameObject modelPrefab,EndingPoseProfile pose)
    {
        if(pose==null)return;
        PoseMannequin(pose);
        if(modelPrefab==null)return;
        // Assign a visual-only Humanoid prefab here, not a player/network prefab.
        var candidate=modelPrefab.GetComponentInChildren<Animator>(true);
        if(candidate==null||!candidate.isHuman)
        {Debug.LogWarning("[Ending] 모델에 Humanoid Animator가 없어 중립 마네킹을 표시합니다.",this);return;}
        _model=Instantiate(modelPrefab,transform);
        _model.transform.localPosition=ModelOffset;
        _model.transform.localRotation=Quaternion.identity;
        var animator=_model.GetComponentInChildren<Animator>();
        animator.runtimeAnimatorController=null;animator.Rebind();animator.Update(0);animator.enabled=false;
        Bounds bounds=default;bool first=true;
        foreach(var renderer in _model.GetComponentsInChildren<Renderer>())
        {if(first){bounds=renderer.bounds;first=false;}else bounds.Encapsulate(renderer.bounds);}
        if(!first)_model.transform.localScale*=ModelHeight/Mathf.Max(.1f,bounds.size.y);
        var hips=animator.GetBoneTransform(HumanBodyBones.Hips);
        hips.position=transform.TransformPoint(ModelOffset+Vector3.up*pose.HipHeight);
        Aim(animator,HumanBodyBones.Hips,HumanBodyBones.Spine,pose.Torso);
        foreach(bool left in new[]{true,false})
        {
            var thigh=left?HumanBodyBones.LeftUpperLeg:HumanBodyBones.RightUpperLeg;
            var shin=left?HumanBodyBones.LeftLowerLeg:HumanBodyBones.RightLowerLeg;
            var foot=left?HumanBodyBones.LeftFoot:HumanBodyBones.RightFoot;
            Aim(animator,thigh,shin,pose.UpperLeg);
            Aim(animator,shin,foot,pose.LowerLeg);
            var arm=left?HumanBodyBones.LeftUpperArm:HumanBodyBones.RightUpperArm;
            var forearm=left?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm;
            Aim(animator,arm,forearm,pose.UpperArm);
            Aim(animator,forearm,left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand,pose.LowerArm);
        }
        Aim(animator,HumanBodyBones.Neck,HumanBodyBones.Head,Vector3.up);
        var head=animator.GetBoneTransform(HumanBodyBones.Head);
        if(head!=null)head.rotation=Quaternion.AngleAxis(pose.HeadBow,transform.right)*head.rotation;
        Mannequin.gameObject.SetActive(false);
    }
    private void Aim(Animator animator,HumanBodyBones bone,HumanBodyBones child,Vector3 direction)
    {
        var a=animator.GetBoneTransform(bone);var b=animator.GetBoneTransform(child);
        if(a!=null&&b!=null&&(b.position-a.position).sqrMagnitude>.000001f)
            a.rotation=Quaternion.FromToRotation(b.position-a.position,transform.TransformDirection(direction.normalized))*a.rotation;
    }
    public void PoseMannequin(EndingPoseProfile pose)
    {
        Vector3 hip=Vector3.up*pose.HipHeight;
        Vector3 chest=hip+pose.Torso.normalized*.43f;
        Pelvis.localPosition=hip;
        Head.localPosition=chest+Vector3.up*.27f+Vector3.forward*(pose.HeadBow/150f);
        Head.localRotation=Quaternion.Euler(pose.HeadBow,0,0);
        Segment(Segments[0],hip,chest,.31f);
        int index=1;
        foreach(float side in new[]{-1f,1f})
        {
            Vector3 h=hip+Vector3.right*side*.12f,k=h+pose.UpperLeg.normalized*pose.ThighLength,f=k+pose.LowerLeg.normalized*.42f;
            Segment(Segments[index++],h,k,.14f);Segment(Segments[index++],k,f,.12f);
            Vector3 shoulder=chest+Vector3.right*side*.24f,e=shoulder+pose.UpperArm.normalized*.29f,hand=e+pose.LowerArm.normalized*.30f;
            Segment(Segments[index++],shoulder,e,.12f);Segment(Segments[index++],e,hand,.10f);
        }
    }
    private static void Segment(Transform part,Vector3 start,Vector3 end,float width)
    {
        part.localPosition=(start+end)*.5f;
        part.localRotation=Quaternion.FromToRotation(Vector3.up,end-start);
        part.localScale=new Vector3(width,Vector3.Distance(start,end)*.5f,width);
    }
}
