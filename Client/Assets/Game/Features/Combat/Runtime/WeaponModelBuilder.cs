using UnityEngine;

/// <summary>
/// 픽업 오브젝트 위에 <see cref="WeaponDefinition.Model"/> 을 올립니다.
/// </summary>
/// <remarks>
/// <para>
/// 공용 픽업(<see cref="CatalogWeapon"/>)과 전용 프리팹(권총 등)이 <b>같은 방식</b>으로
/// 외형을 얻습니다. 따로 두면 한쪽에서만 모델이 바뀌거나, 팩 프리팹의 콜라이더를 끄는
/// 처리를 한쪽에서 빠뜨려 픽업 판정과 탄도가 자기 모델에 걸립니다.
/// </para>
/// <para>
/// 프리팹에 들어 있는 <c>Visual</c> 자식은 모델이 없을 때만 쓰는 임시 형상입니다.
/// 모델을 올리면 숨기고, 없으면 그대로 보여 줍니다 — 팀원 저장소에 모델 팩이 없어도
/// 무기가 보이지 않는 상태가 되지는 않습니다.
/// </para>
/// </remarks>
public static class WeaponModelBuilder
{
    /// <summary>임시 형상으로 쓰는 자식의 이름입니다.</summary>
    private const string PlaceholderName = "Visual";

    /// <summary>
    /// 함정처럼 <b>에셋이 없는</b> 아이템의 외형을 얇은 원판으로 조립합니다.
    /// </summary>
    /// <remarks>
    /// 카탈로그의 Model 칸이 비면 프리팹의 임시 형상(회색 원기둥)이 그대로 나옵니다.
    /// 함정은 세 종류가 한 아이템이라 종류별 프리팹을 두는 것도 맞지 않습니다 — 색만
    /// 다른 같은 물건이므로 코드로 만들고 색을 물들입니다.
    ///
    /// 설치된 원판(<see cref="TrapDevice"/>)과 <b>같은 모양·같은 색</b>이라, 손에 든 것과
    /// 바닥에 놓인 것이 같은 물건으로 읽힙니다.
    /// </remarks>
    public static GameObject BuildDisc(Transform root, Color color, float diameter,
        float thickness, GameObject previous = null)
    {
        if (previous != null) Object.Destroy(previous);

        Transform placeholder = root.Find(PlaceholderName);
        if (placeholder != null) placeholder.gameObject.SetActive(false);

        GameObject instance = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        instance.name = "Model";
        instance.transform.SetParent(root, false);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = new Vector3(diameter, thickness, diameter);

        // 손에 든 물건이 픽업 판정이나 탄도에 걸리면 안 됩니다.
        Collider collider = instance.GetComponent<Collider>();
        if (collider != null) Object.Destroy(collider);

        Renderer renderer = instance.GetComponent<Renderer>();
        if (renderer != null) renderer.material = BuildLitMaterial(color);

        return instance;
    }

    /// <summary>
    /// 납작한 직육면체를 조립합니다. 모델 에셋이 없는 아이템의 외형입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <paramref name="size"/> 는 <b>실제 크기(미터)</b>입니다. Unity 기본 정육면체는 한
    /// 변이 1이라 스케일이 곧 크기가 됩니다 — 원기둥(기본 높이 2)과 달리 두 배로 계산할
    /// 일이 없습니다.
    /// </para>
    /// <para>
    /// 정의의 <c>ModelScale</c> 은 여기에 적용하지 않습니다. 적용하면 눈으로 맞춘 세 변의
    /// 비율이 한 번에 무너집니다 — 함정 원판에서 이미 겪은 자리라 같은 방식으로
    /// 떼어 둡니다(<see cref="BuildDisc"/>).
    /// </para>
    /// </remarks>
    public static GameObject BuildSlab(Transform root, Color color, Vector3 size,
        GameObject previous = null)
    {
        if (previous != null) Object.Destroy(previous);

        Transform placeholder = root.Find(PlaceholderName);
        if (placeholder != null) placeholder.gameObject.SetActive(false);

        GameObject instance = GameObject.CreatePrimitive(PrimitiveType.Cube);
        instance.name = "Model";
        instance.transform.SetParent(root, false);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = new Vector3(
            Mathf.Max(0.001f, size.x), Mathf.Max(0.001f, size.y), Mathf.Max(0.001f, size.z));

        // 손에 든 물건이 픽업 판정이나 탄도에 걸리면 안 됩니다.
        Collider collider = instance.GetComponent<Collider>();
        if (collider != null) Object.Destroy(collider);

        Renderer renderer = instance.GetComponent<Renderer>();
        if (renderer != null) renderer.material = BuildLitMaterial(color);

        return instance;
    }

    /// <summary>URP Lit 머티리얼을 만듭니다. 셰이더를 못 찾으면 기본 머티리얼을 둡니다 —
    /// 색이 틀리는 것이 아무것도 보이지 않는 것보다 낫습니다.</summary>
    public static Material BuildLitMaterial(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) return null;

        Material material = new Material(shader);
        material.SetColor("_BaseColor", color);
        return material;
    }

    /// <summary>
    /// 정의의 크기·위치·회전을 모델에 입힙니다.
    /// </summary>
    /// <remarks>
    /// 올릴 때와 실행 중 갱신이 <b>같은 코드</b>를 쓰게 떼어 둡니다. 나눠 두면 한쪽만
    /// 고쳐져 "에디터에서는 맞는데 실행하면 다르다"가 됩니다.
    /// </remarks>
    public static void ApplyPose(Transform model, WeaponDefinition definition)
    {
        if (model == null || definition == null) return;

        model.localPosition = definition.ModelLocalPosition;
        model.localRotation = Quaternion.Euler(definition.ModelLocalEuler);
        model.localScale = Vector3.one * Mathf.Max(0.01f, definition.ModelScale);
    }

    /// <summary>
    /// 모델을 올리고 그 인스턴스를 돌려줍니다. 정의나 모델이 없으면 <c>null</c> 입니다.
    /// </summary>
    /// <param name="root">픽업 오브젝트의 루트입니다.</param>
    /// <param name="definition">쓸 정의입니다.</param>
    /// <param name="previous">앞서 올려 둔 인스턴스입니다. 있으면 지웁니다.</param>
    public static GameObject Build(Transform root, WeaponDefinition definition,
        GameObject previous = null)
    {
        if (previous != null)
        {
            Object.Destroy(previous);
        }

        Transform placeholder = root.Find(PlaceholderName);

        if (definition == null || definition.Model == null)
        {
            if (placeholder != null) placeholder.gameObject.SetActive(true);
            return null;
        }

        if (placeholder != null) placeholder.gameObject.SetActive(false);

        GameObject instance = Object.Instantiate(definition.Model, root);
        instance.name = "Model";
        ApplyPose(instance.transform, definition);

        // 모델 팩의 콜라이더가 픽업 판정이나 탄도에 걸리지 않게 합니다. 픽업 콜라이더는
        // 루트의 것 하나만 쓰는 것이 이 프리팹들의 규약입니다.
        foreach (Collider collider in instance.GetComponentsInChildren<Collider>(true))
        {
            collider.enabled = false;
        }

        // LOD 가 붙은 팩 프리팹은 <b>항상 최고 단계로 고정</b>합니다.
        //
        // LODGroup 은 화면에서 차지하는 비율로 단계를 고릅니다. 손에 든 무기는 대개 그
        // 비율이 작아, 그대로 두면 3인칭에서 낮은 단계로 떨어지거나 마지막 단계의
        // 임계값 아래로 내려가 <b>통째로 사라집니다.</b> (야구방망이 팩은 LOD_0 의
        // 임계가 0.8 이라 손에 들면 거의 확실히 걸립니다.)
        //
        // 컴포넌트를 지우지 않고 고정하는 이유는, 지우면 LOD 자식이 전부 살아나
        // 같은 자리에 메시 여러 개가 겹쳐 그려지기 때문입니다.
        foreach (LODGroup lodGroup in instance.GetComponentsInChildren<LODGroup>(true))
        {
            lodGroup.ForceLOD(0);
        }

        return instance;
    }
}
