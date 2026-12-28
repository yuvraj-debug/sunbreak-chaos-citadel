using System.Collections;
using UnityEngine;

namespace RicochetReaper
{
    /// <summary>
    /// Megabonk-inspired Continuous Escalating Chaos Director!
    /// Eliminates repetitive 4-enemy wave pauses:
    /// - Continuous live difficulty meter: CALM -> HEATING -> FRANTIC -> INSANE -> APOCALYPSE -> SUNBROKEN!
    /// - Rotating dynamic chaos events every ~28s (SWARM SURGE, ELITE CHAMPION, METEOR SHOWER, BOSS TITAN)
    /// - Drops bouncing XP Sun-Shards, Gold Coins, and Treasure Chests!
    /// </summary>
    public class ChaosDirector : MonoBehaviour
    {
        public static ChaosDirector Instance { get; private set; }

        public GameObject xpShardPrefab;
        public GameObject chestPrefab;

        public float DifficultyFactor { get; private set; } = 1.0f;
        public float ChaosBonus { get; private set; } = 0f;
        public int MaxLiveEnemies = 26;

        float _spawnTimer;
        float _eventTimer = 24f;
        float _bossTimer = 78f;
        int _bossCount;
        int _eventCycle;

        static readonly Vector3[] GatePositions =
        {
            new Vector3( 0f,  0f,  15.5f),
            new Vector3( 15.5f, 0f, 0f),
            new Vector3(-15.5f, 0f, 0f),
            new Vector3( 0f,  0f, -15.5f),
            new Vector3( 21f, 3.2f,  10f),
            new Vector3(-21f, 3.2f,  10f),
            new Vector3( 21f, 3.2f, -10f),
            new Vector3(-21f, 3.2f, -10f),
        };

        public string DifficultyTierName
        {
            get
            {
                if (DifficultyFactor >= 4.2f) return "SUNBROKEN";
                if (DifficultyFactor >= 3.2f) return "APOCALYPSE";
                if (DifficultyFactor >= 2.4f) return "INSANE";
                if (DifficultyFactor >= 1.75f) return "FRANTIC";
                if (DifficultyFactor >= 1.25f) return "HEATING UP";
                return "AWAKENING";
            }
        }

        public Color DifficultyColor
        {
            get
            {
                if (DifficultyFactor >= 3.2f) return Palette.HeroCrimson;
                if (DifficultyFactor >= 2.4f) return Palette.Hex("#E86A2E");
                if (DifficultyFactor >= 1.75f) return Palette.Bank2Gold;
                return Palette.Hex("#6DC89A");
            }
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        public void ResetDirector()
        {
            DifficultyFactor = 1.0f;
            ChaosBonus = 0f;
            _spawnTimer = 0.6f;
            _eventTimer = 22f;
            _bossTimer = 68f;
            _bossCount = 0;
            _eventCycle = 0;
            ClearPickupsAndChests();
            // Spawn an explosive opening pack within 1 second so player feels instant momentum!
            TriggerSwarmEvent("CITADEL AWAKENS", 7);
        }

        public void AddChaosAltarStack(float delta) => ChaosBonus += delta;

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Phase != GamePhase.Playing) return;

            float dt = Time.deltaTime;
            float sysChaos = SynergyBuildSystem.Instance != null ? SynergyBuildSystem.Instance.ChaosDifficultyAdd : 0f;
            DifficultyFactor = 1.0f + (gm.RunTimeSeconds / 42f) + ChaosBonus + sysChaos;

            // Continuous adaptive spawn trickle (fast early, crazy late!)
            _spawnTimer -= dt;
            if (_spawnTimer <= 0f)
            {
                float interval = Mathf.Clamp(2.4f / Mathf.Sqrt(DifficultyFactor), 0.55f, 2.2f);
                _spawnTimer = interval;
                int batch = Mathf.Clamp(Mathf.RoundToInt(2f + DifficultyFactor * 1.15f), 2, 7);
                if (EnemyBase.ActiveEnemies.Count < MaxLiveEnemies)
                    SpawnMixedPack(batch, false);
            }

            // Rotating Dynamic Chaos Events (keeps runs unpredictable!)
            _eventTimer -= dt;
            if (_eventTimer <= 0f)
            {
                _eventTimer = Mathf.Clamp(30f - DifficultyFactor * 1.5f, 18f, 30f);
                _eventCycle = (_eventCycle + 1) % 3;
                if (_eventCycle == 0) TriggerSwarmEvent("SWARM SURGE!", Mathf.RoundToInt(12 + DifficultyFactor * 3f));
                else if (_eventCycle == 1) TriggerEliteChampion();
                else StartCoroutine(SolarMeteorEvent(10));
            }

            // Colossal Aeon Sun-Warden arrives on escalation timer!
            _bossTimer -= dt;
            if (_bossTimer <= 0f && (gm.ActiveBoss == null || !gm.ActiveBoss.IsAlive))
            {
                _bossCount++;
                _bossTimer = 92f;
                gm.SpawnBossFromDirector(_bossCount);
            }
        }

        public void SpawnMixedPack(int count, bool elite)
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            for (int i = 0; i < count; i++)
            {
                if (EnemyBase.ActiveEnemies.Count >= MaxLiveEnemies + 12) break;
                Vector3 g = GatePositions[Random.Range(0, GatePositions.Length)];
                Vector3 jitter = new Vector3(Random.Range(-2.2f, 2.2f), 0f, Random.Range(-2.2f, 2.2f));
                Vector3 pos = g + jitter;
                pos.y = ArenaHeightSampler.SampleFloorHeight(pos);

                float r = Random.value;
                GameObject pf = (r < 0.62f || DifficultyFactor < 1.2f) ? gm.stalkerPrefab
                              : (r < 0.85f ? gm.aegisPrefab : gm.prismPrefab);
                if (pf == null) continue;
                var go = Instantiate(pf, pos, Quaternion.identity, gm.enemyContainer);
                var eb = go.GetComponent<EnemyBase>();
                if (eb != null)
                {
                    float hpScale = 1f + (DifficultyFactor - 1f) * 0.45f;
                    eb.maxHp = Mathf.Max(2, Mathf.RoundToInt(eb.maxHp * hpScale));
                    eb.currentHp = eb.maxHp;
                    if (elite && i == 0)
                    {
                        eb.isElite = true;
                        eb.maxHp *= 4;
                        eb.currentHp = eb.maxHp;
                        eb.scoreValue *= 6;
                        eb.transform.localScale = Vector3.one * 1.65f;
                        eb.displayName = "ELITE " + eb.displayName;
                    }
                }
            }
        }

        public void TriggerSwarmEvent(string banner, int count)
        {
            SpawnMixedPack(count, false);
            if (banner.Length > 0 && banner != "CITADEL AWAKENS")
            {
                GameManager.Instance?.ShowBannerExternal(banner, Palette.Bank2Gold);
                GameAudio.Instance?.PlayBossAlarm();
            }
        }

        void TriggerEliteChampion()
        {
            SpawnMixedPack(3, true);
            GameManager.Instance?.ShowBannerExternal("ELITE CHAMPION!", Palette.HeroCrimson);
            GameAudio.Instance?.PlayBossAlarm();
        }

        IEnumerator SolarMeteorEvent(int count)
        {
            GameManager.Instance?.ShowBannerExternal("SOLAR METEOR RAIN!", Palette.Bank2Gold);
            for (int i = 0; i < count; i++)
            {
                Vector3 p = new Vector3(Random.Range(-18f, 18f), 0f, Random.Range(-18f, 18f));
                p.y = ArenaHeightSampler.SampleFloorHeight(p);
                SpawnMeteorStrike(p, 3.8f * (SynergyBuildSystem.Instance?.SizeMultiplier ?? 1f), 14, true);
                yield return new WaitForSeconds(0.55f);
            }
        }

        public void SpawnMeteorStrike(Vector3 target, float radius, int damage, bool hurtsPlayerSlightly = false)
        {
            StartCoroutine(MeteorRoutine(target, radius, damage));
        }

        IEnumerator MeteorRoutine(Vector3 target, float radius, int dmg)
        {
            VfxPool.Instance?.EmitRing(target + Vector3.up * 0.14f, Palette.HeroCrimson, radius * 1.8f, 0.4f, 0.65f);
            yield return new WaitForSeconds(0.65f);
            VfxPool.Instance?.EmitKillBurst(target + Vector3.up * 0.3f, Palette.Bank2Gold, 22);
            VfxPool.Instance?.SpawnScorchDecal(target);
            GameAudio.Instance?.PlayAirSlam();
            TimeAndJuiceManager.Instance?.Shake(0.32f);
            for (int i = EnemyBase.ActiveEnemies.Count - 1; i >= 0; i--)
            {
                var e = EnemyBase.ActiveEnemies[i];
                if (e != null && e.IsAlive && Vector3.Distance(e.transform.position, target) <= radius)
                    e.TakeDamage(dmg, 3, target, false);
            }
        }

        public void SpawnLootBurst(Vector3 pos, int xpCount, int goldCount, bool dropChest)
        {
            for (int i = 0; i < xpCount; i++)
                SpawnSingleShard(pos, false, 12);
            for (int i = 0; i < goldCount; i++)
                SpawnSingleShard(pos, true, 10);
            if (dropChest)
                SpawnTreasureChestAt(pos, true);
        }

        void SpawnSingleShard(Vector3 pos, bool isGold, int val)
        {
            GameObject go;
            if (xpShardPrefab != null && !isGold)
                go = Instantiate(xpShardPrefab, pos + Vector3.up * 0.9f, Random.rotation);
            else
            {
                go = GameObject.CreatePrimitive(isGold ? PrimitiveType.Cylinder : PrimitiveType.Cube);
                Destroy(go.GetComponent<Collider>());
                go.transform.position = pos + Vector3.up * 0.9f;
                go.transform.localScale = isGold ? new Vector3(0.45f, 0.10f, 0.45f) : Vector3.one * 0.38f;
                var mr = go.GetComponent<MeshRenderer>();
                var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"));
                Color c = isGold ? new Color(2.2f, 1.65f, 0.35f) : new Color(0.32f, 1.95f, 2.35f);
                mat.color = c;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
                mr.sharedMaterial = mat;
            }
            var sh = go.AddComponent<XpShardPickup>();
            sh.isGold = isGold;
            sh.value = val;
            Vector2 rnd = Random.insideUnitCircle * Random.Range(2.4f, 6.2f);
            sh.Launch(new Vector3(rnd.x, 0f, rnd.y), Random.Range(5.5f, 9.2f));
        }

        public void SpawnTreasureChestAt(Vector3 pos, bool free)
        {
            pos.y = ArenaHeightSampler.SampleFloorHeight(pos);
            GameObject go = chestPrefab != null
                ? Instantiate(chestPrefab, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f))
                : GameObject.CreatePrimitive(PrimitiveType.Cube);
            var ch = go.GetComponent<TreasureChest>() ?? go.AddComponent<TreasureChest>();
            ch.isFree = free;
            ch.goldCost = Mathf.RoundToInt(40 * (1f + DifficultyFactor * 0.25f));
            VfxPool.Instance?.EmitRing(pos + Vector3.up * 0.25f, Palette.Bank2Gold, 0.5f, 4.2f, 0.4f);
        }

        public void ClearPickupsAndChests()
        {
            for (int i = XpShardPickup.ActiveShards.Count - 1; i >= 0; i--)
                if (XpShardPickup.ActiveShards[i] != null) Destroy(XpShardPickup.ActiveShards[i].gameObject);
            XpShardPickup.ActiveShards.Clear();
            foreach (var c in FindObjectsByType<TreasureChest>())
                Destroy(c.gameObject);
        }
    }
}
