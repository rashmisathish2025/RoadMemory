using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RoadMemory.CameraTools
{
    public enum CampusCameraMode
    {
        Aerial = 1,
        GroundWalk = 2,
        VehicleFollow = 3
    }

    /// <summary>
    /// Multi-mode campus exploration camera:
    /// [1] Aerial Inspection (default), [2] Ground-Level Walk (with collision), [3] Third-Person Vehicle Follow.
    /// </summary>
    public class CampusCameraController : MonoBehaviour
    {
        public CampusCameraMode activeMode = CampusCameraMode.Aerial;

        [Header("Aerial Settings")]
        public float aerialSpeed = 140f;
        public float boostMultiplier = 3.0f;
        public float lookSensitivity = 0.22f;
        public float zoomSpeed = 45f;
        public Vector3 defaultAerialPosition = new Vector3(280f, 680f, -860f);
        public Vector3 defaultAerialEuler = new Vector3(36.5f, 5f, 0f);

        [Header("Ground Walk Settings")]
        public float walkSpeed = 10f;
        public float eyeHeight = 1.75f;
        public Vector3 defaultGroundPosition = new Vector3(0f, 1.75f, -50f);

        [Header("Vehicle Follow Settings")]
        public Transform vehicleFollowTarget;
        public Vector3 vehicleOffset = new Vector3(0f, 4.5f, -9.5f);
        public float followSmoothness = 6f;

        private float _yaw;
        private float _pitch;
        private CharacterController _charController;
        private float _verticalVelocity;

        private void Awake()
        {
            _charController = GetComponent<CharacterController>();
            if (_charController == null)
            {
                _charController = gameObject.AddComponent<CharacterController>();
            }
            _charController.height = 1.8f;
            _charController.radius = 0.4f;
            _charController.center = new Vector3(0f, -0.7f, 0f);
            _charController.enabled = false;
        }

        private void Start()
        {
            SetMode(activeMode);
        }

        public void ResetToOverview()
        {
            activeMode = CampusCameraMode.Aerial;
            _charController.enabled = false;
            transform.position = defaultAerialPosition;
            transform.eulerAngles = defaultAerialEuler;
            _yaw = defaultAerialEuler.y;
            _pitch = defaultAerialEuler.x;
        }

        public void SetMode(CampusCameraMode mode)
        {
            activeMode = mode;
            if (mode == CampusCameraMode.Aerial)
            {
                _charController.enabled = false;
                Vector3 angles = transform.eulerAngles;
                _yaw = angles.y;
                _pitch = angles.x;
            }
            else if (mode == CampusCameraMode.GroundWalk)
            {
                _charController.enabled = false;
                Vector3 groundPos = transform.position.y > 25f
                    ? defaultGroundPosition
                    : new Vector3(transform.position.x, eyeHeight, transform.position.z);
                transform.position = groundPos;
                _pitch = 5f;
                transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
                _verticalVelocity = 0f;
                _charController.enabled = true;
            }
            else if (mode == CampusCameraMode.VehicleFollow)
            {
                _charController.enabled = false;
            }
        }

        private void Update()
        {
            ReadInputs(out Vector3 move, out bool boost, out bool reset, out bool jump, out Vector2 lookDelta, out bool looking, out float scroll, out int modeSwitch);

            if (modeSwitch == 1) SetMode(CampusCameraMode.Aerial);
            else if (modeSwitch == 2) SetMode(CampusCameraMode.GroundWalk);
            else if (modeSwitch == 3) SetMode(CampusCameraMode.VehicleFollow);

            if (reset)
            {
                ResetToOverview();
                return;
            }

            if (activeMode == CampusCameraMode.Aerial)
            {
                UpdateAerial(move, boost, lookDelta, looking, scroll);
            }
            else if (activeMode == CampusCameraMode.GroundWalk)
            {
                UpdateGroundWalk(move, boost, jump, lookDelta, looking);
            }
            else if (activeMode == CampusCameraMode.VehicleFollow)
            {
                UpdateVehicleFollow(lookDelta, looking, scroll);
            }
        }

        private void UpdateAerial(Vector3 move, bool boost, Vector2 lookDelta, bool looking, float scroll)
        {
            if (looking)
            {
                _yaw += lookDelta.x * lookSensitivity;
                _pitch = Mathf.Clamp(_pitch - lookDelta.y * lookSensitivity, 5f, 89f);
                transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            }
            float speed = aerialSpeed * (boost ? boostMultiplier : 1f);
            float dt = Time.unscaledDeltaTime;

            Vector3 flatFwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 flatRight = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
            Vector3 worldMove = flatFwd * move.z + flatRight * move.x + Vector3.up * move.y;
            if (worldMove.sqrMagnitude > 0f)
            {
                transform.position += worldMove.normalized * speed * dt;
            }
            if (Mathf.Abs(scroll) > 0.001f)
            {
                transform.Translate(Vector3.forward * scroll * zoomSpeed, Space.Self);
            }
        }

        private void UpdateGroundWalk(Vector3 move, bool boost, bool jump, Vector2 lookDelta, bool looking)
        {
            if (looking)
            {
                _yaw += lookDelta.x * lookSensitivity;
                _pitch = Mathf.Clamp(_pitch - lookDelta.y * lookSensitivity, -65f, 75f);
                transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            }

            Vector3 flatFwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 flatRight = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
            Vector3 horizontal = (flatFwd * move.z + flatRight * move.x);
            if (horizontal.sqrMagnitude > 1f) horizontal.Normalize();

            float speed = walkSpeed * (boost ? 2.2f : 1f);
            if (_charController.isGrounded)
            {
                _verticalVelocity = jump ? 5.5f : -1f;
            }
            else
            {
                _verticalVelocity += -14f * Time.deltaTime;
            }

            Vector3 motion = horizontal * speed + Vector3.up * _verticalVelocity;
            _charController.Move(motion * Time.deltaTime);
        }

        private void UpdateVehicleFollow(Vector2 lookDelta, bool looking, float scroll)
        {
            if (vehicleFollowTarget == null) return;
            if (looking)
            {
                _yaw += lookDelta.x * lookSensitivity;
            }
            if (Mathf.Abs(scroll) > 0.001f)
            {
                vehicleOffset.z = Mathf.Clamp(vehicleOffset.z + scroll * 1.5f, -25f, -4f);
            }
            Quaternion rot = Quaternion.Euler(0f, _yaw, 0f) * vehicleFollowTarget.rotation;
            Vector3 desiredPos = vehicleFollowTarget.position + rot * vehicleOffset;
            transform.position = Vector3.Lerp(transform.position, desiredPos, Time.deltaTime * followSmoothness);
            transform.LookAt(vehicleFollowTarget.position + Vector3.up * 1.5f);
        }

        private static void ReadInputs(
            out Vector3 move,
            out bool boost,
            out bool reset,
            out bool jump,
            out Vector2 lookDelta,
            out bool looking,
            out float scroll,
            out int modeSwitch
        )
        {
            move = Vector3.zero;
            boost = false;
            reset = false;
            jump = false;
            lookDelta = Vector2.zero;
            looking = false;
            scroll = 0f;
            modeSwitch = 0;

#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move += Vector3.forward;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move += Vector3.back;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move += Vector3.left;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move += Vector3.right;
                if (kb.eKey.isPressed) move += Vector3.up;
                if (kb.qKey.isPressed) move += Vector3.down;
                boost = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                reset = kb.rKey.wasPressedThisFrame;
                jump = kb.spaceKey.wasPressedThisFrame;
                if (kb.digit1Key.wasPressedThisFrame) modeSwitch = 1;
                else if (kb.digit2Key.wasPressedThisFrame) modeSwitch = 2;
                else if (kb.digit3Key.wasPressedThisFrame) modeSwitch = 3;
            }
            if (mouse != null)
            {
                looking = mouse.rightButton.isPressed || mouse.middleButton.isPressed;
                if (looking) lookDelta = mouse.delta.ReadValue();
                scroll = mouse.scroll.ReadValue().y * 0.01f;
            }
#else
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) move += Vector3.forward;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) move += Vector3.back;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) move += Vector3.left;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) move += Vector3.right;
            if (Input.GetKey(KeyCode.E)) move += Vector3.up;
            if (Input.GetKey(KeyCode.Q)) move += Vector3.down;
            boost = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            reset = Input.GetKeyDown(KeyCode.R);
            jump = Input.GetKeyDown(KeyCode.Space);
            if (Input.GetKeyDown(KeyCode.Alpha1)) modeSwitch = 1;
            else if (Input.GetKeyDown(KeyCode.Alpha2)) modeSwitch = 2;
            else if (Input.GetKeyDown(KeyCode.Alpha3)) modeSwitch = 3;
            looking = Input.GetMouseButton(1);
            if (looking) lookDelta = new Vector2(Input.GetAxis("Mouse X") * 10f, Input.GetAxis("Mouse Y") * 10f);
            scroll = Input.mouseScrollDelta.y;
#endif
        }

        private void OnGUI()
        {
            GUI.Box(new Rect(12, 62, 380, 82), GUIContent.none);
            GUI.Label(
                new Rect(20, 66, 365, 24),
                $"RoadMemory 3D — VIT Vellore | Mode: {activeMode}"
            );
            if (GUI.Button(new Rect(20, 92, 82, 24), "1: Aerial")) SetMode(CampusCameraMode.Aerial);
            if (GUI.Button(new Rect(108, 92, 95, 24), "2: Walk")) SetMode(CampusCameraMode.GroundWalk);
            if (GUI.Button(new Rect(209, 92, 92, 24), "3: Vehicle")) SetMode(CampusCameraMode.VehicleFollow);
            if (GUI.Button(new Rect(307, 92, 72, 24), "R: Reset")) ResetToOverview();
            GUI.Label(
                new Rect(20, 118, 365, 22),
                "Click Game view: WASD Move | Q/E Height | Right-Drag Look | Scroll Zoom"
            );
        }
    }
}
