using UnityEngine;
using RicochetReaper;

var gm = GameManager.Instance;
var aegis = gm.aegisPrefab != null ? gm.aegisPrefab.GetComponent<EnemyAegis>() : null;
var prism = gm.prismPrefab != null ? gm.prismPrefab.GetComponent<EnemyPrism>() : null;
var stalker = gm.stalkerPrefab != null ? gm.stalkerPrefab.GetComponent<EnemyStalker>() : null;
var boss = gm.bossWardenPrefab != null ? gm.bossWardenPrefab.GetComponent<BossAeonWarden>() : null;
var vital = gm.vitalCorePrefab != null ? gm.vitalCorePrefab.GetComponent<VitalCorePickup>() : null;
var hero = PlayerController.Instance;
// Spawn a showcase trio near hero for close-up inspection!
gm.StartNewRun();
foreach (var e in EnemyBase.ActiveEnemies.ToArray()) if (e != null) Object.Destroy(e.gameObject);
EnemyBase.ActiveEnemies.Clear();
var s = Object.Instantiate(gm.stalkerPrefab, new Vector3(-3.2f, 0f, -1.5f), Quaternion.Euler(0, 155, 0), gm.enemyContainer);
var a = Object.Instantiate(gm.aegisPrefab,   new Vector3( 0.0f, 0f, -0.5f), Quaternion.Euler(0, 180, 0), gm.enemyContainer);
var p = Object.Instantiate(gm.prismPrefab,   new Vector3( 3.2f, 0f, -1.2f), Quaternion.Euler(0, 200, 0), gm.enemyContainer);
hero.transform.position = new Vector3(0f, 0f, -6.2f);
// Temporarily position a close-up camera!
var go = new GameObject("ShowcaseCam");
var c = go.AddComponent<Camera>();
c.fieldOfView = 42f;
go.transform.position = new Vector3(3.8f, 3.0f, -8.8f);
go.transform.LookAt(new Vector3(0f, 1.3f, -2.5f));
var uacd = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
uacd.renderPostProcessing = true;
return $"Stalker={stalker!=null} Aegis={aegis!=null} Prism={prism!=null} Boss={boss!=null} Vital={vital!=null}";
