using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TambangEmas
{
    /// <summary>
    /// Tantangan berbeda di tiap lapisan tambang (tanpa hewan di Lapisan 2 & 3):
    /// - Lapisan 1 (Mudah): Hewan Bawah Tanah (dikelola GoldDigManager)
    /// - Lapisan 2 (Sedang): Runtuhan Batu / Stalaktit Jatuh dari Atap Gua (bisa dihindari atau dihancurkan pakai Beliung [F])
    /// - Lapisan 3 (Susah): Celah Magma Meletus & Gelombang Energi Kristal (harus dilompati [Space] atau dihancurkan [F] sebelum meledak)
    /// </summary>
    public class LayerHazardsController : MonoBehaviour
    {
        private class BreakableBoulder
        {
            public GameObject root;
            public Vector3 pos;
            public bool shattered;
        }

        private class BreakableCrystal
        {
            public GameObject root;
            public Vector3 pos;
            public bool smashed;
            public bool emitted;
        }

        private GoldDigManager _goldManager;
        private Transform _player;

        private int _activeLayer = -1; // 1 = L2 (Sedang), 2 = L3 (Susah)
        private float _activeFloorY;
        private float _activeTunnelZ;

        private float _l2RockTimer;
        private float _l3MagmaTimer;
        private float _l3CrystalTimer;

        private bool _l2Warned;
        private bool _l3Warned;

        private readonly List<GameObject> _spawnedVisuals = new List<GameObject>();
        private readonly List<BreakableBoulder> _boulders = new List<BreakableBoulder>();
        private readonly List<BreakableCrystal> _crystals = new List<BreakableCrystal>();
        private readonly List<Coroutine> _routines = new List<Coroutine>();

        private static Shader CachedShader =>
            Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        public void Init(GoldDigManager manager, Transform player)
        {
            _goldManager = manager;
            _player = player;
        }

        private void OnDestroy()
        {
            ClearAllHazards();
        }

        private void Update()
        {
            if (TambangEmasMenuManager.IsMenuOpen || BossNpcController.IsAnyPanelOpen ||
                LiftElevatorSystem.IsAnyPanelOpen || EllipticalBookController.IsAnyPanelOpen ||
                GoldDigManager.IsQuizPanelOpen)
            {
                return;
            }

            if (_goldManager == null || _goldManager.IsDead)
            {
                if (_activeLayer != -1) ClearAllHazards();
                _activeLayer = -1;
                return;
            }

            if (_player == null)
            {
                var pmc = FindAnyObjectByType<PlayerMinerController>();
                if (pmc != null) _player = pmc.transform;
                if (_player == null) return;
            }

            int detectedLayer = _goldManager.GetPlayerPreTunnelLayerAny(out float floorY, out float tunnelZ);
            // Hanya aktif untuk Lapisan 2 (index 1 = Sedang) dan Lapisan 3 (index 2 = Susah)
            if (detectedLayer != 1 && detectedLayer != 2)
            {
                if (_activeLayer != -1)
                {
                    ClearAllHazards();
                    _activeLayer = -1;
                }
                return;
            }

            if (_activeLayer != detectedLayer)
            {
                ClearAllHazards();
                _activeLayer = detectedLayer;
                _activeFloorY = floorY;
                _activeTunnelZ = tunnelZ;

                if (_activeLayer == 1)
                {
                    _l2RockTimer = 1.6f;
                    if (!_l2Warned)
                    {
                        _l2Warned = true;
                        _goldManager.ShowMessage("LAYER 2 (MEDIUM): Watch out for Falling Cave Rocks! Step out of red circles!", 4.0f);
                    }
                }
                else if (_activeLayer == 2)
                {
                    _l3MagmaTimer = 1.5f;
                    _l3CrystalTimer = 3.2f;
                    if (!_l3Warned)
                    {
                        _l3Warned = true;
                        _goldManager.ShowMessage("LAYER 3 (HARD): Dodge Magma Fissures & Jump [Space] over Crystal Shockwaves!", 4.5f);
                    }
                }
            }

            if (_activeLayer == 1)
            {
                _l2RockTimer -= Time.deltaTime;
                if (_l2RockTimer <= 0f)
                {
                    _l2RockTimer = 3.1f;
                    SpawnLayer2FallingRocks();
                }
            }
            else if (_activeLayer == 2)
            {
                _l3MagmaTimer -= Time.deltaTime;
                if (_l3MagmaTimer <= 0f)
                {
                    _l3MagmaTimer = 3.6f;
                    SpawnLayer3MagmaFissures();
                }

                _l3CrystalTimer -= Time.deltaTime;
                if (_l3CrystalTimer <= 0f)
                {
                    _l3CrystalTimer = 5.8f;
                    SpawnLayer3CrystalShockwave();
                }
            }
        }

        public bool HasNearbyBreakableHazard(Vector3 playerPos, float range, out Transform targetTransform, out string promptLabel)
        {
            targetTransform = null;
            promptLabel = null;

            for (int i = _crystals.Count - 1; i >= 0; i--)
            {
                var c = _crystals[i];
                if (c == null || c.root == null || c.smashed || c.emitted) continue;
                float d = Vector2.Distance(new Vector2(playerPos.x, playerPos.z), new Vector2(c.pos.x, c.pos.z));
                if (d <= range && Mathf.Abs(playerPos.y - c.pos.y) <= 2.5f)
                {
                    targetTransform = c.root.transform;
                    promptLabel = "[F] Smash Charging Crystal Core (+35 Pts)!";
                    return true;
                }
            }

            for (int i = _boulders.Count - 1; i >= 0; i--)
            {
                var b = _boulders[i];
                if (b == null || b.root == null || b.shattered) continue;
                float d = Vector2.Distance(new Vector2(playerPos.x, playerPos.z), new Vector2(b.pos.x, b.pos.z));
                if (d <= range && Mathf.Abs(playerPos.y - b.pos.y) <= 2.5f)
                {
                    targetTransform = b.root.transform;
                    promptLabel = "[F] Shatter Fallen Cave Rock (+15 Pts)!";
                    return true;
                }
            }

            return false;
        }

        public bool TryHitHazardWithPickaxe(Vector3 playerPos, float range)
        {
            for (int i = _crystals.Count - 1; i >= 0; i--)
            {
                var c = _crystals[i];
                if (c == null || c.root == null || c.smashed || c.emitted) continue;
                float d = Vector2.Distance(new Vector2(playerPos.x, playerPos.z), new Vector2(c.pos.x, c.pos.z));
                if (d <= range && Mathf.Abs(playerPos.y - c.pos.y) <= 2.5f)
                {
                    c.smashed = true;
                    _goldManager.AddBonusScore(35);
                    _goldManager.SpawnBurstSparks(c.pos + Vector3.up * 0.6f, new Color(0.25f, 0.90f, 1f), 16);
                    _goldManager.ShowMessage("Crystal Core shattered before shockwave! (+35 Pts)", 2.5f);
                    DestroyVisual(c.root);
                    _crystals.RemoveAt(i);
                    return true;
                }
            }

            for (int i = _boulders.Count - 1; i >= 0; i--)
            {
                var b = _boulders[i];
                if (b == null || b.root == null || b.shattered) continue;
                float d = Vector2.Distance(new Vector2(playerPos.x, playerPos.z), new Vector2(b.pos.x, b.pos.z));
                if (d <= range && Mathf.Abs(playerPos.y - b.pos.y) <= 2.5f)
                {
                    b.shattered = true;
                    _goldManager.AddBonusScore(15);
                    _goldManager.SpawnBurstSparks(b.pos + Vector3.up * 0.5f, new Color(0.65f, 0.52f, 0.36f), 12);
                    _goldManager.ShowMessage("Fallen rock shattered! (+15 Pts)", 2.0f);
                    DestroyVisual(b.root);
                    _boulders.RemoveAt(i);
                    return true;
                }
            }

            return false;
        }

        // ==================== LAPISAN 2 (SEDANG): RUNTUHAN BATU GUA ====================

        private void SpawnLayer2FallingRocks()
        {
            int count = Random.value < 0.45f ? 2 : 1;
            for (int i = 0; i < count; i++)
            {
                float minDist = i == 0 ? 0.5f : 2.8f;
                float maxDist = i == 0 ? 3.8f : 6.4f;
                if (TryFindSafeCavernPoint(minDist, maxDist, out Vector3 groundPos))
                {
                    _routines.Add(StartCoroutine(FallingBoulderRoutine(groundPos)));
                }
            }
        }

        private IEnumerator FallingBoulderRoutine(Vector3 groundPos)
        {
            Material warnMat = MakeMat(new Color(0.95f, 0.22f, 0.12f, 0.85f), 0.1f, new Color(1.4f, 0.22f, 0.08f));
            Material rockMat = MakeMat(new Color(0.32f, 0.28f, 0.24f), 0.12f);

            var warnRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            StripCollider(warnRing);
            warnRing.name = "L2_Rock_Warning";
            warnRing.transform.position = groundPos + Vector3.up * 0.03f;
            warnRing.transform.localScale = new Vector3(0.4f, 0.02f, 0.4f);
            warnRing.GetComponent<Renderer>().sharedMaterial = warnMat;
            _spawnedVisuals.Add(warnRing);

            float telegraph = 1.40f;
            float elapsed = 0f;
            while (elapsed < telegraph && _activeLayer == 1 && !_goldManager.IsDead)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / telegraph);
                float pulse = 1f + Mathf.Sin(u * 26f) * 0.06f;
                float diam = Mathf.Lerp(1.2f, 3.3f, Mathf.SmoothStep(0f, 1f, u)) * pulse;
                if (warnRing != null) warnRing.transform.localScale = new Vector3(diam, 0.025f, diam);
                yield return null;
            }

            if (_activeLayer != 1 || _goldManager.IsDead)
            {
                DestroyVisual(warnRing);
                Destroy(warnMat);
                Destroy(rockMat);
                yield break;
            }

            // Batu jatuh dari langit-langit gua
            var boulderGo = CreateJaggedBoulder(groundPos + Vector3.up * 5.8f, rockMat);
            _spawnedVisuals.Add(boulderGo);

            float dropDur = 0.26f;
            for (float t = 0f; t < dropDur; t += Time.deltaTime)
            {
                if (_activeLayer != 1 || _goldManager.IsDead) break;
                float u = Mathf.Clamp01(t / dropDur);
                float ease = u * u;
                if (boulderGo != null)
                {
                    boulderGo.transform.position = Vector3.Lerp(groundPos + Vector3.up * 5.8f, groundPos + Vector3.up * 0.48f, ease);
                    boulderGo.transform.Rotate(95f * Time.deltaTime, 60f * Time.deltaTime, 0f);
                }
                yield return null;
            }

            DestroyVisual(warnRing);

            if (_activeLayer != 1 || _goldManager.IsDead)
            {
                DestroyVisual(boulderGo);
                Destroy(warnMat);
                Destroy(rockMat);
                yield break;
            }

            if (boulderGo != null) boulderGo.transform.position = groundPos + Vector3.up * 0.48f;
            _goldManager.SpawnBurstSparks(groundPos + Vector3.up * 0.35f, new Color(0.55f, 0.42f, 0.30f), 10);

            if (_player != null)
            {
                float dist = Vector2.Distance(new Vector2(_player.position.x, _player.position.z), new Vector2(groundPos.x, groundPos.z));
                float dy = Mathf.Abs(_player.position.y - groundPos.y);
                if (dist <= 1.65f && dy <= 1.7f)
                {
                    _goldManager.DamagePlayerFromHazard(1, "Falling Cave Rock");
                }
            }

            var bEntry = new BreakableBoulder { root = boulderGo, pos = groundPos };
            _boulders.Add(bEntry);

            float linger = 2.8f;
            float lElapsed = 0f;
            while (lElapsed < linger && !bEntry.shattered && _activeLayer == 1)
            {
                lElapsed += Time.deltaTime;
                if (lElapsed > linger - 0.5f && boulderGo != null)
                {
                    float s = Mathf.Lerp(1f, 0.05f, (lElapsed - (linger - 0.5f)) / 0.5f);
                    boulderGo.transform.localScale = Vector3.one * s;
                }
                yield return null;
            }

            _boulders.Remove(bEntry);
            DestroyVisual(boulderGo);
            Destroy(warnMat);
            Destroy(rockMat);
        }

        // ==================== LAPISAN 3 (SUSAH): CELAH MAGMA & GELOMBANG KRISTAL ====================

        private void SpawnLayer3MagmaFissures()
        {
            int count = Random.value < 0.55f ? 3 : 2;
            for (int i = 0; i < count; i++)
            {
                float minD = i == 0 ? 0.6f : 2.5f;
                float maxD = i == 0 ? 4.2f : 7.0f;
                if (TryFindSafeCavernPoint(minD, maxD, out Vector3 groundPos))
                {
                    _routines.Add(StartCoroutine(MagmaFissureRoutine(groundPos)));
                }
            }
        }

        private IEnumerator MagmaFissureRoutine(Vector3 groundPos)
        {
            Material crackMat = MakeMat(new Color(1f, 0.36f, 0.06f, 0.9f), 0.2f, new Color(1.9f, 0.45f, 0.05f));
            Material plumeMat = MakeMat(new Color(1f, 0.62f, 0.12f, 0.9f), 0.4f, new Color(2.4f, 0.85f, 0.12f));

            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            StripCollider(disc);
            disc.name = "L3_Magma_Fissure";
            disc.transform.position = groundPos + Vector3.up * 0.03f;
            disc.transform.localScale = new Vector3(0.5f, 0.02f, 0.5f);
            disc.GetComponent<Renderer>().sharedMaterial = crackMat;
            _spawnedVisuals.Add(disc);

            float telegraph = 1.05f;
            for (float t = 0f; t < telegraph && _activeLayer == 2 && !_goldManager.IsDead; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / telegraph);
                float d = Mathf.Lerp(0.9f, 2.9f, u) * (1f + Mathf.Sin(u * 30f) * 0.07f);
                if (disc != null) disc.transform.localScale = new Vector3(d, 0.03f, d);
                yield return null;
            }

            if (_activeLayer != 2 || _goldManager.IsDead)
            {
                DestroyVisual(disc);
                Destroy(crackMat);
                Destroy(plumeMat);
                yield break;
            }

            // Pilar magma menyembur ke atas
            var plume = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            StripCollider(plume);
            plume.name = "L3_Magma_Plume";
            plume.transform.position = groundPos + Vector3.up * 1.15f;
            plume.transform.localScale = new Vector3(1.55f, 1.15f, 1.55f);
            plume.GetComponent<Renderer>().sharedMaterial = plumeMat;
            _spawnedVisuals.Add(plume);

            float eruptDur = 2.0f;
            float dmgTick = 0f;
            for (float t = 0f; t < eruptDur && _activeLayer == 2 && !_goldManager.IsDead; t += Time.deltaTime)
            {
                float flicker = 0.85f + Mathf.Abs(Mathf.Sin(t * 22f)) * 0.35f;
                if (plume != null)
                {
                    plume.transform.localScale = new Vector3(1.45f * flicker, 1.25f * flicker, 1.45f * flicker);
                    plume.transform.Rotate(0f, 160f * Time.deltaTime, 0f);
                }

                dmgTick -= Time.deltaTime;
                if (dmgTick <= 0f && _player != null)
                {
                    float dist = Vector2.Distance(new Vector2(_player.position.x, _player.position.z), new Vector2(groundPos.x, groundPos.z));
                    float dy = _player.position.y - groundPos.y;
                    if (dist <= 1.45f && dy >= -0.5f && dy <= 1.6f)
                    {
                        _goldManager.DamagePlayerFromHazard(1, "Magma Fissure");
                        dmgTick = 1.1f;
                    }
                }
                yield return null;
            }

            DestroyVisual(plume);
            DestroyVisual(disc);
            Destroy(crackMat);
            Destroy(plumeMat);
        }

        private void SpawnLayer3CrystalShockwave()
        {
            if (!TryFindSafeCavernPoint(3.8f, 7.6f, out Vector3 groundPos))
            {
                if (!TryFindSafeCavernPoint(2.2f, 5.5f, out groundPos)) return;
            }
            _routines.Add(StartCoroutine(CrystalShockwaveRoutine(groundPos)));
        }

        private IEnumerator CrystalShockwaveRoutine(Vector3 groundPos)
        {
            Material crystalMat = MakeMat(new Color(0.20f, 0.85f, 1f), 0.75f, new Color(0.45f, 1.8f, 2.3f));
            Material ringMat = MakeMat(new Color(0.85f, 0.25f, 1f), 0.6f, new Color(2.0f, 0.45f, 2.4f));

            var crystalGo = new GameObject("L3_Shockwave_Crystal");
            crystalGo.transform.position = groundPos;
            var spire = GameObject.CreatePrimitive(PrimitiveType.Cube);
            StripCollider(spire);
            spire.transform.SetParent(crystalGo.transform, false);
            spire.transform.localPosition = new Vector3(0f, 0.65f, 0f);
            spire.transform.localRotation = Quaternion.Euler(12f, 35f, 8f);
            spire.transform.localScale = new Vector3(0.45f, 1.25f, 0.45f);
            spire.GetComponent<Renderer>().sharedMaterial = crystalMat;

            var sideSpire = GameObject.CreatePrimitive(PrimitiveType.Cube);
            StripCollider(sideSpire);
            sideSpire.transform.SetParent(crystalGo.transform, false);
            sideSpire.transform.localPosition = new Vector3(0.24f, 0.42f, -0.15f);
            sideSpire.transform.localRotation = Quaternion.Euler(-18f, 15f, -24f);
            sideSpire.transform.localScale = new Vector3(0.28f, 0.78f, 0.28f);
            sideSpire.GetComponent<Renderer>().sharedMaterial = crystalMat;

            var lightGo = new GameObject("CrystalLight");
            lightGo.transform.SetParent(crystalGo.transform, false);
            lightGo.transform.localPosition = Vector3.up * 0.9f;
            var ptLight = lightGo.AddComponent<Light>();
            ptLight.type = LightType.Point;
            ptLight.color = new Color(0.35f, 0.90f, 1f);
            ptLight.intensity = 2.8f;
            ptLight.range = 5.5f;

            _spawnedVisuals.Add(crystalGo);

            var entry = new BreakableCrystal { root = crystalGo, pos = groundPos };
            _crystals.Add(entry);

            // Fase pengisian energi (1.65s): pemain bisa menghancurkan kristal dengan [F] atau bersiap melompat [Space]
            float chargeDur = 1.65f;
            for (float t = 0f; t < chargeDur && !entry.smashed && _activeLayer == 2 && !_goldManager.IsDead; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / chargeDur);
                float pulse = 1f + Mathf.Sin(t * 20f) * (0.08f + u * 0.14f);
                if (crystalGo != null)
                {
                    crystalGo.transform.localScale = Vector3.one * pulse;
                    crystalGo.transform.Rotate(0f, (80f + u * 260f) * Time.deltaTime, 0f);
                }
                yield return null;
            }

            if (entry.smashed || _activeLayer != 2 || _goldManager.IsDead)
            {
                _crystals.Remove(entry);
                DestroyVisual(crystalGo);
                Destroy(crystalMat);
                Destroy(ringMat);
                yield break;
            }

            entry.emitted = true;
            _goldManager.SpawnBurstSparks(groundPos + Vector3.up * 0.7f, new Color(0.85f, 0.35f, 1f), 14);

            // Gelombang cincin energi meluas sepanjang lantai gua (lompat [Space] untuk melewati!)
            int segs = 28;
            var ringRoot = new GameObject("L3_Shockwave_Ring");
            ringRoot.transform.position = groundPos + Vector3.up * 0.22f;
            _spawnedVisuals.Add(ringRoot);

            var segTransforms = new Transform[segs];
            for (int s = 0; s < segs; s++)
            {
                var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                StripCollider(seg);
                seg.transform.SetParent(ringRoot.transform, false);
                seg.GetComponent<Renderer>().sharedMaterial = ringMat;
                segTransforms[s] = seg.transform;
            }

            bool hitPlayer = false;
            float waveDur = 1.65f;
            float maxRadius = 9.2f;
            for (float t = 0f; t < waveDur && _activeLayer == 2 && !_goldManager.IsDead; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / waveDur);
                float rad = Mathf.Lerp(0.75f, maxRadius, u);
                float arcLen = (2f * Mathf.PI * rad) / segs * 1.08f;

                for (int s = 0; s < segs; s++)
                {
                    if (segTransforms[s] == null) continue;
                    float ang = (s / (float)segs) * Mathf.PI * 2f;
                    segTransforms[s].localPosition = new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
                    segTransforms[s].localRotation = Quaternion.Euler(0f, -ang * Mathf.Rad2Deg, 0f);
                    segTransforms[s].localScale = new Vector3(0.28f, 0.42f * (1f - u * 0.25f), arcLen);
                }

                if (!hitPlayer && _player != null)
                {
                    float pDist = Vector2.Distance(new Vector2(_player.position.x, _player.position.z), new Vector2(groundPos.x, groundPos.z));
                    float heightAboveFloor = _player.position.y - groundPos.y;
                    if (Mathf.Abs(pDist - rad) <= 0.52f && heightAboveFloor < 0.45f)
                    {
                        hitPlayer = true;
                        _goldManager.DamagePlayerFromHazard(1, "Crystal Shockwave (Jump with [Space]!)");
                    }
                }
                yield return null;
            }

            _crystals.Remove(entry);
            DestroyVisual(ringRoot);
            DestroyVisual(crystalGo);
            Destroy(crystalMat);
            Destroy(ringMat);
        }

        // ==================== UTILITAS ====================

        private bool TryFindSafeCavernPoint(float minRadiusFromPlayer, float maxRadiusFromPlayer, out Vector3 groundPos)
        {
            groundPos = Vector3.zero;
            if (_player == null) return false;
            int mask = ~(1 << 2);

            for (int attempt = 0; attempt < 22; attempt++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float r = Random.Range(minRadiusFromPlayer, maxRadiusFromPlayer);
                float cx = _player.position.x + Mathf.Sin(ang) * r;
                float cz = _player.position.z + Mathf.Cos(ang) * r;

                if (cz < 4.2f || cz >= _activeTunnelZ - 0.9f) continue;
                if (Mathf.Abs(cx) <= 3.7f && Mathf.Abs(cz) <= 4.1f) continue;

                if (Physics.Raycast(new Vector3(cx, _activeFloorY + 2.2f, cz), Vector3.down, out RaycastHit hit, 3.8f, mask, QueryTriggerInteraction.Ignore))
                {
                    if (Mathf.Abs(hit.point.y - _activeFloorY) <= 0.26f)
                    {
                        groundPos = hit.point;
                        return true;
                    }
                }
            }
            return false;
        }

        private GameObject CreateJaggedBoulder(Vector3 worldPos, Material mat)
        {
            var root = new GameObject("L2_Falling_Boulder");
            root.transform.position = worldPos;

            var core = GameObject.CreatePrimitive(PrimitiveType.Cube);
            StripCollider(core);
            core.transform.SetParent(root.transform, false);
            core.transform.localRotation = Quaternion.Euler(22f, 38f, 14f);
            core.transform.localScale = new Vector3(1.15f, 0.95f, 1.10f);
            core.GetComponent<Renderer>().sharedMaterial = mat;

            var shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
            StripCollider(shard);
            shard.transform.SetParent(root.transform, false);
            shard.transform.localPosition = new Vector3(0.28f, -0.12f, 0.18f);
            shard.transform.localRotation = Quaternion.Euler(-18f, 12f, 32f);
            shard.transform.localScale = new Vector3(0.75f, 0.85f, 0.72f);
            shard.GetComponent<Renderer>().sharedMaterial = mat;

            return root;
        }

        private void ClearAllHazards()
        {
            for (int i = 0; i < _routines.Count; i++)
            {
                if (_routines[i] != null) StopCoroutine(_routines[i]);
            }
            _routines.Clear();

            for (int i = _spawnedVisuals.Count - 1; i >= 0; i--)
            {
                DestroyVisual(_spawnedVisuals[i]);
            }
            _spawnedVisuals.Clear();
            _boulders.Clear();
            _crystals.Clear();
        }

        private static void DestroyVisual(GameObject go)
        {
            if (go != null) Destroy(go);
        }

        private static void StripCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
        }

        private static Material MakeMat(Color col, float smoothness, Color? emission = null)
        {
            var mat = new Material(CachedShader);
            mat.color = col;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission.Value);
            }
            return mat;
        }
    }
}
