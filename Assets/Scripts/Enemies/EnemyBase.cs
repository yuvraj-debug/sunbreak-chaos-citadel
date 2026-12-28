using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RicochetReaper
{
    /// <summary>
    /// Physical combat base with knockback momentum, gong-pillar wall-slam stuns,
    /// spinning launch death tumbles, scorch aftermath decals, and hit-flash overrides!
    /// </summary>
    public abstract class EnemyBase : MonoBehaviour
    {
        public static readonly List<EnemyBase> ActiveEnemies = new();

        [Header("Stats")]
        public string displayName = "ENEMY";
        public int maxHp = 2;
        public int currentHp = 2;
        public int scoreValue = 150;
        public float moveSpeed = 4.2f;
        public bool requiresBankToOneShot = true;
        public bool isElite = false;

        [Header("Visuals")]
        public Renderer[] bodyRenderers;
        public Transform visualRoot;

        public bool IsAlive { get; protected set; } = true;
        public bool IsFrozen => _freezeTimer > 0f;

        protected float _freezeTimer;
        protected float _stunTimer;
        protected Vector3 _knockbackVel;
        protected MaterialPropertyBlock _mpb;
        Coroutine _flashCo;

        static readonly int PropFlashAmount = Shader.PropertyToID("_FlashAmount");
        static readonly int PropFlashColor  = Shader.PropertyToID("_FlashColor");
        static readonly int PropFrozen      = Shader.PropertyToID("_FrozenAmount");

        protected virtual void OnEnable()
        {
            if (!ActiveEnemies.Contains(this))
                ActiveEnemies.Add(this);
        }

        protected virtual void OnDisable()
        {
            ActiveEnemies.Remove(this);
        }

        Transform _hpBarBg, _hpBarFill;

        protected virtual void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            currentHp = maxHp;
            if (bodyRenderers == null || bodyRenderers.Length == 0)
                bodyRenderers = GetComponentsInChildren<Renderer>();
            if (visualRoot == null)
                visualRoot = transform.childCount > 0 ? transform.GetChild(0) : transform;
            CreateWorldHpBar();
        }

        void CreateWorldHpBar()
        {
            if (this is BossAeonWarden) return; // Boss uses dedicated top HP bar!
            var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            bg.name = "HPBar_BG";
            Destroy(bg.GetComponent<Collider>());
            bg.transform.SetParent(transform, false);
            bg.transform.localPosition = new Vector3(0f, 2.25f, 0f);
            bg.transform.localScale = new Vector3(0.95f, 0.11f, 1f);
            var bgMat = new Material(Shader.Find("Sprites/Default"));
            bgMat.color = Palette.WithAlpha(Palette.ObsidianDark, 0.90f);
            bg.GetComponent<MeshRenderer>().sharedMaterial = bgMat;
            _hpBarBg = bg.transform;

            var fill = GameObject.CreatePrimitive(PrimitiveType.Quad);
            fill.name = "HPBar_Fill";
            Destroy(fill.GetComponent<Collider>());
            fill.transform.SetParent(bg.transform, false);
            fill.transform.localPosition = new Vector3(0f, 0f, -0.02f);
            fill.transform.localScale = new Vector3(0.92f, 0.64f, 1f);
            var fMat = new Material(Shader.Find("Sprites/Default"));
            fMat.color = Palette.Hex("#E84735");
            fill.GetComponent<MeshRenderer>().sharedMaterial = fMat;
            _hpBarFill = fill.transform;
        }

        protected virtual void LateUpdate()
        {
            if (_hpBarBg != null && Camera.main != null)
            {
                _hpBarBg.rotation = Camera.main.transform.rotation;
                float pct = Mathf.Clamp01((float)currentHp / Mathf.Max(1, maxHp));
                _hpBarBg.gameObject.SetActive(IsAlive && (currentHp < maxHp || isElite));
                if (_hpBarFill != null)
                {
                    _hpBarFill.localScale = new Vector3(0.92f * pct, 0.62f, 1f);
                    _hpBarFill.localPosition = new Vector3(-0.46f * (1f - pct), 0f, -0.02f);
                }
            }
        }

        protected virtual void Update()
        {
            if (!IsAlive) return;
            var gm = GameManager.Instance;
            if (gm == null || gm.Phase != GamePhase.Playing) return;

            float dt = Time.deltaTime;

            // Physical knockback slide + Gong-Pillar wall-slam CRACK!
            if (_knockbackVel.sqrMagnitude > 0.25f)
            {
                Vector3 step = _knockbackVel * dt;
                if (Physics.Raycast(transform.position + Vector3.up * 0.9f, _knockbackVel.normalized, out RaycastHit hit, step.magnitude + 0.65f, ~0, QueryTriggerInteraction.Ignore)
                    && hit.collider.GetComponentInParent<MirrorSurface>() != null)
                {
                    // WALL SLAM STUN + BONUS DAMAGE!
                    _knockbackVel = Vector3.zero;
                    _stunTimer = Mathf.Max(_stunTimer, 0.9f);
                    currentHp -= 1;
                    GameAudio.Instance?.PlayHit();
                    VfxPool.Instance?.EmitSparks(hit.point, Palette.Bank2Gold, 16, 11f, 0.36f, hit.normal);
                    VfxPool.Instance?.SpawnPopup(hit.point, "SLAM!", Palette.Bank2Gold, 1.05f, 0.6f);
                    hit.collider.GetComponentInParent<MirrorSurface>()?.OnChakramBounce(Palette.Bank2Gold);
                    if (currentHp <= 0) { Die(1, hit.point, false); return; }
                }
                else
                {
                    transform.position += step;
                    ClampToArena();
                    _knockbackVel = Vector3.Lerp(_knockbackVel, Vector3.zero, Mathf.Clamp01(dt * 8.5f));
                }
            }

            if (_freezeTimer > 0f)
            {
                _freezeTimer -= dt;
                SetFrozenVisual(_freezeTimer > 0f ? 1f : 0f);
                return;
            }
            if (_stunTimer > 0f)
            {
                _stunTimer -= dt;
                return;
            }

            TickAI(dt);
        }

        protected abstract void TickAI(float dt);

        public virtual bool BlocksHitFrom(Vector3 sourcePos) => false;

        public virtual void OnShieldDeflect(Vector3 hitPoint)
        {
            GameAudio.Instance?.PlayDeflect();
            GameAudio.Instance?.Announce(AnnouncerLine.ShieldBlocked, 2, 2.6f);
            TimeAndJuiceManager.Instance?.Shake(0.28f, hitPoint - transform.position);
            VfxPool.Instance?.EmitSparks(hitPoint, Palette.Bank2Gold, 18, 12f, 0.36f);
            VfxPool.Instance?.EmitRing(hitPoint, Palette.Bank2Gold, 0.35f, 2.2f, 0.22f);
            VfxPool.Instance?.SpawnPopup(hitPoint, "DEFLECT!", Palette.Bank2Gold, 0.95f, 0.65f);
            PulseFlash(Palette.Bank3Supernova, 0.14f);
        }

        public void ApplyFreeze(float duration)
        {
            _freezeTimer = Mathf.Max(_freezeTimer, duration);
            SetFrozenVisual(1f);
            VfxPool.Instance?.SpawnPopup(transform.position, "CHILL", Palette.FrostIce, 0.9f, 0.6f);
        }

        public virtual bool TakeDamage(int amount, int bankLevel, Vector3 hitPoint, bool isRecall)
        {
            if (!IsAlive) return false;
            if (_freezeTimer > 0f && bankLevel >= 1) amount *= 2;

            // Scale damage by Tome of Chaos & roll Crit (2.5x giant numbers!)
            var sys = SynergyBuildSystem.Instance;
            float dmgMult = sys != null ? sys.DamageMultiplier : 1f;
            bool isCrit = sys != null && Random.value < sys.CritChance;
            amount = Mathf.Max(1, Mathf.RoundToInt(amount * dmgMult * (isCrit ? 2.5f : 1f)));

            currentHp -= amount;
            _stunTimer = Mathf.Max(_stunTimer, bankLevel >= 1 ? 0.20f : 0.30f);

            // Push away from hit point cleanly (pinball knockback into Gong Pillars!)
            Vector3 push = transform.position - hitPoint;
            push.y = 0f;
            if (push.sqrMagnitude < 0.01f && PlayerController.Instance != null)
                push = transform.position - PlayerController.Instance.transform.position;
            push.y = 0f;
            if (push.sqrMagnitude > 0.001f)
                _knockbackVel = push.normalized * (bankLevel >= 1 ? 16f : 11f);

            Color bc = isCrit ? Palette.Hex("#FFE04A") : Palette.BankColor(bankLevel);
            PulseFlash(isCrit ? Palette.Hex("#FFE04A") : (bankLevel >= 1 ? new Color(1.0f, 0.58f, 0.20f) : new Color(0.95f, 0.42f, 0.30f)), 0.13f);

            if (currentHp <= 0)
            {
                Die(bankLevel, hitPoint, isRecall);
                return true;
            }

            GameAudio.Instance?.PlayHit();
            VfxPool.Instance?.EmitSparks(hitPoint, bc, isCrit ? 18 : 10, isCrit ? 13f : 9f, isCrit ? 0.38f : 0.26f);
            VfxPool.Instance?.SpawnPopup(hitPoint, isCrit ? $"{amount}!!" : $"-{amount}", isCrit ? Palette.Hex("#FFE04A") : (bankLevel >= 2 ? Palette.Bank2Gold : Palette.TextLight), isCrit ? 1.25f : 0.85f, 0.55f);
            VfxPool.Instance?.EmitDust(transform.position, Palette.FloorBasalt, 4, 0.65f);
            TimeAndJuiceManager.Instance?.TriggerHitStop(0.028f);
            TimeAndJuiceManager.Instance?.Shake(0.18f);
            return false;
        }

        protected virtual void Die(int bankLevel, Vector3 hitPoint, bool isRecall)
        {
            if (!IsAlive) return;
            IsAlive = false;
            ActiveEnemies.Remove(this);

            Color bc = Palette.BankColor(bankLevel);
            float hs = bankLevel >= 3 ? 0.082f : (bankLevel == 2 ? 0.062f : (isRecall ? 0.052f : 0.036f));
            TimeAndJuiceManager.Instance?.TriggerHitStop(hs);
            TimeAndJuiceManager.Instance?.Shake(Mathf.Min(0.55f, 0.24f + bankLevel * 0.09f));
            if (bankLevel >= 3)
                TimeAndJuiceManager.Instance?.RequestFlash(Palette.Bank3Supernova, 0.22f, 0.14f);

            VfxPool.Instance?.EmitKillBurst(transform.position + Vector3.up * 0.9f, bankLevel >= 1 ? bc : Palette.HeroCrimson, 18 + bankLevel * 6);
            VfxPool.Instance?.SpawnScorchDecal(transform.position);
            string tag = bankLevel >= 3 ? $"SOLAR ×4" :
                         bankLevel == 2 ? $"MOLTEN ×2" :
                         isRecall       ? $"CLEAVE" : $"+{scoreValue}";
            if (bankLevel >= 1 || isRecall)
                VfxPool.Instance?.SpawnPopup(transform.position, tag, bankLevel >= 2 ? Palette.Bank2Gold : Palette.Bank1Cyan, 0.95f + Mathf.Min(bankLevel, 2) * 0.12f, 0.68f);

            GameManager.Instance?.OnEnemyKilled(this, bankLevel, isRecall);
            // Megabonk loot explosion: bouncing XP Sun-Shards + Gold Coins + guaranteed Elite Chest!
            int xpDrop = isElite ? 10 : (this is BossAeonWarden ? 18 : 2 + (bankLevel >= 2 ? 1 : 0));
            int goldDrop = isElite ? 6 : (this is BossAeonWarden ? 12 : (Random.value < 0.55f ? 1 : 0));
            ChaosDirector.Instance?.SpawnLootBurst(transform.position, xpDrop, goldDrop, isElite || this is BossAeonWarden);

            var player = PlayerController.Instance;
            if (player != null && player.currentHearts < player.maxHearts && Random.value < 0.24f)
                SpawnVitalPickup(transform.position);

            // Disable colliders and launch tumbling backward before shattering!
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            Vector3 launchDir = _knockbackVel.sqrMagnitude > 0.1f ? _knockbackVel.normalized : (transform.position - hitPoint).normalized;
            StartCoroutine(DeathTumbleRoutine(launchDir, bc));
        }

        IEnumerator DeathTumbleRoutine(Vector3 dir, Color bc)
        {
            float e = 0f;
            const float dur = 0.24f;
            Vector3 spinAxis = new Vector3(Random.Range(-1f, 1f), 0.5f, Random.Range(-1f, 1f)).normalized;
            Vector3 startScale = transform.localScale;
            while (e < dur)
            {
                float dt = Time.deltaTime;
                transform.position += (dir * 12f + Vector3.up * (1.8f - e * 12f)) * dt;
                transform.Rotate(spinAxis, 680f * dt, Space.World);
                transform.localScale = startScale * Mathf.Lerp(1f, 0.25f, e / dur);
                e += dt;
                yield return null;
            }
            VfxPool.Instance?.EmitSparks(transform.position + Vector3.up * 0.4f, bc, 14, 10f, 0.28f);
            Destroy(gameObject);
        }

        protected void SpawnVitalPickup(Vector3 pos)
        {
            var pf = GameManager.Instance?.vitalCorePrefab;
            if (pf != null)
            {
                var p = Instantiate(pf, new Vector3(pos.x, 0f, pos.z), Quaternion.identity);
                p.name = "VitalCorePickup";
            }
        }

        protected void PulseFlash(Color col, float dur)
        {
            if (_flashCo != null) StopCoroutine(_flashCo);
            _flashCo = StartCoroutine(FlashCo(col, dur));
        }

        IEnumerator FlashCo(Color col, float dur)
        {
            float e = 0f;
            // Warm molten capped flash (max 0.46) so enemies keep sculpted silhouette detail instead of turning flat grey!
            Color hdr = new Color(col.r * 1.45f, col.g * 1.15f, col.b * 0.85f, 1f);
            while (e < dur)
            {
                ApplyFloat(PropFlashAmount, (1f - Ease.OutCubic(e / dur)) * 0.46f, hdr);
                e += Time.unscaledDeltaTime;
                yield return null;
            }
            ApplyFloat(PropFlashAmount, 0f, hdr);
            _flashCo = null;
        }

        void SetFrozenVisual(float amt)
        {
            if (bodyRenderers == null) return;
            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                var r = bodyRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetFloat(PropFrozen, amt);
                r.SetPropertyBlock(_mpb);
            }
        }

        void ApplyFloat(int prop, float val, Color flashCol)
        {
            if (bodyRenderers == null) return;
            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                var r = bodyRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(PropFlashColor, flashCol);
                _mpb.SetFloat(prop, val);
                r.SetPropertyBlock(_mpb);
            }
        }

        protected Vector3 FlatToPlayer()
        {
            if (PlayerController.Instance == null) return Vector3.forward;
            Vector3 d = PlayerController.Instance.transform.position - transform.position;
            d.y = 0f;
            return d;
        }

        protected void FaceDirection(Vector3 dir, float speed, float dt)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) return;
            Quaternion target = Quaternion.LookRotation(dir.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, target, Mathf.Clamp01(speed * dt));
        }

        protected void ClampToArena(float apothem = 27.6f)
        {
            Vector3 p = transform.position;
            Vector2 xz = new Vector2(p.x, p.z);
            if (xz.magnitude > 27.6f)
            {
                xz = xz.normalized * 27.6f;
                p.x = xz.x; p.z = xz.y;
            }
            p.y = ArenaHeightSampler.SampleFloorHeight(p);
            transform.position = p;
        }
    }
}
