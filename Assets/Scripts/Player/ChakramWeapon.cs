using System.Collections.Generic;
using UnityEngine;

namespace RicochetReaper
{
    public enum ChakramState { InHand, Flying, Returning }

    /// <summary>
    /// THE SIGNATURE MECHANIC: Solar-Edge Ricochet Chakram!
    /// - Swept SphereCast physics (zero tunneling!)
    /// - Every bounce off Mirror Pillars, Arena Walls, Deflectors, or Enemy Armor multiplies damage
    ///   and shifts color: Amber (0) → Cyan (1) → Gold (2) → Supernova (3+)!
    /// - Snap-Recall yanks it straight back through EVERY enemy along the glowing tether line!
    /// - Perfect Catch window pre-banks the next throw + resets Dash + grants Overdrive!
    /// - Supports Twin Eclipse echoing blade, Magnetic Seeker curve, Prism Split shards,
    ///   Cryo Tether freeze, and Storm Chain lightning tether!
    /// </summary>
    public class ChakramWeapon : MonoBehaviour
    {
        [Header("References")]
        public PlayerController owner;
        public Transform outerBlade;
        public Transform innerGyro;
        public TrailRenderer trail;
        public LineRenderer tetherLine;
        public Renderer[] glowRenderers;
        public Light bladeLight;

        [Header("Tunables")]
        public float baseSpeed = 31f;
        public float recallSpeed = 52f;
        public float discRadius = 0.56f;
        public float maxFlightTime = 2.6f;
        public int baseMaxBounces = 4;
        public float catchMinDist = 0.9f;
        public float catchMaxDist = 3.2f;
        public LayerMask bounceMask;

        public ChakramState State { get; private set; } = ChakramState.InHand;
        public int BankCount { get; private set; }
        public int RecallKillChain { get; private set; }
        public bool CanPerfectCatch
        {
            get
            {
                if (State != ChakramState.Returning || owner == null) return false;
                float bonus = GameManager.Instance != null && GameManager.Instance.HasBoon(BoonId.OverclockCatch) ? 1.35f : 0f;
                float d = FlatDist(transform.position, owner.transform.position);
                return d <= (catchMaxDist + bonus) && d >= 0.45f;
            }
        }

        public int MaxBounces => baseMaxBounces + (GameManager.Instance != null && GameManager.Instance.HasBoon(BoonId.MirrorWalls) ? 2 : 0);

        Vector3 _dir = Vector3.forward;
        float _flightTimer;
        float _stormTickTimer;
        int _preBankedCharges;
        bool _previewingTether;
        bool _splitDone;
        readonly HashSet<EnemyBase> _hitDuringPass = new();
        readonly List<ShadowShard> _shadowShards = new();

        MaterialPropertyBlock _mpb;
        static readonly int PropEmission = Shader.PropertyToID("_EmissionColor");
        static readonly int PropBase     = Shader.PropertyToID("_BaseColor");

        class ShadowShard
        {
            public GameObject go;
            public Vector3 pos;
            public Vector3 dir;
            public int bouncesLeft;
            public int bank;
            public float life;
            public float speed;
            public HashSet<EnemyBase> hitIds = new();
        }

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            if (owner == null) owner = FindFirstObjectByType<PlayerController>();
            if (bounceMask == 0) bounceMask = ~0;
        }

        public int GetNextThrowBankBonus() => _preBankedCharges;

        public void ResetToHand()
        {
            State = ChakramState.InHand;
            BankCount = 0;
            RecallKillChain = 0;
            _preBankedCharges = 0;
            _flightTimer = 0f;
            _previewingTether = false;
            _hitDuringPass.Clear();
            ClearShards();
            if (trail != null) trail.Clear();
            if (tetherLine != null) tetherLine.enabled = false;
            SnapToHandSocket();
            ApplyBankVisuals(0);
        }

        void ClearShards()
        {
            for (int i = 0; i < _shadowShards.Count; i++)
                if (_shadowShards[i].go != null) Destroy(_shadowShards[i].go);
            _shadowShards.Clear();
        }

        void SnapToHandSocket()
        {
            if (owner == null) return;
            Transform sock = owner.handSocket != null ? owner.handSocket : owner.transform;
            transform.position = sock.position + (owner.handSocket != null ? Vector3.zero : owner.transform.right * 0.52f + Vector3.up * 1.15f + owner.transform.forward * 0.35f);
            transform.rotation = Quaternion.Euler(0f, owner.transform.eulerAngles.y, 12f);
        }

        public void Throw(Vector3 direction)
        {
            if (State != ChakramState.InHand || owner == null) return;
            _dir = new Vector3(direction.x, 0f, direction.z).normalized;
            if (_dir.sqrMagnitude < 0.01f) _dir = owner.transform.forward;

            var sys = SynergyBuildSystem.Instance;
            float size = sys != null ? sys.SizeMultiplier : 1f;
            transform.localScale = Vector3.one * size;
            transform.position = owner.transform.position + Vector3.up * 1.1f + _dir * 0.9f;
            State = ChakramState.Flying;
            BankCount = _preBankedCharges;
            _preBankedCharges = 0;
            _flightTimer = 0f;
            _splitDone = false;
            RecallKillChain = 0;
            _hitDuringPass.Clear();
            if (trail != null) trail.Clear();

            ApplyBankVisuals(BankCount);
            GameAudio.Instance?.PlayThrow();
            VfxPool.Instance?.EmitRing(transform.position, Palette.BankColor(BankCount), 0.35f, 1.8f * size, 0.2f);
            VfxPool.Instance?.EmitSparks(transform.position, Palette.BankColor(BankCount), 10, 8f, 0.3f, _dir);

            // Megabonk multi-disc volley + Echo Shards!
            int extraVolley = sys != null ? sys.ExtraVolleyDiscs : 0;
            int echoShards  = sys != null ? sys.EchoShardLevel : 0;
            bool twinLegacy = GameManager.Instance != null && GameManager.Instance.HasBoon(BoonId.TwinDisc);
            int totalExtra = extraVolley + echoShards + (twinLegacy ? 1 : 0);
            for (int k = 0; k < totalExtra; k++)
            {
                float sign = (k % 2 == 0) ? 1f : -1f;
                float angle = sign * (10f + (k / 2) * 11f);
                SpawnShadowShard(transform.position, Quaternion.Euler(0f, angle, 0f) * _dir, Mathf.Max(1, BankCount), 3 + extraVolley / 2, 31f * (sys?.HasteMultiplier ?? 1f));
            }
        }

        public void TriggerSnapRecall()
        {
            if (State != ChakramState.Flying || owner == null) return;
            State = ChakramState.Returning;
            RecallKillChain = 0;
            _hitDuringPass.Clear(); // Fresh cleave pass: hit EVERY enemy on the return tether!
            if (BankCount < 1)
                BankCount = 1; // Recall-slice counts as at least Ember heat!
            ApplyBankVisuals(BankCount);
            GameAudio.Instance?.PlayRecallSnap();
            GameAudio.Instance?.Announce(AnnouncerLine.SnapRecall, 2, 2.2f);
            TimeAndJuiceManager.Instance?.Shake(0.32f, owner.transform.position - transform.position);
            VfxPool.Instance?.EmitRing(transform.position, Palette.BankColor(BankCount), 0.45f, 2.8f, 0.25f);
            VfxPool.Instance?.EmitSparks(transform.position, Palette.BankColor(BankCount), 18, 13f, 0.38f);
        }

        public void ExecutePerfectCatch()
        {
            if (owner == null) return;
            bool overclock = GameManager.Instance != null && GameManager.Instance.HasBoon(BoonId.OverclockCatch);
            _preBankedCharges = overclock ? 2 : 1;

            FinishCatch(true);
            owner.ResetDashCooldown();
            owner.AddOverdrive(18f);
            owner.PulseCatchFlash(Palette.Bank2Gold);
            owner.motionRig?.TriggerCatchPop();

            GameAudio.Instance?.PlayPerfectCatch();
            GameAudio.Instance?.Announce(AnnouncerLine.PerfectCatch, 3, 1.0f);
            TimeAndJuiceManager.Instance?.TriggerHitStop(0.042f);
            TimeAndJuiceManager.Instance?.Shake(0.32f);
            TimeAndJuiceManager.Instance?.RequestFlash(Palette.Bank3Supernova, 0.30f, 0.14f);
            VfxPool.Instance?.EmitRing(owner.transform.position + Vector3.up * 0.2f, Palette.Bank2Gold, 0.5f, 4.5f, 0.32f);
            VfxPool.Instance?.EmitSparks(owner.transform.position + Vector3.up * 1.1f, Palette.Bank3Supernova, 24, 12f, 0.38f);
            VfxPool.Instance?.SpawnPopup(owner.transform.position, overclock ? "PERFECT! BANK+2" : "PERFECT CATCH!", Palette.Bank2Gold, 1.25f, 0.85f);
            GameManager.Instance?.AddStyleScore(220, "PERFECT CATCH");
        }

        void FinishCatch(bool perfect)
        {
            State = ChakramState.InHand;
            BankCount = _preBankedCharges;
            _previewingTether = false;
            owner?.UpdateCatchRingVisual(false, 0f);
            if (tetherLine != null) tetherLine.enabled = false;
            if (trail != null) trail.Clear();
            SnapToHandSocket();
            ApplyBankVisuals(BankCount);
            if (!perfect)
                GameAudio.Instance?.PlayCatchNormal();
        }

        public void UpdateTetherAimPreview(bool active) => _previewingTether = active;

        void Update()
        {
            // Spin visuals super fast in flight!
            float spinSpeed = State == ChakramState.InHand ? 190f : (State == ChakramState.Returning ? 1850f : 1250f + BankCount * 220f);
            float dtVisual = Time.unscaledDeltaTime;
            if (outerBlade != null) outerBlade.Rotate(Vector3.up, spinSpeed * dtVisual, Space.Self);
            if (innerGyro != null) innerGyro.Rotate(Vector3.up, -spinSpeed * 1.4f * dtVisual, Space.Self);

            if (owner == null || GameManager.Instance == null || GameManager.Instance.Phase != GamePhase.Playing)
            {
                if (State == ChakramState.InHand) SnapToHandSocket();
                return;
            }

            float dt = Time.deltaTime;
            UpdateShadowShards(dt);

            if (State == ChakramState.InHand)
            {
                SnapToHandSocket();
                owner.UpdateCatchRingVisual(false, 0f);
                if (tetherLine != null) tetherLine.enabled = false;
                return;
            }

            // Storm Chain lightning tether zaps enemies crossing between hero and disc!
            if (GameManager.Instance.HasBoon(BoonId.LightningTether))
            {
                _stormTickTimer -= dt;
                if (_stormTickTimer <= 0f)
                {
                    _stormTickTimer = 0.24f;
                    ApplyLightningTether();
                }
            }

            if (State == ChakramState.Flying)
            {
                _flightTimer += dt;
                float haste = SynergyBuildSystem.Instance != null ? SynergyBuildSystem.Instance.HasteMultiplier : 1f;
                float speedBoost = (GameManager.Instance.HasBoon(BoonId.MirrorWalls) ? 1.28f : 1f) * (owner.IsOverdriveActive ? 1.22f : 1f) * haste;
                float moveDist = (baseSpeed * speedBoost + BankCount * 2.5f) * dt;
                MoveWithBounces(moveDist);

                if (_flightTimer >= maxFlightTime)
                    TriggerSnapRecall();

                UpdateTetherLine(_previewingTether);
                owner.UpdateCatchRingVisual(false, 0f);
            }
            else if (State == ChakramState.Returning)
            {
                Vector3 toOwner = (owner.transform.position + Vector3.up * 1.05f) - transform.position;
                toOwner.y = 0f;
                float dist = toOwner.magnitude;
                if (dist <= catchMinDist)
                {
                    FinishCatch(false);
                    return;
                }

                // Vortex Black-Hole Tether pulls nearby hordes inward into a dense cleave pile!
                int vortexLvl = SynergyBuildSystem.Instance != null ? SynergyBuildSystem.Instance.VortexLevel : 0;
                if (vortexLvl > 0)
                {
                    float pullR = 5.5f + vortexLvl * 1.6f;
                    for (int vi = 0; vi < EnemyBase.ActiveEnemies.Count; vi++)
                    {
                        var e = EnemyBase.ActiveEnemies[vi];
                        if (e == null || !e.IsAlive) continue;
                        Vector3 diff = transform.position - e.transform.position; diff.y = 0f;
                        if (diff.magnitude < pullR && diff.magnitude > 0.6f)
                            e.transform.position += diff.normalized * (9.5f * dt);
                    }
                }

                _dir = toOwner.normalized;
                float step = Mathf.Min(dist, recallSpeed * (SynergyBuildSystem.Instance?.HasteMultiplier ?? 1f) * (owner.IsOverdriveActive ? 1.25f : 1f) * dt);
                CheckEnemySweep(transform.position, _dir, step, true);
                transform.position += _dir * step;
                float floorY = ArenaHeightSampler.SampleFloorHeight(transform.position);
                transform.position = new Vector3(transform.position.x, Mathf.Max(floorY + 1.05f, owner.transform.position.y + 1.05f), transform.position.z);

                UpdateTetherLine(true);

                float bonus = GameManager.Instance.HasBoon(BoonId.OverclockCatch) ? 1.35f : 0f;
                float maxWin = catchMaxDist + bonus;
                bool inWin = dist <= maxWin;
                owner.UpdateCatchRingVisual(inWin, inWin ? Mathf.Clamp01(dist / maxWin) : 0f);
            }
        }

        void UpdateTetherLine(bool highlight)
        {
            if (tetherLine == null || owner == null) return;
            bool storm = GameManager.Instance != null && GameManager.Instance.HasBoon(BoonId.LightningTether);
            bool show = highlight || storm || State == ChakramState.Returning;
            tetherLine.enabled = show;
            if (!show) return;

            Vector3 start = owner.transform.position + Vector3.up * 1.05f;
            Vector3 end = transform.position;
            tetherLine.positionCount = 2;
            tetherLine.SetPosition(0, start);
            tetherLine.SetPosition(1, end);
            Color c = highlight ? Palette.HeroCrimson : (storm ? Palette.Bank2Gold : Palette.BankColor(Mathf.Max(1, BankCount)));
            if (State == ChakramState.Returning && BankCount <= 1) c = Palette.Hex("#E6642E");
            tetherLine.startColor = Palette.WithAlpha(c, highlight ? 0.98f : 0.90f);
            tetherLine.endColor = Palette.WithAlpha(Palette.Bank2Gold, 1f);
            tetherLine.startWidth = highlight ? 0.30f : 0.22f;
            tetherLine.endWidth = highlight ? 0.16f : 0.12f;
        }

        void ApplyLightningTether()
        {
            Vector3 a = owner.transform.position; a.y = 1.05f;
            Vector3 b = transform.position; b.y = 1.05f;
            Vector3 ab = b - a;
            float len = ab.magnitude;
            if (len < 1f) return;
            var hits = Physics.SphereCastAll(a, 0.75f, ab.normalized, len);
            foreach (var h in hits)
            {
                var enemy = h.collider.GetComponentInParent<EnemyBase>();
                if (enemy != null && enemy.IsAlive)
                {
                    enemy.TakeDamage(1, Mathf.Max(1, BankCount), h.point, false);
                    VfxPool.Instance?.EmitSparks(enemy.transform.position + Vector3.up, Palette.Bank1Cyan, 5, 7f, 0.26f);
                }
            }
        }

        void MoveWithBounces(float remainingDist)
        {
            int safety = 0;
            while (remainingDist > 0.01f && safety++ < 5)
            {
                Vector3 origin = transform.position;
                origin.y = 1.05f;

                // Check enemy intersections first along this segment
                CheckEnemySweep(origin, _dir, remainingDist, false);

                // Check environment bounce geometry (Mirror pillars, Arena walls, Deflectors)
                RaycastHit bestHit = default;
                bool hitWall = false;
                float bestDist = remainingDist;
                var hits = Physics.SphereCastAll(origin, discRadius * 0.65f, _dir, remainingDist, bounceMask, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < hits.Length; i++)
                {
                    var h = hits[i];
                    if (h.distance < 0.02f) continue;
                    var ms = h.collider.GetComponentInParent<MirrorSurface>();
                    if (ms == null) continue;
                    if (h.distance < bestDist)
                    {
                        bestDist = h.distance;
                        bestHit = h;
                        hitWall = true;
                    }
                }

                if (hitWall)
                {
                    transform.position = origin + _dir * Mathf.Max(0.01f, bestDist - 0.04f);
                    remainingDist -= bestDist;

                    Vector3 n = bestHit.normal; n.y = 0f;
                    if (n.sqrMagnitude < 0.001f) n = -_dir;
                    n.Normalize();

                    RegisterBounce(bestHit.point, n, bestHit.collider.GetComponentInParent<MirrorSurface>(), false);

                    if (BankCount > MaxBounces)
                    {
                        TriggerSnapRecall();
                        return;
                    }
                }
                else
                {
                    Vector3 next = origin + _dir * remainingDist;
                    if (new Vector2(next.x, next.z).magnitude > 27.6f)
                    {
                        Vector3 wallNorm = new Vector3(-next.x, 0f, -next.z).normalized;
                        Vector2 cl = new Vector2(next.x, next.z).normalized * 27.5f;
                        RegisterBounce(new Vector3(cl.x, origin.y, cl.y), wallNorm, null, false);
                        if (BankCount > MaxBounces) { TriggerSnapRecall(); return; }
                    }
                    else
                    {
                        float floorY = ArenaHeightSampler.SampleFloorHeight(next);
                        transform.position = new Vector3(next.x, Mathf.Max(floorY + 1.05f, origin.y), next.z);
                    }
                    remainingDist = 0f;
                }
            }
        }

        void RegisterBounce(Vector3 point, Vector3 normal, MirrorSurface surface, bool fromEnemy)
        {
            _dir = Vector3.Reflect(_dir, normal);
            _dir.y = 0f;
            if (_dir.sqrMagnitude < 0.001f) _dir = -normal;
            _dir.Normalize();

            // Magnetic Seeker Boon: gently curve bounced disc toward nearest alive enemy within 28°!
            if (GameManager.Instance != null && GameManager.Instance.HasBoon(BoonId.MagneticPillars))
                ApplySeekerMagnetism();

            BankCount++;
            _hitDuringPass.Clear(); // Fresh damage eligibility after bouncing!
            ApplyBankVisuals(BankCount);
            surface?.OnChakramBounce(Palette.BankColor(BankCount));

            Color bc = Palette.BankColor(BankCount);
            GameAudio.Instance?.PlayBankSound(BankCount);
            VfxPool.Instance?.EmitSparks(point, bc, 14 + BankCount * 3, 10f + BankCount * 1.5f, 0.34f, normal);
            VfxPool.Instance?.EmitRing(point, bc, 0.35f, 2.1f + BankCount * 0.45f, 0.24f);

            if (!fromEnemy)
            {
                if (BankCount == 1)
                    GameAudio.Instance?.Announce(AnnouncerLine.BankShot, 1, 2.6f);
                else if (BankCount == 2)
                {
                    GameAudio.Instance?.Announce(AnnouncerLine.DoubleBank, 2, 1.6f);
                    VfxPool.Instance?.SpawnPopup(point, "2X BANK!", Palette.Bank2Gold, 1.05f, 0.65f);
                }
                else if (BankCount == 3)
                {
                    GameAudio.Instance?.Announce(AnnouncerLine.TripleBank, 3, 1.2f);
                    VfxPool.Instance?.SpawnPopup(point, "4X TRIPLE!", Palette.Bank2Gold, 1.25f, 0.78f);
                }
                else if (BankCount >= 4)
                {
                    GameAudio.Instance?.Announce(AnnouncerLine.ApexRicochet, 4, 1.0f);
                    VfxPool.Instance?.SpawnPopup(point, "APEX 8X!!", Palette.Bank3Supernova, 1.45f, 0.85f);
                    TimeAndJuiceManager.Instance?.RequestFlash(Palette.Bank3Supernova, 0.22f, 0.12f);
                }
            }

            TimeAndJuiceManager.Instance?.Shake(Mathf.Min(0.45f, 0.14f + BankCount * 0.08f), normal);
            owner?.AddOverdrive(5f + BankCount * 2f);
        }

        void ApplySeekerMagnetism()
        {
            EnemyBase best = null;
            float bestDot = Mathf.Cos(32f * Mathf.Deg2Rad);
            float bestDist = 18f;
            var enemies = EnemyBase.ActiveEnemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (e == null || !e.IsAlive) continue;
                Vector3 to = e.transform.position - transform.position;
                to.y = 0f;
                float d = to.magnitude;
                if (d < 0.8f || d > bestDist) continue;
                float dot = Vector3.Dot(_dir, to / d);
                if (dot > bestDot)
                {
                    bestDot = dot;
                    bestDist = d;
                    best = e;
                }
            }
            if (best != null)
            {
                Vector3 to = best.transform.position - transform.position; to.y = 0f;
                _dir = Vector3.Slerp(_dir, to.normalized, 0.82f).normalized;
            }
        }

        void CheckEnemySweep(Vector3 origin, Vector3 dir, float dist, bool isRecall)
        {
            var hits = Physics.SphereCastAll(origin, discRadius * (isRecall ? 1.42f : 1.08f), dir, dist, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                var bossShield = h.collider.GetComponent<BossShieldPlate>();
                if (bossShield != null && bossShield.IsActive)
                {
                    if (!isRecall)
                    {
                        bool shattered = bossShield.TakeChakramHit(BankCount, h.point);
                        if (!shattered)
                        {
                            RegisterBounce(h.point, h.normal.sqrMagnitude > 0.01f ? h.normal : -_dir, null, true);
                            return;
                        }
                    }
                    continue;
                }

                var enemy = h.collider.GetComponentInParent<EnemyBase>();
                if (enemy == null || !enemy.IsAlive) continue;
                if (_hitDuringPass.Contains(enemy)) continue;
                _hitDuringPass.Add(enemy);

                // Check Aegis frontal shield block!
                if (enemy.BlocksHitFrom(origin))
                {
                    enemy.OnShieldDeflect(h.point);
                    if (!isRecall)
                        RegisterBounce(h.point, -_dir, null, true);
                    return;
                }

                int mult = BankCount <= 0 ? 1 : (BankCount == 1 ? 2 : (BankCount == 2 ? 4 : 8));
                int dmg = mult * (owner != null && owner.IsOverdriveActive ? 2 : 1);
                bool isCryo = isRecall && GameManager.Instance != null && GameManager.Instance.HasBoon(BoonId.FrostRecall);
                if (isCryo) enemy.ApplyFreeze(2.4f);

                bool killed = enemy.TakeDamage(dmg, BankCount, h.point, isRecall);

                // Arc Chain-Lightning synergy!
                var sys = SynergyBuildSystem.Instance;
                if (sys != null && sys.ChainBounces > 0 && BankCount >= 1)
                    FireChainLightning(enemy, sys.ChainBounces, Mathf.Max(2, dmg / 2));

                if (killed)
                {
                    RecallKillChain++;
                    if (isRecall && RecallKillChain >= 2)
                    {
                        GameAudio.Instance?.Announce(AnnouncerLine.MultiReap, 3, 1.2f);
                        VfxPool.Instance?.SpawnPopup(enemy.transform.position + Vector3.up * 0.6f, $"REAP x{RecallKillChain}!", Palette.Bank2Gold, 1.3f);
                    }
                    if (sys != null && sys.MeteorLevel > 0 && BankCount >= 2)
                        ChaosDirector.Instance?.SpawnMeteorStrike(enemy.transform.position, 3.8f * sys.SizeMultiplier, 10 + sys.MeteorLevel * 4);
                }

                // Prism Split Boon: Bank 2+ splits 3 piercing shards once per throw!
                if (!_splitDone && BankCount >= 2 && GameManager.Instance != null && GameManager.Instance.HasBoon(BoonId.PrismSplit))
                {
                    _splitDone = true;
                    SpawnShadowShard(h.point, Quaternion.Euler(0f, 38f, 0f) * _dir, BankCount, 2, 34f);
                    SpawnShadowShard(h.point, Quaternion.Euler(0f, -38f, 0f) * _dir, BankCount, 2, 34f);
                    SpawnShadowShard(h.point, -_dir, BankCount, 2, 34f);
                }

                // Pinball bounce off living enemy on direct (0-bank) hits so direct shots still feel AWESOME!
                if (!isRecall && !killed && BankCount == 0)
                {
                    Vector3 n = (origin - enemy.transform.position); n.y = 0f;
                    RegisterBounce(h.point, n.sqrMagnitude > 0.01f ? n.normalized : -_dir, null, true);
                    return;
                }
            }
        }

        void FireChainLightning(EnemyBase originEnemy, int bounces, int dmg)
        {
            GameAudio.Instance?.PlayChainLightning();
            var visited = new HashSet<EnemyBase> { originEnemy };
            EnemyBase cur = originEnemy;
            for (int b = 0; b < bounces; b++)
            {
                EnemyBase best = null;
                float bestD = 9.5f;
                for (int i = 0; i < EnemyBase.ActiveEnemies.Count; i++)
                {
                    var cand = EnemyBase.ActiveEnemies[i];
                    if (cand == null || !cand.IsAlive || visited.Contains(cand)) continue;
                    float d = Vector3.Distance(cur.transform.position, cand.transform.position);
                    if (d < bestD) { bestD = d; best = cand; }
                }
                if (best == null) break;
                visited.Add(best);
                VfxPool.Instance?.EmitSparks(best.transform.position + Vector3.up * 1.1f, Palette.Hex("#3CE6FF"), 8, 9f, 0.25f);
                VfxPool.Instance?.EmitRing(best.transform.position + Vector3.up * 0.9f, Palette.Hex("#3CE6FF"), 0.25f, 1.7f, 0.18f);
                best.TakeDamage(dmg, 2, cur.transform.position, false);
                cur = best;
            }
        }

        void SpawnShadowShard(Vector3 pos, Vector3 dir, int bank, int bounces, float speed)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "ShadowShard";
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            float sz = SynergyBuildSystem.Instance != null ? SynergyBuildSystem.Instance.SizeMultiplier : 1f;
            go.transform.position = new Vector3(pos.x, pos.y, pos.z);
            go.transform.localScale = new Vector3(0.46f, 0.16f, 0.92f) * sz;
            go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 45f, 0f);
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null && outerBlade != null)
            {
                var bladeMr = outerBlade.GetComponentInChildren<MeshRenderer>();
                if (bladeMr != null) mr.sharedMaterial = bladeMr.sharedMaterial;
            }
            _shadowShards.Add(new ShadowShard
            {
                go = go,
                pos = new Vector3(pos.x, 1.05f, pos.z),
                dir = dir.normalized,
                bank = Mathf.Max(1, bank),
                bouncesLeft = bounces,
                life = 1.4f,
                speed = speed
            });
        }

        void UpdateShadowShards(float dt)
        {
            for (int i = _shadowShards.Count - 1; i >= 0; i--)
            {
                var s = _shadowShards[i];
                s.life -= dt;
                float step = s.speed * dt;
                if (s.life <= 0f || s.go == null)
                {
                    if (s.go != null) Destroy(s.go);
                    _shadowShards.RemoveAt(i);
                    continue;
                }

                // Bounce off walls
                if (Physics.Raycast(s.pos, s.dir, out RaycastHit wallHit, step + 0.35f, bounceMask, QueryTriggerInteraction.Ignore)
                    && wallHit.collider.GetComponentInParent<MirrorSurface>() != null)
                {
                    s.dir = Vector3.Reflect(s.dir, new Vector3(wallHit.normal.x, 0f, wallHit.normal.z).normalized);
                    s.bank++;
                    s.bouncesLeft--;
                    s.hitIds.Clear();
                    VfxPool.Instance?.EmitSparks(wallHit.point, Palette.BankColor(s.bank), 6, 8f, 0.25f);
                    if (s.bouncesLeft < 0) s.life = 0f;
                }

                var hits = Physics.SphereCastAll(s.pos, 0.52f, s.dir, step, ~0, QueryTriggerInteraction.Collide);
                for (int h = 0; h < hits.Length; h++)
                {
                    var e = hits[h].collider.GetComponentInParent<EnemyBase>();
                    if (e != null && e.IsAlive && !s.hitIds.Contains(e))
                    {
                        s.hitIds.Add(e);
                        e.TakeDamage(Mathf.Max(2, s.bank * 2), s.bank, hits[h].point, false);
                    }
                }

                s.pos += s.dir * step;
                s.go.transform.position = s.pos;
                s.go.transform.Rotate(Vector3.up, 900f * dt, Space.World);
            }
        }

        void ApplyBankVisuals(int bank)
        {
            Color col = Palette.BankColor(bank, false);
            Color hdr = Palette.BankColor(bank, true);

            if (trail != null)
            {
                Color head = bank <= 0 ? Palette.ObsidianDark : col;
                Color tail = bank <= 0 ? Palette.Bank1Cyan : Palette.BankColor(Mathf.Max(0, bank - 1));
                trail.startColor = Palette.WithAlpha(head, 0.94f);
                trail.endColor = Palette.WithAlpha(tail, 0f);
                trail.startWidth = 0.44f + Mathf.Min(bank, 3) * 0.10f;
            }
            if (bladeLight != null)
            {
                bladeLight.color = col;
                bladeLight.intensity = 2.4f + bank * 1.4f;
            }
            if (glowRenderers != null)
            {
                for (int i = 0; i < glowRenderers.Length; i++)
                {
                    var r = glowRenderers[i];
                    if (r == null) continue;
                    r.GetPropertyBlock(_mpb);
                    _mpb.SetColor(PropEmission, hdr);
                    _mpb.SetColor(PropBase, col);
                    r.SetPropertyBlock(_mpb);
                }
            }
        }

        static float FlatDist(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
