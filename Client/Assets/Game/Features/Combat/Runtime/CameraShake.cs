using UnityEngine;

/// <summary>
/// 감쇠하는 trauma 값으로 구동되는 카메라 흔들림입니다. PlayerCameraController가 자신의
/// LateUpdate에서 카메라 transform을 직접 쓰므로, 이 컴포넌트는 더 늦은 실행 순서로 그
/// 위에 오프셋을 얹습니다.
/// </summary>
[DefaultExecutionOrder(200)]
[DisallowMultipleComponent]
public sealed class CameraShake : MonoBehaviour
{
    [Header("Amplitude")]
    [SerializeField] private float _maxPositionOffset = 0.55f;
    [SerializeField] private float _maxRotationOffset = 2.4f;

    [Header("Feel")]
    [SerializeField] private float _frequency = 24f;
    [SerializeField] private float _decayPerSecond = 1.9f;

    [Header("Distance falloff")]
    [SerializeField] private float _falloffRadius = 26f;

    private float _trauma;
    private float _noiseSeed;

    private void Awake()
    {
        _noiseSeed = Random.Range(0f, 500f);
    }

    public static void ShakeAt(Vector3 worldPosition, float strength)
    {
        Camera camera = Camera.main;
        if (camera == null)
        {
            return;
        }

        CameraShake shake = camera.GetComponent<CameraShake>();
        if (shake == null)
        {
            return;
        }

        float distance = Vector3.Distance(camera.transform.position, worldPosition);
        float falloff = 1f - Mathf.Clamp01(distance / Mathf.Max(0.01f, shake._falloffRadius));
        shake.AddTrauma(strength * falloff * falloff);
    }

    public void AddTrauma(float amount)
    {
        _trauma = Mathf.Clamp01(_trauma + Mathf.Max(0f, amount));
    }

    private void LateUpdate()
    {
        if (_trauma <= 0f)
        {
            return;
        }

        _trauma = Mathf.Max(0f, _trauma - _decayPerSecond * Time.deltaTime);

        float magnitude = _trauma * _trauma;
        float time = Time.time * _frequency;

        Vector3 offset = new Vector3(
            Noise(0f, time),
            Noise(17f, time),
            Noise(34f, time) * 0.4f) * (_maxPositionOffset * magnitude);

        transform.position +=
            transform.right * offset.x +
            transform.up * offset.y +
            transform.forward * offset.z;

        Vector3 angles = new Vector3(
            Noise(51f, time),
            Noise(68f, time),
            Noise(85f, time)) * (_maxRotationOffset * magnitude);

        transform.rotation *= Quaternion.Euler(angles);
    }

    private float Noise(float channel, float time)
    {
        return (Mathf.PerlinNoise(_noiseSeed + channel, time) - 0.5f) * 2f;
    }
}
