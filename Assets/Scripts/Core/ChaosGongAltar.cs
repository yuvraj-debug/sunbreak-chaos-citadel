using UnityEngine;
using UnityEngine.InputSystem;

namespace RicochetReaper
{
    public class ChaosGongAltar : MonoBehaviour
    {
        public Transform gongDisc;
        public float interactRadius = 4.0f;
        public int TimesRung { get; private set; }
        float _cooldown;
        float _swing;

        void Awake()
        {
            if (gongDisc == null)
                foreach (var t in GetComponentsInChildren<Transform>(true))
                    if (t.name.Contains("Gong_Disc")) gongDisc = t;
        }

        void Update()
        {
            _cooldown = Mathf.Max(0f, _cooldown - Time.deltaTime);
            if (_swing > 0.01f && gongDisc != null)
            {
                _swing = Mathf.Lerp(_swing, 0f, Time.deltaTime * 4f);
                gongDisc.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 18f) * _swing * 22f, 0f, 0f);
            }
            if (_cooldown > 0f || GameManager.Instance?.Phase != GamePhase.Playing) return;

            var p = PlayerController.Instance;
            if (p == null) return;
            Vector3 d = p.transform.position - transform.position;
            bool close = new Vector2(d.x, d.z).magnitude <= interactRadius && Mathf.Abs(d.y) < 3.0f;
            var kb = Keyboard.current;
            if (close && kb != null && kb.eKey.wasPressedThisFrame) Ring();
        }

        public void Ring()
        {
            if (_cooldown > 0f) return;
            _cooldown = 12f;
            _swing = 1f;
            TimesRung++;
            ChaosDirector.Instance?.AddChaosAltarStack(0.30f);
            ChaosDirector.Instance?.TriggerSwarmEvent("BLOOD GONG SWARM!", 16);
            GameAudio.Instance?.PlayChaosGong();
            TimeAndJuiceManager.Instance?.Shake(0.75f);
            TimeAndJuiceManager.Instance?.RequestFlash(Palette.HeroCrimson, 0.35f, 0.25f);
            VfxPool.Instance?.EmitRing(transform.position + Vector3.up * 1.4f, Palette.HeroCrimson, 1f, 16f, 0.6f);
            VfxPool.Instance?.SpawnPopup(transform.position + Vector3.up * 3.5f, $"CHAOS +{TimesRung * 30}%! +65% LOOT!", Palette.HeroCrimson, 1.35f, 1.3f);
            GameManager.Instance?.ShowBannerExternal($"CHAOS SURGE  ×{1 + TimesRung * 0.3f:0.0}!", Palette.HeroCrimson);
        }
    }
}
