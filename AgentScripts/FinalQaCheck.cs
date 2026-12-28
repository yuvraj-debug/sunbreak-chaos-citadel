using System.Reflection;
using UnityEngine;
using RicochetReaper;

public static class FinalQaCheck
{
    public static string Run()
    {
        var gm = GameManager.Instance;
        var p = PlayerController.Instance;
        var cd = ChaosDirector.Instance;
        var sys = SynergyBuildSystem.Instance;
        if (gm == null || p == null || cd == null || sys == null) return "FAIL_MISSING_SINGLETON";

        gm.ReturnToTitle();
        bool tOk = gm.Phase == GamePhase.Title && GameObject.Find("BestStrip") == null || !GameObject.Find("BestStrip").activeSelf;

        gm.StartNewRun();
        bool sOk = gm.Phase == GamePhase.Playing && gm.Score == 0 && gm.Gold == 25 && p.currentHearts == 5 && gm.Level == 1;

        gm.AddXp(60);
        bool lvOk = gm.Phase == GamePhase.BoonSelect && gm.UpgradeChoices.Count == 3;
        gm.SelectBoonIndex(0);
        bool postLvOk = gm.Phase == GamePhase.Playing && sys.TotalUpgradesTaken >= 1;

        gm.SpawnBossFromDirector(1);
        bool bossOk = gm.ActiveBoss != null && gm.ActiveBoss.IsAlive && gm.ActiveBoss.shieldPlates.Length == 3;

        gm.TogglePause();
        bool pOk = gm.Phase == GamePhase.Paused;
        gm.TogglePause();
        bool rOk = gm.Phase == GamePhase.Playing;

        gm.ReturnToTitle();
        var canvas = Object.FindAnyObjectByType<Canvas>();
        bool cOk = canvas != null && canvas.renderMode == RenderMode.ScreenSpaceOverlay;

        PlayerPrefs.DeleteKey("RR_BestScore");
        PlayerPrefs.DeleteKey("RR_BestWave");
        PlayerPrefs.DeleteKey("RR_BestCombo");
        PlayerPrefs.DeleteKey("RR_TotalReaps");
        PlayerPrefs.Save();

        return $"QA_OK title={tOk} start={sOk} lvlUp={lvOk} postLv={postLvOk} boss3Shields={bossOk} pause={pOk} resume={rOk} overlayCanvas={cOk}";
    }
}
