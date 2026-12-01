using UnityEngine; using UnityEngine.AI;
var pts = new (string, Vector3)[]{("Kitchen",new Vector3(-28,0,3)),("Armoury",new Vector3(28,0,3)),("Chapel",new Vector3(0,0,25)),("Courtyard",new Vector3(0,0,-25)),("SecretMid",new Vector3(-28,0,18))};
var from = new Vector3(0,0,3); var sb = new System.Text.StringBuilder();
foreach (var (n,p) in pts){ var path=new NavMeshPath(); NavMesh.CalculatePath(from,p,NavMesh.AllAreas,path); float len=0; for(int i=1;i<path.corners.Length;i++) len+=Vector3.Distance(path.corners[i-1],path.corners[i]); sb.Append($"Hall->{n}: {path.status} {len:F1}m\n"); }
var kp=new NavMeshPath(); NavMesh.CalculatePath(new Vector3(-28,0,3), new Vector3(-3,0,26), NavMesh.AllAreas, kp); float l=0; for(int i=1;i<kp.corners.Length;i++) l+=Vector3.Distance(kp.corners[i-1],kp.corners[i]);
sb.Append($"Kitchen->Chapel: {kp.status} {l:F1}m (via secret passage if < 50m)");
return sb.ToString();
