using UnityEngine;

/// <summary>Host rules chosen in the Lobby (persisted in PlayerPrefs) and the Home → Castle hand-off.</summary>
public static class MatchSettings
{
    public const string HomeScene = "Home";
    public const string CastleScene = "Castle";

    /// <summary>Set when the Castle scene is loaded from the Lobby / PLAY AGAIN: the match starts at once.</summary>
    public static bool StartOnLoad;
    /// <summary>Set by the results screen's LOBBY button: Home opens straight on the Lobby.</summary>
    public static bool OpenLobbyOnLoad;

    static int I(string k, int d) => PlayerPrefs.GetInt("TITC.Rule." + k, d);
    static void SetI(string k, int v) { PlayerPrefs.SetInt("TITC.Rule." + k, v); PlayerPrefs.Save(); }

    public static TimeOfDayChoice TimeOfDay { get => GameManager.SavedChoice; set => GameManager.SavedChoice = value; }
    /// <summary>Number of Traitors (1-3). 2 Traitors play with 8 knights, 3 with 10 (extra bots join the castle).</summary>
    public static int Traitors { get => Mathf.Clamp(I("Traitors", 1), 1, 3); set => SetI("Traitors", Mathf.Clamp(value, 1, 3)); }
    /// <summary>Knights in the castle for the chosen number of Traitors.</summary>
    public static int KnightsFor(int traitors) => traitors <= 1 ? 6 : traitors == 2 ? 8 : 10;
    public static bool ConfirmEjects { get => I("ConfirmEjects", 1) == 1; set => SetI("ConfirmEjects", value ? 1 : 0); }
    public static bool AnonymousVotes { get => I("AnonymousVotes", 1) == 1; set => SetI("AnonymousVotes", value ? 1 : 0); }
    public static int GreatBells { get => I("GreatBells", 1); set => SetI("GreatBells", Mathf.Clamp(value, 0, 5)); }
    public static int BellCooldown { get => I("BellCooldown", 15); set => SetI("BellCooldown", Mathf.Clamp(value, 0, 60)); }
    public static int VoteTime { get => I("VoteTime", 30); set => SetI("VoteTime", Mathf.Clamp(value, 15, 120)); }
    public static int KillCooldown { get => I("KillCooldown", 25); set => SetI("KillCooldown", Mathf.Clamp(value, 10, 60)); }
    /// <summary>Knight movement speed in percent of the base speed (player 6 m/s, bots 3.6 m/s). Default 115 %.</summary>
    public static int KnightSpeed { get => I("KnightSpeed", 115); set => SetI("KnightSpeed", Mathf.Clamp(value, 80, 150)); }
    public static int ChoresPerKnight { get => I("Chores", 3); set => SetI("Chores", Mathf.Clamp(value, 1, 5)); }

    static string roomCode;
    /// <summary>Display room code (e.g. MOAT42). Online play is not implemented yet: the code is for sharing.</summary>
    public static string RoomCode
    {
        get
        {
            if (roomCode != null) return roomCode;
            string[] words = { "MOAT", "KEEP", "TOWER", "GATE", "HALL", "CROWN", "BELL", "FORT" };
            roomCode = words[Random.Range(0, words.Length)] + Random.Range(10, 100);
            return roomCode;
        }
    }
}

/// <summary>The local player's profile (name, level, currencies, knight colour and outfit).</summary>
public static class PlayerProfile
{
    static string S(string k, string d) => PlayerPrefs.GetString("TITC.Profile." + k, d);
    static void SetS(string k, string v) { PlayerPrefs.SetString("TITC.Profile." + k, v); PlayerPrefs.Save(); }

    public static string Name { get => S("Name", "Pudding"); set => SetS("Name", value); }
    public static int Level => PlayerPrefs.GetInt("TITC.Profile.Level", 12);
    public static int Coins => PlayerPrefs.GetInt("TITC.Profile.Coins", 2450);
    public static void AddCoins(int n) { PlayerPrefs.SetInt("TITC.Profile.Coins", Coins + n); PlayerPrefs.Save(); }
    public static void AddXp(int n) { PlayerPrefs.SetInt("TITC.Profile.Xp", PlayerPrefs.GetInt("TITC.Profile.Xp", 0) + n); PlayerPrefs.Save(); }
    public static int Gems => PlayerPrefs.GetInt("TITC.Profile.Gems", 120);
    public static int SeasonXp => PlayerPrefs.GetInt("TITC.Profile.SeasonXp", 12);
    public const int SeasonXpMax = 30;

    public static Color Color
    {
        get => ColorUtility.TryParseHtmlString("#" + S("Color", "FFC83D"), out var c) ? c : Color.yellow;
        set => SetS("Color", ColorUtility.ToHtmlStringRGB(value));
    }

    public static string Helmet { get => S("Helmet", "Helmet_Crown"); set => SetS("Helmet", value); }
    public static string Top { get => S("Top", "Top_RoyalCape"); set => SetS("Top", value); }
    public static string Bottom { get => S("Bottom", ""); set => SetS("Bottom", value); }
    public static string Item { get => S("Item", ""); set => SetS("Item", value); }

    /// <summary>Dress a knight in the player's look.</summary>
    public static void Apply(CharacterCustomizer c)
    {
        if (!c) return;
        c.helmet = Helmet; c.top = Top; c.bottom = Bottom; c.item = Item;
        c.SetColor(Color);
        c.Apply();
    }

    public static readonly Color[] Palette =
    {
        Candy.H("ffc83d"), Candy.H("e8343f"), Candy.H("2e7bf0"), Candy.H("31c26b"), Candy.H("ff6fae"),
        Candy.H("8a5cf0"), Candy.H("ff8a24"), Candy.H("21b5b0"), Candy.H("e9edf5"), Candy.H("3b3a46"),
    };
}
