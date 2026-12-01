using UnityEngine; using UnityEngine.EventSystems; using UnityEngine.InputSystem.OnScreen;
var stick = Object.FindAnyObjectByType<OnScreenStick>();
var rt = (RectTransform)stick.transform;
Vector2 c = RectTransformUtility.WorldToScreenPoint(null, rt.position);
var e = new PointerEventData(EventSystem.current){ position = c, pressPosition = c, button = PointerEventData.InputButton.Left };
ExecuteEvents.Execute(stick.gameObject, e, ExecuteEvents.pointerDownHandler);
e.position = c + new Vector2(-200, -20);  // push west
ExecuteEvents.Execute(stick.gameObject, e, ExecuteEvents.dragHandler);
var p = GameObject.Find("Player").transform.position;
return $"stick held at {c} -> player start {p}";
