using System; using System.Reflection; using UnityEditor; using UnityEngine;
var asm = typeof(Editor).Assembly;
var sizesType = asm.GetType("UnityEditor.GameViewSizes");
var instance = typeof(ScriptableSingleton<>).MakeGenericType(sizesType).GetProperty("instance").GetValue(null);
var groupType = (GameViewSizeGroupType)sizesType.GetProperty("currentGroupType").GetValue(instance);
var group = sizesType.GetMethod("GetGroup").Invoke(instance, new object[] { (int)groupType });
var gType = group.GetType();
int total = (int)gType.GetMethod("GetTotalCount").Invoke(group, null);
int idx = -1;
for (int i = 0; i < total; i++) {
  var s = gType.GetMethod("GetGameViewSize").Invoke(group, new object[] { i });
  var st = s.GetType();
  if ((int)st.GetProperty("width").GetValue(s) == 2400 && (int)st.GetProperty("height").GetValue(s) == 1080) { idx = i; break; }
}
if (idx < 0) {
  var gvsType = asm.GetType("UnityEditor.GameViewSize"); var typeEnum = asm.GetType("UnityEditor.GameViewSizeType");
  var size = gvsType.GetConstructor(new[] { typeEnum, typeof(int), typeof(int), typeof(string) })
      .Invoke(new object[] { Enum.ToObject(typeEnum, 1), 2400, 1080, "Phone Landscape 2400x1080" });
  gType.GetMethod("AddCustomSize").Invoke(group, new[] { size });
  idx = total;
}
var gvType = asm.GetType("UnityEditor.GameView");
var gv = EditorWindow.GetWindow(gvType, false, null, false);
gvType.GetMethod("SizeSelectionCallback", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).Invoke(gv, new object[] { idx, null });
var tr = gvType.GetProperty("targetRenderSize", BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public);
return $"group={groupType} index={idx} target={(tr != null ? tr.GetValue(gv) : "?")}";
