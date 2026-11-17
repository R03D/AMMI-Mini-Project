using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class SimpleCharacterMovement : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float jumpHeight = 1.2f;
    [SerializeField] private float gravity = -20f;

    private CharacterController controller;
    private float verticalVelocity;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        Vector2 input = Vector2.zero;

        if (keyboard != null)
        {
            if (keyboard.aKey.isPressed || keyboard.aKey.isPressed)
                input.x -= 1f;
            if (keyboard.dKey.isPressed || keyboard.dKey.isPressed)
                input.x += 1f;
            if (keyboard.sKey.isPressed || keyboard.sKey.isPressed)
                input.y -= 1f;
            if (keyboard.wKey.isPressed || keyboard.wKey.isPressed)
                input.y += 1f;
        }

        input = Vector2.ClampMagnitude(input, 1f);

        bool grounded = controller.isGrounded;

        if (grounded && verticalVelocity < 0f)
            verticalVelocity = -2f;

        if (grounded && keyboard != null &&
            keyboard.spaceKey.wasPressedThisFrame)
        {
            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }

        verticalVelocity += gravity * Time.deltaTime;

        Vector3 move =
            transform.right * input.x +
            transform.forward * input.y;

        Vector3 velocity =
            move * moveSpeed +
            Vector3.up * verticalVelocity;

        controller.Move(velocity * Time.deltaTime);
    }
}