using System.Reflection;
using UnityEngine;
using RicochetReaper;

var gm = GameManager.Instance;
gm.StartNewRun();
typeof(GameManager).GetMethod("ClearArenaEntities", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(gm, null);
typeof(GameManager).GetMethod("SpawnBossWave", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(gm, new object[] { 1 });
return gm.ActiveBoss != null ? $"{gm.ActiveBoss.displayName} hp={gm.ActiveBoss.currentHp}/{gm.ActiveBoss.maxHp} shields={gm.ActiveBoss.shieldPlates?.Length}" : "NULL";
