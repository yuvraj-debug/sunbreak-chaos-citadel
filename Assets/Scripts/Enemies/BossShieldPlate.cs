using UnityEngine;

namespace RicochetReaper
{
    /// <summary>
    /// Orbiting detachable monolith shield plate protecting Boss Aeon Warden!
    /// Shatters cleanly under Bank-1+ hits, opening wide lanes to the glowing furnace heart!
    /// </summary>
    public class BossShieldPlate : MonoBehaviour
    {
        public BossAeonWarden ownerBoss;
        public int hp = 2;
        public bool IsActive => hp > 0 && gameObject.activeSelf;

        public void Restore(int newHp)
        {
            hp = newHp;
            gameObject.SetActive(true);
        }

        public bool TakeChakramHit(int bankLevel, Vector3 hitPoint)
        {
            if (bankLevel >= 1)
                hp -= bankLevel;

            if (hp <= 0)
            {
                GameAudio.Instance?.PlayKillSound(2);
                VfxPool.Instance?.EmitKillBurst(hitPoint, Palette.ShieldPink, 22);
                VfxPool.Instance?.SpawnPopup(hitPoint, "SHIELD BROKEN!", Palette.Bank2Gold, 1.25f);
                TimeAndJuiceManager.Instance?.TriggerHitStop(0.055f);
                TimeAndJuiceManager.Instance?.Shake(0.45f);
                gameObject.SetActive(false);
                return true;
            }

            GameAudio.Instance?.PlayDeflect();
            VfxPool.Instance?.EmitSparks(hitPoint, Palette.ShieldPink, 14, 10f, 0.34f);
            VfxPool.Instance?.SpawnPopup(hitPoint, bankLevel >= 1 ? "CRACKED!" : "BANK TO BREAK!", Palette.ShieldPink, 1.0f);
            return false;
        }
    }
}
