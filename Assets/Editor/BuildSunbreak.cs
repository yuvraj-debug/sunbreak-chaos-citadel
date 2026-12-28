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
    /// Complete SUNBREAK sunlit sky-citadel scene & asset builder.
    /// ZERO neon-black slop: golden-hour Mediterranean sky, weathered limestone flagstones,
    /// carved sandstone arches, rippling crimson banners, hammered bronze gong mirrors,
    /// cypress trees, sweeping mountain horizon, tight 3/4 action camera, minimal editorial UI!
    /// </summary>
    public static class BuildSunbreak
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
            var stalkerPf = BuildEnemyPrefab("Enemy_Stalker", typeof(EnemyStalker), 1.6f, 0.72f, 0.9f);
            var aegisPf   = BuildEnemyPrefab("Enemy_Aegis",   typeof(EnemyAegis),   2.2f, 0.98f, 1.1f);
            var prismPf   = BuildEnemyPrefab("Enemy_Prism",   typeof(EnemyPrism),   2.5f, 0.85f, 1.35f);
            var bossPf    = BuildEnemyPrefab("Boss_AeonWarden", typeof(BossAeonWarden), 4.6f, 1.65f, 2.4f);
            var vitalPf   = BuildVitalCorePrefab();

            BuildSunbreakScene(heroPf, chakramPf, stalkerPf, aegisPf, prismPf, bossPf, vitalPf);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            var hsp = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiTexDir}/sb_hud_panel.png");
            var trCheck = GameObject.Find("TRStrip");
            return $"SUNBREAK_BUILD_OK border={hsp?.border} trDiv={trCheck?.transform.Find("TRDivider") != null} rankLbl={trCheck?.transform.Find("RankLbl") != null} sc={GameObject.Find("TopSkyScrim") != null}";
        }

        static void EnsureFolders()
        {
            string[] dirs = {
                "Assets/Sunbreak", SBModels, SBTex, SBAudio, MatDir,
                PrefabDir, "Assets/Scenes", "Assets/Settings", UiTexDir
            };
            foreach (var d in dirs)
            {
                if (!AssetDatabase.IsValidFolder(d))
                {
                    string parent = Path.GetDirectoryName(d).Replace('\\', '/');
                    AssetDatabase.CreateFolder(parent, Path.GetFileName(d));
                }
            }
        }

        static void EnsureTmpEssentials()
        {
            if (TMP_Settings.instance == null)
            {
                try { TMP_PackageResourceImporter.ImportResources(true, false, false); }
                catch (Exception ex) { Debug.LogWarning($"TMP import note: {ex.Message}"); }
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
                    if (path.Contains("sb_hud_panel"))
                    {
                        var wantB = new Vector4(10, 10, 10, 10);
                        if (ti.spriteBorder != wantB) { ti.spriteBorder = wantB; ch = true; }
                    }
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

            // World Materials (cool Mediterranean slate-blue shadows vs warm golden sunlit limestone & burnished bronze!)
            _mats["SB_Limestone"]    = MakeMat("SB_Limestone",    surfSh, Color.white, Hex("#4C6B9E"), 0.16f, 0.0f, 0f, Color.black, floorAlb, floorNorm, Vector2.one);
            _mats["SB_Sandstone"]    = MakeMat("SB_Sandstone",    surfSh, Color.white, Hex("#486696"), 0.14f, 0.0f, 0f, Color.black, sandAlb, sandNorm, new Vector2(1.5f, 1.5f));
            _mats["SB_SlateDark"]    = MakeMat("SB_SlateDark",    surfSh, Hex("#6B7588"), Hex("#3E547A"), 0.24f, 0.08f, 0f, Color.black, sandAlb, sandNorm, new Vector2(2f, 2f));
            _mats["SB_Terracotta"]   = MakeMat("SB_Terracotta",   surfSh, Color.white, Hex("#4E4A70"), 0.20f, 0.0f, 0f, Color.black, terraAlb, terraNorm, new Vector2(1.6f, 1.6f));
            _mats["SB_Bronze"]       = MakeMat("SB_Bronze",       litSh,  Hex("#A6773A"), Hex("#4E495A"), 0.68f, 0.85f, 0.004f, Color.black);
            _mats["SB_BronzeMirror"] = MakeMat("SB_BronzeMirror", surfSh, Color.white, Hex("#525468"), 0.84f, 0.90f, 0f, new Color(0.16f, 0.10f, 0.03f), gongAlb, gongNorm, Vector2.one);
            _mats["SB_TimberDark"]   = MakeMat("SB_TimberDark",   litSh,  Hex("#6A4E3B"), Hex("#3A3B52"), 0.18f, 0.0f, 0.004f, Color.black);
            _mats["SB_FoliageDark"]  = MakeMat("SB_FoliageDark",  litSh,  Hex("#334D38"), Hex("#243A3B"), 0.12f, 0.0f, 0.005f, Color.black);
            _mats["SB_FoliageLight"] = MakeMat("SB_FoliageLight", litSh,  Hex("#5A7B4B"), Hex("#314A3E"), 0.18f, 0.0f, 0.004f, Color.black);
            _mats["SB_MountainFar"]  = MakeMat("SB_MountainFar",  surfSh, Hex("#8BA1BA"), Hex("#5A7191"), 0.06f, 0.0f, 0f, Color.black);
            _mats["SB_ObsidianCore"] = MakeMat("SB_ObsidianCore", litSh,  Hex("#2F2928"), Hex("#1E202C"), 0.38f, 0.22f, 0.005f, Color.black);

            // Rippling crimson war-banner cloth!
            var clothMat = SaveMat("SB_CrimsonCloth", clothSh);
            clothMat.SetColor("_BaseColor", Color.white);
            if (bannerAlb != null) clothMat.SetTexture("_BaseMap", bannerAlb);
            clothMat.SetColor("_ShadowColor", Hex("#4E353F"));
            clothMat.SetFloat("_WindSpeed", 3.4f);
            clothMat.SetFloat("_WindAmp", 0.28f);
            _mats["SB_CrimsonCloth"] = clothMat;

            // Character & Weapon Material Remaps (crisp daylight contrast against bright limestone!)
            _mats["Mat_HeroCeramic"]   = MakeMat("Mat_HeroCeramic",   litSh, Hex("#F4EFE4"), Hex("#4A5C7E"), 0.36f, 0.14f, 0.006f, Color.black);
            _mats["Mat_HeroCrimson"]   = MakeMat("Mat_HeroCrimson",   litSh, Hex("#B82D2A"), Hex("#4A2535"), 0.20f, 0.0f,  0.005f, Color.black);
            _mats["Mat_ObsidianDark"]  = MakeMat("Mat_ObsidianDark",  litSh, Hex("#2A2628"), Hex("#1C2438"), 0.38f, 0.25f, 0.006f, Color.black);
            _mats["Mat_StoneSlate"]    = MakeMat("Mat_StoneSlate",    litSh, Hex("#525866"), Hex("#323F58"), 0.25f, 0.12f, 0.004f, Color.black);
            _mats["Mat_BrassTrim"]     = _mats["SB_Bronze"];
            _mats["Mat_EnemyCarapace"] = MakeMat("Mat_EnemyCarapace", litSh, Hex("#2B2629"), Hex("#1D2234"), 0.44f, 0.38f, 0.007f, Color.black);
            _mats["Mat_EnemySlate"]    = MakeMat("Mat_EnemySlate",    litSh, Hex("#4C4144"), Hex("#2D3044"), 0.34f, 0.22f, 0.006f, Color.black);
            _mats["Mat_EnemyThreat"]   = MakeMat("Mat_EnemyThreat",   litSh, Hex("#E2392B"), Hex("#6E1E28"), 0.48f, 0.12f, 0.004f, new Color(1.15f, 0.22f, 0.14f));
            foreach (var k in new[] { "Mat_HeroCeramic", "Mat_HeroCrimson", "Mat_EnemyCarapace", "Mat_EnemySlate" })
            {
                _mats[k].SetFloat("_RimStrength", 0.56f);
                _mats[k].SetColor("_RimColor", k.Contains("Hero") ? Hex("#FFE6B3") : Hex("#FF7D5C"));
            }
            _mats["Mat_EnergyCyan"]    = MakeMat("Mat_EnergyCyan",    litSh, Hex("#E27A2B"), Hex("#7D3A18"), 0.72f, 0.65f, 0.004f, new Color(1.1f, 0.45f, 0.10f));
            _mats["Mat_EnergyAmber"]   = MakeMat("Mat_EnergyAmber",   litSh, Hex("#F2A62E"), Hex("#7D4E1A"), 0.78f, 0.70f, 0.004f, new Color(1.25f, 0.72f, 0.15f));
            _mats["Mat_EnergyGold"]    = MakeMat("Mat_EnergyGold",    litSh, Hex("#E5A436"), Hex("#705428"), 0.85f, 0.85f, 0.003f, new Color(1.2f, 0.80f, 0.22f));
            _mats["Mat_EnergyEmerald"] = MakeMat("Mat_EnergyEmerald", litSh, Hex("#4EA862"), Hex("#22523D"), 0.55f, 0.15f, 0.004f, new Color(0.28f, 0.85f, 0.42f));
            _mats["Mat_MirrorPanel"]   = _mats["SB_BronzeMirror"];
            _mats["Mat_FloorBasalt"]   = _mats["SB_Limestone"];
            _mats["Mat_ShieldEnergy"]  = MakeMat("Mat_ShieldEnergy",  litSh, Hex("#BA392C"), Hex("#4E2232"), 0.72f, 0.68f, 0.006f, new Color(0.55f, 0.12f, 0.08f));

            // Rich Mediterranean Golden-Hour Skybox (vibrant azure zenith -> sunlit apricot horizon -> layered cloud valley below!)
            if (skySh != null)
            {
                var skyMat = SaveMat("SB_GoldenHourSky", skySh);
                skyMat.SetColor("_ZenithColor",  Hex("#1E5094"));
                skyMat.SetColor("_MidColor",     Hex("#5288BD"));
                skyMat.SetColor("_HorizonColor", Hex("#F5C992"));
                skyMat.SetColor("_LowerMist",    Hex("#6E8FB2"));
                skyMat.SetVector("_SunDir", new Vector4(-0.42f, 0.28f, 0.86f, 0f));
                skyMat.SetColor("_SunColor", new Color(2.2f, 1.72f, 1.15f, 1f));
                skyMat.SetColor("_SunGlow",  Hex("#FFE2AE"));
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
            if (m.HasProperty("_BaseMap") && baseTex != null) m.SetTexture("_BaseMap", baseTex);
            if (m.HasProperty("_BumpMap") && normTex != null) m.SetTexture("_BumpMap", normTex);
            if (tiling.HasValue && m.HasProperty("_Tiling")) m.SetVector("_Tiling", new Vector4(tiling.Value.x, tiling.Value.y, 0f, 0f));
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
                    else
                    {
                        shared[i] = _mats["SB_Sandstone"];
                        any = true;
                    }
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
                urp.supportsHDR = true;
                urp.renderScale = 1.0f;
                urp.shadowDistance = 75f;
                urp.msaaSampleCount = 4;
                EditorUtility.SetDirty(urp);
            }

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolPath);
            if (profile == null) { profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, VolPath); }
            profile.components.Clear();

            var tm = profile.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.ACES);
            var bloom = profile.Add<Bloom>(true); bloom.threshold.Override(1.18f); bloom.intensity.Override(0.24f); bloom.scatter.Override(0.55f);
            var vig = profile.Add<Vignette>(true); vig.intensity.Override(0.16f); vig.smoothness.Override(0.55f); vig.color.Override(Hex("#241F1E"));
            var ca = profile.Add<ColorAdjustments>(true); ca.saturation.Override(16f); ca.contrast.Override(18f); ca.postExposure.Override(0.0f);
            var wb = profile.Add<WhiteBalance>(true); wb.temperature.Override(6f);
            EditorUtility.SetDirty(profile);
        }

        static GameObject LoadSBModel(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{SBModels}/{name}.fbx");
        static GameObject LoadCharModel(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsDir}/{name}.fbx");

        static GameObject PlaceModel(GameObject asset, string fallbackName, Transform parent, Vector3 pos, Quaternion rot, Material fallbackMat = null)
        {
            GameObject go;
            if (asset != null)
            {
                go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                go.name = fallbackName;
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                RemapMaterials(go);
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = fallbackName;
                if (fallbackMat != null) go.GetComponent<Renderer>().sharedMaterial = fallbackMat;
            }
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            return go;
        }

        static GameObject BuildHeroPrefab()
        {
            var root = new GameObject("Hero_Vesper");
            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.9f; cc.radius = 0.52f; cc.center = new Vector3(0f, 0.95f, 0f); cc.stepOffset = 0.25f;

            var vis = PlaceModel(LoadCharModel("Hero_Vesper"), "HeroVisual", root.transform, Vector3.zero, Quaternion.identity);
            foreach (var c in vis.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);

            // Crisp warm-gold ground ring beneath Kaze so player NEVER loses sight of hero!
            var auraGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            auraGo.name = "HeroGroundMarker";
            UnityEngine.Object.DestroyImmediate(auraGo.GetComponent<Collider>());
            auraGo.transform.SetParent(root.transform, false);
            auraGo.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            auraGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            auraGo.transform.localScale = new Vector3(2.55f, 2.55f, 1f);
            var aMat = SaveMat("SB_HeroMarker", Shader.Find("Sprites/Default"));
            var markerTex = LoadSBTex("sb_ui_ring_thin");
            if (markerTex != null) aMat.mainTexture = markerTex;
            aMat.color = Palette.WithAlpha(Hex("#FFF0C4"), 0.96f);
            auraGo.GetComponent<MeshRenderer>().sharedMaterial = aMat;

            var handSock = new GameObject("HandSocket");
            handSock.transform.SetParent(root.transform, false);
            handSock.transform.localPosition = new Vector3(0.55f, 1.12f, 0.45f);

            // Refined antique-bronze catch timing ring (ultra thin, NOT chunky neon!)
            var catchRing = GameObject.CreatePrimitive(PrimitiveType.Quad);
            catchRing.name = "PerfectCatchRing";
            UnityEngine.Object.DestroyImmediate(catchRing.GetComponent<Collider>());
            catchRing.transform.SetParent(root.transform, false);
            catchRing.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            catchRing.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var rMat = SaveMat("SB_CatchRing", Shader.Find("Sprites/Default"));
            var rTex = LoadSBTex("sb_ui_ring_thin");
            if (rTex != null) rMat.mainTexture = rTex;
            rMat.color = Palette.Bank2Gold;
            catchRing.GetComponent<MeshRenderer>().sharedMaterial = rMat;
            catchRing.SetActive(false);

            var aimGo = new GameObject("AimLine"); aimGo.transform.SetParent(root.transform, false);
            var aim = aimGo.AddComponent<AimLineRenderer>();
            aim.lineWidth = 0.09f;

            var rig = root.AddComponent<PlayerMotionRig>();
            rig.visualRoot = vis.transform;
            rig.AutoBindParts();

            var pc = root.AddComponent<PlayerController>();
            pc.motionRig = rig;
            pc.aimLine = aim;
            pc.handSocket = handSock.transform;
            pc.catchRingVisual = catchRing;
            pc.heroRenderers = vis.GetComponentsInChildren<Renderer>(true);

            var pf = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/Hero_Vesper.prefab");
            UnityEngine.Object.DestroyImmediate(root);
            return pf;
        }

        static GameObject BuildChakramPrefab()
        {
            var root = new GameObject("Weapon_Chakram");
            var vis = PlaceModel(LoadCharModel("Weapon_Chakram"), "ChakramVisual", root.transform, Vector3.zero, Quaternion.identity);
            foreach (var c in vis.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);

            var cw = root.AddComponent<ChakramWeapon>();
            foreach (var t in vis.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.Contains("OuterBlade")) cw.outerBlade = t;
                else if (t.name.Contains("InnerGyro")) cw.innerGyro = t;
            }
            cw.glowRenderers = vis.GetComponentsInChildren<Renderer>(true);

            var tr = root.AddComponent<TrailRenderer>();
            tr.time = 0.20f;
            tr.widthCurve = new AnimationCurve(
                new Keyframe(0.0f, 0.38f),
                new Keyframe(0.35f, 0.24f),
                new Keyframe(1.0f, 0.02f)
            );
            var tGrad = new Gradient();
            tGrad.SetKeys(
                new[] { new GradientColorKey(Palette.Bank3Supernova, 0f), new GradientColorKey(Palette.Bank2Gold, 0.35f), new GradientColorKey(Palette.Bank1Cyan, 1f) },
                new[] { new GradientAlphaKey(0.88f, 0f), new GradientAlphaKey(0.52f, 0.45f), new GradientAlphaKey(0f, 1f) }
            );
            tr.colorGradient = tGrad;
            tr.minVertexDistance = 0.08f;
            tr.shadowCastingMode = ShadowCastingMode.Off;
            var trMat = SaveMat("SB_BladeTrail", Shader.Find("Sprites/Default"));
            tr.sharedMaterial = trMat;
            cw.trail = tr;

            var tGo = new GameObject("TetherLine"); tGo.transform.SetParent(root.transform, false);
            var lr = tGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = true; lr.positionCount = 2; lr.sharedMaterial = trMat; lr.enabled = false;
            cw.tetherLine = lr;

            var lGo = new GameObject("BladeLight"); lGo.transform.SetParent(root.transform, false);
            var light = lGo.AddComponent<Light>();
            light.type = LightType.Point; light.range = 5.5f; light.intensity = 1.6f; light.color = Palette.Bank1Cyan;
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

        static GameObject BuildVitalCorePrefab()
        {
            var root = new GameObject("VitalCorePickup");
            var vis = PlaceModel(LoadCharModel("Prop_VitalCore"), "Visual", root.transform, Vector3.zero, Quaternion.identity);
            foreach (var c in vis.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            root.AddComponent<VitalCorePickup>();
            var pf = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/VitalCorePickup.prefab");
            UnityEngine.Object.DestroyImmediate(root);
            return pf;
        }

        static void BuildSunbreakScene(GameObject heroPf, GameObject chakramPf, GameObject stalkerPf, GameObject aegisPf, GameObject prismPf, GameObject bossPf, GameObject vitalPf)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // BRIGHT GOLDEN-HOUR DAYLIGHT SKY, COOL SKY-BLUE BOUNCE, WARM VALLEY HAZE!
            if (_mats.TryGetValue("SB_GoldenHourSky", out var skyMat)) RenderSettings.skybox = skyMat;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor     = Palette.AmbientSky;
            RenderSettings.ambientEquatorColor = Palette.AmbientEquator;
            RenderSettings.ambientGroundColor  = Palette.AmbientGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Hex("#C9D6E2");
            RenderSettings.fogDensity = 0.0026f;

            var volGo = new GameObject("GlobalVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolPath);

            // Crisp Warm Low Golden-Hour Sun with TUNED shadow biases (kills ALL wall shadow acne!)
            var sunGo = new GameObject("GoldenSunKey");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Hex("#FFE0AD");
            sun.intensity = 1.88f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.68f;
            sun.shadowBias = 0.16f;
            sun.shadowNormalBias = 1.95f;
            sun.shadowNearPlane = 0.6f;
            sunGo.transform.rotation = Quaternion.Euler(36f, 40f, 0f);

            var skyFillGo = new GameObject("SkyBounceFill");
            var skyFill = skyFillGo.AddComponent<Light>();
            skyFill.type = LightType.Directional;
            skyFill.color = Hex("#6D93CC");
            skyFill.intensity = 0.56f;
            skyFill.shadows = LightShadows.None;
            skyFillGo.transform.rotation = Quaternion.Euler(32f, -140f, 0f);

            var env = new GameObject("Sunbreak_Courtyard");

            // Courtyard Limestone Floor (strictly y=0 walkable deck!) + Grounded Exterior Terraced Stone Plinth Skirt!
            var floor = PlaceModel(LoadSBModel("Courtyard_Floor"), "Courtyard_Floor", env.transform, Vector3.zero, Quaternion.identity, _mats["SB_Limestone"]);
            var fc = floor.AddComponent<BoxCollider>(); fc.center = new Vector3(0f, -0.5f, 0f); fc.size = new Vector3(36f, 1f, 36f);

            // Crisp continuous octagonal antique-bronze floor inlay (eliminates built-in floor ring z-fighting!)
            var octRingGo = new GameObject("OctagonBronzeInlay");
            octRingGo.transform.SetParent(env.transform, false);
            var octLr = octRingGo.AddComponent<LineRenderer>();
            octLr.useWorldSpace = true; octLr.loop = true; octLr.positionCount = 8;
            octLr.startWidth = 0.28f; octLr.endWidth = 0.28f;
            octLr.alignment = LineAlignment.TransformZ;
            octRingGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var octMat = SaveMat("SB_OctInlay", Shader.Find("Sprites/Default"));
            octMat.color = Hex("#8C6530");
            octLr.sharedMaterial = octMat;
            for (int oi = 0; oi < 8; oi++)
            {
                float oa = (oi * 45f + 22.5f) * Mathf.Deg2Rad;
                octLr.SetPosition(oi, new Vector3(Mathf.Sin(oa) * 8.6f, 0.032f, Mathf.Cos(oa) * 8.6f));
            }

            // Lush 360-degree sunlit Mediterranean terraced sanctuary vista (ZERO empty grey void in any corner!)
            var plinthUpper = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            plinthUpper.name = "CitadelPlinth_Upper";
            UnityEngine.Object.DestroyImmediate(plinthUpper.GetComponent<Collider>());
            plinthUpper.transform.SetParent(env.transform, false);
            plinthUpper.transform.position = new Vector3(0f, -1.35f, 0f);
            plinthUpper.transform.localScale = new Vector3(44f, 1.2f, 44f);
            plinthUpper.GetComponent<Renderer>().sharedMaterial = _mats["SB_Sandstone"];

            var plinthLower = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            plinthLower.name = "CitadelPlinth_Terrace";
            UnityEngine.Object.DestroyImmediate(plinthLower.GetComponent<Collider>());
            plinthLower.transform.SetParent(env.transform, false);
            plinthLower.transform.position = new Vector3(0f, -4.6f, 0f);
            plinthLower.transform.localScale = new Vector3(72f, 3.2f, 72f);
            plinthLower.GetComponent<Renderer>().sharedMaterial = _mats["SB_FoliageDark"];

            var hillMat = MakeMat("SB_OliveHill", Shader.Find("Sunbreak/SurfaceNoOutline"), Hex("#5E7756"), Hex("#344D4D"), 0.08f, 0f, 0f, Color.black);
            var ridgeMat = MakeMat("SB_RidgeBlue", Shader.Find("Sunbreak/SurfaceNoOutline"), Hex("#6A86AA"), Hex("#3E587D"), 0.04f, 0f, 0f, Color.black);
            var cloudMat = SaveMat("SB_CumulusCloud", Shader.Find("Sprites/Default"));
            cloudMat.color = new Color(0.98f, 0.90f, 0.78f, 0.52f);
            var puffTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/vfx_dust_puff.png");
            if (puffTex != null) cloudMat.mainTexture = puffTex;

            for (int h = 0; h < 16; h++)
            {
                float ha = (h * 22.5f) * Mathf.Deg2Rad;
                var hill = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                hill.name = $"OuterHill_{h}";
                UnityEngine.Object.DestroyImmediate(hill.GetComponent<Collider>());
                hill.transform.SetParent(env.transform, false);
                hill.transform.position = new Vector3(Mathf.Sin(ha) * 38f, -5.8f + (h % 3) * 1.1f, Mathf.Cos(ha) * 38f);
                hill.transform.localScale = new Vector3(24f, 9f + (h % 3) * 2.5f, 20f);
                hill.GetComponent<Renderer>().sharedMaterial = hillMat;

                var ridge = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                ridge.name = $"OuterRidge_{h}";
                UnityEngine.Object.DestroyImmediate(ridge.GetComponent<Collider>());
                ridge.transform.SetParent(env.transform, false);
                ridge.transform.position = new Vector3(Mathf.Sin(ha + 0.15f) * 66f, -3.5f + (h % 4) * 2.6f, Mathf.Cos(ha + 0.15f) * 66f);
                ridge.transform.localScale = new Vector3(38f, 18f + (h % 4) * 4f, 28f);
                ridge.GetComponent<Renderer>().sharedMaterial = ridgeMat;

                if (puffTex != null && h % 2 == 0)
                {
                    var cloud = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    cloud.name = $"ValleyCloud_{h}";
                    UnityEngine.Object.DestroyImmediate(cloud.GetComponent<Collider>());
                    cloud.transform.SetParent(env.transform, false);
                    cloud.transform.position = new Vector3(Mathf.Sin(ha + 0.08f) * 34f, -1.8f + (h % 4) * 0.4f, Mathf.Cos(ha + 0.08f) * 34f);
                    cloud.transform.rotation = Quaternion.Euler(90f, h * 29f, 0f);
                    cloud.transform.localScale = new Vector3(28f, 16f, 1f);
                    cloud.GetComponent<Renderer>().sharedMaterial = cloudMat;
                }
            }

            // Distant lush outer cypress groves around the terrace shelf so high angles never see bare edge!
            for (int t = 0; t < 12; t++)
            {
                float ta = (t * 30f + 15f) * Mathf.Deg2Rad;
                var outerTree = PlaceModel(LoadSBModel("Cypress_Tree"), $"OuterCypress_{t}", env.transform,
                    new Vector3(Mathf.Sin(ta) * 22.8f, -1.5f, Mathf.Cos(ta) * 22.8f),
                    Quaternion.Euler(0f, t * 53f, 0f), _mats["SB_FoliageDark"]);
                outerTree.transform.localScale = Vector3.one * (1.15f + (t % 2) * 0.30f);
            }

            // Distant Panoramic Mountain Valley Peaks (single cohesive misty mountain material -> zero floating ruin block!)
            var peaks = PlaceModel(LoadSBModel("Distant_Peaks"), "Distant_Peaks", env.transform, new Vector3(0f, -7f, 0f), Quaternion.identity, _mats["SB_MountainFar"]);
            peaks.transform.localScale = new Vector3(1.26f, 0.62f, 1.26f);
            foreach (var pr in peaks.GetComponentsInChildren<Renderer>(true))
            {
                var arr = new Material[pr.sharedMaterials.Length];
                for (int mi = 0; mi < arr.Length; mi++) arr[mi] = _mats["SB_MountainFar"];
                pr.sharedMaterials = arr;
            }

            // 8 Octagon sides: 4 Open Monumental Archway Gates (N/E/S/W) + 4 Colonnade Walls (diagonals) — matches courtyard hero shot!
            float apothem = 16.0f;
            for (int i = 0; i < 8; i++)
            {
                float ang = i * 45f;
                float rad = ang * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));

                if (i % 2 == 1)
                {
                    // Diagonal Colonnade Balustrade Wall
                    var wall = PlaceModel(LoadSBModel("Colonnade_Wall"), $"ColonnadeWall_{i}", env.transform, dir * apothem, Quaternion.Euler(0f, ang + 180f, 0f), _mats["SB_Sandstone"]);
                    foreach (var c in wall.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                    var wc = wall.AddComponent<BoxCollider>(); wc.center = new Vector3(0f, 1.3f, -0.8f); wc.size = new Vector3(13.4f, 2.8f, 1.6f);
                    wall.AddComponent<MirrorSurface>().isMirrorBonus = true;
                }
                else
                {
                    // Cardinal Open Monumental Archway Gate (enemies stride through, side piers bounce discs!)
                    var gate = PlaceModel(LoadSBModel("Archway_Gate"), $"ArchwayGate_{i}", env.transform, dir * (apothem - 0.1f), Quaternion.Euler(0f, ang + 180f, 0f), _mats["SB_Sandstone"]);
                    foreach (var c in gate.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                    // Nudge archway pier cloth banners inward slightly so they never clip stone cornice ledges!
                    foreach (var tr in gate.GetComponentsInChildren<Transform>(true))
                    {
                        if (tr != gate.transform && (tr.name.Contains("Banner") || tr.name.Contains("Cloth")))
                            tr.localPosition += new Vector3(0f, 0f, 0.22f);
                    }
                    // Invisible full-span ricochet barrier across outer edge so Chakram stays inside the sunlit arena!
                    var bar = new GameObject($"GateBounceBarrier_{i}");
                    bar.transform.SetParent(env.transform, false);
                    bar.transform.position = dir * (apothem + 0.85f);
                    bar.transform.rotation = Quaternion.Euler(0f, ang + 180f, 0f);
                    var bc = bar.AddComponent<BoxCollider>(); bc.center = new Vector3(0f, 1.5f, 0f); bc.size = new Vector3(13.6f, 3.2f, 0.8f);
                    bar.AddComponent<MirrorSurface>().isMirrorBonus = true;
                }

                // Tall Courtyard Cypress Trees & Fluttering Crimson War-Banners (banners clear of ALL archway eaves!)
                float cRad = (ang + 22.5f) * Mathf.Deg2Rad;
                Vector3 cPos = new Vector3(Mathf.Sin(cRad) * 19.2f, 0f, Mathf.Cos(cRad) * 19.2f);
                if (i % 2 == 0)
                    PlaceModel(LoadSBModel("Cypress_Tree"), $"CypressTree_{i}", env.transform, cPos, Quaternion.Euler(0f, ang * 1.7f, 0f), _mats["SB_FoliageDark"]);
                else
                {
                    var bn = PlaceModel(LoadSBModel("Sun_Banner_Tall"), $"SunBanner_{i}", env.transform, new Vector3(Mathf.Sin(rad) * 17.8f, 0f, Mathf.Cos(rad) * 17.8f), Quaternion.Euler(0f, ang + 180f, 0f), _mats["SB_CrimsonCloth"]);
                    bn.transform.localScale = Vector3.one * 0.90f;
                }
            }

            // 4 Carved Sandstone & Hammered-Bronze GONG MIRROR PILLARS (tactile ricochet centerpieces!)
            Vector3[] pillarPos = {
                new Vector3(-6.4f, 0f,  4.4f),
                new Vector3( 6.4f, 0f,  4.4f),
                new Vector3(-6.4f, 0f, -4.4f),
                new Vector3( 6.4f, 0f, -4.4f),
            };
            for (int i = 0; i < pillarPos.Length; i++)
            {
                var pil = PlaceModel(LoadSBModel("Gong_Mirror_Pillar"), $"GongPillar_{i}", env.transform, pillarPos[i], Quaternion.Euler(0f, 45f, 0f), _mats["SB_BronzeMirror"]);
                foreach (var c in pil.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                var pc = pil.AddComponent<BoxCollider>(); pc.center = new Vector3(0f, 1.95f, 0f); pc.size = new Vector3(2.0f, 3.9f, 2.0f);
                pil.AddComponent<MirrorSurface>().isMirrorBonus = true;
            }

            // 4 Angled 45° Carved Stone-and-Bronze Deflector Shrines (true convex reflection!)
            float[] wedgeAngles = { 45f, 135f, 225f, 315f };
            for (int i = 0; i < wedgeAngles.Length; i++)
            {
                float r = wedgeAngles[i] * Mathf.Deg2Rad;
                var w = PlaceModel(LoadSBModel("Deflector_Shrine"), $"DeflectorShrine_{i}", env.transform, new Vector3(Mathf.Sin(r) * 13.4f, 0f, Mathf.Cos(r) * 13.4f), Quaternion.Euler(0f, wedgeAngles[i] + 180f, 0f), _mats["SB_BronzeMirror"]);
                foreach (var c in w.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                var mf = w.GetComponentInChildren<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) { var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; mc.convex = true; }
                else { var wc = w.AddComponent<BoxCollider>(); wc.center = new Vector3(0f, 0.85f, 0f); wc.size = new Vector3(3.1f, 1.7f, 1.4f); }
                w.AddComponent<MirrorSurface>().isMirrorBonus = true;
            }

            // Soft diagonal atmospheric sunbeam planes streaming across the courtyard!
            var beamTex = LoadSBTex("sb_sunbeam_soft");
            if (beamTex != null)
            {
                var beamMat = SaveMat("SB_Sunbeam", Shader.Find("Sprites/Default"));
                beamMat.mainTexture = beamTex;
                beamMat.color = new Color(1f, 0.90f, 0.72f, 0.11f);
                for (int b = 0; b < 3; b++)
                {
                    var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    bg.name = $"Sunbeam_{b}";
                    UnityEngine.Object.DestroyImmediate(bg.GetComponent<Collider>());
                    bg.transform.SetParent(env.transform, false);
                    bg.transform.position = new Vector3(-6f + b * 6.5f, 6.5f, -2f + b * 2.5f);
                    bg.transform.rotation = Quaternion.Euler(14f, 22f, -34f);
                    bg.transform.localScale = new Vector3(4.5f, 16f, 1f);
                    var bmr = bg.GetComponent<MeshRenderer>(); bmr.sharedMaterial = beamMat; bmr.shadowCastingMode = ShadowCastingMode.Off;
                }
            }

            // Also move Hero to crisp sunlit center on Title!
            var hero = (GameObject)PrefabUtility.InstantiatePrefab(heroPf);
            hero.transform.position = new Vector3(0f, 0f, -3.2f);
            var playerCtrl = hero.GetComponent<PlayerController>();

            var chakram = (GameObject)PrefabUtility.InstantiatePrefab(chakramPf);
            var cw = chakram.GetComponent<ChakramWeapon>();
            playerCtrl.weapon = cw;
            cw.owner = playerCtrl;

            // Main Camera + Cinemachine 3.x (TIGHT, CINEMATIC 3/4 *HADES/SIFU* FRAMING showing sky + mountains + banners!)
            var camGo = new GameObject("MainCamera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 45f; cam.nearClipPlane = 0.85f; cam.farClipPlane = 300f;
            camGo.AddComponent<AudioListener>();
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            urpCam.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            camGo.AddComponent<CinemachineBrain>();

            var rigRoot = new GameObject("CameraRig");
            var rigCtrl = rigRoot.AddComponent<CameraRigController>();
            var followProxy = new GameObject("GameplayFollowProxy");
            followProxy.transform.SetParent(rigRoot.transform, false);
            followProxy.transform.position = new Vector3(0f, 1.0f, -2.5f);

            var gpCamGo = new GameObject("CM_Gameplay");
            gpCamGo.transform.SetParent(rigRoot.transform, false);
            var gpCam = gpCamGo.AddComponent<CinemachineCamera>();
            gpCam.Target.TrackingTarget = followProxy.transform;
            gpCam.Lens.FieldOfView = 45f;
            var gpFollow = gpCamGo.AddComponent<CinemachineFollow>();
            gpFollow.FollowOffset = new Vector3(0f, 12.2f, -13.6f); // Clear 42° Hades angle — NO roofs swallowing hero!
            gpCamGo.AddComponent<CinemachineRotationComposer>();
            gpCamGo.AddComponent<CinemachineImpulseListener>().Gain = 1.0f;

            // Unobstructed Hero Title Framing (Hero stands proudly in center medallion ABOVE Play button!)
            var titlePivot = new GameObject("TitleOrbitPivot");
            titlePivot.transform.SetParent(rigRoot.transform, false);
            titlePivot.transform.position = new Vector3(0f, 1.2f, -3.5f);
            var tCamGo = new GameObject("CM_TitleOrbit");
            tCamGo.transform.SetParent(titlePivot.transform, false);
            tCamGo.transform.localPosition = new Vector3(0.4f, 4.2f, -10.8f);
            tCamGo.transform.LookAt(new Vector3(0f, 0.8f, -1.2f));
            var titleCam = tCamGo.AddComponent<CinemachineCamera>();
            titleCam.Lens.FieldOfView = 42f;
            titleCam.Priority = 20;
            gpCam.Priority = 5;

            rigCtrl.gameplayCam = gpCam;
            rigCtrl.titleCam = titleCam;
            rigCtrl.playerTarget = hero.transform;
            rigCtrl.gameplayFollowProxy = followProxy.transform;
            rigCtrl.titleOrbitPivot = titlePivot.transform;
            rigCtrl.titleOrbitSpeedDeg = 3.2f;

            // Core Systems
            var sys = new GameObject("_GameSystems");
            var juice = sys.AddComponent<TimeAndJuiceManager>();
            var imp = sys.AddComponent<CinemachineImpulseSource>();
            imp.ImpulseDefinition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump;
            imp.ImpulseDefinition.ImpulseDuration = 0.22f;
            juice.impulseSource = imp;

            var audio = sys.AddComponent<GameAudio>();
            WireSunbreakAudio(audio);

            var vfx = sys.AddComponent<VfxPool>();
            vfx.glowTex   = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/vfx_glow_soft.png");
            vfx.ringTex   = LoadSBTex("sb_ui_ring_thin");
            vfx.sparkTex  = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/vfx_spark_streak.png");
            vfx.dustTex   = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/vfx_dust_puff.png");
            vfx.slashTex  = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/vfx_slash_arc.png");
            vfx.petalTex  = LoadSBTex("sb_petal_crimson");
            vfx.scorchTex = LoadSBTex("sb_scorch_decal");

            var ui = BuildMinimalEditorialUI();

            var gm = sys.AddComponent<GameManager>();
            gm.stalkerPrefab = stalkerPf; gm.aegisPrefab = aegisPf; gm.prismPrefab = prismPf;
            gm.bossWardenPrefab = bossPf; gm.vitalCorePrefab = vitalPf;
            gm.player = playerCtrl; gm.cameraRig = rigCtrl; gm.shellUI = ui;

            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        static void WireSunbreakAudio(GameAudio a)
        {
            a.ambWind          = LoadSBAudio("amb_courtyard_wind");
            a.musicTitle       = LoadSBAudio("music_sunbreak_title") ?? LoadClip(AudioMusic, "music_title_loop");
            a.musicCombat      = LoadSBAudio("music_sunbreak_combat") ?? LoadClip(AudioMusic, "music_combat_loop");
            a.musicBoss        = LoadClip(AudioMusic, "music_boss_loop");

            a.sfxThrow         = LoadSBAudio("sfx_blade_throw") ?? LoadClip(AudioSfx, "sfx_chakram_throw");
            a.sfxBank1         = LoadSBAudio("sfx_gong_bank_1") ?? LoadClip(AudioSfx, "sfx_bank_1");
            a.sfxBank2         = LoadSBAudio("sfx_gong_bank_2") ?? LoadClip(AudioSfx, "sfx_bank_2");
            a.sfxBank3         = LoadSBAudio("sfx_gong_bank_3") ?? LoadClip(AudioSfx, "sfx_bank_3");
            a.sfxBankMax       = LoadSBAudio("sfx_gong_bank_max") ?? LoadClip(AudioSfx, "sfx_bank_max");
            a.sfxEnemyHit      = LoadSBAudio("sfx_stone_slam") ?? LoadClip(AudioSfx, "sfx_enemy_hit");
            a.sfxEnemyKill     = LoadSBAudio("sfx_cleave_kill") ?? LoadClip(AudioSfx, "sfx_enemy_kill");
            a.sfxShieldDeflect = LoadSBAudio("sfx_gong_bank_1") ?? LoadClip(AudioSfx, "sfx_shield_deflect");
            a.sfxRecallHold    = LoadClip(AudioSfx, "sfx_recall_hold");
            a.sfxRecallSnap    = LoadSBAudio("sfx_blade_yank") ?? LoadClip(AudioSfx, "sfx_recall_snap");
            a.sfxPerfectCatch  = LoadSBAudio("sfx_perfect_catch_bell") ?? LoadClip(AudioSfx, "sfx_perfect_catch");
            a.sfxCatchNormal   = LoadClip(AudioSfx, "sfx_catch_normal");
            a.sfxDash          = LoadClip(AudioSfx, "sfx_dash");
            a.sfxGraze         = LoadSBAudio("sfx_parry_step") ?? LoadClip(AudioSfx, "sfx_graze");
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

        static GameShellUI BuildMinimalEditorialUI()
        {
            var canvasGo = new GameObject("GameCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var ui = canvasGo.AddComponent<GameShellUI>();
            Sprite whiteSpr    = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiTexDir}/_ui_fill_white.png");
            Sprite hudPanelSpr = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiTexDir}/sb_hud_panel.png") ?? whiteSpr;
            Sprite topScrimSpr = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiTexDir}/sb_title_top_scrim.png");
            Sprite diamondSpr  = AssetDatabase.LoadAssetAtPath<Sprite>($"{SBTex}/sb_ui_blade_diamond.png") ?? whiteSpr;

            string[] boonNames = { "boon_twin_disc", "boon_magnetic", "boon_frost_recall", "boon_graze_nova", "boon_prism_split", "boon_lightning_tether", "boon_vampiric", "boon_mirror_walls", "boon_overclock" };
            ui.boonSprites = new Sprite[boonNames.Length];
            for (int i = 0; i < boonNames.Length; i++) ui.boonSprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiTexDir}/{boonNames[i]}.png");

            ui.bulletTimeVignette = FullImg("BulletTimeTint", canvasGo.transform, Palette.WithAlpha(Palette.HeroCrimson, 0f));
            ui.flashOverlay = FullImg("FlashOverlay", canvasGo.transform, Palette.WithAlpha(Palette.Bank3Supernova, 0f));
            ui.fadeOverlay = FullImg("FadeOverlay", canvasGo.transform, Palette.WithAlpha(Palette.ScrimDark, 0f));

            // ==== EDITORIAL MINIMAL TITLE SCREEN (clean top scrim, bold ivory wordmark, zero roof collision!) ====
            var title = Panel("TitlePanel", canvasGo.transform, Color.clear);
            ui.titlePanel = title;

            if (topScrimSpr != null)
            {
                var vg = new GameObject("TopSkyScrim"); vg.transform.SetParent(title.transform, false);
                var vi = vg.AddComponent<Image>(); vi.sprite = topScrimSpr; vi.color = new Color(1f, 1f, 1f, 0.96f); vi.raycastTarget = false;
                var vrt = vi.rectTransform; vrt.anchorMin = new Vector2(0f, 0.54f); vrt.anchorMax = Vector2.one; vrt.offsetMin = vrt.offsetMax = Vector2.zero;
            }

            var tTitle = Txt("GameTitle", title.transform, "SUNBREAK", 114, Hex("#FFF6E0"), FontStyles.Bold, new Vector2(0.5f, 0.875f), new Vector2(1300, 128), true);
            tTitle.characterSpacing = 28f;
            var tSh = tTitle.GetComponent<Shadow>(); if (tSh != null) { tSh.effectColor = Palette.WithAlpha(Palette.ObsidianDark, 0.94f); tSh.effectDistance = new Vector2(0f, -5f); }
            var subRule = Bar("SubRule", title.transform, new Vector2(0.5f, 0.785f), Vector2.zero, new Vector2(540, 34), Color.white, hudPanelSpr, 2.2f);
            var tSub = Txt("GameSubtitle", subRule.transform, "BANK   ·   FOCUS   ·   CLEAVE", 18, Palette.Bank2Gold, FontStyles.Bold, new Vector2(0.5f, 0.5f), new Vector2(520, 28), false);
            tSub.characterSpacing = 9f;

            ui.playButton = FlatBtn("PlayButton", title.transform, "PLAY", new Vector2(0.5f, 0.168f), new Vector2(264, 62), Palette.HeroCrimson, Palette.TextLight, whiteSpr, 26);
            var promptBg = Bar("PromptStrip", title.transform, new Vector2(0.5f, 0.098f), Vector2.zero, new Vector2(276, 32), Color.white, hudPanelSpr, 2.2f);
            ui.titlePromptText = Txt("PressPrompt", promptBg.transform, "ENTER / SPACE", 14, Palette.TextLight, FontStyles.Bold, new Vector2(0.5f, 0.5f), new Vector2(256, 26), false);
            ui.titlePromptText.characterSpacing = 6f;
            var bestBg = Bar("BestStrip", title.transform, new Vector2(0.5f, 0.048f), Vector2.zero, new Vector2(520, 30), Color.white, hudPanelSpr, 2.2f);
            ui.titleBestText = Txt("BestRow", bestBg.transform, "", 14, Palette.BrassTrim, FontStyles.Bold, new Vector2(0.5f, 0.5f), new Vector2(490, 24), false);

            // ==== BESPOKE FORGED-BRONZE HUD (uniform crisp hairline bronze border, zero overlap!) ====
            var hud = Panel("HudPanel", canvasGo.transform, Color.clear);
            ui.hudPanel = hud;

            var tlStrip = Bar("TLStrip", hud.transform, new Vector2(0f, 1f), new Vector2(174, -74), new Vector2(304, 98), Color.white, hudPanelSpr, 1.8f);
            ui.heartIcons = new Image[5];
            for (int i = 0; i < 5; i++)
            {
                var h = new GameObject($"Heart_{i}"); h.transform.SetParent(tlStrip.transform, false);
                var img = h.AddComponent<Image>(); img.sprite = diamondSpr; img.color = Hex("#EE4E3D");
                var rt = img.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(42 + i * 54, -27); rt.sizeDelta = new Vector2(29, 29);
                ui.heartIcons[i] = img;
            }
            var dashBg = Bar("DashBg", tlStrip.transform, new Vector2(0f, 1f), new Vector2(152, -57), new Vector2(252, 6), Palette.WithAlpha(Palette.TextLight, 0.24f), whiteSpr);
            ui.dashBarFill = FillChild("DashFill", dashBg.transform, Palette.TextLight, whiteSpr);
            ui.bankBadgeText = Txt("BankBadge", tlStrip.transform, "STEEL · 1×", 18, Palette.TextLight, FontStyles.Bold, new Vector2(0.5f, 0.20f), new Vector2(256, 24), false);
            ui.bankBadgeText.alignment = TextAlignmentOptions.Left;
            ui.bankBadgeText.characterSpacing = 3f;

            var waveStrip = Bar("WaveStrip", hud.transform, new Vector2(0.5f, 1f), new Vector2(0, -48), new Vector2(320, 56), Color.white, hudPanelSpr, 1.8f);
            ui.waveText = Txt("WaveText", waveStrip.transform, "WAVE 1 / 8", 21, Palette.TextLight, FontStyles.Bold, new Vector2(0.5f, 0.65f), new Vector2(296, 28), false);
            ui.waveText.characterSpacing = 4f;
            ui.enemiesLeftText = Txt("FoesText", waveStrip.transform, "4 FOES", 13, Palette.Bank2Gold, FontStyles.Bold, new Vector2(0.5f, 0.24f), new Vector2(240, 20), false);
            ui.enemiesLeftText.characterSpacing = 4f;

            var bossRoot = Bar("BossBarRoot", hud.transform, new Vector2(0.5f, 1f), new Vector2(0, -130), new Vector2(640, 52), Color.white, hudPanelSpr, 1.8f);
            ui.bossBarRoot = bossRoot;
            ui.bossNameText = Txt("BossName", bossRoot.transform, "AEON WARDEN", 16, Palette.TextLight, FontStyles.Bold, new Vector2(0.5f, 0.72f), new Vector2(560, 22), false);
            ui.bossNameText.characterSpacing = 7f;
            var bBg = Bar("BossBg", bossRoot.transform, new Vector2(0.5f, 0.28f), Vector2.zero, new Vector2(598, 10), Palette.WithAlpha(Palette.TextLight, 0.22f), whiteSpr);
            ui.bossHpFill = FillChild("BossFill", bBg.transform, Palette.HeroCrimson, whiteSpr);
            bossRoot.SetActive(false);

            var trStrip = Bar("TRStrip", hud.transform, new Vector2(1f, 1f), new Vector2(-164, -74), new Vector2(284, 98), Color.white, hudPanelSpr, 1.8f);
            ui.scoreText = Txt("ScoreText", trStrip.transform, "0", 36, Palette.TextLight, FontStyles.Bold, new Vector2(0.36f, 0.66f), new Vector2(174, 42), false);
            ui.scoreText.alignment = TextAlignmentOptions.Right;
            var trDiv = Bar("TRDivider", trStrip.transform, new Vector2(0.70f, 0.54f), Vector2.zero, new Vector2(2, 58), Palette.WithAlpha(Palette.BrassTrim, 0.55f), whiteSpr);
            trDiv.GetComponent<Image>().raycastTarget = false;
            Txt("RankLbl", trStrip.transform, "RANK", 10, Palette.BrassTrim, FontStyles.Bold, new Vector2(0.85f, 0.80f), new Vector2(64, 16), false).characterSpacing = 3f;
            ui.rankBadgeText = Txt("RankBadge", trStrip.transform, "C", 40, Palette.Bank2Gold, FontStyles.Bold, new Vector2(0.85f, 0.45f), new Vector2(64, 46), false);
            ui.comboCountText = Txt("ComboCount", trStrip.transform, "×1", 19, Palette.Bank1Cyan, FontStyles.Bold, new Vector2(0.36f, 0.30f), new Vector2(120, 24), false);
            ui.comboCountText.alignment = TextAlignmentOptions.Right;
            var cbBg = Bar("ComboBg", trStrip.transform, new Vector2(0.5f, 0.08f), Vector2.zero, new Vector2(248, 5), Palette.WithAlpha(Palette.TextLight, 0.22f), whiteSpr);
            ui.comboBarFill = FillChild("ComboFill", cbBg.transform, Palette.Bank1Cyan, whiteSpr);

            ui.pauseButton = FlatBtn("PauseBtn", hud.transform, "II", new Vector2(0.965f, 0.055f), new Vector2(48, 44), Hex("#1D1918"), Palette.TextLight, hudPanelSpr, 18);

            // Bottom-center Tempest Bar + legible Wave-1 control glyph bar (clean separation!)
            var odStrip = Bar("OdStrip", hud.transform, new Vector2(0.5f, 0f), new Vector2(0, 72), new Vector2(448, 46), Color.white, hudPanelSpr, 2.0f);
            var odBg = Bar("OdBg", odStrip.transform, new Vector2(0.5f, 0.30f), Vector2.zero, new Vector2(412, 8), Palette.WithAlpha(Palette.TextLight, 0.24f), whiteSpr);
            ui.overdriveBarFill = FillChild("OdFill", odBg.transform, Palette.Bank2Gold, whiteSpr);
            ui.overdriveLabel = Txt("OdLabel", odStrip.transform, "TEMPEST  25%", 13, Palette.TextLight, FontStyles.Bold, new Vector2(0.5f, 0.72f), new Vector2(360, 20), false);
            ui.overdriveLabel.characterSpacing = 4f;

            var w1Hint = Bar("Wave1Hint", hud.transform, new Vector2(0.5f, 0f), new Vector2(0, 24), new Vector2(780, 30), Color.white, hudPanelSpr, 2.4f);
            Txt("W1Txt", w1Hint.transform, "LMB THROW   ·   RMB RECALL   ·   SPACE DASH   ·   Q TEMPEST   ·   BANK WALLS & GONGS 2×–8×", 14, Hex("#F2E5C8"), FontStyles.Bold, new Vector2(0.5f, 0.5f), new Vector2(760, 26), false).characterSpacing = 1.8f;

            ui.hintBannerText = Txt("HintBanner", hud.transform, "", 48, Palette.TextLight, FontStyles.Bold, new Vector2(0.5f, 0.38f), new Vector2(1000, 74), true);
            ui.hintBannerText.characterSpacing = 12f;

            // ==== BOON DRAFT (dark umber 76% scrim, header plaque, uniform forged-bronze cards!) ====
            var boon = Panel("BoonPanel", canvasGo.transform, Palette.WithAlpha(Palette.ObsidianDark, 0.76f));
            ui.boonPanel = boon;
            var boonHeaderBg = Bar("BoonHeaderPlaque", boon.transform, new Vector2(0.5f, 0.80f), Vector2.zero, new Vector2(680, 66), Color.white, hudPanelSpr, 1.8f);
            Txt("BoonHeader", boonHeaderBg.transform, "CHOOSE A TECHNIQUE", 36, Hex("#FFF6E0"), FontStyles.Bold, new Vector2(0.5f, 0.5f), new Vector2(640, 56), false).characterSpacing = 8f;
            ui.boonCards = new GameShellUI.BoonCardSlot[3];
            for (int i = 0; i < 3; i++)
            {
                float x = 0.5f + (i - 1) * 0.245f;
                var cardGo = new GameObject($"BoonCard_{i}"); cardGo.transform.SetParent(boon.transform, false);
                var bg = cardGo.AddComponent<Image>(); bg.sprite = hudPanelSpr; bg.type = Image.Type.Sliced; bg.pixelsPerUnitMultiplier = 1.4f; bg.color = Color.white;
                var rt = bg.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(x, 0.44f); rt.sizeDelta = new Vector2(360, 420);
                var btn = cardGo.AddComponent<Button>();

                var barGo = new GameObject("TopAccent"); barGo.transform.SetParent(cardGo.transform, false);
                var bar = barGo.AddComponent<Image>(); bar.sprite = whiteSpr; bar.color = Palette.BrassTrim;
                var brt = bar.rectTransform; brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.978f); brt.sizeDelta = new Vector2(344, 6);

                var icGo = new GameObject("Icon"); icGo.transform.SetParent(cardGo.transform, false);
                var ic = icGo.AddComponent<Image>(); ic.preserveAspect = true;
                var irt = ic.rectTransform; irt.anchorMin = irt.anchorMax = new Vector2(0.5f, 0.72f); irt.sizeDelta = new Vector2(150, 150);

                var tag = Txt("Tag", cardGo.transform, "TAG", 15, Palette.Bank2Gold, FontStyles.Bold, new Vector2(0.5f, 0.48f), new Vector2(320, 26), false); tag.characterSpacing = 4f;
                var ttl = Txt("Title", cardGo.transform, "TITLE", 27, Palette.TextLight, FontStyles.Bold, new Vector2(0.5f, 0.38f), new Vector2(330, 38), false);
                var dsc = Txt("Desc", cardGo.transform, "Desc", 20, Palette.TextMuted, FontStyles.Normal, new Vector2(0.5f, 0.23f), new Vector2(310, 96), false);
                dsc.lineSpacing = 8f;
                dsc.textWrappingMode = TextWrappingModes.Normal;

                var kPill = Bar("KeyPill", cardGo.transform, new Vector2(0.5f, 0.085f), Vector2.zero, new Vector2(156, 32), Palette.WithAlpha(Palette.BrassTrim, 0.34f), whiteSpr);
                var k = Txt("Key", kPill.transform, $"[{i + 1}]  SELECT", 14, Hex("#F5DC9E"), FontStyles.Bold, new Vector2(0.5f, 0.5f), new Vector2(148, 26), false);
                ui.boonCards[i] = new GameShellUI.BoonCardSlot { button = btn, border = bar, icon = ic, keyBadge = k, tagText = tag, titleText = ttl, descText = dsc };
            }
            boon.SetActive(false);

            // ==== PAUSE ====
            var pause = Panel("PausePanel", canvasGo.transform, Palette.WithAlpha(Palette.ObsidianDark, 0.72f));
            ui.pausePanel = pause;
            var pBox = new GameObject("PauseBox"); pBox.transform.SetParent(pause.transform, false);
            var pImg = pBox.AddComponent<Image>(); pImg.sprite = whiteSpr; pImg.color = Hex("#241F1E");
            pImg.rectTransform.anchorMin = pImg.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); pImg.rectTransform.sizeDelta = new Vector2(520, 520);
            Txt("PauseTitle", pBox.transform, "PAUSED", 38, Palette.TextLight, FontStyles.Bold, new Vector2(0.5f, 0.86f), new Vector2(400, 52), false).characterSpacing = 12f;
            ui.musicSlider = SliderRow("Music", pBox.transform, "MUSIC", 0.69f, whiteSpr, Palette.BrassTrim);
            ui.sfxSlider   = SliderRow("SFX",   pBox.transform, "SFX",   0.57f, whiteSpr, Palette.Bank1Cyan);
            ui.voiceSlider = SliderRow("Voice", pBox.transform, "VOICE", 0.45f, whiteSpr, Palette.HeroCrimson);
            ui.resumeButton       = FlatBtn("ResumeBtn", pBox.transform, "RESUME", new Vector2(0.5f, 0.30f), new Vector2(280, 52), Palette.HeroCrimson, Palette.TextLight, whiteSpr, 20);
            ui.pauseRestartButton = FlatBtn("RestartBtn", pBox.transform, "RESTART", new Vector2(0.5f, 0.19f), new Vector2(280, 48), Palette.StoneSlate, Palette.TextLight, whiteSpr, 18);
            ui.pauseTitleButton   = FlatBtn("TitleBtn", pBox.transform, "TITLE", new Vector2(0.5f, 0.085f), new Vector2(280, 44), Hex("#36302E"), Palette.TextMuted, whiteSpr, 17);
            pause.SetActive(false);

            // ==== END SCREEN ====
            var end = Panel("EndPanel", canvasGo.transform, Palette.WithAlpha(Palette.ObsidianDark, 0.78f));
            ui.endPanel = end;
            var eBox = new GameObject("EndBox"); eBox.transform.SetParent(end.transform, false);
            var eImg = eBox.AddComponent<Image>(); eImg.sprite = whiteSpr; eImg.color = Hex("#241F1E");
            eImg.rectTransform.anchorMin = eImg.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); eImg.rectTransform.sizeDelta = new Vector2(680, 520);
            ui.endTitleText = Txt("EndTitle", eBox.transform, "SHATTERED", 46, Palette.HeroCrimson, FontStyles.Bold, new Vector2(0.5f, 0.83f), new Vector2(620, 64), false);
            ui.endTitleText.characterSpacing = 9f;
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
            if (shadow) { var sh = g.AddComponent<Shadow>(); sh.effectColor = Palette.WithAlpha(Palette.ObsidianDark, 0.85f); sh.effectDistance = new Vector2(2f, -2f); }
            var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = anc; rt.sizeDelta = sz; rt.anchoredPosition = Vector2.zero;
            return t;
        }
        static Button FlatBtn(string n, Transform p, string s, Vector2 anc, Vector2 sz, Color bg, Color fg, Sprite spr, float fs)
        {
            var g = new GameObject(n); g.transform.SetParent(p, false);
            var i = g.AddComponent<Image>(); i.sprite = spr; i.color = bg;
            var rt = i.rectTransform; rt.anchorMin = rt.anchorMax = anc; rt.sizeDelta = sz;
            var b = g.AddComponent<Button>();
            var l = Txt("Label", g.transform, s, fs, fg, FontStyles.Bold, new Vector2(0.5f, 0.5f), sz, false);
            l.characterSpacing = 5f;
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
