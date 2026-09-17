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
    private Animator _humanoid;
    private System.Collections.Generic.Dictionary<HumanBodyBones,Transform> _bones;

    /// <summary>
    /// 이 자리에 실제 캐릭터를 세웁니다. 프리팹이 없거나 뼈대를 못 읽으면 중립 마네킹으로
    /// 남습니다 — 아무도 안 세우는 것보다 낫습니다.
    /// </summary>
    /// <remarks>
    /// <b>Humanoid 아바타를 요구하지 않습니다.</b> 예전에는 <c>Animator.isHuman</c>이
    /// 아니면 그대로 돌아섰는데, 이 게임 캐릭터 다섯 중 Humanoid 로 임포트된 것은 돼지
    /// 하나뿐입니다. 나머지 넷(강아지·고양이·병아리·토끼)은 Generic 이라 <b>엔딩에서 영영
    /// 마네킹으로만</b> 보였습니다.
    ///
    /// 다섯이 <b>같은 18-뼈대</b>(<c>hip · belly · chest · neck · head · arm/forearm/hand ·
    /// thigh/shin/foot</c>)를 쓰므로, 아바타가 없으면 이름으로 찾습니다. 임포트 설정을
    /// Generic→Humanoid 로 바꾸는 쪽이 코드는 줄지만, 그 설정은 인게임 애니메이션이 함께
    /// 쓰는 것이라 건드리지 않습니다.
    ///
    /// <b>팔은 손대지 않습니다.</b> 예전에는 <see cref="EndingPoseProfile.UpperArm"/>·
    /// <see cref="EndingPoseProfile.LowerArm"/> 방향으로 어깨와 팔꿈치를 돌렸는데, 그 값은 사람
    /// 비율로 잡힌 것이라 짧고 둥근 팔에 씌우면 <b>팔이 몸에서 떨어져 보였습니다.</b> 그대로
    /// 두면 모델이 원래 가진 쉬는 자세가 나오고, 그쪽이 훨씬 깔끔합니다. 마네킹
    /// (<see cref="PoseMannequin"/>)은 자기 막대를 직접 놓으므로 그대로 둘 다 씁니다.
    ///
    /// <b>들어온 프리팹은 플레이어 프리팹입니다.</b> <see cref="CharacterController"/>·입력
    /// 판독기·모터가 그대로 붙어 있어서, 살려 두면 엔딩 무대에서 캐릭터가 걸어 다니거나
    /// 1인칭 숨김 규칙에 머리가 사라집니다. 비활성 상태로 만들어 연출에 필요 없는 것을
    /// 모두 떼어낸 뒤에 무대에 올립니다 — 떼기 전에 <c>Awake</c>가 돌면 이미 늦습니다.
    /// </remarks>
    public void Configure(GameObject modelPrefab,EndingPoseProfile pose)
    {
        if(pose==null)return;
        PoseMannequin(pose);
        if(modelPrefab==null)return;

        _model=SpawnVisualOnly(modelPrefab);
        _model.transform.localPosition=ModelOffset;
        _model.transform.localRotation=Quaternion.identity;

        var animator=_model.GetComponentInChildren<Animator>(true);
        if(animator!=null)
        {animator.runtimeAnimatorController=null;animator.Rebind();animator.Update(0);animator.enabled=false;}
        _humanoid=animator!=null&&animator.avatar!=null&&animator.avatar.isHuman?animator:null;
        if(_humanoid==null)IndexBonesByName(_model);

        if(Bone(HumanBodyBones.Hips)==null)
        {
            LogPrinter.LogWarning(
                $"[Ending] {modelPrefab.name} 의 뼈대를 읽지 못해 중립 마네킹을 표시합니다.",this);
            Remove(_model);_model=null;return;
        }

        Bounds bounds=default;bool first=true;
        foreach(var renderer in _model.GetComponentsInChildren<Renderer>())
        {if(first){bounds=renderer.bounds;first=false;}else bounds.Encapsulate(renderer.bounds);}
        if(!first)_model.transform.localScale*=ModelHeight/Mathf.Max(.1f,bounds.size.y);

        Bone(HumanBodyBones.Hips).position=transform.TransformPoint(ModelOffset+Vector3.up*pose.HipHeight);
        Aim(HumanBodyBones.Hips,HumanBodyBones.Spine,pose.Torso);

        // 다리만 접습니다. 팔을 왜 두는지는 머리말에 적어 두었습니다.
        foreach(bool left in new[]{true,false})
        {
            var thigh=left?HumanBodyBones.LeftUpperLeg:HumanBodyBones.RightUpperLeg;
            var shin=left?HumanBodyBones.LeftLowerLeg:HumanBodyBones.RightLowerLeg;
            var foot=left?HumanBodyBones.LeftFoot:HumanBodyBones.RightFoot;
            Aim(thigh,shin,pose.UpperLeg);
            Aim(shin,foot,pose.LowerLeg);
        }

        var head=Bone(HumanBodyBones.Head);
        if(head!=null)head.rotation=Quaternion.AngleAxis(pose.HeadBow,transform.right)*head.rotation;

        if(pose.RestsOnFloor)GroundFeet();
        Mannequin.gameObject.SetActive(false);
    }

    /// <summary>
    /// 발을 발판(앵커 높이)에 내려놓습니다.
    /// </summary>
    /// <remarks>
    /// 허리 높이(<see cref="EndingPoseProfile.HipHeight"/>)는 <b>사람 비율로 잡힌 값</b>입니다.
    /// 이 게임 캐릭터는 머리가 크고 다리가 0.25m뿐인 디포르메라, 그 높이에 허리를 두면
    /// <b>발이 바닥에서 떨어져 공중에 뜹니다.</b> 실제로 그렇게 보였습니다.
    ///
    /// 허리를 다시 계산하는 대신 <b>자세를 다 잡은 뒤 모델 전체를 내립니다.</b> 앞에서 정한
    /// 자세를 그대로 두고 높이만 맞추므로, 의자에 앉는 연출도 그대로 살아남습니다
    /// (의자는 앵커 자체가 방석 높이에 있습니다).
    /// </remarks>
    private void GroundFeet()
    {
        var left=Bone(HumanBodyBones.LeftFoot);
        var right=Bone(HumanBodyBones.RightFoot);
        if(left==null&&right==null)return;

        float lowest=left!=null&&right!=null?Mathf.Min(left.position.y,right.position.y)
            :(left!=null?left.position.y:right.position.y);
        float ground=transform.TransformPoint(ModelOffset).y;
        float lift=ground-lowest;
        if(Mathf.Abs(lift)<.0005f)return;
        _model.transform.position+=Vector3.up*lift;
    }

    /// <summary>
    /// 연출에만 쓰는 사본을 만듭니다. <b>비활성 부모 아래에서 만들어</b> 게임 로직 부품이
    /// 한 번도 깨어나지 않게 한 뒤 떼어냅니다.
    /// </summary>
    private GameObject SpawnVisualOnly(GameObject modelPrefab)
    {
        var holder=new GameObject("EndingModelHolder");
        holder.transform.SetParent(transform,false);
        holder.SetActive(false);

        var model=Instantiate(modelPrefab,holder.transform);

        // Animator 와 Renderer 만 남깁니다. 나머지는 움직이거나 숨기거나 풀에 돌려보냅니다.
        foreach(var behaviour in model.GetComponentsInChildren<MonoBehaviour>(true))
            if(behaviour!=null)DestroyImmediate(behaviour);
        foreach(var collider in model.GetComponentsInChildren<Collider>(true))
            if(collider!=null)DestroyImmediate(collider);
        foreach(var body in model.GetComponentsInChildren<Rigidbody>(true))
            if(body!=null)DestroyImmediate(body);
        foreach(var controller in model.GetComponentsInChildren<CharacterController>(true))
            if(controller!=null)DestroyImmediate(controller);

        model.transform.SetParent(transform,false);
        model.SetActive(true);
        Remove(holder);
        return model;
    }

    /// <summary>
    /// 편집 모드에서도 지웁니다. 엔딩은 <c>Tools/Ending</c> 미리보기로 편집 모드에서도
    /// 세우는데, 거기서는 <see cref="Object.Destroy"/>가 아무것도 하지 않아 빈 홀더가
    /// 무대에 남습니다.
    /// </summary>
    private static void Remove(Object target)
    {
        if(target==null)return;
        if(Application.isPlaying)Destroy(target);else DestroyImmediate(target);
    }

    /// <summary>
    /// Humanoid 아바타가 없을 때 쓰는 이름표입니다. 이 게임 캐릭터들의 뼈대 이름입니다.
    /// </summary>
    private void IndexBonesByName(GameObject model)
    {
        _bones=new System.Collections.Generic.Dictionary<HumanBodyBones,Transform>();
        var byName=new System.Collections.Generic.Dictionary<string,Transform>(
            System.StringComparer.OrdinalIgnoreCase);
        foreach(var part in model.GetComponentsInChildren<Transform>(true))
            if(!byName.ContainsKey(part.name))byName[part.name]=part;

        Map(byName,HumanBodyBones.Hips,"hip");
        Map(byName,HumanBodyBones.Spine,"belly");
        Map(byName,HumanBodyBones.Chest,"chest");
        Map(byName,HumanBodyBones.Neck,"neck");
        Map(byName,HumanBodyBones.Head,"head");
        Map(byName,HumanBodyBones.LeftUpperArm,"arm_L");
        Map(byName,HumanBodyBones.LeftLowerArm,"forearm_L");
        Map(byName,HumanBodyBones.LeftHand,"hand_L");
        Map(byName,HumanBodyBones.RightUpperArm,"arm_R");
        Map(byName,HumanBodyBones.RightLowerArm,"forearm_R");
        Map(byName,HumanBodyBones.RightHand,"hand_R");
        Map(byName,HumanBodyBones.LeftUpperLeg,"thigh_L");
        Map(byName,HumanBodyBones.LeftLowerLeg,"shin_L");
        Map(byName,HumanBodyBones.LeftFoot,"foot_L");
        Map(byName,HumanBodyBones.RightUpperLeg,"thigh_R");
        Map(byName,HumanBodyBones.RightLowerLeg,"shin_R");
        Map(byName,HumanBodyBones.RightFoot,"foot_R");
    }

    private void Map(
        System.Collections.Generic.Dictionary<string,Transform> byName,
        HumanBodyBones bone,string boneName)
    {
        if(byName.TryGetValue(boneName,out Transform part))_bones[bone]=part;
    }

    /// <summary>아바타가 있으면 아바타로, 없으면 이름으로 찾습니다.</summary>
    private Transform Bone(HumanBodyBones bone)
    {
        if(_humanoid!=null)return _humanoid.GetBoneTransform(bone);
        return _bones!=null&&_bones.TryGetValue(bone,out Transform part)?part:null;
    }

    private void Aim(HumanBodyBones bone,HumanBodyBones child,Vector3 direction)
    {
        var a=Bone(bone);var b=Bone(child);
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
