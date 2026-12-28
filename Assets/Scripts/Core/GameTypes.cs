using System;
using UnityEngine;

namespace RicochetReaper
{
    public enum GamePhase
    {
        Title,
        Playing,
        BoonSelect,
        Paused,
        Victory,
        Defeated
    }

    public enum BoonId
    {
        TwinDisc,
        MagneticPillars,
        FrostRecall,
        GrazeNova,
        PrismSplit,
        LightningTether,
        VampiricReap,
        MirrorWalls,
        OverclockCatch
    }

    [Serializable]
    public struct BoonDefinition
    {
        public BoonId Id;
        public string Title;
        public string ShortTag;
        public string Description;
        public string AccentHex;

        public BoonDefinition(BoonId id, string title, string shortTag, string desc, string accentHex)
        {
            Id = id;
            Title = title;
            ShortTag = shortTag;
            Description = desc;
            AccentHex = accentHex;
        }
    }

    public static class BoonCatalog
    {
        public static readonly BoonDefinition[] All =
        {
            new BoonDefinition(BoonId.TwinDisc,        "TWIN ECLIPSE",     "DUAL BLADE",   "Throw an echoing shadow blade at ±13° for double bank damage.", "#D8A64B"),
            new BoonDefinition(BoonId.MagneticPillars, "SEEKER EDGE",      "SMART BANK",   "After every gong bounce, your blade curves up to 24° toward the nearest foe.", "#E6A93B"),
            new BoonDefinition(BoonId.FrostRecall,     "IRON WINTER",      "CHILL SLICE",  "Recall-Slice slows & chills hit foes; banked hits shatter them.", "#6BA3A8"),
            new BoonDefinition(BoonId.GrazeNova,       "RAZOR MINE",       "GRAZE PULSE",  "Every Dash or Parry-Step detonates a molten shockwave around you.", "#E0782A"),
            new BoonDefinition(BoonId.PrismSplit,      "SHATTER VOLLEY",   "3× SHARDS",    "2+ bank hits split 3 piercing forged shards across the courtyard.", "#C93B2F"),
            new BoonDefinition(BoonId.LightningTether, "STORM SILK",       "TETHER ARC",   "While deployed, the taut tether burns enemies caught in its line.", "#D8A64B"),
            new BoonDefinition(BoonId.VampiricReap,    "CRIMSON SIPHON",   "HEAL ON REAP", "Every 5-kill chain restores +1 vitality core and charges Tempest.", "#C93B2F"),
            new BoonDefinition(BoonId.MirrorWalls,     "TEMPERED EDGE",    "+2 BANKS",     "+2 max ricochet bounces and +28% blade flight velocity.", "#E6A93B"),
            new BoonDefinition(BoonId.OverclockCatch,  "SOLAR SNAP",       "PRE-HEATED",   "Wider Perfect Catch ring; Perfect Catch starts next throw at 2× heat.", "#F2E7D3"),
        };

        public static BoonDefinition Get(BoonId id)
        {
            for (int i = 0; i < All.Length; i++)
                if (All[i].Id == id) return All[i];
            return All[0];
        }
    }

    /// <summary>
    /// Persistent career bests & volume settings stored in PlayerPrefs.
    /// </summary>
    public static class SaveData
    {
        const string KeyBestScore = "RR_BestScore";
        const string KeyBestWave  = "RR_BestWave";
        const string KeyBestCombo = "RR_BestCombo";
        const string KeyTotalReaps = "RR_TotalReaps";
        const string KeyMusicVol  = "RR_MusicVol";
        const string KeySfxVol    = "RR_SfxVol";
        const string KeyVoiceVol  = "RR_VoiceVol";

        public static int BestScore  => PlayerPrefs.GetInt(KeyBestScore, 0);
        public static int BestWave   => PlayerPrefs.GetInt(KeyBestWave, 0);
        public static int BestCombo  => PlayerPrefs.GetInt(KeyBestCombo, 0);
        public static int TotalReaps => PlayerPrefs.GetInt(KeyTotalReaps, 0);

        public static float MusicVol
        {
            get => PlayerPrefs.GetFloat(KeyMusicVol, 0.72f);
            set { PlayerPrefs.SetFloat(KeyMusicVol, Mathf.Clamp01(value)); PlayerPrefs.Save(); }
        }

        public static float SfxVol
        {
            get => PlayerPrefs.GetFloat(KeySfxVol, 0.90f);
            set { PlayerPrefs.SetFloat(KeySfxVol, Mathf.Clamp01(value)); PlayerPrefs.Save(); }
        }

        public static float VoiceVol
        {
            get => PlayerPrefs.GetFloat(KeyVoiceVol, 0.95f);
            set { PlayerPrefs.SetFloat(KeyVoiceVol, Mathf.Clamp01(value)); PlayerPrefs.Save(); }
        }

        public static void RecordRun(int score, int wave, int bestCombo, int kills)
        {
            if (score > BestScore) PlayerPrefs.SetInt(KeyBestScore, score);
            if (wave > BestWave) PlayerPrefs.SetInt(KeyBestWave, wave);
            if (bestCombo > BestCombo) PlayerPrefs.SetInt(KeyBestCombo, bestCombo);
            PlayerPrefs.SetInt(KeyTotalReaps, TotalReaps + Mathf.Max(0, kills));
            PlayerPrefs.Save();
        }
    }
}
