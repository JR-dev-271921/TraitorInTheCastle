using System.Reflection; using UnityEditor; using UnityEngine;
// Show the Game view Stats overlay and report the same numbers as text.
var gvType = typeof(Editor).Assembly.GetType("UnityEditor.GameView");
var gv = EditorWindow.GetWindow(gvType, false, null, false);
var f = gvType.GetField("m_Stats", BindingFlags.NonPublic | BindingFlags.Instance);
f?.SetValue(gv, true); gv.Repaint();
float fps = 1f / Mathf.Max(0.0001f, UnityStats.frameTime);
return $"quality={QualitySettings.names[QualitySettings.GetQualityLevel()]} batches={UnityStats.batches} setPass={UnityStats.setPassCalls} tris={UnityStats.triangles / 1000f:F0}k verts={UnityStats.vertices / 1000f:F0}k shadowCasters={UnityStats.shadowCasters} cpuMain={UnityStats.frameTime * 1000f:F1}ms render={UnityStats.renderTime * 1000f:F1}ms (~{fps:F0} fps editor) realtimeLights={Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Length}";
