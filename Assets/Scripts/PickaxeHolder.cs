using UnityEngine;

public class PickaxeHolder : MonoBehaviour
{
    [Header("Seret objek Beliung ke sini")]
    public Transform pickaxe;

    [Header("Posisi di tangan (atur sampai pas)")]
    public Vector3 localPosition = new Vector3(0f, 0.05f, 0f);
    public Vector3 localEuler = new Vector3(0f, 0f, 0f);
    public float sizeMultiplier = 1f;

    private void Start()
    {
        var pmc = FindAnyObjectByType<TambangEmas.PlayerMinerController>();
        if (pmc == null || pickaxe == null)
        {
            Debug.LogError("[Beliung] Pemain atau beliung belum terisi");
            return;
        }

        var anim = pmc.GetComponentInChildren<Animator>();
        Transform hand = (anim != null && anim.isHuman) ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
        if (hand == null)
        {
            Debug.LogError("[Beliung] Tulang tangan kanan tidak ditemukan (model bukan Humanoid?)");
            return;
        }

        Vector3 ws = pickaxe.lossyScale;      // simpan ukuran asli di dunia
        pickaxe.SetParent(hand, false);
        pickaxe.localPosition = localPosition;
        pickaxe.localEulerAngles = localEuler;
        Vector3 hs = hand.lossyScale;
        pickaxe.localScale = new Vector3(ws.x / hs.x, ws.y / hs.y, ws.z / hs.z) * sizeMultiplier;
        Debug.Log("[Beliung] Beliung dipasang ke tangan kanan");
    }

    private void Update()
    {
        // supaya bisa diatur langsung saat Play
        if (pickaxe != null && pickaxe.parent != null && pickaxe.parent.name != "Untitled")
        {
            pickaxe.localPosition = localPosition;
            pickaxe.localEulerAngles = localEuler;
        }
    }
}