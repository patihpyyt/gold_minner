using System;
using System.Collections.Generic;
using System.IO;
using TambangEmas;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TambangEmas.Editor
{
    [InitializeOnLoad]
    public static class TambangEmasSetup
    {
        private const string SetupPrefKey = "TambangEmas_SetupDone_v11";
        private const string MapFbxPath = "Assets/UI/Untitled.fbx";
        private const string RigFbxPath = "Assets/Animations/Miner_Player_Rig.fbx";
        private const string AnimatorControllerPath = "Assets/SourceFiles/StarterAssets/ThirdPersonController/Character/Animations/StarterAssetsThirdPerson.controller";
        private const string SketchfabTexFolder = "Assets/Textures/Sketchfab";
        private const string TargetScenePath = "Assets/Scenes/GetStarted_Scene.unity";

        static TambangEmasSetup()
        {
            EditorApplication.delayCall += RunAutoOnce;
        }

        private static void RunAutoOnce()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;

            if (EditorPrefs.GetBool(SetupPrefKey, false))
                return;

            if (!File.Exists(MapFbxPath))
                return;

            EditorPrefs.SetBool(SetupPrefKey, true);
            RunSetup();
        }

        [MenuItem("Tools/Tambang Emas/Fix Map, Lights, Colors && Setup Player")]
        public static void RunSetup()
        {
            Debug.Log("[TambangEmasSetup] Starting setup v4 (clean 1:1 Player_Penambang wrapper + colors + lights)...");

            CleanupOldTempAssets();
            ConfigureSketchfabTextures();
            ConfigureRigImporter();
            ConfigureMapImporter();

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.path != TargetScenePath && File.Exists(TargetScenePath))
            {
                activeScene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);
            }

            GameObject oldSpawned = GameObject.Find("PlayerMiner");
            if (oldSpawned != null) UnityEngine.Object.DestroyImmediate(oldSpawned);
            GameObject oldPlayer = GameObject.Find("Player_Penambang");
            if (oldPlayer != null) UnityEngine.Object.DestroyImmediate(oldPlayer);

            GameObject mapRoot = EnsureMapInScene();
            if (mapRoot == null)
            {
                Debug.LogError("[TambangEmasSetup] Could not find or instantiate Assets/UI/Untitled.fbx!");
                return;
            }

            // Unpack Untitled cleanly so we can reparent Karakter_Pegawai_Penambang under a clean 1:1 Player_Penambang root
            if (PrefabUtility.IsPartOfPrefabInstance(mapRoot))
            {
                PrefabUtility.UnpackPrefabInstance(mapRoot, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            }

            FixAllMaterials(mapRoot);
            FixSceneLights(mapRoot);
            DisableImportedCameras(mapRoot);
            AddEnvironmentColliders(mapRoot);
            SetupUserMinerCharacter(mapRoot);
            SetupLiftSystem();
            SetupPickaxeAndWorkshop();
            SetupOfficeMedkits();
            SetupBossNpc();
            SetupEllipticalBook();

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();

            Debug.Log("[TambangEmasSetup] Setup v4 complete! Switch to Game tab and press Play.");
        }

        private static void CleanupOldTempAssets()
        {
            if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("Assets/Models/Miner_Player.fbx") != null)
                AssetDatabase.DeleteAsset("Assets/Models/Miner_Player.fbx");
            if (AssetDatabase.IsValidFolder("Assets/Textures/MinerPlayer"))
                AssetDatabase.DeleteAsset("Assets/Textures/MinerPlayer");
            if (AssetDatabase.IsValidFolder("Assets/Tutorials"))
                AssetDatabase.DeleteAsset("Assets/Tutorials");
        }

        private static void EnsureAssetFolder(string folderPath)
        {
            string[] parts = folderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }

        private static void ConfigureSketchfabTextures()
        {
            if (!Directory.Exists(SketchfabTexFolder)) return;
            AssetDatabase.Refresh();
            foreach (string file in Directory.GetFiles(SketchfabTexFolder))
            {
                if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                string assetPath = file.Replace("\\", "/");
                var ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (ti != null)
                {
                    bool dirty = false;
                    if (ti.textureType != TextureImporterType.Default)
                    {
                        ti.textureType = TextureImporterType.Default;
                        dirty = true;
                    }
                    if (!ti.sRGBTexture)
                    {
                        ti.sRGBTexture = true;
                        dirty = true;
                    }
                    if (dirty) ti.SaveAndReimport();
                }
            }
        }

        private static void ConfigureRigImporter()
        {
            var importer = AssetImporter.GetAtPath(RigFbxPath) as ModelImporter;
            if (importer == null) return;

            bool changed = false;
            if (importer.animationType != ModelImporterAnimationType.Human)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                changed = true;
            }
            if (changed) importer.SaveAndReimport();
        }

        private static void ConfigureMapImporter()
        {
            var importer = AssetImporter.GetAtPath(MapFbxPath) as ModelImporter;
            if (importer == null) return;

            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            importer.useSRGBMaterialColor = true;
            importer.SaveAndReimport();
        }

        private static GameObject EnsureMapInScene()
        {
            GameObject mapRoot = GameObject.Find("Untitled");
            if (mapRoot != null)
            {
                UnityEngine.Object.DestroyImmediate(mapRoot);
            }

            AssetDatabase.ImportAsset(MapFbxPath, ImportAssetOptions.ForceUpdate);
            GameObject mapAsset = AssetDatabase.LoadAssetAtPath<GameObject>(MapFbxPath);
            if (mapAsset == null) return null;

            var instance = PrefabUtility.InstantiatePrefab(mapAsset) as GameObject;
            if (instance != null)
            {
                instance.name = "Untitled";
                instance.transform.position = Vector3.zero;
                instance.transform.rotation = Quaternion.identity;
                instance.transform.localScale = Vector3.one;
            }
            return instance;
        }

        private static void FixAllMaterials(GameObject mapRoot)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return;

            string matFolder = "Assets/Materials/TambangEmas";
            EnsureAssetFolder(matFolder);

            var colorOverrides = new Dictionary<string, (Color color, float metallic, float smoothness, Color? emission, bool transparent)>
            {
                { "Mat_Surface_Terrain", (new Color(0.24f, 0.34f, 0.14f, 1f), 0.0f, 0.12f, null, false) },
                { "Mat_Dirt_Path", (new Color(0.42f, 0.31f, 0.20f, 1f), 0.0f, 0.10f, null, false) },
                { "Mat_Quarry_Rock", (new Color(0.40f, 0.36f, 0.32f, 1f), 0.0f, 0.15f, null, false) },
                { "Mat_Pine_Foliage", (new Color(0.14f, 0.32f, 0.11f, 1f), 0.0f, 0.15f, null, false) },
                { "Mat_Pine_Trunk", (new Color(0.32f, 0.20f, 0.10f, 1f), 0.0f, 0.15f, null, false) },
                { "Mat_Wood_Plank", (new Color(0.48f, 0.31f, 0.16f, 1f), 0.0f, 0.18f, null, false) },
                { "Mat_Wood_Timber", (new Color(0.32f, 0.20f, 0.10f, 1f), 0.0f, 0.18f, null, false) },
                { "Mat_Corrugated_Tin", (new Color(0.52f, 0.56f, 0.60f, 1f), 0.70f, 0.52f, null, false) },
                { "Mat_Forged_Iron", (new Color(0.24f, 0.26f, 0.28f, 1f), 0.80f, 0.55f, null, false) },
                { "Mat_Drum_Blue", (new Color(0.18f, 0.42f, 0.68f, 1f), 0.65f, 0.55f, null, false) },
                { "Mat_Hazard_Yellow", (new Color(0.95f, 0.72f, 0.06f, 1f), 0.05f, 0.50f, null, false) },
                { "Mat_Industrial_Yellow_Rail", (new Color(0.96f, 0.72f, 0.08f, 1f), 0.10f, 0.52f, null, false) },
                { "Mat_Dark_Trim", (new Color(0.14f, 0.14f, 0.16f, 1f), 0.20f, 0.45f, null, false) },
                { "Mat_Sandbag", (new Color(0.68f, 0.60f, 0.44f, 1f), 0.0f, 0.10f, null, false) },
                { "Mat_Lever_Red", (new Color(0.84f, 0.16f, 0.14f, 1f), 0.10f, 0.55f, null, false) },
                { "Mat_Site_Office_Wall", (new Color(0.36f, 0.42f, 0.46f, 1f), 0.30f, 0.40f, null, false) },
                { "Mat_Silo_Concrete", (new Color(0.58f, 0.56f, 0.53f, 1f), 0.0f, 0.15f, null, false) },
                { "Mat_Plant_Concrete_Pad", (new Color(0.42f, 0.40f, 0.38f, 1f), 0.0f, 0.15f, null, false) },
                { "Mat_Rust_Steel_Frame", (new Color(0.38f, 0.24f, 0.16f, 1f), 0.68f, 0.38f, null, false) },
                { "Mat_Dark_Steel_Beam", (new Color(0.22f, 0.24f, 0.26f, 1f), 0.75f, 0.45f, null, false) },
                { "Mat_Silver_Process_Pipe", (new Color(0.75f, 0.78f, 0.82f, 1f), 0.88f, 0.68f, null, false) },
                { "Mat_Steel_Grating", (new Color(0.28f, 0.30f, 0.33f, 1f), 0.72f, 0.42f, null, false) },
                { "Mat_Blueprint_Paper", (new Color(0.85f, 0.88f, 0.92f, 1f), 0.0f, 0.20f, null, false) },
                { "Mat_L1_Floor", (new Color(0.38f, 0.29f, 0.21f, 1f), 0.0f, 0.12f, null, false) },
                { "Mat_L1_Wall", (new Color(0.35f, 0.27f, 0.19f, 1f), 0.0f, 0.12f, null, false) },
                { "Mat_L2_Floor", (new Color(0.22f, 0.23f, 0.26f, 1f), 0.0f, 0.14f, null, false) },
                { "Mat_L2_Wall", (new Color(0.19f, 0.20f, 0.23f, 1f), 0.0f, 0.14f, null, false) },
                { "Mat_L3_Floor", (new Color(0.14f, 0.15f, 0.19f, 1f), 0.0f, 0.18f, null, false) },
                { "Mat_L3_Wall", (new Color(0.13f, 0.14f, 0.18f, 1f), 0.0f, 0.18f, null, false) },
                { "Mat_Gold_Vein_Rich", (new Color(1.0f, 0.78f, 0.12f, 1f), 0.95f, 0.80f, new Color(0.8f, 0.58f, 0.08f), false) },
                { "Mat_Core_Gold_Expensive", (new Color(1.0f, 0.84f, 0.20f, 1f), 0.90f, 0.88f, new Color(1.0f, 0.78f, 0.15f) * 1.4f, false) },
                { "Mat_Crystal_L3_Blue", (new Color(0.18f, 0.72f, 0.98f, 1f), 0.20f, 0.85f, new Color(0.15f, 0.68f, 1.0f) * 1.2f, false) },
                { "Mat_Crystal_L3_Red", (new Color(0.98f, 0.22f, 0.32f, 1f), 0.20f, 0.85f, new Color(1.0f, 0.18f, 0.28f) * 1.2f, false) },
                { "Mat_Office_Glass", (new Color(0.65f, 0.84f, 0.92f, 0.32f), 0.0f, 0.92f, null, true) },
                { "Mat_Danger_Zone", (new Color(0.95f, 0.15f, 0.10f, 0.55f), 0.0f, 0.30f, new Color(0.9f, 0.12f, 0.08f) * 0.8f, true) },
                { "Mat_Floodlight_Lens", (new Color(1.0f, 0.96f, 0.85f, 1f), 0.0f, 0.8f, new Color(1.0f, 0.92f, 0.75f) * 1.5f, false) },
                { "Mat_WorkLamp_Glow", (new Color(1.0f, 0.94f, 0.78f, 1f), 0.0f, 0.8f, new Color(1.0f, 0.88f, 0.62f) * 1.4f, false) },
                { "Mat_Plant_Lamp_Glow", (new Color(1.0f, 0.94f, 0.80f, 1f), 0.0f, 0.8f, new Color(1.0f, 0.88f, 0.65f) * 1.4f, false) },
                { "Mat_Button_Green", (new Color(0.15f, 0.95f, 0.30f, 1f), 0.0f, 0.7f, new Color(0.2f, 1.0f, 0.35f) * 1.2f, false) },
                { "Mat_Glow_L1_Yellow", (new Color(1.0f, 0.85f, 0.35f, 1f), 0.0f, 0.8f, new Color(1.0f, 0.80f, 0.25f) * 1.4f, false) },
                { "Mat_Glow_L2_Orange", (new Color(1.0f, 0.55f, 0.15f, 1f), 0.0f, 0.8f, new Color(1.0f, 0.45f, 0.10f) * 1.4f, false) },
                { "Mat_Glow_L3_Blue", (new Color(0.25f, 0.78f, 1.0f, 1f), 0.0f, 0.8f, new Color(0.20f, 0.72f, 1.0f) * 1.4f, false) },
            };

            var sketchfabTexMap = new Dictionary<string, string>
            {
                { "Ch17_body", "Image_0.006.png" },
                { "Ch17_hair", "Image_3.004.png" },
                { "civ_refineryofficials_arms1_skin_diff", "Image_0.001.png" },
                { "civ_refineryofficials_arms1_skin_diff_0", "Image_0.001.png" },
                { "civ_refineryofficials_eye_diff", "Image_16.002.png" },
                { "civ_refineryofficials_eye_diff_0", "Image_16.002.png" },
                { "civ_refineryofficials_hardhat_diff", "Image_9.002.png" },
                { "civ_refineryofficials_hardhat_diff_0", "Image_9.002.png" },
                { "civ_refineryofficials_head2_skin_diff", "Image_3.001.png" },
                { "civ_refineryofficials_head2_skin_diff_0", "Image_3.001.png" },
                { "civ_refineryofficials_jacket_mat_diff", "Image_7.002.png" },
                { "civ_refineryofficials_jacket_mat_diff_0", "Image_7.002.png" },
                { "civ_refineryofficials_shirt_mat_diff", "Image_5.003.png" },
                { "civ_refineryofficials_shirt_mat_diff_0", "Image_5.003.png" },
                { "civ_refineryofficials_shoe_mat_diff", "Image_11.002.png" },
                { "civ_refineryofficials_shoe_mat_diff_0", "Image_11.002.png" },
                { "civ_refineryofficials_trousers_mat_diff", "Image_14.002.png" },
                { "civ_refineryofficials_trousers_mat_diff_0", "Image_14.002.png" },
                { "exp1.001", "Image_1.004.jpg" },
                { "liftbase", "Image_0.008.jpg" },
                { "liftdoor", "Image_32.png" },
                { "M_Metal", "Image_0.002.jpg" },
                { "M_Wood", "Image_3.002.jpg" },
                { "material.001", "Image_0.004.jpg" },
                { "mirror", "Image_1.009.png" },
                { "pannel", "Image_7.001.png" },
                { "POSTER1", "Image_4.002.png" },
                { "poster2", "Image_5.002.png" },
                { "poster3", "Image_2.006.png" },
                { "poster4", "Image_3.006.png" },
                { "rod.002", "Image_6.001.png" },
            };

            var matCache = new Dictionary<string, Material>();
            // Apply across all renderers in scene (including reparented player!)
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
            {
                var shared = r.sharedMaterials;
                bool modified = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    Material srcMat = shared[i];
                    if (srcMat == null) continue;

                    string cleanName = srcMat.name.Replace(" (Instance)", "").Trim();
                    if (colorOverrides.TryGetValue(cleanName, out var spec))
                    {
                        if (!matCache.TryGetValue(cleanName, out Material dstMat))
                        {
                            string matPath = $"{matFolder}/{cleanName}.mat";
                            dstMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                            if (dstMat == null)
                            {
                                dstMat = new Material(urpLit);
                                AssetDatabase.CreateAsset(dstMat, matPath);
                            }
                            else if (dstMat.shader != urpLit)
                            {
                                dstMat.shader = urpLit;
                            }

                            dstMat.SetColor("_BaseColor", spec.color);
                            dstMat.SetFloat("_Metallic", spec.metallic);
                            dstMat.SetFloat("_Smoothness", spec.smoothness);

                            if (spec.transparent)
                            {
                                dstMat.SetFloat("_Surface", 1f);
                                dstMat.SetFloat("_Blend", 0f);
                                dstMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                                dstMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                                dstMat.SetInt("_ZWrite", 0);
                                dstMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                                dstMat.renderQueue = 3000;
                            }
                            else
                            {
                                dstMat.SetFloat("_Surface", 0f);
                                dstMat.SetInt("_ZWrite", 1);
                                dstMat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                                dstMat.renderQueue = -1;
                            }

                            if (spec.emission.HasValue)
                            {
                                dstMat.EnableKeyword("_EMISSION");
                                dstMat.SetColor("_EmissionColor", spec.emission.Value);
                            }
                            else
                            {
                                dstMat.DisableKeyword("_EMISSION");
                            }

                            EditorUtility.SetDirty(dstMat);
                            matCache[cleanName] = dstMat;
                        }

                        shared[i] = dstMat;
                        modified = true;
                    }
                    else if (sketchfabTexMap.TryGetValue(cleanName, out string texFile))
                    {
                        if (!matCache.TryGetValue(cleanName, out Material dstMat))
                        {
                            string safeAssetName = cleanName.Replace(":", "_");
                            string matPath = $"{matFolder}/{safeAssetName}.mat";
                            dstMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                            if (dstMat == null)
                            {
                                dstMat = new Material(urpLit);
                                AssetDatabase.CreateAsset(dstMat, matPath);
                            }
                            else if (dstMat.shader != urpLit)
                            {
                                dstMat.shader = urpLit;
                            }

                            string texPath = $"{SketchfabTexFolder}/{texFile}";
                            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                            if (tex != null)
                            {
                                dstMat.SetTexture("_BaseMap", tex);
                                dstMat.SetColor("_BaseColor", Color.white);
                            }
                            dstMat.SetFloat("_Metallic", cleanName == "M_Metal" ? 0.8f : 0.05f);
                            dstMat.SetFloat("_Smoothness", cleanName == "M_Metal" ? 0.55f : 0.25f);
                            EditorUtility.SetDirty(dstMat);
                            matCache[cleanName] = dstMat;
                        }

                        shared[i] = dstMat;
                        modified = true;
                    }
                }
                if (modified)
                {
                    r.sharedMaterials = shared;
                }
            }
        }

        private static void FixSceneLights(GameObject mapRoot)
        {
            GameObject dirLightObj = GameObject.Find("Directional Light");
            if (dirLightObj != null)
            {
                var dl = dirLightObj.GetComponent<Light>();
                if (dl != null)
                {
                    dl.enabled = true;
                    dl.type = LightType.Directional;
                    dl.intensity = 1.15f;
                    dl.color = new Color(1.0f, 0.95f, 0.86f);
                    dl.shadows = LightShadows.Soft;
                }
            }

            foreach (var l in mapRoot.GetComponentsInChildren<Light>(true))
            {
                if (l.type == LightType.Directional)
                {
                    l.gameObject.SetActive(false);
                    continue;
                }

                l.shadows = LightShadows.None;
                string n = l.gameObject.name;
                if (n.Contains("Sorot") || n.Contains("Pabrik"))
                {
                    l.intensity = 3.0f;
                    l.range = 18f;
                }
                else if (n.Contains("Kantor") || n.Contains("Bengkel"))
                {
                    l.intensity = 2.2f;
                    l.range = 11f;
                }
                else if (n.Contains("Lentera"))
                {
                    l.intensity = 3.0f;
                    l.range = 14f;
                }
                else
                {
                    l.intensity = 1.5f;
                    l.range = 8f;
                }
            }

            RenderSettings.ambientIntensity = 0.65f;
        }

        private static void DisableImportedCameras(GameObject mapRoot)
        {
            foreach (var cam in mapRoot.GetComponentsInChildren<Camera>(true))
            {
                cam.enabled = false;
                cam.gameObject.SetActive(false);
            }
        }

        private static void AddEnvironmentColliders(GameObject mapRoot)
        {
            Transform playerChar = FindDeepChild(mapRoot.transform, "Karakter_Pegawai_Penambang");
            Transform bosChar = FindDeepChild(mapRoot.transform, "Karakter_Bos_Mandor_NPC");

            foreach (var mf in mapRoot.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                if (playerChar != null && mf.transform.IsChildOf(playerChar)) continue;
                if (bosChar != null && mf.transform.IsChildOf(bosChar)) continue;

                string n = mf.gameObject.name;
                if (n.Contains("ZonaBahaya") || n.Contains("Cam_") || n.Contains("Kabel_")) continue;

                if (mf.GetComponent<Collider>() == null)
                {
                    mf.gameObject.AddComponent<MeshCollider>();
                }
            }

            if (bosChar != null && bosChar.GetComponent<Collider>() == null)
            {
                var cap = bosChar.gameObject.AddComponent<CapsuleCollider>();
                cap.height = 1.8f;
                cap.radius = 0.35f;
                cap.center = new Vector3(0f, 0.9f, 0f);
            }
        }

        private static void SetupUserMinerCharacter(GameObject mapRoot)
        {
            // Find user's Karakter_Pegawai_Penambang anywhere in scene
            Transform minerT = FindDeepChild(mapRoot.transform, "Karakter_Pegawai_Penambang");
            GameObject existingPlayerRoot = GameObject.Find("Player_Penambang");
            if (minerT == null && existingPlayerRoot != null)
            {
                minerT = FindDeepChild(existingPlayerRoot.transform, "Karakter_Pegawai_Penambang");
            }
            if (minerT == null)
            {
                Debug.LogError("[TambangEmasSetup] Karakter_Pegawai_Penambang tidak ditemukan!");
                return;
            }

            // Strip PlayerMinerController FIRST, then CharacterController from minerT & its children (fixing RequireComponent dependency!)
            foreach (var oldCtrl in minerT.GetComponentsInChildren<PlayerMinerController>(true))
                UnityEngine.Object.DestroyImmediate(oldCtrl);
            foreach (var oldCc in minerT.GetComponentsInChildren<CharacterController>(true))
                UnityEngine.Object.DestroyImmediate(oldCc);

            if (existingPlayerRoot == null)
            {
                existingPlayerRoot = new GameObject("Player_Penambang");
            }
            // Put Player_Penambang on Layer 2 (Ignore Raycast) BEFORE raycasting ground so it never hits itself!
            SetLayerRecursively(existingPlayerRoot, 2);
            SetLayerRecursively(minerT.gameObject, 2);

            // Compute ground-aligned position from Y=8 downward onto Default layer surface yard
            Vector3 worldPos = minerT.position;
            if (Physics.Raycast(new Vector3(worldPos.x, 8.0f, worldPos.z), Vector3.down, out RaycastHit hit, 20f, 1 << 0))
            {
                worldPos.y = hit.point.y + 0.04f;
            }
            else
            {
                worldPos.y = 0.08f;
            }
            existingPlayerRoot.tag = "Player";
            existingPlayerRoot.transform.position = worldPos;
            existingPlayerRoot.transform.rotation = Quaternion.Euler(0f, -70f, 0f);
            existingPlayerRoot.transform.localScale = Vector3.one;

            // Reparent Karakter_Pegawai_Penambang under Player_Penambang with clean upright facing (+Z forward)
            Vector3 origLocalScale = minerT.localScale;
            minerT.SetParent(existingPlayerRoot.transform, false);
            minerT.gameObject.SetActive(true);
            minerT.localPosition = Vector3.zero;
            minerT.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            minerT.localScale = origLocalScale;

            // Ensure CharacterController on clean 1:1 Player_Penambang root (true 1.78m human capsule!)
            var cc = existingPlayerRoot.GetComponent<CharacterController>();
            if (cc == null) cc = existingPlayerRoot.AddComponent<CharacterController>();
            cc.height = 1.78f;
            cc.radius = 0.28f;
            cc.center = new Vector3(0f, 0.90f, 0f);
            cc.stepOffset = 0.30f;
            cc.skinWidth = 0.04f;
            cc.slopeLimit = 45f;

            // Configure Animator on RootNode (direct parent of Object_4.002) using Humanoid Avatar from Miner_Player_Rig.fbx
            Transform rootNode = FindDeepChild(minerT, "RootNode");
            Animator anim = null;
            if (rootNode != null)
            {
                anim = rootNode.GetComponent<Animator>();
                if (anim == null) anim = rootNode.gameObject.AddComponent<Animator>();

                Avatar rigAvatar = null;
                foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(RigFbxPath))
                {
                    if (asset is Avatar av)
                    {
                        rigAvatar = av;
                        break;
                    }
                }
                var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AnimatorControllerPath);
                if (rigAvatar != null && controller != null)
                {
                    anim.avatar = rigAvatar;
                    anim.runtimeAnimatorController = controller;
                    anim.applyRootMotion = false;
                }
                if (rootNode.GetComponent<PlayerAnimationReceiver>() == null)
                {
                    rootNode.gameObject.AddComponent<PlayerAnimationReceiver>();
                }
            }

            // Ensure active Main Camera positioned cleanly behind Player_Penambang
            Camera mainCam = null;
            GameObject mainCamObj = GameObject.FindGameObjectWithTag("MainCamera");
            if (mainCamObj != null && !mainCamObj.transform.IsChildOf(mapRoot.transform))
            {
                mainCam = mainCamObj.GetComponent<Camera>();
            }
            if (mainCam == null)
            {
                GameObject camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                mainCam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            mainCam.enabled = true;
            mainCam.gameObject.SetActive(true);
            mainCam.transform.position = existingPlayerRoot.transform.position - existingPlayerRoot.transform.forward * 4.2f + Vector3.up * 2.4f;
            mainCam.transform.LookAt(existingPlayerRoot.transform.position + Vector3.up * 1.55f);

            var ctrl = existingPlayerRoot.GetComponent<PlayerMinerController>();
            if (ctrl == null) ctrl = existingPlayerRoot.AddComponent<PlayerMinerController>();
            ctrl.cameraTransform = mainCam.transform;
            ctrl.characterAnimator = anim;

            var rends = minerT.GetComponentsInChildren<Renderer>(true);
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                foreach (var r in rends) b.Encapsulate(r.bounds);
                Debug.Log($"[TambangEmasSetup] Player bounds: center={b.center}, size={b.size}");
            }
            Debug.Log($"[TambangEmasSetup] Player_Penambang ready at {existingPlayerRoot.transform.position}, CC height={cc.height}, radius={cc.radius}");
        }

        private static void SetupLiftSystem()
        {
            GameObject oldMgr = GameObject.Find("Lift_System_Controller");
            if (oldMgr != null) UnityEngine.Object.DestroyImmediate(oldMgr);

            GameObject mgr = new GameObject("Lift_System_Controller");
            mgr.AddComponent<LiftElevatorSystem>();
            Debug.Log("[TambangEmasSetup] Lift_System_Controller configured (lever [E], doors closed-to-open, L0->L1->L2->L3->L0).");
        }

        [MenuItem("Tools/Tambang Emas/Setup Alat Gali Gubuk && Tukar Emas Bengkel")]
        public static void SetupPickaxeAndWorkshop()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.path != TargetScenePath && File.Exists(TargetScenePath))
            {
                activeScene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);
            }

            var holder = UnityEngine.Object.FindAnyObjectByType<PickaxeHolder>();
            var gubuk = GameObject.Find("Pos_Mandor_Gubuk");
            var bengkel = GameObject.Find("Tempat_Kerja_Bengkel_Tambang");
            var goldMgr = UnityEngine.Object.FindAnyObjectByType<GoldDigManager>();

            if (holder != null)
            {
                holder.startEquipped = false;
                if (holder.pickaxe == null)
                {
                    var pGo = GameObject.Find("Beliung_Pickaxe_Pemain");
                    if (pGo != null) holder.pickaxe = pGo.transform;
                }

                if (holder.pickaxe != null)
                {
                    foreach (var col in holder.pickaxe.GetComponentsInChildren<Collider>(true))
                    {
                        col.enabled = false;
                        EditorUtility.SetDirty(col);
                    }

                    Vector3 targetFloor = new Vector3(6.25f, 0.18f, 5.05f);
                    if (Physics.Raycast(new Vector3(targetFloor.x, 1.8f, targetFloor.z), Vector3.down, out RaycastHit hit, 3.0f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                        targetFloor = hit.point;

                    Bounds b = new Bounds(holder.pickaxe.position, Vector3.zero);
                    bool has = false;
                    foreach (var r in holder.pickaxe.GetComponentsInChildren<Renderer>(true))
                    {
                        if (!has) { b = r.bounds; has = true; }
                        else b.Encapsulate(r.bounds);
                    }
                    Vector3 desiredCenter = targetFloor + Vector3.up * 0.88f;
                    if (has && b.size.sqrMagnitude > 0.0001f)
                        holder.pickaxe.position += (desiredCenter - b.center);
                    else
                        holder.pickaxe.position = desiredCenter;

                    EditorUtility.SetDirty(holder.pickaxe);
                }

                var pickup = holder.GetComponent<PickaxePickup>();
                if (pickup == null) pickup = holder.gameObject.AddComponent<PickaxePickup>();
                pickup.pickaxeHolder = holder;
                pickup.pickaxeVisual = holder.pickaxe;
                pickup.gubukAnchor = gubuk != null ? gubuk.transform : null;

                EditorUtility.SetDirty(holder);
                EditorUtility.SetDirty(pickup);
            }

            if (goldMgr != null)
            {
                if (holder != null) goldMgr.pickaxeHolder = holder;
                if (bengkel != null) goldMgr.workshopTransform = bengkel.transform;
                EditorUtility.SetDirty(goldMgr);
            }

            var jdr = UnityEngine.Object.FindAnyObjectByType<JurangDeathRestart>();
            if (jdr != null)
            {
                jdr.instantDropDepth = 0.95f;
                EditorUtility.SetDirty(jdr);
            }

            SetupOfficeMedkits();

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();

            Debug.Log($"[TambangEmasSetup] PickaxePickup at Pos_Mandor_Gubuk & workshop exchange at Tempat_Kerja_Bengkel_Tambang configured. holder={(holder != null)}, pickaxe={(holder != null && holder.pickaxe != null ? holder.pickaxe.position.ToString("F2") : "null")}, bengkel={(bengkel != null)}");
        }

        [MenuItem("Tools/Tambang Emas/Setup 5 Medkit Kantor Proyek")]
        public static void SetupOfficeMedkits()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.path != TargetScenePath && File.Exists(TargetScenePath))
            {
                activeScene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);
            }

            GameObject oldRoot = GameObject.Find("Medkits_Kantor_Proyek");
            if (oldRoot != null) UnityEngine.Object.DestroyImmediate(oldRoot);

            GameObject kantor = GameObject.Find("Bangunan_Kantor_Proyek");
            GameObject root = new GameObject("Medkits_Kantor_Proyek");
            var sys = root.AddComponent<MedkitPickupSystem>();
            sys.officeBuilding = kantor != null ? kantor.transform : null;
            sys.medkits.Clear();

            string matFolder = "Assets/Materials/TambangEmas";
            EnsureAssetFolder(matFolder);
            Material whiteMat = EnsureMedkitMat($"{matFolder}/Mat_Medkit_White.mat", new Color(0.95f, 0.96f, 0.98f, 1f), 0.45f, null);
            Material redMat = EnsureMedkitMat($"{matFolder}/Mat_Medkit_RedCross.mat", new Color(0.90f, 0.14f, 0.16f, 1f), 0.35f, new Color(0.90f, 0.14f, 0.16f, 1f) * 0.65f);
            Material handleMat = EnsureMedkitMat($"{matFolder}/Mat_Medkit_Handle.mat", new Color(0.18f, 0.20f, 0.22f, 1f), 0.30f, null);

            for (int i = 0; i < MedkitPickupSystem.TotalOfficeMedkits; i++)
            {
                Vector3 probe = MedkitPickupSystem.DefaultOfficeSpots[i];
                Vector3 groundPos = probe;
                if (Physics.Raycast(new Vector3(probe.x, 2.0f, probe.z), Vector3.down, out RaycastHit hit, 3.0f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                {
                    groundPos = hit.point;
                }

                GameObject mk = MedkitPickupSystem.CreateMedkitVisual($"Medkit_Kantor_{i + 1}", groundPos, root.transform, whiteMat, redMat, handleMat);
                sys.medkits.Add(mk.transform);
                Debug.Log($"[TambangEmasSetup] Placed Medkit_{i + 1} at {groundPos:F3}");
            }

            EditorUtility.SetDirty(sys);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/Tambang Emas/Setup Bos NPC (Gabung Object_49..73)")]
        public static void SetupBossNpc()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.path != TargetScenePath && File.Exists(TargetScenePath))
            {
                activeScene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);
            }

            GameObject karakterRig = GameObject.Find("Karakter_Bos_Mandor_NPC");
            Vector3 bosPos = karakterRig != null ? karakterRig.transform.position : new Vector3(3.9f, 0f, 4.4f);

            GameObject bosRoot = GameObject.Find("Bos_Mandor_NPC");
            if (bosRoot == null)
            {
                bosRoot = new GameObject("Bos_Mandor_NPC");
                bosRoot.transform.position = bosPos;
                bosRoot.transform.rotation = Quaternion.identity;
                bosRoot.transform.localScale = Vector3.one;
            }
            else
            {
                // Pastikan rotasi root sementara identity sebelum reparent dengan worldPositionStays=true
                bosRoot.transform.position = bosPos;
                bosRoot.transform.rotation = Quaternion.identity;
                bosRoot.transform.localScale = Vector3.one;
            }

            if (karakterRig != null)
            {
                var oldCol = karakterRig.GetComponent<Collider>();
                if (oldCol != null) UnityEngine.Object.DestroyImmediate(oldCol);
                if (!karakterRig.transform.IsChildOf(bosRoot.transform))
                    karakterRig.transform.SetParent(bosRoot.transform, true);
            }

            int movedCount = 0;
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t == null || t == bosRoot.transform) continue;
                for (int n = 49; n <= 73; n++)
                {
                    if (t.name == "Object_" + n)
                    {
                        if (!t.IsChildOf(bosRoot.transform))
                        {
                            t.SetParent(bosRoot.transform, true);
                        }
                        movedCount++;
                        break;
                    }
                }
            }

            // Hadapkan Bos ke arah posisi awal pemain jika ada
            var player = UnityEngine.Object.FindAnyObjectByType<PlayerMinerController>();
            if (player != null)
            {
                Vector3 toPlayer = player.transform.position - bosRoot.transform.position;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 0.001f)
                    bosRoot.transform.rotation = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
            }

            var cap = bosRoot.GetComponent<CapsuleCollider>();
            if (cap == null) cap = bosRoot.AddComponent<CapsuleCollider>();
            cap.height = 1.8f;
            cap.radius = 0.42f;
            cap.center = new Vector3(0f, 0.9f, 0f);

            var ctrl = bosRoot.GetComponent<BossNpcController>();
            if (ctrl == null) ctrl = bosRoot.AddComponent<BossNpcController>();

            EditorUtility.SetDirty(bosRoot);
            EditorUtility.SetDirty(ctrl);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();

            Debug.Log($"[TambangEmasSetup] Bos_Mandor_NPC unified: moved/verified {movedCount} parts (Object_49..Object_73) + Karakter_Bos_Mandor_NPC={(karakterRig != null)} at {bosRoot.transform.position:F2}");
        }

        [MenuItem("Tools/Tambang Emas/Setup Buku Materi Elliptical (Peti_Logistik_2)")]
        public static void SetupEllipticalBook()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.path != TargetScenePath && File.Exists(TargetScenePath))
            {
                activeScene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);
            }

            GameObject oldBook = GameObject.Find("Buku_Materi_Elliptical");
            if (oldBook != null) UnityEngine.Object.DestroyImmediate(oldBook);

            GameObject crate = GameObject.Find("Peti_Logistik_2");
            GameObject bookRoot = new GameObject("Buku_Materi_Elliptical");
            var ctrl = bookRoot.AddComponent<EllipticalBookController>();
            ctrl.targetCrate = crate != null ? crate.transform : null;

            string matFolder = "Assets/Materials/TambangEmas";
            EnsureAssetFolder(matFolder);
            Material coverMat = EnsureMedkitMat($"{matFolder}/Mat_Book_Cover.mat", new Color(0.12f, 0.24f, 0.48f, 1f), 0.35f, null);
            Material pageMat = EnsureMedkitMat($"{matFolder}/Mat_Book_Pages.mat", new Color(0.96f, 0.93f, 0.84f, 1f), 0.15f, null);
            Material goldMat = EnsureMedkitMat($"{matFolder}/Mat_Book_GoldTrim.mat", new Color(1f, 0.80f, 0.20f, 1f), 0.65f, new Color(1f, 0.80f, 0.20f, 1f) * 0.65f);

            Vector3 topPos = ctrl.ResolveCrateTopPosition();
            GameObject model = EllipticalBookController.CreateBookVisual("Model_Buku_Elliptical", topPos, bookRoot.transform, coverMat, pageMat, goldMat);
            ctrl.bookVisual = model.transform;

            EditorUtility.SetDirty(bookRoot);
            EditorUtility.SetDirty(ctrl);

            var goldMgr = UnityEngine.Object.FindAnyObjectByType<GoldDigManager>();
            if (goldMgr != null)
            {
                goldMgr.bossRequests = new string[]
                {
                    "Bos: \"Sebelum emas pertama muncul, jawab dulu!\"",
                    "Bos: \"Bagus! Satu lagi di Lapisan 1.\"",
                    "Bos: \"Turun ke Lapisan 2. Awas, kalajengking!\"",
                    "Bos: \"Masih di Lapisan 2, cari urat emas kedua.\"",
                    "Bos: \"Lapisan 3! Hati-hati, jebakannya lebih licik.\"",
                    "Bos: \"INI YANG TERBESAR! Jawab benar untuk membukanya!\""
                };
                EditorUtility.SetDirty(goldMgr);
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();

            Debug.Log($"[TambangEmasSetup] Buku_Materi_Elliptical placed on Peti_Logistik_2 (found={crate != null}) at {topPos:F3}");
        }

        private static Material EnsureMedkitMat(string path, Color color, float smoothness, Color? emission)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission.Value);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
            {
                SetLayerRecursively(child.gameObject, layer);
            }
        }

        private static Transform FindDeepChild(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            foreach (Transform child in parent)
            {
                Transform res = FindDeepChild(child, name);
                if (res != null) return res;
            }
            return null;
        }
    }
}
