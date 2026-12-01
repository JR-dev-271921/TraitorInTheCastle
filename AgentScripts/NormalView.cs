using UnityEngine;
RenderSettings.ambientLight = new Color(0.16f, 0.16f, 0.2f);
GameObject.Find("Moonlight").GetComponent<Light>().intensity = 0.35f;
GameObject.Find("MapCamera").GetComponent<Camera>().enabled = false;
foreach (var tm in Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None)) if (tm.name.StartsWith("MapLabel")) Object.Destroy(tm.gameObject);
var gm = GameManager.I;
return $"traitor={gm.Traitor.displayName} playerChores={string.Join(", ", gm.Player.tasks.ConvertAll(t => t.Label))} total={gm.TotalTasks}";
