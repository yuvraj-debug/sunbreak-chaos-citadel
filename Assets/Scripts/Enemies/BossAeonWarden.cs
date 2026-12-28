using System.Collections.Generic;
using UnityEngine;

namespace RicochetReaper
{
    /// <summary>
    /// COLOSSAL BOSS: THE AEON WARDEN!
    /// Appears on Wave 4 (Mk.I) and Wave 8 (Apex Mk.II).
    /// </summary>
    public class BossAeonWarden : EnemyBase
    {
        public BossShieldPlate[] shieldPlates;
        Quaternion[] _shieldBaseRots;
        public bool IsPhase2 { get; private set; }
        public int BossTier = 1;

        Transform _core, _halo, _wingL, _wingR;
        float _orbitAngle;
        float _patternTimer = 2.0f;
        int _patternIndex;
        float _animPhase;

        protected override void Awake()
        {
            displayName = BossTier >= 2 ? "AEON WARDEN APEX" : "AEON WARDEN";
            maxHp = BossTier >= 2 ? 44 : 28;
            scoreValue = BossTier >= 2 ? 5000 : 2500;
            moveSpeed = 2.2f;
            base.Awake();

            var plates = new List<BossShieldPlate>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Warden_Core") _core = t;
                else if (t.name == "Warden_Halo") _halo = t;
                else if (t.name == "Warden_Wing_L") _wingL = t;
                else if (t.name == "Warden_Wing_R") _wingR = t;
                else if (t.name.StartsWith("Warden_Shield_"))
                {
                    var col = t.GetComponent<Collider>();
                    if (col == null)
                    {
                        var bc = t.gameObject.AddComponent<BoxCollider>();
                        bc.size = new Vector3(1.8f, 2.8f, 0.7f);
                    }
                    var sp = t.gameObject.GetComponent<BossShieldPlate>() ?? t.gameObject.AddComponent<BossShieldPlate>();
                    sp.ownerBoss = this;
                    sp.hp = 2;
                    plates.Add(sp);
                }
            }
            if (bodyRenderers != null)
            {
                // Distinct blazing turquoise-cyan furnace core weak-point (instant complement vs crimson armor shields!)
                if (_core != null)
                {
                    var coreMr = _core.GetComponentInChildren<Renderer>();
                    if (coreMr != null)
                    {
                        var cMat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"));
                        var cyanHot = new Color(0.32f, 2.25f, 2.65f, 1f);
                        cMat.color = cyanHot;
                        if (cMat.HasProperty("_BaseColor")) cMat.SetColor("_BaseColor", cyanHot);
                        coreMr.sharedMaterial = cMat;
                    }
                    if (_core.GetComponent<Light>() == null)
                    {
                        var l = _core.gameObject.AddComponent<Light>();
                        l.type = LightType.Point;
                        l.color = new Color(0.24f, 0.90f, 1.0f);
                        l.intensity = 9.5f;
                        l.range = 9.5f;
                    }
                }
            }
            shieldPlates = plates.ToArray();
            _shieldBaseRots = new Quaternion[shieldPlates.Length];
            for (int i = 0; i < shieldPlates.Length; i++)
                _shieldBaseRots[i] = shieldPlates[i].transform.localRotation;
        }

        public void ConfigureTier(int tier)
        {
            BossTier = tier;
            displayName = tier >= 2 ? "AEON WARDEN APEX" : "AEON WARDEN";
            maxHp = tier >= 2 ? 44 : 28;
            currentHp = maxHp;
            scoreValue = tier >= 2 ? 5000 : 2500;
            if (shieldPlates != null)
                foreach (var sp in shieldPlates) sp?.Restore(tier >= 2 ? 3 : 2);
        }

        protected override void TickAI(float dt)
        {
            _animPhase += dt;
            if (!IsPhase2 && currentHp <= maxHp * 0.5f)
            {
                IsPhase2 = true;
                TimeAndJuiceManager.Instance?.RequestFlash(Palette.EnemyThreat, 0.35f, 0.25f);
                TimeAndJuiceManager.Instance?.Shake(0.65f);
                VfxPool.Instance?.EmitRing(transform.position + Vector3.up * 1.5f, Palette.EnemyThreat, 1f, 12f, 0.48f);
                VfxPool.Instance?.SpawnPopup(transform.position + Vector3.up * 2.5f, "PHASE II OVERDRIVE!", Palette.EnemyThreat, 1.5f, 1.1f);
                if (shieldPlates != null)
                    foreach (var sp in shieldPlates) sp?.Restore(2);
            }

            float spinRate = IsPhase2 ? 68f : 42f;
            _orbitAngle += spinRate * dt;
            if (shieldPlates != null)
            {
                for (int i = 0; i < shieldPlates.Length; i++)
                {
                    var sp = shieldPlates[i];
                    if (sp == null || !sp.IsActive) continue;
                    float step = 360f / Mathf.Max(1, shieldPlates.Length);
                    float ang = (_orbitAngle + i * step) * Mathf.Deg2Rad;
                    float r = 2.85f;
                    sp.transform.localPosition = new Vector3(Mathf.Cos(ang) * r, 2.2f + Mathf.Sin(_animPhase * 2.5f + i) * 0.15f, Mathf.Sin(ang) * r);
                    Quaternion baseR = (_shieldBaseRots != null && i < _shieldBaseRots.Length) ? _shieldBaseRots[i] : Quaternion.Euler(-90f, 0f, 0f);
                    sp.transform.localRotation = Quaternion.AngleAxis(-ang * Mathf.Rad2Deg + 90f, Vector3.up) * baseR;
                }
            }

            if (_core != null) _core.Rotate(Vector3.up, (IsPhase2 ? 220f : 120f) * dt, Space.World);
            if (_halo != null) _halo.Rotate(Vector3.forward, (IsPhase2 ? -95f : -45f) * dt, Space.Self);
            float flap = Mathf.Sin(_animPhase * (IsPhase2 ? 3.8f : 2.1f)) * 11f;
            if (_wingL != null) _wingL.localRotation = Quaternion.Euler(0f, flap, 0f);
            if (_wingR != null) _wingR.localRotation = Quaternion.Euler(0f, -flap, 0f);

            Vector3 desired = new Vector3(Mathf.Sin(_animPhase * 0.42f) * 5.2f, 0f, 3.0f + Mathf.Sin(_animPhase * 0.84f) * 2.6f);
            transform.position = Vector3.Lerp(transform.position, desired, dt * 1.1f);
            FaceDirection(FlatToPlayer(), 3.2f, dt);

            _patternTimer -= dt;
            if (_patternTimer <= 0f)
            {
                _patternIndex = (_patternIndex + 1) % 3;
                if (_patternIndex == 0)
                {
                    FireRadialBarrage(IsPhase2 ? 10 : 7);
                    _patternTimer = IsPhase2 ? 2.4f : 3.2f;
                }
                else if (_patternIndex == 1)
                {
                    FireAimedFan(IsPhase2 ? 5 : 3);
                    _patternTimer = IsPhase2 ? 2.0f : 2.8f;
                }
                else
                {
                    GameManager.Instance?.SpawnBossAdds(IsPhase2 ? 3 : 2, transform.position);
                    VfxPool.Instance?.EmitRing(transform.position + Vector3.up * 1.2f, Palette.Bank0Amber, 0.8f, 7.5f, 0.35f);
                    _patternTimer = IsPhase2 ? 3.0f : 3.8f;
                }
            }
        }

        void FireRadialBarrage(int count)
        {
            GameAudio.Instance?.PlayPrismFire();
            float offset = _animPhase * 35f;
            for (int i = 0; i < count; i++)
            {
                float a = (offset + (360f / count) * i) * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                SpawnOrb(transform.position + dir * 2.1f, dir, IsPhase2 ? 12.2f : 9.8f);
            }
        }

        void FireAimedFan(int count)
        {
            GameAudio.Instance?.PlayPrismFire();
            Vector3 center = FlatToPlayer().normalized;
            float spread = 16f;
            int half = count / 2;
            for (int i = -half; i <= half; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, i * spread, 0f) * center;
                SpawnOrb(transform.position + dir * 2.0f, dir, IsPhase2 ? 14.5f : 12.0f);
            }
        }

        void SpawnOrb(Vector3 pos, Vector3 dir, float speed)
        {
            var root = new GameObject("WardenOrb");
            root.transform.position = pos;

            // Outer glowing crimson aura shell
            var halo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            halo.name = "OrbHalo";
            halo.transform.SetParent(root.transform, false);
            halo.transform.localScale = Vector3.one * 0.72f;
            var hCol = halo.GetComponent<Collider>();
            if (hCol != null) Destroy(hCol);
            var hMr = halo.GetComponent<MeshRenderer>();
            if (hMr != null)
            {
                var hMat = new Material(Shader.Find("Sprites/Default"));
                hMat.color = new Color(0.95f, 0.20f, 0.14f, 0.58f);
                hMr.sharedMaterial = hMat;
                hMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // Inner blazing amber-gold molten core
            var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "OrbCore";
            core.transform.SetParent(root.transform, false);
            core.transform.localScale = Vector3.one * 0.42f;
            var cCol = core.GetComponent<Collider>();
            if (cCol != null) Destroy(cCol);
            var cMr = core.GetComponent<MeshRenderer>();
            if (cMr != null)
            {
                var cMat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"));
                var hot = new Color(2.6f, 1.85f, 0.55f, 1f);
                cMat.color = hot;
                if (cMat.HasProperty("_BaseColor")) cMat.SetColor("_BaseColor", hot);
                cMr.sharedMaterial = cMat;
                cMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // Fiery short tail so projectiles read as blazing solar bolts, never flat red dots!
            var tr = root.AddComponent<TrailRenderer>();
            tr.time = 0.22f;
            tr.startWidth = 0.44f;
            tr.endWidth = 0.04f;
            tr.minVertexDistance = 0.12f;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var trMat = new Material(Shader.Find("Sprites/Default"));
            tr.sharedMaterial = trMat;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Palette.Bank2Gold, 0f), new GradientColorKey(Palette.EnemyThreat, 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            tr.colorGradient = grad;

            var sc = root.AddComponent<SphereCollider>();
            sc.isTrigger = true;
            sc.radius = 0.36f;

            var p = root.AddComponent<EnemyProjectile>();
            p.hitRadius = 0.42f;
            p.Launch(pos, dir, speed, 5.2f);
        }

        protected override void Die(int bankLevel, Vector3 hitPoint, bool isRecall)
        {
            VfxPool.Instance?.EmitMilestoneConfetti(transform.position + Vector3.up * 2f, 60);
            VfxPool.Instance?.EmitRing(transform.position + Vector3.up * 0.5f, Palette.Bank2Gold, 1f, 16f, 0.58f);
            TimeAndJuiceManager.Instance?.RequestFlash(Palette.Bank3Supernova, 0.5f, 0.32f);
            TimeAndJuiceManager.Instance?.TriggerHitStop(0.11f);
            GameAudio.Instance?.Announce(AnnouncerLine.BossDefeated, 5, 0.1f);
            base.Die(bankLevel, hitPoint, isRecall);
        }
    }
}
