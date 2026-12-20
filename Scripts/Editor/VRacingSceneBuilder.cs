using System.Collections.Generic;
using System.IO;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VRRacing.Editor
{
    public static class VRacingSceneBuilder
    {
        const string k_ScenePath = "Assets/_Project/Scenes/VRRacingMain.unity";
        const string k_ArtRoot = "Assets/_Project/Art";
        const string k_MatRoot = "Assets/_Project/Art/Materials";
        const string k_FontTtfPath = "Assets/_Project/Art/Fonts/BeVietnamPro-SemiBold.ttf";
        const string k_FontSdfPath = "Assets/_Project/Art/Fonts/BeVietnamPro-SemiBold SDF.asset";
        const string k_CarConceptPath = "Assets/_Project/Art/Cars/CarConcept/CarConcept.glb";
        const string k_CityModelsDir = "Assets/_Project/Art/CityModels";
        const string k_XriOriginPrefab = "Assets/VRTemplateAssets/Prefabs/Setup/Complete XR Origin Set Up Variant.prefab";
        const string k_XriOriginFallback = "Assets/Samples/XR Interaction Toolkit/3.6.1/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";
        const string k_XriSimulatorPrefab = "Assets/Samples/XR Interaction Toolkit/3.6.1/XR Interaction Simulator/XR Interaction Simulator.prefab";
        const string k_XriInputActionsPath = "Assets/Samples/XR Interaction Toolkit/3.6.1/Starter Assets/XRI Default Input Actions.inputactions";

        [MenuItem("VR Racing/1. Build Full Realistic Scene (And Open)", priority = 1)]
        public static void BuildFullSceneMenu()
        {
            BuildFullScene();
            Debug.Log("[VRRacing] Dựng xong scene: " + k_ScenePath + ". Nhấn Play để test ngay với XR Simulator!");
        }

        [MenuItem("VR Racing/2. Preview Mobile Touch Mode in Editor (Toggle)", priority = 2)]
        public static void ToggleMobilePreview()
        {
            var gm = Object.FindAnyObjectByType<GameModeManager>();
            if (gm == null)
            {
                Debug.LogWarning("[VRRacing] Hãy chạy Build Full Realistic Scene trước.");
                return;
            }
            Undo.RecordObject(gm, "Toggle Mobile Preview");
            gm.forceMobileInEditor = !gm.forceMobileInEditor;
            EditorUtility.SetDirty(gm);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log("[VRRacing] forceMobileInEditor = " + gm.forceMobileInEditor);
        }

        [MenuItem("VR Racing/3. Configure Android APK Build Settings", priority = 3)]
        public static void ConfigureAndroidSettings()
        {
            PlayerSettings.companyName = "VRRacingProject";
            PlayerSettings.productName = "VR Street Racer";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.vrracing.streetracer");
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            Debug.Log("[VRRacing] Đã cấu hình Android PlayerSettings (Landscape, Min SDK 26). Nếu chưa cài Android module trong Unity Hub, hãy cài thêm Android Build Support rồi File -> Build Profiles -> Android -> Build.");
        }

        public static void BuildFullScene()
        {
            EnsureDir("Assets/_Project/Scenes");
            EnsureDir(k_MatRoot);

            ConfigureImportedTextures();
            EnsureGlbsImported();
            var fontAsset = EnsureVietnameseFontAsset();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Bầu trời HDRI & Ánh sáng & Post-Processing Realistic
            SetupLightingAndPostProcessing();

            // 2. Vật liệu PBR
            var mats = CreateMaterials();

            // 3. Mặt đất & Đường đua khép kín + Pit Garage + Thành phố 3D
            var trackRoot = new GameObject("Environment");
            var roadLoop = GenerateTrackWaypoints();
            BuildTerrainAndTrack(trackRoot.transform, roadLoop, mats, out Renderer[] startLights);
            BuildPitGarage(trackRoot.transform, mats, fontAsset);
            BuildCityDistrict(trackRoot.transform, roadLoop, mats);

            // 4. Điểm kiểm tra vòng đua, Item Boost, Vật cản vật lý
            var raceRoot = new GameObject("RaceSystem");
            var lapMgr = raceRoot.AddComponent<LapManager>();
            lapMgr.totalLaps = 3;
            BuildCheckpoints(raceRoot.transform, roadLoop, lapMgr, mats);
            BuildPickupsAndObstacles(trackRoot.transform, roadLoop, mats);

            // 5. Xe người chơi ở hàng 1 bên trái vạch xuất phát (lòng đường rộng 25m)
            Vector3 playerCarPos = roadLoop[0] + new Vector3(-3.8f, 0.08f, -4f);
            Quaternion playerCarRot = Quaternion.LookRotation((roadLoop[1] - roadLoop[0]).normalized, Vector3.up);
            var playerCarGo = BuildPlayerCar(playerCarPos, playerCarRot, mats, lapMgr, fontAsset);
            var playerCar = playerCarGo.GetComponent<CarController>();
            var playerEntry = playerCarGo.GetComponent<VehicleEntryExit>();

            // 6. Đủ 8 xe xếp 4 hàng x 2 làn ngay vạch xuất phát (1 xe người chơi + 7 xe AI)
            var ai1 = BuildAICar("AICar_Red", roadLoop[0] + new Vector3(3.8f, 0.08f, -4f), playerCarRot, mats.carRed, mats, roadLoop, 1, 118f, laneOffset: 4.2f, alwaysCruise: false);
            var ai2 = BuildAICar("AICar_Blue", roadLoop[0] + new Vector3(-3.8f, 0.08f, -12f), playerCarRot, mats.carBlue, mats, roadLoop, 1, 114f, laneOffset: -4.2f, alwaysCruise: false);
            var ai3 = BuildAICar("AICar_Gold", roadLoop[0] + new Vector3(3.8f, 0.08f, -12f), playerCarRot, mats.goldBanner, mats, roadLoop, 1, 111f, laneOffset: 3.6f, alwaysCruise: false);
            var ai4 = BuildAICar("AICar_Green", roadLoop[0] + new Vector3(-3.8f, 0.08f, -20f), playerCarRot, MakeLit("Mat_AI_Green", new Color(0.10f, 0.65f, 0.34f), 0.72f, 0.90f), mats, roadLoop, 1, 108f, laneOffset: -3.6f, alwaysCruise: false);
            var ai5 = BuildAICar("AICar_White", roadLoop[0] + new Vector3(3.8f, 0.08f, -20f), playerCarRot, MakeLit("Mat_AI_White", new Color(0.92f, 0.93f, 0.95f), 0.72f, 0.90f), mats, roadLoop, 1, 105f, laneOffset: 5.0f, alwaysCruise: false);
            var ai6 = BuildAICar("AICar_Orange", roadLoop[0] + new Vector3(-3.8f, 0.08f, -28f), playerCarRot, MakeLit("Mat_AI_Orange", new Color(0.96f, 0.48f, 0.06f), 0.72f, 0.90f), mats, roadLoop, 1, 102f, laneOffset: -5.0f, alwaysCruise: false);
            var ai7 = BuildAICar("AICar_Purple", roadLoop[0] + new Vector3(3.8f, 0.08f, -28f), playerCarRot, MakeLit("Mat_AI_Purple", new Color(0.48f, 0.18f, 0.82f), 0.72f, 0.90f), mats, roadLoop, 1, 99f, laneOffset: 0f, alwaysCruise: false);

            // 7. RaceManager (Tổng cộng 8 tay đua)
            var raceMgr = raceRoot.AddComponent<RaceManager>();
            raceMgr.lapManager = lapMgr;
            raceMgr.playerCar = playerCar;
            raceMgr.aiCars = new[] { ai1, ai2, ai3, ai4, ai5, ai6, ai7 };
            raceMgr.startLightRenderers = startLights;

            // 8. NPC Kỹ thuật viên Pit Crew + Khán giả cổ vũ cạnh vạch xuất phát
            BuildPitCrewNPC(playerCarPos + playerCarRot * new Vector3(-4.2f, 0f, 1.8f),
                Quaternion.LookRotation((playerCarPos - (playerCarPos + playerCarRot * new Vector3(-4.2f, 0f, 1.8f))).normalized, Vector3.up),
                mats, fontAsset);
            SpawnCheeringSpectator("Spectator_1", roadLoop[0] + new Vector3(14.8f, 0f, -3.5f), Quaternion.Euler(0f, -90f, 0f), mats.carRed, 0.7f, mats);
            SpawnCheeringSpectator("Spectator_2", roadLoop[0] + new Vector3(14.8f, 0f, 3.5f), Quaternion.Euler(0f, -95f, 0f), mats.goldBanner, 1.9f, mats);

            // 9. Nhân vật người góc nhìn thứ 3 + XR Origin + Simulator + Camera + Mobile/Desktop HUD
            SetupPlayerRigAndUI(playerCarPos, playerCarRot, playerEntry, raceMgr, lapMgr, mats, fontAsset);

            EditorSceneManager.SaveScene(scene, k_ScenePath);
            RegisterBuildScene(k_ScenePath);
        }

        static void EnsureDir(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            var parts = assetPath.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }

        static void EnsureGlbsImported()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(k_CarConceptPath) == null && File.Exists(k_CarConceptPath))
                AssetDatabase.ImportAsset(k_CarConceptPath, ImportAssetOptions.ForceUpdate);

            string colormapPath = k_CityModelsDir + "/Textures/colormap.png";
            if (File.Exists(colormapPath))
                AssetDatabase.ImportAsset(colormapPath, ImportAssetOptions.ForceSynchronousImport);

            bool reimportCity = !EditorPrefs.GetBool("VRRacing_CityTexLinked", false);
            if (Directory.Exists(k_CityModelsDir))
            {
                foreach (var f in Directory.GetFiles(k_CityModelsDir, "*.glb"))
                {
                    string ap = f.Replace('\\', '/');
                    if (reimportCity || AssetDatabase.LoadAssetAtPath<GameObject>(ap) == null)
                        AssetDatabase.ImportAsset(ap, ImportAssetOptions.ForceUpdate);
                }
                if (reimportCity) EditorPrefs.SetBool("VRRacing_CityTexLinked", true);
            }
        }

        static void ConfigureImportedTextures()
        {
            string[] normals =
            {
                k_ArtRoot + "/Textures/asphalt_02_nor_gl_2k.jpg",
                k_ArtRoot + "/Textures/aerial_grass_rock_nor_gl_1k.jpg",
                k_ArtRoot + "/Textures/concrete_floor_02_nor_gl_1k.jpg",
                k_ArtRoot + "/Textures/red_brick_03_nor_gl_1k.jpg",
                k_ArtRoot + "/Textures/concrete_wall_006_nor_gl_1k.jpg",
                k_ArtRoot + "/Textures/plaster_brick_01_nor_gl_1k.jpg"
            };
            foreach (var p in normals)
            {
                if (!File.Exists(p)) continue;
                var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                if (ti != null && ti.textureType != TextureImporterType.NormalMap)
                {
                    ti.textureType = TextureImporterType.NormalMap;
                    ti.SaveAndReimport();
                }
            }
        }

        static TMP_FontAsset EnsureVietnameseFontAsset()
        {
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(k_FontSdfPath);
            if (existing != null) return existing;

            var ttf = AssetDatabase.LoadAssetAtPath<Font>(k_FontTtfPath);
            if (ttf == null) return null;

            var fa = TMP_FontAsset.CreateFontAsset(ttf);
            if (fa == null) return null;

            fa.name = "BeVietnamPro-SemiBold SDF";
            AssetDatabase.CreateAsset(fa, k_FontSdfPath);
            if (fa.material != null)
            {
                fa.material.name = fa.name + " Material";
                AssetDatabase.AddObjectToAsset(fa.material, fa);
            }
            if (fa.atlasTextures != null && fa.atlasTextures.Length > 0 && fa.atlasTextures[0] != null)
            {
                fa.atlasTextures[0].name = fa.name + " Atlas";
                AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
            }
            AssetDatabase.SaveAssets();
            return fa;
        }

        static void SetupLightingAndPostProcessing()
        {
            // Ánh trăng buổi tối xanh dịu
            var sunGo = new GameObject("MoonLight");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 0.44f;
            sun.color = new Color(0.55f, 0.70f, 1.0f);
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(34f, -40f, 0f);

            string nightHdr = k_ArtRoot + "/HDRI/sky_night_2k.hdr";
            var hdrTex = AssetDatabase.LoadAssetAtPath<Texture>(File.Exists(nightHdr) ? nightHdr : k_ArtRoot + "/HDRI/sky_partly_cloudy_2k.hdr");
            if (hdrTex != null)
            {
                var skyMat = new Material(Shader.Find("Skybox/Panoramic"));
                skyMat.SetTexture("_MainTex", hdrTex);
                skyMat.SetFloat("_Exposure", File.Exists(nightHdr) ? 1.45f : 0.35f);
                skyMat.SetFloat("_Mapping", 1f);
                AssetDatabase.CreateAsset(skyMat, k_MatRoot + "/Sky_HDRI.mat");
                RenderSettings.skybox = skyMat;
            }
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 0.65f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.03f, 0.045f, 0.095f);
            RenderSettings.fogDensity = 0.0026f;
            DynamicGI.UpdateEnvironment();

            var volGo = new GameObject("Global Volume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, k_MatRoot + "/MainVolumeProfile.asset");

            var tm = profile.Add<Tonemapping>(true);
            tm.mode.Override(TonemappingMode.ACES);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.85f);
            bloom.intensity.Override(0.92f);

            vol.sharedProfile = profile;
        }

        class MaterialBank
        {
            public Material asphalt, grass, concrete, curbRed, curbWhite, barrier, goldBanner, checkered;
            public Material carMainPaint, carRed, carBlue, carbon, chrome, glass, tire, interiorDark, brakeLight, headLight;
            public Material boostOrb, coneOrange, npcSuit, npcSkin;
            public Material redBrick, concreteWall, plasterWall, cityGlass, windowGlow, windowCool, lampGlow, neonCyan, neonMagenta, neonAmber;
            public Material foliage, foliageLime, foliageGold, foliagePink, trunk;
        }

        static MaterialBank CreateMaterials()
        {
            var b = new MaterialBank
            {
                asphalt = MakeLit("Mat_Asphalt", new Color(0.82f, 0.84f, 0.88f), 0.08f, 0.52f,
                    k_ArtRoot + "/Textures/asphalt_02_diff_2k.jpg",
                    k_ArtRoot + "/Textures/asphalt_02_nor_gl_2k.jpg", new Vector2(1f, 3f)),
                grass = MakeLit("Mat_Grass", new Color(0.65f, 0.78f, 0.65f), 0f, 0.15f,
                    k_ArtRoot + "/Textures/aerial_grass_rock_diff_1k.jpg",
                    k_ArtRoot + "/Textures/aerial_grass_rock_nor_gl_1k.jpg", new Vector2(60f, 60f)),
                concrete = MakeLit("Mat_Concrete", new Color(0.82f, 0.84f, 0.86f), 0f, 0.35f,
                    k_ArtRoot + "/Textures/concrete_floor_02_diff_1k.jpg",
                    k_ArtRoot + "/Textures/concrete_floor_02_nor_gl_1k.jpg", new Vector2(8f, 8f)),
                curbRed = MakeLit("Mat_CurbRed", new Color(0.85f, 0.12f, 0.12f), 0.05f, 0.4f),
                curbWhite = MakeLit("Mat_CurbWhite", new Color(0.94f, 0.94f, 0.94f), 0.05f, 0.4f),
                barrier = MakeLit("Mat_Barrier", new Color(0.55f, 0.58f, 0.62f), 0.15f, 0.4f),
                goldBanner = MakeLit("Mat_GoldBanner", new Color(0.96f, 0.75f, 0.12f), 0.3f, 0.7f),
                checkered = MakeCheckeredMaterial(),

                carMainPaint = MakeLit("Mat_CarPaint_Pearl", new Color(0.86f, 0.10f, 0.14f), 0.75f, 0.92f),
                carRed = MakeLit("Mat_CarRed", new Color(0.92f, 0.36f, 0.06f), 0.72f, 0.90f),
                carBlue = MakeLit("Mat_CarBlue", new Color(0.08f, 0.42f, 0.92f), 0.72f, 0.90f),
                carbon = MakeLit("Mat_Carbon", new Color(0.11f, 0.12f, 0.14f), 0.25f, 0.58f),
                chrome = MakeLit("Mat_Chrome", new Color(0.85f, 0.87f, 0.90f), 0.95f, 0.92f),
                glass = MakeTransparentGlass("Mat_Glass", new Color(0.14f, 0.22f, 0.28f, 0.24f)),
                tire = MakeLit("Mat_Tire", new Color(0.07f, 0.07f, 0.08f), 0f, 0.22f),
                interiorDark = MakeLit("Mat_InteriorDark", new Color(0.14f, 0.14f, 0.16f), 0.05f, 0.35f),
                brakeLight = MakeEmissive("Mat_BrakeLight", new Color(0.65f, 0.02f, 0.02f), new Color(1.4f, 0.04f, 0.04f)),
                headLight = MakeEmissive("Mat_HeadLight", Color.white, new Color(3.2f, 3.0f, 2.5f)),

                boostOrb = MakeEmissive("Mat_BoostOrb", new Color(0.1f, 0.9f, 1f), new Color(0.2f, 2.4f, 3.2f)),
                coneOrange = MakeLit("Mat_Cone", new Color(0.98f, 0.42f, 0.04f), 0f, 0.5f),
                npcSuit = MakeLit("Mat_NpcSuit", new Color(0.13f, 0.30f, 0.65f), 0.05f, 0.35f),
                npcSkin = MakeLit("Mat_NpcSkin", new Color(0.88f, 0.70f, 0.58f), 0f, 0.35f),

                redBrick = MakeLit("Mat_RedBrick", Color.white, 0f, 0.22f,
                    k_ArtRoot + "/Textures/red_brick_03_diff_1k.jpg",
                    k_ArtRoot + "/Textures/red_brick_03_nor_gl_1k.jpg", new Vector2(4f, 4f)),
                concreteWall = MakeLit("Mat_ConcreteWall", new Color(0.75f, 0.78f, 0.84f), 0.05f, 0.32f,
                    k_ArtRoot + "/Textures/concrete_wall_006_diff_1k.jpg",
                    k_ArtRoot + "/Textures/concrete_wall_006_nor_gl_1k.jpg", new Vector2(3f, 5f)),
                plasterWall = MakeLit("Mat_PlasterWall", new Color(0.86f, 0.83f, 0.78f), 0f, 0.25f,
                    k_ArtRoot + "/Textures/plaster_brick_01_diff_1k.jpg",
                    k_ArtRoot + "/Textures/plaster_brick_01_nor_gl_1k.jpg", new Vector2(3f, 4f)),
                cityGlass = MakeLit("Mat_CityGlass", new Color(0.14f, 0.28f, 0.42f), 0.88f, 0.94f),
                windowGlow = MakeEmissive("Mat_WindowGlow", new Color(1.0f, 0.86f, 0.52f), new Color(1.9f, 1.45f, 0.65f)),
                windowCool = MakeEmissive("Mat_WindowCool", new Color(0.65f, 0.88f, 1.0f), new Color(0.65f, 1.35f, 1.95f)),
                lampGlow = MakeEmissive("Mat_LampGlow", new Color(1.0f, 0.88f, 0.62f), new Color(3.6f, 2.5f, 1.05f)),
                neonCyan = MakeEmissive("Mat_NeonCyan", new Color(0.1f, 0.95f, 1f), new Color(0.2f, 2.5f, 3.2f)),
                neonMagenta = MakeEmissive("Mat_NeonMagenta", new Color(1f, 0.18f, 0.68f), new Color(2.8f, 0.25f, 1.6f)),
                neonAmber = MakeEmissive("Mat_NeonAmber", new Color(1f, 0.68f, 0.1f), new Color(2.8f, 1.5f, 0.15f)),
                foliage = MakeLit("Mat_FoliageGreen", new Color(0.14f, 0.52f, 0.20f), 0f, 0.2f),
                foliageLime = MakeLit("Mat_FoliageLime", new Color(0.36f, 0.68f, 0.22f), 0f, 0.2f),
                foliageGold = MakeLit("Mat_FoliageGold", new Color(0.92f, 0.62f, 0.14f), 0f, 0.22f),
                foliagePink = MakeLit("Mat_FoliagePink", new Color(0.94f, 0.48f, 0.64f), 0f, 0.22f),
                trunk = MakeLit("Mat_Trunk", new Color(0.30f, 0.20f, 0.12f), 0f, 0.15f)
            };
            return b;
        }

        static Material MakeCheckeredMaterial()
        {
            const int cols = 16;
            const int rows = 2;
            var tex = new Texture2D(cols, rows, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Repeat;
            for (int y = 0; y < rows; y++)
            {
                for (int x = 0; x < cols; x++)
                    tex.SetPixel(x, y, ((x + y) % 2 == 0) ? Color.white : new Color(0.05f, 0.05f, 0.06f));
            }
            tex.Apply();
            AssetDatabase.CreateAsset(tex, k_MatRoot + "/Tex_Checkered.asset");

            var mat = MakeLit("Mat_Checkered", Color.white, 0.05f, 0.45f);
            mat.SetTexture("_BaseMap", tex);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material MakeLit(string name, Color color, float metallic, float smoothness,
            string albedoPath = null, string normalPath = null, Vector2? tiling = null)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.name = name;
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            if (!string.IsNullOrEmpty(albedoPath))
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
                if (tex != null) mat.SetTexture("_BaseMap", tex);
            }
            if (!string.IsNullOrEmpty(normalPath))
            {
                var ntex = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                if (ntex != null)
                {
                    mat.SetTexture("_BumpMap", ntex);
                    mat.EnableKeyword("_NORMALMAP");
                }
            }
            if (tiling.HasValue) mat.mainTextureScale = tiling.Value;
            AssetDatabase.CreateAsset(mat, k_MatRoot + "/" + name + ".mat");
            return mat;
        }

        static Material MakeTransparentGlass(string name, Color col)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.name = name;
            mat.SetFloat("_Surface", 1f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            mat.SetColor("_BaseColor", col);
            mat.SetFloat("_Smoothness", 0.95f);
            AssetDatabase.CreateAsset(mat, k_MatRoot + "/" + name + ".mat");
            return mat;
        }

        static Material MakeEmissive(string name, Color baseCol, Color emission)
        {
            var mat = MakeLit(name, baseCol, 0.1f, 0.8f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Vector3[] GenerateTrackWaypoints()
        {
            // Mạch đường đua thành phố cỡ lớn (~1,050m chu vi, rộng 25m)
            Vector3[] ctrl =
            {
                new Vector3(0f, 0f, 0f),        // Start/Finish straight
                new Vector3(0f, 0f, 145f),      // Long front boulevard
                new Vector3(80f, 0f, 225f),     // Sweeping Turn 1
                new Vector3(210f, 0f, 210f),    // Turn 2
                new Vector3(260f, 0f, 105f),    // Back boulevard entry
                new Vector3(205f, 0f, 10f),     // Wide S-Chicane left
                new Vector3(265f, 0f, -95f),    // Wide S-Chicane right
                new Vector3(195f, 0f, -195f),   // Final sweeping hairpin
                new Vector3(45f, 0f, -185f),
                new Vector3(0f, 0f, -95f)
            };

            const int sub = 10;
            var list = new List<Vector3>(ctrl.Length * sub);
            for (int i = 0; i < ctrl.Length; i++)
            {
                Vector3 p0 = ctrl[(i - 1 + ctrl.Length) % ctrl.Length];
                Vector3 p1 = ctrl[i];
                Vector3 p2 = ctrl[(i + 1) % ctrl.Length];
                Vector3 p3 = ctrl[(i + 2) % ctrl.Length];
                for (int s = 0; s < sub; s++)
                {
                    float t = s / (float)sub;
                    list.Add(CatmullRom(p0, p1, p2, p3, t));
                }
            }
            return list.ToArray();
        }

        static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * ((2f * p1) +
                           (-p0 + p2) * t +
                           (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                           (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        static void BuildTerrainAndTrack(Transform parent, Vector3[] pts, MaterialBank mats, out Renderer[] startLights)
        {
            // Ground cỏ mở rộng 2600m x 2600m để mép bản đồ hòa vào đường chân trời mượt mà
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground_Grass";
            ground.transform.SetParent(parent);
            ground.transform.position = new Vector3(130f, -0.04f, 10f);
            ground.transform.localScale = new Vector3(260f, 1f, 260f);
            ground.GetComponent<Renderer>().sharedMaterial = mats.grass;

            // Dải đường nhựa liền mạch rộng 25m (halfW = 12.5m)
            float halfW = 12.5f;
            var mesh = new Mesh { name = "RaceTrackRoadMesh" };
            int n = pts.Length;
            var verts = new Vector3[(n + 1) * 2];
            var uvs = new Vector2[(n + 1) * 2];
            var tris = new int[n * 6];
            float distAccum = 0f;

            for (int i = 0; i <= n; i++)
            {
                int idx = i % n;
                Vector3 prev = pts[(idx - 1 + n) % n];
                Vector3 next = pts[(idx + 1) % n];
                Vector3 fwd = (next - prev).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

                if (i > 0) distAccum += Vector3.Distance(pts[(i - 1) % n], pts[idx]);

                verts[i * 2] = pts[idx] - right * halfW + Vector3.up * 0.02f;
                verts[i * 2 + 1] = pts[idx] + right * halfW + Vector3.up * 0.02f;
                uvs[i * 2] = new Vector2(0f, distAccum * 0.08f);
                uvs[i * 2 + 1] = new Vector2(1f, distAccum * 0.08f);
            }

            for (int i = 0; i < n; i++)
            {
                int b = i * 2;
                int t = i * 6;
                tris[t] = b;
                tris[t + 1] = b + 2;
                tris[t + 2] = b + 1;
                tris[t + 3] = b + 1;
                tris[t + 4] = b + 2;
                tris[t + 5] = b + 3;
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            AssetDatabase.CreateAsset(mesh, k_MatRoot + "/RaceTrackRoadMesh.asset");

            var roadGo = new GameObject("RaceTrack_Road");
            roadGo.transform.SetParent(parent);
            roadGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            roadGo.AddComponent<MeshRenderer>().sharedMaterial = mats.asphalt;
            roadGo.AddComponent<MeshCollider>().sharedMesh = mesh;

            // Rào chắn & lề đường hai bên
            var barriersRoot = new GameObject("TrackBarriers");
            barriersRoot.transform.SetParent(parent);
            for (int i = 0; i < n; i++)
            {
                Vector3 a = pts[i];
                Vector3 bPos = pts[(i + 1) % n];
                Vector3 seg = bPos - a;
                float len = seg.magnitude;
                Vector3 fwd = seg.normalized;
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up);
                Vector3 mid = (a + bPos) * 0.5f;

                // Bỏ rào bên trái đoạn pit straight & vạch xuất phát 8 xe
                if (!(i < 6 || i >= n - 6))
                    CreateBox(barriersRoot.transform, $"BarrierL_{i}", mid - right * (halfW + 1.2f) + Vector3.up * 0.5f,
                        new Vector3(0.45f, 1.0f, len + 0.3f), rot, mats.barrier, true);

                CreateBox(barriersRoot.transform, $"BarrierR_{i}", mid + right * (halfW + 1.2f) + Vector3.up * 0.5f,
                    new Vector3(0.45f, 1.0f, len + 0.3f), rot, mats.barrier, true);

                // Gờ lề đỏ trắng ở các khúc cua
                if (i % 2 == 0)
                {
                    var curbMat = (i / 2) % 2 == 0 ? mats.curbRed : mats.curbWhite;
                    CreateBox(barriersRoot.transform, $"CurbR_{i}", mid + right * (halfW + 0.35f) + Vector3.up * 0.04f,
                        new Vector3(0.75f, 0.08f, len * 0.95f), rot, curbMat, false);
                }

                // Vạch chia làn nét đứt giữa đường (tránh vạch xuất phát)
                if (i > 1 && i < n - 3 && i % 2 == 0)
                {
                    CreateBox(barriersRoot.transform, $"CenterDash_{i}", mid + Vector3.up * 0.03f,
                        new Vector3(0.32f, 0.015f, len * 0.52f), rot, mats.curbWhite, false);
                }

                // Biển báo mũi tên phát sáng (>>>) ở mép ngoài các khúc cua gắt
                Vector3 prevFwd = (a - pts[(i - 1 + n) % n]).normalized;
                float signedTurn = Vector3.SignedAngle(prevFwd, fwd, Vector3.up);
                if (Mathf.Abs(signedTurn) > 10.5f && i % 2 == 0)
                {
                    float outerSign = signedTurn > 0f ? -1f : 1f;
                    Vector3 signPos = mid + right * (outerSign * (halfW + 1.55f)) + Vector3.up * 1.45f;
                    Quaternion signRot = Quaternion.LookRotation(-prevFwd, Vector3.up);
                    var chev = new GameObject($"CornerChevron_{i}");
                    chev.transform.SetParent(barriersRoot.transform, false);
                    chev.transform.SetPositionAndRotation(signPos, signRot);
                    CreateBox(chev.transform, "Board", Vector3.zero, new Vector3(2.4f, 1.05f, 0.14f), Quaternion.identity, mats.barrier, false);
                    CreateBox(chev.transform, "PostL", new Vector3(-0.85f, -0.9f, 0f), new Vector3(0.14f, 1.4f, 0.14f), Quaternion.identity, mats.carbon, false);
                    CreateBox(chev.transform, "PostR", new Vector3(0.85f, -0.9f, 0f), new Vector3(0.14f, 1.4f, 0.14f), Quaternion.identity, mats.carbon, false);
                    float arrowDir = signedTurn > 0f ? 1f : -1f;
                    for (int c = -1; c <= 1; c++)
                    {
                        float cx = c * 0.65f;
                        CreateBox(chev.transform, $"ArrT_{c}", new Vector3(cx, 0.16f, -0.09f), new Vector3(0.42f, 0.12f, 0.04f), Quaternion.Euler(0f, 0f, -35f * arrowDir), mats.neonAmber, false);
                        CreateBox(chev.transform, $"ArrB_{c}", new Vector3(cx, -0.16f, -0.09f), new Vector3(0.42f, 0.12f, 0.04f), Quaternion.Euler(0f, 0f, 35f * arrowDir), mats.neonAmber, false);
                    }
                }
            }

            // Cổng xuất phát Start / Finish rộng 25m
            Vector3 startFwd = (pts[1] - pts[0]).normalized;
            Quaternion startRot = Quaternion.LookRotation(startFwd, Vector3.up);
            var gantry = new GameObject("StartFinishGantry");
            gantry.transform.SetParent(parent);
            gantry.transform.SetPositionAndRotation(pts[0], startRot);
            CreateBox(gantry.transform, "PillarL", new Vector3(-13.8f, 3.6f, 0f), new Vector3(0.7f, 7.2f, 0.7f), Quaternion.identity, mats.barrier, true);
            CreateBox(gantry.transform, "PillarR", new Vector3(13.8f, 3.6f, 0f), new Vector3(0.7f, 7.2f, 0.7f), Quaternion.identity, mats.barrier, true);
            CreateBox(gantry.transform, "CrossBar", new Vector3(0f, 6.9f, 0f), new Vector3(28.5f, 1.2f, 0.8f), Quaternion.identity, mats.checkered, false);
            CreateBox(gantry.transform, "NeonStrip", new Vector3(0f, 6.2f, 0f), new Vector3(27.8f, 0.20f, 0.95f), Quaternion.identity, mats.neonCyan, false);
            CreateBox(gantry.transform, "StartLine", new Vector3(0f, 0.035f, 0f), new Vector3(25.0f, 0.025f, 2.2f), Quaternion.identity, mats.checkered, false);

            // Dải đèn xuất phát F1 (3 cặp đèn đỏ -> xanh hướng về 8 xe đang chờ)
            var startLightBaseMat = MakeEmissive("Mat_StartLight", new Color(0.08f, 0.03f, 0.03f), new Color(0.05f, 0.02f, 0.02f));
            startLights = new Renderer[6];
            for (int pIdx = 0; pIdx < 3; pIdx++)
            {
                float px = (pIdx - 1) * 2.4f;
                var pod = CreateBox(gantry.transform, $"StartLightPod_{pIdx}", new Vector3(px, 5.75f, -0.45f), new Vector3(0.72f, 1.05f, 0.34f), Quaternion.identity, mats.carbon, false);
                for (int row = 0; row < 2; row++)
                {
                    var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    orb.name = $"StartLight_{pIdx}_{row}";
                    Object.DestroyImmediate(orb.GetComponent<Collider>());
                    orb.transform.SetParent(pod.transform, false);
                    orb.transform.localPosition = new Vector3(0f, row == 0 ? 0.22f : -0.22f, -0.52f);
                    orb.transform.localScale = new Vector3(0.45f, 0.31f, 0.35f);
                    var r = orb.GetComponent<Renderer>();
                    r.sharedMaterial = startLightBaseMat;
                    startLights[pIdx * 2 + row] = r;
                }
            }

            var gantryLight = new GameObject("GantryLight").AddComponent<Light>();
            gantryLight.transform.SetParent(gantry.transform, false);
            gantryLight.transform.localPosition = new Vector3(0f, 5.6f, 0f);
            gantryLight.type = LightType.Point;
            gantryLight.color = new Color(1.0f, 0.88f, 0.65f);
            gantryLight.range = 32f;
            gantryLight.intensity = 26f;
        }

        static void BuildPitGarage(Transform parent, MaterialBank mats, TMP_FontAsset font)
        {
            var pit = new GameObject("PitGarage");
            pit.transform.SetParent(parent);

            // Sân bê tông pit lane sát mép trái đoạn xuất phát (x = -12.5m trở ra ngoài)
            CreateBox(pit.transform, "PitPad", new Vector3(-21.5f, 0.01f, -12f), new Vector3(18f, 0.08f, 44f), Quaternion.identity, mats.concrete, true);
            CreateBox(pit.transform, "GarageBackWall", new Vector3(-29.8f, 2.3f, -12f), new Vector3(0.5f, 4.6f, 28f), Quaternion.identity, mats.barrier, true);
            CreateBox(pit.transform, "GarageRoof", new Vector3(-24.8f, 4.65f, -12f), new Vector3(10.8f, 0.35f, 28.5f), Quaternion.identity, mats.carbon, true);
            CreateBox(pit.transform, "GarageNeon", new Vector3(-19.5f, 4.45f, -12f), new Vector3(0.18f, 0.18f, 27.5f), Quaternion.identity, mats.neonAmber, false);
            CreateBox(pit.transform, "PillarFront1", new Vector3(-19.8f, 2.3f, -25.5f), new Vector3(0.45f, 4.6f, 0.45f), Quaternion.identity, mats.curbRed, true);
            CreateBox(pit.transform, "PillarFront2", new Vector3(-19.8f, 2.3f, 1.5f), new Vector3(0.45f, 4.6f, 0.45f), Quaternion.identity, mats.curbRed, true);

            for (int lz = -20; lz <= -4; lz += 16)
            {
                var pLight = new GameObject($"GarageLight_{lz}").AddComponent<Light>();
                pLight.transform.SetParent(pit.transform, false);
                pLight.transform.localPosition = new Vector3(-23.5f, 4.1f, lz);
                pLight.type = LightType.Point;
                pLight.color = new Color(1.0f, 0.85f, 0.62f);
                pLight.range = 24f;
                pLight.intensity = 20f;
            }

            // Bảng hướng dẫn thế giới thực tế ngay trong garage
            var signGo = new GameObject("GarageBoard");
            signGo.transform.SetParent(pit.transform);
            signGo.transform.SetPositionAndRotation(new Vector3(-18.8f, 2.4f, -16f), Quaternion.Euler(0f, 50f, 0f));

            var canvas = signGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = signGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(4.2f, 2.2f);
            rt.localScale = Vector3.one * 0.65f;

            var bg = new GameObject("Bg");
            bg.transform.SetParent(signGo.transform, false);
            var bgrt = bg.AddComponent<RectTransform>();
            bgrt.anchorMin = Vector2.zero; bgrt.anchorMax = Vector2.one;
            bgrt.offsetMin = Vector2.zero; bgrt.offsetMax = Vector2.zero;
            bg.AddComponent<Image>().color = new Color(0.06f, 0.08f, 0.12f, 0.88f);

            var txtGo = new GameObject("Info");
            txtGo.transform.SetParent(bg.transform, false);
            var trt = txtGo.AddComponent<RectTransform>();
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(0.2f, 0.15f); trt.offsetMax = new Vector2(-0.2f, -0.15f);
            var txt = txtGo.AddComponent<TextMeshProUGUI>();
            if (font != null) txt.font = font;
            txt.fontSize = 0.24f;
            txt.alignment = TextAlignmentOptions.Center;
            txt.color = Color.white;
            txt.text = "<color=#FFD54F><b>VR STREET RACER — CITY</b></color>\n1. WASD đi bộ (Góc nhìn thứ 3)\n2. Bấm O / Click cửa để mở cửa xe\n3. Bấm F / Click ghế để vào lái (Góc nhìn thứ 1)\n4. Chạy 3 vòng quanh thành phố!";
        }

        static void BuildCityDistrict(Transform parent, Vector3[] roadLoop, MaterialBank mats)
        {
            var city = new GameObject("CityDistrict");
            city.transform.SetParent(parent);

            // Tải sẵn các model nhà cửa & cây xanh 3D (Kenney City Kit GLB)
            string[] houseGlbs =
            {
                k_CityModelsDir + "/building-small-a.glb",
                k_CityModelsDir + "/building-small-b.glb",
                k_CityModelsDir + "/building-small-c.glb",
                k_CityModelsDir + "/building-small-d.glb",
                k_CityModelsDir + "/building-garage.glb"
            };
            string[] parkGlbs =
            {
                k_CityModelsDir + "/grass-trees.glb",
                k_CityModelsDir + "/grass-trees-tall.glb",
                k_CityModelsDir + "/pavement-fountain.glb"
            };

            var loadedHouses = LoadValidGlbs(houseGlbs);
            var loadedParks = LoadValidGlbs(parkGlbs);

            // 1. Đèn đường chiếu sáng thực tế dọc hai bên đường đua + cây xanh/cây hoa nhiều màu
            var lampsRoot = new GameObject("StreetLights");
            lampsRoot.transform.SetParent(city.transform);
            var treesRoot = new GameObject("ColorfulTrees");
            treesRoot.transform.SetParent(city.transform);
            Material[] treeMats = { mats.foliage, mats.foliageLime, mats.foliageGold, mats.foliagePink };

            for (int i = 0; i < roadLoop.Length; i += 4)
            {
                Vector3 fwd = (roadLoop[(i + 1) % roadLoop.Length] - roadLoop[i]).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                Vector3 pos = roadLoop[i] + right * 14.2f;
                Quaternion rot = Quaternion.LookRotation(-right, Vector3.up);

                var pole = new GameObject($"StreetLamp_{i}");
                pole.transform.SetParent(lampsRoot.transform);
                pole.transform.SetPositionAndRotation(pos, rot);
                CreateBox(pole.transform, "Pole", new Vector3(0f, 3.2f, 0f), new Vector3(0.18f, 6.4f, 0.18f), Quaternion.identity, mats.carbon, true);
                CreateBox(pole.transform, "Arm", new Vector3(0f, 6.3f, 0.9f), new Vector3(0.14f, 0.14f, 1.9f), Quaternion.identity, mats.carbon, false);
                CreateBox(pole.transform, "Bulb", new Vector3(0f, 6.18f, 1.65f), new Vector3(0.42f, 0.10f, 0.62f), Quaternion.identity, mats.lampGlow, false);

                // Ánh đèn đường vàng ấm rọi xuống mặt đường buổi tối
                if (i % 8 == 0)
                {
                    var lampLight = new GameObject("LampLight").AddComponent<Light>();
                    lampLight.transform.SetParent(pole.transform, false);
                    lampLight.transform.localPosition = new Vector3(0f, 5.7f, 1.65f);
                    lampLight.type = LightType.Point;
                    lampLight.color = new Color(1.0f, 0.78f, 0.44f);
                    lampLight.range = 32f;
                    lampLight.intensity = 26f;
                }

                // Trồng cây cối nhiều màu dọc vỉa hè hai bên (tránh chắn trước Pit Garage)
                Material foliageMat = treeMats[(i / 4) % treeMats.Length];
                SpawnColorfulTree(treesRoot.transform, $"RoadTreeR_{i}", roadLoop[i] + right * 16.4f, foliageMat, mats.trunk, 1.15f + (i % 4) * 0.15f);
                if (i >= 8 && i < roadLoop.Length - 8)
                    SpawnColorfulTree(treesRoot.transform, $"RoadTreeL_{i}", roadLoop[i] - right * 16.4f, treeMats[((i / 4) + 2) % treeMats.Length], mats.trunk, 1.15f + (i % 3) * 0.15f);
            }

            // 2. Lưới quy hoạch thành phố rộng lớn quanh đường đua
            var buildingsRoot = new GameObject("CityBuildings");
            buildingsRoot.transform.SetParent(city.transform);

            var rng = new System.Random(2026);
            int idx = 0;

            for (float gx = -90f; gx <= 345f; gx += 26f)
            {
                for (float gz = -265f; gz <= 295f; gz += 26f)
                {
                    Vector3 plot = new Vector3(gx + (float)(rng.NextDouble() * 3.5 - 1.75), 0f, gz + (float)(rng.NextDouble() * 3.5 - 1.75));

                    // Không đặt đè lên đường đua hoặc khu vực Pit Garage
                    if (!IsClearOfTrackAndPit(plot, roadLoop, 25.5f)) continue;

                    // Hướng mặt tiền về phía tâm hoặc đường gần nhất
                    Vector3 nearestRoad = FindNearestPoint(plot, roadLoop);
                    Vector3 faceDir = (nearestRoad - plot);
                    faceDir.y = 0f;
                    Quaternion rot = faceDir.sqrMagnitude > 0.1f
                        ? Quaternion.LookRotation(faceDir.normalized, Vector3.up)
                        : Quaternion.identity;

                    int roll = rng.Next(100);
                    if (roll < 42 && loadedHouses.Count > 0)
                    {
                        // Đặt model nhà 3D GLB (Kenney City Kit) phóng đại đúng tỷ lệ nhà phố 12-24m
                        var prefab = loadedHouses[idx % loadedHouses.Count];
                        SpawnCityGlbBlock(buildingsRoot.transform, $"CityHouseGLB_{idx}", prefab, plot, rot, 14.5f, mats.concrete);
                    }
                    else if (roll < 58 && loadedParks.Count > 0)
                    {
                        // Công viên cây xanh / Đài phun nước giữa phố
                        var prefab = loadedParks[idx % loadedParks.Count];
                        SpawnCityGlbBlock(buildingsRoot.transform, $"CityParkGLB_{idx}", prefab, plot, rot, 14.5f, null, addCollider: false);
                    }
                    else
                    {
                        // Tòa nhà cao tầng / Chung cư / Tháp kính PBR thực tế
                        bool skyscraper = roll >= 78;
                        BuildRealisticCityTower(buildingsRoot.transform, $"CityTower_{idx}", plot, rot, skyscraper, rng, mats);
                    }
                    idx++;
                }
            }
        }

        static List<GameObject> LoadValidGlbs(string[] paths)
        {
            var list = new List<GameObject>();
            foreach (var p in paths)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (go != null) list.Add(go);
            }
            return list;
        }

        static void SpawnCityGlbBlock(Transform parent, string name, GameObject prefab, Vector3 pos, Quaternion rot,
            float scale, Material sidewalkBaseMat, bool addCollider = true)
        {
            if (sidewalkBaseMat != null)
                CreateBox(parent, name + "_Pad", pos + new Vector3(0f, 0.04f, 0f), new Vector3(scale + 2.2f, 0.08f, scale + 2.2f), rot, sidewalkBaseMat, false);

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (inst == null) inst = Object.Instantiate(prefab, parent);
            inst.name = name;
            inst.transform.SetPositionAndRotation(pos, rot);
            inst.transform.localScale = Vector3.one * scale;
            inst.isStatic = true;

            if (addCollider)
            {
                Bounds b = GetAccurateBoundsInSpace(inst.transform, inst.transform);
                var col = inst.AddComponent<BoxCollider>();
                col.center = b.center;
                col.size = new Vector3(Mathf.Max(0.4f, b.size.x * 0.9f), Mathf.Max(0.4f, b.size.y), Mathf.Max(0.4f, b.size.z * 0.9f));
            }
        }

        static void BuildRealisticCityTower(Transform parent, string name, Vector3 pos, Quaternion rot,
            bool skyscraper, System.Random rng, MaterialBank mats)
        {
            var tower = new GameObject(name);
            tower.transform.SetPositionAndRotation(pos, rot);
            tower.isStatic = true;

            float width = skyscraper ? rng.Next(13, 18) : rng.Next(11, 16);
            float depth = skyscraper ? rng.Next(13, 18) : rng.Next(10, 15);
            int floors = skyscraper ? rng.Next(7, 13) : rng.Next(3, 6);
            float floorH = 3.4f;
            float totalH = floors * floorH;

            Material facadeMat = skyscraper
                ? (rng.Next(2) == 0 ? mats.concreteWall : mats.cityGlass)
                : (rng.Next(2) == 0 ? mats.redBrick : mats.plasterWall);

            // Vỉa hè bê tông dưới chân tòa nhà
            CreateBox(tower.transform, "Sidewalk", new Vector3(0f, 0.06f, 0f), new Vector3(width + 3.2f, 0.12f, depth + 3.2f), Quaternion.identity, mats.concrete, true);

            // Khối thân tòa nhà chính có BoxCollider
            CreateBox(tower.transform, "Core", new Vector3(0f, totalH * 0.5f, 0f), new Vector3(width, totalH, depth), Quaternion.identity, facadeMat, true);

            // Các dải cửa sổ sáng/kính đa sắc + biển neon trên mái
            Material[] neonPool = { mats.neonCyan, mats.neonMagenta, mats.neonAmber };
            Material warmOrCool = rng.Next(2) == 0 ? mats.windowGlow : mats.windowCool;
            for (int f = 0; f < floors; f++)
            {
                float y = 1.8f + f * floorH;
                Material bandMat = f == 0 ? mats.cityGlass : (f % 3 == 0 ? mats.cityGlass : warmOrCool);
                CreateBox(tower.transform, $"WinBand_{f}", new Vector3(0f, y, 0f),
                    new Vector3(width + 0.16f, 1.35f, depth + 0.16f), Quaternion.identity, bandMat, false);
            }

            // Viền mái + Dải đèn neon + Khối kỹ thuật sân thượng
            CreateBox(tower.transform, "RoofRim", new Vector3(0f, totalH + 0.25f, 0f), new Vector3(width + 0.6f, 0.5f, depth + 0.6f), Quaternion.identity, mats.carbon, false);
            CreateBox(tower.transform, "RoofNeon", new Vector3(0f, totalH + 0.55f, 0f), new Vector3(width + 0.65f, 0.18f, depth + 0.65f), Quaternion.identity, neonPool[rng.Next(neonPool.Length)], false);
            if (skyscraper)
            {
                CreateBox(tower.transform, "Penthouse", new Vector3(0f, totalH + 1.8f, 0f), new Vector3(width * 0.45f, 2.8f, depth * 0.45f), Quaternion.identity, mats.concreteWall, false);
                CreateBox(tower.transform, "Spire", new Vector3(0f, totalH + 5.0f, 0f), new Vector3(0.35f, 5.2f, 0.35f), Quaternion.identity, mats.chrome, false);
                CreateBox(tower.transform, "Beacon", new Vector3(0f, totalH + 7.7f, 0f), new Vector3(0.5f, 0.5f, 0.5f), Quaternion.identity, mats.neonMagenta, false);
            }
        }

        static void SpawnColorfulTree(Transform parent, string name, Vector3 pos, Material foliageMat, Material trunkMat, float scale)
        {
            var tree = new GameObject(name);
            tree.transform.SetParent(parent, false);
            tree.transform.position = pos;
            tree.transform.localScale = Vector3.one * scale;
            tree.isStatic = true;

            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Trunk";
            trunk.transform.SetParent(tree.transform, false);
            trunk.transform.localPosition = new Vector3(0f, 1.3f, 0f);
            trunk.transform.localScale = new Vector3(0.36f, 1.3f, 0.36f);
            trunk.GetComponent<Renderer>().sharedMaterial = trunkMat;

            Vector3[] crownOffsets =
            {
                new Vector3(0f, 3.1f, 0f),
                new Vector3(0.55f, 2.75f, 0.35f),
                new Vector3(-0.55f, 2.85f, -0.25f),
                new Vector3(0.1f, 3.95f, -0.15f)
            };
            float[] crownScales = { 1.9f, 1.35f, 1.35f, 1.4f };
            for (int c = 0; c < crownOffsets.Length; c++)
            {
                var crown = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                crown.name = $"Crown_{c}";
                Object.DestroyImmediate(crown.GetComponent<Collider>());
                crown.transform.SetParent(tree.transform, false);
                crown.transform.localPosition = crownOffsets[c];
                crown.transform.localScale = new Vector3(crownScales[c], crownScales[c] * 0.85f, crownScales[c]);
                crown.GetComponent<Renderer>().sharedMaterial = foliageMat;
            }
        }

        static bool IsClearOfTrackAndPit(Vector3 p, Vector3[] pts, float minTrackDist)
        {
            // Giữ trống khu vực Pit Garage & đường xuất phát rộng
            if (p.x >= -44f && p.x <= 18f && p.z >= -36f && p.z <= 20f) return false;
            float minSq = minTrackDist * minTrackDist;
            for (int i = 0; i < pts.Length; i++)
            {
                Vector3 d = p - pts[i];
                d.y = 0f;
                if (d.sqrMagnitude < minSq) return false;
            }
            return true;
        }

        static Vector3 FindNearestPoint(Vector3 p, Vector3[] pts)
        {
            Vector3 best = pts[0];
            float bestSq = float.MaxValue;
            for (int i = 0; i < pts.Length; i++)
            {
                float sq = (p - pts[i]).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = pts[i]; }
            }
            return best;
        }

        static void BuildCheckpoints(Transform parent, Vector3[] pts, LapManager lapMgr, MaterialBank mats)
        {
            int count = 6;
            var cps = new Checkpoint[count];
            for (int i = 0; i < count; i++)
            {
                int idx = Mathf.RoundToInt(i * (pts.Length / (float)count)) % pts.Length;
                Vector3 fwd = (pts[(idx + 1) % pts.Length] - pts[idx]).normalized;

                var go = new GameObject($"Checkpoint_{i}");
                go.transform.SetParent(parent);
                go.transform.SetPositionAndRotation(pts[idx] + Vector3.up * 2.5f, Quaternion.LookRotation(fwd, Vector3.up));

                var box = go.AddComponent<BoxCollider>();
                box.size = new Vector3(26f, 6f, 3.5f);
                box.isTrigger = true;

                var cp = go.AddComponent<Checkpoint>();
                cp.index = i;
                cp.lapManager = lapMgr;
                cps[i] = cp;

                // Cột mốc nhẹ hai bên checkpoint (index > 0)
                if (i > 0)
                {
                    CreateBox(go.transform, "MarkerL", new Vector3(-13.2f, -1.2f, 0f), new Vector3(0.42f, 2.8f, 0.42f), Quaternion.identity, mats.boostOrb, false);
                    CreateBox(go.transform, "MarkerR", new Vector3(13.2f, -1.2f, 0f), new Vector3(0.42f, 2.8f, 0.42f), Quaternion.identity, mats.boostOrb, false);
                }
            }
            lapMgr.checkpoints = cps;
            lapMgr.minimapTrackPoints = pts;
        }

        static void BuildPickupsAndObstacles(Transform parent, Vector3[] pts, MaterialBank mats)
        {
            var itemsRoot = new GameObject("PickupsAndObstacles");
            itemsRoot.transform.SetParent(parent);

            // Các đoạn đường tăng tốc (Boost Pad rộng rãi trên mặt đường ở các đoạn thẳng)
            int[] boostIndices = { 8, 30, 56, 80 };
            foreach (int i in boostIndices)
            {
                int idx = i % pts.Length;
                int nextIdx = (idx + 1) % pts.Length;
                Vector3 fwd = (pts[nextIdx] - pts[idx]).normalized;
                Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up);

                var pad = new GameObject($"BoostPad_{idx}");
                pad.transform.SetParent(itemsRoot.transform);
                pad.transform.SetPositionAndRotation(pts[idx] + Vector3.up * 0.035f, rot);

                var trig = pad.AddComponent<BoxCollider>();
                trig.size = new Vector3(7.4f, 1.8f, 11.5f);
                trig.center = new Vector3(0f, 0.8f, 0f);
                trig.isTrigger = true;
                pad.AddComponent<BoostPad>();

                var padLight = new GameObject("PadGlow").AddComponent<Light>();
                padLight.transform.SetParent(pad.transform, false);
                padLight.transform.localPosition = new Vector3(0f, 0.8f, 0f);
                padLight.type = LightType.Point;
                padLight.color = new Color(0.15f, 0.88f, 1.0f);
                padLight.range = 15f;
                padLight.intensity = 7f;

                // Khung viền & 3 vạch sáng Boost trên mặt đường
                CreateBox(pad.transform, "StripBase", Vector3.zero, new Vector3(7.2f, 0.03f, 11.2f), Quaternion.identity, mats.carbon, false);
                for (int s = -1; s <= 1; s++)
                {
                    CreateBox(pad.transform, $"ChevronL_{s}", new Vector3(-1.45f, 0.025f, s * 3.1f),
                        new Vector3(3.2f, 0.02f, 0.75f), Quaternion.Euler(0f, 24f, 0f), mats.boostOrb, false);
                    CreateBox(pad.transform, $"ChevronR_{s}", new Vector3(1.45f, 0.025f, s * 3.1f),
                        new Vector3(3.2f, 0.02f, 0.75f), Quaternion.Euler(0f, -24f, 0f), mats.boostOrb, false);
                }
            }

            // Cọc tiêu vật lý ven lề để tương tác va chạm + rung tay cầm
            int[] coneIndices = { 16, 36, 50, 70, 88 };
            foreach (int i in coneIndices)
            {
                int idx = i % pts.Length;
                Vector3 fwd = (pts[(idx + 1) % pts.Length] - pts[idx]).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

                for (int k = -1; k <= 1; k += 2)
                {
                    var cone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    cone.name = $"Cone_{idx}_{k}";
                    cone.transform.SetParent(itemsRoot.transform);
                    cone.transform.position = pts[idx] + right * (k * 9.8f) + Vector3.up * 0.45f;
                    cone.transform.localScale = new Vector3(0.45f, 0.45f, 0.45f);
                    cone.GetComponent<Renderer>().sharedMaterial = mats.coneOrange;
                    var rb = cone.AddComponent<Rigidbody>();
                    rb.mass = 6f;
                    cone.AddComponent<TrackObstacle>();
                }
            }
        }

        static GameObject BuildPlayerCar(Vector3 pos, Quaternion rot, MaterialBank mats, LapManager lapMgr, TMP_FontAsset font)
        {
            var root = new GameObject("PlayerCar");
            root.transform.SetPositionAndRotation(pos, rot);

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 1380f;

            var cc = root.AddComponent<CarController>();
            root.AddComponent<EngineAudio>();
            var entry = root.AddComponent<VehicleEntryExit>();
            entry.carController = cc;
            var vInput = root.AddComponent<VehicleInput>();
            vInput.carController = cc;
            vInput.entryExit = entry;
            vInput.xriInputActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(k_XriInputActionsPath);

            // Kiểm tra xem CarConcept.glb đã được glTFast import thành Prefab/GameObject chưa
            var glbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(k_CarConceptPath);
            if (glbPrefab != null)
            {
                WireCarConceptGlb(root, glbPrefab, cc, entry, vInput, mats, lapMgr, font);
                return root;
            }

            // Fallback: Xe thể thao nhiều chi tiết có nội thất, cửa mở, vô-lăng, taplo
            BuildDetailedSportsCoupe(root, cc, entry, vInput, mats, lapMgr, font);
            return root;
        }

        static void WireCarConceptGlb(GameObject root, GameObject glbPrefab, CarController cc,
            VehicleEntryExit entry, VehicleInput vInput, MaterialBank mats, LapManager lapMgr, TMP_FontAsset font)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(glbPrefab, root.transform);
            if (model == null) model = Object.Instantiate(glbPrefab, root.transform);
            model.name = "CarConceptModel";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;

            Transform wFL = FindChildRecursive(model.transform, "WheelFrontL");
            Transform wFR = FindChildRecursive(model.transform, "WheelFrontR");
            Transform wRL = FindChildRecursive(model.transform, "WheelRearL");
            Transform wRR = FindChildRecursive(model.transform, "WheelRearR");
            Transform roof = FindChildRecursive(model.transform, "BodyRoofPanel") ?? FindChildRecursive(model.transform, "BodyWindshield");

            // Căn chỉnh tự động theo vị trí thực của 4 bánh xe & nóc xe để xe LUÔN nằm ngang, mũi hướng +Z, nóc hướng +Y
            if (wFL != null && wFR != null && wRL != null && wRR != null)
            {
                Vector3 cFL = GetAccurateBoundsInSpace(wFL, root.transform).center;
                Vector3 cFR = GetAccurateBoundsInSpace(wFR, root.transform).center;
                Vector3 cRL = GetAccurateBoundsInSpace(wRL, root.transform).center;
                Vector3 cRR = GetAccurateBoundsInSpace(wRR, root.transform).center;

                Vector3 frontMid = (cFL + cFR) * 0.5f;
                Vector3 rearMid = (cRL + cRR) * 0.5f;
                Vector3 fwdDir = (frontMid - rearMid).normalized;
                Vector3 rightDir = (cFR - cFL).normalized;
                Vector3 upDir = Vector3.Cross(fwdDir, rightDir).normalized;

                if (roof != null)
                {
                    Vector3 roofC = GetAccurateBoundsInSpace(roof, root.transform).center;
                    if (Vector3.Dot(upDir, roofC - (frontMid + rearMid) * 0.5f) < 0f)
                        upDir = -upDir;
                }

                if (fwdDir.sqrMagnitude > 0.01f && upDir.sqrMagnitude > 0.01f)
                {
                    Quaternion curBasis = Quaternion.LookRotation(fwdDir, upDir);
                    model.transform.localRotation = Quaternion.Inverse(curBasis);
                }
            }

            // Đặt đáy bánh xe chạm đất y=0 và căn giữa X/Z
            Bounds modelBounds = GetAccurateBoundsInSpace(model.transform, root.transform);
            model.transform.localPosition -= new Vector3(modelBounds.center.x, modelBounds.min.y, modelBounds.center.z);
            modelBounds = GetAccurateBoundsInSpace(model.transform, root.transform);

            // Làm trong suốt kính chắn gió & cửa sổ của CarConcept để góc nhìn thứ 1 bên trong nhìn rõ đường
            string[] windowNames =
            {
                "BodyWindshield", "BodyDoorLWindow", "BodyDoorRWindow",
                "BodyRearwindow", "BodyWindowsRearSides"
            };
            foreach (var wName in windowNames)
            {
                var wNode = FindChildRecursive(model.transform, wName);
                if (wNode == null) continue;
                foreach (var r in wNode.GetComponentsInChildren<Renderer>(true))
                {
                    r.sharedMaterial = mats.glass;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
            }

            // Collider thân xe gọn gàng phía trên gầm (không quệt đất hay đè WheelCollider)
            var bodyColGo = new GameObject("BodyCollider");
            bodyColGo.transform.SetParent(root.transform, false);
            var bodyBox = bodyColGo.AddComponent<BoxCollider>();
            bodyBox.center = new Vector3(0f, 0.78f, modelBounds.center.z);
            bodyBox.size = new Vector3(
                Mathf.Clamp(modelBounds.size.x * 0.80f, 1.55f, 1.85f),
                0.70f,
                Mathf.Clamp(modelBounds.size.z * 0.88f, 3.4f, 4.1f));

            // Ghép từng bánh xe theo đúng góc phần tư thực tế (X < 0 = Trái, Z > 0 = Trước)
            // Bọc mỗi bánh trong WheelPivot có rotation = identity để CarController không làm xoắn bánh!
            Transform[] wheelNodes = { wFL, wFR, wRL, wRR };
            foreach (var wn in wheelNodes)
            {
                if (wn == null) continue;
                Bounds wb = GetAccurateBoundsInSpace(wn, root.transform);
                bool isLeft = wb.center.x < 0f;
                bool isFront = wb.center.z >= 0f;
                float radius = Mathf.Clamp(Mathf.Min(wb.extents.y, wb.extents.z), 0.33f, 0.40f);
                string tag = (isFront ? "F" : "R") + (isLeft ? "L" : "R");

                var wheelPivot = new GameObject("WheelPivot_" + tag).transform;
                wheelPivot.SetParent(root.transform, false);
                wheelPivot.localPosition = wb.center;
                wheelPivot.localRotation = Quaternion.identity;
                wn.SetParent(wheelPivot, true);

                var wc = CreateWheelCollider(root.transform, "WC_" + tag, wb.center - Vector3.up * 0.02f, radius);
                if (isFront && isLeft) { cc.frontLeftMesh = wheelPivot; cc.frontLeftCollider = wc; }
                else if (isFront && !isLeft) { cc.frontRightMesh = wheelPivot; cc.frontRightCollider = wc; }
                else if (!isFront && isLeft) { cc.rearLeftMesh = wheelPivot; cc.rearLeftCollider = wc; }
                else { cc.rearRightMesh = wheelPivot; cc.rearRightCollider = wc; }
            }

            if (cc.frontLeftCollider == null) cc.frontLeftCollider = CreateWheelCollider(root.transform, "WC_FL", new Vector3(-0.88f, 0.36f, 1.4f), 0.36f);
            if (cc.frontRightCollider == null) cc.frontRightCollider = CreateWheelCollider(root.transform, "WC_FR", new Vector3(0.88f, 0.36f, 1.4f), 0.36f);
            if (cc.rearLeftCollider == null) cc.rearLeftCollider = CreateWheelCollider(root.transform, "WC_RL", new Vector3(-0.88f, 0.36f, -1.35f), 0.36f);
            if (cc.rearRightCollider == null) cc.rearRightCollider = CreateWheelCollider(root.transform, "WC_RR", new Vector3(0.88f, 0.36f, -1.35f), 0.36f);

            // Vô-lăng VR: ưu tiên InteriorSteeringCylinder
            Transform steerNode = FindChildRecursive(model.transform, "InteriorSteeringCylinder");
            Vector3 steerCenterLocal = new Vector3(-0.38f, 0.84f, 0.32f);
            if (steerNode != null)
            {
                steerCenterLocal = GetAccurateBoundsInSpace(steerNode, root.transform).center;
                var col = steerNode.gameObject.AddComponent<SphereCollider>();
                col.radius = 0.22f;
                col.isTrigger = true;
                steerNode.gameObject.AddComponent<XRGrabInteractable>();
                var sRb = steerNode.GetComponent<Rigidbody>() ?? steerNode.gameObject.AddComponent<Rigidbody>();
                sRb.isKinematic = true;
                sRb.useGravity = false;
                var sw = steerNode.gameObject.AddComponent<VRSteeringWheel>();
                // Trục cột lái của CarConcept là local Y; chọn chiều hướng ra trước (+Z xe) để rẽ phải xoay cùng chiều kim đồng hồ
                float dotFwd = Vector3.Dot(steerNode.TransformDirection(Vector3.up), root.transform.forward);
                sw.localAxis = dotFwd >= 0f ? Vector3.up : Vector3.down;

                // Tạo 2 điểm nắm tay trên vành vô-lăng để tay nhân vật bám & xoay theo vô-lăng
                Transform steerRim = FindChildRecursive(steerNode, "InteriorSteeringWheel01") ?? steerNode;
                Bounds rimB = GetAccurateBoundsInSpace(steerRim, root.transform);
                var leftGrip = new GameObject("LeftHandGrip").transform;
                leftGrip.SetParent(steerNode, false);
                leftGrip.position = root.transform.TransformPoint(rimB.center + new Vector3(-0.145f, 0.01f, -0.02f));
                var rightGrip = new GameObject("RightHandGrip").transform;
                rightGrip.SetParent(steerNode, false);
                rightGrip.position = root.transform.TransformPoint(rimB.center + new Vector3(0.145f, 0.01f, -0.02f));
                sw.leftHandGrip = leftGrip;
                sw.rightHandGrip = rightGrip;

                vInput.steeringWheel = sw;
                entry.steeringWheel = sw;
            }

            // Cửa tài xế bên trái (chọn cửa có X < 0 theo không gian xe)
            Transform doorL = FindChildRecursive(model.transform, "BodyDoorLColor1");
            Transform doorR = FindChildRecursive(model.transform, "BodyDoorRColor1");
            Transform driverDoor = doorL;
            if (doorL != null && doorR != null)
            {
                float lx = GetAccurateBoundsInSpace(doorL, root.transform).center.x;
                float rx = GetAccurateBoundsInSpace(doorR, root.transform).center.x;
                driverDoor = lx < rx ? doorL : doorR;
            }
            if (driverDoor != null)
            {
                var dCol = driverDoor.gameObject.AddComponent<BoxCollider>();
                dCol.size = new Vector3(0.28f, 0.75f, 1.35f);
                dCol.isTrigger = true;
                driverDoor.gameObject.AddComponent<XRGrabInteractable>();
                var dRb = driverDoor.GetComponent<Rigidbody>() ?? driverDoor.gameObject.AddComponent<Rigidbody>();
                dRb.isKinematic = true;
                dRb.useGravity = false;

                var door = driverDoor.gameObject.AddComponent<CarDoor>();
                door.hingeAxis = driverDoor.InverseTransformDirection(root.transform.up).normalized;

                // Tính trực tiếp góc nào (+68 hay -68) làm tâm cửa xoay RA NGOÀI (x âm hơn)
                Vector3 doorCenterLocal = GetAccurateBoundsInSpace(driverDoor, root.transform).center;
                Vector3 hingePosLocal = root.transform.InverseTransformPoint(driverDoor.position);
                Vector3 hingeToCenter = doorCenterLocal - hingePosLocal;
                Vector3 rotatedPos = hingePosLocal + Quaternion.AngleAxis(68f, Vector3.up) * hingeToCenter;
                door.openAngle = rotatedPos.x < doorCenterLocal.x ? 68f : -68f;
                entry.driverDoor = door;
            }

            // Vị trí mắt người lái (Góc nhìn thứ 1): nâng cao ngang phần trên kính chắn gió để nhìn rõ đường & thành phố
            Transform windshield = FindChildRecursive(model.transform, "BodyWindshield");
            float eyeY = Mathf.Max(1.16f, modelBounds.max.y - 0.10f);
            if (windshield != null)
            {
                Bounds wbGlass = GetAccurateBoundsInSpace(windshield, root.transform);
                eyeY = Mathf.Max(eyeY, wbGlass.center.y + wbGlass.extents.y * 0.22f);
            }
            if (roof != null)
            {
                Bounds rbRoof = GetAccurateBoundsInSpace(roof, root.transform);
                if (rbRoof.min.y > 0.8f)
                    eyeY = Mathf.Min(eyeY, rbRoof.min.y - 0.05f);
            }

            Vector3 seatPos = new Vector3(
                steerCenterLocal.x,
                eyeY,
                steerCenterLocal.z - 0.34f);

            var seatAnchor = new GameObject("SeatAnchor").transform;
            seatAnchor.SetParent(root.transform, false);
            seatAnchor.localPosition = seatPos;
            entry.seatAnchor = seatAnchor;

            var charSeatAnchor = new GameObject("CharacterSeatAnchor").transform;
            charSeatAnchor.SetParent(root.transform, false);
            charSeatAnchor.localPosition = seatPos - new Vector3(0f, 0.72f, 0.06f);
            entry.characterSeatAnchor = charSeatAnchor;

            var seatClick = new GameObject("DriverSeatInteractable");
            seatClick.transform.SetParent(root.transform, false);
            seatClick.transform.localPosition = seatPos - new Vector3(0f, 0.36f, 0f);
            var seatBox = seatClick.AddComponent<BoxCollider>();
            seatBox.size = new Vector3(0.65f, 0.70f, 0.70f);
            seatBox.isTrigger = true;
            entry.seatInteractable = seatClick.AddComponent<XRSimpleInteractable>();

            var exitPt = new GameObject("ExitPoint").transform;
            exitPt.SetParent(root.transform, false);
            exitPt.localPosition = new Vector3(-2.15f, 0.08f, -0.2f);
            entry.exitPoint = exitPt;

            var com = new GameObject("CenterOfMass").transform;
            com.SetParent(root.transform, false);
            com.localPosition = new Vector3(0f, 0.22f, 0.05f);
            cc.centerOfMass = com;

            BuildCockpitDashboard(root.transform,
                new Vector3(steerCenterLocal.x + 0.30f, steerCenterLocal.y + 0.02f, steerCenterLocal.z + 0.28f),
                cc, entry, lapMgr, mats, font);

            AddCarHeadlights(root.transform);
            AddRearViewMirrorAndExhaust(root.transform, seatPos, entry, cc, mats);
        }

        static void BuildDetailedSportsCoupe(GameObject root, CarController cc,
            VehicleEntryExit entry, VehicleInput vInput, MaterialBank mats, LapManager lapMgr, TMP_FontAsset font)
        {
            // Khung gầm & collider thân xe
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);

            CreateBox(body, "ChassisFloor", new Vector3(0f, 0.26f, 0f), new Vector3(1.88f, 0.14f, 4.15f), Quaternion.identity, mats.carbon, true);
            CreateBox(body, "Hood", new Vector3(0f, 0.60f, 1.32f), new Vector3(1.82f, 0.38f, 1.48f), Quaternion.Euler(4f, 0f, 0f), mats.carMainPaint, true);
            CreateBox(body, "FrontSplitter", new Vector3(0f, 0.23f, 2.08f), new Vector3(1.90f, 0.08f, 0.28f), Quaternion.identity, mats.carbon, false);
            CreateBox(body, "RearDeck", new Vector3(0f, 0.66f, -1.42f), new Vector3(1.84f, 0.44f, 1.25f), Quaternion.identity, mats.carMainPaint, true);
            CreateBox(body, "Roof", new Vector3(0f, 1.25f, -0.25f), new Vector3(1.52f, 0.08f, 1.45f), Quaternion.identity, mats.carMainPaint, true);
            CreateBox(body, "RightSide", new Vector3(0.88f, 0.62f, 0f), new Vector3(0.14f, 0.52f, 2.1f), Quaternion.identity, mats.carMainPaint, true);
            CreateBox(body, "RearSpoiler", new Vector3(0f, 1.06f, -1.96f), new Vector3(1.82f, 0.06f, 0.30f), Quaternion.Euler(-8f, 0f, 0f), mats.carbon, false);
            CreateBox(body, "SpoilerStandL", new Vector3(-0.55f, 0.94f, -1.94f), new Vector3(0.06f, 0.22f, 0.14f), Quaternion.identity, mats.carbon, false);
            CreateBox(body, "SpoilerStandR", new Vector3(0.55f, 0.94f, -1.94f), new Vector3(0.06f, 0.22f, 0.14f), Quaternion.identity, mats.carbon, false);

            // Trụ kính + Kính chắn gió trong suốt
            CreateBox(body, "PillarFL", new Vector3(-0.76f, 0.99f, 0.62f), new Vector3(0.07f, 0.68f, 0.08f), Quaternion.Euler(-38f, 0f, -10f), mats.carbon, false);
            CreateBox(body, "PillarFR", new Vector3(0.76f, 0.99f, 0.62f), new Vector3(0.07f, 0.68f, 0.08f), Quaternion.Euler(-38f, 0f, 10f), mats.carbon, false);
            CreateBox(body, "Windshield", new Vector3(0f, 0.98f, 0.62f), new Vector3(1.48f, 0.64f, 0.03f), Quaternion.Euler(-40f, 0f, 0f), mats.glass, false);

            // Đèn pha & Đèn hậu (brake light sáng khi phanh)
            CreateBox(body, "HeadLightL", new Vector3(-0.68f, 0.54f, 2.04f), new Vector3(0.32f, 0.12f, 0.08f), Quaternion.identity, mats.headLight, false);
            CreateBox(body, "HeadLightR", new Vector3(0.68f, 0.54f, 2.04f), new Vector3(0.32f, 0.12f, 0.08f), Quaternion.identity, mats.headLight, false);
            var blL = CreateBox(body, "BrakeLightL", new Vector3(-0.68f, 0.66f, -2.04f), new Vector3(0.36f, 0.12f, 0.06f), Quaternion.identity, mats.brakeLight, false).GetComponent<Renderer>();
            var blR = CreateBox(body, "BrakeLightR", new Vector3(0.68f, 0.66f, -2.04f), new Vector3(0.36f, 0.12f, 0.06f), Quaternion.identity, mats.brakeLight, false).GetComponent<Renderer>();
            cc.brakeLightRenderers = new[] { blL, blR };

            // Nội thất cabin: Ghế lái, Ghế phụ, Bảng taplo, Bàn đạp
            CreateBox(body, "DashboardBlock", new Vector3(0f, 0.72f, 0.62f), new Vector3(1.56f, 0.34f, 0.45f), Quaternion.identity, mats.interiorDark, false);
            CreateBox(body, "CenterConsole", new Vector3(0f, 0.46f, 0.15f), new Vector3(0.24f, 0.34f, 1.35f), Quaternion.identity, mats.carbon, false);
            CreateBox(body, "PassengerSeatBase", new Vector3(0.42f, 0.40f, -0.15f), new Vector3(0.50f, 0.14f, 0.52f), Quaternion.identity, mats.interiorDark, false);
            CreateBox(body, "PassengerSeatBack", new Vector3(0.42f, 0.72f, -0.38f), new Vector3(0.48f, 0.64f, 0.12f), Quaternion.Euler(-14f, 0f, 0f), mats.interiorDark, false);

            var driverSeatGo = new GameObject("DriverSeat");
            driverSeatGo.transform.SetParent(root.transform, false);
            driverSeatGo.transform.localPosition = new Vector3(-0.42f, 0.48f, -0.18f);
            CreateBox(driverSeatGo.transform, "Cushion", new Vector3(0f, -0.06f, 0.04f), new Vector3(0.50f, 0.14f, 0.52f), Quaternion.identity, mats.interiorDark, false);
            CreateBox(driverSeatGo.transform, "Backrest", new Vector3(0f, 0.26f, -0.20f), new Vector3(0.48f, 0.64f, 0.12f), Quaternion.Euler(-14f, 0f, 0f), mats.interiorDark, false);
            var seatCol = driverSeatGo.AddComponent<BoxCollider>();
            seatCol.size = new Vector3(0.56f, 0.7f, 0.64f);
            seatCol.isTrigger = true;
            entry.seatInteractable = driverSeatGo.AddComponent<XRSimpleInteractable>();

            var seatAnchor = new GameObject("SeatAnchor").transform;
            seatAnchor.SetParent(root.transform, false);
            seatAnchor.localPosition = new Vector3(-0.42f, 1.15f, -0.08f);
            entry.seatAnchor = seatAnchor;

            var charSeatAnchor = new GameObject("CharacterSeatAnchor").transform;
            charSeatAnchor.SetParent(root.transform, false);
            charSeatAnchor.localPosition = new Vector3(-0.42f, 0.43f, -0.14f);
            entry.characterSeatAnchor = charSeatAnchor;

            var exitPt = new GameObject("ExitPoint").transform;
            exitPt.SetParent(root.transform, false);
            exitPt.localPosition = new Vector3(-2.1f, 0.1f, -0.2f);
            entry.exitPoint = exitPt;

            // Cửa lái bản lề ở phía trước (-0.90, 0.62, 0.60) mở quay ra ngoài (-68 độ)
            var doorPivot = new GameObject("Door_FL_Pivot");
            doorPivot.transform.SetParent(root.transform, false);
            doorPivot.transform.localPosition = new Vector3(-0.88f, 0.62f, 0.62f);

            CreateBox(doorPivot.transform, "DoorPanel", new Vector3(0f, 0f, -0.58f), new Vector3(0.10f, 0.54f, 1.18f), Quaternion.identity, mats.carMainPaint, false);
            CreateBox(doorPivot.transform, "DoorGlass", new Vector3(0.02f, 0.42f, -0.62f), new Vector3(0.03f, 0.34f, 0.92f), Quaternion.identity, mats.glass, false);
            CreateBox(doorPivot.transform, "DoorHandleOuter", new Vector3(-0.07f, 0.16f, -0.98f), new Vector3(0.05f, 0.06f, 0.18f), Quaternion.identity, mats.chrome, false);

            var doorCol = doorPivot.AddComponent<BoxCollider>();
            doorCol.center = new Vector3(-0.02f, 0.04f, -0.58f);
            doorCol.size = new Vector3(0.24f, 0.68f, 1.22f);
            doorCol.isTrigger = true;
            doorPivot.AddComponent<XRGrabInteractable>();
            var doorScript = doorPivot.AddComponent<CarDoor>();
            doorScript.hingeAxis = Vector3.up;
            doorScript.openAngle = 68f; // quay ra ngoài bên trái (-X) quanh +Y
            entry.driverDoor = doorScript;

            // Vô-lăng VR chi tiết
            var wheelPivot = new GameObject("SteeringWheelPivot");
            wheelPivot.transform.SetParent(root.transform, false);
            wheelPivot.transform.localPosition = new Vector3(-0.42f, 0.86f, 0.34f);
            wheelPivot.transform.localRotation = Quaternion.Euler(20f, 0f, 0f);

            var swCol = wheelPivot.AddComponent<SphereCollider>();
            swCol.radius = 0.21f;
            swCol.isTrigger = true;
            wheelPivot.AddComponent<XRGrabInteractable>();
            var sw = wheelPivot.AddComponent<VRSteeringWheel>();
            sw.localAxis = Vector3.forward;

            var fbLeftGrip = new GameObject("LeftHandGrip").transform;
            fbLeftGrip.SetParent(wheelPivot.transform, false);
            fbLeftGrip.localPosition = new Vector3(-0.16f, 0f, -0.02f);
            var fbRightGrip = new GameObject("RightHandGrip").transform;
            fbRightGrip.SetParent(wheelPivot.transform, false);
            fbRightGrip.localPosition = new Vector3(0.16f, 0f, -0.02f);
            sw.leftHandGrip = fbLeftGrip;
            sw.rightHandGrip = fbRightGrip;

            vInput.steeringWheel = sw;
            entry.steeringWheel = sw;

            // Vành vô-lăng dựng bằng các đoạn gọn + 3 nan hoa
            for (int seg = 0; seg < 16; seg++)
            {
                float a = seg * (360f / 16f) * Mathf.Deg2Rad;
                Vector3 p = new Vector3(Mathf.Cos(a) * 0.16f, Mathf.Sin(a) * 0.16f, 0f);
                CreateBox(wheelPivot.transform, $"Rim_{seg}", p, new Vector3(0.035f, 0.07f, 0.035f),
                    Quaternion.Euler(0f, 0f, seg * (360f / 16f)), seg == 4 ? mats.carMainPaint : mats.carbon, false);
            }
            CreateBox(wheelPivot.transform, "Hub", Vector3.zero, new Vector3(0.09f, 0.09f, 0.04f), Quaternion.identity, mats.carbon, false);
            CreateBox(wheelPivot.transform, "SpokeL", new Vector3(-0.08f, 0f, 0f), new Vector3(0.14f, 0.03f, 0.025f), Quaternion.identity, mats.chrome, false);
            CreateBox(wheelPivot.transform, "SpokeR", new Vector3(0.08f, 0f, 0f), new Vector3(0.14f, 0.03f, 0.025f), Quaternion.identity, mats.chrome, false);
            CreateBox(wheelPivot.transform, "SpokeB", new Vector3(0f, -0.08f, 0f), new Vector3(0.03f, 0.14f, 0.025f), Quaternion.identity, mats.chrome, false);

            // 4 Bánh xe (WheelCollider + Tire/Rim Mesh)
            cc.frontLeftMesh = CreateWheelVisual(root.transform, "Wheel_FL", new Vector3(-0.88f, 0.35f, 1.38f), mats);
            cc.frontRightMesh = CreateWheelVisual(root.transform, "Wheel_FR", new Vector3(0.88f, 0.35f, 1.38f), mats);
            cc.rearLeftMesh = CreateWheelVisual(root.transform, "Wheel_RL", new Vector3(-0.88f, 0.35f, -1.32f), mats);
            cc.rearRightMesh = CreateWheelVisual(root.transform, "Wheel_RR", new Vector3(0.88f, 0.35f, -1.32f), mats);

            cc.frontLeftCollider = CreateWheelCollider(root.transform, "WC_FL", new Vector3(-0.88f, 0.35f, 1.38f), 0.35f);
            cc.frontRightCollider = CreateWheelCollider(root.transform, "WC_FR", new Vector3(0.88f, 0.35f, 1.38f), 0.35f);
            cc.rearLeftCollider = CreateWheelCollider(root.transform, "WC_RL", new Vector3(-0.88f, 0.35f, -1.32f), 0.35f);
            cc.rearRightCollider = CreateWheelCollider(root.transform, "WC_RR", new Vector3(0.88f, 0.35f, -1.32f), 0.35f);

            var com = new GameObject("CenterOfMass").transform;
            com.SetParent(root.transform, false);
            com.localPosition = new Vector3(0f, 0.25f, 0.05f);
            cc.centerOfMass = com;

            BuildCockpitDashboard(root.transform, new Vector3(-0.42f, 0.92f, 0.56f), cc, entry, lapMgr, mats, font);
            AddCarHeadlights(root.transform);
            AddRearViewMirrorAndExhaust(root.transform, new Vector3(-0.42f, 1.15f, -0.08f), entry, cc, mats);
        }

        static void AddRearViewMirrorAndExhaust(Transform carRoot, Vector3 seatPos, VehicleEntryExit entry, CarController cc, MaterialBank mats)
        {
            // 1. Gương chiếu hậu RenderTexture thực tế gắn đầu kính chắn gió
            var mirrorRt = new RenderTexture(256, 128, 16)
            {
                name = "RearViewMirrorRT",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            AssetDatabase.CreateAsset(mirrorRt, k_MatRoot + "/RearViewMirror.renderTexture");

            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
            var mirrorMat = new Material(unlitShader);
            if (mirrorMat.HasProperty("_BaseMap"))
            {
                mirrorMat.SetTexture("_BaseMap", mirrorRt);
                mirrorMat.SetTextureScale("_BaseMap", new Vector2(-1f, 1f));
                mirrorMat.SetTextureOffset("_BaseMap", new Vector2(1f, 0f));
            }
            mirrorMat.mainTexture = mirrorRt;
            mirrorMat.mainTextureScale = new Vector2(-1f, 1f);
            mirrorMat.mainTextureOffset = new Vector2(1f, 0f);
            AssetDatabase.CreateAsset(mirrorMat, k_MatRoot + "/Mat_RearViewMirror.mat");

            var mirrorPivot = new GameObject("RearViewMirror");
            mirrorPivot.transform.SetParent(carRoot, false);
            mirrorPivot.transform.localPosition = new Vector3(0f, seatPos.y + 0.13f, seatPos.z + 0.56f);
            mirrorPivot.transform.localRotation = Quaternion.Euler(4f, -15f, 0f);
            CreateBox(mirrorPivot.transform, "MirrorFrame", Vector3.zero, new Vector3(0.28f, 0.088f, 0.022f), Quaternion.identity, mats.carbon, false);

            var screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
            screen.name = "MirrorScreen";
            Object.DestroyImmediate(screen.GetComponent<Collider>());
            screen.transform.SetParent(mirrorPivot.transform, false);
            screen.transform.localPosition = new Vector3(0f, 0f, -0.013f);
            screen.transform.localRotation = Quaternion.identity;
            screen.transform.localScale = new Vector3(0.255f, 0.068f, 1f);
            screen.GetComponent<Renderer>().sharedMaterial = mirrorMat;

            var camGo = new GameObject("RearViewCamera");
            camGo.transform.SetParent(carRoot, false);
            camGo.transform.localPosition = new Vector3(0f, seatPos.y + 0.18f, -1.65f);
            camGo.transform.localRotation = Quaternion.Euler(4f, 180f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 56f;
            cam.nearClipPlane = 0.25f;
            cam.farClipPlane = 135f;
            cam.targetTexture = mirrorRt;
            cam.enabled = false;
            entry.rearViewCamera = cam;

            // 2. Đầu ống xả phát sáng xanh khi kích hoạt Nitro
            var nitroTipMat = MakeEmissive("Mat_NitroTip", new Color(0.1f, 0.4f, 0.6f), new Color(0.25f, 2.8f, 4.5f));
            var tips = new Renderer[2];
            float[] ex = { -0.46f, 0.46f };
            for (int i = 0; i < 2; i++)
            {
                var tip = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                tip.name = $"NitroExhaustGlow_{i}";
                Object.DestroyImmediate(tip.GetComponent<Collider>());
                tip.transform.SetParent(carRoot, false);
                tip.transform.localPosition = new Vector3(ex[i], 0.29f, -2.06f);
                tip.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                tip.transform.localScale = new Vector3(0.11f, 0.16f, 0.11f);
                var r = tip.GetComponent<Renderer>();
                r.sharedMaterial = nitroTipMat;
                r.enabled = false;
                tips[i] = r;
            }
            cc.nitroExhaustRenderers = tips;
        }

        static void AddCarHeadlights(Transform carRoot)
        {
            float[] sideX = { -0.68f, 0.68f };
            foreach (float sx in sideX)
            {
                var lGo = new GameObject(sx < 0f ? "Headlight_L" : "Headlight_R");
                lGo.transform.SetParent(carRoot, false);
                lGo.transform.localPosition = new Vector3(sx, 0.58f, 2.02f);
                lGo.transform.localRotation = Quaternion.Euler(7f, 0f, 0f);
                var spot = lGo.AddComponent<Light>();
                spot.type = LightType.Spot;
                spot.range = 52f;
                spot.spotAngle = 58f;
                spot.innerSpotAngle = 32f;
                spot.intensity = 55f;
                spot.color = new Color(1.0f, 0.96f, 0.88f);
            }
        }

        static void BuildCockpitDashboard(Transform parent, Vector3 localPos, CarController cc,
            VehicleEntryExit entry, LapManager lapMgr, MaterialBank mats, TMP_FontAsset font)
        {
            var dashGo = new GameObject("CockpitDashboard");
            dashGo.transform.SetParent(parent, false);
            dashGo.transform.localPosition = localPos;
            dashGo.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);

            var canvas = dashGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = dashGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(0.42f, 0.16f);
            rt.localScale = Vector3.one * 0.44f;

            var bg = new GameObject("Bg");
            bg.transform.SetParent(dashGo.transform, false);
            var bgrt = bg.AddComponent<RectTransform>();
            bgrt.anchorMin = Vector2.zero; bgrt.anchorMax = Vector2.one;
            bgrt.offsetMin = Vector2.zero; bgrt.offsetMax = Vector2.zero;
            bg.AddComponent<Image>().color = new Color(0.03f, 0.05f, 0.09f, 0.92f);

            var ui = dashGo.AddComponent<DashboardUI>();
            ui.car = cc;
            ui.lapManager = lapMgr;

            ui.speedText = CreateDashText(bg.transform, "Speed", new Vector2(0.02f, 0.25f), new Vector2(0.45f, 0.95f), "000", 0.08f, font);
            ui.gearText = CreateDashText(bg.transform, "Gear", new Vector2(0.45f, 0.25f), new Vector2(0.65f, 0.95f), "P", 0.065f, font);
            ui.gearText.color = new Color(0.3f, 0.95f, 0.5f);
            ui.lapText = CreateDashText(bg.transform, "Lap", new Vector2(0.62f, 0.45f), new Vector2(0.98f, 0.95f), "LAP 1/3", 0.032f, font);
            ui.boostText = CreateDashText(bg.transform, "Boost", new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.28f), "BOOST 100%", 0.028f, font);
            ui.boostText.color = new Color(0.25f, 0.85f, 1f);

            // Nút bấm 3D Nitro ngay cạnh bảng đồng hồ
            var btn = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            btn.name = "CockpitNitroButton";
            btn.transform.SetParent(parent, false);
            btn.transform.localPosition = localPos + new Vector3(0.14f, -0.04f, -0.02f);
            btn.transform.localRotation = Quaternion.Euler(75f, 0f, 0f);
            btn.transform.localScale = new Vector3(0.04f, 0.012f, 0.04f);
            btn.GetComponent<Renderer>().sharedMaterial = mats.boostOrb;
            btn.AddComponent<XRSimpleInteractable>();
            var cb = btn.AddComponent<CockpitButton3D>();
            cb.action = CockpitButton3D.ButtonAction.ActivateBoost;
            cb.car = cc;
            cb.entryExit = entry;
        }

        static TMP_Text CreateDashText(Transform parent, string name, Vector2 aMin, Vector2 aMax, string text, float size, TMP_FontAsset font)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var t = go.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.text = text;
            t.fontSize = size;
            t.alignment = TextAlignmentOptions.Center;
            t.color = Color.white;
            return t;
        }

        static AICarController BuildAICar(string name, Vector3 pos, Quaternion rot, Material paintMat,
            MaterialBank mats, Vector3[] pts, int initialWp, float cruiseSpeed, float laneOffset = 0f, bool alwaysCruise = false)
        {
            var root = new GameObject(name);
            root.transform.SetPositionAndRotation(pos, rot);
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 1350f;
            var cc = root.AddComponent<CarController>();

            var glbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(k_CarConceptPath);
            if (glbPrefab != null)
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(glbPrefab, root.transform);
                if (model == null) model = Object.Instantiate(glbPrefab, root.transform);
                model.name = "Model";
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;

                Transform wFL = FindChildRecursive(model.transform, "WheelFrontL");
                Transform wFR = FindChildRecursive(model.transform, "WheelFrontR");
                Transform wRL = FindChildRecursive(model.transform, "WheelRearL");
                Transform wRR = FindChildRecursive(model.transform, "WheelRearR");
                Transform roof = FindChildRecursive(model.transform, "BodyRoofPanel");

                if (wFL != null && wFR != null && wRL != null && wRR != null)
                {
                    Vector3 cFL = GetAccurateBoundsInSpace(wFL, root.transform).center;
                    Vector3 cFR = GetAccurateBoundsInSpace(wFR, root.transform).center;
                    Vector3 cRL = GetAccurateBoundsInSpace(wRL, root.transform).center;
                    Vector3 cRR = GetAccurateBoundsInSpace(wRR, root.transform).center;
                    Vector3 fwdDir = ((cFL + cFR) * 0.5f - (cRL + cRR) * 0.5f).normalized;
                    Vector3 rightDir = (cFR - cFL).normalized;
                    Vector3 upDir = Vector3.Cross(fwdDir, rightDir).normalized;
                    if (roof != null && Vector3.Dot(upDir, GetAccurateBoundsInSpace(roof, root.transform).center - (cFL + cRR) * 0.5f) < 0f)
                        upDir = -upDir;
                    if (fwdDir.sqrMagnitude > 0.01f && upDir.sqrMagnitude > 0.01f)
                        model.transform.localRotation = Quaternion.Inverse(Quaternion.LookRotation(fwdDir, upDir));
                }

                Bounds mb = GetAccurateBoundsInSpace(model.transform, root.transform);
                model.transform.localPosition -= new Vector3(mb.center.x, mb.min.y, mb.center.z);
                mb = GetAccurateBoundsInSpace(model.transform, root.transform);

                // Sơn lại màu xe AI & làm kính tối nhẹ/đèn phát sáng ban đêm
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                {
                    var sm = r.sharedMaterials;
                    bool changed = false;
                    for (int m = 0; m < sm.Length; m++)
                    {
                        if (sm[m] == null) continue;
                        if (sm[m].name.Contains("Paint")) { sm[m] = paintMat; changed = true; }
                        else if (sm[m].name.Contains("Headlight")) { sm[m] = mats.headLight; changed = true; }
                        else if (sm[m].name.Contains("Brakelight")) { sm[m] = mats.brakeLight; changed = true; }
                    }
                    if (changed) r.sharedMaterials = sm;
                }

                // Thêm đèn pha LED nhỏ phía trước để thấy xe AI chạy trong đêm
                var aiHeadL = new GameObject("AIHeadlight_L").AddComponent<Light>();
                aiHeadL.transform.SetParent(root.transform, false);
                aiHeadL.transform.localPosition = new Vector3(0f, 0.65f, 2.15f);
                aiHeadL.type = LightType.Point;
                aiHeadL.color = new Color(1.0f, 0.95f, 0.85f);
                aiHeadL.range = 12f;
                aiHeadL.intensity = 10f;

                var bCol = new GameObject("BodyCollider");
                bCol.transform.SetParent(root.transform, false);
                var bx = bCol.AddComponent<BoxCollider>();
                bx.center = new Vector3(0f, 0.78f, mb.center.z);
                bx.size = new Vector3(1.75f, 0.70f, 3.8f);

                Transform[] wNodes = { wFL, wFR, wRL, wRR };
                foreach (var wn in wNodes)
                {
                    if (wn == null) continue;
                    Bounds wb = GetAccurateBoundsInSpace(wn, root.transform);
                    bool isLeft = wb.center.x < 0f;
                    bool isFront = wb.center.z >= 0f;
                    float radius = Mathf.Clamp(Mathf.Min(wb.extents.y, wb.extents.z), 0.33f, 0.40f);
                    string tag = (isFront ? "F" : "R") + (isLeft ? "L" : "R");
                    var wp = new GameObject("WheelPivot_" + tag).transform;
                    wp.SetParent(root.transform, false);
                    wp.localPosition = wb.center;
                    wp.localRotation = Quaternion.identity;
                    wn.SetParent(wp, true);
                    var wc = CreateWheelCollider(root.transform, "WC_" + tag, wb.center - Vector3.up * 0.02f, radius);
                    if (isFront && isLeft) { cc.frontLeftMesh = wp; cc.frontLeftCollider = wc; }
                    else if (isFront && !isLeft) { cc.frontRightMesh = wp; cc.frontRightCollider = wc; }
                    else if (!isFront && isLeft) { cc.rearLeftMesh = wp; cc.rearLeftCollider = wc; }
                    else { cc.rearRightMesh = wp; cc.rearRightCollider = wc; }
                }
            }
            else
            {
                CreateBox(root.transform, "Body", new Vector3(0f, 0.56f, 0f), new Vector3(1.85f, 0.48f, 4.1f), Quaternion.identity, paintMat, true);
                CreateBox(root.transform, "Cabin", new Vector3(0f, 1.00f, -0.25f), new Vector3(1.48f, 0.44f, 1.75f), Quaternion.identity, mats.glass, false);
                CreateBox(root.transform, "Spoiler", new Vector3(0f, 0.92f, -1.92f), new Vector3(1.80f, 0.07f, 0.28f), Quaternion.identity, mats.carbon, false);

                cc.frontLeftMesh = CreateWheelVisual(root.transform, "Wheel_FL", new Vector3(-0.88f, 0.35f, 1.38f), mats);
                cc.frontRightMesh = CreateWheelVisual(root.transform, "Wheel_FR", new Vector3(0.88f, 0.35f, 1.38f), mats);
                cc.rearLeftMesh = CreateWheelVisual(root.transform, "Wheel_RL", new Vector3(-0.88f, 0.35f, -1.32f), mats);
                cc.rearRightMesh = CreateWheelVisual(root.transform, "Wheel_RR", new Vector3(0.88f, 0.35f, -1.32f), mats);

                cc.frontLeftCollider = CreateWheelCollider(root.transform, "WC_FL", new Vector3(-0.88f, 0.35f, 1.38f), 0.35f);
                cc.frontRightCollider = CreateWheelCollider(root.transform, "WC_FR", new Vector3(0.88f, 0.35f, 1.38f), 0.35f);
                cc.rearLeftCollider = CreateWheelCollider(root.transform, "WC_RL", new Vector3(-0.88f, 0.35f, -1.32f), 0.35f);
                cc.rearRightCollider = CreateWheelCollider(root.transform, "WC_RR", new Vector3(0.88f, 0.35f, -1.32f), 0.35f);
            }

            var wpRoot = new GameObject(name + "_Waypoints");
            var wpArr = new Transform[pts.Length];
            for (int i = 0; i < pts.Length; i++)
            {
                var wp = new GameObject($"WP_{i}").transform;
                wp.SetParent(wpRoot.transform);
                wp.position = pts[i];
                wpArr[i] = wp;
            }

            var ai = root.AddComponent<AICarController>();
            ai.waypoints = wpArr;
            ai.targetCruiseSpeedKmh = cruiseSpeed;
            ai.laneOffset = laneOffset;
            ai.alwaysCruise = alwaysCruise;
            ai.SetInitialWaypoint(initialWp);
            return ai;
        }

        static Transform CreateWheelVisual(Transform parent, string name, Vector3 localPos, MaterialBank mats)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = localPos;

            var tire = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tire.name = "Tire";
            Object.DestroyImmediate(tire.GetComponent<Collider>());
            tire.transform.SetParent(pivot, false);
            tire.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            tire.transform.localScale = new Vector3(0.70f, 0.14f, 0.70f);
            tire.GetComponent<Renderer>().sharedMaterial = mats.tire;

            var rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rim.name = "Rim";
            Object.DestroyImmediate(rim.GetComponent<Collider>());
            rim.transform.SetParent(pivot, false);
            rim.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            rim.transform.localScale = new Vector3(0.46f, 0.15f, 0.46f);
            rim.GetComponent<Renderer>().sharedMaterial = mats.chrome;

            return pivot;
        }

        static WheelCollider CreateWheelCollider(Transform parent, string name, Vector3 localPos, float radius)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos + Vector3.up * 0.08f;

            var wc = go.AddComponent<WheelCollider>();
            wc.radius = radius;
            wc.mass = 24f;
            wc.suspensionDistance = 0.16f;

            var spring = wc.suspensionSpring;
            spring.spring = 36000f;
            spring.damper = 5200f;
            spring.targetPosition = 0.5f;
            wc.suspensionSpring = spring;

            var fwd = wc.forwardFriction;
            fwd.extremumSlip = 0.4f;
            fwd.extremumValue = 1.6f;
            fwd.asymptoteSlip = 0.8f;
            fwd.asymptoteValue = 1.2f;
            fwd.stiffness = 1.75f;
            wc.forwardFriction = fwd;

            var side = wc.sidewaysFriction;
            side.extremumSlip = 0.28f;
            side.extremumValue = 1.8f;
            side.asymptoteSlip = 0.65f;
            side.asymptoteValue = 1.4f;
            side.stiffness = 2.0f;
            wc.sidewaysFriction = side;

            return wc;
        }

        static void BuildPitCrewNPC(Vector3 pos, Quaternion rot, MaterialBank mats, TMP_FontAsset font)
        {
            var npc = new GameObject("PitCrewNPC");
            npc.transform.SetPositionAndRotation(pos, rot);

            // Chân + Thân + Đầu + Tay phải (vẫy) + Tay trái
            CreateBox(npc.transform, "LegL", new Vector3(-0.11f, 0.45f, 0f), new Vector3(0.16f, 0.90f, 0.16f), Quaternion.identity, mats.interiorDark, true);
            CreateBox(npc.transform, "LegR", new Vector3(0.11f, 0.45f, 0f), new Vector3(0.16f, 0.90f, 0.16f), Quaternion.identity, mats.interiorDark, true);
            CreateBox(npc.transform, "Torso", new Vector3(0f, 1.18f, 0f), new Vector3(0.44f, 0.56f, 0.24f), Quaternion.identity, mats.npcSuit, true);

            var head = new GameObject("Head").transform;
            head.SetParent(npc.transform, false);
            head.localPosition = new Vector3(0f, 1.58f, 0f);
            var skull = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            skull.transform.SetParent(head, false);
            skull.transform.localScale = new Vector3(0.24f, 0.27f, 0.24f);
            skull.GetComponent<Renderer>().sharedMaterial = mats.npcSkin;
            CreateBox(head, "VisorCap", new Vector3(0f, 0.08f, 0.04f), new Vector3(0.25f, 0.10f, 0.28f), Quaternion.identity, mats.curbRed, false);

            var armL = new GameObject("LeftArm").transform;
            armL.SetParent(npc.transform, false);
            armL.localPosition = new Vector3(-0.29f, 1.38f, 0f);
            CreateBox(armL, "Mesh", new Vector3(0f, -0.26f, 0f), new Vector3(0.12f, 0.54f, 0.12f), Quaternion.identity, mats.npcSuit, false);

            var armR = new GameObject("RightArm").transform;
            armR.SetParent(npc.transform, false);
            armR.localPosition = new Vector3(0.29f, 1.38f, 0f);
            CreateBox(armR, "Mesh", new Vector3(0f, -0.26f, 0f), new Vector3(0.12f, 0.54f, 0.12f), Quaternion.identity, mats.npcSuit, false);

            // Bong bóng thoại phía trên đầu NPC
            var bubble = new GameObject("DialogBubble");
            bubble.transform.SetParent(npc.transform, false);
            bubble.transform.localPosition = new Vector3(0f, 2.15f, 0f);
            var canvas = bubble.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            bubble.GetComponent<RectTransform>().sizeDelta = new Vector2(2.6f, 0.8f);

            var bg = new GameObject("Bg");
            bg.transform.SetParent(bubble.transform, false);
            var bgrt = bg.AddComponent<RectTransform>();
            bgrt.anchorMin = Vector2.zero; bgrt.anchorMax = Vector2.one;
            bgrt.offsetMin = Vector2.zero; bgrt.offsetMax = Vector2.zero;
            bg.AddComponent<Image>().color = new Color(0.06f, 0.09f, 0.14f, 0.85f);

            var txt = CreateDashText(bg.transform, "Text", new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.95f), "", 0.14f, font);

            var comp = npc.AddComponent<PitCrewNPC>();
            comp.headTransform = head;
            comp.rightArmTransform = armR;
            comp.leftArmTransform = armL;
            comp.dialogBubble = bubble;
            comp.dialogText = txt;
        }

        static void SpawnCheeringSpectator(string name, Vector3 pos, Quaternion rot, Material shirtMat, float waveOffset, MaterialBank mats)
        {
            var npc = new GameObject(name);
            npc.transform.SetPositionAndRotation(pos, rot);

            CreateBox(npc.transform, "LegL", new Vector3(-0.11f, 0.45f, 0f), new Vector3(0.16f, 0.90f, 0.16f), Quaternion.identity, mats.interiorDark, true);
            CreateBox(npc.transform, "LegR", new Vector3(0.11f, 0.45f, 0f), new Vector3(0.16f, 0.90f, 0.16f), Quaternion.identity, mats.interiorDark, true);
            CreateBox(npc.transform, "Torso", new Vector3(0f, 1.18f, 0f), new Vector3(0.44f, 0.56f, 0.24f), Quaternion.identity, shirtMat, true);

            var head = new GameObject("Head").transform;
            head.SetParent(npc.transform, false);
            head.localPosition = new Vector3(0f, 1.58f, 0f);
            var skull = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            skull.transform.SetParent(head, false);
            skull.transform.localScale = new Vector3(0.24f, 0.27f, 0.24f);
            skull.GetComponent<Renderer>().sharedMaterial = mats.npcSkin;

            var armL = new GameObject("LeftArm").transform;
            armL.SetParent(npc.transform, false);
            armL.localPosition = new Vector3(-0.29f, 1.38f, 0f);
            CreateBox(armL, "Mesh", new Vector3(0f, -0.26f, 0f), new Vector3(0.12f, 0.54f, 0.12f), Quaternion.identity, shirtMat, false);

            var armR = new GameObject("RightArm").transform;
            armR.SetParent(npc.transform, false);
            armR.localPosition = new Vector3(0.29f, 1.38f, 0f);
            CreateBox(armR, "Mesh", new Vector3(0f, -0.26f, 0f), new Vector3(0.12f, 0.54f, 0.12f), Quaternion.identity, shirtMat, false);

            var comp = npc.AddComponent<PitCrewNPC>();
            comp.headTransform = head;
            comp.rightArmTransform = armR;
            comp.leftArmTransform = armL;
            comp.alwaysCheer = true;
            comp.wavePhaseOffset = waveOffset;
            comp.greetDistance = 12f;
        }

        static void SetupPlayerRigAndUI(Vector3 carPos, Quaternion carRot, VehicleEntryExit playerEntry,
            RaceManager raceMgr, LapManager lapMgr, MaterialBank mats, TMP_FontAsset font)
        {
            // Đặt nhân vật người đứng ngay cạnh cửa lái (-X) nhìn về phía xe
            Vector3 playerStart = carPos + carRot * new Vector3(-2.7f, 0.05f, -0.4f);
            Quaternion playerLook = Quaternion.LookRotation((carPos - playerStart).normalized, Vector3.up);

            // 1. Nhân vật người góc nhìn thứ 3 (đầy đủ đầu, thân, 2 tay, 2 chân có khớp)
            var playerChar = BuildPlayerCharacter(playerStart, playerLook, mats);
            playerEntry.playerCharacter = playerChar;

            // 2. XR Origin & Camera (chuyển mượt Góc nhìn thứ 3 <-> Góc nhìn thứ 1 khi vào xe)
            GameObject rigGo;
            var rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(k_XriOriginPrefab);
            if (rigPrefab == null) rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(k_XriOriginFallback);

            if (rigPrefab != null)
            {
                rigGo = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab);
                rigGo.name = "XR Origin (Player)";
                rigGo.transform.SetPositionAndRotation(playerStart, playerLook);
                if (PrefabUtility.IsPartOfPrefabInstance(rigGo))
                    PrefabUtility.UnpackPrefabInstance(rigGo, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

                // Xóa GazeInputManager / Gaze Interactor để tránh cảnh báo eye-tracking khi chạy trên PC & điện thoại
                foreach (var mb in rigGo.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb != null && mb.GetType().Name.Contains("GazeInputManager"))
                        Object.DestroyImmediate(mb);
                }
                foreach (var t in rigGo.GetComponentsInChildren<Transform>(true))
                {
                    if (t != null && t.name.Contains("Gaze"))
                        Object.DestroyImmediate(t.gameObject);
                }
            }
            else
            {
                rigGo = new GameObject("XR Origin (Player)");
                rigGo.transform.SetPositionAndRotation(playerStart, playerLook);
                var origin = rigGo.AddComponent<XROrigin>();
                var camOffset = new GameObject("Camera Offset");
                camOffset.transform.SetParent(rigGo.transform, false);
                camOffset.transform.localPosition = new Vector3(0f, 1.65f, 0f);
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                camGo.transform.SetParent(camOffset.transform, false);
                var cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
                origin.CameraFloorOffsetObject = camOffset;
                origin.Camera = cam;
            }

            Camera mainCam = rigGo.GetComponentInChildren<Camera>(true);
            ThirdPersonFirstPersonCamera tpFpCam = null;
            if (mainCam != null)
            {
                mainCam.nearClipPlane = 0.05f;
                tpFpCam = mainCam.gameObject.AddComponent<ThirdPersonFirstPersonCamera>();
                tpFpCam.playerCharacter = playerChar;
                playerEntry.playerCamera = tpFpCam;
            }

            // XR Interaction Simulator (tắt mặc định trên PC để không cướp WASD; bấm F9 để bật nếu cần)
            var simPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(k_XriSimulatorPrefab);
            if (simPrefab != null)
            {
                var sim = (GameObject)PrefabUtility.InstantiatePrefab(simPrefab);
                sim.name = "XR Interaction Simulator";
            }

            // Core Managers + Mobile + Desktop HUD
            var core = new GameObject("GameManagers");
            core.AddComponent<GameModeManager>();

            var mobileHud = core.AddComponent<MobileTouchHUD>();
            mobileHud.playerCarEntry = playerEntry;
            mobileHud.raceManager = raceMgr;
            mobileHud.lapManager = lapMgr;
            mobileHud.fontAsset = font;

            var deskHud = core.AddComponent<DesktopVRHelperHUD>();
            deskHud.playerCarEntry = playerEntry;
            deskHud.raceManager = raceMgr;
            deskHud.lapManager = lapMgr;
            deskHud.fontAsset = font;
        }

        static PlayerCharacterController BuildPlayerCharacter(Vector3 pos, Quaternion rot, MaterialBank mats)
        {
            var root = new GameObject("PlayerCharacter");
            root.transform.SetPositionAndRotation(pos, rot);

            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.78f;
            cc.radius = 0.26f;
            cc.center = new Vector3(0f, 0.90f, 0f);

            var ctrl = root.AddComponent<PlayerCharacterController>();

            var hips = new GameObject("HipsPivot").transform;
            hips.SetParent(root.transform, false);
            hips.localPosition = new Vector3(0f, 0.90f, 0f);
            ctrl.hipsPivot = hips;
            CreateBox(hips, "Pelvis", Vector3.zero, new Vector3(0.32f, 0.16f, 0.20f), Quaternion.identity, mats.interiorDark, false);

            var torso = new GameObject("TorsoPivot").transform;
            torso.SetParent(hips, false);
            torso.localPosition = new Vector3(0f, 0.08f, 0f);
            ctrl.torsoPivot = torso;
            CreateBox(torso, "Chest", new Vector3(0f, 0.26f, 0f), new Vector3(0.40f, 0.48f, 0.22f), Quaternion.identity, mats.carMainPaint, false);
            CreateBox(torso, "RacingStripe", new Vector3(0f, 0.26f, 0.115f), new Vector3(0.10f, 0.46f, 0.01f), Quaternion.identity, mats.curbWhite, false);

            // Đầu + Mũ bảo hiểm tay đua (sẽ tự ẩn khi ngồi vào xe chuyển sang góc nhìn thứ 1)
            var head = new GameObject("HeadGroup");
            head.transform.SetParent(torso, false);
            head.transform.localPosition = new Vector3(0f, 0.62f, 0f);
            ctrl.headGroup = head;
            var helmet = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            helmet.name = "RacingHelmet";
            Object.DestroyImmediate(helmet.GetComponent<Collider>());
            helmet.transform.SetParent(head.transform, false);
            helmet.transform.localScale = new Vector3(0.26f, 0.28f, 0.28f);
            helmet.GetComponent<Renderer>().sharedMaterial = mats.curbWhite;
            CreateBox(head.transform, "Visor", new Vector3(0f, 0.01f, 0.12f), new Vector3(0.20f, 0.09f, 0.07f), Quaternion.identity, mats.carbon, false);

            // Tay trái
            var armL = new GameObject("LeftArmPivot").transform;
            armL.SetParent(torso, false);
            armL.localPosition = new Vector3(-0.26f, 0.44f, 0f);
            ctrl.leftArmPivot = armL;
            CreateBox(armL, "UpperArmL", new Vector3(0f, -0.14f, 0f), new Vector3(0.11f, 0.28f, 0.11f), Quaternion.identity, mats.carMainPaint, false);
            var forearmL = new GameObject("LeftForearmPivot").transform;
            forearmL.SetParent(armL, false);
            forearmL.localPosition = new Vector3(0f, -0.28f, 0f);
            ctrl.leftForearmPivot = forearmL;
            CreateBox(forearmL, "LowerArmL", new Vector3(0f, -0.13f, 0f), new Vector3(0.095f, 0.26f, 0.095f), Quaternion.identity, mats.npcSuit, false);
            CreateBox(forearmL, "GloveL", new Vector3(0f, -0.28f, 0f), new Vector3(0.085f, 0.09f, 0.10f), Quaternion.identity, mats.curbRed, false);

            // Tay phải
            var armR = new GameObject("RightArmPivot").transform;
            armR.SetParent(torso, false);
            armR.localPosition = new Vector3(0.26f, 0.44f, 0f);
            ctrl.rightArmPivot = armR;
            CreateBox(armR, "UpperArmR", new Vector3(0f, -0.14f, 0f), new Vector3(0.11f, 0.28f, 0.11f), Quaternion.identity, mats.carMainPaint, false);
            var forearmR = new GameObject("RightForearmPivot").transform;
            forearmR.SetParent(armR, false);
            forearmR.localPosition = new Vector3(0f, -0.28f, 0f);
            ctrl.rightForearmPivot = forearmR;
            CreateBox(forearmR, "LowerArmR", new Vector3(0f, -0.13f, 0f), new Vector3(0.095f, 0.26f, 0.095f), Quaternion.identity, mats.npcSuit, false);
            CreateBox(forearmR, "GloveR", new Vector3(0f, -0.28f, 0f), new Vector3(0.085f, 0.09f, 0.10f), Quaternion.identity, mats.curbRed, false);

            // Chân trái
            var legL = new GameObject("LeftLegPivot").transform;
            legL.SetParent(hips, false);
            legL.localPosition = new Vector3(-0.10f, -0.06f, 0f);
            ctrl.leftLegPivot = legL;
            CreateBox(legL, "ThighL", new Vector3(0f, -0.21f, 0f), new Vector3(0.14f, 0.42f, 0.15f), Quaternion.identity, mats.interiorDark, false);
            var shinL = new GameObject("LeftShinPivot").transform;
            shinL.SetParent(legL, false);
            shinL.localPosition = new Vector3(0f, -0.42f, 0f);
            ctrl.leftShinPivot = shinL;
            CreateBox(shinL, "CalfL", new Vector3(0f, -0.20f, 0f), new Vector3(0.115f, 0.40f, 0.125f), Quaternion.identity, mats.interiorDark, false);
            CreateBox(shinL, "ShoeL", new Vector3(0f, -0.41f, 0.04f), new Vector3(0.12f, 0.08f, 0.22f), Quaternion.identity, mats.curbRed, false);

            // Chân phải
            var legR = new GameObject("RightLegPivot").transform;
            legR.SetParent(hips, false);
            legR.localPosition = new Vector3(0.10f, -0.06f, 0f);
            ctrl.rightLegPivot = legR;
            CreateBox(legR, "ThighR", new Vector3(0f, -0.21f, 0f), new Vector3(0.14f, 0.42f, 0.15f), Quaternion.identity, mats.interiorDark, false);
            var shinR = new GameObject("RightShinPivot").transform;
            shinR.SetParent(legR, false);
            shinR.localPosition = new Vector3(0f, -0.42f, 0f);
            ctrl.rightShinPivot = shinR;
            CreateBox(shinR, "CalfR", new Vector3(0f, -0.20f, 0f), new Vector3(0.115f, 0.40f, 0.125f), Quaternion.identity, mats.interiorDark, false);
            CreateBox(shinR, "ShoeR", new Vector3(0f, -0.41f, 0.04f), new Vector3(0.12f, 0.08f, 0.22f), Quaternion.identity, mats.curbRed, false);

            return ctrl;
        }

        static GameObject CreateBox(Transform parent, string name, Vector3 localPos, Vector3 size, Quaternion localRot, Material mat, bool withCollider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = size;
            if (!withCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        static Transform FindChildRecursive(Transform root, string targetName)
        {
            if (root.name == targetName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var r = FindChildRecursive(root.GetChild(i), targetName);
                if (r != null) return r;
            }
            return null;
        }

        static Bounds GetAccurateBoundsInSpace(Transform target, Transform spaceRoot)
        {
            var mfs = target.GetComponentsInChildren<MeshFilter>(true);
            Matrix4x4 worldToSpace = spaceRoot.worldToLocalMatrix;
            Bounds b = new Bounds();
            bool init = false;
            foreach (var mf in mfs)
            {
                if (mf.sharedMesh == null) continue;
                Matrix4x4 m = worldToSpace * mf.transform.localToWorldMatrix;
                Bounds mb = mf.sharedMesh.bounds;
                Vector3 c = mb.center;
                Vector3 e = mb.extents;
                for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 pt = m.MultiplyPoint3x4(c + Vector3.Scale(e, new Vector3(sx, sy, sz)));
                    if (!init) { b = new Bounds(pt, Vector3.zero); init = true; }
                    else b.Encapsulate(pt);
                }
            }
            return init ? b : new Bounds(spaceRoot.InverseTransformPoint(target.position), Vector3.zero);
        }

        static void RegisterBuildScene(string path)
        {
            var scenes = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(path, true) };
            foreach (var s in EditorBuildSettings.scenes)
                if (s.path != path) scenes.Add(s);
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }

    [InitializeOnLoad]
    static class VRacingAutoSetup
    {
        static VRacingAutoSetup()
        {
            EditorApplication.delayCall += TryAutoBuildOnce;
        }

        static void TryAutoBuildOnce()
        {
            if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) return;
            const string k_V12Flag = "VRRacing_SceneV12_All3Polish";
            if (File.Exists("Assets/_Project/Scenes/VRRacingMain.unity") && EditorPrefs.GetBool(k_V12Flag, false))
                return;

            VRacingSceneBuilder.BuildFullScene();
            EditorPrefs.SetBool(k_V12Flag, true);
            Debug.Log("[VRRacing] Đã hoàn thiện cả 3 gói nâng cấp: Ground mở rộng + Biển cua & Đèn xuất phát + Gương chiếu hậu + Tia lửa/Nitro + Minimap 8 xe + Bảng xếp hạng.");
        }
    }
}
