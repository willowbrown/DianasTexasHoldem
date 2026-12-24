using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace HoldEm
{
    /// <summary>
    /// Drag with the right button (or use the arrow keys) to look around the table,
    /// and scroll to zoom. Space returns to your seat.
    /// </summary>
    public sealed class OrbitCamera : MonoBehaviour
    {
        private static readonly Vector3 Target = new Vector3(0, 0, -0.4f);

        private float yaw, pitch = 44f, distance = 17.5f;

        private void LateUpdate()
        {
            ReadInput(out Vector2 turn, out float zoom, out bool reset);

            if (reset)
            {
                yaw = 0f;
                pitch = 44f;
                distance = 17.5f;
            }

            yaw += turn.x;
            pitch = Mathf.Clamp(pitch - turn.y, 15f, 85f);
            if (zoom != 0f)
                distance = Mathf.Clamp(distance - Mathf.Sign(zoom) * 1.2f, 9f, 26f);

            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0);
            transform.SetPositionAndRotation(Target - rotation * Vector3.forward * distance, rotation);
        }

        private static void ReadInput(out Vector2 turn, out float zoom, out bool reset)
        {
            turn = Vector2.zero;
            zoom = 0f;
            reset = false;
            float step = 70f * Time.deltaTime;

#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.rightButton.isPressed)
                    turn = mouse.delta.ReadValue() * 0.2f;
                zoom = mouse.scroll.ReadValue().y;
            }

            Keyboard keys = Keyboard.current;
            if (keys != null)
            {
                if (keys.leftArrowKey.isPressed) turn.x += step;
                if (keys.rightArrowKey.isPressed) turn.x -= step;
                if (keys.upArrowKey.isPressed) turn.y -= step;
                if (keys.downArrowKey.isPressed) turn.y += step;
                reset = keys.spaceKey.wasPressedThisFrame;
            }
#else
            if (Input.GetMouseButton(1))
                turn = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 4f;
            zoom = Input.mouseScrollDelta.y;
            turn += new Vector2(-Input.GetAxisRaw("Horizontal"), -Input.GetAxisRaw("Vertical")) * step;
            reset = Input.GetKeyDown(KeyCode.Space);
#endif
        }
    }
}
