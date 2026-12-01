using UnityEngine;
using UnityEngine.EventSystems;
using Yunjian.Core;

namespace Yunjian.CameraControl
{
    /// <summary>
    /// Cross-platform orthographic camera controller:
    ///   - PC / WebGL Desktop: WASD/Arrows pan, Right or Middle mouse drag pan, Mouse wheel zoom
    ///   - Android / iOS / WeChat MiniGame: 1-finger drag pan, 2-finger pinch zoom
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class IsometricCameraController : MonoBehaviour
    {
        public float keyPanSpeed = 14f;
        public float zoomSpeed = 2.5f;
        public float minOrthoSize = 3.5f;
        public float maxOrthoSize = 22f;

        private Camera _cam;
        private Vector3 _dragOriginWorld;
        private bool _draggingMouse;
        private bool _draggingTouch;
        private float _prevPinchDist;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            _cam.orthographic = true;
            _cam.orthographicSize = 9.5f;
            _cam.backgroundColor = new Color(0.79f, 0.87f, 0.85f, 1f); // 青玉天青底色
        }

        public void FocusOnGrid(int gridWidth, int gridHeight)
        {
            Vector3 center = IsometricGrid.GridToWorld(gridWidth * 0.5f, gridHeight * 0.5f, 0);
            transform.position = new Vector3(center.x, center.y, -10f);
        }

        private void Update()
        {
            if (_cam == null) return;
            HandleKeyboardPan();
            HandleMouseControls();
            HandleTouchControls();
        }

        private void HandleKeyboardPan()
        {
            // Skip WASD when typing inside an InputField
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null &&
                EventSystem.current.currentSelectedGameObject.GetComponent<UnityEngine.UI.InputField>() != null)
                return;

            float h = Input.GetAxisRaw("Horizontal");
            float v = Input.GetAxisRaw("Vertical");
            if (Mathf.Abs(h) > 0.12f || Mathf.Abs(v) > 0.12f)
            {
                float scale = _cam.orthographicSize / 9.5f;
                transform.position += new Vector3(h, v, 0f) * (keyPanSpeed * scale * Time.deltaTime);
            }

            // 键盘 Q/E 与手柄 LB/RB（Steam Deck / Switch / PS5 / Xbox）平滑缩放镜头
            float zoomDelta = 0f;
            if (Input.GetKey(KeyCode.Q) || Input.GetKey(KeyCode.JoystickButton4)) zoomDelta += 1f;
            if (Input.GetKey(KeyCode.E) || Input.GetKey(KeyCode.JoystickButton5)) zoomDelta -= 1f;
            if (Mathf.Abs(zoomDelta) > 0.01f)
            {
                _cam.orthographicSize = Mathf.Clamp(_cam.orthographicSize + zoomDelta * zoomSpeed * 2.2f * Time.deltaTime, minOrthoSize, maxOrthoSize);
            }
        }

        private void HandleMouseControls()
        {
            if (Input.touchCount > 0) return;

            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (!overUi)
            {
                float scroll = Input.mouseScrollDelta.y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    _cam.orthographicSize = Mathf.Clamp(_cam.orthographicSize - scroll * zoomSpeed, minOrthoSize, maxOrthoSize);
                }
            }

            if (Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))
            {
                if (!overUi)
                {
                    _dragOriginWorld = _cam.ScreenToWorldPoint(Input.mousePosition);
                    _draggingMouse = true;
                }
            }
            else if (Input.GetMouseButtonUp(1) || Input.GetMouseButtonUp(2))
            {
                _draggingMouse = false;
            }

            if (_draggingMouse)
            {
                Vector3 currentWorld = _cam.ScreenToWorldPoint(Input.mousePosition);
                Vector3 diff = _dragOriginWorld - currentWorld;
                diff.z = 0f;
                transform.position += diff;
            }
        }

        private void HandleTouchControls()
        {
            if (Input.touchCount == 2)
            {
                _draggingTouch = false;
                Touch t0 = Input.GetTouch(0);
                Touch t1 = Input.GetTouch(1);
                float curDist = Vector2.Distance(t0.position, t1.position);
                if (t0.phase == TouchPhase.Began || t1.phase == TouchPhase.Began)
                {
                    _prevPinchDist = curDist;
                }
                else if (_prevPinchDist > 1f)
                {
                    float delta = (curDist - _prevPinchDist) * 0.015f;
                    _cam.orthographicSize = Mathf.Clamp(_cam.orthographicSize - delta, minOrthoSize, maxOrthoSize);
                    _prevPinchDist = curDist;
                }
            }
            else if (Input.touchCount == 1)
            {
                Touch t = Input.GetTouch(0);
                bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(t.fingerId);
                if (t.phase == TouchPhase.Began && !overUi)
                {
                    _dragOriginWorld = _cam.ScreenToWorldPoint(t.position);
                    _draggingTouch = true;
                }
                else if (t.phase == TouchPhase.Moved && _draggingTouch && t.deltaPosition.magnitude > 3f)
                {
                    Vector3 cur = _cam.ScreenToWorldPoint(t.position);
                    Vector3 diff = _dragOriginWorld - cur;
                    diff.z = 0f;
                    transform.position += diff;
                }
                else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                {
                    _draggingTouch = false;
                }
            }
            else
            {
                _draggingTouch = false;
            }
        }
    }
}
