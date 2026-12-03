using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Live castle map in the HUD's top-right corner (Among Us style): a schematic of every room and corridor
/// (from the scene's <see cref="Room"/> areas), the player's own dot and markers on the player's unfinished chores.
/// Other knights are never shown, so the traitor stays hidden. Tap it to open a large labelled map; tap again to close.
/// Pure UI (a few dozen Images, static parts in their own canvas), so it costs almost nothing on phones.
/// </summary>
public class MiniMap : MonoBehaviour, IPointerClickHandler
{
    static readonly Color RoomFill = new Color(0.80f, 0.86f, 1f, 0.92f);
    static readonly Color HallFill = new Color(0.62f, 0.68f, 0.86f, 0.92f);
    static readonly Color CurrentFill = new Color(1f, 0.93f, 0.62f, 1f);
    static readonly Color Chore = Candy.H("ffd84a");

    class View
    {
        public RectTransform root, content, dynamicRoot, player;
        public Image playerFill;
        public readonly Dictionary<Room, Image> rooms = new Dictionary<Room, Image>();
        public readonly List<RectTransform> markers = new List<RectTransform>();
        public float scale; public Vector2 origin;
    }

    View mini, big;
    Rect world;
    Room[] areas = new Room[0];
    Room lastRoom;
    RectTransform bigPanel;

    public static MiniMap Create(RectTransform safe)
    {
        var rt = Candy.Rect(safe, "MiniMap", new Vector2(1, 1), new Vector2(-30, -26), new Vector2(380, 420));
        var mm = rt.gameObject.AddComponent<MiniMap>();
        mm.Build(rt);
        return mm;
    }

    void Build(RectTransform rt)
    {
        areas = FindObjectsByType<Room>(FindObjectsSortMode.None)
            .Where(r => !r.roomName.ToLowerInvariant().Contains("secret") && r.size.x > 0.5f && r.size.z > 0.5f).ToArray();
        if (areas.Length == 0) { gameObject.SetActive(false); return; }
        float x0 = areas.Min(r => r.transform.position.x - r.size.x / 2), x1 = areas.Max(r => r.transform.position.x + r.size.x / 2);
        float z0 = areas.Min(r => r.transform.position.z - r.size.z / 2), z1 = areas.Max(r => r.transform.position.z + r.size.z / 2);
        world = Rect.MinMaxRect(x0, z0, x1, z1);

        // frame (catches the tap)
        var hit = Candy.Img(rt, "Border", "RR", Candy.Navy);
        hit.raycastTarget = true;
        Candy.Img(rt, "Glass", "RR", new Color(0.12f, 0.1f, 0.28f, 0.82f), Candy.Fill(rt, "Glass", 6));
        mini = MakeView(rt, 16, false);

        // big map: dimmed full-screen overlay with a large labelled map, hidden until tapped
        var canvasRoot = (RectTransform)GetComponentInParent<Canvas>().transform;
        bigPanel = Candy.Fill(canvasRoot, "BigMap");
        var dim = Candy.Img(bigPanel, "Dim", "RRFill", new Color(0.05f, 0.04f, 0.12f, 0.72f));
        dim.sprite = null; dim.raycastTarget = true;
        dim.gameObject.AddComponent<MapCloser>().map = this;
        var card = Candy.Rect(bigPanel, "Card", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000, 1000), new Vector2(0.5f, 0.5f));
        Candy.Img(card, "Border", "RR", Candy.Navy);
        Candy.Img(card, "Glass", "RR", new Color(0.14f, 0.12f, 0.32f, 0.96f), Candy.Fill(card, "Glass", 8));
        big = MakeView(card, 40, true);
        Candy.TextAt(card, "CASTLE MAP", 44, new Vector2(0.5f, 1), new Vector2(0, 30), new Vector2(600, 70));
        Candy.TextAt(card, "tap anywhere to close", 26, new Vector2(0.5f, 0), new Vector2(0, -44), new Vector2(600, 40), TextAlignmentOptions.Center, new Color(1, 1, 1, 0.7f));
        bigPanel.gameObject.SetActive(false);
    }

    View MakeView(RectTransform parent, float pad, bool labels)
    {
        var v = new View { root = parent };
        var area = parent.rect.size - new Vector2(pad * 2, pad * 2);
        if (area.x <= 0) area = ((RectTransform)parent).sizeDelta - new Vector2(pad * 2, pad * 2);
        v.scale = Mathf.Min(area.x / world.width, area.y / world.height);
        var used = new Vector2(world.width, world.height) * v.scale;
        v.content = Candy.Rect(parent, "Map", new Vector2(0.5f, 0.5f), Vector2.zero, used, new Vector2(0.5f, 0.5f));
        v.origin = -used / 2;
        // corridors first, then rooms on top
        foreach (var r in areas.OrderBy(a => a.isMainRoom ? 1 : 0))
        {
            var c = new Vector2(r.transform.position.x, r.transform.position.z);
            var size = new Vector2(r.size.x, r.size.z) * v.scale;
            var img = Candy.Img(v.content, r.roomName, r.isMainRoom ? "RRFill" : "RRFill", r.isMainRoom ? RoomFill : HallFill,
                Candy.Rect(v.content, r.roomName, new Vector2(0.5f, 0.5f), ToMap(v, c), size + Vector2.one * (r.isMainRoom ? 0f : 1f), new Vector2(0.5f, 0.5f)));
            img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = labels ? 3f : 8f;
            v.rooms[r] = img;
            if (labels && r.isMainRoom)
            {
                var t = Candy.TextAt(v.content, r.roomName.ToUpperInvariant(), Mathf.Clamp(size.x * 0.13f, 16, 30), new Vector2(0.5f, 0.5f),
                    ToMap(v, c), new Vector2(Mathf.Max(size.x, 120), 40), TextAlignmentOptions.Center, Candy.Navy, false);
            }
        }
        // dynamic layer (own canvas, so moving dots don't rebuild the room shapes)
        v.dynamicRoot = Candy.Fill(v.content, "Live");
        v.dynamicRoot.gameObject.AddComponent<Canvas>();
        v.player = Candy.Rect(v.dynamicRoot, "Player", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * (labels ? 46 : 30), new Vector2(0.5f, 0.5f));
        Candy.Img(v.player, "Glow", "Glow", new Color(1, 1, 1, 0.55f), Candy.Fill(v.player, "Glow", labels ? -22 : -14));
        Candy.Img(v.player, "Ring", "CircleFill", Color.white);
        v.playerFill = Candy.Img(v.player, "Fill", "CircleFill", Color.red, Candy.Fill(v.player, "Fill", labels ? 6 : 4));
        return v;
    }

    Vector2 ToMap(View v, Vector2 worldXZ) => v.origin + (worldXZ - world.min) * v.scale;

    void Update()
    {
        var gm = GameManager.I;
        if (gm == null || gm.Player == null || mini == null) return;
        var p = gm.Player;
        if (BigOpen && (gm.State != GameState.Playing || gm.InCutscene)) SetBig(false);
        var pos = new Vector2(p.transform.position.x, p.transform.position.z);

        // highlight the room the player is in
        var room = areas.FirstOrDefault(a => a.isMainRoom && a.ContainsXZ(p.transform.position)) ?? areas.FirstOrDefault(a => a.ContainsXZ(p.transform.position));
        if (room != lastRoom)
        {
            foreach (var view in new[] { mini, big })
                foreach (var kv in view.rooms) kv.Value.color = kv.Key == room ? CurrentFill : kv.Key.isMainRoom ? RoomFill : HallFill;
            lastRoom = room;
        }

        float pulse = 1f + 0.12f * Mathf.Sin(Time.unscaledTime * 6f);
        foreach (var view in new[] { mini, big })
        {
            if (view == big && !bigPanel.gameObject.activeSelf) continue;
            view.player.anchoredPosition = ToMap(view, pos);
            view.player.localScale = Vector3.one * pulse;
            view.playerFill.color = p.color;
            UpdateMarkers(view, p);
        }
    }

    void UpdateMarkers(View v, Character p)
    {
        var tasks = p.tasks;
        int n = tasks.Count;
        while (v.markers.Count < n)
        {
            bool bigView = v == big;
            var m = Candy.Rect(v.dynamicRoot, "Chore", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * (bigView ? 40 : 24), new Vector2(0.5f, 0.5f));
            Candy.Img(m, "Ring", "CircleFill", Candy.Navy);
            Candy.Img(m, "Fill", "CircleFill", Chore, Candy.Fill(m, "Fill", bigView ? 5 : 3));
            Candy.Text(m, "!", bigView ? 30 : 20, Candy.Navy, TextAlignmentOptions.Center, false);
            m.SetSiblingIndex(0);                       // under the player dot
            v.markers.Add(m);
        }
        float bob = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f)) * (v == big ? 6f : 3f);
        for (int i = 0; i < v.markers.Count; i++)
        {
            bool on = i < n && tasks[i] != null;
            if (v.markers[i].gameObject.activeSelf != on) v.markers[i].gameObject.SetActive(on);
            if (!on) continue;
            var s = tasks[i].transform.position;
            v.markers[i].anchoredPosition = ToMap(v, new Vector2(s.x, s.z)) + Vector2.up * bob;
        }
    }

    public void OnPointerClick(PointerEventData e) => SetBig(true);
    public void SetBig(bool on) { if (bigPanel) bigPanel.gameObject.SetActive(on); }
    public bool BigOpen => bigPanel && bigPanel.gameObject.activeSelf;

    class MapCloser : MonoBehaviour, IPointerClickHandler
    {
        public MiniMap map;
        public void OnPointerClick(PointerEventData e) => map.SetBig(false);
    }
}
