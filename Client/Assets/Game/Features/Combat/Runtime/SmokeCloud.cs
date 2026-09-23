using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 연막탄이 만드는 연막 구름입니다 (ITM-014).
///
/// 구름은 <b>자리</b>이고 시야 방해는 <b>그 안에 있는 사람</b>에게 걸립니다. 그래서
/// 맞은 순간 한 번 거는 섬광과 달리, 구름이 살아 있는 동안 안에 있는 사람에게 매 프레임
/// 짧은 효과를 다시 걸어 줍니다. 밖으로 나가면 갱신이 끊겨 스스로 옅어집니다 —
/// 구름을 벗어났는데 계속 안 보이면 도망칠 방법이 없습니다.
///
/// 구름은 터진 자리에서 <b>퍼져 나갑니다</b>. 반경이 처음부터 최대인 것이 아니라 시간에
/// 따라 자라고, 판정도 그 자란 반경을 씁니다 — 보이는 연기와 실제로 안 보이는 범위가
/// 어긋나면 "연기 밖인데 안 보인다"가 됩니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class SmokeCloud : MonoBehaviour
{
    /// <summary>안에 있는 사람에게 매 프레임 걸어 주는 짧은 효과 시간(초)입니다.
    /// 구름을 벗어난 뒤 이 시간만큼 지나면 시야가 돌아옵니다.</summary>
    private const float RefreshSeconds = 1.2f;

    /// <summary>터진 자리에서 최대 반경까지 퍼지는 데 걸리는 시간(초)입니다.</summary>
    private const float ExpandSeconds = 2.2f;

    /// <summary>연기 프리팹 하나가 덮는 반경(m)입니다. 이 값을 기준으로 몇 배 키울지
    /// 정합니다.</summary>
    private const float PrefabCoverRadius = 2.5f;

    /// <summary>
    /// 구름 하나를 이루는 연기 뭉치의 수입니다.
    /// </summary>
    /// <remarks>
    /// 프리팹 하나를 크게 키우는 것만으로는 반경이 채워지지 않습니다. 파티클 <b>수</b>는
    /// 그대로라 알갱이만 커지고 사이가 비어, 연기 사이로 상대가 그대로 보입니다. 여러
    /// 뭉치를 반경 안에 흩어 놓아야 실제로 가려집니다.
    /// </remarks>
    private const int PuffCount = 8;

    private float _radius;
    private float _expiresAt;
    private float _spawnedAt;
    private readonly List<Transform> _puffs = new();
    private readonly List<Vector3> _puffTargets = new();

    /// <summary>연기가 내는 소리입니다. 클립이 없으면 <c>null</c> 이고, 그래도 연막은 됩니다.</summary>
    private SmokeCloudAudio _audio;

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
        cloud._spawnedAt = Time.time;
        cloud._expiresAt = Time.time + seconds;
        cloud.BuildVisual(smokeEffect, radius);

        // 소리는 자식 오브젝트가 따로 들고 있습니다 — 판정이 끝나 이 컴포넌트를 꺼도
        // 남은 연기가 걷히는 동안 계속 울려야 하기 때문입니다.
        cloud._audio = SmokeCloudAudio.Attach(host.transform, ExpandSeconds);
        return cloud;
    }

    public float Radius => _radius;

    /// <summary>지금 이 순간 연기가 실제로 덮고 있는 반경입니다.</summary>
    public float CurrentRadius =>
        _radius * Mathf.Clamp01((Time.time - _spawnedAt) / ExpandSeconds);

    /// <summary>
    /// 연기를 실제로 그립니다.
    /// </summary>
    /// <remarks>
    /// 뭉치를 구름의 자식으로 답니다. 구름이 사라질 때 연기도 같이 사라져야 하는데,
    /// 따로 두면 판정은 끝났는데 연기만 남아 "보이는데 효과가 없는" 상태가 됩니다.
    ///
    /// 파티클 프리팹은 보통 몇 초짜리라 수명이 연막보다 짧습니다. 루프로 돌려 연막이
    /// 유지되는 동안 계속 나오게 합니다.
    /// </remarks>
    private void BuildVisual(GameObject smokeEffect, float radius)
    {
        if (smokeEffect == null) return;

        // 뭉치 하나가 반경의 절반쯤을 덮게 잡습니다. 그보다 작으면 사이가 비고, 크면
        // 하나하나가 반경 밖으로 삐져나옵니다.
        float puffScale = Mathf.Max(1f, radius * 0.55f / PrefabCoverRadius);

        for (int index = 0; index < PuffCount; index++)
        {
            GameObject puff = CatalogWeaponFx.Spawn(
                smokeEffect, transform.position, Quaternion.identity, puffScale);
            if (puff == null) return;

            puff.transform.SetParent(transform, true);
            _puffs.Add(puff.transform);
            _puffTargets.Add(ResolvePuffTarget(index, radius));

            foreach (ParticleSystem system in puff.GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystem.MainModule main = system.main;
                main.loop = true;

                // 뭉치마다 조금씩 어긋나게 시작합니다. 똑같이 시작하면 여덟 개가 한 몸처럼
                // 맥동해서 연기가 아니라 하나의 큰 물체로 보입니다.
                system.Play(true);
                system.time = index * 0.35f;
            }
        }
    }

    /// <summary>
    /// 뭉치가 최종적으로 가 있을 자리입니다(구름 기준 로컬 좌표).
    /// </summary>
    /// <remarks>
    /// 첫 뭉치는 폭심에 두고 나머지는 둘레에 고르게 돌립니다. 높이를 조금씩 달리해
    /// 납작한 원반이 아니라 덩어리로 보이게 합니다.
    /// </remarks>
    private static Vector3 ResolvePuffTarget(int index, float radius)
    {
        if (index == 0) return Vector3.up * (radius * 0.25f);

        float angle = Mathf.PI * 2f * (index - 1) / Mathf.Max(1, PuffCount - 1);
        float spread = radius * (index % 2 == 0 ? 0.65f : 0.45f);

        return new Vector3(
            Mathf.Cos(angle) * spread,
            radius * (0.15f + 0.2f * (index % 3)),
            Mathf.Sin(angle) * spread);
    }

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

        float grown = Mathf.Clamp01((now - _spawnedAt) / ExpandSeconds);
        SpreadPuffs(grown);

        float radius = _radius * grown;
        if (radius <= 0.01f) return;

        // 반경 안의 플레이어에게 효과를 갱신합니다. 연막은 피아를 가리지 않습니다 —
        // 던진 사람도 자기 연막에 갇히는 것이 기획 의도입니다(로켓런처의 자기 피격과 같은 결).
        Collider[] hits = Physics.OverlapSphere(
            transform.position, radius, ~0, QueryTriggerInteraction.Ignore);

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

    /// <summary>뭉치를 폭심에서 바깥으로 밀어내 연기가 퍼지는 것처럼 보이게 합니다.</summary>
    private void SpreadPuffs(float grown)
    {
        for (int i = 0; i < _puffs.Count; i++)
        {
            if (_puffs[i] == null) continue;
            _puffs[i].localPosition = _puffTargets[i] * grown;
        }
    }

    /// <summary>파티클 방출만 멈추고, 남은 연기가 걷힌 뒤 스스로 사라집니다.</summary>
    private void FadeOutAndDestroy()
    {
        float linger = 0f;

        for (int i = 0; i < _puffs.Count; i++)
        {
            if (_puffs[i] == null) continue;

            foreach (ParticleSystem system in
                _puffs[i].GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystem.MainModule main = system.main;
                main.loop = false;
                system.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                linger = Mathf.Max(linger, main.startLifetime.constantMax);
            }
        }

        float lifetime = Mathf.Min(linger, 6f);

        // 소리도 연기와 같은 속도로 잦아듭니다. 먼저 끊으면 아직 연기가 보이는데
        // 조용해져, 연막이 사라진 줄 알고 들어갔다 갇힙니다.
        if (_audio != null) _audio.BeginFade(lifetime);

        // 남은 연기가 사라지는 동안에는 판정이 없어야 하므로 컴포넌트를 먼저 끕니다.
        enabled = false;
        Destroy(gameObject, lifetime);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.62f, 0.64f, 0.66f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, CurrentRadius);

        Gizmos.color = new Color(0.62f, 0.64f, 0.66f, 0.15f);
        Gizmos.DrawWireSphere(transform.position, _radius);
    }
}
