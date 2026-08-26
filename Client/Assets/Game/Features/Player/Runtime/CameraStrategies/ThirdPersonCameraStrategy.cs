using UnityEngine;

public sealed class ThirdPersonCameraStrategy : ICameraViewStrategy
{
    private readonly float _distance;
    private readonly Vector3 _pivotOffset;
    private readonly float _collisionRadius;
    private readonly LayerMask _collisionMask;
    private Vector3 _positionVelocity;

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
        Vector3 pivot = context.Target.position + lookRotation * _pivotOffset;
        Vector3 backward = lookRotation * Vector3.back;
        float cameraDistance = _distance;

        if (Physics.SphereCast(
                pivot,
                _collisionRadius,
                backward,
                out RaycastHit hit,
                _distance,
                _collisionMask,
                QueryTriggerInteraction.Ignore))
        {
            cameraDistance = Mathf.Max(
                0.1f,
                hit.distance - _collisionRadius);
        }

        Vector3 desiredPosition = pivot + backward * cameraDistance;
        Transform cameraTransform = context.CameraTransform;
        cameraTransform.position = Vector3.SmoothDamp(
            cameraTransform.position,
            desiredPosition,
            ref _positionVelocity,
            0.08f,
            Mathf.Infinity,
            deltaTime);
        cameraTransform.rotation = lookRotation;
    }

    public void Exit(CameraStrategyContext context)
    {
    }
}
