using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FactoryTycoon.Camera
{
    /// <summary>
    /// 360-degree rotatable, zoomable isometric-angled RTS camera controller using the New Input System.
    /// Attach to a CameraRig pivot positioned at the ground center; assign the Main Camera as child.
    /// Controls: WASD / Arrows or Middle Mouse Drag = Pan, Right Mouse Drag or Q/E = 360° Orbit, Scroll = Zoom.
    /// </summary>
    public sealed class IsometricCameraController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform _cameraTransform;

        [Header("Pan")]
        [SerializeField, Min(1f)] private float _panSpeed = 28f;
        [SerializeField, Min(0.01f)] private float _dragPanSensitivity = 0.048f;
        [SerializeField] private Vector2 _boundsMin = new Vector2(-220f, -185f);
        [SerializeField] private Vector2 _boundsMax = new Vector2(270f, 225f);

        [Header("360° Orbit")]
        [SerializeField, Min(10f)] private float _keyOrbitSpeed = 95f;
        [SerializeField, Min(0.05f)] private float _mouseOrbitSensitivity = 0.28f;
        [SerializeField] private float _initialYaw = -45f;

        [Header("Zoom")]
        [SerializeField, Min(4f)] private float _minDistance = 12f;
        [SerializeField, Min(10f)] private float _maxDistance = 210f;
        [SerializeField] private float _initialDistance = 42f;
        [SerializeField, Min(0.5f)] private float _zoomStep = 5f;
        [SerializeField, Range(25f, 75f)] private float _minPitch = 36f;
        [SerializeField, Range(25f, 75f)] private float _maxPitch = 64f;

        [Header("Smoothing")]
        [SerializeField, Min(1f)] private float _smoothSharpness = 12f;

        private Vector3 _targetPosition;
        private float _targetYaw;
        private float _targetDistance;

        private float _currentYaw;
        private float _currentDistance;
        private Func<bool> _isKeyboardBlocked;
        private Func<bool> _isPointerBlocked;

        public void SetInputBlockChecks(Func<bool> isKeyboardBlocked, Func<bool> isPointerBlocked)
        {
            _isKeyboardBlocked = isKeyboardBlocked;
            _isPointerBlocked = isPointerBlocked;
        }

        private bool IsKeyboardInputBlocked() => _isKeyboardBlocked != null && _isKeyboardBlocked();
        private bool IsPointerInputBlocked() => _isPointerBlocked != null && _isPointerBlocked();

        private void Awake()
        {
            if (_cameraTransform == null && UnityEngine.Camera.main != null)
            {
                _cameraTransform = UnityEngine.Camera.main.transform;
            }

            _targetPosition = ClampToBounds(transform.position);
            transform.position = _targetPosition;

            _targetYaw = _initialYaw;
            _currentYaw = _initialYaw;

            _targetDistance = Mathf.Clamp(_initialDistance, _minDistance, _maxDistance);
            _currentDistance = _targetDistance;

            ApplyCameraTransform();
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            ReadPanInput(dt);
            ReadOrbitInput(dt);
            ReadZoomInput();
            SmoothAndApply(dt);
        }

        private void ReadPanInput(float dt)
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;

            Vector2 moveInput = Vector2.zero;
            if (keyboard != null && !IsKeyboardInputBlocked())
            {
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) moveInput.y += 1f;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) moveInput.y -= 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) moveInput.x += 1f;
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) moveInput.x -= 1f;
            }

            Quaternion yawRotation = Quaternion.Euler(0f, _currentYaw, 0f);
            Vector3 forward = yawRotation * Vector3.forward;
            Vector3 right = yawRotation * Vector3.right;

            if (moveInput.sqrMagnitude > 0.001f)
            {
                moveInput.Normalize();
                float zoomScale = Mathf.Lerp(0.65f, 2.65f, Mathf.InverseLerp(_minDistance, _maxDistance, _currentDistance));
                _targetPosition += (right * moveInput.x + forward * moveInput.y) * (_panSpeed * zoomScale * dt);
            }

            if (mouse != null && mouse.middleButton.isPressed && !IsPointerInputBlocked())
            {
                Vector2 delta = mouse.delta.ReadValue();
                float zoomScale = Mathf.Lerp(0.55f, 2.85f, Mathf.InverseLerp(_minDistance, _maxDistance, _currentDistance));
                _targetPosition -= (right * delta.x + forward * delta.y) * (_dragPanSensitivity * zoomScale);
            }

            _targetPosition = ClampToBounds(_targetPosition);
        }

        private void ReadOrbitInput(float dt)
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;

            if (keyboard != null && !IsKeyboardInputBlocked())
            {
                if (keyboard.qKey.isPressed) _targetYaw -= _keyOrbitSpeed * dt;
                if (keyboard.eKey.isPressed) _targetYaw += _keyOrbitSpeed * dt;
            }

            if (mouse != null && mouse.rightButton.isPressed && !IsPointerInputBlocked())
            {
                float deltaX = mouse.delta.ReadValue().x;
                _targetYaw += deltaX * _mouseOrbitSensitivity;
            }
        }

        private void ReadZoomInput()
        {
            var mouse = Mouse.current;
            if (mouse == null || IsPointerInputBlocked())
            {
                return;
            }

            float scrollY = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scrollY) > 0.01f)
            {
                float direction = Mathf.Sign(scrollY);
                float dynamicStep = Mathf.Max(_zoomStep, _targetDistance * 0.14f);
                _targetDistance = Mathf.Clamp(_targetDistance - direction * dynamicStep, _minDistance, _maxDistance);
            }
        }

        private void SmoothAndApply(float dt)
        {
            float t = 1f - Mathf.Exp(-_smoothSharpness * dt);
            transform.position = Vector3.Lerp(transform.position, _targetPosition, t);
            _currentYaw = Mathf.Lerp(_currentYaw, _targetYaw, t);
            _currentDistance = Mathf.Lerp(_currentDistance, _targetDistance, t);

            ApplyCameraTransform();
        }

        private void ApplyCameraTransform()
        {
            if (_cameraTransform == null)
            {
                return;
            }

            float zoomT = Mathf.InverseLerp(_minDistance, _maxDistance, _currentDistance);
            float pitch = Mathf.Lerp(_minPitch, _maxPitch, zoomT);

            Quaternion rot = Quaternion.Euler(pitch, _currentYaw, 0f);
            Vector3 offset = rot * new Vector3(0f, 0f, -_currentDistance);

            _cameraTransform.position = transform.position + offset;
            _cameraTransform.rotation = rot;
        }

        private Vector3 ClampToBounds(Vector3 pos)
        {
            pos.x = Mathf.Clamp(pos.x, _boundsMin.x, _boundsMax.x);
            pos.y = 0f;
            pos.z = Mathf.Clamp(pos.z, _boundsMin.y, _boundsMax.y);
            return pos;
        }

        public void SetCameraTransform(Transform camTransform)
        {
            _cameraTransform = camTransform;
            ApplyCameraTransform();
        }

        public void ExpandBoundsToInclude(Vector3 worldPos, float padding = 18f)
        {
            _boundsMin.x = Mathf.Min(_boundsMin.x, worldPos.x - padding);
            _boundsMin.y = Mathf.Min(_boundsMin.y, worldPos.z - padding);
            _boundsMax.x = Mathf.Max(_boundsMax.x, worldPos.x + padding);
            _boundsMax.y = Mathf.Max(_boundsMax.y, worldPos.z + padding);
        }

        public void FocusWorldPosition(Vector3 worldPos)
        {
            ExpandBoundsToInclude(worldPos);
            _targetPosition = ClampToBounds(new Vector3(worldPos.x, 0f, worldPos.z));
        }
    }
}
