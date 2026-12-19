using UnityEngine;

public class LorongEmas : MonoBehaviour
{
    [Header("Ukuran lorong")]
    public float panjang = 20f;
    public float lebar = 2.7f;
    public float tinggi = 2.35f;
    public float tebal = 0.5f;
    public bool buatDinding = true;
    public Material materialLorong;

    [Header("Kunci jalan masuk saat player masuk")]
    public bool kunciSaatMasuk = true;
    public string tagPlayer = "Player";
    public float jarakTriggerMasuk = 2.5f;
    public Material materialPenutup;

    [Header("Emas di lorong ini")]
    public Transform emas1;
    public Transform emas2;
    public float skalaEmas2 = 1f;

    private GameObject _penutupMasuk;
    private bool _sudahTerkunci;

    [ContextMenu("Bangun")]
    public void Bangun()
    {
        Hapus();
        _sudahTerkunci = false;

        var root = new GameObject("Lorong_Isi").transform;
        root.SetParent(transform, false);

        Kotak(root, "Lantai", new Vector3(0, -tebal / 2f, panjang / 2f),
              new Vector3(lebar + 2 * tebal, tebal, panjang), materialLorong);

        Kotak(root, "Atap", new Vector3(0, tinggi + tebal / 2f, panjang / 2f),
              new Vector3(lebar + 2 * tebal, tebal, panjang), materialLorong);

        if (buatDinding)
        {
            float x = lebar / 2f + tebal / 2f;
            Kotak(root, "Dinding_Kiri", new Vector3(-x, tinggi / 2f, panjang / 2f),
                  new Vector3(tebal, tinggi, panjang), materialLorong);

            Kotak(root, "Dinding_Kanan", new Vector3(x, tinggi / 2f, panjang / 2f),
                  new Vector3(tebal, tinggi, panjang), materialLorong);

            Kotak(root, "Ujung", new Vector3(0, tinggi / 2f, panjang + tebal / 2f),
                  new Vector3(lebar + 2 * tebal, tinggi, tebal), materialLorong);
        }

        // Penutup di pintu masuk (awalnya mati/nonaktif supaya player bisa masuk)
        _penutupMasuk = Kotak(
            root,
            "Penutup_Masuk",
            new Vector3(0, tinggi / 2f, -tebal / 2f),
            new Vector3(lebar, tinggi, tebal),
            materialPenutup != null ? materialPenutup : materialLorong
        );
        _penutupMasuk.SetActive(false);

        // Sensor di dalam lorong untuk menutup pintu belakang saat player masuk
        if (kunciSaatMasuk)
        {
            var triggerObj = new GameObject("Trigger_Kunci_Masuk");
            triggerObj.transform.SetParent(root, false);
            triggerObj.transform.localPosition = new Vector3(0, tinggi / 2f, jarakTriggerMasuk);

            var col = triggerObj.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(lebar * 0.9f, tinggi * 0.9f, 1f);

            var sensor = triggerObj.AddComponent<LorongEntrySensor>();
            sensor.Init(this, tagPlayer);
        }

        PindahEmas();
    }

    public void KunciJalanMasuk()
    {
        if (!kunciSaatMasuk || _sudahTerkunci) return;
        // Jika mode acak emas per lapisan aktif, jangan mengunci pintu masuk agar pemain bisa keluar mengambil emas di gua utama & kembali ke lift
        var gdm = FindAnyObjectByType<GoldDigManager>();
        if (gdm != null && gdm.randomizeGoldPerLayer) return;
        _sudahTerkunci = true;

        if (_penutupMasuk == null)
        {
            var root = transform.Find("Lorong_Isi");
            if (root != null)
            {
                var found = root.Find("Penutup_Masuk");
                if (found != null) _penutupMasuk = found.gameObject;
            }
        }

        if (_penutupMasuk != null)
            _penutupMasuk.SetActive(true);
    }

    [ContextMenu("Pindah Emas Saja")]
    public void PindahEmas()
    {
        if (emas1 != null)
            emas1.position = transform.TransformPoint(new Vector3(0, 0.6f, panjang * 0.35f));
        if (emas2 != null)
        {
            emas2.position = transform.TransformPoint(new Vector3(0, 0.6f, panjang * 0.8f));
            if (skalaEmas2 != 1f) emas2.localScale *= skalaEmas2;
        }
    }

    [ContextMenu("Hapus")]
    public void Hapus()
    {
        _sudahTerkunci = false;
        _penutupMasuk = null;
        var lama = transform.Find("Lorong_Isi");
        if (lama != null) DestroyImmediate(lama.gameObject);
    }

    private GameObject Kotak(Transform parent, string nama, Vector3 pos, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = nama;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }
}

public class LorongEntrySensor : MonoBehaviour
{
    private LorongEmas _lorong;
    private string _tagPlayer = "Player";

    public void Init(LorongEmas lorong, string tagPlayer)
    {
        _lorong = lorong;
        if (!string.IsNullOrEmpty(tagPlayer))
            _tagPlayer = tagPlayer;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_lorong == null) return;
        if (other.CompareTag(_tagPlayer) || other.transform.root.CompareTag(_tagPlayer))
        {
            _lorong.KunciJalanMasuk();
        }
    }
}