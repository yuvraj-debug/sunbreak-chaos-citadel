using System.Threading.Tasks;
using UnityEngine;
using RicochetReaper;

public static class FpsAndShieldCheck
{
    public static async Task<string> Run()
    {
        var gm = GameManager.Instance;
        if (gm == null) return "NO_GM";
        gm.StartNewRun();
        await Task.Delay(1200);
        int f0 = Time.frameCount;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        await Task.Delay(2500);
        sw.Stop();
        int frames = Time.frameCount - f0;
        float fps = frames / (float)(sw.ElapsedMilliseconds / 1000.0);

        var boss = Object.FindAnyObjectByType<BossAeonWarden>();
        string shInfo = "no_boss";
        if (boss == null)
        {
            var pf = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Boss_AeonWarden.prefab");
            if (pf != null)
            {
                var inst = Object.Instantiate(pf);
                foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                    if (t.name.Contains("Warden_Shield_0"))
                        shInfo = $"localRot={t.localEulerAngles} size={t.GetComponent<Renderer>()?.bounds.size}";
                Object.Destroy(inst);
            }
        }
        return $"LIVE_FPS={fps:0.0} frames={frames} ms={sw.ElapsedMilliseconds} foes={EnemyBase.ActiveEnemies.Count} {shInfo}";
    }
}
