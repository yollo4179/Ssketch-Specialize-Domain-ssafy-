using UnityEngine;

/// <summary>
/// 연막탄이 만드는 연막 구름입니다 (ITM-014).
///
/// 구름은 <b>자리</b>이고 시야 방해는 <b>그 안에 있는 사람</b>에게 걸립니다. 그래서
/// 맞은 순간 한 번 거는 섬광과 달리, 구름이 살아 있는 동안 안에 있는 사람에게 매 프레임
/// 짧은 효과를 다시 걸어 줍니다. 밖으로 나가면 갱신이 끊겨 스스로 옅어집니다 —
/// 구름을 벗어났는데 계속 안 보이면 도망칠 방법이 없습니다.
///
/// 시각 표현은 <b>프로토타입</b>입니다. 파티클 프리팹이 준비되면 이 컴포넌트가 그것을
/// 생성하도록 바꾸면 되고, 판정(반경·수명·갱신)은 그대로 씁니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class SmokeCloud : MonoBehaviour
{
    /// <summary>안에 있는 사람에게 매 프레임 걸어 주는 짧은 효과 시간(초)입니다.
    /// 구름을 벗어난 뒤 이 시간만큼 지나면 시야가 돌아옵니다.</summary>
    private const float RefreshSeconds = 0.7f;

    /// <summary>연기 프리팹이 기본으로 덮는 반경(m)입니다. 이 값을 기준으로 실제
    /// 반경에 맞춰 크기를 키웁니다 — 파티클을 그대로 두면 판정 반경과 눈에 보이는
    /// 연기가 따로 놀아, 연기 밖인데 안 보이거나 그 반대가 됩니다.</summary>
    private const float PrefabCoverRadius = 2.5f;

    private float _radius;
    private float _expiresAt;
    private GameObject _visual;

    /// <summary>
    /// 연막을 피웁니다.
    /// </summary>
    /// <param name="smokeEffect">
    /// 연기 파티클 프리팹입니다. 비어 있어도 판정은 그대로 동작합니다 — 팀원 저장소에
    /// 연기 팩이 없을 때 연막탄 자체가 못 쓰게 되면 안 됩니다.
    /// </param>
    public static SmokeCloud Spawn(Vector3 center, float radius, float seconds,
        GameObject smokeEffect = null)
    {
        if (radius <= 0f || seconds <= 0f)
        {
            return null;
        }

        GameObject host = new GameObject("SmokeCloud");
        host.transform.position = center;

        SmokeCloud cloud = host.AddComponent<SmokeCloud>();
        cloud._radius = radius;
        cloud._expiresAt = Time.time + seconds;
        cloud.BuildVisual(smokeEffect, center, radius);
        return cloud;
    }

    /// <summary>
    /// 연기를 실제로 그립니다.
    /// </summary>
    /// <remarks>
    /// 파티클을 구름의 자식으로 답니다. 구름이 사라질 때 연기도 같이 사라져야 하는데,
    /// 따로 두면 판정은 끝났는데 연기만 남아 "보이는데 효과가 없는" 상태가 됩니다.
    ///
    /// 파티클 프리팹은 보통 몇 초짜리라 수명이 연막보다 짧습니다. 루프로 돌려 연막이
    /// 유지되는 동안 계속 나오게 합니다.
    /// </remarks>
    private void BuildVisual(GameObject smokeEffect, Vector3 center, float radius)
    {
        if (smokeEffect == null) return;

        _visual = CatalogWeaponFx.Spawn(smokeEffect, center, Quaternion.identity,
            radius / PrefabCoverRadius);
        if (_visual == null) return;

        _visual.transform.SetParent(transform, true);

        foreach (ParticleSystem system in _visual.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            system.Play(true);
        }
    }

    public float Radius => _radius;

    private void Update()
    {
        float now = Time.time;
        if (now >= _expiresAt)
        {
            // 연기를 즉시 지우면 뚝 끊겨 보입니다. 새로 나오는 것만 멈추고, 이미 떠
            // 있는 연기가 자연히 걷힌 뒤에 사라집니다. 판정은 이 순간 이미 끝납니다.
            FadeOutAndDestroy();
            return;
        }

        // 반경 안의 플레이어에게 효과를 갱신합니다. 연막은 피아를 가리지 않습니다 —
        // 던진 사람도 자기 연막에 갇히는 것이 기획 의도입니다(로켓런처의 자기 피격과 같은 결).
        Collider[] hits = Physics.OverlapSphere(
            transform.position, _radius, ~0, QueryTriggerInteraction.Ignore);

        PlayerVisionEffects lastApplied = null;
        for (int i = 0; i < hits.Length; i++)
        {
            PlayerVisionEffects vision = hits[i].GetComponentInParent<PlayerVisionEffects>();
            if (vision == null || vision == lastApplied)
            {
                continue;
            }

            vision.ApplySmoke(RefreshSeconds);
            lastApplied = vision;
        }
    }

    /// <summary>파티클 방출만 멈추고, 남은 연기가 걷힌 뒤 스스로 사라집니다.</summary>
    private void FadeOutAndDestroy()
    {
        float linger = 0f;

        if (_visual != null)
        {
            foreach (ParticleSystem system in _visual.GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystem.MainModule main = system.main;
                main.loop = false;
                system.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                linger = Mathf.Max(linger, main.startLifetime.constantMax);
            }
        }

        // 남은 연기가 사라지는 동안에는 판정이 없어야 하므로 컴포넌트를 먼저 끕니다.
        enabled = false;
        Destroy(gameObject, Mathf.Min(linger, 6f));
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.62f, 0.64f, 0.66f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, _radius);
    }
}
