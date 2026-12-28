using UnityEngine;

namespace RicochetReaper
{
    public class ChargeShrine : MonoBehaviour
    {
        public Transform haloRing;
        public Transform progressRing;
        public float chargeDuration = 4.5f;
        public float radius = 4.4f;
        public bool IsComplete { get; private set; }
        public float Progress { get; private set; }

        void Awake()
        {
            if (haloRing == null)
                foreach (var t in GetComponentsInChildren<Transform>(true))
                    if (t.name.Contains("HaloRing")) haloRing = t;
        }

        void Update()
        {
            if (haloRing != null)
                haloRing.Rotate(Vector3.up, (IsComplete ? 35f : 90f + Progress * 240f) * Time.deltaTime, Space.World);
            if (IsComplete || GameManager.Instance?.Phase != GamePhase.Playing) return;

            var p = PlayerController.Instance;
            if (p == null) return;
            Vector3 d = p.transform.position - transform.position;
            bool inside = new Vector2(d.x, d.z).magnitude <= radius && Mathf.Abs(d.y) < 3.0f;

            if (inside)
            {
                Progress = Mathf.Clamp01(Progress + Time.deltaTime / chargeDuration);
                if (progressRing != null)
                    progressRing.localScale = Vector3.one * Mathf.Lerp(radius * 2f, 1.2f, Progress);
                if (Progress >= 1f) Complete(p);
            }
        }

        void Complete(PlayerController p)
        {
            IsComplete = true;
            if (progressRing != null) progressRing.gameObject.SetActive(false);
            GameAudio.Instance?.PlayShrineComplete();
            TimeAndJuiceManager.Instance?.Shake(0.55f);
            TimeAndJuiceManager.Instance?.RequestFlash(Palette.Hex("#3CE6FF"), 0.30f, 0.25f);
            VfxPool.Instance?.EmitRing(transform.position + Vector3.up * 0.4f, Palette.Hex("#3CE6FF"), 1f, 12f, 0.55f);
            VfxPool.Instance?.SpawnPopup(transform.position + Vector3.up * 3f, "SHRINE CHARGED! CHEST!", Palette.Bank2Gold, 1.3f, 1.2f);
            p.Heal(2);

            for (int i = EnemyBase.ActiveEnemies.Count - 1; i >= 0; i--)
            {
                var e = EnemyBase.ActiveEnemies[i];
                if (e != null && Vector3.Distance(e.transform.position, transform.position) < 9.5f)
                    e.TakeDamage(35, 3, transform.position, false);
            }
            ChaosDirector.Instance?.SpawnTreasureChestAt(transform.position + transform.forward * 2.8f, true);
        }
    }
}
