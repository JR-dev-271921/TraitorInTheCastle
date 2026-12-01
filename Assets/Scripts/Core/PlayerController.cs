using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Third-person movement. Reads a Move action bound to the gamepad left stick (driven by the
/// on-screen joystick on touch devices) and WASD/arrow keys for desktop testing.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    public float speed = 6f;
    public float turnSpeed = 720f;
    [HideInInspector] public bool inputLocked;

    CharacterController cc;
    Character me;
    InputAction move;
    float vy;

    public Vector2 MoveInput { get; private set; }

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        me = GetComponent<Character>();
        move = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
        move.AddBinding("<Gamepad>/leftStick");
        move.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
        move.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
            .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
    }

    void OnEnable() => move.Enable();
    void OnDisable() => move.Disable();
    void OnDestroy() => move.Dispose();

    void Update()
    {
        if (!cc.enabled) return;
        var gm = GameManager.I;
        bool canMove = (gm == null || gm.State == GameState.Playing) && (me == null || (me.IsAlive && !me.InTransit)) && !inputLocked;
        Vector2 input = canMove ? move.ReadValue<Vector2>() : Vector2.zero;
        MoveInput = input;

        Vector3 fwd = Vector3.forward, right = Vector3.right;
        var cam = Camera.main;
        if (cam)
        {
            fwd = cam.transform.forward; fwd.y = 0; fwd.Normalize();
            right = cam.transform.right; right.y = 0; right.Normalize();
        }
        Vector3 dir = fwd * input.y + right * input.x;
        if (dir.sqrMagnitude > 1f) dir.Normalize();

        vy = cc.isGrounded ? -2f : vy - 20f * Time.deltaTime;
        cc.Move((dir * speed + Vector3.up * vy) * Time.deltaTime);

        if (dir.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(dir), turnSpeed * Time.deltaTime);
    }
}
