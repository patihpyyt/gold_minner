using UnityEngine;

[RequireComponent(typeof(TunnelBuilder))]
public class TunnelAutoFill : MonoBehaviour
{
    public GoldDigManager gold;
    public Transform liftReference;
    public float floorLift = 0.05f;

    public void Fill()
    {
        var tb = GetComponent<TunnelBuilder>();
        if (gold == null || liftReference == null || tb.tunnels == null)
        {
            Debug.LogError("[Lorong] Isi kolom Gold dan Lift Reference dulu, dan klik 'Buat Penanda Contoh'");
            return;
        }

        Vector3 lift = BoundsOf(liftReference).center;
        for (int layer = 0; layer < 3; layer++)
        {
            if (layer >= tb.tunnels.Length) break;
            var tn = tb.tunnels[layer];
            if (tn == null || tn.points == null || tn.points.Length < 3) continue;
            if (gold.goldItems.Length < layer * 2 + 2) continue;

            Transform a = gold.goldItems[layer * 2], b = gold.goldItems[layer * 2 + 1];
            if (a == null || b == null) { Debug.LogWarning("[Lorong] Slot emas lapisan " + (layer + 1) + " belum terisi"); continue; }

            Bounds ba = BoundsOf(a), bb = BoundsOf(b);
            float y = Mathf.Min(ba.min.y, bb.min.y) + floorLift;

            tn.points[0].position = new Vector3(lift.x, y, lift.z);
            tn.points[1].position = new Vector3(ba.center.x, y, ba.center.z);
            tn.points[2].position = new Vector3(bb.center.x, y, bb.center.z);
        }
        Debug.Log("[Lorong] Posisi penanda sudah diisi. Sekarang klik 'Bangun Lorong'.");
    }

    private static Bounds BoundsOf(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(t.position, Vector3.one);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }
}