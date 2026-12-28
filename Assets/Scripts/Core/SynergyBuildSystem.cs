using System;
using System.Collections.Generic;
using UnityEngine;

namespace RicochetReaper
{
    public enum UpgradeRarity
    {
        Common,
        Rare,
        Epic,
        Legendary
    }

    public enum UpgradeId
    {
        SunbladeVolley,
        ForgeHammerOrbit,
        ChainLightning,
        MeteorJudgment,
        BlackHoleTether,
        TwinEclipse,
        SizeTome,
        VelocityTome,
        CooldownTome,
        LuckMagnetTome,
        CritVampTome,
        ChaosTome
    }

    [Serializable]
    public struct UpgradeDef
    {
        public UpgradeId Id;
        public string Title;
        public string Tag;
        public string BaseDesc;
        public bool IsWeapon;
        public int MaxLevel;
        public string IconName;

        public UpgradeDef(UpgradeId id, string title, string tag, string desc, bool isWeapon, int maxLvl, string iconName)
        {
            Id = id; Title = title; Tag = tag; BaseDesc = desc; IsWeapon = isWeapon; MaxLevel = maxLvl; IconName = iconName;
        }
    }

    [Serializable]
    public struct RolledUpgrade
    {
        public UpgradeDef Def;
        public UpgradeRarity Rarity;
        public int NextLevel;
        public float ValueMultiplier;

        public Color RarityColor => Rarity switch
        {
            UpgradeRarity.Legendary => Palette.Hex("#FFD14B"),
            UpgradeRarity.Epic      => Palette.Hex("#FF8E47"),
            UpgradeRarity.Rare      => Palette.Hex("#43A6EC"),
            _                       => Palette.Hex("#E6DCC7")
        };

        public string RarityLabel => Rarity.ToString().ToUpperInvariant();
    }

    /// <summary>
    /// Megabonk-inspired stackable Weapon + Tome synergy engine with Luck-scaled Rarity rolls
    /// and explosive power spikes (giant blades, orbiting hammers, chain lightning, meteors, chaos!).
    /// </summary>
    public class SynergyBuildSystem : MonoBehaviour
    {
        public static SynergyBuildSystem Instance { get; private set; }

        public static readonly UpgradeDef[] Catalog =
        {
            new UpgradeDef(UpgradeId.SunbladeVolley,   "SUNBLADE VOLLEY",   "WEAPON", "+1 bouncing Chakram thrown per volley (multi-disc chaos!).", true,  5, "boon_twin_disc"),
            new UpgradeDef(UpgradeId.ForgeHammerOrbit, "FORGE HAMMERS",     "WEAPON", "Summons orbiting Sun Hammers that bonk hordes skyward!",      true,  6, "boon_mirror_walls"),
            new UpgradeDef(UpgradeId.ChainLightning,   "ARC LIGHTNING",     "WEAPON", "Banked hits chain lightning bolts across nearby foes!",       true,  6, "boon_lightning_tether"),
            new UpgradeDef(UpgradeId.MeteorJudgment,   "SKY METEOR",        "WEAPON", "Slams & 4x+ bank kills summon fiery sky meteors!",           true,  5, "boon_graze_nova"),
            new UpgradeDef(UpgradeId.BlackHoleTether,  "VORTEX TETHER",     "WEAPON", "Recall-slice pulls nearby foes into a kill pile!",            true,  5, "boon_magnetic"),
            new UpgradeDef(UpgradeId.TwinEclipse,      "ECHO SHARDS",       "WEAPON", "Throws extra echoing Sunblade shards in an angled fan!",        true,  4, "boon_prism_split"),
            new UpgradeDef(UpgradeId.SizeTome,         "TOME OF SIZE",      "TOME",   "+22% projectile, hammer, meteor & shockwave SIZE!",           false, 8, "boon_overclock"),
            new UpgradeDef(UpgradeId.VelocityTome,     "TOME OF WIND",      "TOME",   "+18% move speed, jump height & bunny-hop momentum cap!",      false, 8, "boon_frost_recall"),
            new UpgradeDef(UpgradeId.CooldownTome,     "TOME OF HASTE",     "TOME",   "+20% blade speed, hammer spin & faster dash/recall!",         false, 8, "boon_twin_disc"),
            new UpgradeDef(UpgradeId.LuckMagnetTome,   "TOME OF FORTUNE",   "TOME",   "+38% XP magnet radius, +28% gold & higher Legend odds!",      false, 8, "boon_magnetic"),
            new UpgradeDef(UpgradeId.CritVampTome,     "TOME OF BLOOD",     "TOME",   "+18% Crit (2.5x giant numbers!) + kill lifesteal!",           false, 8, "boon_vampiric"),
            new UpgradeDef(UpgradeId.ChaosTome,        "TOME OF CHAOS",     "TOME",   "+22% ALL DMG/SIZE/SPEED & +25% MORE enemy chaos & XP!",       false, 6, "boon_graze_nova"),
        };

        readonly Dictionary<UpgradeId, int> _levels = new();

        public int GetLevel(UpgradeId id) => _levels.TryGetValue(id, out int l) ? l : 0;
        public int TotalUpgradesTaken { get; private set; }

        // Derived live Megabonk multipliers (stack hilariously big!)
        public int ExtraVolleyDiscs  => GetLevel(UpgradeId.SunbladeVolley);
        public int OrbitHammerCount  => GetLevel(UpgradeId.ForgeHammerOrbit);
        public int ChainBounces      => GetLevel(UpgradeId.ChainLightning) > 0 ? 2 + GetLevel(UpgradeId.ChainLightning) * 2 : 0;
        public int MeteorLevel       => GetLevel(UpgradeId.MeteorJudgment);
        public int VortexLevel       => GetLevel(UpgradeId.BlackHoleTether);
        public int EchoShardLevel    => GetLevel(UpgradeId.TwinEclipse);

        public float SizeMultiplier      => 1f + GetLevel(UpgradeId.SizeTome) * 0.22f + GetLevel(UpgradeId.ChaosTome) * 0.14f;
        public float SpeedMultiplier     => 1f + GetLevel(UpgradeId.VelocityTome) * 0.18f + GetLevel(UpgradeId.ChaosTome) * 0.10f;
        public float HasteMultiplier     => 1f + GetLevel(UpgradeId.CooldownTome) * 0.20f + GetLevel(UpgradeId.ChaosTome) * 0.08f;
        public float DamageMultiplier    => 1f + GetLevel(UpgradeId.ChaosTome) * 0.24f + TotalUpgradesTaken * 0.04f;
        public float MagnetRadius        => 5.2f * (1f + GetLevel(UpgradeId.LuckMagnetTome) * 0.38f);
        public float LuckMultiplier      => 1f + GetLevel(UpgradeId.LuckMagnetTome) * 0.28f;
        public float GoldXpMultiplier    => 1f + GetLevel(UpgradeId.LuckMagnetTome) * 0.28f + GetLevel(UpgradeId.ChaosTome) * 0.25f;
        public float CritChance          => Mathf.Clamp01(0.08f + GetLevel(UpgradeId.CritVampTome) * 0.18f);
        public float ChaosDifficultyAdd  => GetLevel(UpgradeId.ChaosTome) * 0.25f;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        public void ResetBuild()
        {
            _levels.Clear();
            TotalUpgradesTaken = 0;
            // Start with 1 small orbiting hammer unlocked at Level 2? No, keep clean start at 0 so Lvl 1→2 feels huge!
            var h = FindAnyObjectByType<ForgeHammerWeapon>();
            h?.SyncCount(0);
        }

        public List<RolledUpgrade> RollChoices(int count, float extraLuck = 0f)
        {
            var pool = new List<UpgradeDef>();
            for (int i = 0; i < Catalog.Length; i++)
                if (GetLevel(Catalog[i].Id) < Catalog[i].MaxLevel)
                    pool.Add(Catalog[i]);
            if (pool.Count == 0)
                pool.AddRange(Catalog);

            var result = new List<RolledUpgrade>();
            for (int i = 0; i < count && pool.Count > 0; i++)
            {
                int idx = UnityEngine.Random.Range(0, pool.Count);
                var def = pool[idx];
                pool.RemoveAt(idx);
                var r = RollRarity(extraLuck);
                result.Add(new RolledUpgrade
                {
                    Def = def,
                    Rarity = r,
                    NextLevel = GetLevel(def.Id) + 1,
                    ValueMultiplier = r switch
                    {
                        UpgradeRarity.Legendary => 1.85f,
                        UpgradeRarity.Epic      => 1.45f,
                        UpgradeRarity.Rare      => 1.20f,
                        _                       => 1.0f
                    }
                });
            }
            return result;
        }

        UpgradeRarity RollRarity(float extraLuck)
        {
            float luck = LuckMultiplier + extraLuck;
            float roll = UnityEngine.Random.value;
            float leg  = Mathf.Clamp(0.055f * luck, 0.05f, 0.34f);
            float epic = Mathf.Clamp(0.16f  * luck, 0.14f, 0.42f);
            float rare = Mathf.Clamp(0.32f  * luck, 0.25f, 0.45f);
            if (roll < leg) return UpgradeRarity.Legendary;
            if (roll < leg + epic) return UpgradeRarity.Epic;
            if (roll < leg + epic + rare) return UpgradeRarity.Rare;
            return UpgradeRarity.Common;
        }

        public void ApplyUpgrade(RolledUpgrade rolled)
        {
            int cur = GetLevel(rolled.Def.Id);
            int grant = rolled.Rarity == UpgradeRarity.Legendary && !rolled.Def.IsWeapon ? 2 : 1;
            _levels[rolled.Def.Id] = Mathf.Min(rolled.Def.MaxLevel + 4, cur + grant);
            TotalUpgradesTaken += grant;

            // Sync live physical orbiting Forge-Hammers!
            if (rolled.Def.Id == UpgradeId.ForgeHammerOrbit || rolled.Def.Id == UpgradeId.SizeTome)
            {
                var hammers = FindAnyObjectByType<ForgeHammerWeapon>();
                if (hammers != null) hammers.SyncCount(OrbitHammerCount);
            }

            // Trigger Chaos Tome escalation immediately!
            if (rolled.Def.Id == UpgradeId.ChaosTome && ChaosDirector.Instance != null)
                ChaosDirector.Instance.AddChaosAltarStack(0.25f);

            // Visual celebratory feedback!
            var p = PlayerController.Instance;
            if (p != null)
            {
                p.PulseCatchFlash(rolled.RarityColor);
                VfxPool.Instance?.EmitRing(p.transform.position + Vector3.up * 0.3f, rolled.RarityColor, 0.5f, 5.5f * SizeMultiplier, 0.38f);
                VfxPool.Instance?.EmitSparks(p.transform.position + Vector3.up * 1.2f, rolled.RarityColor, 18, 13f, 0.36f);
                VfxPool.Instance?.SpawnPopup(p.transform.position + Vector3.up * 1.8f, $"{rolled.Def.Title} LV.{_levels[rolled.Def.Id]}!", rolled.RarityColor, 1.15f, 0.9f);
            }
        }
    }
}
