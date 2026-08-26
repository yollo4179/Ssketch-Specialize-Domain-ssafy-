using UnityEngine;

/// <summary>
/// 폭탄 본체입니다(원본 specialized_project의 FallingNuke 이식). 프리미티브로 조립한
/// 팻맨 실루엣이 고정 속도로 낙하하다 지면에 닿으면 <see cref="NukeStrike.Detonate"/>를
/// 호출합니다. 물리가 아니라 직접 이동시키므로 낙하 시간이 항상 일정하고 도중에 아무것에도
/// 부딪혀 빗나가지 않습니다 — 콜라이더가 없어 무기/블라스트 판정에도 전혀 끼어들지 않습니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class FallingNuke : MonoBehaviour
{
    private static Material _sharedCasingMaterial;
    private static Material _sharedAccentMaterial;

    private NukeStrike _owner;
    private float _speed;
    private float _targetY;
    private bool _detonated;

    public static FallingNuke Create(NukeStrike owner, Vector3 spawnPoint, float speed)
    {
        GameObject root = new GameObject("FallingNuke");
        root.transform.position = spawnPoint;
        root.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        BuildBody(root.transform);

        FallingNuke bomb = root.AddComponent<FallingNuke>();
        bomb._owner = owner;
        bomb._speed = speed;
        bomb._targetY = FindGroundHeight(spawnPoint) + 1.2f;
        return bomb;
    }

    private static void BuildBody(Transform parent)
    {
        Material casing = GetSharedCasingMaterial();
        Material accent = GetSharedAccentMaterial();

        AddShape(parent, PrimitiveType.Sphere, casing, "Casing",
            Vector3.zero, Vector3.zero, new Vector3(3.4f, 4.6f, 3.4f));
        AddShape(parent, PrimitiveType.Sphere, casing, "Nose",
            new Vector3(0f, -2.0f, 0f), Vector3.zero, new Vector3(2.2f, 2.2f, 2.2f));
        AddShape(parent, PrimitiveType.Cylinder, accent, "Band",
            new Vector3(0f, 0.2f, 0f), Vector3.zero, new Vector3(3.5f, 0.35f, 3.5f));

        for (int i = 0; i < 4; i++)
        {
            float yaw = i * 90f;
            GameObject pivot = new GameObject("FinPivot_" + i);
            pivot.transform.SetParent(parent, false);
            pivot.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            AddShape(pivot.transform, PrimitiveType.Cube, casing, "Fin",
                new Vector3(0f, 2.5f, 1.3f), Vector3.zero, new Vector3(0.25f, 2.2f, 2.4f));
        }
    }

    private static GameObject AddShape(Transform parent, PrimitiveType type, Material material,
        string name, Vector3 position, Vector3 euler, Vector3 scale)
    {
        GameObject shape = GameObject.CreatePrimitive(type);
        shape.name = name;
        Object.Destroy(shape.GetComponent<Collider>());

        Renderer shapeRenderer = shape.GetComponent<Renderer>();
        shapeRenderer.sharedMaterial = material;
        shapeRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

        shape.transform.SetParent(parent, false);
        shape.transform.localPosition = position;
        shape.transform.localEulerAngles = euler;
        shape.transform.localScale = scale;
        return shape;
    }

    private static Material GetSharedCasingMaterial()
    {
        if (_sharedCasingMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            _sharedCasingMaterial = new Material(shader) { name = "Combat_NukeCasingShared" };
            _sharedCasingMaterial.SetColor("_BaseColor", new Color(0.15f, 0.16f, 0.18f));
        }
        return _sharedCasingMaterial;
    }

    private static Material GetSharedAccentMaterial()
    {
        if (_sharedAccentMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            _sharedAccentMaterial = new Material(shader) { name = "Combat_NukeAccentShared" };
            _sharedAccentMaterial.SetColor("_BaseColor", new Color(0.85f, 0.72f, 0.12f));
        }
        return _sharedAccentMaterial;
    }

    private void Update()
    {
        if (_detonated)
        {
            return;
        }

        transform.position += Vector3.down * (_speed * Time.deltaTime);
        transform.Rotate(0f, 55f * Time.deltaTime, 0f, Space.Self);

        if (transform.position.y > _targetY)
        {
            return;
        }

        _detonated = true;
        if (_owner != null)
        {
            _owner.Detonate(new Vector3(transform.position.x, _targetY, transform.position.z));
        }

        Destroy(gameObject);
    }

    private static float FindGroundHeight(Vector3 point)
    {
        if (Physics.Raycast(point, Vector3.down, out RaycastHit hit, 500f, ~0, QueryTriggerInteraction.Ignore))
        {
            return hit.point.y;
        }
        return 0f;
    }
}
