using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Chunky candy button behaviour: while pressed the face moves down 8 px onto its 10 px solid shadow
/// (the shadow shrinks to 2 px); disabled buttons fade. Built by <see cref="Candy.Button"/>.
/// </summary>
[RequireComponent(typeof(Button))]
public class CandyButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IPointerEnterHandler
{
    public RectTransform face;
    public RectTransform shadow;
    public CanvasGroup group;
    public float shadowDepth = 10f;
    public float pressDepth = 8f;
    [Tooltip("Optional pulsing glow behind the button (PLAY).")]
    public Graphic glow;

    Button button;
    bool down, inside;
    bool lastInteractable = true;

    public Button Button => button ? button : (button = GetComponent<Button>());

    void Awake() { button = GetComponent<Button>(); Apply(); }

    public void OnPointerDown(PointerEventData e) { if (!Button.interactable) return; down = true; inside = true; Apply(); }
    public void OnPointerUp(PointerEventData e) { down = false; Apply(); }
    public void OnPointerExit(PointerEventData e) { inside = false; Apply(); }
    public void OnPointerEnter(PointerEventData e) { inside = true; Apply(); }

    void OnDisable() { down = false; Apply(); }

    void Apply()
    {
        bool pressed = down && inside;
        if (face) face.anchoredPosition = new Vector2(0, pressed ? -pressDepth : 0);
        if (shadow)
        {
            float d = pressed ? shadowDepth - pressDepth : shadowDepth;
            shadow.offsetMin = new Vector2(0, -d);
            shadow.offsetMax = new Vector2(0, -d);
        }
    }

    void Update()
    {
        bool on = Button.interactable;
        if (on != lastInteractable)
        {
            lastInteractable = on;
            if (group) group.alpha = on ? 1f : 0.5f;
            if (!on) { down = false; Apply(); }
        }
        if (glow && glow.enabled)
        {
            float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.2f);
            glow.color = new Color(glow.color.r, glow.color.g, glow.color.b, 0.35f + 0.4f * k);
            glow.rectTransform.localScale = Vector3.one * (1f + 0.04f * k);
        }
    }
}
