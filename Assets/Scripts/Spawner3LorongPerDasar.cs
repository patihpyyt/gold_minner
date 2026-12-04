using UnityEngine;

public class Spawner3LorongPerDasar : MonoBehaviour
{
    [Header("Prefab / Template Lorong")]
    public LorongEmas prefabLorong;

    [Header("Posisi & Jarak 3 Lorong")]
    public float jarakAntarLorongX = 6f;
    public float[] kedalamanY = { -5f, -15f, -25f }; // tiap dasar tanah
    public bool bangunOtomatisSaatStart = true;

    private void Start()
    {
        if (bangunOtomatisSaatStart)
            SpawnSemua();
    }

    [ContextMenu("Spawn 3 Lorong Tiap Dasar")]
    public void SpawnSemua()
    {
        if (prefabLorong == null) return;

        for (int i = 0; i < kedalamanY.Length; i++)
        {
            float y = kedalamanY[i];
            for (int l = 0; l < 3; l++)
            {
                // l = 0 -> -jarak, l = 1 -> 0, l = 2 -> +jarak
                float offsetX = (l - 1) * jarakAntarLorongX;
                Vector3 pos = new Vector3(offsetX, y, transform.position.z);

                LorongEmas lorongBaru = Instantiate(prefabLorong, pos, Quaternion.identity, transform);
                lorongBaru.name = $"Dasar_{i + 1}_Lorong_{l + 1}";
                lorongBaru.Bangun();
            }
        }
    }
}