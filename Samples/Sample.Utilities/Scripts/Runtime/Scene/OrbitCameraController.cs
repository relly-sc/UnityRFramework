using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
using EnhancedTouch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using EnhancedTouchSupport = UnityEngine.InputSystem.EnhancedTouch.EnhancedTouchSupport;
#endif

namespace UnityRFramework.Sample.CameraTools
{
    /// <summary>
    /// 面向查看器和三维演示的轻量环绕相机控制器。
    /// </summary>
    public sealed class OrbitCameraController : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private float distance = 5f;
        [SerializeField] private Vector2 distanceRange = new Vector2(1f, 20f);
        [SerializeField] private Vector2 verticalAngleRange = new Vector2(-80f, 80f);
        [SerializeField] private float rotateSpeed = 0.2f;
        [SerializeField] private float panSpeed = 0.01f;
        [SerializeField] private float zoomSpeed = 0.5f;

        private Vector2 _angles;
        private Vector3 _initialTargetPosition;
        private Vector2 _initialAngles;
        private float _initialDistance;

        public Transform Target { get => target; set => target = value; }
        public float Distance => distance;

        private void Awake()
        {
            distanceRange.x = Mathf.Min(distanceRange.x, distanceRange.y);
            distance = Mathf.Clamp(distance, distanceRange.x, distanceRange.y);
            _angles = new Vector2(transform.eulerAngles.y, NormalizeAngle(transform.eulerAngles.x));
            _initialAngles = _angles;
            _initialDistance = distance;
            _initialTargetPosition = target != null ? target.position : Vector3.zero;
            UpdateTransform();
        }

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        private void OnEnable() => EnhancedTouchSupport.Enable();

        private void OnDisable() => EnhancedTouchSupport.Disable();
#endif

        private void LateUpdate()
        {
            if (target == null)
            {
                return;
            }

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            int touchCount = EnhancedTouch.activeTouches.Count;
#else
            int touchCount = Input.touchCount;
#endif
            if (touchCount > 0) HandleTouch(touchCount);
            else HandleMouse();

            UpdateTransform();
        }

        public void Focus(Transform newTarget, float newDistance = -1f)
        {
            target = newTarget;
            if (newDistance > 0f)
            {
                distance = Mathf.Clamp(newDistance, distanceRange.x, distanceRange.y);
            }

            UpdateTransform();
        }

        public void ResetView()
        {
            if (target != null)
            {
                target.position = _initialTargetPosition;
            }

            _angles = _initialAngles;
            distance = _initialDistance;
            UpdateTransform();
        }

        private void HandleMouse()
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                return;
            }

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            Mouse mouse = Mouse.current;
            if (mouse == null) return;
            bool rotate = mouse.leftButton.isPressed;
            bool pan = mouse.rightButton.isPressed;
            // 鼠标位移以像素计，滚轮原始刻度因平台而异，按传统默认轴的尺度归一。
            Vector2 delta = mouse.delta.ReadValue() * 0.1f;
            float scroll = Mathf.Clamp(mouse.scroll.ReadValue().y, -1f, 1f) * 0.1f;
#else
            bool rotate = Input.GetMouseButton(0);
            bool pan = Input.GetMouseButton(1);
            Vector2 delta = rotate || pan
                ? new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"))
                : Vector2.zero;
            float scroll = Input.GetAxis("Mouse ScrollWheel");
#endif
            if (rotate)
            {
                Rotate(delta * (100f * Time.deltaTime));
            }

            if (pan)
            {
                Pan(delta);
            }

            distance = Mathf.Clamp(distance - scroll * zoomSpeed * 10f,
                distanceRange.x, distanceRange.y);
        }

        private void HandleTouch(int count)
        {
            if (!ReadTouch(0, out Vector2 first, out Vector2 firstDelta)) return;
            if (count == 1)
            {
                Rotate(firstDelta);
                return;
            }

            if (!ReadTouch(1, out Vector2 second, out Vector2 secondDelta)) return;
            float previousDistance = Vector2.Distance(first - firstDelta, second - secondDelta);
            float currentDistance = Vector2.Distance(first, second);
            distance = Mathf.Clamp(distance - (currentDistance - previousDistance) * zoomSpeed * 0.01f,
                distanceRange.x, distanceRange.y);
        }

        private static bool ReadTouch(int index, out Vector2 position, out Vector2 delta)
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            EnhancedTouch touch = EnhancedTouch.activeTouches[index];
            position = touch.screenPosition;
            delta = touch.delta;
            int id = touch.touchId;
            if (!touch.inProgress) return false;
#else
            Touch touch = Input.GetTouch(index);
            position = touch.position;
            delta = touch.deltaPosition;
            int id = touch.fingerId;
            if (touch.phase == TouchPhase.Canceled || touch.phase == TouchPhase.Ended) return false;
#endif
            return EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject(id);
        }

        private void Rotate(Vector2 delta)
        {
            _angles.x += delta.x * rotateSpeed;
            _angles.y = Mathf.Clamp(_angles.y - delta.y * rotateSpeed, verticalAngleRange.x, verticalAngleRange.y);
        }

        private void Pan(Vector2 input)
        {
            target.position += (-transform.right * input.x - transform.up * input.y) * panSpeed;
        }

        private void UpdateTransform()
        {
            if (target == null)
            {
                return;
            }

            Quaternion rotation = Quaternion.Euler(_angles.y, _angles.x, 0f);
            transform.position = target.position + rotation * Vector3.back * distance;
            transform.rotation = rotation;
        }

        private static float NormalizeAngle(float angle)
        {
            angle %= 360f;
            return angle > 180f ? angle - 360f : angle;
        }
    }
}
