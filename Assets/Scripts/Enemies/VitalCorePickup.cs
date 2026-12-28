using UnityEngine;

namespace RicochetReaper
{
    public class VitalCorePickup : MonoBehaviour
    {
        public float lifetime = 14f;
        public float magnetRadius = 4.6f;

        Transform _crystal, _ringA, _ringB;
        float _age;

        void Awake()
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name.Contains("Crystal")) _crystal = t;
                else if (t.name.Contains("RingA")) _ringA = t;
                else if (t.name.Contains("RingB")) _ringB = t;
            }
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Phase != GamePhase.Playing) return;

            _age += Time.deltaTime;
            if (_age >= lifetime) { Destroy(gameObject); return; }

            if (_crystal != null) _crystal.Rotate(Vector3.up, 110f * Time.deltaTime, Space.World);
            if (_ringA != null) _ringA.Rotate(Vector3.right, 160f * Time.deltaTime, Space.Self);
            if (_ringB != null) _ringB.Rotate(Vector3.forward, 130f * Time.deltaTime, Space.Self);

            Vector3 p = transform.position;
            p.y = 0.72f + Mathf.Sin(_age * 3.8f) * 0.16f;
            transform.position = p;

            var player = PlayerController.Instance;
            if (player == null) return;
            Vector3 to = player.transform.position - transform.position;
            to.y = 0f;
            float d = to.magnitude;
            if (d < magnetRadius)
            {
                transform.position += to.normalized * (11f * Time.deltaTime);
            }
            if (d < 1.1f)
            {
                player.Heal(1);
                player.AddOverdrive(16f);
                GameAudio.Instance?.PlayPickup();
                VfxPool.Instance?.EmitRing(transform.position, Palette.VitalEmerald, 0.35f, 2.8f, 0.28f);
                VfxPool.Instance?.EmitSparks(transform.position, Palette.VitalEmerald, 14, 9f, 0.32f);
                Destroy(gameObject);
            }
        }
    }
}
