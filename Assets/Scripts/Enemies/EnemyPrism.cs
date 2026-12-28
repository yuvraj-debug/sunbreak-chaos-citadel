using UnityEngine;

namespace RicochetReaper
{
    /// <summary>
    /// Floating tri-pylon crystal sniper turret. Charges a crisp crimson laser telegraph, then fires!
    /// </summary>
    public class EnemyPrism : EnemyBase
    {
        Transform _p1, _p2, _p3, _core, _crown;
        LineRenderer _telegraph;
        float _cycleTimer;
        float _chargeTimer;
        bool _charging;
        Vector3 _lockedDir;
        float _animPhase;

        protected override void Awake()
        {
            displayName = "PRISM";
            maxHp = 2;
            scoreValue = 220;
            moveSpeed = 1.6f;
            base.Awake();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Prism_Pylon_1") _p1 = t;
                else if (t.name == "Prism_Pylon_2") _p2 = t;
                else if (t.name == "Prism_Pylon_3") _p3 = t;
                else if (t.name == "Prism_Core") _core = t;
                else if (t.name == "Prism_Crown") _crown = t;
            }
            _cycleTimer = Random.Range(1.2f, 2.4f);
            _animPhase = Random.Range(0f, 10f);

            var lrGo = new GameObject("Prism_LaserTelegraph");
            lrGo.transform.SetParent(transform, false);
            _telegraph = lrGo.AddComponent<LineRenderer>();
            _telegraph.positionCount = 2;
            _telegraph.startWidth = 0.09f;
            _telegraph.endWidth = 0.04f;
            _telegraph.useWorldSpace = true;
            _telegraph.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
            _telegraph.startColor = Palette.WithAlpha(Palette.EnemyThreat, 0.8f);
            _telegraph.endColor = Palette.WithAlpha(Palette.Bank2Gold, 0.45f);
            _telegraph.enabled = false;
        }

        protected override void TickAI(float dt)
        {
            _animPhase += dt;
            if (_core != null) _core.Rotate(Vector3.up, (_charging ? 360f : 90f) * dt, Space.World);
            if (_crown != null) _crown.Rotate(Vector3.up, -140f * dt, Space.World);
            float spread = _charging ? 1.0f + Mathf.Sin(_animPhase * 28f) * 0.06f : 1f;
            if (_p1 != null) _p1.RotateAround(transform.position, Vector3.up, 70f * spread * dt);
            if (_p2 != null) _p2.RotateAround(transform.position, Vector3.up, 70f * spread * dt);
            if (_p3 != null) _p3.RotateAround(transform.position, Vector3.up, 70f * spread * dt);

            Vector3 toP = FlatToPlayer();
            float dist = toP.magnitude;
            Vector3 dir = dist > 0.01f ? toP / dist : transform.forward;

            if (_charging)
            {
                _chargeTimer -= dt;
                if (_chargeTimer > 0.28f)
                    _lockedDir = dir;

                Vector3 start = transform.position + Vector3.up * 1.45f;
                Vector3 end = start + _lockedDir * 30f;
                if (Physics.Raycast(start, _lockedDir, out RaycastHit hit, 30f, ~0, QueryTriggerInteraction.Ignore)
                    && hit.collider.GetComponentInParent<MirrorSurface>() != null)
                    end = hit.point;

                _telegraph.enabled = true;
                _telegraph.SetPosition(0, start);
                _telegraph.SetPosition(1, end);
                float flash = _chargeTimer <= 0.28f ? 1f : 0.45f + 0.35f * Mathf.Sin(_animPhase * 32f);
                _telegraph.startColor = Palette.WithAlpha(_chargeTimer <= 0.28f ? Palette.Bank3Supernova : Palette.EnemyThreat, flash);
                _telegraph.startWidth = _chargeTimer <= 0.28f ? 0.24f : 0.09f;

                if (_chargeTimer <= 0f)
                {
                    _charging = false;
                    _telegraph.enabled = false;
                    _cycleTimer = Random.Range(2.4f, 3.4f);
                    FireLance(_lockedDir);
                }
            }
            else
            {
                _telegraph.enabled = false;
                if (dist < 7f) transform.position -= dir * (moveSpeed * dt);
                else if (dist > 12f) transform.position += dir * (moveSpeed * 0.7f * dt);
                ClampToArena(13.2f);

                _cycleTimer -= dt;
                if (_cycleTimer <= 0f)
                {
                    _charging = true;
                    _chargeTimer = 1.25f;
                    GameAudio.Instance?.PlayPrismCharge();
                }
            }
        }

        void FireLance(Vector3 dir)
        {
            GameAudio.Instance?.PlayPrismFire();
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "PrismLance";
            go.transform.localScale = new Vector3(0.32f, 0.85f, 0.32f);
            go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"));
                mat.color = Palette.EnemyThreat;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(Palette.EnemyThreat.r * 2.5f, Palette.EnemyThreat.g * 2.5f, Palette.EnemyThreat.b * 2.5f, 1f));
                mr.sharedMaterial = mat;
            }
            var col = go.GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
            var proj = go.AddComponent<EnemyProjectile>();
            proj.Launch(transform.position + dir * 0.9f, dir, 19.5f, 3.2f);
            VfxPool.Instance?.EmitSparks(transform.position + Vector3.up * 1.4f, Palette.EnemyThreat, 10, 9f, 0.3f, dir);
        }
    }
}
