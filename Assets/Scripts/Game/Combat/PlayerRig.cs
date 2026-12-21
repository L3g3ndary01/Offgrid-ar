using Offgrid.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Offgrid.Game
{
    /// <summary>
    /// The player's viewpoint. In AR mode this wraps the AR camera: the player walks in the real room and
    /// aims by pointing the phone. In simulated mode it creates a first-person rig with WASD + look controls.
    /// </summary>
    public sealed class PlayerRig : MonoBehaviour
    {
        public Camera Cam { get; private set; }
        public bool IsAr { get; private set; }
        public Battlefield Field { get; private set; }
        public ARService Ar { get; private set; }

        public float EyeHeight = 1.6f;
        public float MoveSpeed = 3.2f;
        public bool ControlEnabled;

        private float _pitch;
        private float _recoilPitch;
        private float _recoilVelocity;
        private Vector3 _recoilOffset;
        private Vector2 _lastLookPos;
        private bool _lookingMouse;
        private int _lookFingerId = -1;
        private Vector2 _lastTouchPos;
        private float _lastClickTime;
        private bool _pendingPlacementClick;
        private Vector3 _pendingPlacementPoint;
        private bool _hasPlacementClick;

        private const float LookDegreesPerPixelTouch = 0.16f;
        private const float LookDegreesPerPixelMouse = 0.14f;
        private const float MouseSensitivity = 2.2f;

        public static PlayerRig Create(Transform parent, ARService ar, Battlefield field)
        {
            var go = new GameObject("PlayerRig");
            go.transform.SetParent(parent, false);
            var rig = go.AddComponent<PlayerRig>();
            rig.Init(ar, field);
            return rig;
        }

        public void Init(ARService ar, Battlefield field)
        {
            Ar = ar;
            Field = field;
            if (ar != null && ar.ArActive && ar.Cam != null)
            {
                IsAr = true;
                Cam = ar.Cam;
            }
            else
            {
                IsAr = false;
                var camGo = new GameObject("SimCamera");
                camGo.transform.SetParent(transform, false);
                camGo.transform.localPosition = new Vector3(0f, EyeHeight, 0f);
                camGo.tag = "MainCamera";
                Cam = camGo.AddComponent<Camera>();
                Cam.fieldOfView = 70f;
                Cam.nearClipPlane = 0.05f;
                Cam.farClipPlane = 120f;
                Cam.clearFlags = CameraClearFlags.SolidColor;
                Cam.backgroundColor = new Color(0.04f, 0.055f, 0.08f, 1f);
                Cam.depth = 0f;
                camGo.AddComponent<AudioListener>();
                transform.position = new Vector3(0f, 0f, -6f);
            }
        }

        public Vector3 Position { get { return Cam != null ? Cam.transform.position : transform.position; } }

        /// <summary>Ground-level position of the player (camera projection in AR, body position in simulated mode).</summary>
        public Vector3 GroundPosition
        {
            get
            {
                Vector3 p = IsAr ? Cam.transform.position : transform.position;
                return new Vector3(p.x, Field != null && Field.IsPlaced ? Field.GroundY : 0f, p.z);
            }
        }

        public float Yaw { get { return IsAr ? Cam.transform.eulerAngles.y : transform.eulerAngles.y; } }

        public Vector3 FlatForward
        {
            get
            {
                float yawRad = Yaw * Mathf.Deg2Rad;
                return new Vector3(Mathf.Sin(yawRad), 0f, Mathf.Cos(yawRad));
            }
        }

        public Vector3 FlatRight
        {
            get
            {
                float yawRad = (Yaw + 90f) * Mathf.Deg2Rad;
                return new Vector3(Mathf.Sin(yawRad), 0f, Mathf.Cos(yawRad));
            }
        }

        public Vector3 AimOrigin { get { return Cam != null ? Cam.transform.position : Position; } }
        public Vector3 AimDirection { get { return Cam != null ? Cam.transform.forward : Vector3.forward; } }

        /// <summary>Adds an upward camera kick that recovers over time.</summary>
        public void ApplyRecoil(float degrees)
        {
            _recoilPitch += degrees;
        }

        public void ResetForMatch()
        {
            _pitch = 0f;
            _recoilPitch = 0f;
            _recoilVelocity = 0f;
        }

        /// <summary>Positions the simulated player inside the near edge of a freshly placed field.</summary>
        public void PlaceAtFieldEntry()
        {
            if (IsAr || Field == null || !Field.IsPlaced) return;
            Vector3 local = new Vector3(0f, 0f, -Field.HalfDepth + 0.55f);
            Vector3 world = Field.LocalToWorld(local);
            transform.position = new Vector3(world.x, Field.GroundY, world.z);
            Quaternion look = Quaternion.LookRotation(Field.Center - transform.position, Vector3.up);
            _pitch = -4f;
            _recoilPitch = 0f;
            // Use yaw-only rotation so the camera stays upright.
            float yaw = Field.Root.eulerAngles.y;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (Cam != null) Cam.transform.localPosition = new Vector3(0f, EyeHeight, 0f);
        }

        /// <summary>Returns true once when the player taps a placement point in simulated mode.</summary>
        public bool ConsumePlacementTap(out Vector3 worldPoint)
        {
            worldPoint = _pendingPlacementPoint;
            if (!_hasPlacementClick) return false;
            _hasPlacementClick = false;
            return true;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_recoilPitch > 0.0001f)
            {
                float before = _recoilPitch;
                _recoilPitch = Mathf.MoveTowards(_recoilPitch, 0f, 26f * dt);
                float delta = before - _recoilPitch;
                if (IsAr) _recoilOffset -= Cam.transform.up * delta * 0.002f;
                else _pitch -= delta * 0.6f;
            }
            if (IsAr)
            {
                ApplyArRecoilOffset();
                return;
            }

            // ----- simulated mode controls
            if (Input.GetKey(KeyCode.Escape)) ControlEnabled = false;
            bool allowPlacementTap = Ar != null && Ar.Mode == ArMode.Simulated;
            bool playing = ControlEnabled;

            // Keyboard movement
            if (playing)
            {
                Vector3 move = Vector3.zero;
                if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) move += Vector3.forward;
                if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) move += Vector3.back;
                if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) move += Vector3.right;
                if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) move += Vector3.left;
                if (move.sqrMagnitude > 0.001f)
                {
                    move = move.normalized;
                    Vector3 worldMove = transform.rotation * move;
                    Vector3 next = transform.position + worldMove * MoveSpeed * dt;
                    if (Field != null && Field.IsPlaced) next = Field.ClampToBounds(next, 0.35f);
                    next.y = Field != null && Field.IsPlaced ? Field.GroundY : 0f;
                    transform.position = next;
                }
            }

            // Mouse look (hold right button), touch look (one finger not on the UI)
            float sensitivity = MouseSensitivity;
            if (GameApp.I != null && GameApp.I.Save != null) sensitivity *= GameApp.I.Save.Settings.AimSensitivity;
            if (Input.GetMouseButtonDown(1)) { _lookingMouse = true; _lastLookPos = new Vector2(Input.mousePosition.x, Input.mousePosition.y); }
            if (!Input.GetMouseButton(1)) _lookingMouse = false;
            if (_lookingMouse)
            {
                Vector2 current = new Vector2(Input.mousePosition.x, Input.mousePosition.y);
                Vector2 delta = current - _lastLookPos;
                _lastLookPos = current;
                ApplyLook(delta.x * LookDegreesPerPixelMouse * sensitivity, delta.y * LookDegreesPerPixelMouse * sensitivity);
            }

            if (Input.touchCount > 0)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch touch = Input.GetTouch(i);
                    bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(touch.fingerId);
                    if (touch.phase == TouchPhase.Began && _lookFingerId == -1 && !overUi)
                    {
                        _lookFingerId = touch.fingerId;
                        _lastTouchPos = touch.position;
                    }
                    else if (touch.fingerId == _lookFingerId)
                    {
                        if (touch.phase == TouchPhase.Moved || touch.phase == TouchPhase.Stationary)
                        {
                            Vector2 delta = touch.position - _lastTouchPos;
                            _lastTouchPos = touch.position;
                            if (playing || allowPlacementTap) ApplyLook(delta.x * LookDegreesPerPixelTouch * sensitivity, delta.y * LookDegreesPerPixelTouch * sensitivity);
                        }
                        else if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                        {
                            _lookFingerId = -1;
                            if (allowPlacementTap && !overUi && playing)
                            {
                                _pendingPlacementPoint = new Vector3(touch.position.x, touch.position.y, 0f);
                                _hasPlacementClick = true;
                            }
                        }
                    }
                }
            }
            else if (allowPlacementTap && playing && Input.GetMouseButtonDown(0))
            {
                _pendingPlacementPoint = new Vector3(Input.mousePosition.x, Input.mousePosition.y, 0f);
                _hasPlacementClick = true;
            }

            if (Cam != null)
            {
                Cam.transform.localPosition = new Vector3(0f, EyeHeight, 0f);
                Cam.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }
        }

        private void ApplyLook(float yawDelta, float pitchDelta)
        {
            // Dragging right turns the view right; dragging up looks up.
            transform.Rotate(0f, yawDelta, 0f);
            _pitch = Mathf.Clamp(_pitch - pitchDelta, -75f, 75f);
        }

        private void ApplyArRecoilOffset()
        {
            if (Cam == null) return;
            if (_recoilOffset.sqrMagnitude > 0.000001f)
            {
                Cam.transform.localPosition += _recoilOffset;
                _recoilOffset = Vector3.zero;
            }
        }
    }
}
