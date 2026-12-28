using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using RicochetReaper;

/// <summary>
/// Captures a silky-smooth 24 fps 14-second showcase of SUNBREAK: CHAOS CITADEL!
/// Shows:
///   Act 1: Sweeping panoramic Title over the multi-tiered citadel, aqueducts, hills & North Temple
///   Act 2: Dynamic 3rd-Person Chase Camera! Kaze sprinting, jumping & throwing giant banked Sunblades!
///   Act 3: Gale Jump-Pad sky launch -> Air-Slam seismic boom! Orbiting Forge-Hammers + XP vacuum!
///   Act 4: Level-Up Rarity Cards (LEGENDARY / EPIC / RARE)!
///   Act 5: Colossal Aeon Sun-Warden Boss duel (cyan core + 3 vermilion shields!) + Blood-Gong chaos!
/// </summary>
public static class ChaosShowcaseRecorder
{
    public static async Task<string> RecordShowcase()
    {
        string outDir = Path.Combine(Application.dataPath, "..", "AgentScripts", "video_frames_chaos_v4");
        if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
        Directory.CreateDirectory(outDir);

        var gm = GameManager.Instance;
        var p = PlayerController.Instance;
        var rig = UnityEngine.Object.FindAnyObjectByType<CameraRigController>();
        if (gm == null || p == null || rig == null) return "MISSING_SINGLETONS";

        Application.runInBackground = true;
        int prevFps = Time.captureFramerate;
        Time.captureFramerate = 24;

        var canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
        var prevMode = canvas != null ? canvas.renderMode : RenderMode.ScreenSpaceOverlay;
        var prevCam  = canvas != null ? canvas.worldCamera : null;
        float prevDist = canvas != null ? canvas.planeDistance : 100f;
        if (canvas != null && Camera.main != null)
        {
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = Camera.main;
            canvas.planeDistance = 0.65f;
        }

        int frameIdx = 0;
        const int W = 1280, H = 720;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        var sw = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            async Task CaptureBurst(int count, Action<int> tick = null)
            {
                for (int i = 0; i < count; i++)
                {
                    tick?.Invoke(i);
                    await Task.Yield();
                    var cam = Camera.main;
                    if (cam != null)
                    {
                        if (canvas != null) canvas.worldCamera = cam;
                        var prev = cam.targetTexture;
                        cam.targetTexture = rt;
                        cam.Render();
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                        tex.Apply();
                        cam.targetTexture = prev;
                        RenderTexture.active = null;
                        File.WriteAllBytes(Path.Combine(outDir, $"f_{frameIdx:D4}.png"), tex.EncodeToPNG());
                        frameIdx++;
                    }
                }
            }

            // Act 1: Panoramic Multi-Tiered Sunlit Citadel Title (0..54, 0.00..2.25s)
            gm.ReturnToTitle();
            await CaptureBurst(54);

            // Act 2: Dynamic 3P Chase Camera! Orbiting Forge-Hammers + Giant Banked Sunblades + Horde! (54..132, 2.25..5.50s)
            gm.StartNewRun();
            typeof(GameManager).GetProperty("XpToNextLevel")?.SetValue(gm, 99999);
            rig.SetThirdPersonMode(true);
            rig.SetAngles(16f, 22f, 9.6f);
            var sys = SynergyBuildSystem.Instance;
            if (sys != null)
            {
                sys.ApplyUpgrade(new RolledUpgrade { Def = SynergyBuildSystem.Catalog[1], Rarity = UpgradeRarity.Epic, NextLevel = 1 });
                sys.ApplyUpgrade(new RolledUpgrade { Def = SynergyBuildSystem.Catalog[1], Rarity = UpgradeRarity.Rare, NextLevel = 2 });
                sys.ApplyUpgrade(new RolledUpgrade { Def = SynergyBuildSystem.Catalog[0], Rarity = UpgradeRarity.Rare, NextLevel = 1 });
                sys.ApplyUpgrade(new RolledUpgrade { Def = SynergyBuildSystem.Catalog[6], Rarity = UpgradeRarity.Epic, NextLevel = 1 });
            }
            ChaosDirector.Instance?.TriggerSwarmEvent("", 10);
            await CaptureBurst(78, i =>
            {
                if (gm.Phase == GamePhase.BoonSelect) gm.SelectBoonIndex(0);
                rig.SetAngles(16f + i * 0.40f, 20f, 9.6f);
                p.SetSyntheticMove(new Vector2(Mathf.Sin(i * 0.08f) * 0.65f, 0.78f), new Vector3(0.22f, 0f, 0.97f).normalized);
                if (i == 12 && p.weapon.State == ChakramState.InHand) p.weapon.Throw(new Vector3(0.45f, 0f, 0.88f).normalized);
                if (i == 38 && p.weapon.State == ChakramState.Flying) p.weapon.TriggerSnapRecall();
                if (i == 44) p.TriggerSyntheticJump();
                if (i == 62) XpShardPickup.MagnetizeAll();
            });

            // Act 3: High Jump-Pad Launch BACK TOWARD crowded center pit -> Seismic Air-Slam! (132..192, 5.50..8.00s)
            p.transform.position = new Vector3(0f, 0.2f, -7.5f);
            p.LaunchFromJumpPad(15.5f, new Vector3(0f, 0f, 6.2f));
            await CaptureBurst(60, i =>
            {
                if (gm.Phase == GamePhase.BoonSelect) gm.SelectBoonIndex(0);
                rig.SetAngles(18f + i * 0.45f, 26f, 12.2f);
                p.SetSyntheticMove(new Vector2(0.2f, 0.7f), Vector3.forward);
                if (i == 22) p.TriggerSyntheticSlam();
                if (i == 38) XpShardPickup.MagnetizeAll();
            });

            // Act 4: Megabonk Rarity Level-Up Cards (192..234, 8.00..9.75s)
            gm.OpenMegabonkLevelUp(1.4f);
            await CaptureBurst(42);

            // Act 5: Colossal Aeon Sun-Warden Boss Duel + Treasure Chest in 3P Chase Cam (no overlapping boss chest popups!)
            p.Heal(5);
            p.transform.position = new Vector3(0f, 0f, -9.2f);
            gm.SelectBoonIndex(0);
            typeof(GameManager).GetProperty("XpToNextLevel")?.SetValue(gm, 99999);
            typeof(GameManager).GetMethod("SpawnBossWave", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(gm, new object[] { 1 });
            rig.SetAngles(0f, 17f, 12.8f);
            ChaosDirector.Instance?.SpawnTreasureChestAt(new Vector3(5.8f, 0f, -4.5f), false);
            await CaptureBurst(102, i =>
            {
                if (gm.Phase == GamePhase.BoonSelect) gm.SelectBoonIndex(0);
                rig.SetAngles(Mathf.Sin(i * 0.04f) * 24f, 16f, 12.2f);
                p.SetSyntheticMove(new Vector2(Mathf.Sin(i * 0.09f) * 0.85f, 0.15f), Vector3.forward);
                if (i == 16 && p.weapon.State == ChakramState.InHand) p.weapon.Throw(new Vector3(-0.18f, 0f, 0.98f).normalized);
                if (i == 44) p.TriggerSyntheticJump();
                if (i == 62 && p.weapon.State == ChakramState.Flying) p.weapon.TriggerSnapRecall();
                if (i == 76) p.TryDash(new Vector2(1f, 0f));
            });
        }
        finally
        {
            Time.captureFramerate = prevFps;
            if (canvas != null)
            {
                canvas.renderMode = prevMode;
                canvas.worldCamera = prevCam;
                canvas.planeDistance = prevDist;
            }
            RenderTexture.active = null;
            rt.Release();
            UnityEngine.Object.Destroy(rt);
            UnityEngine.Object.Destroy(tex);
            p.ClearSyntheticInput();
        }
        sw.Stop();
        return $"CHAOS_FRAMES={frameIdx} renderMs={sw.ElapsedMilliseconds} avgMsPerFrame={sw.ElapsedMilliseconds / Mathf.Max(1, frameIdx)}";
    }
}
