using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RicochetReaper
{
    /// <summary>
    /// MEGABONK-INSPIRED DYNAMIC 3D CAMERA RIG!
    /// - Default Mode: Over-the-Shoulder Third-Person Chase with free mouse swivel, scroll zoom,
    ///   speed-driven FOV surge (58 -> 75 deg), banking Dutch roll on strafe/bhop/dash,
    ///   vertical spring-follow on jumps/slams, and collision pull-in!
    /// - Toggle [V]: Classic elevated Tactical 3/4 Arena view anytime.
    /// - Title Mode: Sweeping elevated panoramic showcase of the multi-tier sunlit sky-citadel!
    /// </summary>
    public class CameraRigController : MonoBehaviour
    {
        public CinemachineCamera gameplayCam;
        public CinemachineCamera titleCam;
        public Transform playerTarget;
        public Transform gameplayFollowProxy;
        public Transform titleOrbitPivot;

        public bool ThirdPersonMode { get; private set; } = true;
        public float Yaw { get; private set; } = 0f;
        public float Pitch { get; private set; } = 21f;
        public float Distance { get; private set; } = 9.4f;
        public float MouseSensitivity = 0.16f;
        public float titleOrbitSpeedDeg = 3.2f;

        bool _titleMode = true;
        float _titleSwayPhase;
        float _currentFov = 58f;
        float _currentRoll = 0f;
        float _fovPunch = 0f;
        Vector3 _camSmoothPos;
        Vector3 _camSmoothVel;
        CinemachineBrain _brain;
        Camera _mainCam;

        void Start()
        {
            _mainCam = Camera.main;
            if (_mainCam != null) _brain = _mainCam.GetComponent<CinemachineBrain>();
            if (playerTarget == null && PlayerController.Instance != null)
                playerTarget = PlayerController.Instance.transform;
            if (playerTarget != null) Yaw = playerTarget.eulerAngles.y;
            ApplyMode();
        }

        public void SetTitleMode(bool isTitle)
        {
            _titleMode = isTitle;
            ApplyMode();
            UpdateCursorState();
        }

        public void SetThirdPersonMode(bool enable)
        {
            ThirdPersonMode = enable;
            ApplyMode();
            UpdateCursorState();
        }

        public void SetAngles(float yaw, float pitch, float dist = -1f)
        {
            Yaw = yaw;
            Pitch = Mathf.Clamp(pitch, -6f, 64f);
            if (dist > 0f) Distance = Mathf.Clamp(dist, 5.5f, 18f);
        }

        public void TriggerFovPunch(float delta) => _fovPunch = Mathf.Clamp(_fovPunch + delta, -8f, 14f);

        void ApplyMode()
        {
            if (titleCam != null) titleCam.Priority = _titleMode ? 25 : 5;
            if (gameplayCam != null) gameplayCam.Priority = _titleMode ? 5 : 25;
            // In Third-Person Chase we drive Camera.main directly for razor-sharp mouse responsiveness & FOV surge!
            if (_brain != null) _brain.enabled = _titleMode || !ThirdPersonMode;
        }

        void UpdateCursorState()
        {
            var gm = GameManager.Instance;
            bool lockIt = !_titleMode && ThirdPersonMode && gm != null && gm.Phase == GamePhase.Playing && !Application.isBatchMode;
            Cursor.lockState = lockIt ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !lockIt;
        }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            var gm = GameManager.Instance;
            var p = PlayerController.Instance;

            // Toggle camera mode with V!
            var kb = Keyboard.current;
            if (!_titleMode && gm != null && gm.Phase == GamePhase.Playing && kb != null && kb.vKey.wasPressedThisFrame)
            {
                SetThirdPersonMode(!ThirdPersonMode);
                gm.ShowBannerExternal(ThirdPersonMode ? "CHASE CAMERA  [V]" : "TACTICAL CAMERA  [V]", Palette.Bank2Gold);
            }

            if (_titleMode)
            {
                if (titleOrbitPivot != null)
                {
                    _titleSwayPhase += dt * 0.22f;
                    titleOrbitPivot.localRotation = Quaternion.Euler(0f, Mathf.Sin(_titleSwayPhase) * 28f, 0f);
                }
                if (_mainCam != null && Mathf.Abs(_mainCam.fieldOfView - 46f) > 0.1f)
                    _mainCam.fieldOfView = Mathf.Lerp(_mainCam.fieldOfView, 46f, dt * 4f);
                return;
            }

            if (_mainCam == null) _mainCam = Camera.main;
            if (playerTarget == null && p != null) playerTarget = p.transform;
            if (playerTarget == null || _mainCam == null) return;

            UpdateCursorState();

            if (!ThirdPersonMode)
            {
                // Classic elevated Tactical 3/4 view (keeps full arena clarity!)
                if (gameplayFollowProxy != null)
                {
                    Vector3 target = Vector3.Lerp(playerTarget.position, Vector3.zero, 0.28f);
                    target.y = playerTarget.position.y + 1.0f;
                    gameplayFollowProxy.position = Vector3.Lerp(gameplayFollowProxy.position, target, Mathf.Clamp01(dt * 8f));
                }
                return;
            }

            // Mouse-Look Orbit during active Playing!
            var mouse = Mouse.current;
            if (gm != null && gm.Phase == GamePhase.Playing && mouse != null && !p.IsUsingSyntheticInput)
            {
                Vector2 md = mouse.delta.ReadValue();
                if (Cursor.lockState == CursorLockMode.Locked)
                {
                    Yaw += md.x * MouseSensitivity;
                    Pitch = Mathf.Clamp(Pitch - md.y * MouseSensitivity * 0.85f, -6f, 62f);
                }
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                    Distance = Mathf.Clamp(Distance - Mathf.Sign(scroll) * 0.85f, 5.8f, 16.5f);
            }

            // Dynamic FOV Surge driven by Bhop velocity, Dash, Jump-Pad launch, & Overdrive!
            float speedNorm = p != null ? Mathf.Clamp01(p.HorizontalSpeed / 14f) : 0f;
            float bhopBonus = p != null ? (p.BhopMultiplier - 1f) * 14f : 0f;
            float dashBonus = p != null && p.IsDashing ? 9f : 0f;
            float odBonus   = p != null && p.IsOverdriveActive ? 5f : 0f;
            _fovPunch = Mathf.Lerp(_fovPunch, 0f, Mathf.Clamp01(dt * 8f));
            float wantFov = Mathf.Clamp(58f + speedNorm * 5f + bhopBonus + dashBonus + odBonus + _fovPunch, 50f, 78f);
            _currentFov = Mathf.Lerp(_currentFov, wantFov, Mathf.Clamp01(dt * 9f));
            _mainCam.fieldOfView = _currentFov;

            // Banking Dutch Roll on strafe/dash!
            float strafe = p != null ? p.LocalStrafeVelocityNormalized : 0f;
            float wantRoll = Mathf.Clamp(-strafe * 3.0f, -3.5f, 3.5f);
            _currentRoll = Mathf.Lerp(_currentRoll, wantRoll, Mathf.Clamp01(dt * 10f));

            // Pivot slightly over Kaze's right shoulder so the reticle & thrown chakram are unobstructed!
            Quaternion rot = Quaternion.Euler(Pitch, Yaw, 0f);
            Vector3 pivot = playerTarget.position + Vector3.up * 2.15f + rot * new Vector3(0.62f, 0f, 0f);
            Vector3 desiredCam = pivot - rot * (Vector3.forward * Distance);

            // Prevent dipping beneath terraced stone floor or mountain rim!
            float minCamY = ArenaHeightSampler.SampleFloorHeight(desiredCam) + 1.15f;
            if (desiredCam.y < minCamY) desiredCam.y = minCamY;

            // Soft obstacle pull-in against tall pillars/walls
            if (Physics.SphereCast(pivot, 0.35f, (desiredCam - pivot).normalized, out RaycastHit hit, Distance, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<MirrorSurface>() != null)
                    desiredCam = pivot + (desiredCam - pivot).normalized * Mathf.Max(2.2f, hit.distance - 0.3f);
            }

            if (_camSmoothPos == Vector3.zero) _camSmoothPos = desiredCam;
            _camSmoothPos = Vector3.SmoothDamp(_camSmoothPos, desiredCam, ref _camSmoothVel, 0.045f, 160f, dt);

            // Apply micro-shake from TimeAndJuiceManager!
            Vector3 shake = TimeAndJuiceManager.Instance != null ? TimeAndJuiceManager.Instance.ConsumeShakeOffset() : Vector3.zero;
            _mainCam.transform.position = _camSmoothPos + shake;
            Vector3 lookTarget = pivot + rot * (Vector3.forward * 28f);
            _mainCam.transform.rotation = Quaternion.LookRotation((lookTarget - _camSmoothPos).normalized, Vector3.up) * Quaternion.Euler(0f, 0f, _currentRoll);
        }
    }
}
