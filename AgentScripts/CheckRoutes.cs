using UnityEngine; using UnityEngine.AI; using System.Linq; using System.Collections.Generic;
var rooms = Object.FindObjectsByType<Room>(FindObjectsSortMode.None).ToList();
string NameAt(Vector3 p){ foreach(var r in rooms) if(r.isMainRoom && r.ContainsXZ(p)) return r.roomName; foreach(var r in rooms) if(!r.isMainRoom && r.ContainsXZ(p)) return r.roomName; return "?"; }
Vector3 C(string n)=> rooms.First(r=>r.roomName==n && r.isMainRoom).transform.position;
string Route(string a, string b){
  var path=new NavMeshPath();
  NavMesh.SamplePosition(C(a)+new Vector3(0.5f,0,0.5f), out var ha, 6, -1); NavMesh.SamplePosition(C(b)+new Vector3(0.5f,0,0.5f), out var hb, 6, -1);
  NavMesh.CalculatePath(ha.position, hb.position, -1, path);
  float len=0; var seq=new List<string>();
  for(int i=0;i<path.corners.Length;i++){ if(i>0){ var p0=path.corners[i-1]; var p1=path.corners[i]; float d=Vector3.Distance(p0,p1); len+=d; for(float t=0;t<=d;t+=0.5f){ var n=NameAt(Vector3.Lerp(p0,p1,t/d)); var room = rooms.Any(r=>r.isMainRoom && r.roomName==n) ? n : null; if(room!=null && (seq.Count==0||seq[seq.Count-1]!=room)) seq.Add(room);} } }
  return $"{a}->{b}: {path.status} {len:F0}m ({len/6f:F0}s @6m/s) via {string.Join(" > ", seq)}";
}
var all = new[]{"Gatehouse","Stables","Forge","Kitchen","Chapel","Great Hall","Library","Treasury","Armoury","Dungeon","Herb Garden","Watchtower"};
var sb=new System.Text.StringBuilder();
foreach(var r in all) sb.AppendLine(Route("Courtyard", r));
sb.AppendLine(Route("Watchtower","Treasury"));
sb.AppendLine(Route("Kitchen","Great Hall"));
sb.AppendLine(Route("Dungeon","Library"));
sb.AppendLine(Route("Herb Garden","Watchtower"));
return sb.ToString();
