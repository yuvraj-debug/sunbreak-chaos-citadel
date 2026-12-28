# SUNBREAK: Chaos Citadel

A sunlit, fast-paced 3D action roguelike built in **Unity 6000.7.1f1 (URP)** blending **ricochet Sunblade banking** with **Megabonk-inspired chaotic escalation, vertical mobility, and stackable rarity builds**.

## Key Features
- **Sunblade Ricochet & Snap-Recall:** Throw a forged chakram that banks off bronze gong pillars & walls (`STEEL 1× → 1 BANK 2× → 2 BANK 4× → SOLAR 8×`), hold `RMB` to aim the focus tether, release to yank-cleave through every enemy in its path, and time catches for pre-heated throws.
- **Dynamic 3D Chase Camera (`V` to toggle):** Over-the-shoulder mouse-look orbit camera with scroll zoom, speed/bhop FOV surge, banking Dutch roll, collision pull-in, and a toggleable elevated tactical 3/4 view.
- **Vertical Mobility:** Jump, double jump, coyote time, jump buffering, Source-style **bunny-hop momentum chains (`BHOP ×1.35+`)**, `Ctrl`/`C` seismic air-slams, `Shift` i-frame dashes, and 4 turquoise **Gale Jump-Pads**.
- **Anti-Repetition Chaos Loop:** Continuous escalating `ChaosDirector` (`AWAKENING → HEATING UP → FRANTIC → INSANE → APOCALYPSE → SUNBROKEN`), rotating Swarm Surges, Elite Champions, Solar Meteor Rain, **Aeon Sun-Warden** boss (3 upright vermilion shields + turquoise weak-point core), **Sun Charge Shrines**, voluntary **Blood-Gong Chaos Altar**, **Treasure Chests** (jackpot roulette), **orbiting Sun Forge-Hammers**, pentatonic pitch-rising **XP Sun-Shard** vacuum chimes, and 4-tier rarity upgrades (`COMMON` / `RARE` / `EPIC` / `LEGENDARY`).
- **Concept-Art-First 3D Pipeline & Custom Audio:** Every citadel structure, prop, weapon, hero, enemy, and boss was sculpted in Blender 5.2 from custom stylized concept art sheets, paired with custom synthesized soundtracks, SFX, and announcer voice lines.
- **Optimized for Integrated GPUs:** Verified at `57.0 FPS` live (60 FPS cap, `renderScale = 1.0`, `msaa: 2`, analytical O(1) ground height sampling, single-pass horde shaders, GPU instancing, static batching) on Intel Iris Xe.

## Controls
| Action | Input |
|---|---|
| Move | `WASD` (camera-relative in 3P chase mode) |
| Look / Aim | `Mouse` (scroll to zoom) |
| Toggle Camera (Chase / Tactical) | `V` |
| Jump / Double Jump / Bunny-Hop | `Space` |
| Seismic Air-Slam (mid-air) | `Ctrl` or `C` |
| Dash (i-frames) | `Shift` |
| Throw / Perfect Catch | `LMB` |
| Focus Tether / Snap-Recall | `RMB` (Hold → Release) |
| Tempest Overdrive | `Q` |
| Shrines / Chests / Blood-Gong | `E` |
| Pause | `Esc` or `P` |

## Open / Build
- **Unity Version:** `6000.7.1f1` (URP)
- **Active Scene:** `Assets/Scenes/RicochetReaper.unity` (rebuilt via `RicochetReaper.EditorTools.BuildSunbreakChaos.BuildAll()`)
- **CLI Build:**
  ```bash
  unity build . --target StandaloneWindows64 --output ./Builds/SUNBREAK.exe
  ```
