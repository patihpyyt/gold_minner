using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(TunnelBuilder))]
public class TunnelBuilderEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var tb = (TunnelBuilder)target;

        GUILayout.Space(12);
        if (GUILayout.Button("1. Buat Penanda Contoh", GUILayout.Height(34))) tb.MakeMarkers();
        if (GUILayout.Button("2. Bangun Lorong", GUILayout.Height(34))) tb.Build();
        if (GUILayout.Button("Hapus Lorong", GUILayout.Height(26))) tb.Clear();
    }
}