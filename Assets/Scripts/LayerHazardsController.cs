using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TambangEmas
{
    /// <summary>
    /// Controls layer-specific environmental mine hazards:
    /// - Layer 1 (Easy): Cave creatures (handled by GoldDigManager).
    /// - Layer 2 (Medium): Frequent loose ceiling rockfalls (pebble cascade warning + solid breakable boulders, anti-clip push).
    /// - Layer 3 (Hard): Realistic earthy landslide dust clouds (ParticleSystem, no scene fog changes) + flickering mine lanterns + organic groundwater seepage.
    /// </summary>
    public class LayerHazardsController : MonoBehaviour
    {
        private GoldDigManager _goldManager;
        private Transform _player;
        private PlayerMinerController _pmc;

        private int _currentLayer = -1;
        private float _floorY;
        private float _tunnelStartZ;
        private Transform _hazardRoot;

        // Cached procedural soft textures (zero extra assets needed)
        private static Texture2D _softDustTex;
        private static Texture2D _organicPuddleTex;
        private static Texture2D _rippleRingTex;
        private static Texture2D _dustVignetteTex;

        // Layer 2: Solid falling rocks (breakable with pickaxe)
        private readonly List<FallenRockInstance> _activeRocks = new List<FallenRockInstance>();
        private float _nextRockTimer = 1.6f;
        private bool _shownL2Hint = false;

        // Layer 3: Groundwater seepage pools (wall seam or ceiling crack origin, organic expanding puddles)
        private readonly List<SeepagePoolInstance> _activeSeepages = new List<SeepagePoolInstance>();
        private float _nextSeepageTimer = 1.6f;
        private bool _shownL3SeepageHint = false;

        // Layer 3: Realistic Toxic Mine Gas Leaks (hissing floor fissures + wispy sulfur vapor plumes, -1 HP on inhalation)
        private readonly List<GasVentInstance> _activeGasVents = new List<GasVentInstance>();
        private float _nextGasVentTimer = 1.5f;
        private float _gasDamageCooldown = 0f;
        private float _gasExposureAccum = 0f;
        private float _gasChokeEnvelope = 0f;
        private bool _shownL3GasHint = false;

        // Layer 3: Landslide dust (3D depth veil + ParticleSystem + vignette) & lantern flicker — NEVER modifies RenderSettings.fog
        private readonly List<CachedSceneLight> _l3LanternLights = new List<CachedSceneLight>();
        private bool _l3LightsCached = false;
        private bool _landslideDustActive = false;
        private float _nextLandslideTimer = 3.5f;
        private float _landslideElapsed = 0f;
        private float _landslideTotalDuration = 3.8f;
        private bool _shownL3DustHint = false;
        private float _dustBurstAccum = 0f;
        private float _dripDebrisAccum = 0f;
        private float _dustVeilEnvelope = 0f;
        private GameObject _dustVeilRoot;
        private Transform[] _dustCurtainTransforms;
        private Material[] _dustCurtainMats;
        private Color[] _dustCurtainColors;
        private float[] _dustCurtainDepths;
        private float[] _dustCurtainPeakAlphas;

        private float _bootSplashCooldown = 0f;

        private class FallenRockInstance
        {
            public GameObject Root;
            public BoxCollider SolidCollider;
            public float Radius;
            public bool Landed;
            public int HitPoints = 2;
            public float Age;
            public float MaxLifetime = 15f;
        }

        private class SeepageLobe
        {
            public Transform Transform;
            public Material Material;
            public Color BaseColor;
            public Vector3 TargetScale;
            public float DelayFraction;
            public float PeakAlpha;
        }

        private class SeepagePoolInstance
        {
            public GameObject Root;
            public Vector3 Center;
            public Vector3 DripOrigin;
            public Vector3 FlowDir;
            public float OuterRadius;
            public float Age;
            public float GrowDuration = 2.4f;
            public float HoldDuration = 6.8f;
            public float FadeDuration = 2.2f;
            public float DripTimer;
            public float RippleTimer;
            public bool IsWallSeep;
            public readonly List<SeepageLobe> Lobes = new List<SeepageLobe>();
        }

        private class CachedSceneLight
        {
            public Light Light;
            public float OriginalIntensity;
            public Color OriginalColor;
            public float PhaseOffset;
        }

        private class GasVentInstance
        {
            public GameObject Root;
            public ParticleSystem JetPs;
            public ParticleSystem CloudPs;
            public Light VentLight;
            public Vector3 Center;
            public float Radius;
            public float Age;
            public float WarningDuration = 1.4f;
            public float ActiveDuration = 7.4f;
            public float FadeDuration = 1.8f;
            public bool CloudStarted;
            public bool EmissionStopped;
        }

        public void Init(GoldDigManager manager, Transform player)
        {
            _goldManager = manager;
            _player = player;
            if (_player != null)
            {
                _pmc = _player.GetComponent<PlayerMinerController>();
            }
            EnsureHazardRoot();
            TightenUndergroundCaveDimensions();
            ClampChasmSkirtsAboveLowerCeilings();
        }

        private bool _caveTightened = false;

        private void TightenUndergroundCaveDimensions()
        {
            if (_caveTightened) return;
            _caveTightened = true;

            // Turunkan atap gua agar jarak ke kepala karakter (~1.75 m) terasa sempit & khas bawah tanah (~2.5-2.8 m)
            ShiftObjectY("L1_Atap_Gua", -1.15f);
            ShiftObjectY("L2_Atap_Gua", -1.15f);
            ShiftObjectY("L3_Atap_Gua", -1.35f);

            // Turunkan lentera & cahaya agar menempel alami ke atap baru tanpa menghalangi kepala pemain
            for (int i = 1; i <= 5; i++)
            {
                ShiftObjectY("L1_Lentera_" + i, -0.78f);
                ShiftObjectY("L1_Lentera_" + i + "_Light", -0.78f);
                ShiftObjectY("L2_Lentera_" + i, -0.78f);
                ShiftObjectY("L2_Lentera_" + i + "_Light", -0.78f);
                ShiftObjectY("L3_Lentera_" + i, -0.95f);
                ShiftObjectY("L3_Lentera_" + i + "_Light", -0.95f);
            }

            // Pendekkan tiang penyangga kayu agar pas menyangga atap rendah dari lantai masing-masing
            for (int i = 1; i <= 4; i++)
            {
                ScaleWorldVertical("L1_Penyangga_Kayu_" + i, 0.72f);
                ScaleWorldVertical("L2_Penyangga_Kayu_" + i, 0.72f);
                ScaleWorldVertical("L3_Penyangga_Kayu_" + i, 0.70f);
            }

            // Turunkan & perkecil panjang stalaktit agar tidak menusuk rendah ke lantai
            for (int i = 1; i <= 4; i++)
            {
                ShiftObjectY("L2_Stalaktit_" + i, -1.15f);
                ScaleWorldVertical("L2_Stalaktit_" + i, 0.52f);
                ShiftObjectY("L3_Stalaktit_" + i, -1.35f);
                ScaleWorldVertical("L3_Stalaktit_" + i, 0.52f);
            }

            // Rapatkan tinggi lorong tambang (sekitar 2.4 m) agar terasa sempit saat berjalan masuk
            string[] tunnelNames = { "Lorong_1", "Lorong_2", "Lorong_3", "Lorong_L1", "Lorong_L2", "Lorong_L3" };
            for (int i = 0; i < tunnelNames.Length; i++)
            {
                GameObject tGo = GameObject.Find(tunnelNames[i]);
                if (tGo == null) continue;
                Transform root = tGo.transform.Find("Lorong_Isi");
                if (root == null) root = tGo.transform;

                Transform atap = root.Find("Atap");
                if (atap != null && atap.localPosition.y > 2.75f)
                {
                    float targetInnerH = 2.40f;
                    float tebal = atap.localScale.y;
                    Vector3 ap = atap.localPosition;
                    ap.y = targetInnerH + tebal * 0.5f;
                    atap.localPosition = ap;

                    string[] wallNames = { "Dinding_Kiri", "Dinding_Kanan", "Ujung", "Penutup_Masuk" };
                    for (int w = 0; w < wallNames.Length; w++)
                    {
                        Transform wt = root.Find(wallNames[w]);
                        if (wt == null) continue;
                        Vector3 wp = wt.localPosition;
                        wp.y = targetInnerH * 0.5f;
                        wt.localPosition = wp;
                        Vector3 ws = wt.localScale;
                        ws.y = targetInnerH;
                        wt.localScale = ws;
                    }

                    foreach (Transform child in root)
                    {
                        if (child.name.StartsWith("Lampu_Lorong") && child.localPosition.y > 2.25f)
                        {
                            Vector3 lp = child.localPosition;
                            lp.y = 2.20f;
                            child.localPosition = lp;
                        }
                    }
                }
            }

            Physics.SyncTransforms();
        }

        private static void ShiftObjectY(string objName, float deltaY)
        {
            GameObject go = GameObject.Find(objName);
            if (go != null) go.transform.position += Vector3.up * deltaY;
        }

        private static void ScaleWorldVertical(string objName, float scaleFactor)
        {
            GameObject go = GameObject.Find(objName);
            if (go == null) return;
            Transform tf = go.transform;
            Vector3 ls = tf.localScale;
            if (Mathf.Abs(Vector3.Dot(tf.forward, Vector3.up)) > 0.7f) ls.z *= scaleFactor;
            else if (Mathf.Abs(Vector3.Dot(tf.up, Vector3.up)) > 0.7f) ls.y *= scaleFactor;
            else if (Mathf.Abs(Vector3.Dot(tf.right, Vector3.up)) > 0.7f) ls.x *= scaleFactor;
            tf.localScale = ls;
        }

        private void ClampChasmSkirtsAboveLowerCeilings()
        {
            ClampFloorBelowCeiling("L1_Lantai_Gua", "L2_Atap_Gua", -11.85f);
            ClampFloorBelowCeiling("L2_Lantai_Gua", "L3_Atap_Gua", -19.75f);
        }

        private static void ClampFloorBelowCeiling(string upperFloorName, string lowerCeilingName, float fallbackMinWorldY)
        {
            GameObject floorGo = GameObject.Find(upperFloorName);
            if (floorGo == null) return;

            MeshFilter mf = floorGo.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;

            float safeMinWorldY = fallbackMinWorldY;
            GameObject ceilGo = GameObject.Find(lowerCeilingName);
            if (ceilGo != null && ceilGo.TryGetComponent<Renderer>(out Renderer ceilRend))
            {
                safeMinWorldY = ceilRend.bounds.max.y + 0.18f;
            }

            Mesh src = mf.sharedMesh;
            if (!src.isReadable) return;
            Vector3[] verts = src.vertices;
            Transform tf = floorGo.transform;
            bool modified = false;

            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 wp = tf.TransformPoint(verts[i]);
                if (wp.y < safeMinWorldY)
                {
                    wp.y = safeMinWorldY;
                    verts[i] = tf.InverseTransformPoint(wp);
                    modified = true;
                }
            }

            if (!modified) return;

            Mesh fixedMesh = Instantiate(src);
            fixedMesh.name = src.name + "_CeilingSafe";
            fixedMesh.vertices = verts;
            fixedMesh.RecalculateBounds();
            mf.sharedMesh = fixedMesh;

            if (floorGo.TryGetComponent<MeshCollider>(out MeshCollider mc))
            {
                mc.sharedMesh = null;
                mc.sharedMesh = fixedMesh;
            }
        }

        private void EnsureHazardRoot()
        {
            if (_hazardRoot != null) return;
            GameObject go = new GameObject("LayerHazards_Runtime");
            _hazardRoot = go.transform;
        }

        private void OnDisable()
        {
            RestoreLayer3Atmosphere();
        }

        private void OnDestroy()
        {
            CleanupAllHazards();
            if (_dustVeilRoot != null)
            {
                Destroy(_dustVeilRoot);
            }
            if (_hazardRoot != null)
            {
                Destroy(_hazardRoot.gameObject);
            }
        }

        private void Update()
        {
            if (_goldManager == null || _player == null) return;
            if (_pmc == null) _pmc = _player.GetComponent<PlayerMinerController>();

            if (_goldManager.IsDead)
            {
                if (_currentLayer != -1)
                {
                    CleanupAllHazards();
                    _currentLayer = -1;
                }
                return;
            }

            int layer = _goldManager.GetPlayerPreTunnelLayerAny(out float floorY, out float tunnelStartZ);
            if (layer != _currentLayer)
            {
                OnLayerChanged(_currentLayer, layer, floorY, tunnelStartZ);
            }
            else if (layer >= 0)
            {
                _floorY = floorY;
                _tunnelStartZ = tunnelStartZ;
            }

            if (_bootSplashCooldown > 0f)
                _bootSplashCooldown -= Time.deltaTime;

            if (_currentLayer == 1)
            {
                UpdateLayer2Rockfalls(Time.deltaTime);
            }
            else if (_currentLayer == 2)
            {
                UpdateLayer3Hazards(Time.deltaTime);
            }
        }

        private void OnLayerChanged(int oldLayer, int newLayer, float floorY, float tunnelStartZ)
        {
            CleanupAllHazards();
            _currentLayer = newLayer;
            _floorY = floorY;
            _tunnelStartZ = tunnelStartZ;

            if (newLayer == 1)
            {
                _nextRockTimer = 1.5f;
            }
            else if (newLayer == 2)
            {
                CacheLayer3Lanterns();
                _nextGasVentTimer = 1.4f;
                _nextSeepageTimer = 1.8f;
                _nextLandslideTimer = 3.2f;
            }
        }

        private void CleanupAllHazards()
        {
            RestoreLayer3Atmosphere();
            _landslideDustActive = false;
            _landslideElapsed = 0f;
            _gasDamageCooldown = 0f;
            _gasExposureAccum = 0f;
            _gasChokeEnvelope = 0f;

            for (int i = 0; i < _activeRocks.Count; i++)
            {
                if (_activeRocks[i] != null && _activeRocks[i].Root != null)
                    Destroy(_activeRocks[i].Root);
            }
            _activeRocks.Clear();

            for (int i = 0; i < _activeSeepages.Count; i++)
            {
                DestroySeepage(_activeSeepages[i]);
            }
            _activeSeepages.Clear();

            for (int i = 0; i < _activeGasVents.Count; i++)
            {
                if (_activeGasVents[i] != null && _activeGasVents[i].Root != null)
                    Destroy(_activeGasVents[i].Root);
            }
            _activeGasVents.Clear();

            if (_hazardRoot != null)
            {
                for (int i = _hazardRoot.childCount - 1; i >= 0; i--)
                {
                    Destroy(_hazardRoot.GetChild(i).gameObject);
                }
            }

            StopAllCoroutines();
        }

        // =====================================================================
        // PICKAXE COMBAT / OBSTACLE BREAKING API (CALLED BY GoldDigManager)
        // =====================================================================

        public bool HasNearbyBreakableHazard(Vector3 playerPos, float maxDist, out Transform targetTransform, out string promptText)
        {
            targetTransform = null;
            promptText = null;

            float bestSq = maxDist * maxDist;
            for (int i = 0; i < _activeRocks.Count; i++)
            {
                FallenRockInstance rock = _activeRocks[i];
                if (rock == null || rock.Root == null || !rock.Landed) continue;

                Vector3 delta = rock.Root.transform.position - playerPos;
                delta.y = 0f;
                float dSq = delta.sqrMagnitude;
                float effectiveRange = maxDist + rock.Radius * 0.4f;
                if (dSq <= effectiveRange * effectiveRange && dSq < bestSq)
                {
                    bestSq = dSq;
                    targetTransform = rock.Root.transform;
                    promptText = "[F] Break Fallen Rock";
                }
            }

            return targetTransform != null;
        }

        public bool TryHitHazardWithPickaxe(Vector3 playerPos, float maxDist)
        {
            int bestIdx = -1;
            float bestSq = float.MaxValue;

            for (int i = 0; i < _activeRocks.Count; i++)
            {
                FallenRockInstance rock = _activeRocks[i];
                if (rock == null || rock.Root == null || !rock.Landed) continue;

                Vector3 delta = rock.Root.transform.position - playerPos;
                delta.y = 0f;
                float effectiveRange = maxDist + rock.Radius * 0.45f;
                float dSq = delta.sqrMagnitude;
                if (dSq <= effectiveRange * effectiveRange && dSq < bestSq)
                {
                    bestSq = dSq;
                    bestIdx = i;
                }
            }

            if (bestIdx < 0) return false;

            FallenRockInstance hitRock = _activeRocks[bestIdx];
            hitRock.HitPoints--;
            Vector3 hitPos = hitRock.Root.transform.position + Vector3.up * 0.45f;
            _goldManager.SpawnBurstSparks(hitPos, new Color(0.68f, 0.62f, 0.54f), 14);

            if (hitRock.HitPoints <= 0)
            {
                _goldManager.AddBonusScore(15);
                _goldManager.ShowMessage("Cleared fallen rock! (+15 Pts)", 1.8f);
                Destroy(hitRock.Root);
                _activeRocks.RemoveAt(bestIdx);
            }
            else
            {
                hitRock.Root.transform.localScale *= 0.86f;
                _goldManager.ShowMessage("Cracked rock — hit again with [F]!", 1.3f);
            }

            return true;
        }

        // =====================================================================
        // LAYER 2: FREQUENT LOOSE CEILING ROCKFALLS (NO GROUND CIRCLE)
        // =====================================================================

        private void UpdateLayer2Rockfalls(float dt)
        {
            for (int i = _activeRocks.Count - 1; i >= 0; i--)
            {
                FallenRockInstance rock = _activeRocks[i];
                if (rock == null || rock.Root == null)
                {
                    _activeRocks.RemoveAt(i);
                    continue;
                }

                rock.Age += dt;
                if (rock.Landed)
                {
                    EnforceRockSeparation(rock);

                    if (rock.Age >= rock.MaxLifetime - 1.2f)
                    {
                        float t = Mathf.Clamp01((rock.Age - (rock.MaxLifetime - 1.2f)) / 1.2f);
                        rock.Root.transform.localScale = Vector3.Lerp(rock.Root.transform.localScale, Vector3.one * 0.01f, dt * 4f);
                        if (t >= 1f)
                        {
                            Destroy(rock.Root);
                            _activeRocks.RemoveAt(i);
                        }
                    }
                }
            }

            _nextRockTimer -= dt;
            if (_nextRockTimer <= 0f)
            {
                _nextRockTimer = UnityEngine.Random.Range(3.0f, 4.5f);
                if (_activeRocks.Count < 6)
                {
                    StartCoroutine(RealisticRockfallRoutine());
                    // Frequent cluster rockfall: 55% chance to drop a second boulder nearby if cap allows
                    if (_activeRocks.Count < 5 && UnityEngine.Random.value < 0.55f)
                    {
                        StartCoroutine(DelayedSecondaryRockfallRoutine(UnityEngine.Random.Range(0.45f, 0.85f)));
                    }
                }
            }
        }

        private IEnumerator DelayedSecondaryRockfallRoutine(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (_currentLayer == 1 && !_goldManager.IsDead && _activeRocks.Count < 6)
            {
                yield return RealisticRockfallRoutine();
            }
        }

        private void EnforceRockSeparation(FallenRockInstance rock)
        {
            if (_player == null || rock == null || rock.Root == null) return;
            Vector3 pPos = _player.position;
            Vector3 rPos = rock.Root.transform.position;
            if (Mathf.Abs(pPos.y - rPos.y) > 2.0f) return;

            Vector3 diff = pPos - rPos;
            diff.y = 0f;
            float minDist = rock.Radius + 0.42f;
            float dist = diff.magnitude;
            if (dist < minDist)
            {
                Vector3 pushDir = dist > 0.001f ? (diff / dist) : Vector3.right;
                float pushAmt = (minDist - dist) + 0.04f;
                if (_pmc != null)
                    _pmc.PushOutOfObstacle(pushDir * pushAmt);
            }
        }

        private IEnumerator RealisticRockfallRoutine()
        {
            if (!TryPickSafeCavernSpot(out Vector3 targetFloor, out _, allowNearPlayer: true))
                yield break;

            float ceilingY = FindCeilingY(targetFloor, _floorY + 4.4f);

            if (!_shownL2Hint)
            {
                _shownL2Hint = true;
                _goldManager.ShowMessage("Watch above! Pebbles indicate heavy ceiling rockfalls!", 2.6f);
            }

            // Phase 1: Natural pebble & grit cascade from ceiling (NO floor circle)
            int pebbleCount = 11;
            for (int i = 0; i < pebbleCount; i++)
            {
                if (_currentLayer != 1 || _goldManager.IsDead) yield break;

                Vector3 offset = new Vector3(
                    UnityEngine.Random.Range(-0.62f, 0.62f),
                    UnityEngine.Random.Range(-0.15f, 0.1f),
                    UnityEngine.Random.Range(-0.62f, 0.62f)
                );
                StartCoroutine(DropPebbleCoroutine(
                    new Vector3(targetFloor.x + offset.x, ceilingY + offset.y, targetFloor.z + offset.z),
                    targetFloor.y + 0.04f
                ));
                yield return new WaitForSeconds(0.10f);
            }

            yield return new WaitForSeconds(0.18f);
            if (_currentLayer != 1 || _goldManager.IsDead) yield break;

            // Phase 2: Solid falling boulder
            FallenRockInstance rock = CreateJaggedRock(new Vector3(targetFloor.x, ceilingY - 0.15f, targetFloor.z));
            _activeRocks.Add(rock);

            float fallVel = 1.8f;
            float targetLandY = targetFloor.y + rock.Radius * 0.52f;
            bool hitPlayer = false;

            while (rock.Root != null && rock.Root.transform.position.y > targetLandY)
            {
                if (_currentLayer != 1 || _goldManager.IsDead) yield break;

                fallVel += 16.0f * Time.deltaTime;
                Vector3 pos = rock.Root.transform.position;
                pos.y -= fallVel * Time.deltaTime;
                if (pos.y < targetLandY) pos.y = targetLandY;
                rock.Root.transform.position = pos;
                rock.Root.transform.Rotate(new Vector3(45f, 70f, 30f) * Time.deltaTime, Space.Self);

                // Anti-clip + impact check while descending through player height
                if (_player != null)
                {
                    Vector3 pPos = _player.position;
                    float dy = pos.y - pPos.y;
                    if (dy >= -0.25f && dy <= 2.0f)
                    {
                        Vector3 diff = pPos - pos;
                        diff.y = 0f;
                        float minDist = rock.Radius + 0.45f;
                        if (diff.magnitude < minDist)
                        {
                            Vector3 pushDir = diff.sqrMagnitude > 0.0001f ? diff.normalized : Vector3.right;
                            float pushMag = (minDist - diff.magnitude) + 0.15f;
                            if (_pmc != null)
                                _pmc.PushOutOfObstacle(pushDir * pushMag);

                            if (!hitPlayer)
                            {
                                hitPlayer = true;
                                _goldManager.DamagePlayerFromHazard(1, "Falling Mine Rock");
                                _goldManager.SpawnBurstSparks(pos, new Color(0.75f, 0.65f, 0.55f), 16);
                            }
                        }
                    }
                }

                yield return null;
            }

            if (rock.Root != null)
            {
                rock.Landed = true;
                EnforceRockSeparation(rock);
                _goldManager.SpawnBurstSparks(targetFloor + Vector3.up * 0.12f, new Color(0.55f, 0.50f, 0.44f), 14);
            }
        }

        private IEnumerator DropPebbleCoroutine(Vector3 startPos, float groundY)
        {
            EnsureHazardRoot();
            GameObject pebble = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pebble.name = "CeilingPebble";
            pebble.transform.SetParent(_hazardRoot, false);
            pebble.transform.position = startPos;
            pebble.transform.rotation = UnityEngine.Random.rotation;
            float sz = UnityEngine.Random.Range(0.055f, 0.11f);
            pebble.transform.localScale = new Vector3(sz * 1.2f, sz * 0.8f, sz);
            Destroy(pebble.GetComponent<Collider>());

            Renderer r = pebble.GetComponent<Renderer>();
            if (r != null)
                r.material = CreateOpaqueLitMaterial(new Color(0.36f, 0.32f, 0.28f), 0.2f);

            float velY = -0.8f;
            bool bounced = false;
            float life = 0f;
            while (pebble != null && life < 1.6f)
            {
                life += Time.deltaTime;
                velY -= 14f * Time.deltaTime;
                Vector3 p = pebble.transform.position;
                p.y += velY * Time.deltaTime;
                if (p.y <= groundY)
                {
                    p.y = groundY;
                    if (!bounced)
                    {
                        bounced = true;
                        velY = UnityEngine.Random.Range(1.3f, 2.2f);
                    }
                    else
                    {
                        velY = 0f;
                    }
                }
                pebble.transform.position = p;
                pebble.transform.Rotate(Vector3.one * 220f * Time.deltaTime);
                yield return null;
            }

            if (pebble != null) Destroy(pebble);
        }

        private FallenRockInstance CreateJaggedRock(Vector3 worldPos)
        {
            EnsureHazardRoot();
            GameObject root = new GameObject("Falling_Mine_Rock");
            root.transform.SetParent(_hazardRoot, false);
            root.transform.position = worldPos;

            float radius = UnityEngine.Random.Range(0.56f, 0.72f);
            Material rockMat = CreateOpaqueLitMaterial(new Color(0.28f, 0.25f, 0.23f), 0.18f);

            int lobes = 4;
            for (int i = 0; i < lobes; i++)
            {
                GameObject chunk = GameObject.CreatePrimitive(i % 2 == 0 ? PrimitiveType.Sphere : PrimitiveType.Cube);
                chunk.name = "RockChunk_" + i;
                chunk.transform.SetParent(root.transform, false);
                Destroy(chunk.GetComponent<Collider>());

                Vector3 off = (i == 0) ? Vector3.zero : UnityEngine.Random.insideUnitSphere * (radius * 0.35f);
                chunk.transform.localPosition = off;
                chunk.transform.localRotation = UnityEngine.Random.rotation;
                chunk.transform.localScale = new Vector3(
                    radius * UnityEngine.Random.Range(1.05f, 1.45f),
                    radius * UnityEngine.Random.Range(0.85f, 1.25f),
                    radius * UnityEngine.Random.Range(1.05f, 1.4f)
                );

                Renderer mr = chunk.GetComponent<Renderer>();
                if (mr != null) mr.material = rockMat;
            }

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.size = Vector3.one * (radius * 1.55f);

            return new FallenRockInstance
            {
                Root = root,
                SolidCollider = col,
                Radius = radius,
                Landed = false,
                HitPoints = 2,
                Age = 0f
            };
        }

        // =====================================================================
        // LAYER 3: EARTHY LANDSLIDE DUST & FLICKERING LANTERNS (NO. 3)
        //          + REALISTIC GROUNDWATER SEEPAGE (NO. 2)
        // Never touches RenderSettings.fog (prevents cyan shader recompile!)
        // =====================================================================

        private void UpdateLayer3Hazards(float dt)
        {
            UpdateToxicGasVents(dt);
            UpdateLandslideDustAndLights(dt);
            UpdateGroundwaterSeepages(dt);
            if (_pmc != null)
            {
                float combinedTremor = Mathf.Max(
                    _landslideDustActive ? _dustVeilEnvelope * 0.85f : 0f,
                    _gasChokeEnvelope * 0.48f
                );
                _pmc.SetCameraTremor(combinedTremor);
            }
        }

        private void CacheLayer3Lanterns()
        {
            if (_l3LightsCached) return;
            _l3LightsCached = true;
            _l3LanternLights.Clear();

            string[] lightNames = new string[]
            {
                "L3_Lentera_1_Light",
                "L3_Lentera_2_Light",
                "L3_Lentera_3_Light",
                "L3_Lentera_4_Light",
                "L3_Lentera_5_Light"
            };

            for (int i = 0; i < lightNames.Length; i++)
            {
                GameObject go = GameObject.Find(lightNames[i]);
                if (go == null) continue;
                Light l = go.GetComponent<Light>();
                if (l == null) continue;

                _l3LanternLights.Add(new CachedSceneLight
                {
                    Light = l,
                    OriginalIntensity = l.intensity,
                    OriginalColor = l.color,
                    PhaseOffset = i * 1.73f + 0.4f
                });
            }
        }

        private void RestoreLayer3Atmosphere()
        {
            _dustVeilEnvelope = 0f;
            if (_pmc != null) _pmc.SetCameraTremor(0f);
            if (_dustVeilRoot != null) _dustVeilRoot.SetActive(false);

            for (int i = 0; i < _l3LanternLights.Count; i++)
            {
                CachedSceneLight entry = _l3LanternLights[i];
                if (entry != null && entry.Light != null)
                {
                    entry.Light.intensity = entry.OriginalIntensity;
                    entry.Light.color = entry.OriginalColor;
                }
            }
        }

        private void EnsureDustVeilPlanes()
        {
            if (_dustVeilRoot != null) return;

            _dustVeilRoot = new GameObject("L3_DustVisionVeil");
            _dustCurtainDepths = new float[] { 5.4f, 8.4f, 12.2f };
            _dustCurtainPeakAlphas = new float[] { 0.36f, 0.50f, 0.62f };
            _dustCurtainColors = new Color[]
            {
                new Color(0.36f, 0.30f, 0.24f, 0f),
                new Color(0.26f, 0.21f, 0.17f, 0f),
                new Color(0.18f, 0.14f, 0.11f, 0f)
            };
            _dustCurtainTransforms = new Transform[3];
            _dustCurtainMats = new Material[3];

            Texture2D dustTex = GetSoftDustTexture();
            for (int i = 0; i < 3; i++)
            {
                GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Quad);
                plane.name = "DustDepthPlane_" + i;
                plane.transform.SetParent(_dustVeilRoot.transform, false);
                Destroy(plane.GetComponent<Collider>());

                Material mat = CreateSpriteQuadMaterial(dustTex, _dustCurtainColors[i]);
                Renderer r = plane.GetComponent<Renderer>();
                if (r != null)
                {
                    r.material = mat;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }

                _dustCurtainTransforms[i] = plane.transform;
                _dustCurtainMats[i] = mat;
            }

            _dustVeilRoot.SetActive(false);
        }

        private void LateUpdate()
        {
            if (_dustVeilEnvelope <= 0.005f || _currentLayer != 2)
            {
                if (_dustVeilRoot != null && _dustVeilRoot.activeSelf)
                    _dustVeilRoot.SetActive(false);
                return;
            }

            Camera cam = Camera.main;
            if (cam == null) return;

            EnsureDustVeilPlanes();
            if (!_dustVeilRoot.activeSelf) _dustVeilRoot.SetActive(true);

            Transform ct = cam.transform;
            float fovScale = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 2.0f * Mathf.Max(1.35f, cam.aspect);

            for (int i = 0; i < _dustCurtainTransforms.Length; i++)
            {
                Transform pt = _dustCurtainTransforms[i];
                if (pt == null) continue;

                float depth = _dustCurtainDepths[i];
                float driftX = Mathf.Sin(Time.time * (1.1f + i * 0.3f) + i) * 0.45f;
                float driftY = Mathf.Cos(Time.time * (0.9f + i * 0.25f) + i * 2f) * 0.28f;

                pt.position = ct.position + ct.forward * depth + ct.right * driftX + ct.up * driftY;
                pt.rotation = Quaternion.LookRotation(ct.forward, ct.up) * Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 0.45f + i) * 14f);

                float span = depth * fovScale * 2.2f;
                pt.localScale = new Vector3(span, span, 1f);

                Color c = _dustCurtainColors[i];
                c.a = _dustCurtainPeakAlphas[i] * _dustVeilEnvelope;
                if (_dustCurtainMats[i] != null) _dustCurtainMats[i].color = c;
            }
        }

        private void OnGUI()
        {
            if (_currentLayer != 2) return;
            if (TambangEmasMenuManager.IsMenuOpen) return;

            if (_dustVeilEnvelope <= 0.005f && _gasChokeEnvelope <= 0.005f) return;

            // Higher GUI.depth draws UNDER GoldDigManager HUD & compass (which use default depth 0)
            int prevDepth = GUI.depth;
            Color prevCol = GUI.color;
            GUI.depth = 50;

            if (_dustVeilEnvelope > 0.005f)
            {
                GUI.color = new Color(0.32f, 0.26f, 0.20f, 0.54f * _dustVeilEnvelope);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), GetDustVignetteTexture(), ScaleMode.StretchToFill);
            }

            if (_gasChokeEnvelope > 0.005f)
            {
                GUI.color = new Color(0.42f, 0.44f, 0.16f, 0.42f * _gasChokeEnvelope);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), GetDustVignetteTexture(), ScaleMode.StretchToFill);
            }

            GUI.color = prevCol;
            GUI.depth = prevDepth;
        }

        // =====================================================================
        // LAYER 3: REALISTIC TOXIC MINE GAS VENTS (-1 HP ON EXPOSURE)
        // =====================================================================

        private void UpdateToxicGasVents(float dt)
        {
            if (_gasDamageCooldown > 0f)
                _gasDamageCooldown -= dt;

            bool playerInsideGas = false;

            for (int i = _activeGasVents.Count - 1; i >= 0; i--)
            {
                GasVentInstance vent = _activeGasVents[i];
                if (vent == null || vent.Root == null)
                {
                    _activeGasVents.RemoveAt(i);
                    continue;
                }

                vent.Age += dt;
                float activeEnd = vent.WarningDuration + vent.ActiveDuration;
                float totalDuration = activeEnd + vent.FadeDuration;

                if (vent.Age >= totalDuration)
                {
                    Destroy(vent.Root);
                    _activeGasVents.RemoveAt(i);
                    continue;
                }

                // Begin dense toxic ground-hugging cloud after fissure hiss warning
                if (!vent.CloudStarted && vent.Age >= vent.WarningDuration * 0.65f)
                {
                    vent.CloudStarted = true;
                    if (vent.CloudPs != null) vent.CloudPs.Play();
                }

                // Stop emission cleanly during dissipation phase
                if (!vent.EmissionStopped && vent.Age >= activeEnd)
                {
                    vent.EmissionStopped = true;
                    if (vent.JetPs != null) vent.JetPs.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                    if (vent.CloudPs != null) vent.CloudPs.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                }

                // Subtle sulfur vent flicker light at crack base
                if (vent.VentLight != null)
                {
                    float env = vent.Age < vent.WarningDuration
                        ? Mathf.Clamp01(vent.Age / vent.WarningDuration)
                        : (vent.Age >= activeEnd ? Mathf.Clamp01(1f - (vent.Age - activeEnd) / vent.FadeDuration) : 1f);
                    float flicker = 0.72f + 0.28f * Mathf.Sin(Time.time * 9.5f + i * 1.4f);
                    vent.VentLight.intensity = 1.6f * env * flicker;
                }

                // Inhalation hazard check during active cloud window
                if (_player != null && vent.Age >= vent.WarningDuration && vent.Age < activeEnd + 0.35f)
                {
                    Vector3 pPos = _player.position;
                    if (Mathf.Abs(pPos.y - vent.Center.y) <= 2.2f)
                    {
                        Vector2 dxz = new Vector2(pPos.x - vent.Center.x, pPos.z - vent.Center.z);
                        if (dxz.sqrMagnitude <= vent.Radius * vent.Radius)
                        {
                            playerInsideGas = true;
                        }
                    }
                }
            }

            if (playerInsideGas)
            {
                _gasChokeEnvelope = Mathf.MoveTowards(_gasChokeEnvelope, 1f, dt * 4.0f);
                _gasExposureAccum += dt;
                if (_pmc != null)
                {
                    _pmc.ApplySurfaceHazardEffect(0.66f, Vector3.zero, 0.16f);
                }

                if (_gasExposureAccum >= 0.22f && _gasDamageCooldown <= 0f)
                {
                    _gasDamageCooldown = 1.25f;
                    _goldManager.DamagePlayerFromHazard(1, "Toxic Mine Gas");
                }
            }
            else
            {
                _gasChokeEnvelope = Mathf.MoveTowards(_gasChokeEnvelope, 0f, dt * 3.0f);
                _gasExposureAccum = Mathf.Max(0f, _gasExposureAccum - dt * 1.5f);
            }

            _nextGasVentTimer -= dt;
            if (_nextGasVentTimer <= 0f)
            {
                _nextGasVentTimer = UnityEngine.Random.Range(3.1f, 4.4f);
                if (_activeGasVents.Count < 4)
                {
                    SpawnRealisticGasVent();
                }
            }
        }

        private void SpawnRealisticGasVent()
        {
            if (!TryPickSafeGasSpot(out Vector3 floorPos))
                return;

            EnsureHazardRoot();
            GameObject root = new GameObject("Gas_Fissure_Vent");
            root.transform.SetParent(_hazardRoot, false);
            root.transform.position = floorPos;

            // Natural dark charred floor crack (3 jagged low stone lips + dark fissure slit — no neon discs)
            Material charredRockMat = CreateOpaqueLitMaterial(new Color(0.11f, 0.10f, 0.08f), 0.15f);
            Material crackCoreMat = CreateOpaqueLitMaterial(new Color(0.03f, 0.03f, 0.02f), 0.05f);

            GameObject slit = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slit.name = "FissureSlit";
            slit.transform.SetParent(root.transform, false);
            slit.transform.localPosition = new Vector3(0f, 0.008f, 0f);
            slit.transform.localRotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 180f), 0f);
            slit.transform.localScale = new Vector3(0.75f, 0.02f, 0.18f);
            Destroy(slit.GetComponent<Collider>());
            Renderer slitRend = slit.GetComponent<Renderer>();
            if (slitRend != null) slitRend.material = crackCoreMat;

            for (int k = 0; k < 4; k++)
            {
                GameObject shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
                shard.name = "FissureShard_" + k;
                shard.transform.SetParent(root.transform, false);
                float ang = k * 90f + UnityEngine.Random.Range(-22f, 22f);
                float rad = UnityEngine.Random.Range(0.24f, 0.42f);
                shard.transform.localPosition = new Vector3(
                    Mathf.Cos(ang * Mathf.Deg2Rad) * rad,
                    0.025f,
                    Mathf.Sin(ang * Mathf.Deg2Rad) * rad
                );
                shard.transform.localRotation = Quaternion.Euler(
                    UnityEngine.Random.Range(-14f, 14f),
                    ang + UnityEngine.Random.Range(-20f, 20f),
                    UnityEngine.Random.Range(-14f, 14f)
                );
                shard.transform.localScale = new Vector3(
                    UnityEngine.Random.Range(0.26f, 0.45f),
                    UnityEngine.Random.Range(0.06f, 0.11f),
                    UnityEngine.Random.Range(0.16f, 0.28f)
                );
                Destroy(shard.GetComponent<Collider>());
                Renderer sr = shard.GetComponent<Renderer>();
                if (sr != null) sr.material = charredRockMat;
            }

            // Faint sickly sulfur glow right inside the fissure mouth
            GameObject lightGo = new GameObject("VentSulfurLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            Light ventLight = lightGo.AddComponent<Light>();
            ventLight.type = LightType.Point;
            ventLight.color = new Color(0.72f, 0.76f, 0.24f);
            ventLight.range = 4.2f;
            ventLight.intensity = 0f;

            // ParticleSystem A: Sharp hissing vapor jet directly out of floor crack (telegraphs leak first!)
            ParticleSystem jetPs = CreateGasJetParticleSystem(root.transform);
            // ParticleSystem B: Realistic murky ground-hugging toxic sulfur/methane cloud
            ParticleSystem cloudPs = CreateGasCloudParticleSystem(root.transform);

            jetPs.Play();

            _activeGasVents.Add(new GasVentInstance
            {
                Root = root,
                JetPs = jetPs,
                CloudPs = cloudPs,
                VentLight = ventLight,
                Center = floorPos,
                Radius = UnityEngine.Random.Range(2.35f, 2.75f),
                Age = 0f,
                WarningDuration = 1.4f,
                ActiveDuration = UnityEngine.Random.Range(6.8f, 8.2f),
                FadeDuration = 1.8f,
                CloudStarted = false,
                EmissionStopped = false
            });

            if (!_shownL3GasHint)
            {
                _shownL3GasHint = true;
                _goldManager.ShowMessage("Toxic sulfur gas leaking from cave fissures! Stay clear of the fumes!", 3.0f);
            }
        }

        private ParticleSystem CreateGasJetParticleSystem(Transform parent)
        {
            GameObject go = new GameObject("FissureJet_PS");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); // Emit straight UP

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            psr.material = CreateSpriteDustMaterial();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sortingOrder = 3;

            var main = ps.main;
            main.loop = true;
            main.duration = 1.0f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.35f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 2.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.68f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.62f, 0.64f, 0.28f, 0.34f),
                new Color(0.46f, 0.49f, 0.22f, 0.26f)
            );
            main.gravityModifier = -0.06f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 24f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 20f;
            shape.radius = 0.14f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.35f),
                new Keyframe(0.5f, 1.0f),
                new Keyframe(1f, 1.55f)
            ));

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(new Color(0.66f, 0.68f, 0.30f), 0f),
                    new GradientColorKey(new Color(0.48f, 0.52f, 0.24f), 0.6f),
                    new GradientColorKey(new Color(0.36f, 0.38f, 0.22f), 1f)
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(0.15f, 0f),
                    new GradientAlphaKey(0.95f, 0.20f),
                    new GradientAlphaKey(0f, 1f)
                }
            );
            colOverLife.color = new ParticleSystem.MinMaxGradient(g);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            return ps;
        }

        private ParticleSystem CreateGasCloudParticleSystem(Transform parent)
        {
            GameObject go = new GameObject("ToxicMist_PS");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.32f, 0f);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            psr.material = CreateSpriteDustMaterial();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sortingOrder = 2;

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 2.0f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.4f, 2.5f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            // Realistic murky sulfur/methane fume tones — NOT neon green cubes/spheres
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.54f, 0.56f, 0.24f, 0.22f),
                new Color(0.35f, 0.39f, 0.19f, 0.16f)
            );
            main.gravityModifier = -0.02f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 20f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.65f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
            vel.y = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
            vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.45f),
                new Keyframe(0.35f, 1.0f),
                new Keyframe(1f, 1.35f)
            ));

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(new Color(0.56f, 0.58f, 0.26f), 0f),
                    new GradientColorKey(new Color(0.42f, 0.46f, 0.22f), 0.55f),
                    new GradientColorKey(new Color(0.30f, 0.33f, 0.18f), 1f)
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.25f),
                    new GradientAlphaKey(0.75f, 0.70f),
                    new GradientAlphaKey(0f, 1f)
                }
            );
            colOverLife.color = new ParticleSystem.MinMaxGradient(g);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            return ps;
        }

        private bool TryPickSafeGasSpot(out Vector3 floorPos)
        {
            floorPos = Vector3.zero;
            for (int attempt = 0; attempt < 20; attempt++)
            {
                if (!TryPickSafeCavernSpot(out Vector3 cand, out _, allowNearPlayer: attempt < 10))
                    continue;

                bool tooClose = false;
                for (int j = 0; j < _activeGasVents.Count; j++)
                {
                    if (_activeGasVents[j] == null) continue;
                    Vector3 d = _activeGasVents[j].Center - cand;
                    d.y = 0f;
                    if (d.sqrMagnitude < 2.8f * 2.8f)
                    {
                        tooClose = true;
                        break;
                    }
                }
                if (tooClose) continue;

                floorPos = cand;
                return true;
            }
            return false;
        }

        private void UpdateLandslideDustAndLights(float dt)
        {
            if (!_landslideDustActive)
            {
                _dustVeilEnvelope = 0f;

                _nextLandslideTimer -= dt;
                if (_nextLandslideTimer <= 0f)
                {
                    _landslideDustActive = true;
                    _landslideElapsed = 0f;
                    _landslideTotalDuration = UnityEngine.Random.Range(3.6f, 4.2f);
                    _dustBurstAccum = 0f;
                    _dripDebrisAccum = 0f;

                    if (!_shownL3DustHint)
                    {
                        _shownL3DustHint = true;
                        _goldManager.ShowMessage("Tremor! Thick mining dust narrows visibility — follow your HUD compass!", 2.8f);
                    }
                }
                return;
            }

            _landslideElapsed += dt;
            float norm = Mathf.Clamp01(_landslideElapsed / _landslideTotalDuration);

            // Envelope over 3.6–4.2s: fast dusty buildup (0..0.20), thick narrowing haze (0.20..0.75), smooth clear (0.75..1.0)
            float intensityEnv;
            if (norm < 0.20f)
                intensityEnv = Mathf.SmoothStep(0f, 1f, norm / 0.20f);
            else if (norm < 0.75f)
                intensityEnv = 1f;
            else
                intensityEnv = Mathf.SmoothStep(1f, 0f, (norm - 0.75f) / 0.25f);

            _dustVeilEnvelope = intensityEnv;

            // 1. Realistic lantern flicker (dims strongly & flickers while HUD compass stays clear)
            float now = Time.time;
            for (int i = 0; i < _l3LanternLights.Count; i++)
            {
                CachedSceneLight entry = _l3LanternLights[i];
                if (entry == null || entry.Light == null) continue;

                float n1 = Mathf.PerlinNoise(now * 8.5f + entry.PhaseOffset, 0.37f);
                float n2 = Mathf.PerlinNoise(now * 21.0f + entry.PhaseOffset * 2.1f, 2.15f);
                float dip = (n1 * 0.65f + n2 * 0.35f);
                float minFactor = Mathf.Lerp(1.0f, 0.14f, intensityEnv);
                float maxFactor = Mathf.Lerp(1.0f, 0.72f, intensityEnv);
                float factor = Mathf.Lerp(minFactor, maxFactor, dip);

                entry.Light.intensity = entry.OriginalIntensity * factor;
                entry.Light.color = Color.Lerp(entry.OriginalColor, new Color(1.0f, 0.70f, 0.38f), intensityEnv * 0.35f);
            }

            // 2. Emit thick earthy mine dust clouds + ceiling grit during tremor
            if (norm < 0.78f)
            {
                _dripDebrisAccum += dt;
                if (_dripDebrisAccum >= 0.16f)
                {
                    _dripDebrisAccum = 0f;
                    SpawnCeilingGritSpeck();
                }

                _dustBurstAccum += dt;
                float burstInterval = Mathf.Lerp(0.45f, 0.24f, intensityEnv);
                if (_dustBurstAccum >= burstInterval)
                {
                    _dustBurstAccum = 0f;
                    SpawnEarthyDustCloudBurst();
                }
            }

            if (norm >= 1f)
            {
                RestoreLayer3Atmosphere();
                _landslideDustActive = false;
                _nextLandslideTimer = UnityEngine.Random.Range(7.4f, 10.2f);
            }
        }

        private void SpawnCeilingGritSpeck()
        {
            if (_player == null) return;
            float px = Mathf.Clamp(_player.position.x + UnityEngine.Random.Range(-7.5f, 7.5f), -8.8f, 8.8f);
            float pz = Mathf.Clamp(_player.position.z + UnityEngine.Random.Range(-6.0f, 8.0f), 3.0f, _tunnelStartZ - 1.5f);
            float ceilingY = FindCeilingY(new Vector3(px, _floorY, pz), _floorY + 4.3f);
            StartCoroutine(DropPebbleCoroutine(new Vector3(px, ceilingY - 0.1f, pz), _floorY + 0.03f));
        }

        private void SpawnEarthyDustCloudBurst()
        {
            if (_player == null) return;
            EnsureHazardRoot();

            bool fromWall = UnityEngine.Random.value < 0.45f;
            float baseZ = Mathf.Clamp(_player.position.z + UnityEngine.Random.Range(-5.5f, 9.0f), 3.2f, _tunnelStartZ - 1.4f);

            Vector3 spawnPos;
            Vector3 driftDir;
            if (fromWall)
            {
                float side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
                float wallX = FindWallX(baseZ, side);
                spawnPos = new Vector3(wallX - side * 0.45f, _floorY + UnityEngine.Random.Range(1.4f, 3.2f), baseZ);
                driftDir = new Vector3(-side * 1.15f, -0.35f, 0f);
            }
            else
            {
                float x = Mathf.Clamp(_player.position.x + UnityEngine.Random.Range(-6.5f, 6.5f), -8.2f, 8.2f);
                float ceilingY = FindCeilingY(new Vector3(x, _floorY, baseZ), _floorY + 4.2f);
                spawnPos = new Vector3(x, ceilingY - 0.30f, baseZ);
                driftDir = new Vector3(UnityEngine.Random.Range(-0.25f, 0.25f), -0.85f, UnityEngine.Random.Range(-0.25f, 0.25f));
            }

            GameObject go = new GameObject("LandslideDust_PS");
            go.transform.SetParent(_hazardRoot, false);
            go.transform.position = spawnPos;

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            psr.material = CreateSpriteDustMaterial();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sortingOrder = 2;

            var main = ps.main;
            main.loop = false;
            main.duration = 2.6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.05f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            // Warm natural earthy rock/soil dust tones — NEVER blue/cyan
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.42f, 0.36f, 0.29f, 0.28f),
                new Color(0.30f, 0.25f, 0.20f, 0.22f)
            );
            main.gravityModifier = 0.04f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 5, 8) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.55f;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            float vxA = driftDir.x * 0.7f, vxB = driftDir.x * 1.25f;
            float vyA = driftDir.y * 0.6f, vyB = driftDir.y * 1.15f;
            vel.x = new ParticleSystem.MinMaxCurve(Mathf.Min(vxA, vxB), Mathf.Max(vxA, vxB));
            vel.y = new ParticleSystem.MinMaxCurve(Mathf.Min(vyA, vyB), Mathf.Max(vyA, vyB));
            vel.z = new ParticleSystem.MinMaxCurve(driftDir.z - 0.35f, driftDir.z + 0.35f);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            AnimationCurve sizeCurve = new AnimationCurve(
                new Keyframe(0f, 0.35f),
                new Keyframe(0.35f, 0.95f),
                new Keyframe(1f, 1.45f)
            );
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(new Color(0.45f, 0.39f, 0.32f), 0f),
                    new GradientColorKey(new Color(0.36f, 0.31f, 0.25f), 0.6f),
                    new GradientColorKey(new Color(0.28f, 0.24f, 0.19f), 1f)
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.22f),
                    new GradientAlphaKey(0.75f, 0.65f),
                    new GradientAlphaKey(0f, 1f)
                }
            );
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            ps.Play();
        }

        // =====================================================================
        // LAYER 3: REALISTIC GROUNDWATER SEEPAGE (NO. 2)
        // Originating organically from wall seams or ceiling cracks
        // Uses textured Quad puddles with Sprites/Default (no shader stall!)
        // =====================================================================

        private void UpdateGroundwaterSeepages(float dt)
        {
            for (int i = _activeSeepages.Count - 1; i >= 0; i--)
            {
                SeepagePoolInstance pool = _activeSeepages[i];
                if (pool == null || pool.Root == null)
                {
                    _activeSeepages.RemoveAt(i);
                    continue;
                }

                pool.Age += dt;
                float totalDuration = pool.GrowDuration + pool.HoldDuration + pool.FadeDuration;
                if (pool.Age >= totalDuration)
                {
                    DestroySeepage(pool);
                    _activeSeepages.RemoveAt(i);
                    continue;
                }

                // Dripping drops from ceiling crack or wall seam during growth & active hold
                if (pool.Age < pool.GrowDuration + pool.HoldDuration - 0.5f)
                {
                    pool.DripTimer -= dt;
                    if (pool.DripTimer <= 0f)
                    {
                        pool.DripTimer = pool.IsWallSeep ? UnityEngine.Random.Range(0.22f, 0.36f) : UnityEngine.Random.Range(0.18f, 0.32f);
                        StartCoroutine(DropSeepageDropletCoroutine(pool.DripOrigin, pool.Center, pool.IsWallSeep));
                    }

                    if (pool.Age > 0.65f)
                    {
                        pool.RippleTimer -= dt;
                        if (pool.RippleTimer <= 0f)
                        {
                            pool.RippleTimer = UnityEngine.Random.Range(0.55f, 0.85f);
                            StartCoroutine(SpawnSurfaceRippleCoroutine(pool.Center + Vector3.up * 0.025f, pool.OuterRadius * 0.65f));
                        }
                    }
                }

                // Smooth organic puddle spread + fade envelope
                float fadeFactor = 1f;
                if (pool.Age > pool.GrowDuration + pool.HoldDuration)
                {
                    float fadeU = (pool.Age - (pool.GrowDuration + pool.HoldDuration)) / pool.FadeDuration;
                    fadeFactor = Mathf.SmoothStep(1f, 0f, Mathf.Clamp01(fadeU));
                }

                float growNorm = Mathf.Clamp01(pool.Age / pool.GrowDuration);
                for (int j = 0; j < pool.Lobes.Count; j++)
                {
                    SeepageLobe lobe = pool.Lobes[j];
                    if (lobe.Transform == null) continue;

                    float localU = Mathf.Clamp01((growNorm - lobe.DelayFraction) / Mathf.Max(0.2f, 1f - lobe.DelayFraction));
                    float spread = Mathf.SmoothStep(0.04f, 1f, localU);
                    lobe.Transform.localScale = new Vector3(
                        lobe.TargetScale.x * spread,
                        lobe.TargetScale.y * spread,
                        1f
                    );

                    float alphaWave = 0.94f + 0.06f * Mathf.Sin(Time.time * 2.2f + j);
                    Color c = lobe.BaseColor;
                    c.a = lobe.PeakAlpha * Mathf.SmoothStep(0f, 1f, localU) * fadeFactor * alphaWave;
                    if (lobe.Material != null) lobe.Material.color = c;
                }

                // Player wading physics while puddle is meaningfully formed
                if (_player != null && growNorm > 0.35f && fadeFactor > 0.25f)
                {
                    Vector3 pPos = _player.position;
                    if (Mathf.Abs(pPos.y - pool.Center.y) <= 1.1f)
                    {
                        Vector2 pXZ = new Vector2(pPos.x - pool.Center.x, pPos.z - pool.Center.z);
                        float effectiveR = pool.OuterRadius * Mathf.Lerp(0.35f, 0.92f, growNorm);
                        if (pXZ.sqrMagnitude <= effectiveR * effectiveR)
                        {
                            if (_pmc != null)
                            {
                                _pmc.ApplySurfaceHazardEffect(0.58f, pool.FlowDir * 1.35f, 0.16f);
                            }

                            if (_bootSplashCooldown <= 0f && _pmc != null)
                            {
                                _bootSplashCooldown = 0.24f;
                                _goldManager.SpawnBurstSparks(
                                    new Vector3(pPos.x, pool.Center.y + 0.08f, pPos.z),
                                    new Color(0.34f, 0.42f, 0.44f),
                                    4
                                );
                            }
                        }
                    }
                }
            }

            _nextSeepageTimer -= dt;
            if (_nextSeepageTimer <= 0f)
            {
                _nextSeepageTimer = UnityEngine.Random.Range(4.8f, 6.8f);
                if (_activeSeepages.Count < 3)
                {
                    SpawnRealisticGroundwaterSeepage();
                }
            }
        }

        private void SpawnRealisticGroundwaterSeepage()
        {
            if (!TryPickSeepageOrigin(out Vector3 floorCenter, out Vector3 dripOrigin, out Vector3 safeFlowDir, out bool isWallSeep))
                return;

            EnsureHazardRoot();
            GameObject root = new GameObject("Groundwater_Seepage_Pool");
            root.transform.SetParent(_hazardRoot, false);
            root.transform.position = floorCenter;

            float outerRadius = UnityEngine.Random.Range(1.8f, 2.4f);
            SeepagePoolInstance pool = new SeepagePoolInstance
            {
                Root = root,
                Center = floorCenter,
                DripOrigin = dripOrigin,
                FlowDir = safeFlowDir,
                OuterRadius = outerRadius,
                Age = 0f,
                GrowDuration = 2.5f,
                HoldDuration = 6.8f,
                FadeDuration = 2.2f,
                DripTimer = 0.04f,
                RippleTimer = 0.4f,
                IsWallSeep = isWallSeep
            };

            // Earthy dark soaked mud outer lobes + natural murky cave mineral groundwater inner lobes
            Color mudColor = new Color(0.11f, 0.08f, 0.06f, 0f);
            Color waterColor = new Color(0.10f, 0.15f, 0.16f, 0f);
            Texture2D puddleTex = GetOrganicPuddleTexture();

            int totalLobes = 7;
            for (int i = 0; i < totalLobes; i++)
            {
                bool isMud = i < 3;
                GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = isMud ? ("SoakedMudLobe_" + i) : ("SeepWaterLobe_" + (i - 3));
                quad.transform.SetParent(root.transform, false);
                Destroy(quad.GetComponent<Collider>());

                float angle = (i * 1.45f) + UnityEngine.Random.Range(-0.4f, 0.4f);
                float offsetDist = (i == 3) ? 0.05f : outerRadius * UnityEngine.Random.Range(0.15f, 0.36f);
                Vector3 localPos = new Vector3(
                    Mathf.Cos(angle) * offsetDist + safeFlowDir.x * (isWallSeep ? 0.35f : 0.12f),
                    isMud ? (0.010f + i * 0.0015f) : (0.018f + (i - 3) * 0.0018f),
                    Mathf.Sin(angle) * offsetDist + safeFlowDir.z * (isWallSeep ? 0.35f : 0.12f)
                );
                quad.transform.localPosition = localPos;
                // Quad front points -Z; rotating +90 deg X makes it face straight UP (+Y) cleanly
                quad.transform.localRotation = Quaternion.Euler(90f, UnityEngine.Random.Range(0f, 360f), 0f);

                float lobeDiam = isMud
                    ? outerRadius * UnityEngine.Random.Range(1.45f, 1.85f)
                    : outerRadius * UnityEngine.Random.Range(0.95f, 1.45f);
                Vector3 targetScale = new Vector3(
                    lobeDiam * UnityEngine.Random.Range(0.85f, 1.25f),
                    lobeDiam * UnityEngine.Random.Range(0.85f, 1.25f),
                    1f
                );
                quad.transform.localScale = new Vector3(0.04f, 0.04f, 1f);

                Color baseCol = isMud ? mudColor : waterColor;
                Material mat = CreateSpriteQuadMaterial(puddleTex, baseCol);
                Renderer rend = quad.GetComponent<Renderer>();
                if (rend != null)
                {
                    rend.material = mat;
                    rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    rend.receiveShadows = false;
                }

                pool.Lobes.Add(new SeepageLobe
                {
                    Transform = quad.transform,
                    Material = mat,
                    BaseColor = baseCol,
                    TargetScale = targetScale,
                    DelayFraction = isMud ? UnityEngine.Random.Range(0.10f, 0.28f) : UnityEngine.Random.Range(0.0f, 0.22f),
                    PeakAlpha = isMud ? 0.65f : 0.72f
                });
            }

            _activeSeepages.Add(pool);

            if (!_shownL3SeepageHint)
            {
                _shownL3SeepageHint = true;
                _goldManager.ShowMessage("Groundwater seeping from the cave rock — watch your footing!", 2.5f);
            }
        }

        private IEnumerator DropSeepageDropletCoroutine(Vector3 origin, Vector3 floorCenter, bool isWallSeep)
        {
            EnsureHazardRoot();
            GameObject drop = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            drop.name = "SeepageDroplet";
            drop.transform.SetParent(_hazardRoot, false);

            Vector3 startPos = origin + new Vector3(
                UnityEngine.Random.Range(-0.18f, 0.18f),
                0f,
                UnityEngine.Random.Range(-0.18f, 0.18f)
            );
            drop.transform.position = startPos;
            drop.transform.localScale = new Vector3(0.042f, 0.12f, 0.042f);
            Destroy(drop.GetComponent<Collider>());

            Renderer r = drop.GetComponent<Renderer>();
            if (r != null)
            {
                r.material = CreateOpaqueLitMaterial(new Color(0.28f, 0.35f, 0.36f), 0.85f);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            float velY = -0.6f;
            Vector3 horizVel = isWallSeep
                ? (new Vector3(floorCenter.x - origin.x, 0f, floorCenter.z - origin.z).normalized * UnityEngine.Random.Range(0.4f, 0.9f))
                : Vector3.zero;
            float maxWait = 1.6f;
            float elapsed = 0f;

            while (drop != null && elapsed < maxWait)
            {
                elapsed += Time.deltaTime;
                velY -= 12.5f * Time.deltaTime;
                Vector3 p = drop.transform.position;
                p += horizVel * Time.deltaTime;
                p.y += velY * Time.deltaTime;

                if (p.y <= floorCenter.y + 0.02f)
                    break;

                drop.transform.position = p;
                yield return null;
            }

            if (drop != null) Destroy(drop);
        }

        private IEnumerator SpawnSurfaceRippleCoroutine(Vector3 pos, float maxRadius)
        {
            EnsureHazardRoot();
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ring.name = "WaterRipple";
            ring.transform.SetParent(_hazardRoot, false);
            ring.transform.position = pos + new Vector3(UnityEngine.Random.Range(-0.22f, 0.22f), 0f, UnityEngine.Random.Range(-0.22f, 0.22f));
            ring.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Destroy(ring.GetComponent<Collider>());

            Color baseCol = new Color(0.38f, 0.46f, 0.48f, 0.45f);
            Material mat = CreateSpriteQuadMaterial(GetRippleRingTexture(), baseCol);
            Renderer r = ring.GetComponent<Renderer>();
            if (r != null)
            {
                r.material = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            float duration = 0.75f;
            float t = 0f;
            while (ring != null && t < duration)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / duration);
                float dia = Mathf.Lerp(0.18f, maxRadius * 1.45f, Mathf.SmoothStep(0f, 1f, u));
                ring.transform.localScale = new Vector3(dia, dia, 1f);
                Color c = baseCol;
                c.a = baseCol.a * (1f - u);
                if (mat != null) mat.color = c;
                yield return null;
            }

            if (ring != null) Destroy(ring);
        }

        private void DestroySeepage(SeepagePoolInstance pool)
        {
            if (pool == null) return;
            if (pool.Root != null) Destroy(pool.Root);
        }

        // =====================================================================
        // CAVERN GEOMETRY & CHASM-SAFE SAMPLING HELPERS
        // =====================================================================

        private bool TryPickSafeCavernSpot(out Vector3 floorPos, out Vector3 safeCenterDir, bool allowNearPlayer)
        {
            floorPos = Vector3.zero;
            safeCenterDir = Vector3.forward;

            float minZ = 4.8f;
            float maxZ = Mathf.Max(minZ + 1.5f, _tunnelStartZ - 2.0f);

            for (int attempt = 0; attempt < 20; attempt++)
            {
                float rx;
                float rz;
                if (allowNearPlayer && _player != null && attempt < 12)
                {
                    rx = Mathf.Clamp(_player.position.x + UnityEngine.Random.Range(-5.2f, 5.2f), -7.6f, 7.6f);
                    rz = Mathf.Clamp(_player.position.z + UnityEngine.Random.Range(-2.5f, 6.2f), minZ, maxZ);
                }
                else
                {
                    rx = UnityEngine.Random.Range(-7.6f, 7.6f);
                    rz = UnityEngine.Random.Range(minZ, maxZ);
                }

                if (Mathf.Abs(rx) < 2.6f && rz < 5.2f) continue;

                if (!IsSolidCavernFloor(rx, rz, out float hitY)) continue;
                if (!IsSolidCavernFloor(rx + 1.1f, rz, out _) ||
                    !IsSolidCavernFloor(rx - 1.1f, rz, out _) ||
                    !IsSolidCavernFloor(rx, rz + 1.1f, out _) ||
                    !IsSolidCavernFloor(rx, rz - 1.1f, out _))
                    continue;

                floorPos = new Vector3(rx, hitY, rz);
                safeCenterDir = new Vector3(-Mathf.Sign(rx), 0f, 0f);
                return true;
            }

            return false;
        }

        private bool TryPickSeepageOrigin(out Vector3 floorCenter, out Vector3 dripOrigin, out Vector3 safeFlowDir, out bool isWallSeep)
        {
            floorCenter = Vector3.zero;
            dripOrigin = Vector3.zero;
            safeFlowDir = Vector3.right;
            isWallSeep = false;

            float minZ = 5.2f;
            float maxZ = Mathf.Max(minZ + 1.5f, _tunnelStartZ - 2.4f);

            for (int attempt = 0; attempt < 22; attempt++)
            {
                bool tryWall = (attempt % 2 == 0);
                float rz = (_player != null && attempt < 12)
                    ? Mathf.Clamp(_player.position.z + UnityEngine.Random.Range(-2.5f, 6.5f), minZ, maxZ)
                    : UnityEngine.Random.Range(minZ, maxZ);

                if (tryWall)
                {
                    float side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
                    float wallX = FindWallX(rz, side);
                    float poolX = wallX - side * 1.45f;
                    if (Mathf.Abs(poolX) < 2.6f && rz < 5.4f) continue;

                    if (!IsSolidCavernFloor(poolX, rz, out float hitY)) continue;
                    Vector3 pushCandidate = new Vector3(-side, 0f, 0f);
                    if (!IsSolidCavernFloor(poolX + pushCandidate.x * 1.6f, rz, out _) ||
                        !IsSolidCavernFloor(poolX, rz + 1.3f, out _) ||
                        !IsSolidCavernFloor(poolX, rz - 1.3f, out _))
                        continue;

                    floorCenter = new Vector3(poolX, hitY, rz);
                    dripOrigin = new Vector3(wallX - side * 0.18f, hitY + UnityEngine.Random.Range(2.0f, 2.9f), rz);
                    safeFlowDir = pushCandidate;
                    isWallSeep = true;
                    return true;
                }
                else
                {
                    if (!TryPickSafeCavernSpot(out Vector3 spot, out _, allowNearPlayer: true)) continue;

                    Vector3[] dirs = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
                    Vector3 chosenDir = Vector3.zero;
                    for (int d = 0; d < dirs.Length; d++)
                    {
                        Vector3 testPt = spot + dirs[d] * 2.2f;
                        if (Mathf.Abs(testPt.x) < 2.6f && testPt.z < 5.0f) continue;
                        if (IsSolidCavernFloor(testPt.x, testPt.z, out _))
                        {
                            chosenDir = dirs[d];
                            break;
                        }
                    }

                    if (chosenDir == Vector3.zero) continue;

                    float ceilingY = FindCeilingY(spot, _floorY + 4.35f);
                    floorCenter = spot;
                    dripOrigin = new Vector3(spot.x, ceilingY - 0.12f, spot.z);
                    safeFlowDir = chosenDir;
                    isWallSeep = false;
                    return true;
                }
            }

            return false;
        }

        private bool IsSolidCavernFloor(float x, float z, out float hitY)
        {
            hitY = _floorY;
            Vector3 probe = new Vector3(x, _floorY + 2.4f, z);
            if (Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 4.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (Mathf.Abs(hit.point.y - _floorY) <= 0.78f)
                {
                    hitY = hit.point.y;
                    return true;
                }
            }
            return false;
        }

        private float FindCeilingY(Vector3 floorSpot, float fallbackY)
        {
            Vector3 probe = new Vector3(floorSpot.x, floorSpot.y + 1.2f, floorSpot.z);
            if (Physics.Raycast(probe, Vector3.up, out RaycastHit hit, 5.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                return hit.point.y;
            }
            return fallbackY;
        }

        private float FindWallX(float z, float sideSign)
        {
            Vector3 probe = new Vector3(0f, _floorY + 1.0f, z);
            if (Physics.Raycast(probe, new Vector3(sideSign, 0f, 0f), out RaycastHit hit, 12.0f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (Mathf.Abs(hit.point.x) >= 4.2f)
                    return hit.point.x;
            }
            return sideSign * 8.6f;
        }

        // =====================================================================
        // SHADER-SAFE MATERIALS & PROCEDURAL SOFT TEXTURES
        // =====================================================================

        private static Material CreateOpaqueLitMaterial(Color color, float smoothness)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            Material mat = new Material(shader);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            return mat;
        }

        private static Material CreateSpriteDustMaterial()
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            Material mat = new Material(shader);
            mat.mainTexture = GetSoftDustTexture();
            mat.color = Color.white;
            return mat;
        }

        private static Material CreateSpriteQuadMaterial(Texture2D tex, Color color)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            Material mat = new Material(shader);
            mat.mainTexture = tex;
            mat.color = color;
            return mat;
        }

        private static Texture2D GetSoftDustTexture()
        {
            if (_softDustTex != null) return _softDustTex;

            const int size = 64;
            _softDustTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            _softDustTex.wrapMode = TextureWrapMode.Clamp;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x / (float)(size - 1)) * 2f - 1f;
                    float v = (y / (float)(size - 1)) * 2f - 1f;
                    float dist = Mathf.Sqrt(u * u + v * v);
                    float noise = Mathf.PerlinNoise(x * 0.14f + 1.3f, y * 0.14f + 4.7f);
                    float falloff = Mathf.Clamp01(1f - dist);
                    float alpha = Mathf.Pow(falloff, 1.85f) * Mathf.Lerp(0.55f, 1.0f, noise);
                    _softDustTex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            _softDustTex.Apply();
            return _softDustTex;
        }

        private static Texture2D GetOrganicPuddleTexture()
        {
            if (_organicPuddleTex != null) return _organicPuddleTex;

            const int size = 64;
            _organicPuddleTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            _organicPuddleTex.wrapMode = TextureWrapMode.Clamp;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x / (float)(size - 1)) * 2f - 1f;
                    float v = (y / (float)(size - 1)) * 2f - 1f;
                    float ang = Mathf.Atan2(v, u);
                    float edgeWarp = 0.72f + 0.14f * Mathf.Sin(ang * 3f + 0.6f) + 0.09f * Mathf.Cos(ang * 5f - 1.1f);
                    float r = Mathf.Sqrt(u * u + v * v) / Mathf.Max(0.25f, edgeWarp);
                    float alpha = Mathf.Clamp01(1f - Mathf.SmoothStep(0.68f, 1.0f, r));
                    _organicPuddleTex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            _organicPuddleTex.Apply();
            return _organicPuddleTex;
        }

        private static Texture2D GetRippleRingTexture()
        {
            if (_rippleRingTex != null) return _rippleRingTex;

            const int size = 64;
            _rippleRingTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            _rippleRingTex.wrapMode = TextureWrapMode.Clamp;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x / (float)(size - 1)) * 2f - 1f;
                    float v = (y / (float)(size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float ringDist = Mathf.Abs(r - 0.76f);
                    float alpha = Mathf.Clamp01(1f - ringDist / 0.18f);
                    alpha *= alpha;
                    _rippleRingTex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            _rippleRingTex.Apply();
            return _rippleRingTex;
        }

        private static Texture2D GetDustVignetteTexture()
        {
            if (_dustVignetteTex != null) return _dustVignetteTex;

            const int size = 64;
            _dustVignetteTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            _dustVignetteTex.wrapMode = TextureWrapMode.Clamp;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x / (float)(size - 1)) * 2f - 1f;
                    float v = (y / (float)(size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    // Keep immediate center fairly clear (0.14) while blurring/narrowing outer vision cleanly
                    float alpha = Mathf.Lerp(0.14f, 0.92f, Mathf.SmoothStep(0.18f, 1.05f, r));
                    _dustVignetteTex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            _dustVignetteTex.Apply();
            return _dustVignetteTex;
        }
    }
}
