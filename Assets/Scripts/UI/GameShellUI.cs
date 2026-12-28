using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RicochetReaper
{
    /// <summary>
    /// Full SOLAR OBSIDIAN game shell & HUD controller (uGUI + TextMeshPro, ZERO OnGUI!).
    /// Driven 100% by Palette.cs colors, unscaled-time transitions, animated fill bars,
    /// custom Boon Card icons, and live Career High Score readouts.
    /// </summary>
    public class GameShellUI : MonoBehaviour
    {
        [Header("Root Panels")]
        public GameObject titlePanel;
        public GameObject hudPanel;
        public GameObject boonPanel;
        public GameObject pausePanel;
        public GameObject endPanel;

        [Header("Screen Effects")]
        public Image flashOverlay;
        public Image fadeOverlay;
        public Image bulletTimeVignette;

        [Header("Title Elements")]
        public TextMeshProUGUI titleBestText;
        public TextMeshProUGUI titlePromptText;
        public Button playButton;

        [Header("HUD Elements")]
        public Image[] heartIcons;
        public TextMeshProUGUI waveText;
        public TextMeshProUGUI enemiesLeftText;
        public TextMeshProUGUI scoreText;
        public TextMeshProUGUI comboCountText;
        public TextMeshProUGUI rankBadgeText;
        public Image comboBarFill;
        public Image overdriveBarFill;
        public TextMeshProUGUI overdriveLabel;
        public Image dashBarFill;
        public TextMeshProUGUI bankBadgeText;
        public TextMeshProUGUI hintBannerText;
        public GameObject bossBarRoot;
        public TextMeshProUGUI bossNameText;
        public Image bossHpFill;
        public Button pauseButton;

        [Header("Megabonk Chaos HUD")]
        public Image xpBarFill;
        public TextMeshProUGUI levelText;
        public TextMeshProUGUI goldText;
        public TextMeshProUGUI diffTierText;
        public TextMeshProUGUI timerText;
        public TextMeshProUGUI speedText;
        public GameObject crosshairRoot;

        [Header("Boon Cards (3)")]
        public BoonCardSlot[] boonCards;
        public Sprite[] boonSprites; // indexed by BoonId int!

        [Header("Pause & Settings")]
        public Slider musicSlider;
        public Slider sfxSlider;
        public Slider voiceSlider;
        public Button resumeButton;
        public Button pauseRestartButton;
        public Button pauseTitleButton;

        [Header("End Screen")]
        public TextMeshProUGUI endTitleText;
        public TextMeshProUGUI endStatsText;
        public TextMeshProUGUI endBestText;
        public Button endRestartButton;
        public Button endEndlessButton;
        public Button endTitleButton;

        float _displayedScore;
        float _displayedBossFill = 1f;
        float _displayedOdFill = 0f;
        Coroutine _flashCo;
        Coroutine _bannerCo;
        float _promptPulse;

        [System.Serializable]
        public class BoonCardSlot
        {
            public Button button;
            public Image border;
            public Image icon;
            public TextMeshProUGUI keyBadge;
            public TextMeshProUGUI tagText;
            public TextMeshProUGUI titleText;
            public TextMeshProUGUI descText;
        }

        void Start()
        {
            if (playButton != null) playButton.onClick.AddListener(() => { GameAudio.Instance?.PlayUiClick(); GameManager.Instance?.StartNewRun(); });
            if (pauseButton != null) pauseButton.onClick.AddListener(() => GameManager.Instance?.TogglePause());
            if (resumeButton != null) resumeButton.onClick.AddListener(() => GameManager.Instance?.TogglePause());
            if (pauseRestartButton != null) pauseRestartButton.onClick.AddListener(() => { GameAudio.Instance?.PlayUiClick(); GameManager.Instance?.StartNewRun(); });
            if (pauseTitleButton != null) pauseTitleButton.onClick.AddListener(() => { GameAudio.Instance?.PlayUiClick(); GameManager.Instance?.ReturnToTitle(); });
            if (endRestartButton != null) endRestartButton.onClick.AddListener(() => { GameAudio.Instance?.PlayUiClick(); GameManager.Instance?.StartNewRun(); });
            if (endEndlessButton != null) endEndlessButton.onClick.AddListener(() => { GameAudio.Instance?.PlayUiClick(); GameManager.Instance?.ContinueEndless(); });
            if (endTitleButton != null) endTitleButton.onClick.AddListener(() => { GameAudio.Instance?.PlayUiClick(); GameManager.Instance?.ReturnToTitle(); });

            if (musicSlider != null)
            {
                musicSlider.SetValueWithoutNotify(SaveData.MusicVol);
                musicSlider.onValueChanged.AddListener(v => GameAudio.Instance?.SetMusicVolume(v));
            }
            if (sfxSlider != null)
            {
                sfxSlider.SetValueWithoutNotify(SaveData.SfxVol);
                sfxSlider.onValueChanged.AddListener(v => GameAudio.Instance?.SetSfxVolume(v));
            }
            if (voiceSlider != null)
            {
                voiceSlider.SetValueWithoutNotify(SaveData.VoiceVol);
                voiceSlider.onValueChanged.AddListener(v => GameAudio.Instance?.SetVoiceVolume(v));
            }

            if (boonCards != null)
            {
                for (int i = 0; i < boonCards.Length; i++)
                {
                    int idx = i;
                    if (boonCards[i]?.button != null)
                        boonCards[i].button.onClick.AddListener(() => GameManager.Instance?.SelectBoonIndex(idx));
                }
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.PhaseChanged += OnPhaseChanged;
                GameManager.Instance.BannerRequested += ShowBanner;
                OnPhaseChanged(GameManager.Instance.Phase);
            }

            if (TimeAndJuiceManager.Instance != null)
                TimeAndJuiceManager.Instance.ScreenFlashRequested += TriggerFlash;

            if (hintBannerText != null) hintBannerText.gameObject.SetActive(false);
            if (fadeOverlay != null) StartCoroutine(Ease.Tween(0.45f, t => fadeOverlay.color = Palette.WithAlpha(Palette.ScrimDark, 1f - t), Ease.OutCubic, true));
        }

        void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.PhaseChanged -= OnPhaseChanged;
                GameManager.Instance.BannerRequested -= ShowBanner;
            }
            if (TimeAndJuiceManager.Instance != null)
                TimeAndJuiceManager.Instance.ScreenFlashRequested -= TriggerFlash;
        }

        void OnPhaseChanged(GamePhase phase)
        {
            if (titlePanel != null) titlePanel.SetActive(phase == GamePhase.Title);
            if (hudPanel != null)   hudPanel.SetActive(phase == GamePhase.Playing);
            if (boonPanel != null)  boonPanel.SetActive(phase == GamePhase.BoonSelect);
            if (pausePanel != null) pausePanel.SetActive(phase == GamePhase.Paused);
            if (endPanel != null)   endPanel.SetActive(phase == GamePhase.Victory || phase == GamePhase.Defeated);

            if (phase == GamePhase.Title && titleBestText != null)
            {
                bool hasBest = SaveData.BestScore > 0;
                titleBestText.text = hasBest
                    ? $"BEST {SaveData.BestScore:N0}   ·   WAVE {SaveData.BestWave}   ·   COMBO {SaveData.BestCombo}"
                    : "";
                if (titleBestText.transform.parent != null && titleBestText.transform.parent.name == "BestStrip")
                    titleBestText.transform.parent.gameObject.SetActive(hasBest);
            }

            if (phase == GamePhase.BoonSelect)
                PopulateBoonCards();

            if (phase == GamePhase.Victory || phase == GamePhase.Defeated)
                PopulateEndScreen(phase == GamePhase.Victory);

            if (fadeOverlay != null && phase != GamePhase.Title)
                StartCoroutine(Ease.Tween(0.28f, t => fadeOverlay.color = Palette.WithAlpha(Palette.ScrimDark, (1f - t) * 0.48f), Ease.OutCubic, true));
        }

        void PopulateBoonCards()
        {
            var gm = GameManager.Instance;
            if (gm == null || boonCards == null) return;

            // Megabonk Rarity Level-Up Cards!
            if (gm.UpgradeChoices != null && gm.UpgradeChoices.Count > 0)
            {
                for (int i = 0; i < boonCards.Length; i++)
                {
                    var slot = boonCards[i];
                    if (slot == null || slot.button == null) continue;
                    bool active = i < gm.UpgradeChoices.Count;
                    slot.button.gameObject.SetActive(active);
                    if (!active) continue;

                    var rolled = gm.UpgradeChoices[i];
                    Color accent = rolled.RarityColor;
                    if (slot.border != null) slot.border.color = accent;
                    if (slot.tagText != null) { slot.tagText.text = $"{rolled.RarityLabel} · {rolled.Def.Tag}"; slot.tagText.color = accent; }
                    if (slot.titleText != null) slot.titleText.text = $"{rolled.Def.Title}  LV.{rolled.NextLevel}";
                    if (slot.descText != null) slot.descText.text = rolled.Def.BaseDesc;
                    if (slot.keyBadge != null) slot.keyBadge.text = $"[{i + 1}]  TAKE";
                    if (slot.icon != null && boonSprites != null && boonSprites.Length > 0)
                        slot.icon.sprite = boonSprites[(int)rolled.Def.Id % boonSprites.Length];

                    var rt = slot.button.transform;
                    rt.localScale = Vector3.zero;
                    StartCoroutine(PopCardIn(rt, i * 0.08f));
                }
                return;
            }

            var choices = gm.DraftChoices;
            for (int i = 0; i < boonCards.Length; i++)
            {
                var slot = boonCards[i];
                if (slot == null || slot.button == null) continue;
                bool active = i < choices.Count;
                slot.button.gameObject.SetActive(active);
                if (!active) continue;

                var def = choices[i];
                Color accent = Palette.Hex(def.AccentHex);
                if (slot.border != null) slot.border.color = accent;
                if (slot.tagText != null) { slot.tagText.text = def.ShortTag; slot.tagText.color = accent; }
                if (slot.titleText != null) slot.titleText.text = def.Title;
                if (slot.descText != null) slot.descText.text = def.Description;
                if (slot.keyBadge != null) slot.keyBadge.text = $"[{i + 1}]  SELECT";
                if (slot.icon != null && boonSprites != null && (int)def.Id < boonSprites.Length && boonSprites[(int)def.Id] != null)
                    slot.icon.sprite = boonSprites[(int)def.Id];

                var rt = slot.button.transform;
                rt.localScale = Vector3.zero;
                float delay = i * 0.08f;
                StartCoroutine(PopCardIn(rt, delay));
            }
        }

        IEnumerator PopCardIn(Transform rt, float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            yield return Ease.Tween(0.32f, t => rt.localScale = Vector3.one * t, Ease.OutBack, true);
        }

        void PopulateEndScreen(bool won)
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            if (endTitleText != null)
            {
                endTitleText.text = won ? "SUNBROKEN" : "FALLEN";
                endTitleText.color = won ? Palette.Bank2Gold : Palette.HeroCrimson;
            }
            int mins = Mathf.FloorToInt(gm.RunTimeSeconds / 60f);
            int secs = Mathf.FloorToInt(gm.RunTimeSeconds % 60f);
            if (endStatsText != null)
                endStatsText.text =
                    $"SCORE    {gm.Score:N0}\n" +
                    $"WAVE     {gm.CurrentWave}   ·   TIME  {mins:00}:{secs:00}\n" +
                    $"REAPS    {gm.KillsThisRun}   ({gm.BankKillsThisRun} BANKED)\n" +
                    $"BEST COMBO   {gm.BestComboThisRun}   ·   BOONS  {gm.OwnedBoonCount}";
            if (endBestText != null)
                endBestText.text = $"CAREER BEST  {SaveData.BestScore:N0}   ·   TOTAL REAPS  {SaveData.TotalReaps}";
            if (endEndlessButton != null)
                endEndlessButton.gameObject.SetActive(won);
        }

        public void ShowBanner(string message, Color color)
        {
            if (hintBannerText == null) return;
            if (_bannerCo != null) StopCoroutine(_bannerCo);
            _bannerCo = StartCoroutine(BannerRoutine(message, color));
        }

        IEnumerator BannerRoutine(string msg, Color color)
        {
            hintBannerText.gameObject.SetActive(true);
            hintBannerText.text = msg;
            hintBannerText.color = color;
            var rt = hintBannerText.transform;
            yield return Ease.Tween(0.30f, t => rt.localScale = Vector3.one * t, Ease.OutBack, true);
            yield return new WaitForSecondsRealtime(1.35f);
            yield return Ease.Tween(0.22f, t => rt.localScale = Vector3.one * (1f - t), Ease.OutCubic, true);
            hintBannerText.gameObject.SetActive(false);
            _bannerCo = null;
        }

        public void TriggerFlash(Color color, float alpha, float duration)
        {
            if (flashOverlay == null) return;
            if (_flashCo != null) StopCoroutine(_flashCo);
            _flashCo = StartCoroutine(Ease.Tween(duration, t => flashOverlay.color = Palette.WithAlpha(color, alpha * (1f - t)), Ease.OutCubic, true));
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            var gm = GameManager.Instance;
            if (gm == null) return;

            // Title prompt alpha pulse (0.5 <-> 1.0 over 1.6s!)
            if (gm.Phase == GamePhase.Title && titlePromptText != null)
            {
                _promptPulse += dt * (Mathf.PI * 2f / 1.6f);
                titlePromptText.color = Palette.WithAlpha(Palette.TextLight, 0.72f + Mathf.Sin(_promptPulse) * 0.28f);
            }

            // Subtle bullet-time tether vignette
            if (bulletTimeVignette != null)
            {
                bool bt = TimeAndJuiceManager.Instance != null && TimeAndJuiceManager.Instance.IsBulletTime;
                Color target = bt ? Palette.WithAlpha(Palette.Bank1Cyan, 0.16f) : Palette.WithAlpha(Palette.Bank1Cyan, 0f);
                bulletTimeVignette.color = Color.Lerp(bulletTimeVignette.color, target, dt * 10f);
            }

            if (gm.Phase != GamePhase.Playing) return;

            // Animated HUD score counter (never snaps!)
            _displayedScore = Mathf.Lerp(_displayedScore, gm.Score, Mathf.Clamp01(dt * 12f));
            if (scoreText != null) scoreText.text = $"{Mathf.RoundToInt(_displayedScore):N0}";
            if (waveText != null)
            {
                bool bossNow = gm.ActiveBoss != null && gm.ActiveBoss.IsAlive;
                if (ChaosDirector.Instance != null)
                {
                    int mins = Mathf.FloorToInt(gm.RunTimeSeconds / 60f);
                    int secs = Mathf.FloorToInt(gm.RunTimeSeconds % 60f);
                    waveText.text = bossNow ? "BOSS · AEON WARDEN" : $"{mins:00}:{secs:00}  ·  {ChaosDirector.Instance.DifficultyTierName}";
                    waveText.color = bossNow ? Palette.HeroCrimson : ChaosDirector.Instance.DifficultyColor;
                }
                else
                {
                    waveText.text = bossNow
                        ? $"WAVE {gm.CurrentWave} · BOSS"
                        : $"WAVE {gm.CurrentWave}{(gm.IsEndlessMode ? " ∞" : $" / {gm.TargetCampaignWaves}")}";
                }
            }
            if (xpBarFill != null) xpBarFill.fillAmount = Mathf.Lerp(xpBarFill.fillAmount, gm.XpNormalized, Mathf.Clamp01(dt * 12f));
            if (levelText != null) levelText.text = $"LVL {gm.Level}";
            if (goldText != null) goldText.text = $"{gm.Gold:N0}G";
            if (diffTierText != null && ChaosDirector.Instance != null)
            {
                diffTierText.text = $"CHAOS ×{ChaosDirector.Instance.DifficultyFactor:0.0}";
                diffTierText.color = ChaosDirector.Instance.DifficultyColor;
            }
            if (crosshairRoot != null)
            {
                var rig = FindAnyObjectByType<CameraRigController>();
                crosshairRoot.SetActive(gm.Phase == GamePhase.Playing && rig != null && rig.ThirdPersonMode);
            }
            if (speedText != null && PlayerController.Instance != null)
            {
                float bhop = PlayerController.Instance.BhopMultiplier;
                GameObject pill = speedText.transform.parent != null && speedText.transform.parent.name == "BhopPill"
                    ? speedText.transform.parent.gameObject : speedText.gameObject;
                pill.SetActive(bhop > 1.08f);
                speedText.text = $"BHOP ×{bhop:0.00}";
            }
            if (enemiesLeftText != null) enemiesLeftText.text = $"{EnemyBase.ActiveEnemies.Count} FOES";
            var hintBar = hudPanel != null ? hudPanel.transform.Find("Wave1Hint") : null;
            if (hintBar != null) hintBar.gameObject.SetActive(gm.RunTimeSeconds < 11f && (gm.ActiveBoss == null || !gm.ActiveBoss.IsAlive));

            if (comboCountText != null)
            {
                comboCountText.gameObject.SetActive(gm.Combo >= 1);
                comboCountText.text = $"x{gm.Combo}";
                comboCountText.color = gm.StyleRankColor;
            }
            if (rankBadgeText != null)
            {
                rankBadgeText.text = gm.StyleRank;
                rankBadgeText.color = gm.StyleRankColor;
            }
            if (comboBarFill != null)
            {
                comboBarFill.fillAmount = gm.ComboTimerNormalized;
                comboBarFill.color = gm.StyleRankColor;
            }

            var player = PlayerController.Instance;
            if (player != null)
            {
                if (heartIcons != null)
                {
                    for (int i = 0; i < heartIcons.Length; i++)
                    {
                        if (heartIcons[i] == null) continue;
                        bool filled = i < player.currentHearts;
                        heartIcons[i].color = filled ? Palette.Hex("#EE4E3D") : Palette.WithAlpha(Palette.Hex("#6B635E"), 0.42f);
                    }
                }
                float odTarget = player.IsOverdriveActive ? player.OverdriveTimeNormalized : (player.overdriveCharge / 100f);
                _displayedOdFill = Mathf.Lerp(_displayedOdFill, odTarget, Mathf.Clamp01(dt * 10f));
                if (overdriveBarFill != null)
                {
                    overdriveBarFill.fillAmount = _displayedOdFill;
                    overdriveBarFill.color = player.IsOverdriveActive ? Palette.Bank3Supernova : (player.overdriveCharge >= 100f ? Palette.Bank2Gold : Palette.Bank0Amber);
                }
                if (overdriveLabel != null)
                    overdriveLabel.text = player.IsOverdriveActive ? "TEMPEST ACTIVE" : (player.overdriveCharge >= 100f ? "[Q]  TEMPEST" : $"TEMPEST  {Mathf.RoundToInt(player.overdriveCharge)}%");

                if (dashBarFill != null)
                {
                    dashBarFill.fillAmount = player.DashReadyNormalized;
                    dashBarFill.color = player.DashReadyNormalized >= 0.99f ? Palette.TextLight : Palette.StoneSlate;
                }
                if (bankBadgeText != null && player.weapon != null)
                {
                    int b = player.weapon.State == ChakramState.InHand ? player.weapon.GetNextThrowBankBonus() : player.weapon.BankCount;
                    bankBadgeText.text = b <= 0 ? "STEEL · 1×" : (b == 1 ? "1 BANK · 2×" : (b == 2 ? "2 BANK · 4×" : "SOLAR · 8×"));
                    bankBadgeText.color = Palette.BankColor(b);
                }
            }

            // Boss Bar
            bool hasBoss = gm.ActiveBoss != null && gm.ActiveBoss.IsAlive;
            if (bossBarRoot != null) bossBarRoot.SetActive(hasBoss);
            if (hasBoss)
            {
                if (bossNameText != null) bossNameText.text = gm.ActiveBoss.displayName;
                float targetHp = (float)gm.ActiveBoss.currentHp / Mathf.Max(1, gm.ActiveBoss.maxHp);
                _displayedBossFill = Mathf.Lerp(_displayedBossFill, targetHp, Mathf.Clamp01(dt * 8f));
                if (bossHpFill != null)
                {
                    bossHpFill.fillAmount = _displayedBossFill;
                    bossHpFill.color = gm.ActiveBoss.IsPhase2 ? Palette.Bank2Gold : Palette.EnemyThreat;
                }
            }
        }
    }
}
