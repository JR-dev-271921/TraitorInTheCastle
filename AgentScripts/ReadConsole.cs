var sb = new System.Text.StringBuilder();
int n = UnityEditor.LogEntries.StartGettingEntries();
var e = new UnityEditor.LogEntry();
for (int i = 0; i < n; i++) { UnityEditor.LogEntries.GetEntryInternal(i, e); sb.AppendLine($"[{e.mode}] {e.message.Split('\n')[0]}"); }
UnityEditor.LogEntries.EndGettingEntries();
return sb.ToString();
