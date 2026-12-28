using System.Collections;
using Unity.Cinemachine;
using UnityEngine;

namespace RicochetReaper
{
    /// <summary>
    /// Single owner of Time.timeScale (hit-stop, bullet-time recall aim, overdrive dilation, pause),
    /// Cinemachine Impulse screenshake, and full-screen impact flash requests.
    /// Guarantees effects never fight each other over Time.timeScale!
    /// </summary>
    public class TimeAndJuiceManager : MonoBehaviour
    {
        public static TimeAndJuiceManager Instance { get; private set; }

        [Header("Impulse")]
        public CinemachineImpulseSource impulseSource;

        [Header("Tunables")]
        public float bulletTimeScale = 0.24f;
        public float overdriveTimeScale = 0.62f;

        bool _paused;
        bool _bulletTime;
        bool _overdriveSlow;
        float _hitStopUntilUnscaled;
        float _fixedDeltaBase;
        float _shakeMag;
        Vector3 _shakeDir;

        public bool IsBulletTime => _bulletTime;
        public bool IsInHitStop => Time.unscaledTime < _hitStopUntilUnscaled;

        public event System.Action<Color, float, float> ScreenFlashRequested;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _fixedDeltaBase = 1f / 60f;
            Time.fixedDeltaTime = _fixedDeltaBase;
        }

        void OnDestroy()
        {
            if (Instance == this)
            {
                Time.timeScale = 1f;
                Time.fixedDeltaTime = 0.02f;
            }
        }

        public void SetPaused(bool paused)
        {
            _paused = paused;
            ApplyScale();
        }

        public void SetBulletTime(bool active)
        {
            _bulletTime = active;
            ApplyScale();
        }

        public void SetOverdriveActive(bool active)
        {
            _overdriveSlow = active;
            ApplyScale();
        }

        public void ResetAll()
        {
            _paused = false;
            _bulletTime = false;
            _overdriveSlow = false;
            _hitStopUntilUnscaled = 0f;
            Time.timeScale = 1f;
            Time.fixedDeltaTime = _fixedDeltaBase;
            GameAudio.Instance?.SetMusicPitch(1f);
        }

        public void TriggerHitStop(float durationSeconds = 0.055f)
        {
            float until = Time.unscaledTime + Mathf.Clamp(durationSeconds, 0.02f, 0.14f);
            if (until > _hitStopUntilUnscaled)
                _hitStopUntilUnscaled = until;
            ApplyScale();
        }

        public void Shake(float amplitude = 0.35f, Vector3? direction = null)
        {
            _shakeMag = Mathf.Clamp(_shakeMag + amplitude, 0f, 1.4f);
            _shakeDir = direction.HasValue && direction.Value.sqrMagnitude > 0.01f
                ? direction.Value.normalized
                : Random.onUnitSphere;
            if (impulseSource == null) return;
            Vector3 dir = direction.HasValue && direction.Value.sqrMagnitude > 0.01f
                ? direction.Value.normalized
                : new Vector3(Random.Range(-1f, 1f), 0.3f, Random.Range(-1f, 1f)).normalized;
            impulseSource.GenerateImpulseWithVelocity(dir * (amplitude * 3.8f));
        }

        public Vector3 ConsumeShakeOffset()
        {
            if (_shakeMag <= 0.005f) return Vector3.zero;
            Vector3 off = Random.insideUnitSphere * (_shakeMag * 0.42f);
            _shakeMag = Mathf.MoveTowards(_shakeMag, 0f, Time.unscaledDeltaTime * 3.2f);
            return off;
        }

        public void RequestFlash(Color color, float alpha = 0.38f, float duration = 0.14f)
        {
            ScreenFlashRequested?.Invoke(color, alpha, duration);
        }

        void Update()
        {
            ApplyScale();
        }

        void ApplyScale()
        {
            float target = 1f;
            if (_paused)
                target = 0f;
            else if (Time.unscaledTime < _hitStopUntilUnscaled)
                target = 0.05f;
            else if (_bulletTime)
                target = bulletTimeScale;
            else if (_overdriveSlow)
                target = overdriveTimeScale;

            Time.timeScale = target;
            Time.fixedDeltaTime = _fixedDeltaBase * Mathf.Max(0.05f, target > 0f ? target : 1f);

            if (GameAudio.Instance != null)
            {
                float musicPitch = _paused ? 1f : (_bulletTime ? 0.78f : (_overdriveSlow ? 1.07f : 1f));
                GameAudio.Instance.SetMusicPitch(musicPitch);
            }
        }
    }
}
