using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace RicochetReaper
{
    /// <summary>
    /// Single run-state owner (Title / Playing / BoonSelect / Paused / Victory / Defeated),
    /// Wave escalation (W1→W8 Grand Ascent + Endless!), Boss spawns, Boon drafting,
    /// Style Combo Rank system, and career best persistence.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Prefabs")]
        public GameObject stalkerPrefab;
        public GameObject aegisPrefab;
        public GameObject prismPrefab;
        public GameObject bossWardenPrefab;
        public GameObject vitalCorePrefab;

        [Header("Scene Links")]
        public PlayerController player;
        public CameraRigController cameraRig;
        public GameShellUI shellUI;
        public Transform enemyContainer;

        public GamePhase Phase { get; private set; } = GamePhase.Title;
        public int CurrentWave { get; private set; } = 0;
        public int TargetCampaignWaves { get; private set; } = 8;
        public bool IsEndlessMode { get; private set; }
        public int Score { get; private set; }
        public int Gold { get; private set; }
        public int Level { get; private set; } = 1;
        public int Xp { get; private set; }
        public int XpToNextLevel { get; private set; } = 48;
        public float XpNormalized => XpToNextLevel > 0 ? Mathf.Clamp01((float)Xp / XpToNextLevel) : 0f;
        public int Combo { get; private set; }
        public int BestComboThisRun { get; private set; }
        public int KillsThisRun { get; private set; }
        public int BankKillsThisRun { get; private set; }
        public float RunTimeSeconds { get; private set; }
        public float ComboTimerNormalized => comboWindow > 0f ? Mathf.Clamp01(_comboTimer / comboWindow) : 0f;
        public BossAeonWarden ActiveBoss { get; private set; }

        public float comboWindow = 4.5f;

        readonly HashSet<BoonId> _ownedBoons = new();
        readonly List<BoonDefinition> _currentDraftChoices = new();
        readonly List<RolledUpgrade> _currentUpgradeChoices = new();
        float _comboTimer;
        int _killsSinceSiphon;
        bool _waveTransitionPending;
        bool _isChestRouletteActive;

        public IReadOnlyList<BoonDefinition> DraftChoices => _currentDraftChoices;
        public IReadOnlyList<RolledUpgrade> UpgradeChoices => _currentUpgradeChoices;
        public bool IsChestRouletteActive => _isChestRouletteActive;
        public int OwnedBoonCount => SynergyBuildSystem.Instance != null ? SynergyBuildSystem.Instance.TotalUpgradesTaken : _ownedBoons.Count;

        public event System.Action<GamePhase> PhaseChanged;
        public event System.Action<string, Color> BannerRequested;

        public bool HasBoon(BoonId id) => _ownedBoons.Contains(id);

        public string StyleRank
        {
            get
            {
                if (Combo >= 20) return "APEX";
                if (Combo >= 14) return "SS";
                if (Combo >= 9)  return "S";
                if (Combo >= 5)  return "A";
                if (Combo >= 3)  return "B";
                return "C";
            }
        }

        public Color StyleRankColor
        {
            get
            {
                if (Combo >= 20) return Palette.Bank3Supernova;
                if (Combo >= 14) return Palette.Bank2Gold;
                if (Combo >= 9)  return Palette.Bank1Cyan;
                if (Combo >= 5)  return Palette.Bank0Amber;
                if (Combo >= 3)  return Palette.VitalEmerald;
                return Palette.TextMuted;
            }
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Application.targetFrameRate = 60;
        }

        void Start()
        {
            if (player == null) player = FindFirstObjectByType<PlayerController>();
            if (cameraRig == null) cameraRig = FindFirstObjectByType<CameraRigController>();
            if (shellUI == null) shellUI = FindFirstObjectByType<GameShellUI>();
            if (enemyContainer == null)
            {
                var ec = GameObject.Find("RuntimeEnemies");
                if (ec == null) ec = new GameObject("RuntimeEnemies");
                enemyContainer = ec.transform;
            }

            SetPhase(GamePhase.Title);
            GameAudio.Instance?.PlayTitleMusic();
            StartCoroutine(DelayedWelcome());
        }

        IEnumerator DelayedWelcome()
        {
            yield return new WaitForSecondsRealtime(0.55f);
            if (Phase == GamePhase.Title)
                GameAudio.Instance?.Announce(AnnouncerLine.Welcome, 2, 0.2f);
        }

        void SetPhase(GamePhase next)
        {
            Phase = next;
            PhaseChanged?.Invoke(next);

            bool pauseTime = (next == GamePhase.Paused || next == GamePhase.BoonSelect);
            TimeAndJuiceManager.Instance?.SetPaused(pauseTime);
            GameAudio.Instance?.SetMusicDuck(next == GamePhase.Paused || next == GamePhase.BoonSelect);

            if (cameraRig != null)
                cameraRig.SetTitleMode(next == GamePhase.Title);
        }

        public void StartNewRun()
        {
            ClearArenaEntities();
            VfxPool.Instance?.ClearTransient();
            TimeAndJuiceManager.Instance?.ResetAll();

            _ownedBoons.Clear();
            _currentDraftChoices.Clear();
            _currentUpgradeChoices.Clear();
            _isChestRouletteActive = false;
            Score = 0;
            Gold = 25;
            Level = 1;
            Xp = 0;
            XpToNextLevel = 42;
            Combo = 0;
            BestComboThisRun = 0;
            KillsThisRun = 0;
            BankKillsThisRun = 0;
            RunTimeSeconds = 0f;
            _comboTimer = 0f;
            _killsSinceSiphon = 0;
            CurrentWave = 1;
            IsEndlessMode = true;
            ActiveBoss = null;
            _waveTransitionPending = false;

            SynergyBuildSystem.Instance?.ResetBuild();
            player?.ResetForNewRun();
            SetPhase(GamePhase.Playing);
            GameAudio.Instance?.PlayCombatMusic();
            GameAudio.Instance?.Announce(AnnouncerLine.Go, 4, 0.1f);
            // Launch continuous escalating Megabonk Chaos Director!
            if (ChaosDirector.Instance != null) ChaosDirector.Instance.ResetDirector();
            else StartNextWave();
        }

        public void ContinueEndless()
        {
            IsEndlessMode = true;
            TimeAndJuiceManager.Instance?.SetPaused(false);
            player?.Heal(2);
            SetPhase(GamePhase.Playing);
            GameAudio.Instance?.PlayCombatMusic();
            StartNextWave();
        }

        public void ReturnToTitle()
        {
            ClearArenaEntities();
            VfxPool.Instance?.ClearTransient();
            TimeAndJuiceManager.Instance?.ResetAll();
            player?.ResetForNewRun();
            if (player != null)
            {
                var cc = player.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                player.transform.position = new Vector3(0f, 0f, -3.2f);
                if (cc != null) cc.enabled = true;
            }
            ActiveBoss = null;
            SetPhase(GamePhase.Title);
            GameAudio.Instance?.PlayTitleMusic();
        }

        public void TogglePause()
        {
            if (Phase == GamePhase.Playing)
            {
                GameAudio.Instance?.PlayUiClick();
                SetPhase(GamePhase.Paused);
            }
            else if (Phase == GamePhase.Paused)
            {
                GameAudio.Instance?.PlayUiClick();
                SetPhase(GamePhase.Playing);
            }
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (Phase == GamePhase.Title && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                {
                    StartNewRun();
                    return;
                }
                if (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame)
                {
                    if (Phase == GamePhase.Playing || Phase == GamePhase.Paused)
                        TogglePause();
                }
                if (Phase == GamePhase.BoonSelect)
                {
                    if (kb.digit1Key.wasPressedThisFrame) SelectBoonIndex(0);
                    else if (kb.digit2Key.wasPressedThisFrame) SelectBoonIndex(1);
                    else if (kb.digit3Key.wasPressedThisFrame) SelectBoonIndex(2);
                }
                if ((Phase == GamePhase.Victory || Phase == GamePhase.Defeated) && kb.rKey.wasPressedThisFrame)
                {
                    StartNewRun();
                    return;
                }
            }

            if (Phase != GamePhase.Playing) return;

            RunTimeSeconds += Time.unscaledDeltaTime;

            if (_comboTimer > 0f)
            {
                _comboTimer -= Time.deltaTime;
                if (_comboTimer <= 0f) Combo = 0;
            }

            // In Chaos Director mode, wave counter tracks escalating chaos tiers continuously (NO dead pauses!)
            if (ChaosDirector.Instance == null && !_waveTransitionPending && EnemyBase.ActiveEnemies.Count == 0 && CurrentWave > 0)
            {
                _waveTransitionPending = true;
                StartCoroutine(WaveClearRoutine());
            }
            if (ChaosDirector.Instance != null)
                CurrentWave = Mathf.Max(1, 1 + Mathf.FloorToInt(RunTimeSeconds / 32f));
        }

        IEnumerator WaveClearRoutine()
        {
            bool wasBossWave = (CurrentWave % 4 == 0);
            bool hitCampaignVictory = (!IsEndlessMode && CurrentWave >= TargetCampaignWaves);

            if (hitCampaignVictory)
            {
                SaveData.RecordRun(Score, CurrentWave, BestComboThisRun, KillsThisRun);
                GameAudio.Instance?.PlayVictory();
                TimeAndJuiceManager.Instance?.RequestFlash(Palette.Bank2Gold, 0.55f, 0.35f);
                VfxPool.Instance?.EmitMilestoneConfetti(player != null ? player.transform.position : Vector3.zero, 56);
                BannerRequested?.Invoke("ASCENSION COMPLETE!", Palette.Bank2Gold);
                yield return new WaitForSecondsRealtime(1.1f);
                SetPhase(GamePhase.Victory);
                yield break;
            }

            GameAudio.Instance?.PlayWaveClear();
            GameAudio.Instance?.Announce(AnnouncerLine.WaveClear, 3, 0.2f);
            BannerRequested?.Invoke(wasBossWave ? "WARDEN SHATTERED!" : $"WAVE {CurrentWave} CLEARED!", Palette.Bank2Gold);
            VfxPool.Instance?.EmitMilestoneConfetti(player != null ? player.transform.position : Vector3.zero, 34);
            TimeAndJuiceManager.Instance?.RequestFlash(Palette.Bank2Gold, 0.24f, 0.20f);
            player?.AddOverdrive(15f);

            yield return new WaitForSecondsRealtime(1.15f);

            if (OpenBoonDraft())
            {
                GameAudio.Instance?.PlayBoonSlam();
                GameAudio.Instance?.Announce(AnnouncerLine.ChooseBoon, 3, 0.2f);
                SetPhase(GamePhase.BoonSelect);
            }
            else
            {
                StartNextWave();
            }
        }

        bool OpenBoonDraft()
        {
            _currentDraftChoices.Clear();
            var pool = new List<BoonDefinition>();
            for (int i = 0; i < BoonCatalog.All.Length; i++)
                if (!_ownedBoons.Contains(BoonCatalog.All[i].Id))
                    pool.Add(BoonCatalog.All[i]);

            if (pool.Count == 0) return false;

            while (_currentDraftChoices.Count < 3 && pool.Count > 0)
            {
                int idx = Random.Range(0, pool.Count);
                _currentDraftChoices.Add(pool[idx]);
                pool.RemoveAt(idx);
            }
            return _currentDraftChoices.Count > 0;
        }

        public void ShowBannerExternal(string msg, Color color) => BannerRequested?.Invoke(msg, color);

        public void AddGold(int amount) { Gold += Mathf.Max(0, amount); Score += amount * 4; }
        public bool SpendGold(int amount) { if (Gold < amount) return false; Gold -= amount; return true; }

        public void AddXp(int amount)
        {
            Xp += amount;
            Score += amount * 2;
            if (Xp >= XpToNextLevel && Phase == GamePhase.Playing)
            {
                Xp -= XpToNextLevel;
                Level++;
                XpToNextLevel = Mathf.RoundToInt(XpToNextLevel * 1.32f + 18f);
                OpenMegabonkLevelUp();
            }
        }

        public void OpenMegabonkLevelUp(float extraLuck = 0f)
        {
            _isChestRouletteActive = false;
            _currentUpgradeChoices.Clear();
            if (SynergyBuildSystem.Instance != null)
                _currentUpgradeChoices.AddRange(SynergyBuildSystem.Instance.RollChoices(3, extraLuck));
            GameAudio.Instance?.PlayBoonSlam();
            GameAudio.Instance?.Announce(AnnouncerLine.ChooseBoon, 3, 0.2f);
            SetPhase(GamePhase.BoonSelect);
        }

        public void TriggerChestRoulette(float extraLuck)
        {
            // Variable-ratio Megabonk chest jackpot: 1x Common (55%), 3x Rare (32%), or 5x JACKPOT! (13%)
            float r = Random.value;
            int grantCount = r < 0.13f ? 5 : (r < 0.45f ? 3 : 1);
            string label = grantCount == 5 ? "JACKPOT  ×5  LEGENDARY!!" : (grantCount == 3 ? "RARE CACHE  ×3!" : "TREASURE CLAIMED!");
            Color col = grantCount == 5 ? Palette.Hex("#FFD14B") : (grantCount == 3 ? Palette.Hex("#43A6EC") : Palette.Bank2Gold);
            BannerRequested?.Invoke(label, col);
            TimeAndJuiceManager.Instance?.RequestFlash(col, grantCount >= 3 ? 0.36f : 0.22f, 0.28f);
            if (SynergyBuildSystem.Instance != null)
            {
                var rolled = SynergyBuildSystem.Instance.RollChoices(grantCount, extraLuck + (grantCount == 5 ? 1.5f : 0.35f));
                for (int i = 0; i < rolled.Count; i++)
                    SynergyBuildSystem.Instance.ApplyUpgrade(rolled[i]);
            }
            AddGold(grantCount * 20);
        }

        public void SpawnBossFromDirector(int tier)
        {
            SpawnBossWave(tier);
        }

        public void SelectBoonIndex(int idx)
        {
            if (Phase != GamePhase.BoonSelect) return;
            if (_currentUpgradeChoices.Count > 0 && idx < _currentUpgradeChoices.Count)
            {
                var chosen = _currentUpgradeChoices[idx];
                SynergyBuildSystem.Instance?.ApplyUpgrade(chosen);
                GameAudio.Instance?.PlayUiClick();
                _currentUpgradeChoices.Clear();
                SetPhase(GamePhase.Playing);
                return;
            }
            if (idx < 0 || idx >= _currentDraftChoices.Count) return;

            var chosenLegacy = _currentDraftChoices[idx];
            _ownedBoons.Add(chosenLegacy.Id);
            GameAudio.Instance?.PlayUiClick();
            VfxPool.Instance?.SpawnPopup(player != null ? player.transform.position : Vector3.zero, chosenLegacy.Title, Palette.Hex(chosenLegacy.AccentHex), 1.35f, 1.0f);
            player?.PulseCatchFlash(Palette.Hex(chosenLegacy.AccentHex));

            SetPhase(GamePhase.Playing);
            if (CurrentWave % 4 == 0)
                GameAudio.Instance?.PlayCombatMusic();
            StartNextWave();
        }

        static readonly Vector3[] GateSpawns =
        {
            new Vector3( 0.0f, 0f,  13.8f), // North Archway Gate
            new Vector3( 13.8f, 0f,  0.0f), // East Archway Gate
            new Vector3(-13.8f, 0f,  0.0f), // West Archway Gate
            new Vector3( 0.0f, 0f, -13.8f), // South Archway Gate
        };

        public void StartNextWave()
        {
            CurrentWave++;
            _waveTransitionPending = false;
            ActiveBoss = null;

            bool isBossWave = (CurrentWave % 4 == 0);
            if (isBossWave)
            {
                SpawnBossWave(CurrentWave / 4);
                return;
            }

            BannerRequested?.Invoke($"WAVE {CurrentWave}", Palette.ObsidianDark);
            int stalkers = Mathf.Min(7, 2 + CurrentWave);
            int aegis    = CurrentWave == 1 ? 1 : Mathf.Min(3, (CurrentWave + 1) / 2);
            int prisms   = CurrentWave >= 2 ? Mathf.Min(3, CurrentWave / 2) : 0;

            int gateIdx = 0;
            for (int i = 0; i < stalkers; i++) SpawnFromGate(stalkerPrefab, gateIdx++, "Enemy_Stalker");
            for (int i = 0; i < aegis; i++)    SpawnFromGate(aegisPrefab,   gateIdx++, "Enemy_Aegis");
            for (int i = 0; i < prisms; i++)   SpawnFromGate(prismPrefab,   gateIdx++, "Enemy_Prism");
        }

        void SpawnFromGate(GameObject prefab, int gateIndex, string label)
        {
            Vector3 pPos = player != null ? player.transform.position : Vector3.zero;
            Vector3 g = GateSpawns[gateIndex % GateSpawns.Length];
            // Avoid spawning right on top of player if player hugs a gate
            if (Vector3.Distance(g, pPos) < 5.5f)
                g = GateSpawns[(gateIndex + 2) % GateSpawns.Length];
            Vector3 jitter = new Vector3(Random.Range(-1.4f, 1.4f), 0f, Random.Range(-1.2f, 1.2f));
            Vector3 spawnPos = PlayerController.ClampInsideOctagon(g + jitter, 14.2f);
            SpawnEnemy(prefab, spawnPos, label);
            VfxPool.Instance?.EmitDust(spawnPos, Palette.FloorBasalt, 8, 1.05f);
        }

        void SpawnBossWave(int tier)
        {
            GameAudio.Instance?.PlayBossAlarm();
            GameAudio.Instance?.PlayBossMusic();
            GameAudio.Instance?.Announce(AnnouncerLine.BossWarning, 5, 0.1f);
            BannerRequested?.Invoke(tier >= 2 ? "AEON WARDEN APEX" : "AEON WARDEN", Palette.EnemyThreat);
            TimeAndJuiceManager.Instance?.Shake(0.65f);
            TimeAndJuiceManager.Instance?.RequestFlash(Palette.EnemyThreat, 0.35f, 0.30f);

            if (bossWardenPrefab != null)
            {
                var go = Instantiate(bossWardenPrefab, new Vector3(0f, 0f, 1.6f), Quaternion.Euler(0f, 180f, 0f), enemyContainer);
                go.name = "Boss_AeonWarden";
                var boss = go.GetComponent<BossAeonWarden>();
                if (boss != null)
                {
                    boss.ConfigureTier(tier);
                    ActiveBoss = boss;
                }
                VfxPool.Instance?.EmitRing(new Vector3(0f, 0.4f, 1.6f), Palette.Bank2Gold, 1f, 8.5f, 0.5f);
            }
            SpawnEnemy(stalkerPrefab, new Vector3(-8f, 0f, 6f), "Enemy_Stalker");
            SpawnEnemy(stalkerPrefab, new Vector3(8f, 0f, 6f), "Enemy_Stalker");
        }

        public void SpawnBossAdds(int count, Vector3 center)
        {
            if (EnemyBase.ActiveEnemies.Count >= 9) return;
            for (int i = 0; i < count; i++)
            {
                float ang = Random.Range(0f, 360f) * Mathf.Deg2Rad;
                Vector3 pos = PlayerController.ClampInsideOctagon(center + new Vector3(Mathf.Cos(ang) * 4.5f, 0f, Mathf.Sin(ang) * 4.5f), 13.5f);
                SpawnEnemy(stalkerPrefab, pos, "Enemy_Stalker");
            }
        }

        void SpawnEnemy(GameObject prefab, Vector3 pos, string label)
        {
            if (prefab == null) return;
            pos.y = 0f;
            var go = Instantiate(prefab, pos, Quaternion.identity, enemyContainer);
            go.name = label;
            VfxPool.Instance?.EmitRing(pos + Vector3.up * 0.15f, Palette.EnemyThreat, 0.3f, 2.6f, 0.32f);
        }

        Vector3 RandomSpawnPos(float minDistFromPlayer, float maxApothem)
        {
            Vector3 pPos = player != null ? player.transform.position : Vector3.zero;
            for (int i = 0; i < 20; i++)
            {
                Vector3 cand = new Vector3(Random.Range(-maxApothem, maxApothem), 0f, Random.Range(-maxApothem, maxApothem));
                cand = PlayerController.ClampInsideOctagon(cand, maxApothem);
                if (Vector3.Distance(cand, pPos) >= minDistFromPlayer && cand.magnitude > 2.2f)
                {
                    // Avoid spawning inside mirror pillars
                    if (!Physics.CheckSphere(cand + Vector3.up * 1.2f, 1.45f, ~0, QueryTriggerInteraction.Ignore))
                        return cand;
                }
            }
            return new Vector3(0f, 0f, 9f);
        }

        public void OnEnemyKilled(EnemyBase enemy, int bankLevel, bool isRecall)
        {
            KillsThisRun++;
            if (bankLevel >= 1) BankKillsThisRun++;
            Combo++;
            _comboTimer = comboWindow;
            if (Combo > BestComboThisRun) BestComboThisRun = Combo;

            int bankMult = bankLevel <= 0 ? 1 : (bankLevel == 1 ? 2 : (bankLevel == 2 ? 3 : 5));
            int recallBonus = isRecall ? 2 : 1;
            float comboMult = 1f + Mathf.Min(Combo, 25) * 0.12f;
            int gained = Mathf.RoundToInt(enemy.scoreValue * bankMult * recallBonus * comboMult * (player != null && player.IsOverdriveActive ? 2f : 1f));
            Score += gained;

            GameAudio.Instance?.PlayKillSound(Combo);
            player?.AddOverdrive(8f + bankLevel * 4f);

            if (Combo == 6 || Combo == 12 || Combo == 20)
                GameAudio.Instance?.Announce(AnnouncerLine.Unstoppable, 3, 1.8f);

            if (HasBoon(BoonId.VampiricReap) || (SynergyBuildSystem.Instance != null && SynergyBuildSystem.Instance.GetLevel(UpgradeId.CritVampTome) > 0))
            {
                _killsSinceSiphon++;
                if (_killsSinceSiphon >= (SynergyBuildSystem.Instance?.GetLevel(UpgradeId.CritVampTome) > 0 ? 7 : 5))
                {
                    _killsSinceSiphon = 0;
                    player?.Heal(1);
                }
            }

            if (enemy == ActiveBoss)
                ActiveBoss = null;
        }

        public void AddStyleScore(int pts, string label)
        {
            Score += pts;
        }

        public void OnOverdriveActivated()
        {
            BannerRequested?.Invoke("SOLAR OVERDRIVE", Palette.Bank2Gold);
        }

        public void OnPlayerDamaged(int heartsLeft)
        {
            Combo = 0;
            _comboTimer = 0f;
            if (heartsLeft <= 0)
            {
                SaveData.RecordRun(Score, CurrentWave, BestComboThisRun, KillsThisRun);
                GameAudio.Instance?.PlayGameOver();
                GameAudio.Instance?.Announce(AnnouncerLine.Shattered, 5, 0.1f);
                TimeAndJuiceManager.Instance?.ResetAll();
                SetPhase(GamePhase.Defeated);
            }
        }

        public void ForceWinForTest()
        {
            CurrentWave = TargetCampaignWaves;
            ClearArenaEntities();
            SaveData.RecordRun(Score, CurrentWave, BestComboThisRun, KillsThisRun);
            SetPhase(GamePhase.Victory);
        }

        void ClearArenaEntities()
        {
            if (enemyContainer != null)
            {
                for (int i = enemyContainer.childCount - 1; i >= 0; i--)
                    Destroy(enemyContainer.GetChild(i).gameObject);
            }
            EnemyBase.ActiveEnemies.Clear();
            foreach (var p in FindObjectsByType<EnemyProjectile>(FindObjectsSortMode.None))
                Destroy(p.gameObject);
            foreach (var v in FindObjectsByType<VitalCorePickup>(FindObjectsSortMode.None))
                Destroy(v.gameObject);
        }
    }
}
