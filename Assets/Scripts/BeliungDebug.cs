using UnityEngine;

public class BeliungDebug : MonoBehaviour
{
    public PickaxeHolder holder;

    private void OnGUI()
    {
        var st = new GUIStyle(GUI.skin.label) { fontSize = 18 };
        st.normal.textColor = Color.yellow;
        string t;
        if (holder == null) t = "PickaxeDebug: Holder reference is empty";
        else if (holder.pickaxe == null) t = "PickaxeHolder: Pickaxe reference is EMPTY";
        else
        {
            var p = holder.pickaxe;
            t = "Holder active: " + holder.isActiveAndEnabled +
                "\nPickaxe active: " + p.gameObject.activeInHierarchy +
                "\nPickaxe parent: " + (p.parent != null ? p.parent.name : "(none)") +
                "\nWorld pos: " + p.position.ToString("F2");
        }
        GUI.Box(new Rect(10, Screen.height - 140, 580, 130), "");
        GUI.Label(new Rect(18, Screen.height - 134, 564, 120), t, st);
    }
}