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

        return instance;
    }
}
