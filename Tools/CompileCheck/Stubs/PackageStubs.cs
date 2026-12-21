// Compile-check stubs for AR Foundation 6.3, Netcode for GameObjects 2.7, Unity Transport 2.7,
// XR Management editor helpers and UnityEditor APIs used by the project's editor scripts.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace UnityEngine.XR.ARSubsystems
{
    public enum PlaneDetectionMode { None = 0, Horizontal = 1, Vertical = 2, HorizontalAndVertical = Horizontal | Vertical }
    public enum TrackingState { None = 0, Limited = 1, Tracking = 2 }
    public enum NotTrackingReason
    {
        None = 0, Initializing = 1, Relocalizing = 2, InsufficientLight = 3, InsufficientFeatures = 4,
        ExcessiveMotion = 5, Unsupported = 6, CameraUnavailable = 7
    }
    [Flags]
    public enum TrackableType
    {
        None = 0, PlaneWithinPolygon = 1 << 0, PlaneWithinBounds = 1 << 1, PlaneWithinInfinity = 1 << 2,
        PlaneEstimated = 1 << 3, Planes = PlaneWithinPolygon | PlaneWithinBounds | PlaneWithinInfinity | PlaneEstimated,
        FeaturePoint = 1 << 4, Image = 1 << 5, Face = 1 << 6, AllTypes = -1
    }
    public struct TrackableId
    {
        public ulong subId1;
        public ulong subId2;
        public override string ToString() { return subId1 + "-" + subId2; }
        public static bool operator ==(TrackableId a, TrackableId b) { return a.subId1 == b.subId1 && a.subId2 == b.subId2; }
        public static bool operator !=(TrackableId a, TrackableId b) { return !(a == b); }
        public override bool Equals(object obj) { return obj is TrackableId && this == (TrackableId)obj; }
        public override int GetHashCode() { return subId1.GetHashCode() ^ (subId2.GetHashCode() << 1); }
    }
    public enum PlaneAlignment { Horizontal = 0, Vertical = 1, NotAxisAligned = 2 }
    public enum PlaneClassification { None = 0, Wall = 1, Floor = 2, Ceiling = 3, Table = 4, Seat = 5, Window = 6, Door = 7, MainLight = 8 }

    public interface IReferenceImageLibrary { }
    public class XRReferenceImageLibrary : ScriptableObject, IReferenceImageLibrary
    {
        public int count { get { return 0; } }
        public XRReferenceImage this[int index] { get { return new XRReferenceImage(); } }
    }
    public struct XRReferenceImage
    {
        public string name { get; set; }
        public Vector2 size { get; set; }
        public bool specifySize { get; set; }
        public Texture2D texture { get; set; }
        public Guid guid { get; set; }
    }
    public abstract class RuntimeReferenceImageLibrary : IReferenceImageLibrary { }
    public abstract class MutableRuntimeReferenceImageLibrary : RuntimeReferenceImageLibrary { }

    public struct TrackableCollection<T> where T : Component
    {
        public int count { get { return 0; } }
        public T this[int index] { get { return null; } }
        public Enumerator GetEnumerator() { return new Enumerator(); }
        public struct Enumerator
        {
            public T Current { get { return null; } }
            public bool MoveNext() { return false; }
        }
    }
}

namespace UnityEngine.XR.ARFoundation
{
    using UnityEngine.XR.ARSubsystems;

    public enum ARSessionState { None, Unsupported, CheckingAvailability, NeedsInstall, Installing, Ready, SessionInitializing, SessionTracking }

    public struct ARSessionStateChangedEventArgs
    {
        public ARSessionState state { get; private set; }
    }

    public sealed class ARSession : MonoBehaviour
    {
        public static ARSessionState state { get { return ARSessionState.SessionTracking; } }
        public static NotTrackingReason notTrackingReason { get { return NotTrackingReason.None; } }
        public static event Action<ARSessionStateChangedEventArgs> stateChanged;
        public bool attemptUpdate { get; set; }
        public void Reset() { }
        public static System.Collections.IEnumerator CheckAvailability() { yield break; }
    }

    public abstract class ARTrackable : MonoBehaviour
    {
        public TrackableId trackableId { get { return new TrackableId(); } }
        public Pose pose { get { return Pose.identity; } }
        public TrackingState trackingState { get { return TrackingState.Tracking; } }
        public bool destroyOnRemoval { get; set; }
    }

    public sealed class ARPlane : ARTrackable
    {
        public Vector2 size { get { return new Vector2(1, 1); } }
        public Vector2 extents { get { return new Vector2(0.5f, 0.5f); } }
        public PlaneAlignment alignment { get { return PlaneAlignment.Horizontal; } }
        public PlaneClassification classification { get { return PlaneClassification.None; } }
        public ARPlane subsumedBy { get { return null; } }
        public Vector3 normal { get { return Vector3.up; } }
        public Vector3 center { get { return Vector3.zero; } }
        public Vector2 centerInPlaneSpace { get { return Vector2.zero; } }
    }

    public sealed class ARPlaneManager : MonoBehaviour
    {
        public PlaneDetectionMode requestedDetectionMode { get; set; }
        public PlaneDetectionMode currentDetectionMode { get { return requestedDetectionMode; } }
        public GameObject planePrefab { get; set; }
        public TrackableCollection<ARPlane> trackables { get { return new TrackableCollection<ARPlane>(); } }
        public ARPlane GetPlane(TrackableId trackableId) { return null; }
    }

    public class ARTrackedImage : ARTrackable
    {
        public XRReferenceImage referenceImage { get { return new XRReferenceImage(); } }
        public Vector2 size { get { return new Vector2(0.2f, 0.2f); } }
        public Vector2 extents { get { return new Vector2(0.1f, 0.1f); } }
    }

    public sealed class ARTrackedImageManager : MonoBehaviour
    {
        public IReferenceImageLibrary referenceLibrary { get; set; }
        public GameObject trackedImagePrefab { get; set; }
        public TrackableCollection<ARTrackedImage> trackables { get { return new TrackableCollection<ARTrackedImage>(); } }
        public RuntimeReferenceImageLibrary CreateRuntimeLibrary(XRReferenceImageLibrary serializedLibrary = null) { return null; }
    }

    public struct ARRaycastHit
    {
        public float distance { get; set; }
        public Pose pose { get; set; }
        public TrackableType hitType { get; set; }
        public TrackableId trackableId { get; set; }
        public ARTrackable trackable { get; set; }
    }

    public sealed class ARRaycastManager : MonoBehaviour
    {
        public bool Raycast(Vector2 screenPoint, List<ARRaycastHit> hitResults, TrackableType trackableTypes = TrackableType.AllTypes) { return false; }
        public bool Raycast(Ray ray, List<ARRaycastHit> hitResults, TrackableType trackableTypes = TrackableType.AllTypes) { return false; }
    }

    public struct ARLightEstimationData
    {
        public float? averageBrightness { get; set; }
        public float? averageIntensityInLumens { get; set; }
        public float? averageMainLightBrightness { get; set; }
        public Color? colorCorrection { get; set; }
    }

    public struct ARCameraFrameEventArgs
    {
        public ARLightEstimationData lightEstimation { get; set; }
        public long? timestampNs { get; set; }
    }

    public sealed class ARCameraManager : MonoBehaviour
    {
        public event Action<ARCameraFrameEventArgs> frameReceived;
        public bool permissionGranted { get { return true; } }
        public bool autoFocusRequested { get; set; }
        public bool autoFocusEnabled { get { return true; } }
        protected void FireFrameReceived(ARCameraFrameEventArgs args) { if (frameReceived != null) frameReceived(args); }
    }

    public class ARCameraBackground : MonoBehaviour { }
    public sealed class ARInputManager : MonoBehaviour { }
}

namespace UnityEngine.XR.CoreUtils
{
    public class XROrigin : MonoBehaviour
    {
        public Camera Camera { get; set; }
        public GameObject Origin { get; set; }
        public GameObject CameraFloorOffsetObject { get; set; }
        public Transform TrackablesParent { get; set; }
    }
}

namespace Unity.Netcode
{
    public enum NetworkVariableReadPermission { Everyone, Owner }
    public enum NetworkVariableWritePermission { Server, Owner }
    public enum RpcDelivery { Reliable = 0, Unreliable = 1 }
    public enum RpcInvokePermission { Everyone = 0, Server = 1, Owner = 2 }

    [AttributeUsage(AttributeTargets.Method)]
    public class RpcAttribute : Attribute
    {
        public RpcDelivery Delivery;
        public RpcInvokePermission InvokePermission;
        public bool RequireOwnership;
        public bool DeferLocal;
        public bool AllowTargetOverride;
        public RpcAttribute() { }
    }
    [AttributeUsage(AttributeTargets.Method)]
    public class ServerRpcAttribute : RpcAttribute { public ServerRpcAttribute() { } }
    [AttributeUsage(AttributeTargets.Method)]
    public class ClientRpcAttribute : RpcAttribute { public ClientRpcAttribute() { } }

    public struct ServerRpcReceiveParams { public ulong SenderClientId; }
    public struct ServerRpcSendParams { }
    public struct ServerRpcParams
    {
        public ServerRpcSendParams Send;
        public ServerRpcReceiveParams Receive;
    }
    public struct ClientRpcSendParams { public IReadOnlyList<ulong> TargetClientIds; }
    public struct ClientRpcReceiveParams { }
    public struct ClientRpcParams
    {
        public ClientRpcSendParams Send;
        public ClientRpcReceiveParams Receive;
    }

    public class NetworkVariable<T>
    {
        public delegate void OnValueChangedDelegate(T previousValue, T newValue);
        public OnValueChangedDelegate OnValueChanged;
        public NetworkVariable(T value = default(T), NetworkVariableReadPermission readPerm = NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission writePerm = NetworkVariableWritePermission.Server) { _value = value; }
        private T _value;
        public virtual T Value { get { return _value; } set { _value = value; } }
        public bool IsDirty() { return false; }
        public void Reset(T value = default(T)) { _value = value; }
    }

    public abstract class NetworkBehaviour : MonoBehaviour
    {
        public bool IsOwner { get; internal set; }
        public bool IsServer { get; internal set; }
        public bool IsClient { get; internal set; }
        public bool IsHost { get; internal set; }
        public bool IsOwnedByServer { get; internal set; }
        public bool IsSpawned { get; internal set; }
        public bool HasAuthority { get; internal set; }
        public ulong OwnerClientId { get; internal set; }
        public NetworkObject NetworkObject { get; internal set; }
        public virtual void OnNetworkSpawn() { }
        public virtual void OnNetworkDespawn() { }
        public virtual void OnDestroy() { }
        public virtual void OnGainedOwnership() { }
    }

    public class NetworkObject : Component
    {
        public bool IsSpawned { get { return false; } }
        public bool IsOwner { get { return false; } }
        public bool IsOwnedByServer { get { return false; } }
        public ulong NetworkObjectId { get { return 0; } }
        public bool DestroyWithScene { get; set; }
        public bool DontDestroyWithOwner { get; set; }
        public bool SpawnWithObservers { get; set; } = true;
        public NetworkManager NetworkManager { get { return NetworkManager.Singleton; } }
        public void Spawn(bool destroyWithScene = false) { }
        public void SpawnWithOwnership(ulong clientId, bool destroyWithScene = false) { }
        public void SpawnAsPlayerObject(ulong clientId, bool destroyWithScene = false) { }
        public void Despawn(bool destroy = true) { }
        public void ChangeOwnership(ulong newOwnerClientId) { }
        public void RemoveOwnership() { }
    }

    public abstract class NetworkTransport : MonoBehaviour { }

    public class NetworkConfig
    {
        public NetworkTransport NetworkTransport { get; set; }
        public bool ConnectionApproval { get; set; }
        public byte[] ConnectionData { get; set; } = new byte[0];
        public bool EnableSceneManagement { get; set; } = true;
        public uint TickRate { get; set; } = 30;
        public bool ForceSamePrefabs { get; set; }
        public int ClientConnectionBufferTimeout { get; set; } = 10;
    }

    public class NetworkManager : MonoBehaviour
    {
        public class ConnectionApprovalResponse
        {
            public bool Approved;
            public bool CreatePlayerObject;
            public uint? PlayerPrefabHash;
            public Vector3? Position;
            public Quaternion? Rotation;
            public bool Pending;
            public string Reason;
        }
        public struct ConnectionApprovalRequest
        {
            public byte[] Payload;
            public ulong ClientNetworkId;
        }

        public const ulong ServerClientId = 0;
        public static NetworkManager Singleton { get; private set; }
        public NetworkConfig NetworkConfig { get; set; } = new NetworkConfig();
        public ulong LocalClientId { get { return 0; } }
        public IReadOnlyList<ulong> ConnectedClientsIds { get { return new List<ulong>(); } }
        public bool IsServer { get { return false; } }
        public bool IsClient { get { return false; } }
        public bool IsHost { get { return false; } }
        public bool IsListening { get { return false; } }
        public bool IsConnectedClient { get { return false; } }
        public bool IsApproved { get { return true; } }
        public bool ShutdownInProgress { get { return false; } }
        public event Action OnTransportFailure;
        public Action<ConnectionApprovalRequest, ConnectionApprovalResponse> ConnectionApprovalCallback;
        public event Action<ulong> OnClientConnectedCallback;
        public event Action<ulong> OnClientDisconnectCallback;
        public event Action OnServerStarted;
        public event Action OnClientStarted;
        public event Action<bool> OnServerStopped;
        public event Action<bool> OnClientStopped;
        public event Action OnClientStopped2;
        public bool StartHost() { return true; }
        public bool StartClient() { return true; }
        public bool StartServer() { return true; }
        public void Shutdown(bool discardMessageQueue = false) { }
        public void DisconnectClient(ulong clientId) { }
        public void DisconnectClient(ulong clientId, string reason = null) { }
        public void SetSingleton() { }
    }
}

namespace Unity.Netcode.Transports.UTP
{
    public class UnityTransport : NetworkTransport
    {
        public struct ConnectionAddressData
        {
            public string Address;
            public ushort Port;
            public string ServerListenAddress;
        }
        public ConnectionAddressData ConnectionData { get; set; }
        public int MaxPayloadSize { get; set; }
        public int HeartbeatTimeoutMS { get; set; }
        public int DisconnectTimeoutMS { get; set; }
        public int ConnectTimeoutMS { get; set; }
        public void SetConnectionData(string ipv4Address, ushort port, string listenAddress = null) { }
    }
}

namespace UnityEditor
{
    using UnityEditor.Build;
    using UnityEngine.XR.Management;

    public enum BuildTarget { Android = 13, iOS = 9, StandaloneWindows64 = 19, StandaloneOSX = 2, StandaloneLinux64 = 24 }
    public enum BuildTargetGroup { Android = 7, iOS = 4, Standalone = 1 }
    public enum BuildOptions { None = 0, Development = 1, AutoRunPlayer = 4 }
    public enum ScriptingImplementation { Mono2x = 0, IL2CPP = 1 }
    public enum AndroidArchitecture { None = 0, ARMv7 = 1, ARM64 = 2, X86 = 4, X86_64 = 8, All = -1 }
    public enum iOSSdkVersion { DeviceSDK = 988, SimulatorSDK = 989 }
    public enum iOSTargetDevice { iPhoneAndiPad = 0, iPhoneOnly = 1, iPadOnly = 2 }
    public enum AndroidSdkVersions { AndroidApiLevelAuto = 0, AndroidApiLevel26 = 26, AndroidApiLevel27 = 27, AndroidApiLevel28 = 28, AndroidApiLevel29 = 29, AndroidApiLevel30 = 30, AndroidApiLevel31 = 31, AndroidApiLevel32 = 32, AndroidApiLevel33 = 33, AndroidApiLevel34 = 34, AndroidApiLevel35 = 35, AndroidApiLevel36 = 36 }
    public enum AppleMobileArchitecture { ARM64 = 1, Universal = 2 }

    public static class PlayerSettings
    {
        public static string companyName { get; set; }
        public static string productName { get; set; }
        public static string applicationIdentifier { get; set; }
        public static string bundleVersion { get; set; }
        public static int bundleVersionCode { get; set; }
        public static bool androidStartInFullscreen { get; set; }
        public static AndroidArchitecture AndroidTargetArchitectures { get; set; }
        public static ScriptingImplementation GetScriptingBackend(BuildTargetGroup targetGroup) { return ScriptingImplementation.IL2CPP; }
        public static void SetScriptingBackend(BuildTargetGroup targetGroup, ScriptingImplementation implementation) { }
        public static AndroidSdkVersions AndroidMinSdkVersion { get; set; }
        public static AndroidSdkVersions AndroidTargetSdkVersion { get; set; }
        public static bool AndroidBuildAppBundle { get; set; }
        public static bool androidAppBundle { get; set; }
        public static bool forceInternetPermission { get; set; }
        public static bool forceSDCardPermission { get; set; }
        public static string[] GetSupportedGraphicsAPIs(BuildTarget target) { return new string[0]; }
        public static void SetGraphicsAPIs(BuildTarget target, UnityEngine.Rendering.GraphicsDeviceType[] apis) { }
        public static bool SetApplicationIdentifier(BuildTargetGroup targetGroup, string identifier) { return true; }
        public static iOSSdkVersion iOSSdkVersion { get; set; }
        public static iOSTargetDevice iOSDeviceRequirements { get; set; }
        public static string iOSCameraUsageDescription { get; set; }
        public static string iOSLocationWhenInUseUsageDescription { get; set; }
        public static string iOSMicrophoneUsageDescription { get; set; }
        public static bool iOSRequiresFullScreen { get; set; }
        public static bool allowUnsafeCode { get; set; }
        public static bool usePlayerLog { get; set; }
        public static bool stripEngineCode { get; set; }
        public static int activeInputHandler { get; set; }
        public static UIOrientation defaultInterfaceOrientation { get; set; }
        public static bool allowedAutorotateToPortrait { get; set; }
        public static bool allowedAutorotateToPortraitUpsideDown { get; set; }
        public static bool allowedAutorotateToLandscapeLeft { get; set; }
        public static bool allowedAutorotateToLandscapeRight { get; set; }
        public static void SetScriptingBackend(UnityEditor.Build.NamedBuildTarget buildTarget, ScriptingImplementation implementation) { }
        public static void SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget buildTarget, string identifier) { }
        public static void SetUseDefaultGraphicsAPIs(BuildTarget target, bool automatic) { }

        public static class Android
        {
            public static AndroidArchitecture targetArchitectures { get; set; }
            public static int bundleVersionCode { get; set; }
            public static AndroidSdkVersions minSdkVersion { get; set; }
            public static AndroidSdkVersions targetSdkVersion { get; set; }
            public static bool buildAppBundle { get; set; }
            public static bool forceInternetPermission { get; set; }
            public static bool forceSDCardPermission { get; set; }
        }

        public static class iOS
        {
            public static string cameraUsageDescription { get; set; }
            public static string locationUsageDescription { get; set; }
            public static string microphoneUsageDescription { get; set; }
            public static iOSSdkVersion sdkVersion { get; set; }
            public static iOSTargetDevice targetDevice { get; set; }
            public static string targetOSVersionString { get; set; }
        }
    }
    public enum UIOrientation { Portrait, PortraitUpsideDown, LandscapeRight, LandscapeLeft, AutoRotation }

    public static class EditorBuildSettings
    {
        public static EditorBuildSettingsScene[] scenes { get; set; } = new EditorBuildSettingsScene[0];
        public static bool TryGetConfigObject<T>(string name, out T obj) where T : UnityEngine.Object { obj = null; return false; }
        public static void AddConfigObject(string name, UnityEngine.Object obj, bool overwrite) { }
    }
    public class EditorBuildSettingsScene
    {
        public string path { get; set; }
        public bool enabled { get; set; }
        public EditorBuildSettingsScene(string path, bool enabled) { this.path = path; this.enabled = enabled; }
    }

    public static class AssetDatabase
    {
        public static T LoadAssetAtPath<T>(string assetPath) where T : UnityEngine.Object { return null; }
        public static void CreateAsset(UnityEngine.Object asset, string path) { }
        public static void SaveAssets() { }
        public static void Refresh() { }
        public static string[] FindAssets(string filter) { return new string[0]; }
        public static string[] FindAssets(string filter, string[] searchInFolders) { return new string[0]; }
        public static string GUIDToAssetPath(string guid) { return ""; }
        public static string AssetPathToGUID(string path) { return ""; }
        public static bool IsValidFolder(string path) { return true; }
        public static string CreateFolder(string parentFolder, string newFolderName) { return parentFolder + "/" + newFolderName; }
        public static bool DeleteAsset(string path) { return true; }
        public static void ImportAsset(string path) { }
        public static bool CopyAsset(string path, string newPath) { return true; }
        public static void StartAssetEditing() { }
        public static void StopAssetEditing() { }
        public static UnityEngine.Object[] LoadAllAssetsAtPath(string assetPath) { return new UnityEngine.Object[0]; }
        public static void AddObjectToAsset(UnityEngine.Object objectToAdd, UnityEngine.Object assetObject) { }
    }

    public class SerializedProperty
    {
        public int intValue { get; set; }
        public bool boolValue { get; set; }
        public string stringValue { get; set; }
        public UnityEngine.Object objectReferenceValue { get; set; }
        public int arraySize { get; set; }
        public SerializedProperty FindPropertyRelative(string relativePropertyPath) { return new SerializedProperty(); }
    }

    public class SerializedObject
    {
        public SerializedObject(UnityEngine.Object obj) { }
        public SerializedProperty FindProperty(string propertyPath) { return new SerializedProperty(); }
        public bool ApplyModifiedProperties() { return true; }
        public bool ApplyModifiedPropertiesWithoutUndo() { return true; }
        public void Update() { }
    }

    public enum TextureImporterType { Default = 0, Sprite = 8, NormalMap = 1, GUI = 2, Cookie = 4, Lightmap = 6, SingleChannel = 10 }
    public enum TextureImporterAlphaSource { None = 0, FromInput = 1, FromGrayScale = 2 }

    public class AssetImporter
    {
        public static AssetImporter GetAtPath(string path) { return new AssetImporter(); }
        public void SaveAndReimport() { }
    }

    public class TextureImporter : AssetImporter
    {
        public TextureImporterType textureType { get; set; }
        public bool sRGBTexture { get; set; }
        public bool mipmapEnabled { get; set; }
        public bool isReadable { get; set; }
        public bool alphaIsTransparency { get; set; }
        public TextureImporterAlphaSource alphaSource { get; set; }
        public FilterMode filterMode { get; set; }
        public TextureWrapMode wrapMode { get; set; }
        public int maxTextureSize { get; set; }
        public TextureImporterCompression textureCompression { get; set; }
    }

    public enum TextureImporterCompression { Uncompressed = 0, Compressed = 1, CompressedHQ = 2, CompressedLQ = 3 }

    public static class EditorUtility
    {
        public static void SetDirty(UnityEngine.Object target) { }
        public static bool DisplayDialog(string title, string message, string ok) { return true; }
        public static bool DisplayDialog(string title, string message, string ok, string cancel) { return true; }
    }

    public static class EditorApplication
    {
        public static bool isPlaying { get { return false; } }
        public static bool isPaused { get { return false; } }
        public static bool isCompiling { get { return false; } }
        public static event Action delayCall;
        public static void ExecuteMenuItem(string menuItemPath) { }
        public static void Exit(int returnValue) { }
    }

    [AttributeUsage(AttributeTargets.Method)]
    public class MenuItemAttribute : Attribute
    {
        public MenuItemAttribute(string itemName) { }
        public MenuItemAttribute(string itemName, bool isValidateFunction) { }
        public MenuItemAttribute(string itemName, bool isValidateFunction, int priority) { }
    }

    [AttributeUsage(AttributeTargets.Class)]
    public class InitializeOnLoadAttribute : Attribute { }
    [AttributeUsage(AttributeTargets.Method)]
    public class InitializeOnLoadMethodAttribute : Attribute { }

    public static class BuildPipeline
    {
        public static Build.Reporting.BuildReport BuildPlayer(BuildPlayerOptions options) { return null; }
        public static Build.Reporting.BuildReport BuildPlayer(string[] levels, string locationPathName, BuildTarget target, BuildOptions options) { return null; }
    }

    public class BuildPlayerOptions
    {
        public string[] scenes { get; set; }
        public string locationPathName { get; set; }
        public BuildTarget target { get; set; }
        public BuildOptions options { get; set; }
        public BuildTargetGroup targetGroup { get; set; }
    }

    public static class EditorUserBuildSettings
    {
        public static bool switchActiveBuildTarget(BuildTargetGroup targetGroup, BuildTarget target) { return true; }
        public static BuildTarget activeBuildTarget { get { return BuildTarget.Android; } }
        public static bool exportAsGoogleAndroidProject { get; set; }
        public static iOS.Xcode.XcodeBuildType? xcodeBuildType { get; set; }
    }
}

namespace UnityEditor.Build.Reporting
{
    public enum BuildResult { Unknown = 0, Succeeded = 1, Failed = 2, Cancelled = 3 }
    public class BuildSummary
    {
        public BuildResult result { get; set; }
        public ulong totalSize { get; set; }
        public int totalErrors { get; set; }
        public int totalWarnings { get; set; }
        public TimeSpan totalTime { get; set; }
    }
    public class BuildReport : UnityEngine.Object
    {
        public BuildSummary summary { get; set; } = new BuildSummary();
    }
}

namespace UnityEditor.XR.Management.Metadata
{
    public static class XRPackageMetadataStore
    {
        public static bool AssignLoader(UnityEngine.XR.Management.XRManagerSettings settings, string loaderTypeName, UnityEditor.BuildTargetGroup buildTargetGroup) { return true; }
        public static bool IsLoaderAssigned(string loaderTypeName, UnityEditor.BuildTargetGroup buildTargetGroup) { return false; }
    }
}

namespace UnityEditor.XR.Management
{
    public class XRGeneralSettingsPerBuildTarget : UnityEngine.ScriptableObject
    {
        public bool HasSettingsForBuildTarget(UnityEditor.BuildTargetGroup buildTargetGroup) { return false; }
        public void CreateDefaultSettingsForBuildTarget(UnityEditor.BuildTargetGroup buildTargetGroup) { }
        public void CreateDefaultManagerSettingsForBuildTarget(UnityEditor.BuildTargetGroup buildTargetGroup) { }
        public UnityEngine.XR.Management.XRGeneralSettings SettingsForBuildTarget(UnityEditor.BuildTargetGroup buildTargetGroup) { return null; }
        public UnityEngine.XR.Management.XRManagerSettings ManagerSettingsForBuildTarget(UnityEditor.BuildTargetGroup buildTargetGroup) { return null; }
        public bool HasManagerSettingsForBuildTarget(UnityEditor.BuildTargetGroup buildTargetGroup) { return false; }
        public void SetSettingsForBuildTarget(UnityEditor.BuildTargetGroup buildTargetGroup, UnityEngine.XR.Management.XRGeneralSettings settings) { }
    }
}

namespace UnityEngine.Rendering
{
    public enum GraphicsDeviceType { OpenGLES3 = 11, Vulkan = 21, Metal = 16, OpenGLCore = 17 }
}

namespace UnityEditor.iOS.Xcode
{
    public enum XcodeBuildType { Release = 0, Debug = 1 }
}

namespace UnityEditor.Build
{
    public struct NamedBuildTarget
    {
        public static NamedBuildTarget Android { get { return new NamedBuildTarget(); } }
        public static NamedBuildTarget iOS { get { return new NamedBuildTarget(); } }
        public static NamedBuildTarget Standalone { get { return new NamedBuildTarget(); } }
    }
}

namespace UnityEngine
{
    public static class ImageConversion
    {
        public static byte[] EncodeToPNG(this Texture2D tex) { return new byte[0]; }
    }
}

namespace UnityEngine.SceneManagement
{
    public struct Scene
    {
        public string path { get; set; }
        public bool IsValid() { return true; }
    }
}

namespace UnityEditor.SceneManagement
{
    public enum NewSceneSetup { EmptyScene = 0, DefaultGameObjects = 1 }
    public enum NewSceneMode { Single = 0, Additive = 1 }

    public static class EditorSceneManager
    {
        public static UnityEngine.SceneManagement.Scene NewScene(NewSceneSetup setup, NewSceneMode mode) { return new UnityEngine.SceneManagement.Scene(); }
        public static bool SaveScene(UnityEngine.SceneManagement.Scene scene, string dstScenePath) { return true; }
        public static bool SaveCurrentModifiedScenesIfUserWantsTo() { return true; }
        public static UnityEngine.SceneManagement.Scene OpenScene(string scenePath) { return new UnityEngine.SceneManagement.Scene(); }
    }
}

namespace UnityEditor.XR.ARSubsystems
{
    using UnityEngine;

    public static class XRReferenceImageLibraryExtensions
    {
        public static void Add(this UnityEngine.XR.ARSubsystems.XRReferenceImageLibrary library) { }
        public static void SetTexture(this UnityEngine.XR.ARSubsystems.XRReferenceImageLibrary library, int index, Texture2D texture, bool keepTexture) { }
        public static void SetSpecifySize(this UnityEngine.XR.ARSubsystems.XRReferenceImageLibrary library, int index, bool specifySize) { }
        public static void SetName(this UnityEngine.XR.ARSubsystems.XRReferenceImageLibrary library, int index, string name) { }
        public static void SetSize(this UnityEngine.XR.ARSubsystems.XRReferenceImageLibrary library, int index, Vector2 size) { }
    }
}

namespace UnityEditor.Callbacks
{
    [AttributeUsage(AttributeTargets.Method)]
    public class PostProcessBuildAttribute : Attribute
    {
        public PostProcessBuildAttribute() { }
        public PostProcessBuildAttribute(int callbackOrder) { }
    }
}
