using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace VRFacility
{
    // Mac testing only: WASD to walk, arrow keys (or right mouse) to look. Does nothing on the Quest.
    public class DesktopPreview : MonoBehaviour
    {
#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
        float yaw, pitch, fall;
        bool placed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoStart()
        {
            if (Game.I != null) Game.I.gameObject.AddComponent<DesktopPreview>();
        }

        void Update()
        {
            var p = Game.I.player;
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            // A tracked headset takes over.
            if (keys == null || p.frozen || p.head.localPosition.sqrMagnitude >= 0.01f) return;

            var body = p.GetComponent<CharacterController>();
            body.center = Vector3.down * 0.2f;
            if (!placed)
            {
                p.Teleport(Facility.Centre(0) + Vector3.up * 1.2f);
                placed = true;
                return;
            }

            if (mouse != null && mouse.rightButton.isPressed)
            {
                Vector2 look = mouse.delta.ReadValue() * 0.15f;
                yaw += look.x;
                pitch = Mathf.Clamp(pitch - look.y, -80f, 80f);
            }
            float turn = 90f * Time.deltaTime;
            if (keys.leftArrowKey.isPressed) yaw -= turn;
            if (keys.rightArrowKey.isPressed) yaw += turn;
            if (keys.upArrowKey.isPressed) pitch -= turn;
            if (keys.downArrowKey.isPressed) pitch += turn;
            pitch = Mathf.Clamp(pitch, -80f, 80f);
            p.head.localRotation = Quaternion.Euler(pitch, yaw, 0);

            Vector3 move = Vector3.zero;
            if (keys.wKey.isPressed) move.z += 1;
            if (keys.sKey.isPressed) move.z -= 1;
            if (keys.aKey.isPressed) move.x -= 1;
            if (keys.dKey.isPressed) move.x += 1;
            move = Quaternion.Euler(0, yaw, 0) * move.normalized * 3f * p.boost;

            fall = body.isGrounded ? -1f : fall - 9.8f * Time.deltaTime;
            if (p.fly) fall = (keys.eKey.isPressed ? 3f : 0f) - (keys.qKey.isPressed ? 3f : 0f);
            body.Move((move + Vector3.up * fall) * Time.deltaTime);

            p.left.visual.position = p.head.TransformPoint(new Vector3(-0.3f, -0.3f, 0.5f) * p.reach);
            p.right.visual.position = p.head.TransformPoint(new Vector3(0.3f, -0.3f, 0.5f) * p.reach);
        }
#endif
    }
}
