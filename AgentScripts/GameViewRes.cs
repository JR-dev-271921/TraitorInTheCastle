using System; using System.Reflection; using UnityEditor; using UnityEngine;
/// <summary>Set the Game view to a fixed resolution: script run --file AgentScripts/GameViewRes.cs --entry GameViewRes.Set --args '[2400,1080]'</summary>
public static class GameViewRes
{
    public static string Set(int w, int h)
    {
        var asm = typeof(Editor).Assembly;
        var sizesType = asm.GetType("UnityEditor.GameViewSizes");
        var instance = typeof(ScriptableSingleton<>).MakeGenericType(sizesType).GetProperty("instance").GetValue(null);
        var groupType = (GameViewSizeGroupType)sizesType.GetProperty("currentGroupType").GetValue(instance);
        var group = sizesType.GetMethod("GetGroup").Invoke(instance, new object[] { (int)groupType });
        var gType = group.GetType();
        int total = (int)gType.GetMethod("GetTotalCount").Invoke(group, null);
        int idx = -1;
        for (int i = 0; i < total; i++)
        {
            var s = gType.GetMethod("GetGameViewSize").Invoke(group, new object[] { i });
            var st = s.GetType();
            if ((int)st.GetProperty("width").GetValue(s) == w && (int)st.GetProperty("height").GetValue(s) == h) { idx = i; break; }
        }
        if (idx < 0)
        {
            var gvsType = asm.GetType("UnityEditor.GameViewSize"); var typeEnum = asm.GetType("UnityEditor.GameViewSizeType");
            var size = gvsType.GetConstructor(new[] { typeEnum, typeof(int), typeof(int), typeof(string) })
                .Invoke(new object[] { Enum.ToObject(typeEnum, 1), w, h, $"Phone {w}x{h}" });
            gType.GetMethod("AddCustomSize").Invoke(group, new[] { size });
            idx = total;
        }
        var gvType = asm.GetType("UnityEditor.GameView");
        var gv = EditorWindow.GetWindow(gvType, false, null, false);
        gvType.GetMethod("SizeSelectionCallback", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).Invoke(gv, new object[] { idx, null });
        return $"game view {w}x{h} (index {idx})";
    }
}
