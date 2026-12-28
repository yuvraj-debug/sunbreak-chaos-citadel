using UnityEngine;

namespace RicochetReaper
{
    /// <summary>
    /// Fast predatory mantis-hound rusher. Lunges with visible windup flash so dashing feels heroic!
    /// </summary>
    public class EnemyStalker : EnemyBase
    {
        Transform _bladeL, _bladeR, _tail;
        float _lungeCooldown = 1.6f;
        float _windupTimer;
        float _lungeTimer;
        Vector3 _lungeDir;
        float _animPhase;

        protected override void Awake()
        {
            displayName = "STALKER";
            maxHp = 2;
            scoreValue = 140;
            moveSpeed = 5.4f;
            base.Awake();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Stalker_Blade_L") _bladeL = t;
                else if (t.name == "Stalker_Blade_R") _bladeR = t;
                else if (t.name == "Stalker_Tail") _tail = t;
            }
            _animPhase = Random.Range(0f, 10f);
            _lungeCooldown = Random.Range(0.9f, 2.0f);
        }

        protected override void TickAI(float dt)
        {
            _animPhase += dt;
            Vector3 toP = FlatToPlayer();
            float dist = toP.magnitude;
            Vector3 dir = dist > 0.01f ? toP / dist : transform.forward;

            if (visualRoot != null)
            {
                var vp = visualRoot.localPosition;
                vp.y = Mathf.Sin(_animPhase * 4.5f) * 0.12f;
                visualRoot.localPosition = vp;
            }
            float bladeOpen = _windupTimer > 0f ? -42f : Mathf.Sin(_animPhase * 6.5f) * 14f;
            if (_bladeL != null) _bladeL.localRotation = Quaternion.Euler(bladeOpen, -10f, 0f);
            if (_bladeR != null) _bladeR.localRotation = Quaternion.Euler(bladeOpen, 10f, 0f);
            if (_tail != null) _tail.localRotation = Quaternion.Euler(Mathf.Sin(_animPhase * 5.2f) * 16f, 0f, 0f);

            if (_lungeTimer > 0f)
            {
                _lungeTimer -= dt;
                transform.position += _lungeDir * (14.5f * dt);
                ClampToArena();
                if (dist < 1.35f) PlayerController.Instance?.TakeDamage(1, transform.position);
                return;
            }

            if (_windupTimer > 0f)
            {
                _windupTimer -= dt;
                FaceDirection(dir, 14f, dt);
                if (_windupTimer <= 0f)
                {
                    _lungeDir = dir;
                    _lungeTimer = 0.28f;
                    _lungeCooldown = Random.Range(2.1f, 3.0f);
                    VfxPool.Instance?.EmitRing(transform.position + Vector3.up * 0.4f, Palette.EnemyThreat, 0.4f, 2.0f, 0.2f);
                }
                return;
            }

            FaceDirection(dir, 8f, dt);
            _lungeCooldown -= dt;

            // Strong separation + subtle center pull so packs flank across pillar lanes instead of wall-clumping!
            Vector3 sep = Vector3.zero;
            for (int i = 0; i < ActiveEnemies.Count; i++)
            {
                var o = ActiveEnemies[i];
                if (o == this || o == null) continue;
                Vector3 diff = transform.position - o.transform.position; diff.y = 0f;
                if (diff.sqrMagnitude < 11.5f && diff.sqrMagnitude > 0.001f)
                    sep += diff.normalized * (3.4f - diff.magnitude);
            }
            Vector3 centerPull = Vector3.zero;
            float rFromCenter = new Vector2(transform.position.x, transform.position.z).magnitude;
            if (rFromCenter > 11.5f)
                centerPull = (-transform.position.normalized) * 2.8f;
            centerPull.y = 0f;

            transform.position += (dir * moveSpeed + sep * 4.4f + centerPull) * dt;
            ClampToArena(13.8f);

            if (dist < 6.4f && _lungeCooldown <= 0f)
            {
                _windupTimer = 0.48f;
                PulseFlash(Palette.EnemyThreat, 0.35f);
                VfxPool.Instance?.EmitRing(transform.position + Vector3.up * 0.12f, Palette.EnemyThreat, 0.5f, 3.1f, 0.42f);
                VfxPool.Instance?.EmitSparks(transform.position + Vector3.up * 0.8f, Palette.EnemyThreat, 8, 5f, 0.25f);
            }
            if (dist < 1.2f)
                PlayerController.Instance?.TakeDamage(1, transform.position);
        }
    }
}
