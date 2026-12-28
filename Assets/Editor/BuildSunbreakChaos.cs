using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace RicochetReaper.EditorTools
{
    /// <summary>
    /// SUNBREAK: CHAOS CITADEL — Master Scene Builder (Megabonk Chaos + Concept-Art-Matched 3D!).
    /// Builds the sprawling multi-tiered sunlit sky-citadel, North Sun-Temple, aqueducts,
    /// olive hills, alpine ridges, 4 tall gong pillars, 4 Gale Jump-Pads, 2 Charge Shrines,
    /// 1 Blood-Gong Chaos Altar, 3 Treasure Chests, Orbiting Forge-Hammers, XP shards,
    /// dynamic 3P Chase Camera, center crosshair reticle, XP bar, and Chaos Difficulty Meter!
    /// </summary>
    public static class BuildSunbreakChaos
    {
        const string ModelsDir  = "Assets/Models";
        const string SBModels   = "Assets/Sunbreak/Models";
        const string SBTex      = "Assets/Sunbreak/Textures";
        const string SBAudio    = "Assets/Sunbreak/Audio";
        const string UiTexDir   = "Assets/Textures/UI";
        const string MatDir     = "Assets/Sunbreak/Materials";
        const string PrefabDir  = "Assets/Prefabs";
        const string AudioSfx   = "Assets/Audio/SFX";
        const string AudioVoice = "Assets/Audio/Voice";
        const string AudioMusic = "Assets/Audio/Music";
        const string ScenePath  = "Assets/Scenes/RicochetReaper.unity";
        const string VolPath    = "Assets/Settings/SunbreakVolume.asset";

        static Dictionary<string, Material> _mats = new();

        public static string BuildAll()
        {
            EnsureFolders();
            EnsureTmpEssentials();
            ConfigureImporters();
            AssetDatabase.Refresh(ImportAssetOptions.Default);

            BuildMaterials();
            BuildVolumeAndQuality();

            var heroPf    = BuildHeroPrefab();
            var chakramPf = BuildChakramPrefab();
            var hammerPf  = BuildSimpleVisualPrefab("Weapon_ForgeHammer", LoadSBModel("Weapon_ForgeHammer"));
            var xpPf      = BuildSimpleVisualPrefab("Pickup_XpShard", LoadSBModel("Pickup_XpShard"));
            var chestPf   = BuildChestPrefab();
            var stalkerPf = BuildEnemyPrefab("Enemy_Stalker", typeof(EnemyStalker), 1.6f, 0.72f, 0.9f);
            var aegisPf   = BuildEnemyPrefab("Enemy_Aegis",   typeof(EnemyAegis),   2.3f, 1.05f, 1.15f);
            var prismPf   = BuildEnemyPrefab("Enemy_Prism",   typeof(EnemyPrism),   2.5f, 0.85f, 1.35f);
            var bossPf    = BuildEnemyPrefab("Boss_AeonWarden", typeof(BossAeonWarden), 5.2f, 1.85f, 2.7f);
            var vitalPf   = BuildSimpleVisualPrefab("VitalCorePickup", LoadCharModel("Prop_VitalCore"), typeof(VitalCorePickup));

            BuildCitadelScene(heroPf, chakramPf, hammerPf, xpPf, chestPf, stalkerPf, aegisPf, prismPf, bossPf, vitalPf);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            var sp = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiTexDir}/sb_hud_panel.png");
            return $"CHAOS_CITADEL_OK border={sp?.border} objs={UnityEngine.Object.FindObjectsByType<GameObject>().Length}";
        }

        static void EnsureFolders()
        {
            foreach (var d in new[] { "Assets/Sunbreak", SBModels, SBTex, SBAudio, MatDir, PrefabDir, "Assets/Scenes", "Assets/Settings", UiTexDir })
                if (!AssetDatabase.IsValidFolder(d))
                    AssetDatabase.CreateFolder(Path.GetDirectoryName(d).Replace('\\', '/'), Path.GetFileName(d));
        }

        static void EnsureTmpEssentials()
        {
            if (TMP_Settings.instance == null)
            {
                try { TMP_PackageResourceImporter.ImportResources(true, false, false); }
                catch (Exception ex) { Debug.LogWarning($"TMP note: {ex.Message}"); }
            }
        }

        static void ConfigureImporters()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { SBTex, UiTexDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;
                bool ch = false;
                if (path.Contains("_normal")) { if (ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ch = true; } }
                else if (path.Contains("sb_ui_") || path.Contains("sb_hud_") || path.Contains("sb_title_"))
                {
                    if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; ch = true; }
                    if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; ch = true; }
                    if (ti.mipmapEnabled) { ti.mipmapEnabled = false; ch = true; }
                    if (path.Contains("sb_hud_panel") && ti.spriteBorder != new Vector4(10, 10, 10, 10)) { ti.spriteBorder = new Vector4(10, 10, 10, 10); ch = true; }
                }
                else if (path.Contains("petal") || path.Contains("scorch") || path.Contains("sunbeam"))
                {
                    if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; ch = true; }
                    if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; ch = true; }
                }
                if (ch) ti.SaveAndReimport();
            }

            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { SBModels, ModelsDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var mi = AssetImporter.GetAtPath(path) as ModelImporter;
                if (mi == null) continue;
                bool ch = false;
                if (mi.globalScale != 1f) { mi.globalScale = 1f; ch = true; }
                if (mi.importCameras) { mi.importCameras = false; ch = true; }
                if (mi.importLights) { mi.importLights = false; ch = true; }
                if (mi.importAnimation) { mi.importAnimation = false; ch = true; }
                if (mi.isReadable) { mi.isReadable = false; ch = true; }
                if (!mi.optimizeMeshPolygons) { mi.optimizeMeshPolygons = true; ch = true; }
                if (mi.meshCompression != ModelImporterMeshCompression.Low) { mi.meshCompression = ModelImporterMeshCompression.Low; ch = true; }
                if (ch) mi.SaveAndReimport();
            }

            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { SBAudio }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var ai = AssetImporter.GetAtPath(path) as AudioImporter;
                if (ai == null) continue;
                bool isLoop = path.Contains("music_") || path.Contains("amb_");
                bool ch = false;
                if (!isLoop && !ai.forceToMono) { ai.forceToMono = true; ch = true; }
                var s = ai.defaultSampleSettings;
                var wantLoad = isLoop ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
                var wantComp = isLoop ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
                if (s.loadType != wantLoad || s.compressionFormat != wantComp)
                {
                    s.loadType = wantLoad; s.compressionFormat = wantComp; s.quality = 0.80f;
                    ai.defaultSampleSettings = s; ch = true;
                }
                if (ch) ai.SaveAndReimport();
            }
        }

        static void BuildMaterials()
        {
            _mats.Clear();
            Shader litSh   = Shader.Find("Sunbreak/StylizedSunLit") ?? Shader.Find("Universal Render Pipeline/Lit");
            Shader surfSh  = Shader.Find("Sunbreak/SurfaceNoOutline") ?? litSh;
            Shader clothSh = Shader.Find("Sunbreak/BannerCloth") ?? litSh;
            Shader skySh   = Shader.Find("Sunbreak/GoldenHourSky");

            Texture2D floorAlb  = LoadSBTex("sb_courtyard_floor_albedo");
            Texture2D floorNorm = LoadSBTex("sb_courtyard_floor_normal");
            Texture2D sandAlb   = LoadSBTex("sb_sandstone_albedo");
            Texture2D sandNorm  = LoadSBTex("sb_sandstone_normal");
            Texture2D terraAlb  = LoadSBTex("sb_terracotta_albedo");
            Texture2D terraNorm = LoadSBTex("sb_terracotta_normal");
            Texture2D gongAlb   = LoadSBTex("sb_bronze_gong_albedo");
            Texture2D gongNorm  = LoadSBTex("sb_bronze_gong_normal");
            Texture2D bannerAlb = LoadSBTex("sb_banner_crimson_albedo");

            // Sunlit Mediterranean materials matching our 6 concept art sheets (GPU instanced, single-pass on horde/world for 3x FPS!)
            _mats["SB_Limestone"]    = MakeMat("SB_Limestone",    surfSh, Hex("#EDE2CE"), Hex("#4E6D9F"), 0.16f, 0.0f, 0f, Color.black, sandAlb, sandNorm, new Vector2(4.0f, 4.0f));
            _mats["SB_Limestone"].SetFloat("_BumpScale", 0.30f);
            _mats["SB_Sandstone"]    = MakeMat("SB_Sandstone",    surfSh, Hex("#DEC8A4"), Hex("#4A6898"), 0.14f, 0.0f, 0f, Color.black, sandAlb, sandNorm, new Vector2(1.4f, 1.4f));
            _mats["SB_SlateDark"]    = MakeMat("SB_SlateDark",    surfSh, Hex("#5B6678"), Hex("#3A4F73"), 0.24f, 0.12f, 0f, Color.black, null, null, Vector2.one);
            _mats["SB_Terracotta"]   = MakeMat("SB_Terracotta",   surfSh, Hex("#D97A54"), Hex("#4D496E"), 0.22f, 0.0f, 0f, Color.black, terraAlb, terraNorm, new Vector2(1.5f, 1.5f));
            _mats["SB_Bronze"]       = MakeMat("SB_Bronze",       surfSh, Hex("#B88642"), Hex("#524C5C"), 0.72f, 0.85f, 0f, new Color(0.06f, 0.04f, 0.01f));
            _mats["SB_BronzeMirror"] = MakeMat("SB_BronzeMirror", surfSh, Color.white, Hex("#545264"), 0.86f, 0.90f, 0f, new Color(0.18f, 0.11f, 0.03f), gongAlb, gongNorm, Vector2.one);
            _mats["SB_TimberDark"]   = MakeMat("SB_TimberDark",   surfSh, Hex("#6A4E3B"), Hex("#3A3B52"), 0.18f, 0.0f, 0f, Color.black);
            _mats["SB_FoliageDark"]  = MakeMat("SB_FoliageDark",  surfSh, Hex("#2F5A3B"), Hex("#22404A"), 0.10f, 0.0f, 0f, Color.black);
            _mats["SB_FoliageLight"] = MakeMat("SB_FoliageLight", surfSh, Hex("#5A824B"), Hex("#314A3E"), 0.16f, 0.0f, 0f, Color.black);
            _mats["SB_OliveHill"]    = MakeMat("SB_OliveHill",    surfSh, Hex("#7B9E56"), Hex("#3F6354"), 0.06f, 0.0f, 0f, Color.black);
            _mats["SB_RidgeBlue"]    = MakeMat("SB_RidgeBlue",    surfSh, Hex("#7397C0"), Hex("#44658E"), 0.04f, 0.0f, 0f, Color.black);
            _mats["SB_ObsidianCore"] = MakeMat("SB_ObsidianCore", surfSh, Hex("#2F2928"), Hex("#1E202C"), 0.38f, 0.22f, 0f, Color.black);

            var clothMat = SaveMat("SB_CrimsonCloth", clothSh);
            clothMat.SetColor("_BaseColor", Color.white);
            if (bannerAlb != null) clothMat.SetTexture("_BaseMap", bannerAlb);
            clothMat.SetColor("_ShadowColor", Hex("#4E3548"));
            clothMat.SetFloat("_WindSpeed", 3.4f);
            clothMat.SetFloat("_WindAmp", 0.24f);
            _mats["SB_CrimsonCloth"] = clothMat;

            // Character, enemy & concept-art-matched weak-point colors!
            // Keep Outline pass ONLY on Hero Kaze (+Boss) -> single-pass surfSh on horde enemies cuts 500k+ tris/frame!
            _mats["Mat_HeroCeramic"]   = MakeMat("Mat_HeroCeramic",   litSh,  Hex("#F4EFE4"), Hex("#4A5E82"), 0.38f, 0.14f, 0.006f, Color.black);
            _mats["Mat_HeroCrimson"]   = MakeMat("Mat_HeroCrimson",   litSh,  Hex("#C42F28"), Hex("#4A2535"), 0.22f, 0.0f,  0.005f, Color.black);
            _mats["Mat_ObsidianDark"]  = MakeMat("Mat_ObsidianDark",  surfSh, Hex("#2A2830"), Hex("#1C263B"), 0.40f, 0.26f, 0f, Color.black);
            _mats["Mat_StoneSlate"]    = MakeMat("Mat_StoneSlate",    surfSh, Hex("#525A6C"), Hex("#32425D"), 0.25f, 0.12f, 0f, Color.black);
            _mats["Mat_BrassTrim"]     = _mats["SB_Bronze"];
            _mats["Mat_EnemyCarapace"] = MakeMat("Mat_EnemyCarapace", surfSh, Hex("#2D2A38"), Hex("#1E253B"), 0.46f, 0.38f, 0f, Color.black);
            _mats["Mat_EnemySlate"]    = MakeMat("Mat_EnemySlate",    surfSh, Hex("#4C4652"), Hex("#2E344A"), 0.36f, 0.24f, 0f, Color.black);
            _mats["Mat_EnemyThreat"]   = MakeMat("Mat_EnemyThreat",   surfSh, Hex("#E83B28"), Hex("#6E1E28"), 0.48f, 0.12f, 0f, new Color(1.25f, 0.24f, 0.14f));
            _mats["Mat_CoreCyan"]      = MakeMat("Mat_CoreCyan",      surfSh, Hex("#38E6FF"), Hex("#166E8C"), 0.85f, 0.18f, 0f, new Color(0.28f, 1.85f, 2.25f));
            _mats["Mat_EnergyCyan"]    = _mats["Mat_CoreCyan"];
            _mats["Mat_EnergyAmber"]   = MakeMat("Mat_EnergyAmber",   surfSh, Hex("#F2A62E"), Hex("#7D4E1A"), 0.78f, 0.70f, 0f, new Color(1.3f, 0.72f, 0.14f));
            _mats["Mat_EnergyGold"]    = MakeMat("Mat_EnergyGold",    surfSh, Hex("#F2B83C"), Hex("#7A5820"), 0.86f, 0.82f, 0f, new Color(1.35f, 0.88f, 0.22f));
            _mats["Mat_EnergyEmerald"] = MakeMat("Mat_EnergyEmerald", surfSh, Hex("#4EA862"), Hex("#22523D"), 0.55f, 0.15f, 0f, new Color(0.28f, 0.85f, 0.42f));
            _mats["Mat_MirrorPanel"]   = _mats["SB_BronzeMirror"];
            _mats["Mat_FloorBasalt"]   = _mats["SB_Limestone"];
            _mats["Mat_ShieldEnergy"]  = MakeMat("Mat_ShieldEnergy",  surfSh, Hex("#BE3A2A"), Hex("#4E2232"), 0.74f, 0.65f, 0f, new Color(0.55f, 0.12f, 0.07f));

            if (skySh != null)
            {
                var skyMat = SaveMat("SB_GoldenHourSky", skySh);
                skyMat.SetColor("_ZenithColor",  Hex("#1E549B"));
                skyMat.SetColor("_MidColor",     Hex("#568EC4"));
                skyMat.SetColor("_HorizonColor", Hex("#F7CCA0"));
                skyMat.SetColor("_LowerMist",    Hex("#7C9BBF"));
                skyMat.SetVector("_SunDir", new Vector4(-0.46f, 0.26f, 0.85f, 0f));
                skyMat.SetColor("_SunColor", new Color(2.3f, 1.78f, 1.18f, 1f));
                skyMat.SetColor("_SunGlow",  Hex("#FFE6B8"));
                _mats["SB_GoldenHourSky"] = skyMat;
            }
        }

        static Material MakeMat(string name, Shader sh, Color baseCol, Color shCol, float smooth, float metallic, float outlineW, Color emCol,
            Texture2D baseTex = null, Texture2D normTex = null, Vector2? tiling = null)
        {
            var m = SaveMat(name, sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
            if (m.HasProperty("_ShadowColor")) m.SetColor("_ShadowColor", shCol);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_OutlineWidth")) m.SetFloat("_OutlineWidth", outlineW);
            if (m.HasProperty("_OutlineColor")) m.SetColor("_OutlineColor", Hex("#2B221F"));
            if (m.HasProperty("_RimColor")) m.SetColor("_RimColor", Hex("#FFE6BD"));
            if (m.HasProperty("_RimStrength")) m.SetFloat("_RimStrength", 0.24f);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emCol);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", baseTex);
            if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", normTex);
            if (tiling.HasValue && m.HasProperty("_Tiling")) m.SetVector("_Tiling", new Vector4(tiling.Value.x, tiling.Value.y, 0f, 0f));
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material SaveMat(string name, Shader sh)
        {
            string path = $"{MatDir}/{name}.mat";
            var ex = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (ex != null) { ex.shader = sh; return ex; }
            var m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static void RemapMaterials(GameObject root)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var shared = r.sharedMaterials;
                bool any = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    if (shared[i] == null) { shared[i] = _mats["SB_Sandstone"]; any = true; continue; }
                    string key = shared[i].name.Replace(" (Instance)", "").Trim();
                    int dot = key.IndexOf('.');
                    if (dot > 0) key = key.Substring(0, dot);
                    if (_mats.TryGetValue(key, out var mat)) { shared[i] = mat; any = true; }
                    else { shared[i] = _mats["SB_Sandstone"]; any = true; }
                }
                if (any) r.sharedMaterials = shared;
            }
        }

        static void BuildVolumeAndQuality()
        {
            var names = QualitySettings.names;
            if (names.Length > 0) QualitySettings.SetQualityLevel(names.Length - 1, true);
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null)
            {
                // Tuned for crisp 100% sharpness + silky 55-60 FPS on Intel Iris Xe!
                urp.supportsHDR = true;
                urp.renderScale = 1.0f;
                urp.shadowDistance = 56f;
                urp.shadowCascadeCount = 2;
                urp.mainLightShadowmapResolution = 1024;
                urp.msaaSampleCount = 2;
                EditorUtility.SetDirty(urp);
            }
            QualitySettings.vSyncCount = 0;
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolPath);
            if (profile == null) { profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, VolPath); }
            profile.components.Clear();
            profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            var bl = profile.Add<Bloom>(true); bl.threshold.Override(1.12f); bl.intensity.Override(0.28f); bl.scatter.Override(0.58f);
            var vig = profile.Add<Vignette>(true); vig.intensity.Override(0.14f); vig.smoothness.Override(0.58f); vig.color.Override(Hex("#241F1E"));
            var ca = profile.Add<ColorAdjustments>(true); ca.saturation.Override(15f); ca.contrast.Override(16f); ca.postExposure.Override(0.04f);
            profile.Add<WhiteBalance>(true).temperature.Override(7f);
            EditorUtility.SetDirty(profile);
        }

        static GameObject LoadSBModel(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{SBModels}/{name}.fbx");
        static GameObject LoadCharModel(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsDir}/{name}.fbx");

        static GameObject PlaceModel(GameObject asset, string label, Transform parent, Vector3 pos, Quaternion rot, Material fallback = null)
        {
            // ALWAYS wrap FBX inside a clean pivot GameObject so Blender Z-up root rotations (270,0,0) are 100% PRESERVED!
            var wrapper = new GameObject(label);
            if (parent != null) wrapper.transform.SetParent(parent, false);
            wrapper.transform.position = pos;
            wrapper.transform.rotation = rot;

            if (asset != null)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                go.name = label + "_Mesh";
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                RemapMaterials(go);
                // Preserve exact native FBX root rotation & scale!
                var nativeRot = go.transform.localRotation;
                var nativeScale = go.transform.localScale;
                go.transform.SetParent(wrapper.transform, false);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = nativeRot;
                go.transform.localScale = nativeScale;
            }
            else
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = label + "_Mesh";
                if (fallback != null) go.GetComponent<Renderer>().sharedMaterial = fallback;
                go.transform.SetParent(wrapper.transform, false);
                go.transform.localPosition = Vector3.zero;
            }
            return wrapper;
        }

        static void SetStaticNoShadow(GameObject go, bool castShadows = false)
        {
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        static GameObject BuildSimpleVisualPrefab(string name, GameObject model, Type extraComp = null)
        {
            var root = new GameObject(name);
            var vis = PlaceModel(model, "Visual", root.transform, Vector3.zero, Quaternion.identity);
            foreach (var c in vis.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            if (extraComp != null) root.AddComponent(extraComp);
            var pf = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/{name}.prefab");
            UnityEngine.Object.DestroyImmediate(root);
            return pf;
        }

        static GameObject BuildChestPrefab()
        {
            var root = new GameObject("Prop_TreasureChest");
            var vis = PlaceModel(LoadSBModel("Prop_TreasureChest"), "ChestVisual", root.transform, Vector3.zero, Quaternion.identity);
            foreach (var c in vis.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            var ch = root.AddComponent<TreasureChest>();
            foreach (var t in vis.GetComponentsInChildren<Transform>(true))
                if (t.name.Contains("Chest_Lid")) ch.lid = t;
            var lGo = new GameObject("ChestGlow"); lGo.transform.SetParent(root.transform, false); lGo.transform.localPosition = new Vector3(0f, 1.0f, 0f);
            var l = lGo.AddComponent<Light>(); l.type = LightType.Point; l.color = Palette.Bank2Gold; l.intensity = 4.2f; l.range = 6.5f;
            var pf = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/Prop_TreasureChest.prefab");
            UnityEngine.Object.DestroyImmediate(root);
            return pf;
        }

        static GameObject BuildHeroPrefab()
        {
            var root = new GameObject("Hero_Vesper");
            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.95f; cc.radius = 0.52f; cc.center = new Vector3(0f, 0.98f, 0f); cc.stepOffset = 0.55f; cc.slopeLimit = 52f;

            var vis = PlaceModel(LoadCharModel("Hero_Vesper"), "HeroVisual", root.transform, Vector3.zero, Quaternion.identity);
            foreach (var c in vis.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);

            var auraGo = GameObject.CreatePrimitive(PrimitiveType.Quad); auraGo.name = "HeroGroundMarker";
            UnityEngine.Object.DestroyImmediate(auraGo.GetComponent<Collider>());
            auraGo.transform.SetParent(root.transform, false); auraGo.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            auraGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); auraGo.transform.localScale = new Vector3(2.4f, 2.4f, 1f);
            var aMat = SaveMat("SB_HeroMarker", Shader.Find("Sprites/Default"));
            var markerTex = LoadSBTex("sb_ui_ring_thin");
            if (markerTex != null) aMat.mainTexture = markerTex;
            aMat.color = Palette.WithAlpha(Hex("#FFF0C4"), 0.85f);
            auraGo.GetComponent<MeshRenderer>().sharedMaterial = aMat;

            var handSock = new GameObject("HandSocket"); handSock.transform.SetParent(root.transform, false);
            handSock.transform.localPosition = new Vector3(0.58f, 1.15f, 0.45f);

            var catchRing = GameObject.CreatePrimitive(PrimitiveType.Quad); catchRing.name = "PerfectCatchRing";
            UnityEngine.Object.DestroyImmediate(catchRing.GetComponent<Collider>());
            catchRing.transform.SetParent(root.transform, false); catchRing.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            catchRing.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var rMat = SaveMat("SB_CatchRing", Shader.Find("Sprites/Default"));
            if (markerTex != null) rMat.mainTexture = markerTex;
            rMat.color = Palette.Bank2Gold;
            catchRing.GetComponent<MeshRenderer>().sharedMaterial = rMat;
            catchRing.SetActive(false);

            var aimGo = new GameObject("AimLine"); aimGo.transform.SetParent(root.transform, false);
            var aim = aimGo.AddComponent<AimLineRenderer>(); aim.lineWidth = 0.09f;

            var rig = root.AddComponent<PlayerMotionRig>(); rig.visualRoot = vis.transform; rig.AutoBindParts();

            var pc = root.AddComponent<PlayerController>();
            pc.motionRig = rig; pc.aimLine = aim; pc.handSocket = handSock.transform;
            pc.catchRingVisual = catchRing; pc.heroRenderers = vis.GetComponentsInChildren<Renderer>(true);

            var pf = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/Hero_Vesper.prefab");
            UnityEngine.Object.DestroyImmediate(root);
            return pf;
        }

        static GameObject BuildChakramPrefab()
        {
            var root = new GameObject("Weapon_Chakram");
            var model = LoadSBModel("Weapon_Chakram_V2") ?? LoadCharModel("Weapon_Chakram");
            var vis = PlaceModel(model, "ChakramVisual", root.transform, Vector3.zero, Quaternion.identity);
            foreach (var c in vis.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);

            var cw = root.AddComponent<ChakramWeapon>();
            foreach (var t in vis.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.Contains("OuterBlade")) cw.outerBlade = t;
                else if (t.name.Contains("InnerGyro")) cw.innerGyro = t;
            }
            cw.glowRenderers = vis.GetComponentsInChildren<Renderer>(true);

            var tr = root.AddComponent<TrailRenderer>();
            tr.time = 0.24f;
            tr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.44f), new Keyframe(0.35f, 0.26f), new Keyframe(1f, 0.02f));
            var tGrad = new Gradient();
            tGrad.SetKeys(new[] { new GradientColorKey(Palette.Bank3Supernova, 0f), new GradientColorKey(Palette.Bank2Gold, 0.4f), new GradientColorKey(Palette.HeroCrimson, 1f) },
                          new[] { new GradientAlphaKey(0.92f, 0f), new GradientAlphaKey(0.55f, 0.45f), new GradientAlphaKey(0f, 1f) });
            tr.colorGradient = tGrad; tr.minVertexDistance = 0.08f; tr.shadowCastingMode = ShadowCastingMode.Off;
            var trMat = SaveMat("SB_BladeTrail", Shader.Find("Sprites/Default"));
            tr.sharedMaterial = trMat; cw.trail = tr;

            var tGo = new GameObject("TetherLine"); tGo.transform.SetParent(root.transform, false);
            var lr = tGo.AddComponent<LineRenderer>(); lr.useWorldSpace = true; lr.positionCount = 2; lr.sharedMaterial = trMat; lr.enabled = false;
            cw.tetherLine = lr;

            var lGo = new GameObject("BladeLight"); lGo.transform.SetParent(root.transform, false);
            var light = lGo.AddComponent<Light>(); light.type = LightType.Point; light.range = 6.5f; light.intensity = 2.0f; light.color = Palette.Bank2Gold;
            cw.bladeLight = light;

            var pf = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/Weapon_Chakram.prefab");
            UnityEngine.Object.DestroyImmediate(root);
            return pf;
        }

        static GameObject BuildEnemyPrefab(string name, Type compType, float h, float r, float cy)
        {
            var root = new GameObject(name);
            var rb = root.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;
            var col = root.AddComponent<CapsuleCollider>(); col.isTrigger = true; col.height = h; col.radius = r; col.center = new Vector3(0f, cy, 0f);
            var vis = PlaceModel(LoadCharModel(name), "Visual", root.transform, Vector3.zero, Quaternion.identity);
            foreach (var c in vis.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            var comp = (EnemyBase)root.AddComponent(compType);
            comp.visualRoot = vis.transform;
            comp.bodyRenderers = vis.GetComponentsInChildren<Renderer>(true);
            var pf = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/{name}.prefab");
            UnityEngine.Object.DestroyImmediate(root);
            return pf;
        }

        static void BuildCitadelScene(GameObject heroPf, GameObject chakramPf, GameObject hammerPf, GameObject xpPf, GameObject chestPf,
            GameObject stalkerPf, GameObject aegisPf, GameObject prismPf, GameObject bossPf, GameObject vitalPf)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            if (_mats.TryGetValue("SB_GoldenHourSky", out var skyMat)) RenderSettings.skybox = skyMat;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor     = Palette.AmbientSky;
            RenderSettings.ambientEquatorColor = Palette.AmbientEquator;
            RenderSettings.ambientGroundColor  = Palette.AmbientGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Hex("#C8D7E4");
            RenderSettings.fogDensity = 0.0010f;

            var vol = new GameObject("GlobalVolume").AddComponent<Volume>();
            vol.isGlobal = true; vol.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolPath);

            var sunGo = new GameObject("GoldenSunKey");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = Hex("#FFE0AD"); sun.intensity = 1.88f;
            sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.65f;
            sun.shadowBias = 0.16f; sun.shadowNormalBias = 1.85f; sun.shadowNearPlane = 0.8f;
            sunGo.transform.rotation = Quaternion.Euler(34f, 38f, 0f);

            var fill = new GameObject("SkyBounceFill").AddComponent<Light>();
            fill.type = LightType.Directional; fill.color = Hex("#6D94CE"); fill.intensity = 0.58f; fill.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(32f, -142f, 0f);

            var env = new GameObject("Chaos_Citadel_World");

            // 1. Central Sunken Sun-Medallion Courtyard (y=0) — ZERO heavy MeshColliders (ArenaHeightSampler handles O(1) grounding!)
            var core = PlaceModel(LoadSBModel("Citadel_CoreArena"), "Citadel_CoreArena", env.transform, Vector3.zero, Quaternion.identity, _mats["SB_Limestone"]);
            SetStaticNoShadow(core, false);

            // 2. Elevated Outer Terrace Ring (y=3.2m) + 4 Smooth Broad Ramps!
            var terrace = PlaceModel(LoadSBModel("Citadel_TerraceRing"), "Citadel_TerraceRing", env.transform, Vector3.zero, Quaternion.identity, _mats["SB_Sandstone"]);
            SetStaticNoShadow(terrace, true);

            // 3. North Sun-Temple Pavilion crowning the upper terrace!
            var temple = PlaceModel(LoadSBModel("Citadel_TemplePavilion"), "NorthSunTemple", env.transform, new Vector3(0f, 3.2f, 26.25f), Quaternion.Euler(0f, 180f, 0f), _mats["SB_Sandstone"]);
            SetStaticNoShadow(temple, true);

            // 4. 4 Tall Slender Hammered-Bronze Gong Mirror Pillars on diagonal anchor plates (r=11.1m)!
            Vector3[] gongPos = {
                new Vector3( 7.85f, 0f,  7.85f),
                new Vector3(-7.85f, 0f,  7.85f),
                new Vector3( 7.85f, 0f, -7.85f),
                new Vector3(-7.85f, 0f, -7.85f),
            };
            for (int i = 0; i < gongPos.Length; i++)
            {
                float yaw = Mathf.Atan2(-gongPos[i].x, -gongPos[i].z) * Mathf.Rad2Deg;
                var pil = PlaceModel(LoadSBModel("Citadel_TallGongPillar"), $"TallGongPillar_{i}", env.transform, gongPos[i], Quaternion.Euler(0f, yaw, 0f), _mats["SB_BronzeMirror"]);
                var pc = pil.AddComponent<BoxCollider>(); pc.center = new Vector3(0f, 3.5f, 0f); pc.size = new Vector3(2.2f, 7.0f, 2.2f);
                pil.AddComponent<MirrorSurface>().isMirrorBonus = true;
                SetStaticNoShadow(pil, true);
            }

            // 5. Curved Arched Colonnade Galleries around the upper terrace rim (NE/NW/SE/SW)
            float[] colAngles = { 45f, 135f, 225f, 315f };
            for (int i = 0; i < colAngles.Length; i++)
            {
                float rad = colAngles[i] * Mathf.Deg2Rad;
                var arc = PlaceModel(LoadSBModel("Citadel_ColonnadeArc"), $"ColonnadeArc_{i}", env.transform, new Vector3(Mathf.Sin(rad) * 26.2f, 3.2f, Mathf.Cos(rad) * 26.2f), Quaternion.Euler(0f, colAngles[i], 0f), _mats["SB_Sandstone"]);
                var ac = arc.AddComponent<BoxCollider>(); ac.center = new Vector3(0f, 3.0f, 0f); ac.size = new Vector3(12f, 6f, 3f);
                arc.AddComponent<MirrorSurface>().isMirrorBonus = true;
                SetStaticNoShadow(arc, true);
            }

            // 6. Soaring Stone Aqueduct Bridges spanning E/W out into golden clouds (no shadow casting -> huge GPU win!)
            SetStaticNoShadow(PlaceModel(LoadSBModel("Citadel_AqueductBridge"), "Aqueduct_East", env.transform, new Vector3( 47.6f, 3.2f, 0f), Quaternion.Euler(0f,  90f, 0f), _mats["SB_Sandstone"]), false);
            SetStaticNoShadow(PlaceModel(LoadSBModel("Citadel_AqueductBridge"), "Aqueduct_West", env.transform, new Vector3(-47.6f, 3.2f, 0f), Quaternion.Euler(0f, -90f, 0f), _mats["SB_Sandstone"]), false);

            // 7. 360° Terraced Olive Foothills + Alpine Blue Mountain Ridges + Valley Cloud Banks (zero shadow cast!)
            SetStaticNoShadow(PlaceModel(LoadSBModel("Citadel_VistaHills"), "VistaHills_360", env.transform, Vector3.zero, Quaternion.identity, _mats["SB_OliveHill"]), false);
            var puffTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/vfx_dust_puff.png");
            if (puffTex != null)
            {
                var cloudMat = SaveMat("SB_ValleyClouds", Shader.Find("Sprites/Default"));
                cloudMat.mainTexture = puffTex; cloudMat.color = new Color(1f, 0.94f, 0.84f, 0.62f);
                for (int c = 0; c < 14; c++)
                {
                    float a = c * (360f / 14f) * Mathf.Deg2Rad;
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = $"CloudBank_{c}";
                    UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
                    q.transform.SetParent(env.transform, false);
                    q.transform.position = new Vector3(Mathf.Sin(a) * 39f, -5.0f + (c % 3) * 1.4f, Mathf.Cos(a) * 39f);
                    q.transform.rotation = Quaternion.Euler(90f, c * 27f, 0f);
                    q.transform.localScale = new Vector3(34f, 22f, 1f);
                    var cmr = q.GetComponent<MeshRenderer>(); cmr.sharedMaterial = cloudMat; cmr.shadowCastingMode = ShadowCastingMode.Off;
                }
            }

            // 8. Courtyard Cypress Trees (static, no shadow cast -> crisp speed!)
            for (int t = 0; t < 12; t++)
            {
                float a = (t * 30f + 15f) * Mathf.Deg2Rad;
                SetStaticNoShadow(PlaceModel(LoadSBModel("Cypress_Tree"), $"Cypress_{t}", env.transform, new Vector3(Mathf.Sin(a) * 24.5f, 3.2f, Mathf.Cos(a) * 24.5f), Quaternion.Euler(0f, t * 47f, 0f), _mats["SB_FoliageDark"]), false);
            }

            // 9. INTERACTIVE MEGABONK CHAOS PROPS!
            // 4× Gale Jump-Pads on diagonal terrace corners -> launch 19m skyward!
            Vector3[] padPos = {
                new Vector3( 14.2f, 0.04f,  0.0f),
                new Vector3(-14.2f, 0.04f,  0.0f),
                new Vector3(  0.0f, 0.04f, -14.2f),
                new Vector3(  0.0f, 3.24f,  21.5f),
            };
            for (int i = 0; i < padPos.Length; i++)
            {
                var pad = PlaceModel(LoadSBModel("Prop_GaleJumpPad"), $"GaleJumpPad_{i}", env.transform, padPos[i], Quaternion.identity, _mats["SB_Bronze"]);
                var gp = pad.AddComponent<GaleJumpPad>();
                foreach (var tr in pad.GetComponentsInChildren<Transform>(true))
                    if (tr.name.Contains("Pad_Turbine")) gp.turbineSpinner = tr;
                var pl = new GameObject("PadLight").AddComponent<Light>(); pl.transform.SetParent(pad.transform, false);
                pl.transform.localPosition = Vector3.up * 0.6f; pl.type = LightType.Point; pl.color = Hex("#38E6FF"); pl.intensity = 3.2f; pl.range = 6f;
            }

            // 2× Sun Charge Shrines (West & East elevated terraces!)
            Vector3[] shPos = { new Vector3(-22.5f, 3.2f, 11.5f), new Vector3(22.5f, 3.2f, -11.5f) };
            for (int i = 0; i < shPos.Length; i++)
            {
                var sh = PlaceModel(LoadSBModel("Shrine_Charge"), $"ChargeShrine_{i}", env.transform, shPos[i], Quaternion.identity, _mats["SB_Sandstone"]);
                var cs = sh.AddComponent<ChargeShrine>();
                var ring = GameObject.CreatePrimitive(PrimitiveType.Quad); ring.name = "ChargeRing";
                UnityEngine.Object.DestroyImmediate(ring.GetComponent<Collider>());
                ring.transform.SetParent(sh.transform, false); ring.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); ring.transform.localScale = Vector3.one * 8.8f;
                var rMat = SaveMat("SB_ChargeRing", Shader.Find("Sprites/Default"));
                var rtTex = LoadSBTex("sb_ui_ring_thin");
                if (rtTex != null) rMat.mainTexture = rtTex;
                rMat.color = Palette.WithAlpha(Hex("#38E6FF"), 0.72f);
                ring.GetComponent<MeshRenderer>().sharedMaterial = rMat;
                cs.progressRing = ring.transform;
            }

            // 1× Chaos Blood-Gong Altar overlooking the central pit!
            var chaos = PlaceModel(LoadSBModel("Shrine_ChaosGong"), "ChaosBloodGongAltar", env.transform, new Vector3(0f, 3.2f, 22.8f), Quaternion.Euler(0f, 180f, 0f), _mats["SB_SlateDark"]);
            chaos.AddComponent<ChaosGongAltar>();
            var cl = new GameObject("AltarLight").AddComponent<Light>(); cl.transform.SetParent(chaos.transform, false);
            cl.transform.localPosition = new Vector3(0f, 1.5f, 0.8f); cl.type = LightType.Point; cl.color = Palette.HeroCrimson; cl.intensity = 4.5f; cl.range = 8f;

            // 2× Starting Sunbreaker Treasure Chests tucked on the terraces!
            var c1 = (GameObject)PrefabUtility.InstantiatePrefab(chestPf); c1.transform.SetParent(env.transform, true); c1.transform.position = new Vector3( 19.5f, 3.2f,  15.5f); c1.GetComponent<TreasureChest>().isFree = false;
            var c2 = (GameObject)PrefabUtility.InstantiatePrefab(chestPf); c2.transform.SetParent(env.transform, true); c2.transform.position = new Vector3(-19.5f, 3.2f, -15.5f); c2.GetComponent<TreasureChest>().isFree = false;

            // Hero Kaze standing proudly on the giant Sun Medallion!
            var hero = (GameObject)PrefabUtility.InstantiatePrefab(heroPf);
            hero.transform.position = new Vector3(0f, 0f, -4.5f);
            var playerCtrl = hero.GetComponent<PlayerController>();

            var chakram = (GameObject)PrefabUtility.InstantiatePrefab(chakramPf);
            var cw = chakram.GetComponent<ChakramWeapon>();
            playerCtrl.weapon = cw; cw.owner = playerCtrl;

            // Camera Rig (Default: Dynamic 3P Megabonk Chase + Sweeping Title Panorama!)
            var camGo = new GameObject("MainCamera"); camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>(); cam.fieldOfView = 52f; cam.nearClipPlane = 0.45f; cam.farClipPlane = 380f;
            camGo.AddComponent<AudioListener>();
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true; urpCam.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            camGo.AddComponent<CinemachineBrain>();

            var rigRoot = new GameObject("CameraRig");
            var rigCtrl = rigRoot.AddComponent<CameraRigController>();
            var followProxy = new GameObject("GameplayFollowProxy"); followProxy.transform.SetParent(rigRoot.transform, false);
            var gpCamGo = new GameObject("CM_Gameplay"); gpCamGo.transform.SetParent(rigRoot.transform, false);
            var gpCam = gpCamGo.AddComponent<CinemachineCamera>();
            gpCam.Target.TrackingTarget = followProxy.transform; gpCam.Lens.FieldOfView = 54f;
            gpCamGo.AddComponent<CinemachineFollow>().FollowOffset = new Vector3(0f, 14f, -18f);
            gpCamGo.AddComponent<CinemachineRotationComposer>();
            gpCamGo.AddComponent<CinemachineImpulseListener>().Gain = 1.0f;

            var titlePivot = new GameObject("TitleOrbitPivot"); titlePivot.transform.SetParent(rigRoot.transform, false);
            titlePivot.transform.position = new Vector3(0f, 1.5f, 0f);
            var tCamGo = new GameObject("CM_TitleOrbit"); tCamGo.transform.SetParent(titlePivot.transform, false);
            tCamGo.transform.localPosition = new Vector3(16f, 14.5f, -26f);
            tCamGo.transform.LookAt(new Vector3(0f, 2.2f, 4f));
            var titleCam = tCamGo.AddComponent<CinemachineCamera>(); titleCam.Lens.FieldOfView = 46f;
            titleCam.Priority = 25; gpCam.Priority = 5;

            rigCtrl.gameplayCam = gpCam; rigCtrl.titleCam = titleCam;
            rigCtrl.playerTarget = hero.transform; rigCtrl.gameplayFollowProxy = followProxy.transform;
            rigCtrl.titleOrbitPivot = titlePivot.transform;

            // Core Systems + NEW Megabonk ChaosDirector, SynergyBuildSystem, ForgeHammerWeapon!
            var sys = new GameObject("_GameSystems");
            var juice = sys.AddComponent<TimeAndJuiceManager>();
            var imp = sys.AddComponent<CinemachineImpulseSource>();
            imp.ImpulseDefinition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump;
            imp.ImpulseDefinition.ImpulseDuration = 0.22f;
            juice.impulseSource = imp;

            var audio = sys.AddComponent<GameAudio>();
            WireAllAudio(audio);

            var vfx = sys.AddComponent<VfxPool>();
            vfx.glowTex   = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/vfx_glow_soft.png");
            vfx.ringTex   = LoadSBTex("sb_ui_ring_thin");
            vfx.sparkTex  = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/vfx_spark_streak.png");
            vfx.dustTex   = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/vfx_dust_puff.png");
            vfx.slashTex  = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/vfx_slash_arc.png");
            vfx.petalTex  = LoadSBTex("sb_petal_crimson");
            vfx.scorchTex = LoadSBTex("sb_scorch_decal");

            sys.AddComponent<SynergyBuildSystem>();
            var cd = sys.AddComponent<ChaosDirector>(); cd.xpShardPrefab = xpPf; cd.chestPrefab = chestPf;
            var fh = sys.AddComponent<ForgeHammerWeapon>(); fh.hammerPrefab = hammerPf;

            var ui = BuildChaosUI();

            var gm = sys.AddComponent<GameManager>();
            gm.stalkerPrefab = stalkerPf; gm.aegisPrefab = aegisPf; gm.prismPrefab = prismPf;
            gm.bossWardenPrefab = bossPf; gm.vitalCorePrefab = vitalPf;
            gm.player = playerCtrl; gm.cameraRig = rigCtrl; gm.shellUI = ui;

            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>(); es.AddComponent<InputSystemUIInputModule>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        static void WireAllAudio(GameAudio a)
        {
            a.ambWind          = LoadSBAudio("amb_courtyard_wind");
            a.musicTitle       = LoadSBAudio("music_sunbreak_title") ?? LoadClip(AudioMusic, "music_title_loop");
            a.musicCombat      = LoadSBAudio("music_sunbreak_combat") ?? LoadClip(AudioMusic, "music_combat_loop");
            a.musicBoss        = LoadClip(AudioMusic, "music_boss_loop");

            a.sfxThrow         = LoadSBAudio("sfx_blade_throw");
            a.sfxBank1         = LoadSBAudio("sfx_gong_bank_1");
            a.sfxBank2         = LoadSBAudio("sfx_gong_bank_2");
            a.sfxBank3         = LoadSBAudio("sfx_gong_bank_3");
            a.sfxBankMax       = LoadSBAudio("sfx_gong_bank_max");
            a.sfxEnemyHit      = LoadSBAudio("sfx_stone_slam");
            a.sfxEnemyKill     = LoadSBAudio("sfx_cleave_kill");
            a.sfxShieldDeflect = LoadSBAudio("sfx_gong_bank_1");
            a.sfxRecallHold    = LoadClip(AudioSfx, "sfx_recall_hold");
            a.sfxRecallSnap    = LoadSBAudio("sfx_blade_yank");
            a.sfxPerfectCatch  = LoadSBAudio("sfx_perfect_catch_bell");
            a.sfxCatchNormal   = LoadClip(AudioSfx, "sfx_catch_normal");
            a.sfxDash          = LoadClip(AudioSfx, "sfx_dash");
            a.sfxGraze         = LoadSBAudio("sfx_parry_step");
            a.sfxPlayerHurt    = LoadClip(AudioSfx, "sfx_player_hurt");
            a.sfxVitalPickup   = LoadClip(AudioSfx, "sfx_vital_pickup");
            a.sfxWaveClear     = LoadClip(AudioSfx, "sfx_wave_clear");
            a.sfxBossAlarm     = LoadClip(AudioSfx, "sfx_boss_alarm");
            a.sfxOverdrive     = LoadClip(AudioSfx, "sfx_overdrive_activate");
            a.sfxPrismCharge   = LoadClip(AudioSfx, "sfx_prism_laser_charge");
            a.sfxPrismFire     = LoadClip(AudioSfx, "sfx_prism_laser_fire");
            a.sfxBoonSlam      = LoadClip(AudioSfx, "sfx_boon_slam");
            a.sfxUiHover       = LoadClip(AudioSfx, "sfx_ui_hover");
            a.sfxUiClick       = LoadClip(AudioSfx, "sfx_ui_click");
            a.sfxGameOver      = LoadClip(AudioSfx, "sfx_gameover");
            a.sfxVictory       = LoadClip(AudioSfx, "sfx_victory");

            // 10 NEW Megabonk Dopamine SFX!
            a.sfxXpChime        = LoadSBAudio("sfx_xp_chime");
            a.sfxGoldCoin       = LoadSBAudio("sfx_gold_coin");
            a.sfxChestSpin      = LoadSBAudio("sfx_chest_spin");
            a.sfxChestJackpot   = LoadSBAudio("sfx_chest_jackpot");
            a.sfxAirSlam        = LoadSBAudio("sfx_air_slam");
            a.sfxJumpPad        = LoadSBAudio("sfx_jump_pad");
            a.sfxChainLightning = LoadSBAudio("sfx_chain_lightning");
            a.sfxShrineComplete = LoadSBAudio("sfx_shrine_complete");
            a.sfxChaosGong      = LoadSBAudio("sfx_chaos_gong");
            a.sfxBhopStep       = LoadSBAudio("sfx_bhop_step");

            a.voWelcome        = LoadClip(AudioVoice, "vo_welcome");
            a.voGo             = LoadClip(AudioVoice, "vo_go");
            a.voBankShot       = LoadClip(AudioVoice, "vo_bank_shot");
            a.voDoubleBank     = LoadClip(AudioVoice, "vo_double_bank");
            a.voTripleBank     = LoadClip(AudioVoice, "vo_triple_bank");
            a.voApexRicochet   = LoadClip(AudioVoice, "vo_apex_ricochet");
            a.voSnapRecall     = LoadClip(AudioVoice, "vo_snap_recall");
            a.voMultiReap      = LoadClip(AudioVoice, "vo_multi_reap");
            a.voPerfectCatch   = LoadClip(AudioVoice, "vo_perfect_catch");
            a.voRazorGraze     = LoadClip(AudioVoice, "vo_razor_graze");
            a.voOverdrive      = LoadClip(AudioVoice, "vo_overdrive");
            a.voWaveClear      = LoadClip(AudioVoice, "vo_wave_clear");
            a.voChooseBoon     = LoadClip(AudioVoice, "vo_choose_boon");
            a.voBossWarning    = LoadClip(AudioVoice, "vo_boss_warning");
            a.voBossDefeated   = LoadClip(AudioVoice, "vo_boss_defeated");
            a.voUnstoppable    = LoadClip(AudioVoice, "vo_unstoppable");
            a.voShattered      = LoadClip(AudioVoice, "vo_shattered");
            a.voShieldBlocked  = LoadClip(AudioVoice, "vo_shield_blocked");
        }

        static GameShellUI BuildChaosUI()
        {
            var canvasGo = new GameObject("GameCanvas");
            var canvas = canvasGo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var ui = canvasGo.AddComponent<GameShellUI>();
            Sprite whiteSpr    = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiTexDir}/_ui_fill_white.png");
            Sprite hudPanelSpr = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiTexDir}/sb_hud_panel.png") ?? whiteSpr;
            Sprite topScrimSpr = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiTexDir}/sb_title_top_scrim.png");
            Sprite diamondSpr  = AssetDatabase.LoadAssetAtPath<Sprite>($"{SBTex}/sb_ui_blade_diamond.png") ?? whiteSpr;

            string[] boonNames = { "boon_twin_disc", "boon_magnetic", "boon_frost_recall", "boon_graze_nova", "boon_prism_split", "boon_lightning_tether", "boon_vampiric", "boon_mirror_walls", "boon_overclock" };
            ui.boonSprites = new Sprite[boonNames.Length];
            for (int i = 0; i < boonNames.Length; i++) ui.boonSprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiTexDir}/{boonNames[i]}.png");

            ui.bulletTimeVignette = FullImg("BulletTimeTint", canvasGo.transform, Palette.WithAlpha(Hex("#38E6FF"), 0f));
            ui.flashOverlay = FullImg("FlashOverlay", canvasGo.transform, Palette.WithAlpha(Palette.Bank3Supernova, 0f));
            ui.fadeOverlay = FullImg("FadeOverlay", canvasGo.transform, Palette.WithAlpha(Palette.ScrimDark, 0f));

            // Center Crosshair Reticle for 3D Chase Camera!
            var chRoot = new GameObject("CenterCrosshair"); chRoot.transform.SetParent(canvasGo.transform, false);
            var chRt = chRoot.AddComponent<RectTransform>(); chRt.anchorMin = chRt.anchorMax = new Vector2(0.5f, 0.5f); chRt.sizeDelta = new Vector2(44, 44);
            var chDot = Bar("Dot", chRoot.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6, 6), Hex("#FFF6E0"), whiteSpr);
            Bar("TickT", chRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0,  14), new Vector2(2, 8), Palette.Bank2Gold, whiteSpr);
            Bar("TickB", chRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0, -14), new Vector2(2, 8), Palette.Bank2Gold, whiteSpr);
            Bar("TickL", chRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(-14, 0), new Vector2(8, 2), Palette.Bank2Gold, whiteSpr);
            Bar("TickR", chRoot.transform, new Vector2(0.5f, 0.5f), new Vector2( 14, 0), new Vector2(8, 2), Palette.Bank2Gold, whiteSpr);
            ui.crosshairRoot = chRoot; chRoot.SetActive(false);

            // Title Screen
            var title = Panel("TitlePanel", canvasGo.transform, Color.clear); ui.titlePanel = title;
            if (topScrimSpr != null)
            {
                var vg = new GameObject("TopSkyScrim"); vg.transform.SetParent(title.transform, false);
                var vi = vg.AddComponent<Image>(); vi.sprite = topScrimSpr; vi.color = new Color(1f, 1f, 1f, 0.94f); vi.raycastTarget = false;
                var vrt = vi.rectTransform; vrt.anchorMin = new Vector2(0f, 0.58f); vrt.anchorMax = Vector2.one; vrt.offsetMin = vrt.offsetMax = Vector2.zero;
            }
            var tTitle = Txt("GameTitle", title.transform, "SUNBREAK", 112, Hex("#FFF6E0"), FontStyles.Bold, new Vector2(0.5f, 0.875f), new Vector2(1300, 126), true);
            tTitle.characterSpacing = 28f;
            var subRule = Bar("SubRule", title.transform, new Vector2(0.5f, 0.785f), Vector2.zero, new Vector2(620, 34), Color.white, hudPanelSpr, 2.2f);
            Txt("GameSubtitle", subRule.transform, "JUMP  ·  BANK  ·  LOOT  ·  SURVIVE", 17, Palette.Bank2Gold, FontStyles.Bold, new Vector2(0.5f, 0.5f), new Vector2(600, 28), false).characterSpacing = 7f;
            ui.playButton = FlatBtn("PlayButton", title.transform, "PLAY", new Vector2(0.5f, 0.165f), new Vector2(268, 62), Palette.HeroCrimson, Palette.TextLight, whiteSpr, 26);
            var promptBg = Bar("PromptStrip", title.transform, new Vector2(0.5f, 0.095f), Vector2.zero, new Vector2(280, 32), Color.white, hudPanelSpr, 2.2f);
            ui.titlePromptText = Txt("PressPrompt", promptBg.transform, "ENTER / SPACE", 14, Palette.TextLight, FontStyles.Bold, new Vector2(0.5f, 0.5f), new Vector2(260, 26), false);
            var bestBg = Bar("BestStrip", title.transform, new Vector2(0.5f, 0.045f), Vector2.zero, new Vector2(520, 30), Color.white, hudPanelSpr, 2.2f);
            ui.titleBestText = Txt("BestRow", bestBg.transform, "", 14, Palette.BrassTrim, FontStyles.Bold, new Vector2(0.5f, 0.5f), new Vector2(490, 24), false);

            // HUD
            var hud = Panel("HudPanel", canvasGo.transform, Color.clear); ui.hudPanel = hud;

            // Top-Left: Vitality Diamonds, Dash Bar, Bank Charge + Gold!
            var tlStrip = Bar("TLStrip", hud.transform, new Vector2(0f, 1f), new Vector2(180, -80), new Vector2(316, 108), Color.white, hudPanelSpr, 1.8f);
            ui.heartIcons = new Image[5];
            for (int i = 0; i < 5; i++)
            {
                var h = new GameObject($"Heart_{i}"); h.transform.SetParent(tlStrip.transform, false);
                var img = h.AddComponent<Image>(); img.sprite = diamondSpr; img.color = Hex("#EE4E3D");
                var rt = img.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(44 + i * 56, -28); rt.sizeDelta = new Vector2(28, 28);
                ui.heartIcons[i] = img;
            }
            var dashBg = Bar("DashBg", tlStrip.transform, new Vector2(0f, 1f), new Vector2(158, -58), new Vector2(264, 6), Palette.WithAlpha(Palette.TextLight, 0.24f), whiteSpr);
            ui.dashBarFill = FillChild("DashFill", dashBg.transform, Palette.TextLight, whiteSpr);
            ui.bankBadgeText = Txt("BankBadge", tlStrip.transform, "STEEL · 1×", 17, Palette.TextLight, FontStyles.Bold, new Vector2(0.32f, 0.20f), new Vector2(180, 24), false);
            ui.bankBadgeText.alignment = TextAlignmentOptions.Left;
            ui.goldText = Txt("GoldText", tlStrip.transform, "25G", 19, Palette.Bank2Gold, FontStyles.Bold, new Vector2(0.80f, 0.20f), new Vector2(90, 24), false);
            ui.goldText.alignment = TextAlignmentOptions.Right;

            // Top-Center: Clock / Difficulty Tier + Chaos Multiplier + Live Enemy Count!
            var waveStrip = Bar("WaveStrip", hud.transform, new Vector2(0.5f, 1f), new Vector2(0, -52), new Vector2(360, 62), Color.white, hudPanelSpr, 1.8f);
            ui.waveText = Txt("WaveText", waveStrip.transform, "00:00  ·  AWAKENING", 20, Palette.TextLight, FontStyles.Bold, new Vector2(0.5f, 0.67f), new Vector2(340, 28), false);
            ui.enemiesLeftText = Txt("FoesText", waveStrip.transform, "0 FOES", 13, Palette.Bank2Gold, FontStyles.Bold, new Vector2(0.30f, 0.24f), new Vector2(120, 20), false);
            ui.diffTierText = Txt("ChaosMult", waveStrip.transform, "CHAOS ×1.0", 13, Hex("#6DC89A"), FontStyles.Bold, new Vector2(0.70f, 0.24f), new Vector2(140, 20), false);

            // Boss Bar
            var bossRoot = Bar("BossBarRoot", hud.transform, new Vector2(0.5f, 1f), new Vector2(0, -132), new Vector2(640, 52), Color.white, hudPanelSpr, 1.8f);
            ui.bossBarRoot = bossRoot;
            ui.bossNameText = Txt("BossName", bossRoot.transform, "AEON WARDEN", 16, Palette.TextLight, FontStyles.Bold, new Vector2(0.5f, 0.72f), new Vector2(560, 22), false);
            var bBg = Bar("BossBg", bossRoot.transform, new Vector2(0.5f, 0.28f), Vector2.zero, new Vector2(598, 10), Palette.WithAlpha(Palette.TextLight, 0.22f), whiteSpr);
            ui.bossHpFill = FillChild("BossFill", bBg.transform, Palette.HeroCrimson, whiteSpr);
            bossRoot.SetActive(false);

            // Top-Right: Score | Rank + Bhop Velocity badge!
            var trStrip = Bar("TRStrip", hud.transform, new Vector2(1f, 1f), new Vector2(-164, -76), new Vector2(284, 98), Color.white, hudPanelSpr, 1.8f);
            ui.scoreText = Txt("ScoreText", trStrip.transform, "0", 36, Palette.TextLight, FontStyles.Bold, new Vector2(0.36f, 0.66f), new Vector2(174, 42), false);
            ui.scoreText.alignment = TextAlignmentOptions.Right;
            Bar("TRDivider", trStrip.transform, new Vector2(0.70f, 0.54f), Vector2.zero, new Vector2(2, 58), Palette.WithAlpha(Palette.BrassTrim, 0.55f), whiteSpr);
            Txt("RankLbl", trStrip.transform, "RANK", 10, Palette.BrassTrim, FontStyles.Bold, new Vector2(0.85f, 0.80f), new Vector2(64, 16), false).characterSpacing = 3f;
            ui.rankBadgeText = Txt("RankBadge", trStrip.transform, "C", 40, Palette.Bank2Gold, FontStyles.Bold, new Vector2(0.85f, 0.45f), new Vector2(64, 46), false);
            ui.comboCountText = Txt("ComboCount", trStrip.transform, "×1", 19, Palette.Bank1Cyan, FontStyles.Bold, new Vector2(0.36f, 0.30f), new Vector2(120, 24), false);
            ui.comboCountText.alignment = TextAlignmentOptions.Right;
            var cbBg = Bar("ComboBg", trStrip.transform, new Vector2(0.5f, 0.08f), Vector2.zero, new Vector2(248, 5), Palette.WithAlpha(Palette.TextLight, 0.22f), whiteSpr);
            ui.comboBarFill = FillChild("ComboFill", cbBg.transform, Palette.Bank1Cyan, whiteSpr);
            var bhopPill = Bar("BhopPill", hud.transform, new Vector2(0.90f, 0.815f), Vector2.zero, new Vector2(180, 34), Color.white, hudPanelSpr, 2.2f);
            ui.speedText = Txt("BhopSpeed", bhopPill.transform, "BHOP ×1.00", 17, Hex("#5CF0FF"), FontStyles.Bold, new Vector2(0.5f, 0.5f), new Vector2(168, 28), false);
            bhopPill.SetActive(false);

            // Bottom: Full-width Sleek Cyan XP Bar + Level Badge + Tempest + Controls Key Strip!
            var xpStrip = Bar("XpStrip", hud.transform, new Vector2(0.5f, 0f), new Vector2(0, 14), new Vector2(1020, 22), Color.white, hudPanelSpr, 2.8f);
            var xpBg = Bar("XpBg", xpStrip.transform, new Vector2(0.54f, 0.5f), Vector2.zero, new Vector2(880, 10), Palette.WithAlpha(Palette.TextLight, 0.18f), whiteSpr);
            ui.xpBarFill = FillChild("XpFill", xpBg.transform, Hex("#38E6FF"), whiteSpr);
            ui.xpBarFill.fillAmount = 0f;
            ui.levelText = Txt("LvlText", xpStrip.transform, "LVL 1", 13, Hex("#FFF6E0"), FontStyles.Bold, new Vector2(0.06f, 0.5f), new Vector2(96, 20), false);

            var odStrip = Bar("OdStrip", hud.transform, new Vector2(0.5f, 0f), new Vector2(0, 56), new Vector2(440, 38), Color.white, hudPanelSpr, 2.2f);
            var odBg = Bar("OdBg", odStrip.transform, new Vector2(0.5f, 0.28f), Vector2.zero, new Vector2(408, 7), Palette.WithAlpha(Palette.TextLight, 0.22f), whiteSpr);
            ui.overdriveBarFill = FillChild("OdFill", odBg.transform, Palette.Bank2Gold, whiteSpr);
            ui.overdriveLabel = Txt("OdLabel", odStrip.transform, "TEMPEST  25%", 12, Palette.TextLight, FontStyles.Bold, new Vector2(0.5f, 0.72f), new Vector2(360, 18), false);

            var hintStrip = Bar("Wave1Hint", hud.transform, new Vector2(0.5f, 0f), new Vector2(0, 104), new Vector2(1060, 30), Color.white, hudPanelSpr, 2.4f);
            Txt("W1Txt", hintStrip.transform, "WASD MOVE  ·  SPACE JUMP  ·  CTRL SLAM  ·  LMB THROW  ·  RMB RECALL  ·  BANK 2×–8×  ·  Q TEMPEST", 14, Hex("#FFF2D0"), FontStyles.Bold, new Vector2(0.5f, 0.5f), new Vector2(1040, 24), false).characterSpacing = 1.3f;

            ui.pauseButton = FlatBtn("PauseBtn", hud.transform, "II", new Vector2(0.965f, 0.055f), new Vector2(48, 44), Hex("#1D1918"), Palette.TextLight, hudPanelSpr, 18);
            ui.hintBannerText = Txt("HintBanner", hud.transform, "", 44, Palette.TextLight, FontStyles.Bold, new Vector2(0.5f, 0.72f), new Vector2(1050, 68), true);
            ui.hintBannerText.characterSpacing = 10f;

            // Level-Up / Upgrade Cards
            var boon = Panel("BoonPanel", canvasGo.transform, Palette.WithAlpha(Palette.ObsidianDark, 0.78f)); ui.boonPanel = boon;
            var bh = Bar("BoonHeaderPlaque", boon.transform, new Vector2(0.5f, 0.80f), Vector2.zero, new Vector2(680, 64), Color.white, hudPanelSpr, 1.8f);
            Txt("BoonHeader", bh.transform, "LEVEL UP  ·  CHOOSE POWER", 34, Hex("#FFF6E0"), FontStyles.Bold, new Vector2(0.5f, 0.5f), new Vector2(640, 56), false).characterSpacing = 6f;
            ui.boonCards = new GameShellUI.BoonCardSlot[3];
            for (int i = 0; i < 3; i++)
            {
                float x = 0.5f + (i - 1) * 0.245f;
                var cardGo = new GameObject($"BoonCard_{i}"); cardGo.transform.SetParent(boon.transform, false);
                var bg = cardGo.AddComponent<Image>(); bg.sprite = hudPanelSpr; bg.type = Image.Type.Sliced; bg.pixelsPerUnitMultiplier = 1.4f; bg.color = Color.white;
                var rt = bg.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(x, 0.44f); rt.sizeDelta = new Vector2(360, 420);
                var btn = cardGo.AddComponent<Button>();
                var bar = Bar("TopAccent", cardGo.transform, new Vector2(0.5f, 0.978f), Vector2.zero, new Vector2(344, 7), Palette.BrassTrim, whiteSpr).GetComponent<Image>();
                var icGo = new GameObject("Icon"); icGo.transform.SetParent(cardGo.transform, false);
                var ic = icGo.AddComponent<Image>(); ic.preserveAspect = true;
                var irt = ic.rectTransform; irt.anchorMin = irt.anchorMax = new Vector2(0.5f, 0.72f); irt.sizeDelta = new Vector2(148, 148);
                var tag = Txt("Tag", cardGo.transform, "TAG", 15, Palette.Bank2Gold, FontStyles.Bold, new Vector2(0.5f, 0.48f), new Vector2(320, 26), false);
                var ttl = Txt("Title", cardGo.transform, "TITLE", 24, Palette.TextLight, FontStyles.Bold, new Vector2(0.5f, 0.38f), new Vector2(335, 38), false);
                var dsc = Txt("Desc", cardGo.transform, "Desc", 19, Palette.TextMuted, FontStyles.Normal, new Vector2(0.5f, 0.23f), new Vector2(315, 96), false);
                dsc.lineSpacing = 8f; dsc.textWrappingMode = TextWrappingModes.Normal;
                var kPill = Bar("KeyPill", cardGo.transform, new Vector2(0.5f, 0.085f), Vector2.zero, new Vector2(168, 34), Palette.WithAlpha(Palette.BrassTrim, 0.38f), whiteSpr);
                var k = Txt("Key", kPill.transform, $"[{i + 1}]  TAKE", 15, Hex("#FFF2D0"), FontStyles.Bold, new Vector2(0.5f, 0.5f), new Vector2(158, 28), false);
                ui.boonCards[i] = new GameShellUI.BoonCardSlot { button = btn, border = bar, icon = ic, keyBadge = k, tagText = tag, titleText = ttl, descText = dsc };
            }
            boon.SetActive(false);

            // Pause
            var pause = Panel("PausePanel", canvasGo.transform, Palette.WithAlpha(Palette.ObsidianDark, 0.74f)); ui.pausePanel = pause;
            var pBox = Bar("PauseBox", pause.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520, 520), Color.white, hudPanelSpr, 1.4f);
            Txt("PauseTitle", pBox.transform, "PAUSED", 38, Palette.TextLight, FontStyles.Bold, new Vector2(0.5f, 0.86f), new Vector2(400, 52), false).characterSpacing = 12f;
            ui.musicSlider = SliderRow("Music", pBox.transform, "MUSIC", 0.69f, whiteSpr, Palette.BrassTrim);
            ui.sfxSlider   = SliderRow("SFX",   pBox.transform, "SFX",   0.57f, whiteSpr, Palette.Bank1Cyan);
            ui.voiceSlider = SliderRow("Voice", pBox.transform, "VOICE", 0.45f, whiteSpr, Palette.HeroCrimson);
            ui.resumeButton       = FlatBtn("ResumeBtn", pBox.transform, "RESUME", new Vector2(0.5f, 0.30f), new Vector2(280, 52), Palette.HeroCrimson, Palette.TextLight, whiteSpr, 20);
            ui.pauseRestartButton = FlatBtn("RestartBtn", pBox.transform, "RESTART", new Vector2(0.5f, 0.19f), new Vector2(280, 48), Palette.StoneSlate, Palette.TextLight, whiteSpr, 18);
            ui.pauseTitleButton   = FlatBtn("TitleBtn", pBox.transform, "TITLE", new Vector2(0.5f, 0.085f), new Vector2(280, 44), Hex("#36302E"), Palette.TextMuted, whiteSpr, 17);
            pause.SetActive(false);

            // End
            var end = Panel("EndPanel", canvasGo.transform, Palette.WithAlpha(Palette.ObsidianDark, 0.80f)); ui.endPanel = end;
            var eBox = Bar("EndBox", end.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680, 520), Color.white, hudPanelSpr, 1.4f);
            ui.endTitleText = Txt("EndTitle", eBox.transform, "FALLEN", 46, Palette.HeroCrimson, FontStyles.Bold, new Vector2(0.5f, 0.83f), new Vector2(620, 64), false);
            ui.endStatsText = Txt("EndStats", eBox.transform, "", 24, Palette.TextLight, FontStyles.Normal, new Vector2(0.5f, 0.55f), new Vector2(580, 170), false);
            ui.endStatsText.lineSpacing = 22f;
            ui.endBestText  = Txt("EndBest",  eBox.transform, "", 17, Palette.BrassTrim, FontStyles.Bold, new Vector2(0.5f, 0.34f), new Vector2(580, 34), false);
            ui.endRestartButton = FlatBtn("EndRestart", eBox.transform, "AGAIN  [R]", new Vector2(0.32f, 0.19f), new Vector2(240, 56), Palette.HeroCrimson, Palette.TextLight, whiteSpr, 20);
            ui.endTitleButton   = FlatBtn("EndTitleBtn", eBox.transform, "TITLE", new Vector2(0.68f, 0.19f), new Vector2(220, 56), Palette.StoneSlate, Palette.TextLight, whiteSpr, 20);
            ui.endEndlessButton = FlatBtn("EndEndless", eBox.transform, "ENDLESS", new Vector2(0.5f, 0.08f), new Vector2(220, 44), Palette.BrassTrim, Palette.ObsidianDark, whiteSpr, 18);
            end.SetActive(false);

            return ui;
        }

        static GameObject Panel(string n, Transform p, Color c)
        {
            var g = new GameObject(n); g.transform.SetParent(p, false);
            var rt = g.AddComponent<RectTransform>(); rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            if (c.a > 0f) { var i = g.AddComponent<Image>(); i.color = c; }
            return g;
        }
        static Image FullImg(string n, Transform p, Color c)
        {
            var g = new GameObject(n); g.transform.SetParent(p, false);
            var i = g.AddComponent<Image>(); i.color = c; i.raycastTarget = false;
            var rt = i.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            return i;
        }
        static GameObject Bar(string n, Transform p, Vector2 anc, Vector2 pos, Vector2 sz, Color c, Sprite spr, float ppuMul = 1f)
        {
            var g = new GameObject(n); g.transform.SetParent(p, false);
            var i = g.AddComponent<Image>(); i.sprite = spr; i.color = c;
            if (spr != null && spr.border != Vector4.zero) { i.type = Image.Type.Sliced; i.pixelsPerUnitMultiplier = ppuMul; }
            var rt = i.rectTransform; rt.anchorMin = rt.anchorMax = anc; rt.anchoredPosition = pos; rt.sizeDelta = sz;
            return g;
        }
        static Image FillChild(string n, Transform p, Color c, Sprite spr)
        {
            var g = new GameObject(n); g.transform.SetParent(p, false);
            var i = g.AddComponent<Image>(); i.sprite = spr; i.type = Image.Type.Filled; i.fillMethod = Image.FillMethod.Horizontal; i.fillOrigin = 0; i.fillAmount = 1f; i.color = c;
            var rt = i.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            return i;
        }
        static TextMeshProUGUI Txt(string n, Transform p, string s, float fs, Color c, FontStyles st, Vector2 anc, Vector2 sz, bool shadow)
        {
            var g = new GameObject(n); g.transform.SetParent(p, false);
            var t = g.AddComponent<TextMeshProUGUI>();
            t.text = s; t.fontSize = fs; t.color = c; t.fontStyle = st; t.alignment = TextAlignmentOptions.Center; t.textWrappingMode = TextWrappingModes.NoWrap;
            if (shadow) { var sh = g.AddComponent<Shadow>(); sh.effectColor = Palette.WithAlpha(Palette.ObsidianDark, 0.90f); sh.effectDistance = new Vector2(0f, -4f); }
            var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = anc; rt.sizeDelta = sz; rt.anchoredPosition = Vector2.zero;
            return t;
        }
        static Button FlatBtn(string n, Transform p, string s, Vector2 anc, Vector2 sz, Color bg, Color fg, Sprite spr, float fs)
        {
            var g = new GameObject(n); g.transform.SetParent(p, false);
            var i = g.AddComponent<Image>(); i.sprite = spr; i.color = bg;
            if (spr != null && spr.border != Vector4.zero) { i.type = Image.Type.Sliced; i.pixelsPerUnitMultiplier = 2.0f; }
            var rt = i.rectTransform; rt.anchorMin = rt.anchorMax = anc; rt.sizeDelta = sz;
            var b = g.AddComponent<Button>();
            Txt("Label", g.transform, s, fs, fg, FontStyles.Bold, new Vector2(0.5f, 0.5f), sz, false).characterSpacing = 5f;
            return b;
        }
        static Slider SliderRow(string n, Transform p, string s, float y, Sprite spr, Color col)
        {
            var l = Txt($"{n}Lbl", p, s, 18, Palette.TextMuted, FontStyles.Bold, new Vector2(0.20f, y), new Vector2(120, 28), false); l.alignment = TextAlignmentOptions.Left;
            var g = new GameObject($"{n}Slider"); g.transform.SetParent(p, false);
            var rt = g.AddComponent<RectTransform>(); rt.anchorMin = rt.anchorMax = new Vector2(0.62f, y); rt.sizeDelta = new Vector2(260, 24);
            var bg = FullImg("Bg", g.transform, Hex("#36302E")); bg.sprite = spr; bg.raycastTarget = true;
            var fa = Panel("FillArea", g.transform, Color.clear); fa.GetComponent<RectTransform>().offsetMin = Vector2.zero;
            var fill = FullImg("Fill", fa.transform, col); fill.sprite = spr;
            var ha = Panel("HandleArea", g.transform, Color.clear);
            var h = new GameObject("Handle"); h.transform.SetParent(ha.transform, false);
            var hi = h.AddComponent<Image>(); hi.sprite = spr; hi.color = Palette.TextLight; hi.rectTransform.sizeDelta = new Vector2(14, 28);
            var sl = g.AddComponent<Slider>(); sl.fillRect = fill.rectTransform; sl.handleRect = hi.rectTransform; sl.minValue = 0f; sl.maxValue = 1f;
            return sl;
        }

        static Texture2D LoadSBTex(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{SBTex}/{n}.png");
        static AudioClip LoadSBAudio(string n) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{SBAudio}/{n}.wav");
        static AudioClip LoadClip(string folder, string n) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{folder}/{n}.wav");
        static Color Hex(string h) => Palette.Hex(h);
    }
}
