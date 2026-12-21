using System;
using System.Collections.Generic;
using Offgrid.Core;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.CoreUtils;

namespace Offgrid.Game
{
    public enum ArMode
    {
        Simulated = 0,
        Ar = 1
    }

    /// <summary>
    /// Owns the AR Foundation setup: camera, session, plane detection, raycasts and marker tracking.
    /// On desktop and in the editor it switches to a simulated mode with a virtual floor so every screen
    /// and game mode can be played without a phone.
    /// </summary>
    public sealed class ARService : MonoBehaviour
    {
        public ArMode Mode { get; private set; }
        public bool ArActive { get; private set; }
        public Camera Cam { get; private set; }
        public XROrigin Origin { get; private set; }
        public ARSession Session { get; private set; }
        public ARPlaneManager PlaneManager { get; private set; }
        public ARRaycastManager RaycastManager { get; private set; }
        public ARCameraManager CameraManager { get; private set; }
        public ARTrackedImageManager ImageManager { get; private set; }

        // Tracking and environment warnings
        public ARSessionState SessionState { get; private set; }
        public NotTrackingReason NotTracking { get; private set; }
        public bool TrackingLost { get; private set; }
        public bool TrackingLimited { get; private set; }
        public bool SessionStarting { get; private set; }
        public bool LowLight { get; private set; }
        public float LightLevel { get; private set; }
        public int PlaneCount { get; private set; }
        public bool PlaneDetectionOn { get; private set; }
        public string StateText { get; private set; }
        public bool MarkerTrackingAvailable { get; private set; }
        public bool HasMarkerLibrary { get; private set; }

        private const float LowLightBrightnessThreshold = 0.08f; // normalized brightness (ARKit-style)
        private const float LowLightLumensThreshold = 60f;       // lumens (ARCore-style)
        private bool _lightInLumens;

        private readonly List<ARRaycastHit> _raycastHits = new List<ARRaycastHit>();
        private readonly List<ARPlane> _planeBuffer = new List<ARPlane>();
        private readonly Dictionary<TrackableId, GameObject> _planeVisuals = new Dictionary<TrackableId, GameObject>();
        private readonly List<TrackableId> _stalePlanes = new List<TrackableId>();
        private Material _planeMatBlue;
        private Material _planeMatLimited;
        private GameObject _simGround;

        public static ARService Create(Transform parent)
        {
            var go = new GameObject("ARService");
            go.transform.SetParent(parent, false);
            return go.AddComponent<ARService>();
        }

        public void Init(bool forceSimulated)
        {
            StateText = "";
            SessionState = ARSessionState.None;
            _planeMatBlue = MaterialFactory.Unlit(new Color(0.18f, 0.55f, 1f, 0.22f), true);
            _planeMatLimited = MaterialFactory.Unlit(new Color(1f, 0.48f, 0.1f, 0.25f), true);

            bool tryAr = !forceSimulated && Application.isMobilePlatform && (Application.platform == RuntimePlatform.Android || Application.platform == RuntimePlatform.IPhonePlayer);
            if (tryAr)
            {
                SetupAr();
                ArActive = true;
                Mode = ArMode.Ar;
                SessionStarting = true;
                StateText = "Starting AR session...";
            }
            else
            {
                SetupSimulated();
                ArActive = false;
                Mode = ArMode.Simulated;
                StateText = "Simulated mode (no AR device)";
            }
        }

        private void SetupAr()
        {
            var originGo = new GameObject("XR Origin");
            originGo.transform.SetParent(transform, false);
            Origin = originGo.AddComponent<XROrigin>();
            var offsetGo = new GameObject("Camera Offset");
            offsetGo.transform.SetParent(originGo.transform, false);
            var camGo = new GameObject("AR Camera");
            camGo.transform.SetParent(offsetGo.transform, false);
            camGo.tag = "MainCamera";

            Cam = camGo.AddComponent<Camera>();
            Cam.fieldOfView = 65f;
            Cam.nearClipPlane = 0.05f;
            Cam.farClipPlane = 80f;
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = Color.black;
            Cam.depth = 0f;
            camGo.AddComponent<AudioListener>();
            CameraManager = camGo.AddComponent<ARCameraManager>();
            camGo.AddComponent<ARCameraBackground>();

            Origin.Camera = Cam;
            Origin.Origin = originGo;
            Origin.CameraFloorOffsetObject = offsetGo;

            Session = originGo.AddComponent<ARSession>();
            originGo.AddComponent<ARInputManager>();
            PlaneManager = originGo.AddComponent<ARPlaneManager>();
            PlaneManager.requestedDetectionMode = PlaneDetectionMode.Horizontal;
            RaycastManager = originGo.AddComponent<ARRaycastManager>();
            ImageManager = originGo.AddComponent<ARTrackedImageManager>();

            XRReferenceImageLibrary markerLibrary = Resources.Load<XRReferenceImageLibrary>("OffgridMarkerLibrary");
            if (markerLibrary != null)
            {
                ImageManager.referenceLibrary = markerLibrary;
                HasMarkerLibrary = true;
                MarkerTrackingAvailable = true;
            }
            else
            {
                MarkerTrackingAvailable = false;
            }

            CameraManager.frameReceived += OnCameraFrame;
            ARSession.stateChanged += OnSessionStateChanged;
            SessionState = ARSession.state;
            NotTracking = ARSession.notTrackingReason;
            ApplyPlaneDetection(false);
        }

        private void SetupSimulated()
        {
            var lightGo = new GameObject("SimLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localRotation = Quaternion.Euler(50f, -30f, 0f);
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.color = new Color(0.85f, 0.9f, 1f, 1f);
            light.shadows = false;

            _simGround = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _simGround.name = "SimGround";
            Collider groundCollider = _simGround.GetComponent<Collider>();
            if (groundCollider != null) groundCollider.enabled = false;
            _simGround.transform.SetParent(transform, false);
            _simGround.transform.position = new Vector3(0f, -0.03f, 0f);
            _simGround.transform.localScale = new Vector3(40f, 0.05f, 40f);
            Renderer r = _simGround.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = MaterialFactory.Lit(new Color(0.10f, 0.12f, 0.15f, 1f));

            // A simple grid of glowing floor lines helps depth perception while aiming.
            Material gridMat = MaterialFactory.Unlit(new Color(0.18f, 0.42f, 0.72f, 0.35f), true);
            for (int i = -5; i <= 5; i++)
            {
                var lineGo = new GameObject("GridLine");
                lineGo.transform.SetParent(transform, false);
                var line = lineGo.AddComponent<LineRenderer>();
                line.useWorldSpace = true;
                line.positionCount = 2;
                line.startWidth = 0.02f;
                line.endWidth = 0.02f;
                line.startColor = new Color(0.18f, 0.42f, 0.72f, 0.35f);
                line.endColor = new Color(0.18f, 0.42f, 0.72f, 0.35f);
                line.sharedMaterial = gridMat;
                line.SetPosition(0, new Vector3(i * 2f, 0.01f, -14f));
                line.SetPosition(1, new Vector3(i * 2f, 0.01f, 20f));
                var lineGo2 = new GameObject("GridLineZ");
                lineGo2.transform.SetParent(transform, false);
                var line2 = lineGo2.AddComponent<LineRenderer>();
                line2.useWorldSpace = true;
                line2.positionCount = 2;
                line2.startWidth = 0.02f;
                line2.endWidth = 0.02f;
                line2.startColor = new Color(0.18f, 0.42f, 0.72f, 0.35f);
                line2.endColor = new Color(0.18f, 0.42f, 0.72f, 0.35f);
                line2.sharedMaterial = gridMat;
                line2.SetPosition(0, new Vector3(-12f, 0.01f, i * 2f));
                line2.SetPosition(1, new Vector3(12f, 0.01f, i * 2f));
            }
        }

        // ---------------------------------------------------------------- update

        private void Update()
        {
            if (ArActive)
            {
                SessionState = ARSession.state;
                NotTracking = ARSession.notTrackingReason;
                UpdateTrackingFlags();
                if (PlaneDetectionOn) SyncPlaneVisuals();
            }
            else
            {
                PlaneCount = 0;
                TrackingLost = false;
                TrackingLimited = false;
                SessionStarting = false;
                LowLight = false;
            }
        }

        private void LateUpdate()
        {
            // AR Foundation drives the device pose through the XR input subsystem. Applying the centre-eye
            // pose to the camera replicates what TrackedPoseDriver does, without extra input assets.
            if (ArActive && Cam != null)
            {
                Cam.transform.localPosition = InputTracking.GetLocalPosition(XRNode.CenterEye);
                Cam.transform.localRotation = InputTracking.GetLocalRotation(XRNode.CenterEye);
            }
        }

        private void UpdateTrackingFlags()
        {
            switch (SessionState)
            {
                case ARSessionState.Unsupported:
                    SessionStarting = false;
                    TrackingLost = true;
                    StateText = "AR is not supported on this device.";
                    return;
                case ARSessionState.NeedsInstall:
                    SessionStarting = false;
                    TrackingLost = true;
                    StateText = "AR software is required. Install Google Play Services for AR.";
                    return;
                case ARSessionState.CheckingAvailability:
                case ARSessionState.Installing:
                case ARSessionState.Ready:
                case ARSessionState.SessionInitializing:
                case ARSessionState.None:
                    SessionStarting = true;
                    TrackingLost = false;
                    StateText = "Starting AR. Move the phone slowly.";
                    return;
            }

            SessionStarting = false;
            LowLight = false;
            TrackingLimited = false;
            TrackingLost = false;
            switch (NotTracking)
            {
                case NotTrackingReason.None:
                    StateText = "Tracking";
                    break;
                case NotTrackingReason.Initializing:
                    SessionStarting = true;
                    StateText = "Move the phone slowly to let AR initialize.";
                    break;
                case NotTrackingReason.Relocalizing:
                    TrackingLost = true;
                    StateText = "Tracking lost. Point the phone at a textured surface and move slowly.";
                    break;
                case NotTrackingReason.InsufficientLight:
                    LowLight = true;
                    TrackingLimited = true;
                    StateText = "Not enough light. Move to a brighter place.";
                    break;
                case NotTrackingReason.InsufficientFeatures:
                    TrackingLost = true;
                    StateText = "Not enough detail to track. Aim at a textured surface (not a blank wall).";
                    break;
                case NotTrackingReason.ExcessiveMotion:
                    TrackingLost = true;
                    StateText = "The phone is moving too fast. Slow down.";
                    break;
                default:
                    TrackingLost = true;
                    StateText = "AR tracking is unavailable right now.";
                    break;
            }
            if (LowLight) StateText = "Not enough light. Move to a brighter place.";
        }

        private void OnSessionStateChanged(ARSessionStateChangedEventArgs args)
        {
            SessionState = args.state;
        }

        private void OnCameraFrame(ARCameraFrameEventArgs args)
        {
            ARLightEstimationData le = args.lightEstimation;
            if (le.averageBrightness.HasValue)
            {
                LightLevel = le.averageBrightness.Value;
                _lightInLumens = false;
            }
            else if (le.averageIntensityInLumens.HasValue)
            {
                LightLevel = le.averageIntensityInLumens.Value;
                _lightInLumens = true;
            }
            else if (le.averageMainLightBrightness.HasValue)
            {
                LightLevel = le.averageMainLightBrightness.Value;
                _lightInLumens = false;
            }
        }

        /// <summary>Returns true when the camera reports light below the warning threshold.</summary>
        public bool IsLightTooLow()
        {
            if (LightLevel <= 0f) return LowLight;
            return _lightInLumens ? LightLevel < LowLightLumensThreshold : LightLevel < LowLightBrightnessThreshold;
        }

        // ---------------------------------------------------------------- plane detection and visuals

        public void SetPlaneDetection(bool on)
        {
            ApplyPlaneDetection(on);
        }

        private void ApplyPlaneDetection(bool on)
        {
            PlaneDetectionOn = on && ArActive;
            if (PlaneManager != null)
            {
                PlaneManager.requestedDetectionMode = PlaneDetectionOn ? PlaneDetectionMode.Horizontal : PlaneDetectionMode.None;
            }
            if (!PlaneDetectionOn)
            {
                foreach (KeyValuePair<TrackableId, GameObject> kv in _planeVisuals)
                {
                    if (kv.Value != null) kv.Value.SetActive(false);
                }
            }
        }

        private void SyncPlaneVisuals()
        {
            if (PlaneManager == null) return;
            _planeBuffer.Clear();
            foreach (ARPlane plane in PlaneManager.trackables) _planeBuffer.Add(plane);
            PlaneCount = _planeBuffer.Count;

            for (int i = 0; i < _planeBuffer.Count; i++)
            {
                ARPlane plane = _planeBuffer[i];
                if (plane == null) continue;
                bool visible = plane.trackingState != TrackingState.None && plane.subsumedBy == null;
                GameObject visual;
                if (!_planeVisuals.TryGetValue(plane.trackableId, out visual) || visual == null)
                {
                    if (!visible) continue;
                    visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    visual.name = "PlaneVisual";
                    Collider col = visual.GetComponent<Collider>();
                    if (col != null) col.enabled = false;
                    visual.transform.SetParent(plane.transform, false);
                    _planeVisuals[plane.trackableId] = visual;
                }
                visual.SetActive(visible && PlaneDetectionOn);
                if (!visible) continue;
                Vector3 size = plane.size;
                visual.transform.localPosition = new Vector3(plane.centerInPlaneSpace.x, 0.004f, plane.centerInPlaneSpace.y);
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = new Vector3(Mathf.Max(0.05f, size.x), 0.006f, Mathf.Max(0.05f, size.y));
                Renderer r = visual.GetComponent<Renderer>();
                if (r != null) r.sharedMaterial = plane.trackingState == TrackingState.Tracking ? _planeMatBlue : _planeMatLimited;
            }

            // Remove visuals for planes that no longer exist.
            if (_planeVisuals.Count > _planeBuffer.Count)
            {
                _stalePlanes.Clear();
                foreach (KeyValuePair<TrackableId, GameObject> kv in _planeVisuals)
                {
                    bool found = false;
                    for (int i = 0; i < _planeBuffer.Count; i++)
                    {
                        if (_planeBuffer[i] != null && _planeBuffer[i].trackableId == kv.Key) { found = true; break; }
                    }
                    if (!found) _stalePlanes.Add(kv.Key);
                }
                for (int i = 0; i < _stalePlanes.Count; i++)
                {
                    GameObject stale;
                    if (_planeVisuals.TryGetValue(_stalePlanes[i], out stale) && stale != null) Destroy(stale);
                    _planeVisuals.Remove(_stalePlanes[i]);
                }
            }
        }

        public void ClearPlaneVisuals()
        {
            foreach (KeyValuePair<TrackableId, GameObject> kv in _planeVisuals)
            {
                if (kv.Value != null) Destroy(kv.Value);
            }
            _planeVisuals.Clear();
            PlaneCount = 0;
        }

        // ---------------------------------------------------------------- raycasts and markers

        /// <summary>Raycasts from a screen point to the horizontal floor (AR planes or the simulated floor).</summary>
        public bool TryRaycastFloor(Vector2 screenPoint, out Pose pose)
        {
            pose = Pose.identity;
            if (Cam == null) return false;
            if (ArActive)
            {
                if (RaycastManager == null) return false;
                _raycastHits.Clear();
                if (RaycastManager.Raycast(screenPoint, _raycastHits, TrackableType.PlaneWithinPolygon | TrackableType.PlaneWithinBounds) && _raycastHits.Count > 0)
                {
                    pose = _raycastHits[0].pose;
                    return true;
                }
                return false;
            }
            Ray ray = Cam.ScreenPointToRay(new Vector3(screenPoint.x, screenPoint.y, 0f));
            if (Mathf.Abs(ray.direction.y) < 0.0001f) return false;
            float t = -ray.origin.y / ray.direction.y;
            if (t <= 0.3f || t > 14f) return false;
            Vector3 point = ray.GetPoint(t);
            pose = new Pose(point, Quaternion.identity);
            return true;
        }

        /// <summary>Finds the first actively tracked alignment marker. Quality is 0..1 (higher is better).</summary>
        public bool TryGetMarkerPose(out Pose pose, out float quality)
        {
            pose = Pose.identity;
            quality = 0f;
            if (!ArActive || ImageManager == null) return false;
            foreach (ARTrackedImage image in ImageManager.trackables)
            {
                if (image == null || image.trackingState == TrackingState.None) continue;
                float distance = Cam != null ? Vector3.Distance(Cam.transform.position, image.transform.position) : 2f;
                quality = image.trackingState == TrackingState.Tracking ? Mathf.Clamp01(1.15f - distance / 4f) : 0.3f;
                pose = new Pose(image.transform.position, image.transform.rotation);
                return true;
            }
            return false;
        }

        /// <summary>Center of the screen as a floor point, used by the simulated placement flow.</summary>
        public bool TryRaycastScreenCenter(out Pose pose)
        {
            return TryRaycastFloor(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), out pose);
        }
    }
}
