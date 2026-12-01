using UnityEngine; using UnityEngine.EventSystems; using UnityEngine.InputSystem.OnScreen;
var stick = Object.FindAnyObjectByType<OnScreenStick>();
var pc = Object.FindAnyObjectByType<PlayerController>();
var input = pc.MoveInput;
var e = new PointerEventData(EventSystem.current){ button = PointerEventData.InputButton.Left };
ExecuteEvents.Execute(stick.gameObject, e, ExecuteEvents.pointerUpHandler);
return $"moveInput while held={input}, player now {pc.transform.position}, room={GameManager.I.RoomNameAt(pc.transform.position)}";
