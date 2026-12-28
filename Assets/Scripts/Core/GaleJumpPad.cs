using UnityEngine;

namespace RicochetReaper
{
    public class GaleJumpPad : MonoBehaviour
    {
        public Transform turbineSpinner;
        public float launchUpSpeed = 19.5f;
        public float cooldown = 0.55f;
        float _cdTimer;

        void Update()
        {
            if (turbineSpinner != null)
                turbineSpinner.Rotate(Vector3.up, 260f * Time.unscaledDeltaTime, Space.Self);
            _cdTimer = Mathf.Max(0f, _cdTimer - Time.deltaTime);

            var p = PlayerController.Instance;
            if (p != null && _cdTimer <= 0f && GameManager.Instance?.Phase == GamePhase.Playing)
            {
                Vector3 d = p.transform.position - transform.position;
                if (new Vector2(d.x, d.z).magnitude < 2.1f && Mathf.Abs(d.y) < 1.6f)
                {
                    _cdTimer = cooldown;
                    Vector3 boost = p.transform.forward * 6.5f;
                    p.LaunchFromJumpPad(launchUpSpeed, boost);
                    GameAudio.Instance?.PlayJumpPad();
                    VfxPool.Instance?.EmitRing(transform.position + Vector3.up * 0.4f, Palette.Hex("#3CE6FF"), 0.8f, 4.8f, 0.35f);
                    VfxPool.Instance?.EmitSparks(transform.position + Vector3.up * 0.8f, Palette.Hex("#3CE6FF"), 16, 12f, 0.32f, Vector3.up);
                }
            }
        }
    }
}
