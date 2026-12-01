using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Play-mode test helpers, run with: unity command script run --file AgentScripts/T.cs --entry T.X --args '[...]'</summary>
public static class T
{
    static GameManager GM => GameManager.I;

    public static string Tp(float x, float z, float faceX, float faceZ)
    {
        GM.Player.Teleport(new Vector3(x, 0.1f, z), new Vector3(faceX, 0, faceZ));
        return $"player at {GM.Player.transform.position} room={GM.RoomNameAt(GM.Player.transform.position)}";
    }

    public static string State()
    {
        var gm = GM; var ui = GameUI.I;
        var use = gm.CurrentUse(out var tgt);
        var bots = string.Join(" | ", gm.characters.Where(c => !c.isPlayer).Select(c =>
            $"{c.displayName}{(c.isTraitor ? "[T]" : "")}:{(c.IsAlive ? gm.RoomNameAt(c.transform.position) : (c.Ejected ? "ejected" : "KO"))}:{c.GetComponent<BotBrain>()?.DebugState}"));
        var fader = Camera.main.GetComponent<WallFader>();
        return $"t={Time.time:F0} state={gm.State} traitor={gm.Traitor.displayName} chores={gm.DoneTasks}/{gm.TotalTasks} " +
               $"room={gm.RoomNameAt(gm.Player.transform.position)} use={use}:{(tgt ? tgt.name : "-")} glow={ui.UseGlowing} " +
               $"fadedWalls={(fader ? fader.FadedCount : -1)} toast='{ui.LastToast}' minigame={(ui.ActiveMiniGame ? ui.ActiveMiniGame.GetType().Name : "none")} " +
               $"meeting={ui.MeetingOpen} end={(ui.EndPanel ? (gm.PlayerWon ? "WIN" : "LOSE") : "-")} result='{gm.LastMeetingResult}'\n{bots}";
    }

    public static string Click(string buttonName)
    {
        var b = GameObject.Find(buttonName)?.GetComponent<Button>();
        if (!b) return "no button " + buttonName;
        bool was = b.interactable;
        ExecuteEvents.Execute(b.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
        return $"clicked {buttonName} (interactable={was})";
    }

    /// <summary>Put the player next to a named chore station.</summary>
    public static string ToStation(string chore)
    {
        var s = GM.stations.First(st => st.choreName == chore);
        var p = s.StandPosition;
        GM.Player.Teleport(p, s.transform.position);
        return $"at {chore} ({s.roomName}); player has it: {GM.Player.tasks.Contains(s)}";
    }

    public static string GiveChore(string chore)
    {
        var s = GM.stations.First(st => st.choreName == chore);
        if (!GM.Player.tasks.Contains(s)) GM.Player.tasks.Add(s);
        return string.Join(", ", GM.Player.tasks.Select(t => t.choreName));
    }

    public static string ToPassage(string name)
    {
        var p = GM.passages.First(sp => sp.passageName == name);
        GM.Player.Teleport(p.UsePosition, p.transform.position);
        return $"at {name} use={GM.CurrentUse(out _)}";
    }

    public static string PlayerPos() => $"{GM.Player.transform.position} room={GM.RoomNameAt(GM.Player.transform.position)} inTransit={GM.Player.InTransit}";

    /// <summary>Freeze bots (so screenshots/tests are deterministic) or release them.</summary>
    public static string Bots(bool frozen)
    {
        foreach (var b in Object.FindObjectsByType<BotBrain>(FindObjectsSortMode.None)) b.enabled = !frozen;
        foreach (var a in Object.FindObjectsByType<UnityEngine.AI.NavMeshAgent>(FindObjectsSortMode.None)) if (a.enabled && a.isOnNavMesh) a.isStopped = frozen;
        return frozen ? "bots frozen" : "bots running";
    }

    /// <summary>Move a bot next to the player.</summary>
    public static string BotNear(string name, float dx, float dz)
    {
        var c = GM.characters.First(ch => ch.displayName == name);
        var p = GM.Player.transform.position + new Vector3(dx, 0, dz);
        c.Teleport(p, GM.Player.transform.position);
        return $"{name} at {c.transform.position}";
    }
}

public static class T2
{
    /// <summary>Open the chore at the player's position via USE, then play it with real UI input calls.</summary>
    public static async System.Threading.Tasks.Task<string> PlayChore()
    {
        var gm = GameManager.I; var ui = GameUI.I;
        int before = gm.DoneTasks;
        T.Click("USE Button");
        var g = ui.ActiveMiniGame;
        if (!g) return "no minigame opened";
        string kind = g.GetType().Name;
        switch (g)
        {
            case SharpenSwordGame s: for (int i = 0; i < 40; i++) s.SwipeAt(new Vector2(i % 2 == 0 ? -280 : 280, 0)); break;
            case StirStewGame s: for (int d = 0; d <= 1150; d += 10) s.StirAt(new Vector2(Mathf.Cos(d * Mathf.Deg2Rad), Mathf.Sin(d * Mathf.Deg2Rad)) * 150f); break;
            case PlaceholderGame p: for (int i = 0; i < PlaceholderGame.RequiredTaps; i++) p.Tap(); break;
            case RingBellsGame b:
                for (int round = 0; round < 2; round++)
                {
                    while (!b.Accepting) await System.Threading.Tasks.Task.Delay(100);
                    foreach (var n in b.CurrentSequence) b.Press(n);
                    await System.Threading.Tasks.Task.Delay(300);
                }
                break;
        }
        await System.Threading.Tasks.Task.Delay(1500);
        return $"{kind}: finished={g == null || g.Finished} windowClosed={ui.ActiveMiniGame == null} chores {before}->{gm.DoneTasks}/{gm.TotalTasks} left=[{string.Join(", ", gm.Player.tasks.Select(t => t.choreName))}] toast='{ui.LastToast}'";
    }
}

public static class T3
{
    static System.Threading.Tasks.Task D(int ms) => System.Threading.Tasks.Task.Delay(ms);

    /// <summary>Teleport to a chore (giving it to the player if needed) and press USE.</summary>
    public static string Open(string chore)
    {
        T.GiveChore(chore);
        T.ToStation(chore);
        var gm = GameManager.I;
        // Let one frame pass is not needed: USE is resolved from positions directly.
        gm.PlayerUse();
        var g = GameUI.I.ActiveMiniGame;
        return g ? $"opened {g.GetType().Name}" : $"nothing opened (use={gm.CurrentUse(out var t)}:{(t ? t.name : "-")})";
    }

    /// <summary>Play the open mini-game to completion through its pointer / tap API.</summary>
    public static async System.Threading.Tasks.Task<string> Play()
    {
        var gm = GameManager.I; var ui = GameUI.I;
        var g = ui.ActiveMiniGame;
        if (!g) return "no minigame open";
        string kind = g.GetType().Name; int before = gm.DoneTasks; float t0 = Time.realtimeSinceStartup;
        switch (g)
        {
            case ChandelierGame c:
                c.SimDown(c.TorchPos + new Vector2(0, 20));
                foreach (var tip in c.candleTips.ToArray()) { c.SimMove(tip); await D(60); }
                c.SimUp(Vector2.zero); break;
            case CopyScrollGame s:
                for (int l = 0; l < 3 && !s.Finished; l++)
                {
                    var cps = s.Checkpoints.ToArray();
                    s.SimDown(cps[0]);
                    foreach (var cp in cps) s.SimMove(cp);
                    s.SimUp(cps[cps.Length - 1]);
                    await D(100);
                }
                break;
            case CountCoinsGame cc:
            {
                var coins = cc.coins; int n = coins.Count; int pick = -1;
                for (int m = 1; m < (1 << n) && pick < 0; m++)
                { int sum = 0; for (int i = 0; i < n; i++) if ((m & (1 << i)) != 0) sum += coins[i].value; if (sum == cc.Target) pick = m; }
                for (int i = 0; i < n; i++) if ((pick & (1 << i)) != 0) { cc.SimDown(coins[i].pos); cc.SimUp(coins[i].pos); await D(80); }
                break;
            }
            case PumpBellowsGame pb:
                for (int i = 0; i < 300 && !pb.Finished; i++) { if (pb.Heat < 0.64f) pb.SimDown(Vector2.zero); await D(70); }
                break;
            case OilChainsGame oc:
                oc.SimDown(oc.Links[0]);
                foreach (var l in oc.Links.ToArray()) { oc.SimMove(l); await D(15); }
                oc.SimUp(Vector2.zero); break;
            case WaterHerbsGame wh:
                for (int i = 0; i < 3; i++)
                {
                    wh.SimDown(new Vector2(WaterHerbsGame.PlantX[i], 0));
                    for (int k = 0; k < 200 && wh.water[i] < 0.85f; k++) await D(20);
                    wh.SimUp(new Vector2(WaterHerbsGame.PlantX[i], 0));
                    await D(100);
                }
                break;
            case NailHorseshoeGame nh:
                for (int i = 0; i < 1500 && !nh.Finished; i++) { if (Mathf.Abs(nh.MarkerX) < NailHorseshoeGame.ZoneHalf * 0.6f) nh.SimDown(Vector2.zero); await D(10); }
                break;
            case RaisePortcullisGame rp:
                rp.SimDown(RaisePortcullisGame.Crank + new Vector2(100, 0));
                for (int d = 0; d <= 360 * 3 && !rp.Finished; d += 15)
                { rp.SimMove(RaisePortcullisGame.Crank + new Vector2(Mathf.Cos(d * Mathf.Deg2Rad), Mathf.Sin(d * Mathf.Deg2Rad)) * 100f); if (d % 90 == 0) await D(16); }
                rp.SimUp(Vector2.zero); break;
            case RaiseBannerGame rb:
                for (int i = 0; i < RaiseBannerGame.SwipesNeeded; i++) { rb.SimDown(new Vector2(-150, -180)); rb.SimMove(new Vector2(-150, 0)); rb.SimUp(new Vector2(-150, 60)); await D(250); }
                break;
            case DrawWaterGame dw:
                dw.SimDown(DrawWaterGame.Crank + new Vector2(90, 0));
                for (int d = 0; d <= 360 * 2 + 60; d += 15) dw.SimMove(DrawWaterGame.Crank + new Vector2(Mathf.Cos(d * Mathf.Deg2Rad), Mathf.Sin(d * Mathf.Deg2Rad)) * 90f);
                dw.SimUp(Vector2.zero);
                await D(100);
                var bp = dw.BucketPos;
                dw.SimDown(bp);
                for (int k = 1; k <= 10; k++) dw.SimMove(Vector2.Lerp(bp, DrawWaterGame.Trough, k / 10f));
                dw.SimUp(DrawWaterGame.Trough); break;
            case SharpenSwordGame sw: for (int i = 0; i < 40; i++) sw.SwipeAt(new Vector2(i % 2 == 0 ? -280 : 280, 0)); break;
            case StirStewGame st: for (int d = 0; d <= 1150; d += 10) st.StirAt(new Vector2(Mathf.Cos(d * Mathf.Deg2Rad), Mathf.Sin(d * Mathf.Deg2Rad)) * 150f); break;
            case RingBellsGame b:
                for (int round = 0; round < 2; round++)
                {
                    for (int k = 0; k < 100 && !b.Accepting; k++) await D(100);
                    foreach (var n in b.CurrentSequence) b.Press(n);
                    await D(300);
                }
                break;
        }
        for (int k = 0; k < 30 && ui.ActiveMiniGame != null; k++) await D(100);
        return $"{kind}: finished={g == null || g.Finished} in {Time.realtimeSinceStartup - t0:F1}s, window closed={ui.ActiveMiniGame == null}, chores {before}->{gm.DoneTasks}/{gm.TotalTasks}";
    }

    public static string Start(string mode)
    {
        T.Click(mode.ToUpperInvariant() + " Button");
        T.Click("START Button");
        var gm = GameManager.I;
        return $"state={gm.State} time={gm.TimeOfDay} sight={gm.SightRange} lightmaps={LightmapSettings.lightmaps.Length} realtimeLights={LightingScenarios.I?.ActiveRealtimeLights}";
    }
}

public static class T4
{
    /// <summary>Knock out the named bot (killer = the Traitor, or another bot if the victim is the Traitor).</summary>
    public static string KO(string victimName)
    {
        var gm = GameManager.I;
        var v = gm.characters.First(c => c.displayName == victimName);
        var k = v == gm.Traitor ? gm.characters.First(c => c != v && !c.isPlayer) : gm.Traitor;
        gm.KnockOut(k, v);
        return $"{k.displayName} knocked out {victimName}; anim={v.Anim?.Current} state={gm.State}";
    }

    public static string Anims() => string.Join(" | ", GameManager.I.characters.Select(c => $"{c.displayName}:{(c.Anim ? c.Anim.Current : "-")}"));

    public static string Fps()
    {
        return $"fps~{1f / Time.smoothDeltaTime:F0} dt={Time.smoothDeltaTime * 1000f:F1}ms";
    }
}

public static class T5
{
    public static string Report(string body)
    {
        var gm = GameManager.I;
        gm.ReportBody(gm.Player, gm.characters.First(c => c.displayName == body));
        return $"state={gm.State} anims: {T4.Anims()}";
    }

    public static string VoteTraitor()
    {
        var gm = GameManager.I;
        gm.PlayerCastVote(gm.Traitor);
        return $"voted {gm.Traitor.displayName}; player anim={gm.Player.Anim?.Current}";
    }

    public static string Summary() => $"state={GameManager.I.State} result='{GameManager.I.LastMeetingResult}' won={GameManager.I.PlayerWon} | {T4.Anims()}";
}
