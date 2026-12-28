using System.Collections.Generic;
using UnityEngine;

namespace RicochetReaper
{
    public class ForgeHammerWeapon : MonoBehaviour
    {
        public GameObject hammerPrefab;
        readonly List<Transform> _hammers = new();
        readonly Dictionary<EnemyBase, float> _hitCooldowns = new();
        float _angle;

        public void SyncCount(int count)
        {
            while (_hammers.Count > count)
            {
                var last = _hammers[_hammers.Count - 1];
                if (last != null) Destroy(last.gameObject);
                _hammers.RemoveAt(_hammers.Count - 1);
            }
            while (_hammers.Count < count)
            {
                GameObject h = hammerPrefab != null
                    ? Instantiate(hammerPrefab, transform)
                    : GameObject.CreatePrimitive(PrimitiveType.Cube);
                h.name = $"OrbitHammer_{_hammers.Count}";
                foreach (var c in h.GetComponentsInChildren<Collider>(true)) Destroy(c);
                _hammers.Add(h.transform);
            }
        }

        void Update()
        {
            if (_hammers.Count == 0 || GameManager.Instance?.Phase != GamePhase.Playing) return;
            var p = PlayerController.Instance;
            if (p == null) return;
            var sys = SynergyBuildSystem.Instance;
            float size = sys != null ? sys.SizeMultiplier : 1f;
            float haste = sys != null ? sys.HasteMultiplier : 1f;
            float dmgMult = sys != null ? sys.DamageMultiplier : 1f;
            float radius = 3.2f + size * 0.9f;
            float dt = Time.deltaTime;
            _angle += 235f * haste * dt;

            for (int i = 0; i < _hammers.Count; i++)
            {
                float a = (_angle + i * (360f / _hammers.Count)) * Mathf.Deg2Rad;
                Vector3 pos = p.transform.position + new Vector3(Mathf.Cos(a) * radius, 1.35f, Mathf.Sin(a) * radius);
                var ht = _hammers[i];
                ht.position = pos;
                ht.rotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 90f);
                ht.localScale = Vector3.one * (0.95f * size);

                for (int ei = EnemyBase.ActiveEnemies.Count - 1; ei >= 0; ei--)
                {
                    var e = EnemyBase.ActiveEnemies[ei];
                    if (e == null || !e.IsAlive) continue;
                    if (_hitCooldowns.TryGetValue(e, out float ready) && Time.time < ready) continue;
                    if (Vector3.Distance(pos, e.transform.position + Vector3.up * 1f) <= 1.45f * size)
                    {
                        _hitCooldowns[e] = Time.time + 0.42f;
                        int dmg = Mathf.RoundToInt(3f * dmgMult);
                        e.TakeDamage(dmg, 1, pos, false);
                        VfxPool.Instance?.EmitSparks(pos, Palette.Bank2Gold, 8, 9f, 0.28f);
                    }
                }
            }
        }
    }
}
