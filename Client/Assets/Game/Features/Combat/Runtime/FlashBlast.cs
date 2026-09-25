using UnityEngine;

/// <summary>
/// 섬광탄이 터졌을 때 <b>내 화면</b>이 얼마나 하얘질지 정합니다 (ITM-014).
/// </summary>
/// <remarks>
/// <para>
/// 섬광은 맞은 사람의 눈에서 일어나는 일이므로, 호스트가 판정해 알려 주는 것이 아니라
/// 각 클라이언트가 <b>자기 화면</b>에 대해 직접 계산합니다. 터진 자리만 알면 되고, 그
/// 자리는 모두가 2708 로 똑같이 받습니다 — 그래서 서버 작업 없이도 모두에게 걸립니다.
/// </para>
/// <para>
/// 세기는 세 가지를 곱해서 나옵니다.
/// <list type="number">
/// <item><b>거리</b> — 반경 밖은 0. 안쪽은 멀수록 약해집니다.</item>
/// <item><b>화면</b> — 화면 밖은 0. 중앙에 가까울수록 강합니다.</item>
/// <item><b>가림</b> — 벽 뒤에서 터졌으면 0.</item>
/// </list>
/// </para>
/// </remarks>
public static class FlashBlast
{
    /// <summary>
    /// 화면 중앙에서 이 비율 안쪽은 "정면으로 봤다"로 칩니다(0 = 정중앙, 1 = 가장자리).
    /// </summary>
    private const float CenterZone = 0.45f;

    /// <summary>
    /// 화면 가장자리에서도 이만큼은 남깁니다.
    /// </summary>
    /// <remarks>
    /// 0으로 두면 가장자리에서 터진 섬광이 아무 일도 일어나지 않은 것이 됩니다. 눈가로
    /// 본 섬광도 눈은 부십니다 — 다만 정면으로 본 것보다 훨씬 짧게 끝납니다.
    /// </remarks>
    private const float EdgeStrength = 0.25f;

    /// <summary>
    /// 가림 검사를 할 때 착탄면 바로 앞에서 멈추는 여유(m)입니다.
    /// </summary>
    /// <remarks>
    /// 수류탄은 바닥에 <b>닿아서</b> 터지므로 터진 자리가 바닥면 위에 있습니다. 거기까지
    /// 그대로 쏘면 그 바닥 자신이 걸려서 "벽에 가렸다"가 됩니다 — 발밑에 던졌을 때
    /// 아무 일도 안 일어나던 원인입니다.
    /// </remarks>
    private const float SurfaceMargin = 0.35f;

    /// <summary>카메라를 못 찾았을 때 쓰는 시야 반각(도)입니다.</summary>
    private const float FallbackEdgeAngle = 60f;

    /// <summary>눈높이입니다. 거리와 가림을 잴 때 발밑이 아니라 여기서 잽니다.</summary>
    private const float EyeHeight = 1.5f;

    /// <summary>
    /// 섬광을 내 화면에 적용합니다. 범위 밖이거나 보지 않았으면 아무 일도 없습니다.
    /// </summary>
    /// <param name="center">터진 자리입니다.</param>
    /// <param name="blindSeconds">정면으로 봤을 때의 지속 시간입니다.</param>
    /// <param name="radius">이 거리 밖은 영향이 없습니다.</param>
    /// <returns>
    /// 실제로 적용된 실명 시간(초)입니다. 범위 밖이거나 보지 않았으면 0 입니다.
    /// </returns>
    /// <remarks>
    /// 돌려주는 이유는 <b>소리가 화면과 같은 세기를 따라야</b> 하기 때문입니다. 정면으로
    /// 본 사람은 오래 눈이 멀고 이명도 길게, 곁눈으로 본 사람은 둘 다 짧게 —
    /// 같은 값에서 나와야 어긋나지 않습니다.
    /// </remarks>
    public static float ApplyToLocalPlayer(Vector3 center, float blindSeconds, float radius)
    {
        if (blindSeconds <= 0f || radius <= 0f) return 0f;

        PlayerVisionEffects vision = PlayerVisionEffects.Local;
        if (vision == null) return 0f;

        float strength = ResolveStrength(vision.transform, center, radius);
        if (strength <= 0f) return 0f;

        float applied = blindSeconds * strength;
        vision.ApplyBlind(applied);
        return applied;
    }

    /// <summary>
    /// 0(전혀 안 보임) ~ 1(정면으로 가까이서 봄) 사이의 세기입니다.
    /// </summary>
    /// <remarks>
    /// 계산을 <c>ApplyToLocalPlayer</c>에서 떼어 둔 것은 테스트 때문입니다. 화면에
    /// 그려 보지 않고도 "옆을 보고 있으면 약하다"를 확인할 수 있어야 합니다.
    /// </remarks>
    public static float ResolveStrength(Transform viewer, Vector3 center, float radius)
    {
        if (viewer == null || radius <= 0f) return 0f;

        Camera camera = Camera.main;

        // ---------------------------------------------------------------- 1) 거리
        //
        // 거리는 <b>사람</b>에서 잽니다. 카메라에서 재면 3인칭에서 카메라가 뒤에 있는
        // 만큼 실제보다 멀게 나와, 바로 옆에서 터져도 약하게 걸립니다.
        Vector3 eyes = viewer.position + Vector3.up * EyeHeight;
        float distance = Vector3.Distance(eyes, center);
        if (distance > radius) return 0f;

        float distanceFalloff = 1f - Mathf.Clamp01(distance / radius);
        if (distanceFalloff <= 0f) return 0f;

        // ---------------------------------------------------------------- 2) 화면
        float screenFalloff = ResolveScreenFalloff(camera, viewer, center);
        if (screenFalloff <= 0f) return 0f;

        // ---------------------------------------------------------------- 3) 가림
        //
        // 보이는지를 따지는 것이므로 가림도 <b>카메라</b>에서 잽니다. 눈에서 재면
        // 3인칭에서 화면에 뻔히 보이는데도 캐릭터 앞의 벽에 가렸다고 나옵니다.
        Vector3 eye = camera != null ? camera.transform.position : eyes;
        if (IsBlocked(eye, center)) return 0f;

        return distanceFalloff * screenFalloff;
    }

    /// <summary>
    /// 터진 자리가 화면 어디에 잡혔는지로 세기를 정합니다. 화면 밖이면 0입니다.
    /// </summary>
    /// <remarks>
    /// 시야각을 원뿔로 근사하지 않고 <b>카메라의 실제 투영</b>을 씁니다. 화면은 사각형인데
    /// 원뿔로 재면 아래·모서리 쪽이 실제보다 일찍 잘립니다 — 3인칭에서 발밑에 던진 섬광이
    /// 화면에 뻔히 보이는데도 "안 봤다"로 판정되던 이유입니다.
    ///
    /// 이 방식은 1인칭·3인칭·조준을 따로 다루지 않아도 됩니다. 어느 쪽이든 그 순간 화면에
    /// 잡힌 그대로가 기준이 됩니다.
    /// </remarks>
    private static float ResolveScreenFalloff(Camera camera, Transform viewer, Vector3 center)
    {
        if (camera == null)
        {
            // 카메라가 없으면 캐릭터가 향한 쪽으로 대신 잽니다.
            Vector3 toCenter = center - (viewer.position + Vector3.up * EyeHeight);
            if (toCenter.sqrMagnitude < 0.0001f) return 1f;

            float angle = Vector3.Angle(viewer.forward, toCenter.normalized);
            if (angle > FallbackEdgeAngle) return 0f;
            return Mathf.Lerp(1f, EdgeStrength, Mathf.Clamp01(angle / FallbackEdgeAngle));
        }

        Vector3 viewport = camera.WorldToViewportPoint(center);

        // z 가 음수면 카메라 뒤입니다. 이 검사를 빼면 등 뒤에서 터진 것이 화면 앞쪽에
        // 잡힌 것처럼 나옵니다.
        if (viewport.z <= 0f) return 0f;
        if (viewport.x < 0f || viewport.x > 1f) return 0f;
        if (viewport.y < 0f || viewport.y > 1f) return 0f;

        // 화면 중앙이 0, 가장자리가 1 입니다.
        float offset = new Vector2(
            (viewport.x - 0.5f) * 2f,
            (viewport.y - 0.5f) * 2f).magnitude;

        if (offset <= CenterZone) return 1f;

        return Mathf.Lerp(1f, EdgeStrength,
            Mathf.InverseLerp(CenterZone, 1f, Mathf.Min(offset, 1f)));
    }

    /// <summary>
    /// 눈과 터진 자리 사이를 <b>지형지물</b>이 막고 있는지입니다.
    /// </summary>
    /// <remarks>
    /// 사람은 막는 것으로 치지 않습니다. 앞에 누가 서 있다고 섬광이 안 통하면, 붐비는
    /// 자리일수록 섬광탄이 무력해져 쓰는 의미가 사라집니다. 벽만 막습니다.
    ///
    /// 착탄면 바로 앞에서 멈추는 것(<see cref="SurfaceMargin"/>)이 중요합니다. 끝까지
    /// 쏘면 수류탄이 닿아서 터진 그 바닥이 스스로를 가린 것이 됩니다.
    /// </remarks>
    private static bool IsBlocked(Vector3 eye, Vector3 center)
    {
        Vector3 delta = center - eye;
        float distance = delta.magnitude;

        float probe = distance - SurfaceMargin;
        if (probe <= 0.05f) return false;

        RaycastHit[] hits = Physics.RaycastAll(
            eye, delta / distance, probe, ~0, QueryTriggerInteraction.Ignore);

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null) continue;
            if (hit.collider.GetComponentInParent<StunnableActor>() != null) continue;

            return true;
        }

        return false;
    }
}
