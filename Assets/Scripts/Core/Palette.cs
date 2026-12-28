using UnityEngine;

namespace RicochetReaper
{
    /// <summary>
    /// Single source of truth for the SUNBREAK sunlit sky-citadel palette.
    /// Zero neon-black slop: warm limestone daylight vs cool cerulean-slate shadows,
    /// weathered crimson cloth, hammered antique bronze, and forged steel heat states.
    /// </summary>
    public static class Palette
    {
        public static readonly Color ObsidianDark   = Hex("#231E1C"); // Deep umber-charcoal ink (never pure black!)
        public static readonly Color FloorBasalt    = Hex("#C8BCA6"); // Sunlit weathered limestone
        public static readonly Color StoneSlate     = Hex("#525866"); // Cool slate trim & shadow stone
        public static readonly Color BrassTrim      = Hex("#B58B47"); // Hammered antique bronze
        public static readonly Color ShadowIndigo   = Hex("#455773"); // Natural sky-blue shadow bounce
        public static readonly Color MirrorTint     = Hex("#C89F58"); // Polished bronze gong mirror

        public static readonly Color HeroCeramic    = Hex("#EFE9DC"); // Sun-bleached ivory linen armor
        public static readonly Color HeroCrimson    = Hex("#A62828"); // Deep vermilion haori & scarves

        public static readonly Color EnemyCarapace  = Hex("#2C2729"); // Weathered dark ash-iron
        public static readonly Color EnemySlate     = Hex("#4A3F42"); // Warm iron secondary
        public static readonly Color EnemyThreat    = Hex("#C42B2B"); // Crimson lacquer threat
        public static readonly Color ShieldPink     = Hex("#D48A3B"); // Heavy forged bronze shield glint

        // Blade kinetic heat states (Forged Steel -> Ember Orange -> Molten Gold -> White-Hot!)
        public static readonly Color Bank0Amber     = Hex("#7A8491"); // Raw forged steel
        public static readonly Color Bank1Cyan      = Hex("#E86A24"); // Heated ember orange
        public static readonly Color Bank2Gold      = Hex("#FFB830"); // Molten forge gold
        public static readonly Color Bank3Supernova = Hex("#FFF4CC"); // White-hot solar steel
        public static readonly Color VitalEmerald   = Hex("#4E9A5E"); // Olive-jade herb/life core
        public static readonly Color FrostIce       = Hex("#78BCD4"); // Crisp mountain ice tint

        public static readonly Color TextLight      = Hex("#FAF5EB"); // Warm ivory paper text
        public static readonly Color TextMuted      = Hex("#D2C9B8"); // Sun-bleached linen text
        public static readonly Color ScrimDark      = Hex("#1F1B1A"); // Warm charcoal umber scrim

        public static readonly Color KeyLightWarm   = Hex("#FFE6BD"); // Golden-hour sun
        public static readonly Color AmbientSky     = Hex("#88AAC8"); // Pale cerulean sky bounce
        public static readonly Color AmbientEquator = Hex("#C9BDA8"); // Warm bounced courtyard stone
        public static readonly Color AmbientGround  = Hex("#5B534B"); // Warm taupe earth bounce
        public static readonly Color FogTwilight    = Hex("#DFCCB4"); // Sunlit valley horizon haze

        public static readonly Color SkyZenith      = Hex("#4B7EB8"); // Crisp Mediterranean blue
        public static readonly Color SkyMid         = Hex("#8EB4CE"); // Pale cerulean mid
        public static readonly Color SkyHorizon     = Hex("#F2D0A4"); // Golden apricot horizon
        public static readonly Color SkyGlow        = Hex("#FFF0CE"); // Sunlit cloud glow

        public static Color BankColor(int bankCount, bool hdr = false)
        {
            float mult = hdr ? (bankCount >= 3 ? 2.8f : bankCount == 2 ? 2.1f : bankCount == 1 ? 1.6f : 1.0f) : 1f;
            Color c = bankCount switch
            {
                <= 0 => Bank0Amber,
                1 => Bank1Cyan,
                2 => Bank2Gold,
                _ => Bank3Supernova
            };
            return hdr ? new Color(c.r * mult, c.g * mult, c.b * mult, 1f) : c;
        }

        public static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            return c;
        }
    }
}
