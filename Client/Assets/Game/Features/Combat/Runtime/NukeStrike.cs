using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 패닉 버튼(<see cref="NukeButton"/>)의 결과물입니다. 폭탄을 아주 높은 곳에서 떨어뜨린 뒤
/// (원본 specialized_project의 NukeStrike 이식), 착지하면 <see cref="ApplyBlast"/>로 넓은
/// 반경에 물리 넉백을 걸고 VFX Impact 에셋(코믹풍 BOOM 섬광 + 스파이크 링)을 재생한 뒤,
/// 버섯구름(기둥+캡)만 이 클래스가 절차적으로 추가로 그립니다.
///
/// 원본은 폭발 레이어마다 별도 Material 필드를 인스펙터로 받았지만, 여기서는 절차적
/// 화염구/파편 레이어 전체를 걷어내고 에셋 파티클로 대체했다 — 버섯구름만 여전히
/// 절차적(공유 런타임 머티리얼 + 프리미티브)인 이유는 팩에 그 규모의 전용 에셋이 없어서다.
/// </summary>
[DisallowMultipleComponent]
public sealed class NukeStrike : MonoBehaviour
{
    [Header("Drop")]
    [SerializeField] private float _dropHeight = 150f;
    [SerializeField] private float _dropSpeed = 62f;
    [SerializeField] private Vector3 _targetPoint = Vector3.zero;

    [Header("Blast")]
    [SerializeField] private float _blastRadius = 40f;

    [Tooltip("핵에 휘말린 캐릭터가 기절하는 시간(초). 거리에 따라 falloff가 곱해집니다.")]
    [SerializeField, Min(0f)] private float _blastStunSeconds = 3f;
    [SerializeField] private float _blastSpeed = 27f;
    [SerializeField] private float _falloffPower = 0.55f;
    [SerializeField] private float _upwardsBias = 0.85f;
    [SerializeField] private float _blastSpin = 14f;

    [Header("Mushroom cloud")]
    [SerializeField] private float _cloudHeight = 55f;
    [SerializeField] private float _capRadius = 22f;
    [SerializeField] private float _riseSeconds = 3.5f;
    [SerializeField] private int _stemPuffs = 16;
    [SerializeField] private int _capPuffs = 26;

    private static Material _sharedCloudMaterial;

    private PoolScope _poolScope;
    private float _flashRemaining;
    private const float FlashDuration = 0.9f;

    /// <summary>CombatSliceBootstrap이 전달 — VFX Impact 폭발 이펙트가 이 값으로 FX 풀을
    /// 대여합니다. null이면 PooledParticleEffect.Spawn이 조용히 아무것도 하지 않습니다.</summary>
    public void Configure(PoolScope poolScope)
    {
        _poolScope = poolScope;
    }

    /// <summary>폭탄을 스폰합니다. 착지하면 <see cref="Detonate"/>를 콜백으로 호출합니다.</summary>
    public void Launch()
    {
        FallingNuke.Create(this, _targetPoint + Vector3.up * _dropHeight, _dropSpeed);
    }

    public void Detonate(Vector3 centre)
    {
        float groundY = FindGroundHeight(centre);
        Vector3 origin = new Vector3(centre.x, groundY, centre.z);

        ApplyBlast(origin);
        // 절차적 ExplosionEffect(회색 화염구)는 더 이상 쓰지 않는다 — 카메라 흔들림/폭발음은
        // 아래에서 이미 별도로 재생하므로 그대로 유지된다.
        // VFX Impact — 버섯구름이 피어오르기 전, 지상에서 터지는 순간의 섬광.
        float coreScale = _blastRadius / 1.6f;
        float ringScale = _blastRadius / 1.1f;
        PooledParticleEffect.Spawn(
            _poolScope, ePrefabId.FX_VFXIMPACT_EXPLOSION_CORE, origin, Quaternion.identity, 1f, coreScale);
        PooledParticleEffect.Spawn(
            _poolScope, ePrefabId.FX_VFXIMPACT_EXPLOSION_RING, origin, Quaternion.identity, 1f, ringScale);
        BuildMushroomCloud(origin);

        _flashRemaining = FlashDuration;
        CameraShake.ShakeAt(origin, 6f);
        ExplosionAudio.Play(origin, 1f, 0.45f);
    }

    /// <summary>CharacterController 구동 액터(플레이어)용 핵 폭발입니다.
    /// 위 Rigidbody 경로와 같은 의도로, 질량을 나누지 않고 속도를 그대로 줍니다 -
    /// 무겁다는 이유로 핵을 버티면 안 됩니다.</summary>
    private void ApplyMotorNuke(StunnableActor actor, Vector3 actorCenter, Vector3 origin)
    {
        float distance = Vector3.Distance(actorCenter, origin);
        float falloff = Mathf.Pow(
            1f - Mathf.Clamp01(distance / _blastRadius), Mathf.Max(0.05f, _falloffPower));

        if (falloff <= 0f)
        {
            return;
        }

        Vector3 away = actorCenter - origin;
        away.y = 0f;
        Vector3 direction = away.sqrMagnitude > 0.001f
            ? (away.normalized + Vector3.up * _upwardsBias).normalized
            : Vector3.up;

        actor.ApplyMotorBlast(
            direction * (_blastSpeed * falloff), _blastStunSeconds * falloff);
    }

    private void ApplyBlast(Vector3 origin)
    {
        Collider[] hits = Physics.OverlapSphere(origin, _blastRadius, ~0, QueryTriggerInteraction.Ignore);
        HashSet<Rigidbody> affected = new HashSet<Rigidbody>();
        HashSet<StunnableActor> motorActors = new HashSet<StunnableActor>();

        foreach (Collider hit in hits)
        {
            Rigidbody body = hit.attachedRigidbody;

            // CharacterController는 PhysX에서 별도 액터라 attachedRigidbody가 null입니다.
            // 로켓과 같은 이유로, 콜라이더에서 직접 판정기를 찾아야 플레이어가 휘말립니다.
            if (body == null)
            {
                StunnableActor motorActor = hit.GetComponentInParent<StunnableActor>();
                if (motorActor != null
                    && motorActor.UsesMotorKnockback
                    && motorActors.Add(motorActor))
                {
                    ApplyMotorNuke(motorActor, hit.bounds.center, origin);
                }

                continue;
            }

            if (!affected.Add(body))
            {
                continue;
            }

            // 집에 전시된 그림은 kinematic이라 그냥 걸러졌습니다 - 먼저 풀어 줍니다.
            Painting.KnockLoose(body);

            if (body.isKinematic)
            {
                continue;
            }

            StunnableActor actor = body.GetComponent<StunnableActor>();
            if (actor != null)
            {
                actor.RegisterBlastImpact();
            }

            float distance = Vector3.Distance(body.worldCenterOfMass, origin);
            float falloff = Mathf.Pow(
                1f - Mathf.Clamp01(distance / _blastRadius), Mathf.Max(0.05f, _falloffPower));
            if (falloff <= 0f)
            {
                continue;
            }

            Vector3 away = body.worldCenterOfMass - origin;
            away.y = 0f;
            Vector3 direction = away.sqrMagnitude > 0.001f
                ? (away.normalized + Vector3.up * _upwardsBias).normalized
                : Vector3.up;

            // Impulse가 아니라 VelocityChange — 질량이 핵을 버티는 사유가 되면 안 된다.
            body.AddForce(direction * (_blastSpeed * falloff), ForceMode.VelocityChange);

            if (!body.freezeRotation)
            {
                body.AddTorque(Random.onUnitSphere * (_blastSpin * falloff), ForceMode.VelocityChange);
            }
        }
    }

    /// <summary>기둥 먼저, 캡은 기둥이 다 올라간 뒤에 지연 시작 — 이 지연이 있어야
    /// 연기 뭉치가 아니라 버섯 모양으로 읽힌다.</summary>
    private void BuildMushroomCloud(Vector3 origin)
    {
        float stemTop = _cloudHeight * 0.62f;

        for (int i = 0; i < _stemPuffs; i++)
        {
            float t = (float)i / Mathf.Max(1, _stemPuffs - 1);
            float height = Mathf.Lerp(3f, stemTop, t);
            float stemRadius = Mathf.Lerp(6f, 3f, t);
            Vector3 offset = Random.insideUnitSphere;
            offset.y = 0f;
            Vector3 position = origin + Vector3.up * height + offset.normalized * Random.Range(0f, stemRadius);

            FxPart puff = CreateCloudPart(position, "Stem_" + i);
            puff.delay = t * _riseSeconds * 0.55f;
            puff.duration = Random.Range(7f, 10f);
            puff.startScale = Vector3.one * Random.Range(3f, 5f);
            puff.endScale = Vector3.one * Random.Range(8f, 12f);
            puff.scaleEase = 1.6f;
            float grey = Random.Range(0.30f, 0.52f);
            puff.startColor = new Color(grey, grey * 0.93f, grey * 0.86f, 0.85f);
            puff.endColor = new Color(0.55f, 0.53f, 0.52f, 0f);
            puff.colorEase = 2.2f;
            puff.velocity = Vector3.up * Random.Range(3f, 6f);
            puff.drag = 0.35f;
            puff.spin = Random.insideUnitSphere * 12f;
            puff.Begin();
        }

        for (int i = 0; i < _capPuffs; i++)
        {
            // sqrt: 원판 전체에 고르게 퍼지도록(축 근처에 뭉치지 않게).
            float radial = Mathf.Sqrt(Random.value);
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float radius = radial * _capRadius;
            float height = _cloudHeight * Mathf.Lerp(0.92f, 0.68f, radial);
            Vector3 position = origin + new Vector3(
                Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);

            FxPart puff = CreateCloudPart(position, "Cap_" + i);
            puff.delay = _riseSeconds * (0.45f + radial * 0.35f) + Random.Range(0f, 0.4f);
            puff.duration = Random.Range(8f, 12f);
            puff.startScale = Vector3.one * Random.Range(4f, 6f);
            puff.endScale = Vector3.one * Random.Range(10f, 16f);
            puff.scaleEase = 1.5f;
            bool isFireRim = i % 7 == 0;
            float grey = Random.Range(0.34f, 0.58f);
            puff.startColor = isFireRim
                ? new Color(0.85f, 0.45f, 0.20f, 0.8f)
                : new Color(grey, grey * 0.94f, grey * 0.88f, 0.88f);
            puff.endColor = new Color(0.6f, 0.58f, 0.57f, 0f);
            puff.colorEase = 2.4f;
            Vector3 outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            puff.velocity = outward * (radial * Random.Range(2.5f, 5f)) + Vector3.up * Random.Range(1.5f, 3.5f);
            puff.drag = 0.5f;
            puff.spin = Random.insideUnitSphere * 10f;
            puff.Begin();
        }
    }

    private static FxPart CreateCloudPart(Vector3 position, string name)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = name;
        Object.Destroy(go.GetComponent<Collider>());

        Renderer partRenderer = go.GetComponent<Renderer>();
        partRenderer.sharedMaterial = GetSharedCloudMaterial();
        partRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        partRenderer.receiveShadows = false;

        go.transform.position = position;
        go.transform.rotation = Random.rotation;

        return go.AddComponent<FxPart>();
    }

    private static Material GetSharedCloudMaterial()
    {
        if (_sharedCloudMaterial != null)
        {
            return _sharedCloudMaterial;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        _sharedCloudMaterial = new Material(shader) { name = "Combat_NukeCloudShared" };
        return _sharedCloudMaterial;
    }

    private void Update()
    {
        if (_flashRemaining > 0f)
        {
            _flashRemaining = Mathf.Max(0f, _flashRemaining - Time.deltaTime);
        }
    }

    private void OnGUI()
    {
        if (UIFonts.Legacy != null) GUI.skin.font = UIFonts.Legacy;
        if (_flashRemaining <= 0f)
        {
            return;
        }

        float alpha = Mathf.Pow(_flashRemaining / FlashDuration, 1.6f);
        Color previous = GUI.color;
        GUI.color = new Color(1f, 0.97f, 0.9f, alpha);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = previous;
    }

    private static float FindGroundHeight(Vector3 centre)
    {
        if (Physics.Raycast(centre + Vector3.up * 2f, Vector3.down, out RaycastHit hit,
                200f, ~0, QueryTriggerInteraction.Ignore))
        {
            return hit.point.y;
        }

        return centre.y;
    }
}
