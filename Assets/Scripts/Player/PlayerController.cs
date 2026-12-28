using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RicochetReaper
{
    /// <summary>
    /// Hero Vesper controller: snappy twin-stick action movement, cursor aim,
    /// i-frame Blink-Dash with afterimage ghosts & Razor Graze detection,
    /// Vitality cores, Solar Overdrive surge, and safe octagon arena bounds clamping.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController Instance { get; private set; }

        [Header("Movement")]
        public float moveSpeed = 11.2f;
        public float dashSpeed = 29f;
        public float dashDuration = 0.16f;
        public float dashCooldown = 0.62f;
        public float arenaMaxRadius = 13.6f;

        [Header("Vitality & Overdrive")]
        public int maxHearts = 5;
        public int currentHearts = 5;
        public float overdriveCharge = 0f; // 0..100
        public float overdriveDuration = 6.5f;

        [Header("References")]
        public PlayerMotionRig motionRig;
        public ChakramWeapon weapon;
        public AimLineRenderer aimLine;
        public Transform handSocket;
        public Renderer[] heroRenderers;
        public GameObject catchRingVisual;

        public bool IsDashing => _dashRemaining > 0f;
        public bool IsInvulnerable => _invulnTimer > 0f || IsDashing;
        public bool IsOverdriveActive => _overdriveTimer > 0f;
        public float HorizontalSpeed => new Vector2(_velocity.x, _velocity.z).magnitude;
        public float BhopMultiplier => _bhopMult;
        public bool IsGrounded => _isGrounded;
        public bool IsAirSlamming => _airSlamming;
        public bool IsUsingSyntheticInput => _useSyntheticInput;
        public float LocalStrafeVelocityNormalized
        {
            get
            {
                var cam = Camera.main;
                if (cam == null) return 0f;
                Vector3 right = cam.transform.right; right.y = 0f; right.Normalize();
                return Mathf.Clamp(Vector3.Dot(_velocity, right) / Mathf.Max(1f, moveSpeed), -1.5f, 1.5f);
            }
        }

        public float OverdriveTimeNormalized => overdriveDuration > 0f ? Mathf.Clamp01(_overdriveTimer / overdriveDuration) : 0f;
        public float DashReadyNormalized => dashCooldown > 0f ? 1f - Mathf.Clamp01(_dashCooldownTimer / dashCooldown) : 1f;
        public Vector3 AimWorldPoint { get; private set; }
        public Vector3 AimDirection { get; private set; } = Vector3.forward;
        public Vector3 MoveVelocity => _velocity;

        CharacterController _cc;
        Vector3 _velocity;
        float _verticalVel;
        bool _isGrounded = true;
        bool _wasGrounded = true;
        float _coyoteTimer;
        float _jumpBufferTimer;
        int _airJumpsLeft = 1;
        float _lastLandTime = -10f;
        float _bhopMult = 1.0f;
        bool _airSlamming;
        Vector3 _dashDir;
        float _dashRemaining;
        float _dashCooldownTimer;
        float _invulnTimer;
        float _overdriveTimer;
        float _grazeCooldown;
        float _footDustTimer;
        bool _flashActive;
        bool _holdRecallStarted;
        float _holdRecallTime;
        float _syntheticMoveX, _syntheticMoveZ;
        bool _useSyntheticInput;
        Vector3 _syntheticAimDir = Vector3.forward;

        MaterialPropertyBlock _mpb;
        static readonly int PropFlashAmount = Shader.PropertyToID("_FlashAmount");
        static readonly int PropFlashColor  = Shader.PropertyToID("_FlashColor");

        void Awake()
        {
            Instance = this;
            _cc = GetComponent<CharacterController>();
            _mpb = new MaterialPropertyBlock();
            if (motionRig == null) motionRig = GetComponent<PlayerMotionRig>();
            if (heroRenderers == null || heroRenderers.Length == 0)
                heroRenderers = GetComponentsInChildren<Renderer>();
        }

        public void ResetForNewRun()
        {
            currentHearts = maxHearts;
            overdriveCharge = 25f;
            _overdriveTimer = 0f;
            _dashRemaining = 0f;
            _dashCooldownTimer = 0f;
            _invulnTimer = 0f;
            _grazeCooldown = 0f;
            _velocity = Vector3.zero;
            _holdRecallStarted = false;
            _holdRecallTime = 0f;
            _useSyntheticInput = false;
            _verticalVel = 0f;
            _bhopMult = 1.0f;
            _airSlamming = false;
            _airJumpsLeft = 1;
            _isGrounded = true;

            _cc.enabled = false;
            transform.position = new Vector3(0f, 0f, -6.5f);
            transform.rotation = Quaternion.identity;
            _cc.enabled = true;

            SetFlash(Palette.HeroCeramic, 0f);
            weapon?.ResetToHand();
            TimeAndJuiceManager.Instance?.SetOverdriveActive(false);
            TimeAndJuiceManager.Instance?.SetBulletTime(false);
            GameAudio.Instance?.SetRecallHoldActive(false);
            UpdateCatchRingVisual(false, 0f);
        }

        public void SetSyntheticMove(Vector2 move, Vector3 aimDir)
        {
            _useSyntheticInput = true;
            _syntheticMoveX = move.x;
            _syntheticMoveZ = move.y;
            if (aimDir.sqrMagnitude > 0.01f)
            {
                _syntheticAimDir = new Vector3(aimDir.x, 0f, aimDir.z).normalized;
                AimDirection = _syntheticAimDir;
                AimWorldPoint = transform.position + AimDirection * 10f;
            }
        }

        public void ClearSyntheticInput() => _useSyntheticInput = false;

        public void Heal(int amount = 1)
        {
            int before = currentHearts;
            currentHearts = Mathf.Min(maxHearts, currentHearts + amount);
            if (currentHearts > before)
                VfxPool.Instance?.SpawnPopup(transform.position, $"+{currentHearts - before} CORE", Palette.VitalEmerald, 1.1f);
        }

        public void AddOverdrive(float amount)
        {
            if (IsOverdriveActive) return;
            overdriveCharge = Mathf.Clamp(overdriveCharge + amount, 0f, 100f);
        }

        public void ResetDashCooldown() => _dashCooldownTimer = 0f;

        public void TryActivateOverdrive()
        {
            if (IsOverdriveActive || overdriveCharge < 100f) return;
            overdriveCharge = 0f;
            _overdriveTimer = overdriveDuration;
            TimeAndJuiceManager.Instance?.SetOverdriveActive(true);
            TimeAndJuiceManager.Instance?.RequestFlash(Palette.Bank2Gold, 0.55f, 0.25f);
            TimeAndJuiceManager.Instance?.Shake(0.65f);
            GameAudio.Instance?.PlayOverdrive();
            GameAudio.Instance?.Announce(AnnouncerLine.Overdrive, 4, 0.5f);
            VfxPool.Instance?.EmitRing(transform.position + Vector3.up * 0.15f, Palette.Bank2Gold, 0.8f, 10.5f, 0.45f);
            VfxPool.Instance?.EmitMilestoneConfetti(transform.position, 32);
            VfxPool.Instance?.SpawnPopup(transform.position, "SOLAR OVERDRIVE!", Palette.Bank2Gold, 1.45f, 1.0f);
            GameManager.Instance?.OnOverdriveActivated();
        }

        public void TriggerRazorGraze(Vector3 hazardPos)
        {
            if (_grazeCooldown > 0f) return;
            _grazeCooldown = 0.45f;
            AddOverdrive(22f);
            ResetDashCooldown();
            GameManager.Instance?.AddStyleScore(180, "RAZOR GRAZE");
            GameAudio.Instance?.PlayGraze();
            GameAudio.Instance?.Announce(AnnouncerLine.RazorGraze, 2, 1.6f);
            TimeAndJuiceManager.Instance?.TriggerHitStop(0.035f);
            TimeAndJuiceManager.Instance?.RequestFlash(Palette.Bank1Cyan, 0.28f, 0.12f);
            VfxPool.Instance?.EmitSparks((transform.position + hazardPos) * 0.5f + Vector3.up, Palette.Bank1Cyan, 16, 12f, 0.36f);
            VfxPool.Instance?.SpawnPopup(transform.position, "GRAZE!", Palette.Bank1Cyan, 1.15f);

            if (GameManager.Instance != null && GameManager.Instance.HasBoon(BoonId.GrazeNova))
                SpawnGrazeNova();
        }

        void SpawnGrazeNova()
        {
            Vector3 p = transform.position + Vector3.up * 0.2f;
            VfxPool.Instance?.EmitRing(p, Palette.Bank0Amber, 0.5f, 6.2f, 0.30f);
            VfxPool.Instance?.EmitSparks(p, Palette.Bank0Amber, 22, 14f, 0.42f);
            var cols = Physics.OverlapSphere(p, 5.2f);
            foreach (var c in cols)
            {
                var enemy = c.GetComponentInParent<EnemyBase>();
                if (enemy != null && enemy.IsAlive)
                    enemy.TakeDamage(2, 1, p, true);
            }
        }

        public void TakeDamage(int amount = 1, Vector3? sourcePos = null)
        {
            if (IsInvulnerable) return;
            if (GameManager.Instance == null || GameManager.Instance.Phase != GamePhase.Playing) return;

            currentHearts = Mathf.Max(0, currentHearts - amount);
            _invulnTimer = 1.15f;
            GameAudio.Instance?.PlayHurt();
            TimeAndJuiceManager.Instance?.TriggerHitStop(0.065f);
            TimeAndJuiceManager.Instance?.Shake(0.62f, sourcePos.HasValue ? (transform.position - sourcePos.Value) : null);
            TimeAndJuiceManager.Instance?.RequestFlash(Palette.HeroCrimson, 0.24f, 0.16f);
            VfxPool.Instance?.EmitSparks(transform.position + Vector3.up, Palette.HeroCrimson, 14, 10f, 0.28f);
            GameManager.Instance.OnPlayerDamaged(currentHearts);
            StartCoroutine(HurtBlinkRoutine());
        }

        IEnumerator HurtBlinkRoutine()
        {
            _flashActive = true;
            float elapsed = 0f;
            while (elapsed < 0.28f)
            {
                SetFlash(Palette.EnemyThreat, (elapsed % 0.09f) < 0.045f ? 0.85f : 0.15f);
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            SetFlash(Palette.EnemyThreat, 0f);
            _flashActive = false;
        }

        public void PulseCatchFlash(Color col)
        {
            if (_flashActive) return;
            StartCoroutine(FlashPulseRoutine(col, 0.16f));
        }

        IEnumerator FlashPulseRoutine(Color col, float dur)
        {
            float e = 0f;
            while (e < dur)
            {
                SetFlash(col, 1f - Ease.OutCubic(e / dur));
                e += Time.unscaledDeltaTime;
                yield return null;
            }
            SetFlash(col, 0f);
        }

        void SetFlash(Color col, float amt)
        {
            if (heroRenderers == null) return;
            for (int i = 0; i < heroRenderers.Length; i++)
            {
                var r = heroRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(PropFlashColor, new Color(col.r * 2f, col.g * 2f, col.b * 2f, 1f));
                _mpb.SetFloat(PropFlashAmount, amt);
                r.SetPropertyBlock(_mpb);
            }
        }

        public void UpdateCatchRingVisual(bool show, float normalized)
        {
            if (catchRingVisual == null) return;
            catchRingVisual.SetActive(show);
            if (show)
            {
                float s = Mathf.Lerp(1.1f, 3.6f, normalized);
                catchRingVisual.transform.localScale = new Vector3(s, s, 1f);
                catchRingVisual.transform.Rotate(Vector3.forward, Time.unscaledDeltaTime * 220f, Space.Self);
            }
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;

            if (gm.Phase != GamePhase.Playing)
            {
                // Live breathing idle on Title / Boon / Pause / Ended!
                motionRig?.Animate(Vector3.zero, 0f, 0f, false, Time.unscaledDeltaTime);
                aimLine?.SetVisible(false);
                if (gm.Phase == GamePhase.Title) UpdateCatchRingVisual(false, 0f);
                return;
            }

            float rawDt = Time.deltaTime;
            float dt = TimeAndJuiceManager.Instance != null && TimeAndJuiceManager.Instance.IsBulletTime
                ? Mathf.Lerp(rawDt, Time.unscaledDeltaTime, 0.52f)
                : (IsOverdriveActive ? Mathf.Lerp(rawDt, Time.unscaledDeltaTime, 0.55f) : rawDt);

            _dashCooldownTimer = Mathf.Max(0f, _dashCooldownTimer - Time.unscaledDeltaTime);
            _invulnTimer = Mathf.Max(0f, _invulnTimer - Time.unscaledDeltaTime);
            _grazeCooldown = Mathf.Max(0f, _grazeCooldown - Time.unscaledDeltaTime);

            if (_overdriveTimer > 0f)
            {
                _overdriveTimer -= Time.unscaledDeltaTime;
                if (_overdriveTimer <= 0f)
                    TimeAndJuiceManager.Instance?.SetOverdriveActive(false);
            }

            ReadAim();
            Vector2 moveInput = ReadMoveInput();
            HandleCombatInputs();
            MoveCharacter(moveInput, dt);

            // Aim line only when Chakram is in hand
            bool inHand = weapon != null && weapon.State == ChakramState.InHand;
            if (aimLine != null)
            {
                aimLine.SetVisible(inHand);
                if (inHand)
                    aimLine.UpdatePrediction(transform.position + Vector3.up * 1.05f, AimDirection, weapon.GetNextThrowBankBonus(), weapon.MaxBounces);
            }

            // Animate Hero Vesper procedurally!
            Vector3 localVel = transform.InverseTransformDirection(_velocity / Mathf.Max(0.1f, moveSpeed));
            float speedNorm = Mathf.Clamp01(_velocity.magnitude / moveSpeed);
            motionRig?.Animate(localVel, speedNorm, 0f, IsDashing, Time.unscaledDeltaTime);
        }

        Vector2 ReadMoveInput()
        {
            if (_useSyntheticInput) return new Vector2(_syntheticMoveX, _syntheticMoveZ).normalized;
            var kb = Keyboard.current;
            if (kb == null) return Vector2.zero;
            float x = 0f, z = 0f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) z -= 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) z += 1f;
            Vector2 v = new Vector2(x, z);
            return v.sqrMagnitude > 1f ? v.normalized : v;
        }

        public void LaunchFromJumpPad(float upSpeed, Vector3 horizontalBoost)
        {
            _verticalVel = upSpeed;
            _isGrounded = false;
            _airSlamming = false;
            _airJumpsLeft = 1;
            _velocity.x += horizontalBoost.x;
            _velocity.z += horizontalBoost.z;
            _bhopMult = Mathf.Max(_bhopMult, 1.35f);
            FindAnyObjectByType<CameraRigController>()?.TriggerFovPunch(8f);
        }

        public void TriggerSyntheticJump()
        {
            _jumpBufferTimer = 0.2f;
        }

        public void TriggerSyntheticSlam()
        {
            if (!_isGrounded)
            {
                _airSlamming = true;
                _verticalVel = -36f;
            }
        }

        void ReadAim()
        {
            if (_useSyntheticInput) return;
            var cam = Camera.main;
            var mouse = Mouse.current;
            if (cam == null) return;
            var rig = FindAnyObjectByType<CameraRigController>();
            bool thirdPerson = rig != null && rig.ThirdPersonMode;

            if (thirdPerson)
            {
                // Center-reticle aiming with soft horizontal target magnetism for godlike mid-air bhop throws!
                Vector3 fwd = cam.transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude > 0.01f) AimDirection = fwd.normalized;
                AimWorldPoint = transform.position + AimDirection * 18f;

                EnemyBase best = null;
                float bestDot = Mathf.Cos(10f * Mathf.Deg2Rad);
                for (int i = 0; i < EnemyBase.ActiveEnemies.Count; i++)
                {
                    var e = EnemyBase.ActiveEnemies[i];
                    if (e == null || !e.IsAlive) continue;
                    Vector3 to = e.transform.position - transform.position; to.y = 0f;
                    if (to.magnitude > 28f || to.magnitude < 1.2f) continue;
                    float dot = Vector3.Dot(AimDirection, to.normalized);
                    if (dot > bestDot) { bestDot = dot; best = e; }
                }
                if (best != null)
                {
                    Vector3 to = best.transform.position - transform.position; to.y = 0f;
                    AimDirection = Vector3.Slerp(AimDirection, to.normalized, 0.55f).normalized;
                    AimWorldPoint = best.transform.position;
                }
                return;
            }

            if (mouse == null) return;
            Vector2 mp = mouse.position.ReadValue();
            Ray ray = cam.ScreenPointToRay(mp);
            Plane plane = new Plane(Vector3.up, new Vector3(0f, transform.position.y + 1.05f, 0f));
            if (plane.Raycast(ray, out float enter))
            {
                Vector3 hit = ray.GetPoint(enter);
                AimWorldPoint = hit;
                Vector3 dir = hit - transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.04f)
                    AimDirection = dir.normalized;
            }
        }

        void HandleCombatInputs()
        {
            if (_useSyntheticInput) return;
            var mouse = Mouse.current;
            var kb = Keyboard.current;

            // JUMP + Bunny-Hop Momentum (Space) + Air-Slam (Ctrl / C) + Dash (Shift)!
            if (kb != null)
            {
                if (kb.spaceKey.wasPressedThisFrame) _jumpBufferTimer = 0.16f;
                if (kb.leftShiftKey.wasPressedThisFrame) TryDash(ReadMoveInput());
                if ((kb.leftCtrlKey.wasPressedThisFrame || kb.cKey.wasPressedThisFrame) && !_isGrounded && !_airSlamming)
                {
                    _airSlamming = true;
                    _verticalVel = -38f;
                    GameAudio.Instance?.PlayDash();
                }
                if (kb.qKey.wasPressedThisFrame)
                    TryActivateOverdrive();
            }

            if (mouse == null || weapon == null) return;

            // LMB: Throw OR Perfect Catch!
            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (weapon.State == ChakramState.InHand)
                {
                    weapon.Throw(AimDirection);
                    motionRig?.TriggerThrow();
                }
                else if (weapon.CanPerfectCatch)
                {
                    weapon.ExecutePerfectCatch();
                }
                else if (weapon.State == ChakramState.Flying)
                {
                    // Quick second tap also initiates crisp Recall if player prefers 1-button flow!
                    weapon.TriggerSnapRecall();
                }
            }

            // RMB: Bullet-Time Tether Aim (Hold) → Release = SNAP-RECALL!
            bool rmbDown = mouse.rightButton.wasPressedThisFrame;
            bool rmbHeld = mouse.rightButton.isPressed;
            bool rmbUp   = mouse.rightButton.wasReleasedThisFrame;

            if (rmbDown && weapon.CanPerfectCatch)
            {
                weapon.ExecutePerfectCatch();
                return;
            }

            if (rmbDown && (weapon.State == ChakramState.Flying || weapon.State == ChakramState.Returning))
            {
                _holdRecallStarted = true;
                _holdRecallTime = 0f;
                TimeAndJuiceManager.Instance?.SetBulletTime(true);
                GameAudio.Instance?.SetRecallHoldActive(true);
            }

            if (_holdRecallStarted && rmbHeld)
            {
                _holdRecallTime += Time.unscaledDeltaTime;
                weapon.UpdateTetherAimPreview(true);
                if (_holdRecallTime >= 1.35f) // safety cap so slow-mo never lingers forever
                {
                    EndRecallHoldAndSnap();
                }
            }

            if (_holdRecallStarted && (rmbUp || weapon.State == ChakramState.InHand))
            {
                EndRecallHoldAndSnap();
            }
        }

        void EndRecallHoldAndSnap()
        {
            _holdRecallStarted = false;
            TimeAndJuiceManager.Instance?.SetBulletTime(false);
            GameAudio.Instance?.SetRecallHoldActive(false);
            if (weapon != null)
            {
                weapon.UpdateTetherAimPreview(false);
                if (weapon.State == ChakramState.Flying)
                    weapon.TriggerSnapRecall();
            }
        }

        public void TryDash(Vector2 input)
        {
            if (_dashCooldownTimer > 0f || IsDashing) return;
            Vector3 d = input.sqrMagnitude > 0.05f ? new Vector3(input.x, 0f, input.y).normalized : AimDirection;
            _dashDir = d;
            _dashRemaining = dashDuration;
            _dashCooldownTimer = dashCooldown;
            GameAudio.Instance?.PlayDash();
            motionRig?.TriggerDashStretch();
            VfxPool.Instance?.EmitRing(transform.position + Vector3.up * 0.14f, Palette.Bank1Cyan, 0.4f, 2.5f, 0.22f);
            VfxPool.Instance?.EmitDust(transform.position, Palette.HeroCeramic, 5, 0.7f);

            if (GameManager.Instance != null && GameManager.Instance.HasBoon(BoonId.GrazeNova))
                SpawnGrazeNova();

            // Check immediate proximity to enemy hazards for Razor Graze!
            CheckGrazeProximity();
        }

        void CheckGrazeProximity()
        {
            var cols = Physics.OverlapSphere(transform.position + Vector3.up * 1f, 2.65f);
            foreach (var c in cols)
            {
                if (c.GetComponent<EnemyProjectile>() != null)
                {
                    TriggerRazorGraze(c.transform.position);
                    return;
                }
            }
        }

        void MoveCharacter(Vector2 input, float dt)
        {
            var sys = SynergyBuildSystem.Instance;
            float statSpeed = sys != null ? sys.SpeedMultiplier : 1f;
            float speedMult = (IsOverdriveActive ? 1.25f : 1f) * statSpeed * _bhopMult;

            // Convert WASD into camera-relative world vector in 3D Chase mode!
            Vector3 wishDir;
            var rig = FindAnyObjectByType<CameraRigController>();
            var cam = Camera.main;
            if (rig != null && rig.ThirdPersonMode && cam != null)
            {
                Vector3 fwd = cam.transform.forward; fwd.y = 0f; fwd.Normalize();
                Vector3 rgt = cam.transform.right; rgt.y = 0f; rgt.Normalize();
                wishDir = (fwd * input.y + rgt * input.x);
                if (wishDir.sqrMagnitude > 1f) wishDir.Normalize();
            }
            else
            {
                wishDir = new Vector3(input.x, 0f, input.y);
            }

            if (_dashRemaining > 0f)
            {
                _dashRemaining -= Time.unscaledDeltaTime;
                _velocity = _dashDir * (dashSpeed * statSpeed);
                _verticalVel = Mathf.Max(_verticalVel, 0f);
                _cc.Move(_velocity * Time.unscaledDeltaTime);
            }
            else
            {
                Vector3 targetVel = wishDir * (moveSpeed * speedMult);
                float accel = _isGrounded ? 18f : 7.5f; // Source-style air-strafe curve!
                _velocity = Vector3.Lerp(_velocity, targetVel, Mathf.Clamp01(dt * accel));

                // Coyote & Jump Buffer -> Bunny-Hop momentum chain!
                _jumpBufferTimer = Mathf.Max(0f, _jumpBufferTimer - Time.unscaledDeltaTime);
                if (_isGrounded) _coyoteTimer = 0.14f;
                else _coyoteTimer = Mathf.Max(0f, _coyoteTimer - dt);

                if (_jumpBufferTimer > 0f)
                {
                    if (_coyoteTimer > 0f)
                    {
                        bool isBhop = (Time.time - _lastLandTime) < 0.24f && wishDir.sqrMagnitude > 0.05f;
                        if (isBhop)
                        {
                            float bhopCap = 1.75f + (sys != null ? sys.GetLevel(UpgradeId.VelocityTome) * 0.12f : 0f);
                            _bhopMult = Mathf.Min(bhopCap, _bhopMult + 0.18f);
                            GameAudio.Instance?.PlayBhopStep(_bhopMult);
                            VfxPool.Instance?.EmitRing(transform.position + Vector3.up * 0.08f, Palette.Bank2Gold, 0.3f, 2.2f, 0.2f);
                            rig?.TriggerFovPunch(3.5f);
                        }
                        else _bhopMult = Mathf.Lerp(_bhopMult, 1.0f, 0.6f);

                        _verticalVel = 12.6f * Mathf.Sqrt(statSpeed);
                        _coyoteTimer = 0f;
                        _jumpBufferTimer = 0f;
                        _isGrounded = false;
                        VfxPool.Instance?.EmitDust(transform.position, Palette.HeroCeramic, 4, 0.55f);
                    }
                    else if (_airJumpsLeft > 0)
                    {
                        _airJumpsLeft--;
                        _verticalVel = 11.8f * Mathf.Sqrt(statSpeed);
                        _jumpBufferTimer = 0f;
                        GameAudio.Instance?.PlayDash();
                        VfxPool.Instance?.EmitRing(transform.position + Vector3.up * 0.1f, Palette.Hex("#3CE6FF"), 0.4f, 2.4f, 0.24f);
                    }
                }

                // Gravity (faster snappy slam!)
                float grav = _airSlamming ? 78f : 31f;
                _verticalVel -= grav * dt;

                Vector3 motion = _velocity + Vector3.up * _verticalVel;
                _cc.Move(motion * dt);

                // Decay bhop gently while walking grounded without chaining jumps
                if (_isGrounded && (Time.time - _lastLandTime) > 0.28f)
                    _bhopMult = Mathf.MoveTowards(_bhopMult, 1.0f, dt * 1.4f);

                if (_isGrounded && _velocity.magnitude > 2.5f)
                {
                    _footDustTimer -= dt;
                    if (_footDustTimer <= 0f)
                    {
                        _footDustTimer = 0.20f;
                        VfxPool.Instance?.EmitDust(transform.position, Palette.StoneSlate, 2, 0.48f);
                    }
                }
            }

            // Analytical multi-tier floor grounding (core y=0, 4 ramps, outer terrace y=3.2m) + clamp outer wall (r=27.8m)!
            Vector3 p = transform.position;
            Vector2 xz = new Vector2(p.x, p.z);
            if (xz.magnitude > 27.6f)
            {
                xz = xz.normalized * 27.6f;
                p.x = xz.x; p.z = xz.y;
            }
            float floorY = ArenaHeightSampler.SampleFloorHeight(p);
            if (p.y <= floorY + 0.05f && _verticalVel <= 0f)
            {
                p.y = floorY;
                _verticalVel = 0f;
                _wasGrounded = _isGrounded;
                _isGrounded = true;
                _airJumpsLeft = 1;
                if (!_wasGrounded)
                {
                    _lastLandTime = Time.time;
                    if (_airSlamming) ExecuteAirSlamImpact(p);
                }
            }
            else
            {
                _wasGrounded = _isGrounded;
                _isGrounded = false;
            }

            if ((p - transform.position).sqrMagnitude > 0.0001f)
            {
                _cc.enabled = false;
                transform.position = p;
                _cc.enabled = true;
            }

            // Face aim direction cleanly
            if (AimDirection.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(AimDirection, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Mathf.Clamp01(Time.unscaledDeltaTime * 22f));
            }
        }

        void ExecuteAirSlamImpact(Vector3 p)
        {
            _airSlamming = false;
            float size = SynergyBuildSystem.Instance != null ? SynergyBuildSystem.Instance.SizeMultiplier : 1f;
            float radius = 6.2f * size;
            GameAudio.Instance?.PlayAirSlam();
            TimeAndJuiceManager.Instance?.Shake(0.65f);
            TimeAndJuiceManager.Instance?.RequestFlash(Palette.Bank2Gold, 0.25f, 0.16f);
            FindAnyObjectByType<CameraRigController>()?.TriggerFovPunch(-6f);
            VfxPool.Instance?.EmitRing(p + Vector3.up * 0.12f, Palette.Bank2Gold, 0.8f, radius * 2f, 0.36f);
            VfxPool.Instance?.EmitKillBurst(p + Vector3.up * 0.4f, Palette.Bank0Amber, 26);
            VfxPool.Instance?.SpawnScorchDecal(p);
            VfxPool.Instance?.SpawnPopup(p + Vector3.up * 1.4f, "SLAM!!", Palette.Bank2Gold, 1.35f, 0.65f);

            for (int i = EnemyBase.ActiveEnemies.Count - 1; i >= 0; i--)
            {
                var e = EnemyBase.ActiveEnemies[i];
                if (e == null || !e.IsAlive) continue;
                if (Vector3.Distance(e.transform.position, p) <= radius)
                    e.TakeDamage(5, 2, p, false);
            }
            if (SynergyBuildSystem.Instance != null && SynergyBuildSystem.Instance.MeteorLevel > 0)
                ChaosDirector.Instance?.SpawnMeteorStrike(p + AimDirection * 5.5f, 4.4f * size, 12 + SynergyBuildSystem.Instance.MeteorLevel * 4);
        }

        public static Vector3 ClampInsideOctagon(Vector3 p, float apothem)
        {
            // Regular octagon has 4 pairs of parallel normals at 0, 45, 90, 135 degrees
            float invSqrt2 = 0.70710678f;
            float x = p.x, z = p.z;
            if (Mathf.Abs(x) > apothem) x = Mathf.Sign(x) * apothem;
            if (Mathf.Abs(z) > apothem) z = Mathf.Sign(z) * apothem;
            float d1 = (x + z) * invSqrt2;
            if (Mathf.Abs(d1) > apothem)
            {
                float excess = d1 - Mathf.Sign(d1) * apothem;
                x -= excess * invSqrt2;
                z -= excess * invSqrt2;
            }
            float d2 = (x - z) * invSqrt2;
            if (Mathf.Abs(d2) > apothem)
            {
                float excess = d2 - Mathf.Sign(d2) * apothem;
                x -= excess * invSqrt2;
                z += excess * invSqrt2;
            }
            return new Vector3(x, p.y, z);
        }
    }
}
