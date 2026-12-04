using UnityEngine;

public class PickaxeHolder : MonoBehaviour
{
    [Header("Seret objek Beliung ke sini")]
    public Transform pickaxe;

    [Header("Tangan yang memegang")]
    public bool useLeftHand = true;

    [Header("Posisi beliung di tangan (atur sampai pas)")]
    public Vector3 localPosition = new Vector3(0f, 0.05f, 0f);
    public Vector3 localEuler = Vector3.zero;
    public float sizeMultiplier = 1f;

    [Header("Genggaman jari")]
    public bool curlFingers = true;
    public Vector3 fingerAxis = new Vector3(0f, 0f, 1f);
    public float fingerAngle = 70f;
    public float thumbAngle = 30f;

    [Header("Gerakan lengan saat mengayun (x = lengan atas, y = siku)")]
    public bool animateArm = true;
    public float armDirection = 1f;                                  // ganti -1 kalau lengan bergerak terbalik
    public Vector2 holdPose = new Vector2(-15f, -35f);
    public Vector2 windupPose = new Vector2(-150f, -60f);
    public Vector2 strikePose = new Vector2(-40f, -15f);

    [HideInInspector] public float swingAngle;   // diisi oleh GoldDigManager

    private Transform _player, _hand, _upperArm, _lowerArm;
    private Transform[] _fingers, _thumb;
    private Quaternion[] _fingerRest, _thumbRest;
    private bool _attached;
    private int _phase;
    private float _prev;

    private static readonly HumanBodyBones[] LeftFingerBones =
    {
        HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal,
        HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal,
        HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal,
        HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal
    };
    private static readonly HumanBodyBones[] RightFingerBones =
    {
        HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal,
        HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal,
        HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal,
        HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal
    };
    private static readonly HumanBodyBones[] LeftThumbBones =
    {
        HumanBodyBones.LeftThumbProximal, HumanBodyBones.LeftThumbIntermediate, HumanBodyBones.LeftThumbDistal
    };
    private static readonly HumanBodyBones[] RightThumbBones =
    {
        HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate, HumanBodyBones.RightThumbDistal
    };

    private void Start()
    {
        var pmc = FindAnyObjectByType<TambangEmas.PlayerMinerController>();
        if (pmc == null || pickaxe == null) { Debug.LogError("[Beliung] Pemain atau beliung belum terisi"); return; }
        _player = pmc.transform;

        var anim = pmc.GetComponentInChildren<Animator>();
        if (anim == null || !anim.isHuman) { Debug.LogError("[Beliung] Model bukan Humanoid"); return; }

        _hand = anim.GetBoneTransform(useLeftHand ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        _upperArm = anim.GetBoneTransform(useLeftHand ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
        _lowerArm = anim.GetBoneTransform(useLeftHand ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
        if (_hand == null) { Debug.LogError("[Beliung] Tulang tangan tidak ditemukan"); return; }

        Vector3 ws = pickaxe.lossyScale;
        pickaxe.SetParent(_hand, false);
        pickaxe.localPosition = localPosition;
        pickaxe.localEulerAngles = localEuler;
        Vector3 hs = _hand.lossyScale;
        pickaxe.localScale = new Vector3(ws.x / hs.x, ws.y / hs.y, ws.z / hs.z) * sizeMultiplier;

        _fingers = CollectBones(anim, useLeftHand ? LeftFingerBones : RightFingerBones, out _fingerRest);
        _thumb = CollectBones(anim, useLeftHand ? LeftThumbBones : RightThumbBones, out _thumbRest);

        bool any = false;
        foreach (var f in _fingers) if (f != null) any = true;
        if (curlFingers && !any)
            Debug.LogWarning("[Beliung] Model tidak punya tulang jari, genggaman tidak bisa dilengkungkan");

        _attached = true;
        Debug.Log("[Beliung] Beliung dipasang ke tangan " + (useLeftHand ? "kiri" : "kanan"));
    }

    private Transform[] CollectBones(Animator anim, HumanBodyBones[] ids, out Quaternion[] rest)
    {
        var arr = new Transform[ids.Length];
        rest = new Quaternion[ids.Length];
        for (int i = 0; i < ids.Length; i++)
        {
            arr[i] = anim.GetBoneTransform(ids[i]);
            if (arr[i] != null) rest[i] = arr[i].localRotation;
        }
        return arr;
    }

    private void LateUpdate()
    {
        if (!_attached) return;

        // fase ayunan dibaca dari swingAngle yang dikirim GoldDigManager (biarkan Swing Sign = 1)
        float s = swingAngle;
        switch (_phase)
        {
            case 0: if (s < -1f) _phase = 1; break;
            case 1: if (s > _prev + 0.01f) _phase = 2; break;
            case 2: if (s > 94f) _phase = 3; break;
            case 3: if (s < 0.5f) _phase = 0; break;
        }
        _prev = s;

        if (animateArm)
        {
            Vector2 pose;
            switch (_phase)
            {
                case 1: pose = Vector2.Lerp(holdPose, windupPose, Mathf.Clamp01(s / -70f)); break;
                case 2: pose = Vector2.Lerp(windupPose, strikePose, Mathf.Clamp01((s + 70f) / 165f)); break;
                case 3: pose = Vector2.Lerp(strikePose, holdPose, Mathf.Clamp01(1f - s / 95f)); break;
                default: pose = holdPose; break;
            }
            Vector3 axis = _player.right;
            RotateBone(_upperArm, pose.x * armDirection, axis);
            RotateBone(_lowerArm, pose.y * armDirection, axis);
        }

        if (curlFingers)
        {
            CurlGroup(_fingers, _fingerRest, fingerAngle);
            CurlGroup(_thumb, _thumbRest, thumbAngle);
        }

        pickaxe.localPosition = localPosition;
        pickaxe.localRotation = Quaternion.Euler(localEuler);
    }

    private void RotateBone(Transform b, float angle, Vector3 axis)
    {
        if (b != null) b.rotation = Quaternion.AngleAxis(angle, axis) * b.rotation;
    }

    private void CurlGroup(Transform[] bones, Quaternion[] rest, float angle)
    {
        Vector3 ax = fingerAxis.sqrMagnitude < 0.0001f ? Vector3.forward : fingerAxis.normalized;
        for (int i = 0; i < bones.Length; i++)
        {
            if (bones[i] == null) continue;
            float w = (i % 3 == 2) ? 0.7f : 1f;      // ruas ujung melengkung sedikit lebih kecil
            bones[i].localRotation = rest[i] * Quaternion.AngleAxis(angle * w, ax);
        }
    }
}