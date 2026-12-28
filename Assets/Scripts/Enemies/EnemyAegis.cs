using UnityEngine;

namespace RicochetReaper
{
    /// <summary>
    /// Broad hexagonal shieldbearer carrying a frontal reflective energy shield.
    /// Bank a shot behind it OR recall-slice after dashing past to hit its bright amber Rear Core!
    /// </summary>
    public class EnemyAegis : EnemyBase
    {
        Transform _shield, _rearCore;
        float _animPhase;
        float _attackCooldown = 2.4f;

        protected override void Awake()
        {
            displayName = "AEGIS";
            maxHp = 2;
            scoreValue = 260;
            moveSpeed = 2.75f;
            base.Awake();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Aegis_Shield") _shield = t;
                else if (t.name == "Aegis_RearCore") _rearCore = t;
            }
            _animPhase = Random.Range(0f, 10f);
        }

        public override bool BlocksHitFrom(Vector3 sourcePos)
        {
            if (IsFrozen) return false;
            Vector3 toSrc = sourcePos - transform.position;
            toSrc.y = 0f;
            if (toSrc.sqrMagnitude < 0.001f) return false;
            return Vector3.Dot(transform.forward, toSrc.normalized) > 0.38f;
        }

        protected override void TickAI(float dt)
        {
            _animPhase += dt;
            Vector3 toP = FlatToPlayer();
            float dist = toP.magnitude;
            Vector3 dir = dist > 0.01f ? toP / dist : transform.forward;

            FaceDirection(dir, 2.35f, dt);

            if (dist > 3.2f)
                transform.position += transform.forward * (moveSpeed * dt);
            ClampToArena();

            if (_rearCore != null)
                _rearCore.Rotate(Vector3.forward, 120f * dt, Space.Self);
            if (_shield != null)
                _shield.localPosition = new Vector3(_shield.localPosition.x, _shield.localPosition.y + Mathf.Sin(_animPhase * 3.0f) * 0.0005f, _shield.localPosition.z);

            _attackCooldown -= dt;
            if (dist < 2.3f && _attackCooldown <= 0f)
            {
                _attackCooldown = 2.0f;
                PlayerController.Instance?.TakeDamage(1, transform.position);
                VfxPool.Instance?.EmitRing(transform.position + Vector3.up * 0.3f, Palette.ShieldPink, 0.5f, 3.2f, 0.25f);
            }
        }
    }
}
