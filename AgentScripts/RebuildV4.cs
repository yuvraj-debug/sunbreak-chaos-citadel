using UnityEngine;
using RicochetReaper.EditorTools;

public static class RebuildV4
{
    public static string Run()
    {
        PlayerPrefs.DeleteKey("RR_BestScore");
        PlayerPrefs.DeleteKey("RR_BestWave");
        PlayerPrefs.DeleteKey("RR_BestCombo");
        PlayerPrefs.DeleteKey("RR_TotalReaps");
        PlayerPrefs.Save();
        return BuildSunbreakChaos.BuildAll();
    }
}
