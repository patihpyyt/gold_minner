using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[CustomEditor(typeof(TunnelAutoFill))]
public class TunnelAutoFillEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        GUILayout.Space(10);
        if (GUILayout.Button("Isi Posisi Penanda Otomatis", GUILayout.Height(34)))
        {
            var f = (TunnelAutoFill)target;
            var tb = f.GetComponent<TunnelBuilder>();
            foreach (var tn in tb.tunnels)
                if (tn != null && tn.points != null)
                    foreach (var p in tn.points)
                        if (p != null) Undo.RecordObject(p, "Isi penanda");
            f.Fill();
            EditorSceneManager.MarkSceneDirty(f.gameObject.scene);
        }
    }
}