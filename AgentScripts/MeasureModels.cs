using System.Text;
using UnityEditor;
using UnityEngine;

public static class MeasureModels
{
    public static string Run()
    {
        var sb = new StringBuilder();
        string[] paths = {
            "Assets/Sunbreak/Models/Citadel_CoreArena.fbx",
            "Assets/Sunbreak/Models/Citadel_TerraceRing.fbx",
            "Assets/Sunbreak/Models/Citadel_TemplePavilion.fbx",
            "Assets/Sunbreak/Models/Citadel_TallGongPillar.fbx",
            "Assets/Sunbreak/Models/Citadel_ColonnadeArc.fbx",
            "Assets/Sunbreak/Models/Citadel_AqueductBridge.fbx",
            "Assets/Sunbreak/Models/Citadel_VistaHills.fbx",
            "Assets/Sunbreak/Models/Shrine_Charge.fbx",
            "Assets/Sunbreak/Models/Shrine_ChaosGong.fbx",
            "Assets/Sunbreak/Models/Prop_TreasureChest.fbx",
            "Assets/Sunbreak/Models/Prop_GaleJumpPad.fbx",
            "Assets/Sunbreak/Models/Weapon_ForgeHammer.fbx",
            "Assets/Sunbreak/Models/Pickup_XpShard.fbx",
            "Assets/Sunbreak/Models/Weapon_Chakram_V2.fbx",
            "Assets/Models/Hero_Vesper.fbx",
            "Assets/Models/Enemy_Stalker.fbx",
            "Assets/Models/Enemy_Aegis.fbx",
            "Assets/Models/Enemy_Prism.fbx",
            "Assets/Models/Boss_AeonWarden.fbx",
        };
        foreach (var p in paths)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (go == null) { sb.AppendLine($"MISSING {p}"); continue; }
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(go);
            Bounds b = new Bounds(Vector3.zero, Vector3.zero);
            bool hasB = false;
            int tris = 0;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (!hasB) { b = r.bounds; hasB = true; } else b.Encapsulate(r.bounds);
            }
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null) tris += mf.sharedMesh.triangles.Length / 3;
            var r0 = inst.transform.eulerAngles;
            sb.AppendLine($"{System.IO.Path.GetFileName(p)} rot=({r0.x:0.#},{r0.y:0.#},{r0.z:0.#}) size=({b.size.x:0.#},{b.size.y:0.#},{b.size.z:0.#}) ctr=({b.center.x:0.#},{b.center.y:0.#},{b.center.z:0.#}) tris={tris}");
            Object.DestroyImmediate(inst);
        }
        return sb.ToString();
    }
}
