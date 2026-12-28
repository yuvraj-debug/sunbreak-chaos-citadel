using System.Reflection;
using UnityEngine;
using RicochetReaper;

var gm = GameManager.Instance;
gm.StartNewRun();
// Clear Wave 1 so real Boon Draft triggers naturally? Faster: directly open draft & transition for visual capture
typeof(GameManager).GetMethod("OpenBoonDraft", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(gm, null);
typeof(GameManager).GetMethod("SetPhase", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(gm, new object[] { GamePhase.BoonSelect });
return $"{gm.Phase} choices={gm.DraftChoices.Count}";
