using UnityEngine;

namespace TacticalFormation.Core
{
    /// <summary>
    /// Camera controller with screen shake, smooth pan, pinch zoom, and touch drag.
    /// </summary>
    public class CameraController : MonoBehaviour
    {
        public static CameraController Instance { get; private set; }

        [Header("Movement")]
        public float panSpeed = 5f;
        public float smoothSpeed = 8f;

        [Header("Zoom")]
        public float minZoom = 4f;
        public float maxZoom = 15f;
        public float zoomSpeed = 2f;

        [Header("Rotation")]
        public float rotationSpeed = 2f;

        [Header("Shake")]
        public float shakeMagnitude = 0.1f;

        private Camera cam;
        private Vector3 targetPosition;
        private float targetZoom;
        private Quaternion targetRotation;
        private float shakeTimeRemaining;
        private float currentShakeMagnitude;
        private Vector3 shakeOffset;

        // Touch/drag state
        private bool isDragging;
        private Vector3 dragStart;
        private Vector3 dragCamStart;
        private bool isRotating;
        private Vector3 rotateStart;
        private Quaternion rotateCamStart;

        // Focus & Rotation Fields
        private Vector3 targetFocusPoint;
        private Vector3 currentFocusPoint;
        private Vector3 dragFocusStart;
        private float rotatePitchStart;
        private float rotateYawStart;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            cam = GetComponent<Camera>();
            if (cam == null) cam = Camera.main;
        }

        private void Start()
        {
            targetZoom = cam != null ? cam.orthographicSize : 8f;
            targetRotation = Quaternion.Euler(30f, 45f, 0f);
            if (cam != null) cam.orthographic = true;

            // Default focus point
            targetFocusPoint = new Vector3(5.5f, 0f, 4f);
            currentFocusPoint = targetFocusPoint;

            if (GamePhaseManager.Instance != null)
                GamePhaseManager.Instance.OnPhaseChanged += HandlePhaseChanged;
        }

        private void OnDestroy()
        {
            if (GamePhaseManager.Instance != null)
                GamePhaseManager.Instance.OnPhaseChanged -= HandlePhaseChanged;
        }

        private void HandlePhaseChanged(GamePhase phase)
        {
            if (phase == GamePhase.Placement)
            {
                if (GameManager.Instance != null && GameManager.Instance.hexGrid != null)
                {
                    CenterOnBoard(GameManager.Instance.hexGrid.GetBoardCenter());
                }
            }
        }

        private void LateUpdate()
        {
            HandleInput();
            HandleShake();

            // Smoothly interpolate rotation, zoom, and focus point
            currentFocusPoint = Vector3.Lerp(currentFocusPoint, targetFocusPoint, Time.deltaTime * smoothSpeed);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * smoothSpeed);
            if (cam != null)
            {
                cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, targetZoom, Time.deltaTime * smoothSpeed);
            }

            // Calculate actual camera position from current focus, rotation and zoom
            float zoomVal = cam != null ? cam.orthographicSize : targetZoom;
            // Offset the camera downwards relative to its local up vector by 25% of the viewport height (0.25 * zoomVal)
            // to center the board in the upper 75% of the screen.
            transform.position = currentFocusPoint - transform.rotation * Vector3.forward * 15f - transform.rotation * Vector3.up * (0.25f * zoomVal) + shakeOffset;
        }

        private void HandleInput()
        {
            // Mouse scroll zoom
            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 0.01f)
            {
                targetZoom -= scroll * zoomSpeed * 10f;
                targetZoom = Mathf.Clamp(targetZoom, minZoom, maxZoom);
            }

            // Touch pinch zoom and twist rotate
            if (Input.touchCount == 2)
            {
                Touch t0 = Input.GetTouch(0);
                Touch t1 = Input.GetTouch(1);

                // Zoom
                float prevDist = (t0.position - t0.deltaPosition - (t1.position - t1.deltaPosition)).magnitude;
                float curDist = (t0.position - t1.position).magnitude;
                float delta = curDist - prevDist;
                targetZoom -= delta * 0.01f * zoomSpeed;
                targetZoom = Mathf.Clamp(targetZoom, minZoom, maxZoom);

                // Rotate
                Vector2 prevDir = (t1.position - t1.deltaPosition) - (t0.position - t0.deltaPosition);
                Vector2 curDir = t1.position - t0.position;
                float angle = Vector2.SignedAngle(prevDir, curDir);
                
                Vector3 euler = targetRotation.eulerAngles;
                float newYaw = euler.y + angle * rotationSpeed * 0.5f;
                targetRotation = Quaternion.Euler(euler.x, newYaw, 0f);

                isDragging = false;
                isRotating = false;
                return;
            }

            // Mouse/touch drag pan (Middle Mouse)
            if (Input.GetMouseButtonDown(2))
            {
                isDragging = true;
                dragStart = Input.mousePosition;
                dragFocusStart = targetFocusPoint;
            }

            if (Input.GetMouseButton(2) && isDragging)
            {
                Vector3 delta = Input.mousePosition - dragStart;
                float scale = cam != null ? cam.orthographicSize * 2f / Screen.height : 0.01f;
                Vector3 right = transform.right;
                Vector3 up = transform.up;
                
                targetFocusPoint = dragFocusStart - (right * delta.x * scale) - (up * delta.y * scale);
            }

            if (Input.GetMouseButtonUp(2))
            {
                isDragging = false;
            }

            // Mouse Left Drag Rotate
            if (Input.GetMouseButtonDown(0) && !IsOverUI())
            {
                isRotating = true;
                rotateStart = Input.mousePosition;
                Vector3 euler = targetRotation.eulerAngles;
                rotatePitchStart = euler.x;
                rotateYawStart = euler.y;
            }

            if (Input.GetMouseButton(0) && isRotating)
            {
                Vector3 delta = Input.mousePosition - rotateStart;
                float newYaw = rotateYawStart + delta.x * rotationSpeed * 0.1f;
                float newPitch = rotatePitchStart - delta.y * rotationSpeed * 0.1f;
                newPitch = Mathf.Clamp(newPitch, 15f, 85f);
                targetRotation = Quaternion.Euler(newPitch, newYaw, 0f);
            }

            if (Input.GetMouseButtonUp(0))
            {
                isRotating = false;
            }
        }

        private bool IsOverUI()
        {
            return UnityEngine.EventSystems.EventSystem.current != null &&
                   UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
        }

        private void HandleShake()
        {
            if (shakeTimeRemaining > 0)
            {
                shakeTimeRemaining -= Time.deltaTime;
                float t = shakeTimeRemaining > 0 ? 1f : 0f;
                shakeOffset = new Vector3(
                    Random.Range(-1f, 1f) * currentShakeMagnitude * t,
                    0,
                    Random.Range(-1f, 1f) * currentShakeMagnitude * t
                );
            }
            else
            {
                shakeOffset = Vector3.zero;
            }
        }

        /// <summary>Shake the camera (for attacks).</summary>
        public void Shake(float magnitude = -1f, float duration = 0.2f)
        {
            currentShakeMagnitude = magnitude > 0 ? magnitude : shakeMagnitude;
            shakeTimeRemaining = duration;
        }

        /// <summary>Smoothly pan camera to focus on a world position.</summary>
        public void FocusOn(Vector3 worldPos)
        {
            targetFocusPoint = worldPos;
        }

        /// <summary>Center camera on the board.</summary>
        public void CenterOnBoard(Vector3 boardCenter)
        {
            targetFocusPoint = boardCenter;
            targetRotation = Quaternion.Euler(30f, 45f, 0f);
            targetZoom = 5.0f;
            currentFocusPoint = boardCenter;

            // Instantly snap to the target position and rotation
            transform.rotation = targetRotation;
            transform.position = targetFocusPoint - targetRotation * Vector3.forward * 15f - targetRotation * Vector3.up * (0.25f * targetZoom);
            targetPosition = transform.position;
        }

        /// <summary>Rotate the board view by specified degrees around the Y axis (used by HUD buttons).</summary>
        public void RotateBoard(float degrees)
        {
            Vector3 euler = targetRotation.eulerAngles;
            targetRotation = Quaternion.Euler(euler.x, euler.y + degrees, 0f);
        }

        /// <summary>Adjust zoom by a delta amount (positive = zoom out, negative = zoom in).</summary>
        public void AdjustZoom(float delta)
        {
            targetZoom = Mathf.Clamp(targetZoom + delta, minZoom, maxZoom);
        }
    }
}
