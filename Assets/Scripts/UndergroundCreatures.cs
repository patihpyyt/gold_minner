using System.Collections.Generic;
using UnityEngine;

namespace TambangEmas
{
    public enum UndergroundCreatureKind
    {
        Scorpion = 0,
        Snake = 1,
        Spider = 2
    }

    /// <summary>
    /// Animasi prosedural real-time untuk hewan bawah tanah (Kalajengking, Ular Viper, Laba-laba Gua):
    /// berjalan/merayap, menyabet saat menyerang, dan menggerakkan ekor/capit/lidah.
    /// </summary>
    public class UndergroundCreatureAnim : MonoBehaviour
    {
        public UndergroundCreatureKind kind;
        public string displayName = "Underground Creature";

        // Referensi animasi & combat bersama
        public Transform head;
        public Transform bodyRoot;
        public bool isEmerging;
        public int maxHp = 2;
        public int hp = 2;
        public bool isDying;
        public float hitStunTimer;
        public GameObject pairedMound;

        private Renderer[] _renderers;
        private MaterialPropertyBlock _flashBlock;
        private float _flashTimer;

        // Kalajengking
        public Transform[] tailSegments;
        public Transform leftArm, rightArm;
        public Transform[] legs;

        // Ular
        public Transform[] snakeSegments;
        public Transform tongue;
        private Vector3[] _snakeBaseLocalPos;

        private float _animTime;
        private float _attackTimer;
        private bool _isMoving;

        public void InitSnakeBasePositions()
        {
            if (snakeSegments == null) return;
            _snakeBaseLocalPos = new Vector3[snakeSegments.Length];
            for (int i = 0; i < snakeSegments.Length; i++)
            {
                if (snakeSegments[i] != null)
                    _snakeBaseLocalPos[i] = snakeSegments[i].localPosition;
            }
        }

        public void SetMoving(bool moving)
        {
            _isMoving = moving;
        }

        public void TriggerAttack()
        {
            _attackTimer = 0.45f;
        }

        public void TriggerHitStun(float stunSeconds)
        {
            hitStunTimer = Mathf.Max(hitStunTimer, stunSeconds);
            _flashTimer = 0.24f;
            _isMoving = false;
            ApplyHitFlash(true);
        }

        private void ApplyHitFlash(bool active)
        {
            if (_renderers == null || _renderers.Length == 0)
                _renderers = GetComponentsInChildren<Renderer>(true);
            if (_flashBlock == null)
                _flashBlock = new MaterialPropertyBlock();

            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] == null) continue;
                if (active)
                {
                    Color hitCol = new Color(1f, 0.28f, 0.12f, 1f);
                    _flashBlock.SetColor("_BaseColor", hitCol);
                    _flashBlock.SetColor("_Color", hitCol);
                    _renderers[i].SetPropertyBlock(_flashBlock);
                }
                else
                {
                    _renderers[i].SetPropertyBlock(null);
                }
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_flashTimer > 0f)
            {
                _flashTimer = Mathf.Max(0f, _flashTimer - dt);
                if (_flashTimer <= 0f) ApplyHitFlash(false);
            }
            if (hitStunTimer > 0f)
                hitStunTimer = Mathf.Max(0f, hitStunTimer - dt);

            if (isDying) return;

            _animTime += dt * (_isMoving ? 9.5f : 3.2f);
            if (_attackTimer > 0f)
                _attackTimer = Mathf.Max(0f, _attackTimer - dt);

            float attackWave = _attackTimer > 0f ? Mathf.Sin((1f - _attackTimer / 0.45f) * Mathf.PI) : 0f;

            switch (kind)
            {
                case UndergroundCreatureKind.Scorpion:
                    AnimateScorpion(attackWave);
                    break;
                case UndergroundCreatureKind.Snake:
                    AnimateSnake(attackWave);
                    break;
                case UndergroundCreatureKind.Spider:
                    AnimateSpider(attackWave);
                    break;
            }
        }

        private void AnimateScorpion(float attackWave)
        {
            if (bodyRoot != null)
            {
                bodyRoot.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(_animTime * 0.5f)) * 0.025f, attackWave * 0.22f);
            }

            if (legs != null)
            {
                for (int i = 0; i < legs.Length; i++)
                {
                    if (legs[i] == null) continue;
                    float sideSign = (i % 2 == 0) ? 1f : -1f;
                    float phase = (i % 2 == 0 ? 0f : Mathf.PI) + (i / 2) * 1.1f;
                    float swing = _isMoving ? Mathf.Sin(_animTime + phase) * 20f : Mathf.Sin(_animTime * 0.5f + phase) * 4f;
                    legs[i].localRotation = Quaternion.Euler(0f, swing * sideSign, 0f);
                }
            }

            if (leftArm != null)
                leftArm.localRotation = Quaternion.Euler(-attackWave * 18f, -18f + Mathf.Sin(_animTime * 0.8f) * 8f + attackWave * 28f, 0f);
            if (rightArm != null)
                rightArm.localRotation = Quaternion.Euler(-attackWave * 18f, 18f - Mathf.Sin(_animTime * 0.8f) * 8f - attackWave * 28f, 0f);

            if (tailSegments != null)
            {
                for (int i = 0; i < tailSegments.Length; i++)
                {
                    if (tailSegments[i] == null) continue;
                    float baseCurl = -28f - i * 8f;
                    float strikeCurl = attackWave * 22f;
                    float idleSway = Mathf.Sin(_animTime * 0.6f - i * 0.4f) * 5f;
                    tailSegments[i].localRotation = Quaternion.Euler(baseCurl + strikeCurl + idleSway, 0f, 0f);
                }
            }
        }

        private void AnimateSnake(float attackWave)
        {
            if (snakeSegments != null && _snakeBaseLocalPos != null)
            {
                float waveAmp = _isMoving ? 0.14f : 0.045f;
                for (int i = 0; i < snakeSegments.Length; i++)
                {
                    if (snakeSegments[i] == null) continue;
                    float taper = Mathf.Clamp01((float)i / Mathf.Max(1, snakeSegments.Length - 1));
                    float phase = _animTime * 1.1f - i * 0.68f;
                    float xOff = Mathf.Sin(phase) * waveAmp * Mathf.Lerp(0.35f, 1.15f, taper);
                    Vector3 baseP = _snakeBaseLocalPos[i];
                    snakeSegments[i].localPosition = new Vector3(baseP.x + xOff, baseP.y, baseP.z);
                    float yaw = Mathf.Cos(phase) * 18f * (_isMoving ? 1f : 0.35f);
                    snakeSegments[i].localRotation = Quaternion.Euler(0f, yaw, 0f);
                }
            }

            if (head != null)
            {
                float rearUp = attackWave * 0.20f;
                float lungeZ = attackWave * 0.30f;
                head.localPosition = new Vector3(
                    Mathf.Sin(_animTime * 1.1f) * (_isMoving ? 0.04f : 0.015f),
                    0.18f + rearUp,
                    0.62f + lungeZ
                );
                head.localRotation = Quaternion.Euler(-attackWave * 22f, Mathf.Cos(_animTime * 1.1f) * 10f, 0f);
            }

            if (tongue != null)
            {
                float flick = Mathf.Max(0f, Mathf.Sin(_animTime * 2.2f));
                tongue.localScale = new Vector3(1f, 1f, 0.35f + flick * 0.9f);
            }
        }

        private void AnimateSpider(float attackWave)
        {
            if (bodyRoot != null)
            {
                bodyRoot.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(_animTime * 0.7f)) * 0.04f + attackWave * 0.12f, attackWave * 0.25f);
                bodyRoot.localRotation = Quaternion.Euler(-attackWave * 16f, 0f, 0f);
            }

            if (legs != null)
            {
                for (int i = 0; i < legs.Length; i++)
                {
                    if (legs[i] == null) continue;
                    float sideSign = (i % 2 == 0) ? 1f : -1f;
                    float phase = (i % 2 == 0 ? 0f : Mathf.PI) + (i / 2) * 1.25f;
                    float swing = _isMoving ? Mathf.Sin(_animTime * 1.15f + phase) * 24f : Mathf.Sin(_animTime * 0.5f + phase) * 5f;
                    float lift = _isMoving ? Mathf.Max(0f, Mathf.Cos(_animTime * 1.15f + phase)) * 12f : 0f;
                    legs[i].localRotation = Quaternion.Euler(lift, swing * sideSign, 0f);
                }
            }
        }
    }

    /// <summary>
    /// Membangun model hewan bawah tanah (Kalajengking, Ular Viper, Laba-laba Gua)
    /// beserta gundukan tanah saat hewan menyembul dari bawah tanah.
    /// </summary>
    public static class UndergroundCreatureFactory
    {
        private static Shader CachedShader =>
            Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        private static Material MakeMat(Color col, float smoothness = 0.35f, float metallic = 0f, Color? emission = null)
        {
            var mat = new Material(CachedShader);
            mat.color = col;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission.Value);
            }
            return mat;
        }

        private static GameObject AddPart(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 localScale, Vector3 localEuler, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;
            var rend = go.GetComponent<Renderer>();
            if (rend != null && mat != null) rend.sharedMaterial = mat;
            return go;
        }

        public static GameObject CreateCreature(int variantSeed)
        {
            int mod = Mathf.Abs(variantSeed) % 3;
            switch (mod)
            {
                case 0: return BuildScorpion();
                case 1: return BuildSnake();
                default: return BuildSpider();
            }
        }

        public static GameObject BuildBurrowMound(Vector3 worldGroundPos, float radius = 0.65f)
        {
            var root = new GameObject("Gundukan_Hewan_Tanah");
            root.transform.position = worldGroundPos;
            var dirtDark = MakeMat(new Color(0.24f, 0.16f, 0.10f), 0.05f);
            var dirtWarm = MakeMat(new Color(0.33f, 0.22f, 0.13f), 0.08f);

            for (int i = 0; i < 8; i++)
            {
                float ang = i * (Mathf.PI * 2f / 8f);
                Vector3 pos = new Vector3(Mathf.Cos(ang) * radius * 0.72f, 0.05f, Mathf.Sin(ang) * radius * 0.72f);
                Vector3 scl = new Vector3(0.28f, 0.16f + (i % 2) * 0.06f, 0.24f);
                Vector3 rot = new Vector3(14f, -ang * Mathf.Rad2Deg, 10f);
                AddPart(root.transform, PrimitiveType.Cube, "Clod_" + i, pos, scl, rot, (i % 2 == 0) ? dirtDark : dirtWarm);
            }
            return root;
        }

        private static GameObject BuildScorpion()
        {
            var root = new GameObject("Kalajengking_Gua");
            var anim = root.AddComponent<UndergroundCreatureAnim>();
            anim.kind = UndergroundCreatureKind.Scorpion;
            anim.displayName = "Cave Scorpion";

            var bodyRoot = new GameObject("BodyRoot").transform;
            bodyRoot.SetParent(root.transform, false);
            anim.bodyRoot = bodyRoot;

            var shellMat = MakeMat(new Color(0.16f, 0.11f, 0.10f), 0.55f, 0.15f);
            var legMat = MakeMat(new Color(0.28f, 0.16f, 0.11f), 0.40f);
            var clawMat = MakeMat(new Color(0.55f, 0.15f, 0.09f), 0.45f, 0.1f);
            var eyeMat = MakeMat(new Color(1f, 0.35f, 0.05f), 0.8f, 0f, new Color(1.8f, 0.45f, 0.05f));
            var venomMat = MakeMat(new Color(0.85f, 0.15f, 0.10f), 0.7f, 0f, new Color(1.4f, 0.15f, 0.08f));

            // Thorax & 3-segment Abdomen
            AddPart(bodyRoot, PrimitiveType.Sphere, "Thorax", new Vector3(0f, 0.18f, 0.08f), new Vector3(0.42f, 0.20f, 0.48f), Vector3.zero, shellMat);
            AddPart(bodyRoot, PrimitiveType.Sphere, "Abdomen1", new Vector3(0f, 0.19f, -0.18f), new Vector3(0.36f, 0.18f, 0.30f), Vector3.zero, shellMat);
            AddPart(bodyRoot, PrimitiveType.Sphere, "Abdomen2", new Vector3(0f, 0.20f, -0.36f), new Vector3(0.28f, 0.16f, 0.24f), Vector3.zero, shellMat);

            // Mata menyala
            AddPart(bodyRoot, PrimitiveType.Sphere, "EyeL", new Vector3(-0.08f, 0.25f, 0.27f), new Vector3(0.055f, 0.055f, 0.055f), Vector3.zero, eyeMat);
            AddPart(bodyRoot, PrimitiveType.Sphere, "EyeR", new Vector3(0.08f, 0.25f, 0.27f), new Vector3(0.055f, 0.055f, 0.055f), Vector3.zero, eyeMat);

            // 6 Kaki beruas (kiri & kanan)
            var legList = new List<Transform>();
            float[] legZ = { 0.16f, -0.02f, -0.18f };
            for (int r = 0; r < legZ.Length; r++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    var pivot = new GameObject($"Leg_{r}_{side}").transform;
                    pivot.SetParent(bodyRoot, false);
                    pivot.localPosition = new Vector3(side * 0.18f, 0.16f, legZ[r]);
                    AddPart(pivot, PrimitiveType.Capsule, "Upper", new Vector3(side * 0.14f, 0.05f, 0f), new Vector3(0.055f, 0.16f, 0.055f), new Vector3(0f, 0f, side * -65f), legMat);
                    AddPart(pivot, PrimitiveType.Capsule, "Lower", new Vector3(side * 0.29f, -0.06f, 0f), new Vector3(0.045f, 0.15f, 0.045f), new Vector3(0f, 0f, side * 18f), legMat);
                    legList.Add(pivot);
                }
            }
            anim.legs = legList.ToArray();

            // 2 Capit depan besar beruas
            for (int side = -1; side <= 1; side += 2)
            {
                var armPivot = new GameObject(side < 0 ? "LeftArm" : "RightArm").transform;
                armPivot.SetParent(bodyRoot, false);
                armPivot.localPosition = new Vector3(side * 0.19f, 0.18f, 0.24f);
                AddPart(armPivot, PrimitiveType.Capsule, "Forearm", new Vector3(side * 0.10f, 0f, 0.18f), new Vector3(0.075f, 0.18f, 0.075f), new Vector3(72f, side * 24f, 0f), legMat);
                AddPart(armPivot, PrimitiveType.Sphere, "PincerPalm", new Vector3(side * 0.16f, 0.02f, 0.36f), new Vector3(0.16f, 0.11f, 0.22f), new Vector3(0f, side * -12f, 0f), clawMat);
                AddPart(armPivot, PrimitiveType.Capsule, "PincerOuter", new Vector3(side * 0.20f, 0.03f, 0.50f), new Vector3(0.055f, 0.12f, 0.055f), new Vector3(75f, side * -28f, 0f), clawMat);
                AddPart(armPivot, PrimitiveType.Capsule, "PincerInner", new Vector3(side * 0.10f, 0.02f, 0.49f), new Vector3(0.045f, 0.10f, 0.045f), new Vector3(75f, side * 22f, 0f), clawMat);

                if (side < 0) anim.leftArm = armPivot;
                else anim.rightArm = armPivot;
            }

            // Ekor melengkung 5 segmen + sengat beracun menyala
            var tailSegs = new Transform[5];
            Transform curParent = bodyRoot;
            for (int i = 0; i < tailSegs.Length; i++)
            {
                var segPivot = new GameObject("TailSeg_" + i).transform;
                segPivot.SetParent(curParent, false);
                segPivot.localPosition = (i == 0) ? new Vector3(0f, 0.22f, -0.44f) : new Vector3(0f, 0.19f, 0f);
                segPivot.localRotation = Quaternion.Euler(-30f - i * 8f, 0f, 0f);

                float w = Mathf.Lerp(0.14f, 0.08f, i / 4f);
                AddPart(segPivot, PrimitiveType.Capsule, "Mesh", new Vector3(0f, 0.10f, 0f), new Vector3(w, 0.12f, w), Vector3.zero, i >= 3 ? clawMat : shellMat);
                tailSegs[i] = segPivot;
                curParent = segPivot;
            }
            AddPart(curParent, PrimitiveType.Sphere, "VenomBulb", new Vector3(0f, 0.20f, 0.02f), new Vector3(0.11f, 0.14f, 0.11f), Vector3.zero, venomMat);
            AddPart(curParent, PrimitiveType.Capsule, "StingerTip", new Vector3(0f, 0.27f, 0.09f), new Vector3(0.035f, 0.10f, 0.035f), new Vector3(55f, 0f, 0f), venomMat);
            anim.tailSegments = tailSegs;

            return root;
        }

        private static GameObject BuildSnake()
        {
            var root = new GameObject("Ular_Viper_Tanah");
            var anim = root.AddComponent<UndergroundCreatureAnim>();
            anim.kind = UndergroundCreatureKind.Snake;
            anim.displayName = "Pit Viper";

            var scaleMain = MakeMat(new Color(0.18f, 0.28f, 0.11f), 0.55f);
            var scaleBand = MakeMat(new Color(0.45f, 0.34f, 0.10f), 0.45f);
            var headMat = MakeMat(new Color(0.14f, 0.23f, 0.09f), 0.6f);
            var eyeMat = MakeMat(new Color(1f, 0.72f, 0.08f), 0.85f, 0f, new Color(1.6f, 0.9f, 0.08f));
            var tongueMat = MakeMat(new Color(0.92f, 0.12f, 0.14f), 0.4f, 0f, new Color(0.6f, 0.05f, 0.05f));

            // Kepala viper segitiga + mata menyala + lidah bercabang
            var headPivot = new GameObject("SnakeHead").transform;
            headPivot.SetParent(root.transform, false);
            headPivot.localPosition = new Vector3(0f, 0.18f, 0.62f);
            anim.head = headPivot;

            AddPart(headPivot, PrimitiveType.Sphere, "Skull", new Vector3(0f, 0f, 0f), new Vector3(0.28f, 0.17f, 0.36f), Vector3.zero, headMat);
            AddPart(headPivot, PrimitiveType.Sphere, "Snout", new Vector3(0f, -0.01f, 0.15f), new Vector3(0.18f, 0.12f, 0.22f), Vector3.zero, headMat);
            AddPart(headPivot, PrimitiveType.Sphere, "EyeL", new Vector3(-0.095f, 0.05f, 0.11f), new Vector3(0.055f, 0.05f, 0.065f), Vector3.zero, eyeMat);
            AddPart(headPivot, PrimitiveType.Sphere, "EyeR", new Vector3(0.095f, 0.05f, 0.11f), new Vector3(0.055f, 0.05f, 0.065f), Vector3.zero, eyeMat);

            var tonguePivot = new GameObject("Tongue").transform;
            tonguePivot.SetParent(headPivot, false);
            tonguePivot.localPosition = new Vector3(0f, -0.02f, 0.24f);
            AddPart(tonguePivot, PrimitiveType.Cube, "ForkStem", new Vector3(0f, 0f, 0.08f), new Vector3(0.025f, 0.015f, 0.18f), Vector3.zero, tongueMat);
            AddPart(tonguePivot, PrimitiveType.Cube, "ForkL", new Vector3(-0.025f, 0f, 0.17f), new Vector3(0.018f, 0.012f, 0.08f), new Vector3(0f, -25f, 0f), tongueMat);
            AddPart(tonguePivot, PrimitiveType.Cube, "ForkR", new Vector3(0.025f, 0f, 0.17f), new Vector3(0.018f, 0.012f, 0.08f), new Vector3(0f, 25f, 0f), tongueMat);
            anim.tongue = tonguePivot;

            // 12 Segmen tubuh ular berliku mulus dari leher hingga ujung ekor
            int count = 12;
            var segs = new Transform[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)(count - 1);
                float radius = Mathf.Lerp(0.24f, 0.065f, Mathf.Pow(t, 1.15f));
                float zPos = 0.45f - i * 0.155f;
                float yPos = Mathf.Lerp(0.14f, 0.055f, t);

                var seg = AddPart(
                    root.transform,
                    PrimitiveType.Sphere,
                    "BodySeg_" + i,
                    new Vector3(0f, yPos, zPos),
                    new Vector3(radius, radius * 0.85f, radius * 1.45f),
                    Vector3.zero,
                    (i % 2 == 0) ? scaleMain : scaleBand
                );
                segs[i] = seg.transform;
            }
            anim.snakeSegments = segs;
            anim.InitSnakeBasePositions();

            return root;
        }

        private static GameObject BuildSpider()
        {
            var root = new GameObject("Labalaba_Gua");
            var anim = root.AddComponent<UndergroundCreatureAnim>();
            anim.kind = UndergroundCreatureKind.Spider;
            anim.displayName = "Cave Spider";

            var bodyRoot = new GameObject("BodyRoot").transform;
            bodyRoot.SetParent(root.transform, false);
            anim.bodyRoot = bodyRoot;

            var bodyMat = MakeMat(new Color(0.11f, 0.09f, 0.12f), 0.30f);
            var abdomenMat = MakeMat(new Color(0.22f, 0.10f, 0.14f), 0.35f);
            var eyeMat = MakeMat(new Color(1f, 0.15f, 0.15f), 0.9f, 0f, new Color(1.8f, 0.18f, 0.12f));
            var fangMat = MakeMat(new Color(0.65f, 0.12f, 0.10f), 0.5f);

            // Cephalothorax + Abdomen besar + 4 mata menyala + taring
            AddPart(bodyRoot, PrimitiveType.Sphere, "Cephalo", new Vector3(0f, 0.22f, 0.12f), new Vector3(0.32f, 0.22f, 0.34f), Vector3.zero, bodyMat);
            AddPart(bodyRoot, PrimitiveType.Sphere, "Abdomen", new Vector3(0f, 0.28f, -0.24f), new Vector3(0.46f, 0.36f, 0.52f), new Vector3(12f, 0f, 0f), abdomenMat);
            AddPart(bodyRoot, PrimitiveType.Sphere, "Stripe", new Vector3(0f, 0.40f, -0.24f), new Vector3(0.22f, 0.12f, 0.32f), new Vector3(12f, 0f, 0f), fangMat);

            for (int side = -1; side <= 1; side += 2)
            {
                AddPart(bodyRoot, PrimitiveType.Sphere, "EyeBig_" + side, new Vector3(side * 0.065f, 0.26f, 0.28f), new Vector3(0.055f, 0.055f, 0.055f), Vector3.zero, eyeMat);
                AddPart(bodyRoot, PrimitiveType.Sphere, "EyeSmall_" + side, new Vector3(side * 0.12f, 0.25f, 0.25f), new Vector3(0.038f, 0.038f, 0.038f), Vector3.zero, eyeMat);
                AddPart(bodyRoot, PrimitiveType.Capsule, "Fang_" + side, new Vector3(side * 0.06f, 0.16f, 0.31f), new Vector3(0.045f, 0.09f, 0.045f), new Vector3(135f, side * -10f, 0f), fangMat);
            }

            // 8 Kaki laba-laba panjang (2 ruas)
            var legList = new List<Transform>();
            float[] legAngles = { 42f, 16f, -14f, -42f };
            float[] legZ = { 0.20f, 0.13f, 0.05f, -0.03f };
            for (int r = 0; r < 4; r++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    var pivot = new GameObject($"SpiderLeg_{r}_{side}").transform;
                    pivot.SetParent(bodyRoot, false);
                    pivot.localPosition = new Vector3(side * 0.13f, 0.21f, legZ[r]);
                    pivot.localRotation = Quaternion.Euler(0f, side * -legAngles[r], 0f);

                    AddPart(pivot, PrimitiveType.Capsule, "Femur", new Vector3(side * 0.17f, 0.13f, 0f), new Vector3(0.05f, 0.20f, 0.05f), new Vector3(0f, 0f, side * -48f), bodyMat);
                    AddPart(pivot, PrimitiveType.Capsule, "Tibia", new Vector3(side * 0.38f, 0.01f, 0f), new Vector3(0.04f, 0.24f, 0.04f), new Vector3(0f, 0f, side * 14f), bodyMat);
                    legList.Add(pivot);
                }
            }
            anim.legs = legList.ToArray();

            return root;
        }
    }
}
