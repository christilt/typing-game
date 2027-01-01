using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Unity.Cinemachine.CinemachineVirtualCamera))]
public class VCameraWithShake : MonoBehaviour
{
    public Unity.Cinemachine.CinemachineVirtualCamera Camera { get; private set; }

    private Coroutine _shakeCoroutine;

    public void VeryQuickShake() => Shake(4, 0.3f);
    public void QuickShake() => Shake(5, 0.5f);

    public void Shake(float intensity, float time)
    {
        StopShake();
        _shakeCoroutine = StartCoroutine(ShakeCoroutine(intensity, time));
    }

    public void StopShake()
    {
        if (_shakeCoroutine != null)
        {
            StopCoroutine(_shakeCoroutine);
            _shakeCoroutine = null;
        }

        SetAmplitude(0);
    }

    private IEnumerator ShakeCoroutine(float intensity, float time)
    {
        SetAmplitude(intensity);
        while (time > 0 && Time.timeScale > 0)
        {
            // Shake is presentation: use unscaled time so slow motion does not stretch it,
            // and stop immediately while paused (timeScale 0) instead of leaving it frozen.
            time -= Time.unscaledDeltaTime;
            yield return null;
        }
        SetAmplitude(0);
        _shakeCoroutine = null;
    }

    private void SetAmplitude(float amplitude)
    {
        if (Camera == null)
            return;

        var perlin = Camera.GetCinemachineComponent<Unity.Cinemachine.CinemachineBasicMultiChannelPerlin>();
        if (perlin != null)
            perlin.AmplitudeGain = amplitude;
    }

    private void Awake()
    {
        Camera = GetComponent<Unity.Cinemachine.CinemachineVirtualCamera>();
    }

    private void OnDisable()
    {
        StopShake();
    }
}
