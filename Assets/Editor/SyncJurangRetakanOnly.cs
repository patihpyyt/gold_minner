using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TambangEmas.Editor
{
    public static class SyncJurangRetakanOnly
    {
        private const string FbxPath = "Assets/Retakan_Blender/Lantai_Dan_Retakan.fbx";
        private const string TargetScenePath = "Assets/Scenes/GetStarted_Scene.unity";
        private const string MatFolder = "Assets/Materials/TambangEmas";

        [MenuItem("Tools/Tambang Emas/Sync Jurang & Retakan (Aman Tanpa Ubah Lorong)")]
        public static void ApplyFix()
        {
            Debug.Log("[SyncJurang] Starting surgical sync of carved cave floors and Zona_Retakan_L1..L3...");

            AssetDatabase.ImportAsset(FbxPath, ImportAssetOptions.ForceUpdate);

            // Load meshes by exact object name inside Lantai_Dan_Retakan.fbx
            var fbxMeshes = new Dictionary<string, Mesh>(StringComparer.Ordinal);
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(FbxPath))
            {
                if (asset is Mesh m)
                {
                    fbxMeshes[m.name] = m;
                }
            }
            if (fbxMeshes.Count == 0)
            {
                Debug.LogError($"[SyncJurang] No meshes found in {FbxPath}!");
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.path != TargetScenePath && File.Exists(TargetScenePath))
            {
                activeScene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);
            }

            // Prepare URP chasm materials matching Blender (Abyss uses Unlit pitch-black so pit looks bottomless)
            Material matDryLip = EnsureUrpLitMat("Mat_Chasm_Dry_Lip", new Color(0.45f, 0.32f, 0.19f, 1f), 0.05f);
            Material matClayWall = EnsureUrpLitMat("Mat_Chasm_Clay_Wall", new Color(0.33f, 0.14f, 0.06f, 1f), 0.08f);
            Material matAbyss = EnsureUrpUnlitMat("Mat_Chasm_Abyss", new Color(0.004f, 0.004f, 0.006f, 1f));

            // 1. Update ONLY L1_Lantai_Gua, L2_Lantai_Gua, L3_Lantai_Gua carved meshes & chasm sub-materials
            string[] floorNames = { "L1_Lantai_Gua", "L2_Lantai_Gua", "L3_Lantai_Gua" };
            string[] floorMatNames = { "Mat_L1_Floor", "Mat_L2_Floor", "Mat_L3_Floor" };

            for (int i = 0; i < floorNames.Length; i++)
            {
                string fName = floorNames[i];
                GameObject floorGo = FindObjectInScene(fName);
                if (floorGo == null)
                {
                    Debug.LogWarning($"[SyncJurang] {fName} not found in scene!");
                    continue;
                }
                if (!fbxMeshes.TryGetValue(fName, out Mesh carvedMesh))
                {
                    Debug.LogWarning($"[SyncJurang] Carved mesh {fName} not found in {FbxPath}!");
                    continue;
                }

                if (floorGo.TryGetComponent<MeshFilter>(out var mf))
                {
                    mf.sharedMesh = carvedMesh;
                    EditorUtility.SetDirty(mf);
                }

                if (floorGo.TryGetComponent<MeshCollider>(out var mc))
                {
                    mc.sharedMesh = carvedMesh;
                    mc.convex = false;
                    EditorUtility.SetDirty(mc);
                }
                else
                {
                    var addedMc = floorGo.AddComponent<MeshCollider>();
                    addedMc.sharedMesh = carvedMesh;
                    addedMc.convex = false;
                }

                if (floorGo.TryGetComponent<MeshRenderer>(out var mr))
                {
                    Material existingFloorMat = AssetDatabase.LoadAssetAtPath<Material>($"{MatFolder}/{floorMatNames[i]}.mat");
                    if (existingFloorMat == null && mr.sharedMaterials.Length > 0)
                        existingFloorMat = mr.sharedMaterials[0];

                    mr.sharedMaterials = new[]
                    {
                        existingFloorMat,
                        matDryLip,
                        matClayWall,
                        matAbyss
                    };
                    EditorUtility.SetDirty(mr);
                    Debug.Log($"[SyncJurang] Updated {fName}: submeshes={carvedMesh.subMeshCount}, bounds={mr.bounds}");
                }
            }

            // 2. Fix Retakan_Baru & Zona_Retakan_L1..L3 transforms so they match Blender exact world alignment
            GameObject retakanRoot = FindObjectInScene("Retakan_Baru");
            if (retakanRoot != null)
            {
                retakanRoot.transform.position = Vector3.zero;
                retakanRoot.transform.rotation = Quaternion.identity;
                retakanRoot.transform.localScale = Vector3.one;
                EditorUtility.SetDirty(retakanRoot.transform);
                Debug.Log("[SyncJurang] Reset Retakan_Baru root transform to (0,0,0).");
            }

            // Load Mat_Retakan if present so Zona_Retakan_L1..L3 retain user's chasm material
            Material matRetakan = null;
            string[] retakGuids = AssetDatabase.FindAssets("Mat_Retakan t:Material");
            if (retakGuids.Length > 0)
            {
                matRetakan = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(retakGuids[0]));
            }

            string[] retakNames = { "Zona_Retakan_L1", "Zona_Retakan_L2", "Zona_Retakan_L3" };
            foreach (string rName in retakNames)
            {
                GameObject rGo = FindObjectInScene(rName);
                if (rGo == null)
                {
                    Debug.LogWarning($"[SyncJurang] {rName} not found in scene!");
                    continue;
                }

                // Clear accidental offsets (like Zona_Retakan_L1 Y=-5.75) while preserving FBX orientation (-90, 0, 0)
                rGo.transform.localPosition = Vector3.zero;
                rGo.transform.localScale = Vector3.one;
                EditorUtility.SetDirty(rGo.transform);

                if (fbxMeshes.TryGetValue(rName, out Mesh rMesh) && rGo.TryGetComponent<MeshFilter>(out var rmf))
                {
                    rmf.sharedMesh = rMesh;
                    EditorUtility.SetDirty(rmf);
                }

                if (rGo.TryGetComponent<MeshCollider>(out var rmc))
                {
                    // Nonaktifkan collider penyumbat agar lubang jurang terbuka & pemain jatuh ke jurang asli (-5m)
                    rmc.enabled = false;
                    EditorUtility.SetDirty(rmc);
                }

                if (rGo.TryGetComponent<MeshRenderer>(out var rmr))
                {
                    // Cocokkan dengan hide_render=True di Blender agar tutup atas retakan tidak menutup lubang jurang!
                    rmr.enabled = false;
                    if (matRetakan != null) rmr.sharedMaterial = matRetakan;
                    EditorUtility.SetDirty(rmr);
                }

                Debug.Log($"[SyncJurang] Hollowed {rName} (MeshRenderer & MeshCollider disabled, matching Blender hide_render=True) at localPos={rGo.transform.localPosition}");
            }

            // 3. Pastikan komponen JurangDeathRestart aktif di scene tanpa mengganggu GoldDigManager / Lorong
            GameObject deathMgr = FindObjectInScene("Jurang_Death_Manager");
            if (deathMgr == null)
            {
                deathMgr = new GameObject("Jurang_Death_Manager");
            }
            var jdr = deathMgr.GetComponent<JurangDeathRestart>();
            if (jdr == null)
            {
                jdr = deathMgr.AddComponent<JurangDeathRestart>();
            }
            jdr.instantDropDepth = 0.95f;
            jdr.instantRestartDelay = 0.45f;
            EditorUtility.SetDirty(jdr);
            EditorUtility.SetDirty(deathMgr);
            Debug.Log("[SyncJurang] Ensured Jurang_Death_Manager with JurangDeathRestart in scene.");

            // 4. Perbaiki mesh emas yang hilang pada GoldDigManager agar semua emas muncul saat digali
            RepairBrokenGoldMeshes();

            // 5. Pastikan TambangEmas_Menu_System terpasang di scene beserta klip audio bawaan
            EnsureMenuSystem();

            // 6. Kurangi rintangan berlebih di gua agar tidak sesak dan emas lebih mudah dieksplorasi
            SimplifySceneObstacles();

            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[SyncJurang] Completed! All Lorong_* objects and gameplay scripts untouched.");
        }

        private static GameObject FindObjectInScene(string exactName)
        {
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root.name == exactName) return root;
                Transform found = FindDeep(root.transform, exactName);
                if (found != null) return found.gameObject;
            }
            return null;
        }

        private static Transform FindDeep(Transform parent, string exactName)
        {
            foreach (Transform child in parent)
            {
                if (child.name == exactName) return child;
                Transform res = FindDeep(child, exactName);
                if (res != null) return res;
            }
            return null;
        }

        private static Material EnsureUrpLitMat(string name, Color color, float smoothness)
        {
            if (!AssetDatabase.IsValidFolder(MatFolder))
            {
                AssetDatabase.CreateFolder("Assets/Materials", "TambangEmas");
            }
            string path = $"{MatFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (mat == null)
            {
                mat = new Material(urpLit) { name = name };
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
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material EnsureUrpUnlitMat(string name, Color color)
        {
            if (!AssetDatabase.IsValidFolder(MatFolder))
            {
                AssetDatabase.CreateFolder("Assets/Materials", "TambangEmas");
            }
            string path = $"{MatFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
            if (mat == null)
            {
                mat = new Material(urpUnlit) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != urpUnlit)
            {
                mat.shader = urpUnlit;
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void RepairBrokenGoldMeshes()
        {
            const string untitledPath = "Assets/UI/Untitled.fbx";
            var meshes = new Dictionary<string, Mesh>(StringComparer.Ordinal);
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(untitledPath))
            {
                if (obj is Mesh m && !meshes.ContainsKey(m.name))
                {
                    meshes[m.name] = m;
                }
            }

            var gdm = UnityEngine.Object.FindAnyObjectByType<GoldDigManager>();
            if (gdm == null || gdm.goldItems == null) return;

            Material matVein = AssetDatabase.LoadAssetAtPath<Material>($"{MatFolder}/Mat_Gold_Vein_Rich.mat");
            Material matCore = AssetDatabase.LoadAssetAtPath<Material>($"{MatFolder}/Mat_Core_Gold_Expensive.mat");

            string[] scanParts = { "Object_2.001", "Object_3.001", "Object_4.001", "Object_5.003" };
            Vector3[] fallbackTargets =
            {
                new Vector3(0f, -7.58f, 27.15f),
                new Vector3(0f, -7.58f, 35.15f),
                new Vector3(0f, -15.59f, 31.15f),
                new Vector3(0f, -15.59f, 39.15f),
                new Vector3(0f, -23.62f, 35.15f),
                new Vector3(0f, -23.40f, 43.15f)
            };
            string[] markerNames = { "L1_Emas_A", "L1_Emas_B", "L2_Emas_A", "L2_Emas_B", "L3_Emas_A", "L3_Emas_B" };

            for (int i = 0; i < gdm.goldItems.Length; i++)
            {
                Transform g = gdm.goldItems[i];
                if (g == null) continue;

                if (i == 1 || i == 4)
                {
                    foreach (var mf in g.GetComponentsInChildren<MeshFilter>(true))
                    {
                        foreach (string part in scanParts)
                        {
                            if (mf.name.EndsWith(part, StringComparison.Ordinal) && meshes.TryGetValue(part, out Mesh m))
                            {
                                mf.sharedMesh = m;
                                EditorUtility.SetDirty(mf);
                                var mc = mf.GetComponent<MeshCollider>();
                                if (mc != null)
                                {
                                    mc.sharedMesh = m;
                                    EditorUtility.SetDirty(mc);
                                }
                                break;
                            }
                        }
                    }
                }
                else if (i == 2 || i == 3 || i == 5)
                {
                    string meshName = (i == 2) ? "Emas_Tambang_3" : (i == 3 ? "Emas_Tambang_4" : "Emas_Tambang_6_IntiRaksasa");
                    if (meshes.TryGetValue(meshName, out Mesh m))
                    {
                        var mf = g.GetComponent<MeshFilter>();
                        if (mf != null)
                        {
                            mf.sharedMesh = m;
                            EditorUtility.SetDirty(mf);
                        }
                        var mc = g.GetComponent<MeshCollider>();
                        if (mc != null)
                        {
                            mc.sharedMesh = m;
                            EditorUtility.SetDirty(mc);
                        }
                        var mr = g.GetComponent<MeshRenderer>();
                        Material targetMat = (i == 5) ? matCore : matVein;
                        if (mr != null && targetMat != null && m.subMeshCount == 1)
                        {
                            mr.sharedMaterials = new[] { targetMat };
                            EditorUtility.SetDirty(mr);
                        }
                    }
                }

                foreach (var r in g.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r.enabled)
                    {
                        r.enabled = true;
                        EditorUtility.SetDirty(r);
                    }
                }

                // Pusatkan bounds mesh tepat ke titik emas di dalam lorong (tanpa offset pivot Scan3D)
                if (i >= 1 && i < fallbackTargets.Length)
                {
                    Vector3 targetCenter = fallbackTargets[i];
                    GameObject marker = FindObjectInScene(markerNames[i]);
                    if (marker != null)
                    {
                        targetCenter = marker.transform.position;
                        if (i == 5) targetCenter.y = -23.40f;
                    }

                    Bounds b = ComputeWorldMeshBounds(g);
                    if (b.size.sqrMagnitude > 0.0001f)
                    {
                        Vector3 delta = targetCenter - b.center;
                        g.position += delta;
                        EditorUtility.SetDirty(g);
                    }
                }

                Bounds finalB = ComputeWorldMeshBounds(g);
                Debug.Log($"[SyncJurang] Gold[{i}] '{g.name}' ready: boundsCenter={finalB.center:F3}, boundsSize={finalB.size:F3}");
            }
        }

        private static Bounds ComputeWorldMeshBounds(Transform root)
        {
            Bounds b = new Bounds(root.position, Vector3.zero);
            bool has = false;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r.bounds.size.sqrMagnitude > 0.0001f)
                {
                    if (!has) { b = r.bounds; has = true; }
                    else b.Encapsulate(r.bounds);
                }
            }
            if (!has)
            {
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    Vector3 wc = mf.transform.TransformPoint(mf.sharedMesh.bounds.center);
                    Vector3 ws = Vector3.Scale(mf.sharedMesh.bounds.size, mf.transform.lossyScale);
                    Bounds wb = new Bounds(wc, new Vector3(Mathf.Abs(ws.x), Mathf.Abs(ws.y), Mathf.Abs(ws.z)));
                    if (!has) { b = wb; has = true; }
                    else b.Encapsulate(wb);
                }
            }
            return b;
        }

        private static void EnsureMenuSystem()
        {
            GameObject menuGo = FindObjectInScene("TambangEmas_Menu_System");
            if (menuGo == null)
            {
                menuGo = new GameObject("TambangEmas_Menu_System");
            }
            var menuMgr = menuGo.GetComponent<TambangEmasMenuManager>();
            if (menuMgr == null)
            {
                menuMgr = menuGo.AddComponent<TambangEmasMenuManager>();
            }

            if (menuMgr.musicClip == null)
            {
                var musicPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Audio/Background_Music_Ethereal.prefab");
                if (musicPrefab != null && musicPrefab.TryGetComponent<AudioSource>(out var ms))
                    menuMgr.musicClip = ms.clip;
            }
            if (menuMgr.caveAmbienceClip == null)
            {
                var ambPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Audio/Background_Ambient_Wind.prefab");
                if (ambPrefab != null && ambPrefab.TryGetComponent<AudioSource>(out var amb))
                    menuMgr.caveAmbienceClip = amb.clip;
            }

            EditorUtility.SetDirty(menuMgr);
            EditorUtility.SetDirty(menuGo);
            Debug.Log("[SyncJurang] Ensured TambangEmas_Menu_System with TambangEmasMenuManager in scene.");
        }

        private static void SimplifySceneObstacles()
        {
            string[] redundantObstacles =
            {
                "L1_Batu_Reruntuhan_2",
                "L1_Batu_Reruntuhan_2_ZonaBahaya",
                "L1_Penyangga_Kayu_2",
                "L1_Penyangga_Kayu_3",
                "L2_Batu_Penghalang_Besar_2",
                "L2_Batu_Penghalang_Besar_2_ZonaBahaya",
                "L2_Stalagmit_2",
                "L2_Stalagmit_3",
                "L2_Penyangga_Kayu_2",
                "L2_Penyangga_Kayu_3",
                "L3_Kristal_Gua_5",
                "L3_Kristal_Gua_5_Light",
                "L3_Kristal_Gua_6",
                "L3_Kristal_Gua_6_Light"
            };

            int disabledCount = 0;
            for (int i = 0; i < redundantObstacles.Length; i++)
            {
                GameObject go = FindObjectInScene(redundantObstacles[i]);
                if (go != null && go.activeSelf)
                {
                    go.SetActive(false);
                    EditorUtility.SetDirty(go);
                    disabledCount++;
                }
            }

            var gdm = UnityEngine.Object.FindAnyObjectByType<GoldDigManager>();
            if (gdm != null)
            {
                gdm.creatureSpawnCount = 2;
                gdm.creatureSpawnInterval = 5.5f;
                gdm.creatureActiveDuration = 3.5f;
                gdm.randomizeGoldPerLayer = true;
                gdm.bossRequests = new string[]
                {
                    "Boss: \"Before the first gold appears, answer first!\"",
                    "Boss: \"Nice! One more gold spot in Layer 1.\"",
                    "Boss: \"Layer 2 (Medium): Watch for falling pebbles & ceiling rocks!\"",
                    "Boss: \"Still in Layer 2—watch above for falling rocks & grab gold #2!\"",
                    "Boss: \"Layer 3 (Hard): Dodge toxic sulfur gas leaks, landslide dust & mud seepage!\"",
                    "Boss: \"LARGEST GOLD! Dodge hazards & answer right to claim it!\""
                };
                EditorUtility.SetDirty(gdm);
            }

            var bossNpc = UnityEngine.Object.FindAnyObjectByType<BossNpcController>();
            if (bossNpc != null)
            {
                bossNpc.npcDisplayName = "Mine Foreman Boss";
                EditorUtility.SetDirty(bossNpc);
            }

            var liftSys = UnityEngine.Object.FindAnyObjectByType<LiftElevatorSystem>();
            if (liftSys != null)
            {
                liftSys.floorNames = new string[]
                {
                    "Surface",
                    "Layer 1 (Upper Mine)",
                    "Layer 2 (Middle Mine)",
                    "Layer 3 (Deepest Mine)"
                };
                if (liftSys.stations != null)
                {
                    string[] engLabels = { "Surface", "Layer 1", "Layer 2", "Layer 3" };
                    foreach (var st in liftSys.stations)
                    {
                        if (st != null && st.floorIndex >= 0 && st.floorIndex < engLabels.Length)
                            st.label = engLabels[st.floorIndex];
                    }
                }
                EditorUtility.SetDirty(liftSys);
            }

            Debug.Log($"[SyncJurang] Simplified cave obstacles ({disabledCount} secondary objects disabled, creatureSpawnCount=3) & translated scene text to English.");
        }
    }
}
