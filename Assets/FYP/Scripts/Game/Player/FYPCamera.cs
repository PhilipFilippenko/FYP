using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FYP
{
    public class FYPCamera : MonoBehaviour
    {
        public FYPPlayerController player;

        [NonSerialized] public float distance = 4.5f;
        [NonSerialized] public float height = 1.0f;
        const float mouseSensitivity = 0.15f;
        const float minPitch = -20f;
        const float maxPitch = 70f;

        const float lockedPitch = 4f;
        const float lockTurnSpeed = 5f;
        const float lockDistance = 6f;
        const float lockPlayerScreenHeight = 0.22f;
        const float lockSideOffset = 0.7f;
        float arenaRadius = 29.3f;

        const float shakeStrength = 0.4f;
        const float shakeTime = 0.3f;
        readonly Color flashColor = new Color(0.8f, 0f, 0f, 0.45f);
        const float flashTime = 0.5f;

        float yaw;
        float pitch = 10f;
        float currentDistance;
        float shakeTimer;
        float flashTimer;

        void Start()
        {
            yaw = player.transform.eulerAngles.y;
            currentDistance = distance;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            player.health.onDamaged += OnPlayerDamaged;
        }

        void OnPlayerDamaged(float amount)
        {
            shakeTimer = shakeTime;
            flashTimer = flashTime;
        }

        void OnGUI()
        {
            if (flashTimer <= 0)
                return;

            Color color = flashColor;
            color.a = flashColor.a * (flashTimer / flashTime);
            GUI.color = color;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void LateUpdate()
        {
            if (Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                bool wasLocked = Cursor.lockState == CursorLockMode.Locked;
                Cursor.lockState = wasLocked ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = wasLocked;
            }

            Vector3 pivot = player.transform.position + Vector3.up * height;

            if (player.isLockedOn)
            {
                Vector3 toBoss = player.lockTarget.position - player.transform.position;
                float bossYaw = Mathf.Atan2(toBoss.x, toBoss.z) * Mathf.Rad2Deg;
                yaw = Mathf.LerpAngle(yaw, bossYaw, lockTurnSpeed * Time.deltaTime);
                pitch = Mathf.Lerp(pitch, lockedPitch, lockTurnSpeed * Time.deltaTime);
            }
            else if (Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 mouse = Mouse.current.delta.ReadValue();
                yaw += mouse.x * mouseSensitivity;
                pitch -= mouse.y * mouseSensitivity;
                pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            }

            currentDistance = Mathf.Lerp(currentDistance, player.isLockedOn ? lockDistance : distance, lockTurnSpeed * Time.deltaTime);
            Vector3 back = -(Quaternion.Euler(pitch, yaw, 0) * Vector3.forward);
            transform.position = pivot + back * ClearDistance(pivot, back, currentDistance);

            if (player.isLockedOn)
            {
                transform.position += Quaternion.Euler(0, yaw, 0) * Vector3.right * lockSideOffset;
                Vector3 aim = Vector3.Lerp(pivot, player.lockTarget.position, 0.35f) - transform.position;
                aim.y = 0;
                Vector3 toPlayer = player.transform.position - transform.position;
                float down = Mathf.Atan2(-toPlayer.y, new Vector2(toPlayer.x, toPlayer.z).magnitude) * Mathf.Rad2Deg;
                float raise = (0.5f - lockPlayerScreenHeight) * GetComponent<Camera>().fieldOfView;
                transform.rotation = Quaternion.LookRotation(aim) * Quaternion.Euler(down - raise, 0, 0);
            }
            else
            {
                transform.LookAt(pivot);
            }

            if (flashTimer > 0)
                flashTimer -= Time.deltaTime;

            if (shakeTimer > 0)
            {
                shakeTimer -= Time.deltaTime;
                transform.position += UnityEngine.Random.insideUnitSphere * shakeStrength * (shakeTimer / shakeTime);
            }
        }

        float ClearDistance(Vector3 pivot, Vector3 direction, float wanted)
        {
            float clear = wanted;
            foreach (RaycastHit hit in Physics.SphereCastAll(pivot, 0.3f, direction, wanted, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<Health>() != null || hit.distance <= 0)
                    continue;
                clear = Mathf.Min(clear, hit.distance - 0.1f);
            }
            Vector2 start = new Vector2(pivot.x - player.arenaCenter.x, pivot.z - player.arenaCenter.z);
            Vector2 flat = new Vector2(direction.x, direction.z);
            float a = Vector2.Dot(flat, flat);
            if (a > 0.0001f)
            {
                float b = 2 * Vector2.Dot(start, flat);
                float c = Vector2.Dot(start, start) - arenaRadius * arenaRadius;
                float disc = b * b - 4 * a * c;
                if (disc >= 0)
                    clear = Mathf.Min(clear, (-b + Mathf.Sqrt(disc)) / (2 * a));
            }
            return Mathf.Max(clear, 0.8f);
        }
    }
}
