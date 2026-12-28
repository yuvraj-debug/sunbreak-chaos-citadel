using UnityEngine;

namespace RicochetReaper
{
    /// <summary>
    /// Hostile plasma orb or sniper lance. Supports Razor Graze when hero dashes past it!
    /// </summary>
    public class EnemyProjectile : MonoBehaviour
    {
        public Vector3 direction = Vector3.forward;
        public float speed = 13.5f;
        public float life = 4.2f;
        public float hitRadius = 0.45f;
        public bool stopsAtPillars = true;

        bool _grazed;

        public void Launch(Vector3 pos, Vector3 dir, float spd, float lifeTime = 4.2f)
        {
            transform.position = new Vector3(pos.x, 1.05f, pos.z);
            direction = new Vector3(dir.x, 0f, dir.z).normalized;
            speed = spd;
            life = lifeTime;
            if (direction.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Phase != GamePhase.Playing) return;

            float dt = Time.deltaTime;
            life -= dt;
            if (life <= 0f) { Destroy(gameObject); return; }

            float step = speed * dt;
            if (stopsAtPillars && Physics.Raycast(transform.position, direction, out RaycastHit hit, step + 0.25f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<MirrorSurface>() != null)
                {
                    VfxPool.Instance?.EmitSparks(hit.point, Palette.EnemyThreat, 6, 7f, 0.22f, hit.normal);
                    Destroy(gameObject);
                    return;
                }
            }

            transform.position += direction * step;

            var player = PlayerController.Instance;
            if (player != null)
            {
                Vector3 toP = player.transform.position - transform.position;
                toP.y = 0f;
                float d = toP.magnitude;
                if (d < hitRadius + 0.55f)
                {
                    if (player.IsDashing)
                    {
                        if (!_grazed)
                        {
                            _grazed = true;
                            player.TriggerRazorGraze(transform.position);
                        }
                    }
                    else
                    {
                        player.TakeDamage(1, transform.position);
                        VfxPool.Instance?.EmitSparks(transform.position, Palette.EnemyThreat, 10, 8f, 0.3f);
                        Destroy(gameObject);
                    }
                }
                else if (!_grazed && player.IsDashing && d < 2.4f)
                {
                    _grazed = true;
                    player.TriggerRazorGraze(transform.position);
                }
            }
        }
    }
}
