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
