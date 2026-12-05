using UnityEngine;

public class BeliungDebug : MonoBehaviour
{
    public PickaxeHolder holder;

    private void OnGUI()
    {
        var st = new GUIStyle(GUI.skin.label) { fontSize = 16 };
        st.normal.textColor = Color.yellow;
        string t;
        if (holder == null) t = "BeliungDebug: kolom Holder masih kosong";
        else if (holder.pickaxe == null) t = "PickaxeHolder: kolom Pickaxe KOSONG";
        else
        {
            var p = holder.pickaxe;
            t = "Holder aktif: " + holder.isActiveAndEnabled +
                "\nBeliung aktif: " + p.gameObject.activeInHierarchy +
                "\nInduk beliung: " + (p.parent != null ? p.parent.name : "(tidak ada)") +
                "\nPosisi dunia: " + p.position.ToString("F2");
        }
        GUI.Box(new Rect(10, Screen.height - 130, 560, 120), "");
        GUI.Label(new Rect(18, Screen.height - 126, 544, 112), t, st);
    }
}