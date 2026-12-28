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
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RicochetReaper.EditorTools
{
    public static class BuildRicochetReaper
    {
        const string AssetsRoot = "Assets";
        const string ModelsDir  = "Assets/Models";
        const string TexDir     = "Assets/Textures";
        const string UiTexDir   = "Assets/Textures/UI";
        const string MatDir     = "Assets/Materials";
        const string PrefabDir  = "Assets/Prefabs";
        const string AudioSfx   = "Assets/Audio/SFX";
        const string AudioVoice = "Assets/Audio/Voice";
        const string AudioMusic = "Assets/Audio/Music";
        const string ScenePath  = "Assets/Scenes/RicochetReaper.unity";
        const string VolPath    = "Assets/Settings/SolarObsidianVolume.asset";

        static Dictionary<string, Material> _mats = new();

        public static string BuildAll()
        {
            EnsureFolders();
            EnsureTmpEssentials();
            ConfigureAllImporters();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            BuildMaterials();
            BuildVolumeAndQuality();

            var heroPf     = BuildHeroPrefab();
            var chakramPf  = BuildChakramPrefab();
            var stalkerPf  = BuildStalkerPrefab();
            var aegisPf    = BuildAegisPrefab();
            var prismPf    = BuildPrismPrefab();
            var bossPf     = BuildBossPrefab();
            var vitalPf    = BuildVitalCorePrefab();

            BuildArenaScene(heroPf, chakramPf, stalkerPf, aegisPf, prismPf, bossPf, vitalPf);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return "BUILD_ALL_OK";
        }

        static void EnsureFolders()
        {
            string[] dirs = { ModelsDir, TexDir, UiTexDir, MatDir, PrefabDir, "Assets/Scenes", "Assets/Settings", AudioSfx, AudioVoice, AudioMusic };
            foreach (var d in dirs)
            {
                if (!AssetDatabase.IsValidFolder(d))
                {
                    string parent = Path.GetDirectoryName(d).Replace('\\', '/');
                    string leaf = Path.GetFileName(d);
                    AssetDatabase.CreateFolder(parent, leaf);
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

        static void ConfigureAllImporters()
        {
            // Textures
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TexDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;
                bool changed = false;

                if (path.Contains("_normal"))
                {
                    if (ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; changed = true; }
                }
                else if (path.StartsWith(UiTexDir))
                {
                    if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; changed = true; }
                    if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; changed = true; }
                    if (path.Contains("9slice") && ti.spriteBorder == Vector4.zero) { ti.spriteBorder = new Vector4(28, 28, 28, 28); changed = true; }
                    if (path.Contains("btn_solid") && ti.spriteBorder == Vector4.zero) { ti.spriteBorder = new Vector4(24, 24, 24, 24); changed = true; }
                    if (ti.mipmapEnabled) { ti.mipmapEnabled = false; changed = true; }
                }
                else if (path.Contains("vfx_"))
                {
                    if (ti.wrapMode != TextureWrapMode.Clamp && !path.Contains("hex")) { ti.wrapMode = TextureWrapMode.Clamp; changed = true; }
                    if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; changed = true; }
                }
                else if (path.Contains("emission"))
                {
                    if (!ti.sRGBTexture) { ti.sRGBTexture = true; changed = true; }
                }
                if (changed) ti.SaveAndReimport();
            }

            // Models (FBX)
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { ModelsDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var mi = AssetImporter.GetAtPath(path) as ModelImporter;
                if (mi == null) continue;
                bool changed = false;
                if (mi.globalScale != 1f) { mi.globalScale = 1f; changed = true; }
                if (mi.importCameras) { mi.importCameras = false; changed = true; }
                if (mi.importLights) { mi.importLights = false; changed = true; }
                if (mi.importAnimation) { mi.importAnimation = false; changed = true; }
                if (mi.materialImportMode != ModelImporterMaterialImportMode.ImportStandard) { mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; changed = true; }
                if (changed) mi.SaveAndReimport();
            }

            // Audio
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var ai = AssetImporter.GetAtPath(path) as AudioImporter;
                if (ai == null) continue;
                bool isMusic = path.Contains("/Music/");
                bool changed = false;
                if (!isMusic && !ai.forceToMono) { ai.forceToMono = true; changed = true; }
                var s = ai.defaultSampleSettings;
                var wantLoad = isMusic ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
                var wantComp = isMusic ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
                if (s.loadType != wantLoad || s.compressionFormat != wantComp)
                {
                    s.loadType = wantLoad;
                    s.compressionFormat = wantComp;
                    s.quality = isMusic ? 0.78f : 0.85f;
                    ai.defaultSampleSettings = s;
                    changed = true;
                }
                if (changed) ai.SaveAndReimport();
            }
        }

        static void BuildMaterials()
        {
            _mats.Clear();
            Shader toonSh    = Shader.Find("SolarObsidian/ToonLit") ?? Shader.Find("Universal Render Pipeline/Lit");
            Shader floorSh   = Shader.Find("SolarObsidian/ToonSurfaceNoOutline") ?? toonSh;
            Shader skySh     = Shader.Find("SolarObsidian/TwilightSkybox");
            Shader hexSh     = Shader.Find("SolarObsidian/EnergyHex") ?? toonSh;

            Texture2D floorAlb = LoadTex("tex_arena_floor_albedo");
            Texture2D floorEm  = LoadTex("tex_arena_floor_emission");
            Texture2D wallAlb  = LoadTex("tex_stone_wall_albedo");
            Texture2D wallNorm = LoadTex("tex_stone_wall_normal");
            Texture2D mirAlb   = LoadTex("tex_mirror_panel_albedo");
            Texture2D mirEm    = LoadTex("tex_mirror_panel_emission");
            Texture2D hexTex   = LoadTex("vfx_hex_shield");

            _mats["Mat_ObsidianDark"]  = CreateToonMat("Mat_ObsidianDark", toonSh, Hex("#10141F"), Hex("#080A12"), Hex("#3E4A70"), 0.018f, Color.black, 0f);
            _mats["Mat_StoneSlate"]    = CreateToonMat("Mat_StoneSlate", floorSh, Hex("#2C3242"), Hex("#161A2B"), Hex("#4B5570"), 0f, Color.black, 0f, wallAlb, wallNorm, null, new Vector2(2f, 1f));
            _mats["Mat_FloorBasalt"]   = CreateToonMat("Mat_FloorBasalt", floorSh, Color.white, Hex("#20263D"), Hex("#C89B4B"), 0f, new Color(0.46f, 0.32f, 0.15f), 0f, floorAlb, null, floorEm, Vector2.one);
            _mats["Mat_BrassTrim"]     = CreateToonMat("Mat_BrassTrim", toonSh, Hex("#D1A34F"), Hex("#4F3B28"), Hex("#FFE5A0"), 0.016f, Color.black, 0.72f);
            _mats["Mat_HeroCeramic"]   = CreateToonMat("Mat_HeroCeramic", toonSh, Hex("#ECE7D9"), Hex("#5A6282"), Hex("#7CE9FF"), 0.024f, Color.black, 0.35f);
            _mats["Mat_HeroCrimson"]   = CreateToonMat("Mat_HeroCrimson", toonSh, Hex("#E0453E"), Hex("#4E1B2B"), Hex("#FFB07C"), 0.020f, new Color(0.22f, 0.04f, 0.04f), 0.25f);
            _mats["Mat_EnemyCarapace"] = CreateToonMat("Mat_EnemyCarapace", toonSh, Hex("#2A2136"), Hex("#120D1C"), Hex("#FF3B6B"), 0.024f, Color.black, 0.48f);
            _mats["Mat_EnemySlate"]    = CreateToonMat("Mat_EnemySlate", toonSh, Hex("#443758"), Hex("#1B1426"), Hex("#FF6E98"), 0.020f, Color.black, 0.32f);
            _mats["Mat_EnemyThreat"]   = CreateToonMat("Mat_EnemyThreat", toonSh, Hex("#FF3B6B"), Hex("#7E1438"), Hex("#FFD0DF"), 0.015f, Hex("#FF3B6B") * 2.1f, 0.6f);
            _mats["Mat_MirrorPanel"]   = CreateToonMat("Mat_MirrorPanel", floorSh, Color.white, Hex("#1A354E"), Hex("#2CE6FF"), 0f, new Color(0.35f, 1.35f, 1.75f), 0.85f, mirAlb, null, mirEm, Vector2.one);
            _mats["Mat_EnergyAmber"]   = CreateToonMat("Mat_EnergyAmber", toonSh, Hex("#FFA834"), Hex("#8A4010"), Hex("#FFF2B8"), 0.012f, Hex("#FF9F2E") * 2.0f, 0.5f);
            _mats["Mat_EnergyCyan"]    = CreateToonMat("Mat_EnergyCyan", toonSh, Hex("#2CE6FF"), Hex("#0D4F78"), Hex("#FFFFFF"), 0.012f, Hex("#2CE6FF") * 2.2f, 0.6f);
            _mats["Mat_EnergyGold"]    = CreateToonMat("Mat_EnergyGold", toonSh, Hex("#FFE04A"), Hex("#8A5B10"), Hex("#FFFFFF"), 0.012f, Hex("#FFE04A") * 2.4f, 0.6f);
            _mats["Mat_EnergyEmerald"] = CreateToonMat("Mat_EnergyEmerald", toonSh, Hex("#2BE08B"), Hex("#0F5A40"), Hex("#C4FFE2"), 0.012f, Hex("#2BE08B") * 2.1f, 0.5f);

            // Translucent Hex Shield Material
            var shieldMat = SaveMat("Mat_ShieldEnergy", hexSh);
            shieldMat.SetColor("_Color", Hex("#FF5C8A") * 1.6f);
            shieldMat.SetFloat("_Opacity", 0.72f);
            shieldMat.SetFloat("_RimPower", 2.0f);
            if (hexTex != null) shieldMat.SetTexture("_MainTex", hexTex);
            _mats["Mat_ShieldEnergy"] = shieldMat;

            // Twilight Eclipse Skybox Material
            if (skySh != null)
            {
                var skyMat = SaveMat("Mat_TwilightSkybox", skySh);
                skyMat.SetColor("_ZenithColor", Hex("#0E1428"));
                skyMat.SetColor("_MidColor", Hex("#262244"));
                skyMat.SetColor("_HorizonColor", Hex("#5C3352"));
                skyMat.SetColor("_GlowColor", Hex("#DE8446"));
                skyMat.SetColor("_GroundColor", Hex("#19203A"));
                skyMat.SetVector("_SunDir", new Vector4(-0.18f, 0.24f, 0.95f, 0f));
                skyMat.SetColor("_SunColor", new Color(2.4f, 1.55f, 0.76f, 1f));
                skyMat.SetFloat("_SunSize", 0.115f);
                _mats["Mat_TwilightSkybox"] = skyMat;
            }
        }

        static Material CreateToonMat(string name, Shader sh, Color baseCol, Color shadowTint, Color rimCol, float outlineW, Color emission, float specStr,
            Texture2D baseTex = null, Texture2D normTex = null, Texture2D emTex = null, Vector2? tiling = null)
        {
            var m = SaveMat(name, sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
            if (m.HasProperty("_ShadowTint")) m.SetColor("_ShadowTint", shadowTint);
            if (m.HasProperty("_RimColor")) m.SetColor("_RimColor", rimCol);
            if (m.HasProperty("_OutlineColor")) m.SetColor("_OutlineColor", Hex("#0E111A"));
            if (m.HasProperty("_OutlineWidth")) m.SetFloat("_OutlineWidth", outlineW);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emission);
            if (m.HasProperty("_SpecStrength")) m.SetFloat("_SpecStrength", specStr);
            if (m.HasProperty("_BaseMap") && baseTex != null) m.SetTexture("_BaseMap", baseTex);
            if (m.HasProperty("_BumpMap") && normTex != null) m.SetTexture("_BumpMap", normTex);
            if (m.HasProperty("_EmissionMap") && emTex != null) m.SetTexture("_EmissionMap", emTex);
            if (tiling.HasValue && m.HasProperty("_Tiling")) m.SetVector("_Tiling", new Vector4(tiling.Value.x, tiling.Value.y, 0f, 0f));
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material SaveMat(string name, Shader sh)
        {
            string path = $"{MatDir}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                existing.shader = sh;
                return existing;
            }
            var m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static void RemapRenderersToArtBible(GameObject root)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var shared = r.sharedMaterials;
                bool any = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    if (shared[i] == null) { shared[i] = _mats["Mat_StoneSlate"]; any = true; continue; }
                    string key = shared[i].name.Replace(" (Instance)", "").Trim();
                    // Handle Blender dot suffixes like Mat_BrassTrim.001
                    int dot = key.IndexOf('.');
                    if (dot > 0) key = key.Substring(0, dot);
                    if (_mats.TryGetValue(key, out var mat))
                    {
                        shared[i] = mat;
                        any = true;
                    }
                    else
                    {
                        // Match substring fallback so ZERO Default-Material ever slips through!
                        foreach (var kv in _mats)
                        {
                            if (key.Contains(kv.Key.Replace("Mat_", "")))
                            {
                                shared[i] = kv.Value;
                                any = true;
                                break;
                            }
                        }
                        if (shared[i] == null || shared[i].name.Contains("Default") || shared[i].name.Contains("Lit"))
                        {
                            shared[i] = _mats["Mat_StoneSlate"];
                            any = true;
                        }
                    }
                }
                if (any) r.sharedMaterials = shared;
            }
        }

        static void BuildVolumeAndQuality()
        {
            // Highest quality tier on desktop + HDR enabled on active URP asset!
            string[] names = QualitySettings.names;
            if (names.Length > 0)
                QualitySettings.SetQualityLevel(names.Length - 1, true);

            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null)
            {
                urp.supportsHDR = true;
                urp.renderScale = 1.0f;
                urp.shadowDistance = 52f;
                urp.msaaSampleCount = 4;
                EditorUtility.SetDirty(urp);
            }

            // Global Volume Profile
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolPath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolPath);
            }
            profile.components.Clear();

            var tm = profile.Add<Tonemapping>(true);
            tm.mode.Override(TonemappingMode.ACES);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.12f);
            bloom.intensity.Override(0.36f);
            bloom.scatter.Override(0.58f);

            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.20f);
            vig.smoothness.Override(0.48f);
            vig.color.Override(Hex("#0E111A"));

            var ca = profile.Add<ColorAdjustments>(true);
            ca.saturation.Override(12f);
            ca.contrast.Override(8f);
            ca.postExposure.Override(0.24f);

            var wb = profile.Add<WhiteBalance>(true);
            wb.temperature.Override(4f);

            EditorUtility.SetDirty(profile);
        }

        static GameObject LoadModel(string fileName)
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsDir}/{fileName}.fbx");
        }

        static GameObject InstantiateVisualOrFallback(string modelName, string fallbackName, Vector3 scale, Material fallbackMat)
        {
            var asset = LoadModel(modelName);
            GameObject go;
            if (asset != null)
            {
                go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                go.name = fallbackName;
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                RemapRenderersToArtBible(go);
            }
            else
            {
                Debug.LogWarning($"Model missing: {modelName} — using placeholder fallback.");
                go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                go.name = fallbackName;
                go.transform.localScale = scale;
                go.GetComponent<Renderer>().sharedMaterial = fallbackMat;
            }
            return go;
        }

        static GameObject BuildHeroPrefab()
        {
            var root = new GameObject("Hero_Vesper");
            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.9f;
            cc.radius = 0.52f;
            cc.center = new Vector3(0f, 0.95f, 0f);
            cc.stepOffset = 0.25f;

            var vis = InstantiateVisualOrFallback("Hero_Vesper", "HeroVisual", new Vector3(1, 1, 1), _mats["Mat_HeroCeramic"]);
            vis.transform.SetParent(root.transform, false);
            vis.transform.localPosition = Vector3.zero;
            vis.transform.localRotation = Quaternion.identity;

            // Remove any stray colliders on visual child meshes
            foreach (var c in vis.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);

            var handSock = new GameObject("HandSocket");
            handSock.transform.SetParent(root.transform, false);
            handSock.transform.localPosition = new Vector3(0.55f, 1.12f, 0.45f);

            // Subtle glowing hero ground ring for instant readability in chaotic chains!
            var auraGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            auraGo.name = "HeroAuraRing";
            UnityEngine.Object.DestroyImmediate(auraGo.GetComponent<Collider>());
            auraGo.transform.SetParent(root.transform, false);
            auraGo.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            auraGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            auraGo.transform.localScale = new Vector3(2.35f, 2.35f, 1f);
            var auraMat = SaveMat("Mat_HeroAuraRing", Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"));
            var auraTex = LoadTex("vfx_ring_sharp");
            if (auraTex != null) { auraMat.mainTexture = auraTex; if (auraMat.HasProperty("_BaseMap")) auraMat.SetTexture("_BaseMap", auraTex); }
            if (auraMat.HasProperty("_BaseColor")) auraMat.SetColor("_BaseColor", Palette.WithAlpha(Palette.Bank1Cyan, 0.65f) * 1.4f);
            if (auraMat.HasProperty("_Surface")) auraMat.SetFloat("_Surface", 1f);
            if (auraMat.HasProperty("_SrcBlend")) auraMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (auraMat.HasProperty("_DstBlend")) auraMat.SetInt("_DstBlend", (int)BlendMode.One);
            if (auraMat.HasProperty("_ZWrite")) auraMat.SetInt("_ZWrite", 0);
            auraMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            auraMat.renderQueue = 2990;
            auraGo.GetComponent<MeshRenderer>().sharedMaterial = auraMat;

            // Diegetic Perfect Catch Ring right on the floor!
            var catchRing = GameObject.CreatePrimitive(PrimitiveType.Quad);
            catchRing.name = "PerfectCatchRing";
            UnityEngine.Object.DestroyImmediate(catchRing.GetComponent<Collider>());
            catchRing.transform.SetParent(root.transform, false);
            catchRing.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            catchRing.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var ringMat = SaveMat("Mat_CatchRing", Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"));
            var ringTex = LoadTex("vfx_ring_sharp");
            if (ringTex != null) { ringMat.mainTexture = ringTex; if (ringMat.HasProperty("_BaseMap")) ringMat.SetTexture("_BaseMap", ringTex); }
            if (ringMat.HasProperty("_BaseColor")) ringMat.SetColor("_BaseColor", Palette.Bank2Gold * 2.2f);
            if (ringMat.HasProperty("_Surface")) ringMat.SetFloat("_Surface", 1f);
            if (ringMat.HasProperty("_SrcBlend")) ringMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (ringMat.HasProperty("_DstBlend")) ringMat.SetInt("_DstBlend", (int)BlendMode.One);
            if (ringMat.HasProperty("_ZWrite")) ringMat.SetInt("_ZWrite", 0);
            ringMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            ringMat.renderQueue = 3000;
            catchRing.GetComponent<MeshRenderer>().sharedMaterial = ringMat;
            catchRing.SetActive(false);

            var aimGo = new GameObject("AimLine");
            aimGo.transform.SetParent(root.transform, false);
            var aim = aimGo.AddComponent<AimLineRenderer>();

            var rig = root.AddComponent<PlayerMotionRig>();
            rig.visualRoot = vis.transform;
            rig.AutoBindParts();

            var pc = root.AddComponent<PlayerController>();
            pc.motionRig = rig;
            pc.aimLine = aim;
            pc.handSocket = handSock.transform;
            pc.catchRingVisual = catchRing;
            pc.heroRenderers = vis.GetComponentsInChildren<Renderer>(true);

            var pf = SavePrefab(root, $"{PrefabDir}/Hero_Vesper.prefab");
            UnityEngine.Object.DestroyImmediate(root);
            return pf;
        }

        static GameObject BuildChakramPrefab()
        {
            var root = new GameObject("Weapon_Chakram");
            var vis = InstantiateVisualOrFallback("Weapon_Chakram", "ChakramVisual", new Vector3(1.1f, 0.14f, 1.1f), _mats["Mat_EnergyCyan"]);
            vis.transform.SetParent(root.transform, false);
            foreach (var c in vis.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);

            var cw = root.AddComponent<ChakramWeapon>();
            foreach (var t in vis.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.Contains("OuterBlade")) cw.outerBlade = t;
                else if (t.name.Contains("InnerGyro")) cw.innerGyro = t;
            }
            cw.glowRenderers = vis.GetComponentsInChildren<Renderer>(true);

            // Crisp ribbon trail
            var tr = root.AddComponent<TrailRenderer>();
            tr.time = 0.22f;
            tr.startWidth = 0.58f;
            tr.endWidth = 0.04f;
            tr.minVertexDistance = 0.08f;
            tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.receiveShadows = false;
            var trMat = SaveMat("Mat_ChakramTrail", Shader.Find("Sprites/Default"));
            tr.sharedMaterial = trMat;
            cw.trail = tr;

            // Tether recall beam
            var tetherGo = new GameObject("TetherLine");
            tetherGo.transform.SetParent(root.transform, false);
            var lr = tetherGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.sharedMaterial = trMat;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.enabled = false;
            cw.tetherLine = lr;

            // Dynamic point light riding with the disc!
            var lGo = new GameObject("BladeLight");
            lGo.transform.SetParent(root.transform, false);
            var light = lGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 6.5f;
            light.intensity = 2.6f;
            light.color = Palette.Bank0Amber;
            light.shadows = LightShadows.None;
            cw.bladeLight = light;

            var pf = SavePrefab(root, $"{PrefabDir}/Weapon_Chakram.prefab");
            UnityEngine.Object.DestroyImmediate(root);
            return pf;
        }

        static GameObject BuildStalkerPrefab()
        {
            var root = new GameObject("Enemy_Stalker");
            var rb = root.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;
            var col = root.AddComponent<CapsuleCollider>(); col.isTrigger = true; col.height = 1.6f; col.radius = 0.72f; col.center = new Vector3(0f, 0.9f, 0f);
            var vis = InstantiateVisualOrFallback("Enemy_Stalker", "Visual", new Vector3(1, 1.5f, 1), _mats["Mat_EnemyCarapace"]);
            vis.transform.SetParent(root.transform, false);
            foreach (var c in vis.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            var e = root.AddComponent<EnemyStalker>();
            e.visualRoot = vis.transform;
            e.bodyRenderers = vis.GetComponentsInChildren<Renderer>(true);
            var pf = SavePrefab(root, $"{PrefabDir}/Enemy_Stalker.prefab");
            UnityEngine.Object.DestroyImmediate(root);
            return pf;
        }

        static GameObject BuildAegisPrefab()
        {
            var root = new GameObject("Enemy_Aegis");
            var rb = root.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;
            var col = root.AddComponent<CapsuleCollider>(); col.isTrigger = true; col.height = 2.2f; col.radius = 0.98f; col.center = new Vector3(0f, 1.1f, 0f);
            var vis = InstantiateVisualOrFallback("Enemy_Aegis", "Visual", new Vector3(1.5f, 2.0f, 1.2f), _mats["Mat_EnemySlate"]);
            vis.transform.SetParent(root.transform, false);
            foreach (var c in vis.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            var e = root.AddComponent<EnemyAegis>();
            e.visualRoot = vis.transform;
            e.bodyRenderers = vis.GetComponentsInChildren<Renderer>(true);
            var pf = SavePrefab(root, $"{PrefabDir}/Enemy_Aegis.prefab");
            UnityEngine.Object.DestroyImmediate(root);
            return pf;
        }

        static GameObject BuildPrismPrefab()
        {
            var root = new GameObject("Enemy_Prism");
            var rb = root.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;
            var col = root.AddComponent<CapsuleCollider>(); col.isTrigger = true; col.height = 2.5f; col.radius = 0.85f; col.center = new Vector3(0f, 1.35f, 0f);
            var vis = InstantiateVisualOrFallback("Enemy_Prism", "Visual", new Vector3(1.1f, 2.2f, 1.1f), _mats["Mat_EnemyThreat"]);
            vis.transform.SetParent(root.transform, false);
            foreach (var c in vis.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            var e = root.AddComponent<EnemyPrism>();
            e.visualRoot = vis.transform;
            e.bodyRenderers = vis.GetComponentsInChildren<Renderer>(true);
            var pf = SavePrefab(root, $"{PrefabDir}/Enemy_Prism.prefab");
            UnityEngine.Object.DestroyImmediate(root);
            return pf;
        }

        static GameObject BuildBossPrefab()
        {
            var root = new GameObject("Boss_AeonWarden");
            var rb = root.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;
            var col = root.AddComponent<CapsuleCollider>(); col.isTrigger = true; col.height = 4.6f; col.radius = 1.65f; col.center = new Vector3(0f, 2.4f, 0f);
            var vis = InstantiateVisualOrFallback("Boss_AeonWarden", "Visual", new Vector3(3f, 4.8f, 2.5f), _mats["Mat_EnemyCarapace"]);
            vis.transform.SetParent(root.transform, false);
            foreach (var c in vis.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            var boss = root.AddComponent<BossAeonWarden>();
            boss.visualRoot = vis.transform;
            boss.bodyRenderers = vis.GetComponentsInChildren<Renderer>(true);
            var pf = SavePrefab(root, $"{PrefabDir}/Boss_AeonWarden.prefab");
            UnityEngine.Object.DestroyImmediate(root);
            return pf;
        }

        static GameObject BuildVitalCorePrefab()
        {
            var root = new GameObject("VitalCorePickup");
            var vis = InstantiateVisualOrFallback("Prop_VitalCore", "Visual", Vector3.one * 0.6f, _mats["Mat_EnergyEmerald"]);
            vis.transform.SetParent(root.transform, false);
            foreach (var c in vis.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            var lGo = new GameObject("HealLight");
            lGo.transform.SetParent(root.transform, false);
            var l = lGo.AddComponent<Light>(); l.type = LightType.Point; l.color = Palette.VitalEmerald; l.intensity = 2.0f; l.range = 4.5f;
            root.AddComponent<VitalCorePickup>();
            var pf = SavePrefab(root, $"{PrefabDir}/VitalCorePickup.prefab");
            UnityEngine.Object.DestroyImmediate(root);
            return pf;
        }

        static GameObject SavePrefab(GameObject go, string path)
        {
            var pf = PrefabUtility.SaveAsPrefabAsset(go, path);
            return pf;
        }

        static void BuildArenaScene(GameObject heroPf, GameObject chakramPf, GameObject stalkerPf, GameObject aegisPf, GameObject prismPf, GameObject bossPf, GameObject vitalPf)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // RenderSettings — Skybox, Twilight Gradient Ambient, Fog!
            if (_mats.TryGetValue("Mat_TwilightSkybox", out var skyMat))
                RenderSettings.skybox = skyMat;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#5E7CC4");
            RenderSettings.ambientEquatorColor = Hex("#3A385C");
            RenderSettings.ambientGroundColor = Hex("#241C33");
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Hex("#2A2444");
            RenderSettings.fogDensity = 0.0085f;

            // Global Volume
            var volGo = new GameObject("GlobalVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolPath);

            // Warm Low Sunset Key Light + Cool Back Rim Fill
            var keyGo = new GameObject("SunKeyLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = Palette.KeyLightWarm;
            key.intensity = 1.55f;
            key.shadows = LightShadows.Soft;
            key.shadowStrength = 0.72f;
            keyGo.transform.rotation = Quaternion.Euler(40f, 34f, 0f);

            var rimGo = new GameObject("CoolRimFill");
            var rim = rimGo.AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.color = Hex("#6EA2FF");
            rim.intensity = 0.62f;
            rim.shadows = LightShadows.None;
            rimGo.transform.rotation = Quaternion.Euler(28f, -148f, 0f);

            // Environment Container
            var env = new GameObject("Arena_Environment");

            // Luminous mystic twilight mist sea beneath the floating arena pit!
            var mistTex = LoadTex("tex_mist_sea");
            var mistGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            mistGo.name = "TwilightMistSea";
            UnityEngine.Object.DestroyImmediate(mistGo.GetComponent<Collider>());
            mistGo.transform.SetParent(env.transform, false);
            mistGo.transform.position = new Vector3(0f, -6.5f, 0f);
            mistGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            mistGo.transform.localScale = new Vector3(175f, 175f, 1f);
            var mistMat = SaveMat("Mat_MistSea", Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"));
            if (mistTex != null) { mistMat.mainTexture = mistTex; if (mistMat.HasProperty("_BaseMap")) mistMat.SetTexture("_BaseMap", mistTex); }
            if (mistMat.HasProperty("_BaseColor")) mistMat.SetColor("_BaseColor", new Color(0.95f, 0.90f, 1.0f, 0.92f));
            if (mistMat.HasProperty("_Surface")) mistMat.SetFloat("_Surface", 1f);
            if (mistMat.HasProperty("_SrcBlend")) mistMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (mistMat.HasProperty("_DstBlend")) mistMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            if (mistMat.HasProperty("_ZWrite")) mistMat.SetInt("_ZWrite", 0);
            mistMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mistMat.renderQueue = 2900;
            mistGo.GetComponent<MeshRenderer>().sharedMaterial = mistMat;

            // Octagonal Floor Deck (strictly y=0 walkable top!)
            var floor = InstantiateVisualOrFallback("Arena_FloorPlate", "Arena_FloorPlate", new Vector3(32f, 1f, 32f), _mats["Mat_FloorBasalt"]);
            floor.transform.SetParent(env.transform, false);
            floor.transform.position = Vector3.zero;
            var floorCol = floor.AddComponent<BoxCollider>();
            floorCol.center = new Vector3(0f, -0.5f, 0f);
            floorCol.size = new Vector3(36f, 1f, 36f);

            // 8 Modular Arena Retaining Walls flush at apothem 16.0m (inner bounce face faces inward!) + 8 Corner Braziers
            float apothem = 16.0f;
            for (int i = 0; i < 8; i++)
            {
                float ang = i * 45f;
                float rad = ang * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));

                var wall = InstantiateVisualOrFallback("Prop_ArenaWallSegment", $"ArenaWall_{i}", new Vector3(13.25f, 2.3f, 1.4f), _mats["Mat_StoneSlate"]);
                wall.transform.SetParent(env.transform, false);
                wall.transform.position = dir * apothem;
                wall.transform.rotation = Quaternion.Euler(0f, ang + 180f, 0f);
                foreach (var c in wall.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                var wc = wall.AddComponent<BoxCollider>();
                wc.center = new Vector3(0f, 1.2f, -0.8f);
                wc.size = new Vector3(13.4f, 2.6f, 1.6f);
                wall.AddComponent<MirrorSurface>().isMirrorBonus = true;

                // Corner Brazier Beacon Pylon centered on the floor apron anchor plates (r = 18.18m)
                float cRad = (ang + 22.5f) * Mathf.Deg2Rad;
                float cornerR = 18.18f;
                var brazier = InstantiateVisualOrFallback("Prop_CornerBrazier", $"CornerBrazier_{i}", new Vector3(1.1f, 3.6f, 1.1f), _mats["Mat_BrassTrim"]);
                brazier.transform.SetParent(env.transform, false);
                brazier.transform.position = new Vector3(Mathf.Sin(cRad) * cornerR, 0f, Mathf.Cos(cRad) * cornerR);
                brazier.transform.rotation = Quaternion.Euler(0f, ang + 22.5f, 0f);

                if (i % 2 == 0)
                {
                    var pl = new GameObject($"BrazierLight_{i}");
                    pl.transform.SetParent(brazier.transform, false);
                    pl.transform.localPosition = new Vector3(0f, 3.4f, 0f);
                    var l = pl.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = Palette.Bank0Amber;
                    l.intensity = 3.2f;
                    l.range = 16f;
                    l.shadows = LightShadows.None;
                }
            }

            // 4 Symmetric Angled Mirror Ricochet Pillars (CORE bank-shot geometry!)
            Vector3[] pillarPos = {
                new Vector3(-6.6f, 0f,  4.8f),
                new Vector3( 6.6f, 0f,  4.8f),
                new Vector3(-6.6f, 0f, -4.4f),
                new Vector3( 6.6f, 0f, -4.4f),
            };
            for (int i = 0; i < pillarPos.Length; i++)
            {
                var pil = InstantiateVisualOrFallback("Prop_MirrorPillar", $"MirrorPillar_{i}", new Vector3(2.2f, 4.4f, 2.2f), _mats["Mat_MirrorPanel"]);
                pil.transform.SetParent(env.transform, false);
                pil.transform.position = pillarPos[i];
                pil.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
                foreach (var c in pil.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                var pc = pil.AddComponent<BoxCollider>();
                pc.center = new Vector3(0f, 2.1f, 0f);
                pc.size = new Vector3(2.05f, 4.2f, 2.05f);
                pil.AddComponent<MirrorSurface>().isMirrorBonus = true;
            }

            // 4 Diagonal Deflector Wedges for wild 45-degree trick-shot angles (convex MeshCollider = TRUE angled reflections!)
            float[] wedgeAngles = { 45f, 135f, 225f, 315f };
            for (int i = 0; i < wedgeAngles.Length; i++)
            {
                float r = wedgeAngles[i] * Mathf.Deg2Rad;
                var w = InstantiateVisualOrFallback("Prop_DeflectorWedge", $"DeflectorWedge_{i}", new Vector3(3.2f, 1.5f, 1.6f), _mats["Mat_MirrorPanel"]);
                w.transform.SetParent(env.transform, false);
                w.transform.position = new Vector3(Mathf.Sin(r) * 13.4f, 0f, Mathf.Cos(r) * 13.4f);
                w.transform.rotation = Quaternion.Euler(0f, wedgeAngles[i] + 180f, 0f);
                foreach (var c in w.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                var mf = w.GetComponentInChildren<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    mc.convex = true;
                }
                else
                {
                    var wc = w.AddComponent<BoxCollider>();
                    wc.center = new Vector3(0f, 0.85f, 0f);
                    wc.size = new Vector3(3.1f, 1.7f, 1.4f);
                }
                w.AddComponent<MirrorSurface>().isMirrorBonus = true;
            }

            // 10 Dramatic Outer-Pit Floating Monolith Spires (sweeping parallax skyline!)
            System.Random rng = new System.Random(42);
            for (int i = 0; i < 10; i++)
            {
                float ang = i * 36f + (float)(rng.NextDouble() * 14 - 7);
                float dist = 28f + (float)(rng.NextDouble() * 18f);
                float rad = ang * Mathf.Deg2Rad;
                var mono = InstantiateVisualOrFallback("Prop_FloatingMonolith", $"SkyMonolith_{i}", new Vector3(4f, 16f, 4f), _mats["Mat_ObsidianDark"]);
                mono.transform.SetParent(env.transform, false);
                mono.transform.position = new Vector3(Mathf.Sin(rad) * dist, -4f + (float)(rng.NextDouble() * 8f), Mathf.Cos(rad) * dist);
                mono.transform.rotation = Quaternion.Euler((float)(rng.NextDouble() * 6 - 3), ang, (float)(rng.NextDouble() * 6 - 3));
                float sc = 0.85f + (float)(rng.NextDouble() * 0.9f);
                mono.transform.localScale = Vector3.one * sc;
            }

            // Spawn Hero Vesper & Solar-Edge Chakram
            var hero = (GameObject)PrefabUtility.InstantiatePrefab(heroPf);
            hero.transform.position = new Vector3(0f, 0f, -6.5f);
            var playerCtrl = hero.GetComponent<PlayerController>();

            var chakram = (GameObject)PrefabUtility.InstantiatePrefab(chakramPf);
            var chakramCtrl = chakram.GetComponent<ChakramWeapon>();
            playerCtrl.weapon = chakramCtrl;
            chakramCtrl.owner = playerCtrl;

            // Main Camera + Cinemachine 3.x Rig
            var camGo = new GameObject("MainCamera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 46f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 240f;
            camGo.AddComponent<AudioListener>();
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            urpCam.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            camGo.AddComponent<CinemachineBrain>();

            var rigRoot = new GameObject("CameraRig");
            var rigCtrl = rigRoot.AddComponent<CameraRigController>();
            var followProxy = new GameObject("GameplayFollowProxy");
            followProxy.transform.SetParent(rigRoot.transform, false);
            followProxy.transform.position = new Vector3(0f, 0.8f, -2.5f);

            var gpCamGo = new GameObject("CM_Gameplay");
            gpCamGo.transform.SetParent(rigRoot.transform, false);
            var gpCam = gpCamGo.AddComponent<CinemachineCamera>();
            gpCam.Target.TrackingTarget = followProxy.transform;
            gpCam.Lens.FieldOfView = 51f;
            var gpFollow = gpCamGo.AddComponent<CinemachineFollow>();
            gpFollow.FollowOffset = new Vector3(0f, 16.5f, -15.0f);
            gpCamGo.AddComponent<CinemachineRotationComposer>();
            var impListener = gpCamGo.AddComponent<CinemachineImpulseListener>();
            impListener.Gain = 1.0f;

            // Remove obsolete default white TMP fill reference issue: keep UI solid white with dark-tinted background panels
            var titlePivot = new GameObject("TitleOrbitPivot");
            titlePivot.transform.SetParent(rigRoot.transform, false);
            titlePivot.transform.position = new Vector3(0f, 1.5f, 0f);
            var tCamGo = new GameObject("CM_TitleOrbit");
            tCamGo.transform.SetParent(titlePivot.transform, false);
            tCamGo.transform.localPosition = new Vector3(11.8f, 3.8f, -13.8f);
            tCamGo.transform.LookAt(new Vector3(0f, 2.1f, 0f));
            var titleCam = tCamGo.AddComponent<CinemachineCamera>();
            titleCam.Lens.FieldOfView = 44f;
            titleCam.Priority = 20;
            gpCam.Priority = 5;

            rigCtrl.gameplayCam = gpCam;
            rigCtrl.titleCam = titleCam;
            rigCtrl.playerTarget = hero.transform;
            rigCtrl.gameplayFollowProxy = followProxy.transform;
            rigCtrl.titleOrbitPivot = titlePivot.transform;

            // Core Systems
            var sys = new GameObject("_GameSystems");
            sys.AddComponent<ArenaAmbientAnimator>();
            var juice = sys.AddComponent<TimeAndJuiceManager>();
            var impSrc = sys.AddComponent<CinemachineImpulseSource>();
            impSrc.ImpulseDefinition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump;
            impSrc.ImpulseDefinition.ImpulseDuration = 0.22f;
            juice.impulseSource = impSrc;

            var audio = sys.AddComponent<GameAudio>();
            WireAudioClips(audio);

            var vfx = sys.AddComponent<VfxPool>();
            vfx.glowTex  = LoadTex("vfx_glow_soft");
            vfx.ringTex  = LoadTex("vfx_ring_sharp");
            vfx.sparkTex = LoadTex("vfx_spark_streak");
            vfx.dustTex  = LoadTex("vfx_dust_puff");
            vfx.slashTex = LoadTex("vfx_slash_arc");

            var ui = BuildFullCanvasUI();

            var gm = sys.AddComponent<GameManager>();
            gm.stalkerPrefab = stalkerPf;
            gm.aegisPrefab = aegisPf;
            gm.prismPrefab = prismPf;
            gm.bossWardenPrefab = bossPf;
            gm.vitalCorePrefab = vitalPf;
            gm.player = playerCtrl;
            gm.cameraRig = rigCtrl;
            gm.shellUI = ui;

            // EventSystem with New Input System UI module!
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        static void WireAudioClips(GameAudio a)
        {
            a.musicTitle       = LoadClip(AudioMusic, "music_title_loop");
            a.musicCombat      = LoadClip(AudioMusic, "music_combat_loop");
            a.musicBoss        = LoadClip(AudioMusic, "music_boss_loop");

            a.sfxThrow         = LoadClip(AudioSfx, "sfx_chakram_throw");
            a.sfxBank1         = LoadClip(AudioSfx, "sfx_bank_1");
            a.sfxBank2         = LoadClip(AudioSfx, "sfx_bank_2");
            a.sfxBank3         = LoadClip(AudioSfx, "sfx_bank_3");
            a.sfxBankMax       = LoadClip(AudioSfx, "sfx_bank_max");
            a.sfxEnemyHit      = LoadClip(AudioSfx, "sfx_enemy_hit");
            a.sfxEnemyKill     = LoadClip(AudioSfx, "sfx_enemy_kill");
            a.sfxShieldDeflect = LoadClip(AudioSfx, "sfx_shield_deflect");
            a.sfxRecallHold    = LoadClip(AudioSfx, "sfx_recall_hold");
            a.sfxRecallSnap    = LoadClip(AudioSfx, "sfx_recall_snap");
            a.sfxPerfectCatch  = LoadClip(AudioSfx, "sfx_perfect_catch");
            a.sfxCatchNormal   = LoadClip(AudioSfx, "sfx_catch_normal");
            a.sfxDash          = LoadClip(AudioSfx, "sfx_dash");
            a.sfxGraze         = LoadClip(AudioSfx, "sfx_graze");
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

        static GameShellUI BuildFullCanvasUI()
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
            Sprite panelSpr = LoadSprite("ui_panel_9slice");
            Sprite btnSpr   = LoadSprite("ui_btn_solid");
            Sprite logoSpr  = LoadSprite("ui_logo_emblem");
            string whitePath = $"{UiTexDir}/_ui_fill_white.png";
            if (!File.Exists(whitePath))
            {
                var wt = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                var cols = new Color[16];
                for (int i = 0; i < cols.Length; i++) cols[i] = Color.white;
                wt.SetPixels(cols);
                wt.Apply();
                File.WriteAllBytes(whitePath, wt.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(wt);
                AssetDatabase.ImportAsset(whitePath, ImportAssetOptions.ForceUpdate);
                var wti = AssetImporter.GetAtPath(whitePath) as TextureImporter;
                if (wti != null) { wti.textureType = TextureImporterType.Sprite; wti.spriteImportMode = SpriteImportMode.Single; wti.mipmapEnabled = false; wti.SaveAndReimport(); }
            }
            Sprite whiteSpr = AssetDatabase.LoadAssetAtPath<Sprite>(whitePath);

            // Load 9 Boon Card sprites indexed by BoonId order
            string[] boonNames = {
                "boon_twin_disc", "boon_magnetic", "boon_frost_recall",
                "boon_graze_nova", "boon_prism_split", "boon_lightning_tether",
                "boon_vampiric", "boon_mirror_walls", "boon_overclock"
            };
            ui.boonSprites = new Sprite[boonNames.Length];
            for (int i = 0; i < boonNames.Length; i++) ui.boonSprites[i] = LoadSprite(boonNames[i]);

            // Bullet-time tint vignette
            ui.bulletTimeVignette = CreateFullImage("BulletTimeTint", canvasGo.transform, Palette.WithAlpha(Palette.Bank1Cyan, 0f), false);
            ui.flashOverlay = CreateFullImage("FlashOverlay", canvasGo.transform, Palette.WithAlpha(Palette.Bank3Supernova, 0f), false);
            ui.fadeOverlay = CreateFullImage("FadeOverlay", canvasGo.transform, Palette.WithAlpha(Palette.ScrimDark, 0f), false);

            // ==== TITLE PANEL (Framing the Hero Arena cleanly in the center window!) ====
            var title = CreatePanel("TitlePanel", canvasGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.clear);
            ui.titlePanel = title;
            CreateFullImage("TitleScrim", title.transform, Palette.WithAlpha(Palette.ScrimDark, 0.22f), false);

            var emblemGo = new GameObject("TitleEmblem");
            emblemGo.transform.SetParent(title.transform, false);
            var emblemImg = emblemGo.AddComponent<Image>();
            emblemImg.sprite = logoSpr ?? whiteSpr;
            emblemImg.color = logoSpr != null ? Color.white : Palette.Bank2Gold;
            emblemImg.preserveAspect = true;
            var embRt = emblemImg.rectTransform;
            embRt.anchorMin = embRt.anchorMax = new Vector2(0.5f, 0.885f);
            embRt.sizeDelta = new Vector2(138, 138);

            var tTitle = CreateTMP("GameTitle", title.transform, "RICOCHET REAPER", 94, Palette.Bank2Gold, FontStyles.Bold, new Vector2(0.5f, 0.755f), new Vector2(1380, 118));
            tTitle.characterSpacing = 10f;

            var tSub = CreateTMP("GameSubtitle", title.transform, "BANK TO MULTIPLY   ·   HOLD RMB TETHER-RECALL   ·   PERFECT CATCH", 21, Palette.Bank1Cyan, FontStyles.Bold, new Vector2(0.5f, 0.678f), new Vector2(1240, 38));
            tSub.characterSpacing = 5f;

            var playBtn = CreateStyledButton("PlayButton", title.transform, "PLAY", new Vector2(0.5f, 0.20f), new Vector2(330, 82), Palette.Bank2Gold, Palette.ObsidianDark, btnSpr ?? whiteSpr, 38);
            ui.playButton = playBtn;

            ui.titlePromptText = CreateTMP("PressPrompt", title.transform, "PRESS ENTER OR SPACE TO REAP", 21, Palette.TextLight, FontStyles.Bold, new Vector2(0.5f, 0.11f), new Vector2(780, 38));
            ui.titlePromptText.characterSpacing = 4f;

            ui.titleBestText = CreateTMP("BestRow", title.transform, "", 18, Palette.BrassTrim, FontStyles.Bold, new Vector2(0.5f, 0.045f), new Vector2(1100, 34));

            // ==== COMBAT HUD ====
            var hud = CreatePanel("HudPanel", canvasGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.clear);
            ui.hudPanel = hud;

            // Top-left: Vitality Heart Cores + Dash bar + Bank charge badge (WHITE tint keeps bright GOLD brass rim!)
            var tlBox = CreateSlicedBox("TopLeftHUD", hud.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(215, -84), new Vector2(388, 128), panelSpr, new Color(1f, 1f, 1f, 0.94f));
            ui.heartIcons = new Image[5];
            for (int i = 0; i < 5; i++)
            {
                var h = new GameObject($"Heart_{i}");
                h.transform.SetParent(tlBox.transform, false);
                var img = h.AddComponent<Image>();
                img.sprite = whiteSpr;
                img.color = Palette.VitalEmerald;
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(50 + i * 60, -38);
                rt.sizeDelta = new Vector2(32, 32);
                rt.localRotation = Quaternion.Euler(0, 0, 45f);
                ui.heartIcons[i] = img;
            }
            var dashLbl = CreateTMP("DashLbl", tlBox.transform, "DASH", 16, Palette.TextLight, FontStyles.Bold, new Vector2(0.28f, 0.36f), new Vector2(160, 22));
            dashLbl.alignment = TextAlignmentOptions.Left;
            var dashBg = CreateImageBar("DashBg", tlBox.transform, new Vector2(114, -100), new Vector2(174, 14), Palette.StoneSlate, whiteSpr);
            ui.dashBarFill = CreateFilledChild("DashFill", dashBg.transform, Palette.Bank1Cyan, whiteSpr);
            ui.bankBadgeText = CreateTMP("BankBadge", tlBox.transform, "BANK ×1", 26, Palette.Bank0Amber, FontStyles.Bold, new Vector2(0.76f, 0.26f), new Vector2(160, 36));

            // Top-center: Wave & Foes + Boss Bar (clean vertical rhythm, zero overlap!)
            ui.waveText = CreateTMP("WaveText", hud.transform, "WAVE 1/8", 34, Palette.TextLight, FontStyles.Bold, new Vector2(0.5f, 0.962f), new Vector2(420, 44));
            ui.enemiesLeftText = CreateTMP("FoesText", hud.transform, "FOES 3", 18, Palette.EnemyThreat, FontStyles.Bold, new Vector2(0.5f, 0.922f), new Vector2(260, 26));

            var bossRoot = CreateSlicedBox("BossBarRoot", hud.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -138), new Vector2(680, 62), panelSpr, new Color(1f, 1f, 1f, 0.96f));
            ui.bossBarRoot = bossRoot;
            ui.bossNameText = CreateTMP("BossName", bossRoot.transform, "AEON WARDEN", 19, Palette.EnemyThreat, FontStyles.Bold, new Vector2(0.5f, 0.72f), new Vector2(560, 24));
            var bBg = CreateImageBar("BossBg", bossRoot.transform, new Vector2(340, -44), new Vector2(610, 15), Palette.ObsidianDark, whiteSpr);
            ui.bossHpFill = CreateFilledChild("BossFill", bBg.transform, Palette.EnemyThreat, whiteSpr);
            bossRoot.SetActive(false);

            // Top-right: Score, Style Rank & Combo Meter + Pause icon button
            var trBox = CreateSlicedBox("TopRightHUD", hud.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-212, -84), new Vector2(376, 128), panelSpr, new Color(1f, 1f, 1f, 0.94f));
            ui.scoreText = CreateTMP("ScoreText", trBox.transform, "0", 42, Palette.Bank2Gold, FontStyles.Bold, new Vector2(0.41f, 0.70f), new Vector2(240, 48));
            ui.scoreText.alignment = TextAlignmentOptions.Right;
            ui.rankBadgeText = CreateTMP("RankBadge", trBox.transform, "C", 54, Palette.TextMuted, FontStyles.Bold, new Vector2(0.83f, 0.52f), new Vector2(110, 68));
            ui.comboCountText = CreateTMP("ComboCount", trBox.transform, "x1", 26, Palette.Bank1Cyan, FontStyles.Bold, new Vector2(0.41f, 0.36f), new Vector2(160, 32));
            ui.comboCountText.alignment = TextAlignmentOptions.Right;
            var cbBg = CreateImageBar("ComboBg", trBox.transform, new Vector2(146, -104), new Vector2(236, 10), Palette.StoneSlate, whiteSpr);
            ui.comboBarFill = CreateFilledChild("ComboFill", cbBg.transform, Palette.Bank1Cyan, whiteSpr);

            ui.pauseButton = CreateStyledButton("PauseBtn", hud.transform, "II", new Vector2(0.968f, 0.06f), new Vector2(64, 54), Palette.StoneSlate, Palette.TextLight, btnSpr ?? whiteSpr, 22);

            // Bottom-center: Overdrive Bar lifted cleanly above crisp control legend!
            var odBox = CreateSlicedBox("OverdriveBox", hud.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 86), new Vector2(560, 64), panelSpr, new Color(1f, 1f, 1f, 0.94f));
            var odBg = CreateImageBar("OdBg", odBox.transform, new Vector2(280, -44), new Vector2(500, 16), Palette.StoneSlate, whiteSpr);
            ui.overdriveBarFill = CreateFilledChild("OdFill", odBg.transform, Palette.Bank0Amber, whiteSpr);
            ui.overdriveLabel = CreateTMP("OdLabel", odBox.transform, "OVERDRIVE  25%", 17, Palette.TextLight, FontStyles.Bold, new Vector2(0.5f, 0.72f), new Vector2(440, 24));

            var legend = CreateTMP("ControlsLegend", hud.transform, "WASD MOVE   ·   LMB THROW / CATCH   ·   RMB HOLD BULLET-TIME RECALL   ·   SPACE DASH   ·   Q OVERDRIVE", 15, Palette.WithAlpha(Palette.TextLight, 0.78f), FontStyles.Bold, new Vector2(0.5f, 0.024f), new Vector2(1500, 26));
            legend.characterSpacing = 1.6f;

            // Center Milestone Banner (lowered cleanly below Boss HP Bar!)
            ui.hintBannerText = CreateTMP("HintBanner", hud.transform, "", 60, Palette.Bank2Gold, FontStyles.Bold, new Vector2(0.5f, 0.62f), new Vector2(1200, 92));

            // ==== BOON SELECT OVERLAY ====
            var boon = CreatePanel("BoonPanel", canvasGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.ScrimDark, 0.78f));
            ui.boonPanel = boon;
            CreateTMP("BoonHeader", boon.transform, "CLAIM YOUR BOON", 54, Palette.Bank2Gold, FontStyles.Bold, new Vector2(0.5f, 0.83f), new Vector2(900, 74)).characterSpacing = 6f;
            ui.boonCards = new GameShellUI.BoonCardSlot[3];
            for (int i = 0; i < 3; i++)
            {
                float x = 0.5f + (i - 1) * 0.255f;
                var cardBtnGo = new GameObject($"BoonCard_{i}");
                cardBtnGo.transform.SetParent(boon.transform, false);
                var bg = cardBtnGo.AddComponent<Image>();
                bg.sprite = panelSpr ?? whiteSpr;
                bg.type = panelSpr != null ? Image.Type.Sliced : Image.Type.Simple;
                bg.color = Color.white; // Keeps bright gold brass frame!
                var rt = bg.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(x, 0.45f);
                rt.sizeDelta = new Vector2(400, 500);
                var btn = cardBtnGo.AddComponent<Button>();

                var borderGo = new GameObject("AccentBar");
                borderGo.transform.SetParent(cardBtnGo.transform, false);
                var border = borderGo.AddComponent<Image>();
                border.sprite = whiteSpr;
                border.color = Palette.Bank1Cyan;
                var brt = border.rectTransform;
                brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.962f);
                brt.sizeDelta = new Vector2(300, 8);

                var iconGo = new GameObject("Icon");
                iconGo.transform.SetParent(cardBtnGo.transform, false);
                var iconImg = iconGo.AddComponent<Image>();
                iconImg.preserveAspect = true;
                var irt = iconImg.rectTransform;
                irt.anchorMin = irt.anchorMax = new Vector2(0.5f, 0.69f);
                irt.sizeDelta = new Vector2(182, 182);

                var keyTxt = CreateTMP("Key", cardBtnGo.transform, $"[{i + 1}]", 22, Palette.BrassTrim, FontStyles.Bold, new Vector2(0.86f, 0.90f), new Vector2(60, 34));
                var tagTxt = CreateTMP("Tag", cardBtnGo.transform, "TAG", 20, Palette.Bank1Cyan, FontStyles.Bold, new Vector2(0.5f, 0.45f), new Vector2(340, 32));
                var ttlTxt = CreateTMP("Title", cardBtnGo.transform, "TITLE", 31, Palette.TextLight, FontStyles.Bold, new Vector2(0.5f, 0.35f), new Vector2(360, 44));
                var dscTxt = CreateTMP("Desc", cardBtnGo.transform, "Description", 21, Palette.TextMuted, FontStyles.Normal, new Vector2(0.5f, 0.17f), new Vector2(332, 118));
                dscTxt.textWrappingMode = TextWrappingModes.Normal;

                ui.boonCards[i] = new GameShellUI.BoonCardSlot { button = btn, border = border, icon = iconImg, keyBadge = keyTxt, tagText = tagTxt, titleText = ttlTxt, descText = dscTxt };
            }
            boon.SetActive(false);

            // ==== PAUSE & SETTINGS OVERLAY ====
            var pause = CreatePanel("PausePanel", canvasGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.ScrimDark, 0.78f));
            ui.pausePanel = pause;
            var pBox = CreateSlicedBox("PauseBox", pause.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(580, 560), panelSpr, Color.white);
            CreateTMP("PauseTitle", pBox.transform, "PAUSED", 46, Palette.Bank2Gold, FontStyles.Bold, new Vector2(0.5f, 0.875f), new Vector2(400, 62)).characterSpacing = 6f;
            ui.musicSlider = CreateSliderRow("Music", pBox.transform, "MUSIC", 0.70f, whiteSpr, Palette.Bank1Cyan);
            ui.sfxSlider   = CreateSliderRow("SFX",   pBox.transform, "SFX",   0.58f, whiteSpr, Palette.Bank0Amber);
            ui.voiceSlider = CreateSliderRow("Voice", pBox.transform, "VOICE", 0.46f, whiteSpr, Palette.Bank2Gold);
            ui.resumeButton       = CreateStyledButton("ResumeBtn", pBox.transform, "RESUME", new Vector2(0.5f, 0.305f), new Vector2(320, 58), Palette.Bank2Gold, Palette.ObsidianDark, btnSpr ?? whiteSpr, 24);
            ui.pauseRestartButton = CreateStyledButton("RestartBtn", pBox.transform, "RESTART RUN", new Vector2(0.5f, 0.195f), new Vector2(320, 52), Palette.StoneSlate, Palette.TextLight, btnSpr ?? whiteSpr, 22);
            ui.pauseTitleButton   = CreateStyledButton("TitleBtn", pBox.transform, "TITLE", new Vector2(0.5f, 0.09f), new Vector2(320, 48), Hex("#363D52"), Palette.TextLight, btnSpr ?? whiteSpr, 20);
            pause.SetActive(false);

            // ==== END SCREEN ====
            var end = CreatePanel("EndPanel", canvasGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Palette.WithAlpha(Palette.ScrimDark, 0.82f));
            ui.endPanel = end;
            var eBox = CreateSlicedBox("EndBox", end.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760, 570), panelSpr, Color.white);
            ui.endTitleText = CreateTMP("EndTitle", eBox.transform, "SHATTERED", 52, Palette.EnemyThreat, FontStyles.Bold, new Vector2(0.5f, 0.83f), new Vector2(680, 74));
            ui.endStatsText = CreateTMP("EndStats", eBox.transform, "", 25, Palette.TextLight, FontStyles.Bold, new Vector2(0.5f, 0.56f), new Vector2(640, 180));
            ui.endStatsText.lineSpacing = 22f;
            ui.endBestText  = CreateTMP("EndBest",  eBox.transform, "", 20, Palette.BrassTrim, FontStyles.Bold, new Vector2(0.5f, 0.35f), new Vector2(640, 38));
            ui.endRestartButton = CreateStyledButton("EndRestart", eBox.transform, "REAP AGAIN  [R]", new Vector2(0.32f, 0.20f), new Vector2(280, 62), Palette.Bank2Gold, Palette.ObsidianDark, btnSpr ?? whiteSpr, 23);
            ui.endTitleButton   = CreateStyledButton("EndTitleBtn", eBox.transform, "TITLE", new Vector2(0.70f, 0.20f), new Vector2(220, 62), Palette.StoneSlate, Palette.TextLight, btnSpr ?? whiteSpr, 23);
            ui.endEndlessButton = CreateStyledButton("EndEndless", eBox.transform, "ENDLESS ∞", new Vector2(0.5f, 0.082f), new Vector2(250, 50), Palette.Bank1Cyan, Palette.ObsidianDark, btnSpr ?? whiteSpr, 21);
            end.SetActive(false);

            return ui;
        }

        static GameObject CreatePanel(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color col)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax;
            rt.offsetMin = oMin; rt.offsetMax = oMax;
            if (col.a > 0f)
            {
                var img = go.AddComponent<Image>();
                img.color = col;
            }
            return go;
        }

        static Image CreateFullImage(string name, Transform parent, Color col, bool raycast)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = col;
            img.raycastTarget = raycast;
            var rt = img.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            return img;
        }

        static GameObject CreateSlicedBox(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 anchoredPos, Vector2 size, Sprite spr, Color col)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = spr;
            img.type = spr != null ? Image.Type.Sliced : Image.Type.Simple;
            img.color = col;
            var rt = img.rectTransform;
            rt.anchorMin = aMin; rt.anchorMax = aMax;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            return go;
        }

        static GameObject CreateImageBar(string name, Transform parent, Vector2 pos, Vector2 size, Color col, Sprite spr)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = spr;
            img.color = col;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return go;
        }

        static Image CreateFilledChild(string name, Transform parent, Color col, Sprite spr)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = spr;
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillOrigin = 0;
            img.fillAmount = 1f;
            img.color = col;
            var rt = img.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            return img;
        }

        static TextMeshProUGUI CreateTMP(string name, Transform parent, string text, float size, Color col, FontStyles style, Vector2 anchorPos, Vector2 boxSize)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = col;
            tmp.fontStyle = style;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = Palette.WithAlpha(Palette.ObsidianDark, 0.85f);
            sh.effectDistance = new Vector2(2f, -2f);
            var rt = tmp.rectTransform;
            rt.anchorMin = rt.anchorMax = anchorPos;
            rt.sizeDelta = boxSize;
            rt.anchoredPosition = Vector2.zero;
            return tmp;
        }

        static Button CreateStyledButton(string name, Transform parent, string label, Vector2 anchor, Vector2 size, Color bgCol, Color txtCol, Sprite spr, float fontSize)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = spr;
            img.type = spr != null ? Image.Type.Sliced : Image.Type.Simple;
            img.color = bgCol;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.sizeDelta = size;
            var btn = go.AddComponent<Button>();
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.1f, 1.1f, 1.1f, 1f);
            cb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            btn.colors = cb;

            var lbl = CreateTMP("Label", go.transform, label, fontSize, txtCol, FontStyles.Bold, new Vector2(0.5f, 0.5f), size);
            lbl.characterSpacing = 3f;
            // Remove dark drop shadow when text itself is dark (keeps PLAY / RESUME razor-sharp!)
            if (txtCol.r + txtCol.g + txtCol.b < 0.8f)
            {
                var sh = lbl.GetComponent<Shadow>();
                if (sh != null) UnityEngine.Object.DestroyImmediate(sh);
            }
            return btn;
        }

        static Slider CreateSliderRow(string name, Transform parent, string label, float anchorY, Sprite whiteSpr, Color fillCol)
        {
            var lbl = CreateTMP($"{name}Lbl", parent, label, 22, Palette.TextLight, FontStyles.Bold, new Vector2(0.20f, anchorY), new Vector2(120, 32));
            lbl.alignment = TextAlignmentOptions.Left;

            var go = new GameObject($"{name}Slider");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.62f, anchorY);
            rt.sizeDelta = new Vector2(280, 28);

            var bg = CreateFullImage("Background", go.transform, Palette.StoneSlate, true); bg.sprite = whiteSpr;
            var fillArea = CreatePanel("FillArea", go.transform, new Vector2(0, 0.25f), new Vector2(1, 0.75f), Vector2.zero, Vector2.zero, Color.clear);
            var fill = CreateFullImage("Fill", fillArea.transform, fillCol, false); fill.sprite = whiteSpr;
            var handleArea = CreatePanel("HandleArea", go.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.clear);
            var handleGo = new GameObject("Handle");
            handleGo.transform.SetParent(handleArea.transform, false);
            var handle = handleGo.AddComponent<Image>(); handle.sprite = whiteSpr; handle.color = Palette.TextLight;
            handle.rectTransform.sizeDelta = new Vector2(18, 30);

            var s = go.AddComponent<Slider>();
            s.fillRect = fill.rectTransform;
            s.handleRect = handle.rectTransform;
            s.minValue = 0f; s.maxValue = 1f; s.value = 0.8f;
            return s;
        }

        static Texture2D LoadTex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{name}.png");
        static Sprite LoadSprite(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{UiTexDir}/{name}.png");
        static AudioClip LoadClip(string folder, string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{folder}/{name}.wav");
        static Color Hex(string h) => Palette.Hex(h);
    }
}
