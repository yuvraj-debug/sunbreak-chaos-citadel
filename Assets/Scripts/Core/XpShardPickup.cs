using System.Collections.Generic;
using UnityEngine;

namespace RicochetReaper
{
    public class XpShardPickup : MonoBehaviour
    {
        public static readonly List<XpShardPickup> ActiveShards = new();
        public static float LastChimeTime = -10f;
        public static int ChimeStreak = 0;

        public int value = 12;
        public bool isGold;
        public bool forceMagnet;

        Vector3 _vel;
        float _age;
        bool _grounded;
        float _spinOffset;

        void OnEnable() { if (!ActiveShards.Contains(this)) ActiveShards.Add(this); }
        void OnDisable() { ActiveShards.Remove(this); }

        public void Launch(Vector3 burstDir, float upSpeed = 6.5f)
        {
            _vel = new Vector3(burstDir.x, upSpeed, burstDir.z);
            _spinOffset = Random.Range(0f, 360f);
            _grounded = false;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Phase != GamePhase.Playing) return;
            var p = PlayerController.Instance;
            if (p == null) return;

            float dt = Time.deltaTime;
            _age += dt;
            transform.Rotate(Vector3.up, 220f * dt, Space.World);

            Vector3 pTarget = p.transform.position + Vector3.up * 1.1f;
            Vector3 toP = pTarget - transform.position;
            float dist = toP.magnitude;
            float magRad = SynergyBuildSystem.Instance != null ? SynergyBuildSystem.Instance.MagnetRadius : 5.4f;

            if (forceMagnet || dist <= magRad)
            {
                float pullSpeed = forceMagnet ? 36f : Mathf.Lerp(26f, 11f, Mathf.Clamp01(dist / Mathf.Max(0.1f, magRad)));
                transform.position += toP.normalized * (pullSpeed * dt);
                if (dist <= 1.25f) { Collect(); return; }
            }
            else if (!_grounded)
            {
                _vel.y -= 22f * dt;
                transform.position += _vel * dt;
                float floorY = ArenaHeightSampler.SampleFloorHeight(transform.position) + 0.42f;
                if (transform.position.y <= floorY)
                {
                    var pos = transform.position; pos.y = floorY; transform.position = pos;
                    if (Mathf.Abs(_vel.y) > 2.2f) { _vel.y *= -0.35f; _vel.x *= 0.55f; _vel.z *= 0.55f; }
                    else _grounded = true;
                }
            }
            else
            {
                float floorY = ArenaHeightSampler.SampleFloorHeight(transform.position) + 0.48f + Mathf.Sin(_age * 4f + _spinOffset) * 0.12f;
                var pos = transform.position; pos.y = floorY; transform.position = pos;
            }
            if (_age > 55f) Destroy(gameObject);
        }

        void Collect()
        {
            float mult = SynergyBuildSystem.Instance != null ? SynergyBuildSystem.Instance.GoldXpMultiplier : 1f;
            int amt = Mathf.Max(1, Mathf.RoundToInt(value * mult));
            if (isGold) GameManager.Instance?.AddGold(amt);
            else GameManager.Instance?.AddXp(amt);

            if (Time.unscaledTime - LastChimeTime > 0.65f) ChimeStreak = 0;
            LastChimeTime = Time.unscaledTime;
            ChimeStreak = Mathf.Min(ChimeStreak + 1, 14);
            float[] penta = { 1.0f, 1.122f, 1.26f, 1.498f, 1.682f, 2.0f, 2.245f };
            float pitch = penta[ChimeStreak % penta.Length] * (ChimeStreak >= 7 ? 1.15f : 1f);
            GameAudio.Instance?.PlayXpChime(pitch, isGold);
            Destroy(gameObject);
        }

        public static void MagnetizeAll()
        {
            for (int i = 0; i < ActiveShards.Count; i++)
                if (ActiveShards[i] != null) ActiveShards[i].forceMagnet = true;
        }
    }
}
