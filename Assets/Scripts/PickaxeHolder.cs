using UnityEngine;

public class PickaxeHolder : MonoBehaviour
{
    [Header("Seret objek Beliung ke sini")]
    public Transform pickaxe;

    [Header("Posisi di tangan")]
    public Vector3 localPosition = new Vector3(0f, 0.05f, 0f);
    public Vector3 localEuler = Vector3.zero;
    public float sizeMultiplier = 1f;

    [HideInInspector] public float swingAngle;   // diisi oleh GoldDigManager

    private Transform _hand, _player;
    private bool _attached;

    private void Start()
    {
        var pmc = FindAnyObjectByType<TambangEmas.PlayerMinerController>();
        if (pmc == null || pickaxe == null) { Debug.LogError("[Beliung] Pemain atau beliung belum terisi"); return; }
        _player = pmc.transform;

        var anim = pmc.GetComponentInChildren<Animator>();
        _hand = (anim != null && anim.isHuman) ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
        if (_hand == null) { Debug.LogError("[Beliung] Tulang tangan kanan tidak ditemukan"); return; }

        Vector3 ws = pickaxe.lossyScale;
        pickaxe.SetParent(_hand, false);
        pickaxe.localPosition = localPosition;
        pickaxe.localEulerAngles = localEuler;
        Vector3 hs = _hand.lossyScale;
        pickaxe.localScale = new Vector3(ws.x / hs.x, ws.y / hs.y, ws.z / hs.z) * sizeMultiplier;
        _attached = true;
        Debug.Log("[Beliung] Beliung dipasang ke tangan kanan");
    }

    private void LateUpdate()
    {
        if (!_attached) return;
        pickaxe.localPosition = localPosition;
        Quaternion baseRot = _hand.rotation * Quaternion.Euler(localEuler);
        pickaxe.rotation = Quaternion.AngleAxis(swingAngle, _player.right) * baseRot;
    }
}