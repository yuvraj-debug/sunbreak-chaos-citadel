using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace RicochetReaper
{
    /// <summary>
    /// Pooled palette-faithful VFX & floating combat popup manager.
    /// Zero Instantiate/Destroy churn during hectic ricochet chains!
    /// </summary>
    public class VfxPool : MonoBehaviour
    {
        public static VfxPool Instance { get; private set; }

        [Header("Textures")]
        public Texture2D glowTex;
        public Texture2D ringTex;
        public Texture2D sparkTex;
        public Texture2D dustTex;
        public Texture2D slashTex;
        public Texture2D petalTex;
        public Texture2D scorchTex;

        ParticleSystem _windPetals;
        readonly Queue<GameObject> _scorchPool = new();
        readonly List<GameObject> _activeScorches = new();
        Material _scorchMatShared;

        [Header("Materials")]
        public Material additiveMatTemplate;
        public Material alphaMatTemplate;

        ParticleSystem _sparkBurst;
        ParticleSystem _confettiBurst;
        ParticleSystem _dustBurst;
        ParticleSystem _ambientMotes;

        readonly Queue<RingEffect> _rings = new();
        readonly List<RingEffect> _activeRings = new();
        readonly Queue<TextMeshPro> _popups = new();
        readonly List<PopupItem> _activePopups = new();

        Material _ringMatShared;
        Material _slashMatShared;

        class RingEffect
        {
            public GameObject go;
            public MeshRenderer mr;
            public MaterialPropertyBlock mpb;
            public float elapsed;
            public float duration;
            public float startScale;
            public float endScale;
            public Color color;
        }

        class PopupItem
        {
            public TextMeshPro tmp;
            public float elapsed;
            public float duration;
            public Vector3 startPos;
            public float rise;
            public Color color;
            public float baseScale;
        }

        static readonly int PropColor = Shader.PropertyToID("_BaseColor");
        static readonly int PropTint  = Shader.PropertyToID("_Color");

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            BuildSharedMaterials();
            BuildParticleSystems();
            PrewarmRings(16);
            PrewarmPopups(20);
        }

        Material MakeParticleMat(Texture2D tex, bool additive)
        {
            Shader sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var mat = new Material(sh);
            if (tex != null)
            {
                mat.mainTexture = tex;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            }
            if (additive && mat.HasProperty("_Blend"))
            {
                mat.SetFloat("_Blend", 2f);
            }
            return mat;
        }

        void BuildSharedMaterials()
        {
            Shader unlitSh = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlitSh == null) unlitSh = Shader.Find("Sprites/Default");

            _ringMatShared = new Material(unlitSh);
            if (ringTex != null)
            {
                _ringMatShared.mainTexture = ringTex;
                if (_ringMatShared.HasProperty("_BaseMap")) _ringMatShared.SetTexture("_BaseMap", ringTex);
            }
            SetTransparent(_ringMatShared);

            _slashMatShared = new Material(unlitSh);
            if (slashTex != null)
            {
                _slashMatShared.mainTexture = slashTex;
                if (_slashMatShared.HasProperty("_BaseMap")) _slashMatShared.SetTexture("_BaseMap", slashTex);
            }
            SetTransparent(_slashMatShared);
        }

        static void SetTransparent(Material m)
        {
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            if (m.HasProperty("_ZWrite")) m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
        }

        ParticleSystem CreatePS(string name, Material mat, int maxParticles, float lifetime, float speed, float size, float gravity, bool worldSpace = true, bool stretch = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = maxParticles;
            main.startLifetime = lifetime;
            main.startSpeed = speed;
            main.startSize = size;
            main.gravityModifier = gravity;
            main.simulationSpace = worldSpace ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.useUnscaledTime = true;

            var emission = ps.emission;
            emission.enabled = false;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Palette.Bank3Supernova, 0f), new GradientColorKey(Palette.Bank1Cyan, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            col.color = grad;

            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.35f, 0.85f),
                new Keyframe(1f, 0f)
            ));

            var ren = ps.GetComponent<ParticleSystemRenderer>();
            ren.material = mat;
            ren.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ren.receiveShadows = false;
            if (stretch)
            {
                ren.renderMode = ParticleSystemRenderMode.Stretch;
                ren.lengthScale = 2.6f;
                ren.velocityScale = 0.08f;
            }
            return ps;
        }

        void BuildParticleSystems()
        {
            var sparkMat = MakeParticleMat(sparkTex != null ? sparkTex : glowTex, true);
            var dustMat  = MakeParticleMat(dustTex != null ? dustTex : glowTex, false);
            var moteMat  = MakeParticleMat(glowTex, true);

            _sparkBurst = CreatePS("PS_Sparks", sparkMat, 220, 0.42f, 11f, 0.38f, 0.9f, true, true);
            _confettiBurst = CreatePS("PS_Confetti", sparkMat, 260, 0.85f, 13f, 0.44f, 1.35f, true, false);
            _dustBurst = CreatePS("PS_Dust", dustMat, 120, 0.48f, 4.2f, 0.85f, -0.15f, true, false);

            // Ambient warm golden sunset dust motes across the arena!
            _ambientMotes = CreatePS("PS_AmbientMotes", moteMat, 40, 6.0f, 0.45f, 0.22f, -0.02f, true, false);
            var amMain = _ambientMotes.main;
            amMain.loop = true;
            amMain.playOnAwake = true;
            amMain.startColor = Palette.WithAlpha(Palette.Bank0Amber, 0.38f);
            amMain.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.32f);
            amMain.useUnscaledTime = false;
            var amEm = _ambientMotes.emission;
            amEm.enabled = true;
            amEm.rateOverTime = 6.5f;
            var amShape = _ambientMotes.shape;
            amShape.enabled = true;
            amShape.shapeType = ParticleSystemShapeType.Box;
            amShape.scale = new Vector3(28f, 8f, 28f);
            _ambientMotes.transform.position = new Vector3(0f, 4.5f, 0f);
            _ambientMotes.Play();

            // Wind-swept drifting Crimson Maple Petals across the sunlit courtyard!
            var petalMat = MakeParticleMat(petalTex != null ? petalTex : sparkTex, false);
            _windPetals = CreatePS("PS_WindPetals", petalMat, 90, 8.5f, 2.2f, 0.24f, 0.08f, true, false);
            var wpMain = _windPetals.main;
            wpMain.loop = true;
            wpMain.playOnAwake = true;
            wpMain.startColor = new ParticleSystem.MinMaxGradient(Palette.HeroCrimson, Palette.WithAlpha(Palette.Bank1Cyan, 0.85f));
            wpMain.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
            wpMain.useUnscaledTime = true;
            var wpEm = _windPetals.emission;
            wpEm.enabled = true;
            wpEm.rateOverTime = 11f;
            var wpShape = _windPetals.shape;
            wpShape.enabled = true;
            wpShape.shapeType = ParticleSystemShapeType.Box;
            wpShape.scale = new Vector3(4f, 9f, 34f);
            var wpVel = _windPetals.velocityOverLifetime;
            wpVel.enabled = true;
            wpVel.x = new ParticleSystem.MinMaxCurve(3.4f, 5.2f);
            wpVel.y = new ParticleSystem.MinMaxCurve(-1.1f, -0.4f);
            wpVel.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
            var wpRot = _windPetals.rotationOverLifetime;
            wpRot.enabled = true;
            wpRot.z = new ParticleSystem.MinMaxCurve(-180f * Mathf.Deg2Rad, 180f * Mathf.Deg2Rad);
            _windPetals.transform.position = new Vector3(-20f, 5.8f, 0f);
            _windPetals.Play();

            Shader scSh = Shader.Find("Sprites/Default");
            _scorchMatShared = new Material(scSh);
            if (scorchTex != null) _scorchMatShared.mainTexture = scorchTex;
            _scorchMatShared.color = Palette.WithAlpha(Palette.ObsidianDark, 0.55f);
        }

        public void SpawnScorchDecal(Vector3 pos)
        {
            GameObject d;
            if (_activeScorches.Count >= 24)
            {
                d = _activeScorches[0];
                _activeScorches.RemoveAt(0);
            }
            else if (_scorchPool.Count > 0)
            {
                d = _scorchPool.Dequeue();
            }
            else
            {
                d = GameObject.CreatePrimitive(PrimitiveType.Quad);
                d.name = "ScorchDecal";
                Destroy(d.GetComponent<Collider>());
                d.transform.SetParent(transform, false);
                d.transform.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
                var mr = d.GetComponent<MeshRenderer>();
                mr.sharedMaterial = _scorchMatShared;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            d.transform.position = new Vector3(pos.x, 0.03f, pos.z);
            d.transform.localScale = Vector3.one * Random.Range(1.8f, 2.7f);
            d.SetActive(true);
            _activeScorches.Add(d);
        }

        void PrewarmRings(int count)
        {
            for (int i = 0; i < count; i++) _rings.Enqueue(CreateRing());
        }

        RingEffect CreateRing()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "VFX_Ring";
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _ringMatShared;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.SetActive(false);
            return new RingEffect { go = go, mr = mr, mpb = new MaterialPropertyBlock() };
        }

        void PrewarmPopups(int count)
        {
            for (int i = 0; i < count; i++) _popups.Enqueue(CreatePopup());
        }

        TextMeshPro CreatePopup()
        {
            var go = new GameObject("VFX_Popup");
            go.transform.SetParent(transform, false);
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontSize = 6.2f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.outlineWidth = 0.24f;
            tmp.outlineColor = new Color32(14, 17, 26, 255);
            go.SetActive(false);
            return tmp;
        }

        public void EmitSparks(Vector3 pos, Color color, int count = 12, float speed = 10f, float size = 0.34f, Vector3? normal = null)
        {
            if (_sparkBurst == null) return;
            var ep = new ParticleSystem.EmitParams
            {
                position = pos,
                startColor = new Color(color.r * 1.3f, color.g * 1.3f, color.b * 1.3f, 1f),
                startSize = size,
                applyShapeToPosition = false
            };
            Vector3 bias = normal.HasValue ? normal.Value.normalized : Vector3.up;
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = (Random.insideUnitSphere + bias * 0.9f).normalized;
                ep.velocity = dir * (speed * Random.Range(0.45f, 1.35f));
                ep.startLifetime = Random.Range(0.22f, 0.45f);
                _sparkBurst.Emit(ep, 1);
            }
        }

        public void EmitKillBurst(Vector3 pos, Color color, int count = 26)
        {
            EmitSparks(pos, color, count, 14f, 0.45f, Vector3.up);
            EmitRing(pos + Vector3.up * 0.08f, color, 0.6f, 4.4f, 0.34f);
            EmitDust(pos, Palette.EnemySlate, 6, 0.9f);
        }

        public void EmitMilestoneConfetti(Vector3 pos, int count = 38)
        {
            if (_confettiBurst == null) return;
            Color[] colors = { Palette.Bank0Amber, Palette.Bank1Cyan, Palette.Bank2Gold, Palette.Bank3Supernova };
            for (int i = 0; i < count; i++)
            {
                var c = colors[i % colors.Length];
                Vector2 circle = Random.insideUnitCircle * 0.7f;
                Vector3 vel = new Vector3(circle.x * 11f, Random.Range(7f, 15f), circle.y * 11f);
                var ep = new ParticleSystem.EmitParams
                {
                    position = pos + Vector3.up * 0.8f,
                    velocity = vel,
                    startColor = c,
                    startSize = Random.Range(0.28f, 0.56f),
                    startLifetime = Random.Range(0.6f, 1.15f)
                };
                _confettiBurst.Emit(ep, 1);
            }
        }

        public void EmitDust(Vector3 pos, Color color, int count = 4, float size = 0.75f)
        {
            if (_dustBurst == null) return;
            for (int i = 0; i < count; i++)
            {
                Vector3 offset = new Vector3(Random.Range(-0.4f, 0.4f), 0.1f, Random.Range(-0.4f, 0.4f));
                Vector3 vel = new Vector3(offset.x * 3.5f, Random.Range(0.6f, 2.0f), offset.z * 3.5f);
                var ep = new ParticleSystem.EmitParams
                {
                    position = pos + offset,
                    velocity = vel,
                    startColor = Palette.WithAlpha(color, 0.55f),
                    startSize = size * Random.Range(0.75f, 1.25f),
                    startLifetime = Random.Range(0.28f, 0.48f)
                };
                _dustBurst.Emit(ep, 1);
            }
        }

        public void EmitRing(Vector3 pos, Color color, float startScale, float endScale, float duration = 0.32f)
        {
            RingEffect r = _rings.Count > 0 ? _rings.Dequeue() : CreateRing();
            r.go.transform.position = new Vector3(pos.x, Mathf.Max(0.08f, pos.y), pos.z);
            r.go.transform.localScale = Vector3.one * startScale;
            r.elapsed = 0f;
            r.duration = duration;
            r.startScale = startScale;
            r.endScale = endScale;
            r.color = color;
            r.go.SetActive(true);
            _activeRings.Add(r);
        }

        public void SpawnPopup(Vector3 pos, string text, Color color, float scale = 1f, float duration = 0.62f)
        {
            var cam = Camera.main;
            if (cam == null) return;
            // Cap active popups cleanly so screen never becomes unreadable spam!
            if (_activePopups.Count >= 2)
            {
                var oldest = _activePopups[0];
                oldest.tmp.gameObject.SetActive(false);
                _popups.Enqueue(oldest.tmp);
                _activePopups.RemoveAt(0);
            }

            // Clamp world spawn into safe inner arena band & lift toward camera so popups NEVER clip behind banners/walls!
            Vector3 vp = cam.WorldToViewportPoint(pos + Vector3.up * 1.4f);
            vp.x = Mathf.Clamp(vp.x, 0.26f, 0.72f);
            vp.y = Mathf.Clamp(vp.y, 0.28f, 0.66f);
            vp.z = 6.2f;
            Vector3 safePos = cam.ViewportToWorldPoint(vp);

            TextMeshPro tmp = _popups.Count > 0 ? _popups.Dequeue() : CreatePopup();
            tmp.sortingOrder = 500;
            tmp.text = text;
            tmp.color = color;
            tmp.transform.position = safePos;
            float s = Mathf.Clamp(scale * 0.42f, 0.34f, 0.56f);
            tmp.transform.localScale = Vector3.one * s;
            tmp.transform.rotation = cam.transform.rotation;
            tmp.gameObject.SetActive(true);
            _activePopups.Add(new PopupItem
            {
                tmp = tmp,
                elapsed = 0f,
                duration = duration,
                startPos = safePos,
                rise = 0.9f,
                color = color,
                baseScale = s
            });
        }

        public void ClearTransient()
        {
            for (int i = _activeRings.Count - 1; i >= 0; i--)
            {
                _activeRings[i].go.SetActive(false);
                _rings.Enqueue(_activeRings[i]);
            }
            _activeRings.Clear();

            for (int i = _activePopups.Count - 1; i >= 0; i--)
            {
                _activePopups[i].tmp.gameObject.SetActive(false);
                _popups.Enqueue(_activePopups[i].tmp);
            }
            _activePopups.Clear();

            for (int i = _activeScorches.Count - 1; i >= 0; i--)
            {
                _activeScorches[i].SetActive(false);
                _scorchPool.Enqueue(_activeScorches[i]);
            }
            _activeScorches.Clear();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            var cam = Camera.main;

            for (int i = _activeRings.Count - 1; i >= 0; i--)
            {
                var r = _activeRings[i];
                r.elapsed += dt;
                float t = Mathf.Clamp01(r.elapsed / r.duration);
                float e = Ease.OutCubic(t);
                r.go.transform.localScale = Vector3.one * Mathf.Lerp(r.startScale, r.endScale, e);
                Color c = Palette.WithAlpha(r.color, (1f - t) * 0.95f);
                Color hdr = new Color(c.r * 1.8f, c.g * 1.8f, c.b * 1.8f, c.a);
                r.mr.GetPropertyBlock(r.mpb);
                r.mpb.SetColor(PropColor, hdr);
                r.mpb.SetColor(PropTint, hdr);
                r.mr.SetPropertyBlock(r.mpb);

                if (t >= 1f)
                {
                    r.go.SetActive(false);
                    _rings.Enqueue(r);
                    _activeRings.RemoveAt(i);
                }
            }

            for (int i = _activePopups.Count - 1; i >= 0; i--)
            {
                var p = _activePopups[i];
                p.elapsed += dt;
                float t = Mathf.Clamp01(p.elapsed / p.duration);
                float popScale = t < 0.22f ? Ease.OutBack(t / 0.22f) : Mathf.Lerp(1f, 0.72f, (t - 0.22f) / 0.78f);
                p.tmp.transform.localScale = Vector3.one * (p.baseScale * popScale);
                p.tmp.transform.position = p.startPos + Vector3.up * (p.rise * Ease.OutCubic(t));
                if (cam != null) p.tmp.transform.rotation = cam.transform.rotation;
                p.tmp.color = Palette.WithAlpha(p.color, t < 0.55f ? 1f : 1f - (t - 0.55f) / 0.45f);

                if (t >= 1f)
                {
                    p.tmp.gameObject.SetActive(false);
                    _popups.Enqueue(p.tmp);
                    _activePopups.RemoveAt(i);
                }
            }
        }
    }
}
