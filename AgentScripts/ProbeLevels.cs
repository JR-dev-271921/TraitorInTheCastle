using UnityEngine; using UnityEngine.Rendering;
// Baked brightness per room from the light probes (current scenario), evaluated for an upward-facing surface.
string L(string n, Vector3 p){ LightProbes.GetInterpolatedProbe(p, null, out SphericalHarmonicsL2 sh); var c = new Color[1]; sh.Evaluate(new[]{Vector3.up}, c); return $"{n}={(c[0].r+c[0].g+c[0].b)/3f:F3}"; }
return string.Join(" ", L("Courtyard", new Vector3(0,0.9f,-8)), L("GreatHall", new Vector3(0,0.9f,44)), L("Gatehouse", new Vector3(1,0.9f,-39)), L("Library", new Vector3(47,0.9f,47)), L("Kitchen", new Vector3(-50,0.9f,40)), L("Chapel", new Vector3(48,0.9f,0)), L("Corridor", new Vector3(1,0.9f,-26)));
