using UnityEngine;
using UnityEngine.InputSystem;

namespace WonderGlobes
{
    internal sealed class WorkshopMenuGlobe : MonoBehaviour
    {
        [SerializeField] private Camera viewCamera;
        [SerializeField] private Transform globePivot;

        private int width;
        private int height;
        private float scale;
        private float yaw;
        private float pitch;
        private bool dragging;
        private Collider[] hitAreas;
        private Vector2 previousPointer;

        private void Awake()
        {
            hitAreas = GetComponents<Collider>();
            var angles = globePivot.localEulerAngles;
            yaw = angles.y;
            pitch = Mathf.DeltaAngle(0f, angles.x);
        }

        internal void Fit(float uiScale)
        {
            if (width == Screen.width && height == Screen.height && scale == uiScale) return;
            width = Screen.width;
            height = Screen.height;
            scale = uiScale;
            viewCamera.orthographicSize = 1.5f * height / (360f * scale);
            transform.position = viewCamera.ScreenToWorldPoint(new Vector3(
                width * .5f + 126f * scale, height * .5f + 5f * scale, 4f));
            Physics.SyncTransforms();
        }

        private void Update()
        {
            var mouse = Mouse.current;
            if (mouse == null)
            {
                dragging = false;
                return;
            }

            ProcessPointer(mouse.position.ReadValue(), mouse.leftButton.wasPressedThisFrame, mouse.leftButton.isPressed);
        }

        internal void ProcessPointer(Vector2 position, bool began, bool down)
        {
            if (!down)
            {
                dragging = false;
                return;
            }

            if (began)
            {
                var ray = viewCamera.ScreenPointToRay(position);
                dragging = false;
                previousPointer = position;
                foreach (var hitArea in hitAreas)
                {
                    if (!hitArea.Raycast(ray, out _, viewCamera.farClipPlane)) continue;
                    dragging = true;
                    break;
                }
                return;
            }

            if (!dragging) return;
            var delta = (position - previousPointer) * (.72f / scale);
            previousPointer = position;
            yaw = Mathf.Repeat(yaw - delta.x, 360f);
            pitch = Mathf.Clamp(pitch + delta.y, -22f, 22f);
            globePivot.localRotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) dragging = false;
        }

        private void OnDisable() => dragging = false;
    }
}
