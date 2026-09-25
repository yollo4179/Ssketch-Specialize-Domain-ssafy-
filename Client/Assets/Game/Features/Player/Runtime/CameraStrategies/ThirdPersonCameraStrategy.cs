using UnityEngine;

public sealed class ThirdPersonCameraStrategy : ICameraViewStrategy
{
    private const int CollisionHitCapacity = 32;

    private readonly float _distance;
    private readonly Vector3 _pivotOffset;
    private readonly float _collisionRadius;
    private readonly LayerMask _collisionMask;
    private Vector3 _positionVelocity;
    private bool _snapNextTick;
    private readonly RaycastHit[] _collisionHits = new RaycastHit[CollisionHitCapacity];

    public ThirdPersonCameraStrategy(
        float distance,
        Vector3 pivotOffset,
        float collisionRadius,
        LayerMask collisionMask)
    {
        _distance = Mathf.Max(0.1f, distance);
        _pivotOffset = pivotOffset;
        _collisionRadius = Mathf.Max(0.01f, collisionRadius);
        _collisionMask = collisionMask;
    }

    public eCameraViewMode Mode => eCameraViewMode.ThirdPerson;

    public void Enter(CameraStrategyContext context)
    {
        context.Visibility.SetFirstPerson(false);
        _positionVelocity = Vector3.zero;
    }

    public void Tick(
        CameraStrategyContext context,
        Quaternion lookRotation,
        float deltaTime)
    {
        Vector3 pivot = context.TargetPosition + lookRotation * _pivotOffset;
        Vector3 backward = lookRotation * Vector3.back;
        float cameraDistance = ResolveCameraDistance(context, pivot, backward);

        Vector3 desiredPosition = pivot + backward * cameraDistance;
        Transform cameraTransform = context.CameraTransform;

        // 순간이동 직후입니다. SphereCast까지 끝난 뒤에 바꿔치므로 벽 속에
        // 박히지 않고, 보간 속도도 함께 비웁니다.
        if (_snapNextTick)
        {
            _snapNextTick = false;
            _positionVelocity = Vector3.zero;
            cameraTransform.position = desiredPosition;
            cameraTransform.rotation = lookRotation;
            return;
        }

        Vector3 smoothedPosition = Vector3.SmoothDamp(
            cameraTransform.position,
            desiredPosition,
            ref _positionVelocity,
            0.08f,
            Mathf.Infinity,
            deltaTime);

        // 입력으로 계산된 lookRotation은 그대로 유지합니다. 보간된 위치를 피벗에서
        // 카메라 뒤쪽으로 뻗는 시선축에 투영하여, 위치 쪽을 회전에 맞춥니다.
        // 따라서 위치 보간 중에도 camera.forward는 항상 플레이어 피벗을 통과합니다.
        float smoothedDistance = Vector3.Dot(
            smoothedPosition - pivot,
            backward);
        cameraTransform.position = pivot
            + backward * Mathf.Max(0.1f, smoothedDistance);
        cameraTransform.rotation = lookRotation;
    }

    public void Exit(CameraStrategyContext context)
    {
    }

    public void Snap() => _snapNextTick = true;

    private float ResolveCameraDistance(
        CameraStrategyContext context,
        Vector3 pivot,
        Vector3 backward)
    {
        int hitCount = Physics.SphereCastNonAlloc(
            pivot,
            _collisionRadius,
            backward,
            _collisionHits,
            _distance,
            _collisionMask,
            QueryTriggerInteraction.Ignore);

        Transform ignoreRoot = context.CollisionIgnoreRoot;
        float nearestDistance = _distance;
        bool hasBlockingHit = false;
        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = _collisionHits[i];
            Collider collider = hit.collider;
            if (collider == null) continue;

            Transform hitTransform = collider.transform;
            if (ignoreRoot != null &&
                (hitTransform == ignoreRoot || hitTransform.IsChildOf(ignoreRoot)))
            {
                continue;
            }

            nearestDistance = Mathf.Min(nearestDistance, hit.distance);
            hasBlockingHit = true;
        }

        return hasBlockingHit
            ? Mathf.Max(0.1f, nearestDistance - _collisionRadius)
            : _distance;
    }
}
