using System.Collections.Generic;
using UnityEngine;

public class PickaxeHolder : MonoBehaviour
{
    [Header("Seret objek Beliung ke sini")]
    public Transform pickaxe;

    [Header("Tangan yang memegang")]
    public bool useLeftHand = true;

    [Header("Pegangan otomatis (disarankan)")]
    public bool autoAlign = true;
    [Tooltip("Letak genggaman di gagang: 0 = ujung bawah, 1 = pangkal kepala")]
    public float gripAlongHandle = 0.35f;
    [Tooltip("Miring beliung relatif ke karakter (x = condong ke depan)")]
    public Vector3 tiltEuler = new Vector3(20f, 0f, 0f);
    [Tooltip("Geser beliung dari telapak (x = kanan, y = atas, z = depan karakter)")]
    public Vector3 gripOffset = Vector3.zero;

    [Header("Cara lama (dipakai kalau Auto Align mati)")]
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
    public float armDirection = 1f;
    public Vector2 holdPose = new Vector2(-15f, -35f);
    public Vector2 windupPose = new Vector2(-150f, -60f);
    public Vector2 strikePose = new Vector2(-40f, -15f);

    [Header("Status Awal Alat Gali")]
    [Tooltip("Jika false, pemain harus mengambil beliung dulu di Pos_Mandor_Gubuk sebelum bisa menggali.")]
    public bool startEquipped = false;

    [HideInInspector] public float swingAngle;   // diisi oleh GoldDigManager

    public bool HasPickaxe => _equipped;
    public bool IsAttached => _attached;

    private Transform _player, _hand, _upperArm, _lowerArm;
    private Transform _indexProximal, _middleProximal, _middleIntermediate, _littleProximal, _thumbProximal;
    private Transform[] _fingers, _thumb;
    private Quaternion[] _fingerRest, _thumbRest;
    private Vector3 _worldScale = Vector3.zero;
    private bool _equipped;
    private bool _attached;
    private int _phase;
    private float _prev;
    private float _nextTry;

    // bentuk beliung (dalam ruang lokal beliung)
    private Vector3 _handleDir = Vector3.up;
    private Vector3 _bladeAxis = Vector3.forward;
    private Vector3 _gripLocal = Vector3.zero;
    private bool _shapeOk;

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
        _equipped = startEquipped;
        if (_equipped)
        {
            Attach();
        }
        else if (pickaxe != null && _worldScale == Vector3.zero)
        {
            _worldScale = pickaxe.lossyScale;
        }
    }

    public bool EquipPickaxe()
    {
        _equipped = true;
        if (_attached && pickaxe != null && _hand != null && pickaxe.parent == _hand)
            return true;
        return Attach();
    }

    private bool Attach()
    {
        var pmc = FindAnyObjectByType<TambangEmas.PlayerMinerController>();
        if (pmc == null || pickaxe == null)
        {
            Debug.LogError("[Beliung] Pemain atau beliung belum terisi");
            return false;
        }
        _player = pmc.transform;

        var anim = pmc.GetComponentInChildren<Animator>();
        if (anim == null || !anim.isHuman)
        {
            Debug.LogError("[Beliung] Model bukan Humanoid");
            return false;
        }

        _hand = anim.GetBoneTransform(useLeftHand ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        _upperArm = anim.GetBoneTransform(useLeftHand ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
        _lowerArm = anim.GetBoneTransform(useLeftHand ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
        _indexProximal = anim.GetBoneTransform(useLeftHand ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
        _middleProximal = anim.GetBoneTransform(useLeftHand ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
        _middleIntermediate = anim.GetBoneTransform(useLeftHand ? HumanBodyBones.LeftMiddleIntermediate : HumanBodyBones.RightMiddleIntermediate);
        _littleProximal = anim.GetBoneTransform(useLeftHand ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal);
        _thumbProximal = anim.GetBoneTransform(useLeftHand ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal);
        if (_hand == null)
        {
            Debug.LogError("[Beliung] Tulang tangan tidak ditemukan");
            return false;
        }

        if (_worldScale == Vector3.zero) _worldScale = pickaxe.lossyScale;

        pickaxe.SetParent(_hand, false);

        // matikan fisika beliung supaya tidak jatuh dari tangan atau menabrak karakter
        foreach (var rb in pickaxe.GetComponentsInChildren<Rigidbody>(true))
        {
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.detectCollisions = false;
        }
        foreach (var col in pickaxe.GetComponentsInChildren<Collider>(true))
            col.enabled = false;

        pickaxe.localPosition = localPosition;
        pickaxe.localEulerAngles = localEuler;
        Vector3 hs = _hand.lossyScale;
        pickaxe.localScale = new Vector3(_worldScale.x / hs.x, _worldScale.y / hs.y, _worldScale.z / hs.z) * sizeMultiplier;

        _shapeOk = ComputeShape();

        _fingers = CollectBones(anim, useLeftHand ? LeftFingerBones : RightFingerBones, out _fingerRest);
        _thumb = CollectBones(anim, useLeftHand ? LeftThumbBones : RightThumbBones, out _thumbRest);

        _attached = true;
        Debug.Log("[Beliung] Beliung dipasang ke tangan " + (useLeftHand ? "kiri" : "kanan") +
                  (_shapeOk ? " | bentuk beliung terbaca" : " | bentuk beliung GAGAL dibaca, pakai cara lama"));
        return true;
    }

    // membaca bentuk beliung: gagang = sumbu terpanjang, kepala = ujung yang lebih lebar
    private bool ComputeShape()
    {
        var verts = new List<Vector3>();
        foreach (var mf in pickaxe.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
            Matrix4x4 m = pickaxe.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            foreach (var v in mf.sharedMesh.vertices) verts.Add(m.MultiplyPoint3x4(v));
        }
        foreach (var smr in pickaxe.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr.sharedMesh == null || !smr.sharedMesh.isReadable) continue;
            Mesh baked = new Mesh();
            smr.BakeMesh(baked);
            Matrix4x4 m = pickaxe.worldToLocalMatrix * smr.transform.localToWorldMatrix;
            foreach (var v in baked.vertices) verts.Add(m.MultiplyPoint3x4(v));
            Destroy(baked);
        }
        if (verts.Count < 4) return false;

        var b = new Bounds(verts[0], Vector3.zero);
        foreach (var v in verts) b.Encapsulate(v);

        Vector3 size = b.size, min = b.min, max = b.max, c = b.center;
        int ax = (size.x >= size.y && size.x >= size.z) ? 0 : (size.y >= size.z ? 1 : 2);
        int o1 = (ax + 1) % 3, o2 = (ax + 2) % 3;
        float a0 = min[ax], a1 = max[ax], len = a1 - a0;
        if (len < 0.0001f) return false;

        float spreadLow = 0f, spreadHigh = 0f;
        foreach (var v in verts)
        {
            float a = v[ax];
            float d = new Vector2(v[o1] - c[o1], v[o2] - c[o2]).magnitude;
            if (a < a0 + 0.2f * len) spreadLow = Mathf.Max(spreadLow, d);
            if (a > a1 - 0.2f * len) spreadHigh = Mathf.Max(spreadHigh, d);
        }
        bool headAtMax = spreadHigh >= spreadLow;

        _handleDir = Vector3.zero;
        _handleDir[ax] = headAtMax ? 1f : -1f;

        float bottom = headAtMax ? a0 : a1;
        _gripLocal = c;
        _gripLocal[ax] = bottom + _handleDir[ax] * gripAlongHandle * len;

        int bladeIdx = size[o1] >= size[o2] ? o1 : o2;
        _bladeAxis = Vector3.zero;
        _bladeAxis[bladeIdx] = 1f;
        return true;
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
        if (!_equipped) return;

        // pasang ulang otomatis kalau beliung lepas dari tangan
        if (!_attached || _hand == null || pickaxe == null || pickaxe.parent != _hand)
        {
            if (Time.time < _nextTry) return;
            _nextTry = Time.time + 1f;
            if (_attached) Debug.LogWarning("[Beliung] Beliung lepas dari tangan, dipasang ulang");
            _attached = false;
            if (!Attach()) return;
        }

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

        // Hitung frame telapak tangan kiri yang sebenarnya (bukan pergelangan tangan saja)
        Vector3 knuckleMid = (_indexProximal != null && _littleProximal != null)
            ? (_indexProximal.position + _littleProximal.position) * 0.5f
            : (_middleProximal != null ? _middleProximal.position : _hand.position + _hand.up * 0.08f);

        Vector3 handOut = knuckleMid - _hand.position;
        if (handOut.sqrMagnitude < 0.00001f) handOut = _hand.up;
        handOut.Normalize();

        Vector3 thumbSide = (_indexProximal != null && _littleProximal != null)
            ? (_indexProximal.position - _littleProximal.position)
            : (_thumbProximal != null ? (_thumbProximal.position - _hand.position) : _hand.right);
        if (thumbSide.sqrMagnitude < 0.00001f) thumbSide = _hand.right;
        thumbSide.Normalize();

        Vector3 palmNormal = useLeftHand
            ? Vector3.Cross(thumbSide, handOut)
            : Vector3.Cross(handOut, thumbSide);
        if (palmNormal.sqrMagnitude < 0.00001f) palmNormal = _hand.forward;
        palmNormal.Normalize();
        thumbSide = Vector3.Cross(handOut, useLeftHand ? palmNormal : -palmNormal).normalized;

        if (curlFingers)
        {
            Vector3 autoFingerAx = ComputeFingerCurlAxis(palmNormal);
            CurlGroup(_fingers, _fingerRest, fingerAngle, autoFingerAx);
            CurlGroup(_thumb, _thumbRest, thumbAngle, autoFingerAx);
        }

        if (autoAlign && _shapeOk)
        {
            // Posisikan gagang tepat di tengah genggaman telapak tangan (antara pergelangan dan pangkal jari)
            float handLen = Mathf.Max(0.05f, Vector3.Distance(_hand.position, knuckleMid));
            Vector3 palmGripPos = Vector3.Lerp(_hand.position, knuckleMid, 0.72f)
                                  + palmNormal * Mathf.Clamp(handLen * 0.26f, 0.016f, 0.030f)
                                  + _hand.rotation * gripOffset;

            // Arah gagang melewati kepalan tangan (dari sisi kelingking ke ibu jari/depan) & mata beliung sejajar bidang ayunan
            Vector3 handleWorldDir = (thumbSide + handOut * 0.14f).normalized;
            Vector3 bladeWorldDir = Vector3.ProjectOnPlane(handOut, handleWorldDir);
            if (bladeWorldDir.sqrMagnitude < 0.0001f) bladeWorldDir = palmNormal;
            bladeWorldDir.Normalize();

            Quaternion localBasis = Quaternion.LookRotation(_bladeAxis, _handleDir);
            Quaternion worldBasis = Quaternion.LookRotation(bladeWorldDir, handleWorldDir);
            Quaternion rot = worldBasis * Quaternion.Inverse(localBasis);

            pickaxe.rotation = rot;
            float sc = pickaxe.lossyScale.x;
            pickaxe.position = palmGripPos - rot * (_gripLocal * sc);
        }
        else
        {
            pickaxe.localPosition = localPosition;
            pickaxe.localRotation = Quaternion.Euler(localEuler);
        }
    }

    private Vector3 ComputeFingerCurlAxis(Vector3 palmNormal)
    {
        if (_middleProximal != null && _middleIntermediate != null)
        {
            Vector3 fingerDir = (_middleIntermediate.position - _middleProximal.position);
            if (fingerDir.sqrMagnitude > 0.000001f)
            {
                Vector3 curlAxisWorld = Vector3.Cross(fingerDir.normalized, palmNormal);
                if (curlAxisWorld.sqrMagnitude > 0.00001f)
                {
                    return _middleProximal.InverseTransformDirection(curlAxisWorld.normalized).normalized;
                }
            }
        }
        return fingerAxis.sqrMagnitude < 0.0001f ? Vector3.right : fingerAxis.normalized;
    }

    private void RotateBone(Transform b, float angle, Vector3 axis)
    {
        if (b != null) b.rotation = Quaternion.AngleAxis(angle, axis) * b.rotation;
    }

    private void CurlGroup(Transform[] bones, Quaternion[] rest, float angle, Vector3 ax)
    {
        for (int i = 0; i < bones.Length; i++)
        {
            if (bones[i] == null) continue;
            float w = (i % 3 == 2) ? 0.7f : 1f;
            bones[i].localRotation = rest[i] * Quaternion.AngleAxis(angle * w, ax);
        }
    }
}