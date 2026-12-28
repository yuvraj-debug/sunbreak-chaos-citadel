using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using RicochetReaper;

public static class ChoreographRecorder
{
    public static async Task<string> RecordShowcase()
    {
        string outDir = Path.Combine(Application.dataPath, "..", "AgentScripts", "video_frames_v7");
        if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
        Directory.CreateDirectory(outDir);

        var gm = GameManager.Instance;
        var p = PlayerController.Instance;
        if (gm == null || p == null) return "MISSING_SINGLETONS";

        Application.runInBackground = true;
        int prevCaptureFps = Time.captureFramerate;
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

            // Silky-smooth deterministic 24 fps (296 frames = 12.33s)!
            // Act 1: Clean Unobstructed Title Sway (0..60, 0.00..2.50s)
            gm.ReturnToTitle();
            await CaptureBurst(60);

            // Act 2: Start Wave 1 (enemies fan out from carved archway gates!) (60..102, 2.50..4.25s)
            gm.StartNewRun();
            await CaptureBurst(42, i =>
            {
                p.SetSyntheticMove(new Vector2(Mathf.Sin(i * 0.09f) * 0.35f, 0.25f), new Vector3(-0.52f, 0f, 0.85f).normalized);
            });

            // Act 3: Bank off Bronze Gong Mirror Pillar -> Molten Ember -> Focus Tether -> Snap Yank! (102..160, 4.25..6.67s)
            p.weapon.Throw(new Vector3(-0.52f, 0f, 0.85f).normalized);
            await CaptureBurst(58, i =>
            {
                p.SetSyntheticMove(new Vector2(0.32f, -0.15f), new Vector3(0.25f, 0f, 0.96f).normalized);
                if (i == 16) { TimeAndJuiceManager.Instance?.SetBulletTime(true); p.weapon.UpdateTetherAimPreview(true); }
                if (i == 30) { TimeAndJuiceManager.Instance?.SetBulletTime(false); p.weapon.UpdateTetherAimPreview(false); p.weapon.TriggerSnapRecall(); }
            });

            // Act 4: Clean Wave-Clear Boon Technique Choice Overlay! (160..200, 6.67..8.33s)
            typeof(GameManager).GetMethod("ClearArenaEntities", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(gm, null);
            typeof(GameManager).GetMethod("OpenBoonDraft", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(gm, null);
            typeof(GameManager).GetMethod("SetPhase", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(gm, new object[] { GamePhase.BoonSelect });
            await CaptureBurst(40);

            // Act 5: Boss Aeon Warden Dramatic Entrance & Live Wave 4 Duel (200..296, 8.33..12.33s)
            p.Heal(5);
            p.transform.position = new Vector3(0f, 0f, -6.5f);
            typeof(GameManager).GetProperty("CurrentWave")?.SetValue(gm, 4);
            typeof(GameManager).GetMethod("SpawnBossWave", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(gm, new object[] { 1 });
            typeof(GameManager).GetMethod("SetPhase", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(gm, new object[] { GamePhase.Playing });
            await CaptureBurst(96, i =>
            {
                p.SetSyntheticMove(new Vector2(Mathf.Sin(i * 0.08f) * 0.55f, 0f), new Vector3(-0.18f, 0f, 0.98f).normalized);
                if (i == 18) p.TryDash(new Vector2(-1f, 0f));
                if (i == 34 && p.weapon.State == ChakramState.InHand)
                    p.weapon.Throw(new Vector3(-0.18f, 0f, 0.98f).normalized);
                if (i == 62 && p.weapon.State == ChakramState.Flying)
                    p.weapon.TriggerSnapRecall();
            });
        }
        finally
        {
            Time.captureFramerate = prevCaptureFps;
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
        return $"RECORDED_FRAMES={frameIdx}";
    }
}
