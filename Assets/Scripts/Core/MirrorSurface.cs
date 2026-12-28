using System.Collections;
using UnityEngine;

namespace RicochetReaper
{
    /// <summary>
    /// Marks any angled mirror pillar, wall segment, or deflector wedge as a ricochet bounce surface.
    /// Flashes emissive rim on impact using MaterialPropertyBlock (zero material leaks!).
    /// </summary>
    public class MirrorSurface : MonoBehaviour
    {
        public bool isMirrorBonus = true;
        public float flashDuration = 0.22f;
        public Renderer[] flashRenderers;

        static readonly int PropFlashAmount = Shader.PropertyToID("_FlashAmount");
        static readonly int PropFlashColor  = Shader.PropertyToID("_FlashColor");

        MaterialPropertyBlock _mpb;
        Coroutine _flashCo;

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            if (flashRenderers == null || flashRenderers.Length == 0)
                flashRenderers = GetComponentsInChildren<Renderer>();
        }

        public void OnChakramBounce(Color bankColor)
        {
            if (_flashCo != null) StopCoroutine(_flashCo);
            _flashCo = StartCoroutine(FlashRoutine(bankColor));
        }

        IEnumerator FlashRoutine(Color bankColor)
        {
            float elapsed = 0f;
            const float dur = 0.16f;
            // Subtle warm bronze-amber rim pulse (max 0.20) — never bleaches masonry walls chalk-white!
            Color warm = Color.Lerp(bankColor, new Color(0.88f, 0.58f, 0.24f), 0.45f);
            Color hdr = new Color(warm.r * 1.15f, warm.g * 1.15f, warm.b * 1.15f, 1f);
            while (elapsed < dur)
            {
                float a = (1f - Ease.OutCubic(elapsed / dur)) * 0.20f;
                ApplyFlash(hdr, a);
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            ApplyFlash(hdr, 0f);
            _flashCo = null;
        }

        void ApplyFlash(Color col, float amount)
        {
            if (flashRenderers == null) return;
            for (int i = 0; i < flashRenderers.Length; i++)
            {
                var r = flashRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(PropFlashColor, col);
                _mpb.SetFloat(PropFlashAmount, amount);
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}
