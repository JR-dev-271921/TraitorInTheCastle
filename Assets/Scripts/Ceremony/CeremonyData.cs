using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>One knight as the Victory Ceremony sees them: look, side and match stats.</summary>
[System.Serializable]
public class CeremonyKnight
{
    public string name;
    public Color color = Color.white;
    public string helmet, top, bottom, item;
    public bool isPlayer, isTraitor;

    // match stats (MVP score = tasks + correct votes + sabotages fixed + bodies reported)
    public int tasksDone, correctVotes, sabotagesFixed, bodiesReported, knockouts;
    /// <summary>Seconds into the match when this knight finished all their chores (tie-break; +inf when unfinished).</summary>
    public float tasksFinishedAt = float.PositiveInfinity;

    public bool IsBot => !isPlayer;
    public int MvpScore => tasksDone + correctVotes + sabotagesFixed + bodiesReported;
    public string DisplayName => isPlayer ? "You" : name;
}

/// <summary>
/// The hand-off from a finished match to the Throne Room ceremony (and the results screen): who won, who sits on the
/// throne, who is punished. Also builds sample matches for the debug menu / opening the Throne Room directly.
/// </summary>
public static class CeremonyData
{
    public const string ThroneScene = "ThroneRoom";

    public static List<CeremonyKnight> Knights = new List<CeremonyKnight>();
    public static bool TraitorsWin;
    public static string Reason = "";
    /// <summary>Map the match was played on (judgments can be restricted to maps).</summary>
    public static string MapId = "Castle";
    /// <summary>A real match result is waiting for the Throne Room.</summary>
    public static bool HasMatch;
    /// <summary>XP / coins of this match already added to the profile.</summary>
    public static bool RewardsGiven;

    public static IEnumerable<CeremonyKnight> Winners => Knights.Where(k => k.isTraitor == TraitorsWin);
    public static IEnumerable<CeremonyKnight> Losers => Knights.Where(k => k.isTraitor != TraitorsWin);
    public static CeremonyKnight Player => Knights.FirstOrDefault(k => k.isPlayer);
    public static bool PlayerWon => Player != null && Player.isTraitor == TraitorsWin;

    /// <summary>The loyal MVP: highest score; tie-break = finished their chores first.</summary>
    public static CeremonyKnight Mvp(IEnumerable<CeremonyKnight> pool) =>
        pool.OrderByDescending(k => k.MvpScore).ThenBy(k => k.tasksFinishedAt).ThenBy(k => k.isPlayer ? 0 : 1).FirstOrDefault();

    /// <summary>Who sits on the throne: the traitor with the most knockouts, or the loyal MVP.</summary>
    public static CeremonyKnight King
    {
        get
        {
            var w = Winners.ToList();
            if (w.Count == 0) return null;
            if (TraitorsWin) return w.OrderByDescending(k => k.knockouts).ThenBy(k => k.isPlayer ? 0 : 1).First();
            return Mvp(w);
        }
    }

    /// <summary>Match MVP for the results screen (the King, which is the loyal MVP or the top traitor).</summary>
    public static CeremonyKnight MatchMvp => King;

    public static int XpFor(CeremonyKnight k) => k == null ? 0 : (k.isTraitor == TraitorsWin ? 120 : 40) + 10 * k.MvpScore + 15 * k.knockouts + (k == King ? 50 : 0);
    public static int CoinsFor(CeremonyKnight k) => k == null ? 0 : (k.isTraitor == TraitorsWin ? 60 : 20) + 5 * k.MvpScore + (k == King ? 25 : 0);

    // ------------------------------------------------------------------ sample matches (debug / direct play)
    static readonly string[] SampleNames = { "Lady Mira", "Sir Roland", "Dame Elsa", "Brother Tuck", "Squire Ned", "Sir Percival", "Dame Wren", "Sir Hugo", "Lady Ivy" };
    static readonly string[] Helmets = { "", "Helmet_TriplePlume", "Helmet_Horns", "Helmet_KettleHat", "" };
    static readonly string[] Tops = { "", "Top_CrestTabard", "Top_Chainmail", "" };
    static readonly string[] Items = { "", "Item_WoodenSword", "Item_RoundShield", "Item_Lantern", "Item_Banner", "" };

    /// <summary>
    /// Builds a sample match: <paramref name="knights"/> knights (player included), <paramref name="traitors"/> traitors.
    /// playerSide: 0 = player is the King, 1 = player wins but is not the King, 2 = player loses, 3 = no player (all bots).
    /// </summary>
    public static void Sample(bool traitorsWin, int traitors, int knights, int playerSide, int seed = 7)
    {
        var rng = new System.Random(seed);
        Knights = new List<CeremonyKnight>();
        TraitorsWin = traitorsWin;
        MapId = "Castle";
        Reason = traitorsWin ? "The Traitors have taken the castle!" : "Every chore is done. The castle is ready for the feast!";
        knights = Mathf.Clamp(knights, traitors + 1, 10);
        for (int i = 0; i < knights; i++)
        {
            var k = new CeremonyKnight
            {
                name = SampleNames[i % SampleNames.Length],
                color = PlayerProfile.Palette[(i + 1) % PlayerProfile.Palette.Length],
                helmet = Helmets[rng.Next(Helmets.Length)], top = Tops[rng.Next(Tops.Length)], item = Items[rng.Next(Items.Length)],
                isTraitor = i < traitors,
            };
            if (k.isTraitor) k.knockouts = rng.Next(0, 4);
            else
            {
                k.tasksDone = rng.Next(0, 4); k.correctVotes = rng.Next(0, 2); k.bodiesReported = rng.Next(0, 2);
                k.tasksFinishedAt = k.tasksDone >= 3 ? 60f + rng.Next(0, 200) : float.PositiveInfinity;
            }
            Knights.Add(k);
        }
        if (playerSide != 3)
        {
            // pick which knight is the player
            var winners = Knights.Where(k => k.isTraitor == traitorsWin).ToList();
            var losers = Knights.Where(k => k.isTraitor != traitorsWin).ToList();
            CeremonyKnight p;
            if (playerSide == 0) { p = winners[0]; if (traitorsWin) p.knockouts = 9; else { p.tasksDone = 9; p.tasksFinishedAt = 1f; } }
            else if (playerSide == 1 && winners.Count > 1) p = winners[winners.Count - 1];
            else p = losers[0];
            p.isPlayer = true;
            p.name = PlayerProfile.Name;
            p.color = PlayerProfile.Color;
            p.helmet = PlayerProfile.Helmet; p.top = PlayerProfile.Top; p.bottom = PlayerProfile.Bottom; p.item = PlayerProfile.Item;
            if (playerSide == 1 && p.isTraitor == traitorsWin) { p.knockouts = 0; p.tasksDone = 0; }
        }
        HasMatch = true;
        RewardsGiven = false;
    }
}

/// <summary>Player-side options (Home → Settings).</summary>
public static class GameSettings
{
    /// <summary>Skip the Victory Ceremony and go straight to the results.</summary>
    public static bool SkipCeremony
    {
        get => PlayerPrefs.GetInt("TITC.Settings.SkipCeremony", 0) == 1;
        set { PlayerPrefs.SetInt("TITC.Settings.SkipCeremony", value ? 1 : 0); PlayerPrefs.Save(); }
    }

    public static float SfxVolume
    {
        get => PlayerPrefs.GetFloat("TITC.Settings.Sfx", 1f);
        set { PlayerPrefs.SetFloat("TITC.Settings.Sfx", Mathf.Clamp01(value)); PlayerPrefs.Save(); }
    }
}
