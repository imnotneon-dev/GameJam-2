using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
public class CameraMovement : MonoBehaviour
{
    [Header("Breathing")]
    [SerializeField] private float breathsPerSecond = 0.22f;
    [SerializeField] private float breathHeight = 0.004f;
    [SerializeField] private float breathPitch = 0.35f;

    [Header("Idle drift")]
    [SerializeField] private float driftSpeed = 0.35f;
    [SerializeField] private float driftPosition = 0.003f;
    [SerializeField] private float driftDegrees = 0.18f;

    [Header("Cursor parallax")]
    [SerializeField] private bool parallaxEnabled = true;
    [SerializeField] private float maxYaw = 3.5f;
    [SerializeField] private float maxPitch = 2.2f;
    [SerializeField] private float maxSlideX = 0.035f;
    [SerializeField] private float maxSlideY = 0.015f;
    [SerializeField] private float cursorSmoothTime = 0.18f;

    [Header("Stress (panic breathing)")]
    [SerializeField] private float stressBreathRateMultiplier = 2.4f;
    [SerializeField] private float stressAmplitudeMultiplier = 2.0f;

    [Header("Shake kicks")]
    [SerializeField] private float shakePosition = 0.02f;
    [SerializeField] private float shakeDegrees = 2.0f;

    private Vector3 _basePosition;
    private Quaternion _baseRotation;

    private float _breathPhase;
    private float _stress;
    private float _stressTarget;

    private Vector2 _cursor;
    private Vector2 _cursorVelocity;

    private float _shakeStrength;
    private float _shakeDuration = 0.01f;
    private float _shakeTimeLeft;

    private void Awake()
    {
        RecaptureBasePose();
        _breathPhase = Random.value * Mathf.PI * 2f;
    }
    public void RecaptureBasePose()
    {
        _basePosition = transform.localPosition;
        _baseRotation = transform.localRotation;
    }

    public void SetStress(float value01)
    {
        _stressTarget = Mathf.Clamp01(value01);
    }

    public void Shake(float strength, float duration)
    {
        _shakeStrength = Mathf.Max(_shakeStrength * Mathf.Clamp01(_shakeTimeLeft / _shakeDuration), strength);
        _shakeDuration = Mathf.Max(0.01f, duration);
        _shakeTimeLeft = _shakeDuration;
    }

    public void SetParallaxEnabled(bool enabledState)
    {
        parallaxEnabled = enabledState;
    }

    private void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;
        float t = Time.unscaledTime;

        _stress = Mathf.MoveTowards(_stress, _stressTarget, dt * 0.4f);
        float rate = breathsPerSecond * Mathf.Lerp(1f, stressBreathRateMultiplier, _stress);
        float amp = Mathf.Lerp(1f, stressAmplitudeMultiplier, _stress);

        _breathPhase += dt * rate * Mathf.PI * 2f;
        float inhale = Mathf.Sin(_breathPhase);

        Vector3 pos = new Vector3(0f, inhale * breathHeight * amp, inhale * breathHeight * 0.5f * amp);
        Vector3 euler = new Vector3(-inhale * breathPitch * amp, 0f, 0f); // inhale = look up a hair

        float ds = t * driftSpeed;
        pos += new Vector3(Noise(ds, 0.1f), Noise(ds, 7.3f), 0f) * driftPosition;
        euler += new Vector3(Noise(ds, 13.7f), Noise(ds, 21.9f), Noise(ds, 33.1f)) * driftDegrees;

        Vector2 target = parallaxEnabled ? ReadCursorNormalised() : Vector2.zero;
        _cursor = Vector2.SmoothDamp(_cursor, target, ref _cursorVelocity, cursorSmoothTime, Mathf.Infinity, dt);
        pos += new Vector3(_cursor.x * maxSlideX, _cursor.y * maxSlideY, 0f);
        euler += new Vector3(-_cursor.y * maxPitch, _cursor.x * maxYaw, 0f);

        if (_shakeTimeLeft > 0f)
        {
            _shakeTimeLeft -= dt;
            float k = Mathf.Clamp01(_shakeTimeLeft / _shakeDuration);
            float s = _shakeStrength * k * k;
            float n = t * 38f;
            pos += new Vector3(Noise(n, 3.1f), Noise(n, 9.7f), Noise(n, 15.3f)) * (shakePosition * s);
            euler += new Vector3(Noise(n, 27.9f), Noise(n, 41.3f), Noise(n, 55.1f)) * (shakeDegrees * s);
        }

        transform.localPosition = _basePosition + pos;
        transform.localRotation = _baseRotation * Quaternion.Euler(euler);
    }

    private static Vector2 ReadCursorNormalised()
    {
        Vector2 p;
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current == null) return Vector2.zero;
        p = Mouse.current.position.ReadValue();
#else
        p = Input.mousePosition;
#endif
        float x = Screen.width > 0 ? p.x / Screen.width : 0.5f;
        float y = Screen.height > 0 ? p.y / Screen.height : 0.5f;
        return new Vector2(
            Mathf.Clamp((x - 0.5f) * 2f, -1f, 1f),
            Mathf.Clamp((y - 0.5f) * 2f, -1f, 1f));
    }

    private static float Noise(float t, float seed)
    {
        return Mathf.PerlinNoise(t, seed) * 2f - 1f;
    }
}