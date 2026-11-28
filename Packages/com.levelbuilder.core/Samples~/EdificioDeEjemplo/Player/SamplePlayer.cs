using UnityEngine;
#if LEVELBUILDER_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace LevelBuilder.Samples
{
    /// <summary>
    /// Minimal first-person player for the sample: WASD to walk, mouse to look, Space to jump, Esc frees the
    /// cursor and a click locks it again. Doors open by proximity or with E (handled by the doors, which look for the "Player" tag).
    /// Works with the legacy Input Manager and/or the new Input System.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class SamplePlayer : MonoBehaviour
    {
        public Transform cameraPivot;
        public float speed = 4f;
        public float lookSensitivity = 2f;
        public float jumpHeight = 1f;
        public float gravity = -9.81f;

        CharacterController cc;
        float pitch, vertical;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            if (cameraPivot == null && Camera.main != null) cameraPivot = Camera.main.transform;
        }

        void OnEnable() { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        void OnDisable() { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }

        void Update()
        {
            ReadInput(out var move, out var look, out bool jump, out bool release, out bool click);
            if (release) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            else if (click && Cursor.lockState != CursorLockMode.Locked) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            if (Cursor.lockState != CursorLockMode.Locked) look = Vector2.zero;

            transform.Rotate(0f, look.x * lookSensitivity, 0f);
            pitch = Mathf.Clamp(pitch - look.y * lookSensitivity, -85f, 85f);
            if (cameraPivot != null) cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);

            if (cc.isGrounded && vertical < 0f) vertical = -1f;
            if (cc.isGrounded && jump) vertical = Mathf.Sqrt(-2f * gravity * jumpHeight);
            vertical += gravity * Time.deltaTime;

            var dir = transform.right * move.x + transform.forward * move.y;
            if (dir.sqrMagnitude > 1f) dir.Normalize();
            cc.Move((dir * speed + Vector3.up * vertical) * Time.deltaTime);
        }

        static void ReadInput(out Vector2 move, out Vector2 look, out bool jump, out bool release, out bool click)
        {
            move = Vector2.zero; look = Vector2.zero; jump = false; release = false; click = false;
            bool newLook = false;
#if LEVELBUILDER_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                move.x += (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
                move.y += (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
                jump |= kb.spaceKey.wasPressedThisFrame;
                release |= kb.escapeKey.wasPressedThisFrame;
            }
            var mouse = Mouse.current;
            if (mouse != null)
            {
                look += mouse.delta.ReadValue() * 0.05f;
                click |= mouse.leftButton.wasPressedThisFrame;
                newLook = true;
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            move += new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            if (!newLook) look += new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")); // no double count
            click |= Input.GetMouseButtonDown(0);
            jump |= Input.GetKeyDown(KeyCode.Space);
            release |= Input.GetKeyDown(KeyCode.Escape);
#endif
            move = Vector2.ClampMagnitude(move, 1f);
        }
    }
}
