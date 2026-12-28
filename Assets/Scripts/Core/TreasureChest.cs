using UnityEngine;
using UnityEngine.InputSystem;

namespace RicochetReaper
{
    public class TreasureChest : MonoBehaviour
    {
        public Transform lid;
        public bool isFree;
        public int goldCost = 45;
        public bool IsOpened { get; private set; }
        float _openAngle;

        void Awake()
        {
            if (lid == null)
                foreach (var t in GetComponentsInChildren<Transform>(true))
                    if (t.name.Contains("Chest_Lid")) lid = t;
        }

        void Update()
        {
            if (IsOpened)
            {
                if (lid != null && _openAngle < 108f)
                {
                    _openAngle = Mathf.MoveTowards(_openAngle, 108f, Time.unscaledDeltaTime * 320f);
                    lid.localRotation = Quaternion.Euler(-_openAngle, 0f, 0f);
                }
                return;
            }
            if (GameManager.Instance?.Phase != GamePhase.Playing) return;
            var p = PlayerController.Instance;
            if (p == null) return;
            Vector3 d = p.transform.position - transform.position;
            if (new Vector2(d.x, d.z).magnitude <= 3.1f && Mathf.Abs(d.y) < 2.2f)
            {
                var gm = GameManager.Instance;
                var kb = Keyboard.current;
                bool afford = isFree || gm.Gold >= goldCost;
                if (afford && (isFree || (kb != null && kb.eKey.wasPressedThisFrame))) Open();
            }
        }

        public void Open()
        {
            if (IsOpened) return;
            IsOpened = true;
            if (!isFree) GameManager.Instance?.SpendGold(goldCost);
            VfxPool.Instance?.EmitMilestoneConfetti(transform.position + Vector3.up * 1.1f, 44);
            VfxPool.Instance?.EmitRing(transform.position + Vector3.up * 0.4f, Palette.Bank2Gold, 0.5f, 6.5f, 0.42f);
            GameAudio.Instance?.PlayChestJackpot();
            GameManager.Instance?.TriggerChestRoulette(isFree ? 0.55f : 0.25f);
        }
    }
}
