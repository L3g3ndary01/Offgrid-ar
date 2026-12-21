# OFFGRID AR - Installation and Build Guide

## 1. What you need

### To open and build the Unity project
* **Unity 6000.3 LTS** (the project file pins `6000.3.0f1`; any newer 6000.3 LTS patch works - let Unity Hub update the version if needed).
* Modules:
  * **Android Build Support** with **Android SDK & NDK Tools** and **OpenJDK** (for APK/AAB builds). Works on Windows and macOS.
  * **iOS Build Support** (for the Xcode project). **A Mac with Xcode is required to compile, sign and run iOS builds.**
* Packages are listed in `Packages/manifest.json` and are downloaded by Unity Package Manager on first open:
  * AR Foundation 6.3.5, ARCore XR Plugin 6.3.5, ARKit XR Plugin 6.3.5
  * Netcode for GameObjects 2.7.0, Unity Transport 2.7.5
  * Input System 1.20.2, XR Plug-in Management 4.6.1, uGUI 2.0.0
* Internet access on first open (only for Unity to download packages). The finished game needs no internet.

### To run the offline checks without Unity
* .NET 8 SDK. Optional; only needed to run `Tools/CoreTests` and `Tools/CompileCheck`.

### Devices
* **Android:** ARCore-supported phone (Android 8.0 / API 26 or newer, ARM64) with Google Play Services for AR installed.
* **iOS:** ARKit-capable iPhone (A9 chip or newer) on iOS 15 or newer, with an Apple ID / development team for signing.
* **Multiplayer:** all phones on the same phone hotspot or the same local Wi-Fi router (no internet required). 1 host + up to 7 clients.

---

## 2. First open in Unity

1. Open Unity Hub -> **Add** -> choose this repository folder -> open with **Unity 6000.3**.
2. If Unity asks to enable the new Input System backends and restart, choose **Yes** (the project is configured for "Both"; the Builder sets `activeInputHandler = 2`).
3. Wait for package download, import and script compilation.
4. On first load, `Assets/Editor/OffgridProjectBuilder.cs` runs its automatic setup (`[InitializeOnLoadMethod]`):
   * `Assets/Resources/OffgridGameDatabase.asset` (weapons, enemies, equipment, cases, economy config as ScriptableObjects),
   * `Assets/Resources/Markers/offgrid_marker.png` (shared AR marker, print at 20 x 20 cm),
   * `Assets/Resources/OffgridMarkerLibrary.asset` (AR Foundation reference image library),
   * `Assets/Scenes/Main.unity` (empty scene; the game builds itself at runtime via `OffgridBootstrap`),
   * Player Settings (Android ARM64, IL2CPP, OpenGL ES 3, min API 26, force INTERNET permission for LAN sockets, portrait; iOS camera usage text, target 15.0; bundle id `com.offgridstudio.offgridar`),
   * XR Plug-in Management loaders: ARCore for Android, ARKit for iOS,
   * Build Settings scene list with `Main.unity`.
5. If the Console shows errors on first import, fix/compile them first, then run **OFFGRID AR > Run Project Setup (Database, Marker, Scene, Settings)** from the menu bar.
6. To regenerate only the database after editing defaults: **OFFGRID AR > Rebuild Default Game Database** (this overwrites edits made in the asset).
7. To print the marker: **OFFGRID AR > Create Marker Print Sheet** writes `Docs/print_marker.html`. Open it in a browser and print at **100% scale** (no "fit to page"). Measure the black square: it must be **20 x 20 cm**.

> The settings applied by the Builder are stored in `ProjectSettings/`. They are applied again every time you run the setup menu item. If you change bundle identifiers or signing settings, remember that **Run Setup** resets the identifiers to `com.offgridstudio.offgridar`.

### Editor controls (simulated mode)
In the Editor and on desktop the game starts in simulated mode with a virtual floor:
* Move: **W A S D** or arrow keys
* Look: hold the **right mouse button** and move the mouse
* Fire: **SPACE** (also left-click hold in playing mode)
* Reload: **R** or **X**
* Swap weapon: **TAB**
* Equipment slots: **1 2 3 4**
* Pause: **ESC**

Touch controls on phones: drag on the 3D view to look, hold the round **FIRE** button, use **RELOAD**, **SWAP**, equipment buttons and the pause button.

---

## 3. Android build

1. Install **Android Build Support** in Unity Hub (SDK, NDK, OpenJDK).
2. Connect an ARCore phone with USB debugging enabled, or just build the file.
3. Menu **OFFGRID AR > Build Android APK (ARM64)** -> `Builds/Android/OFFGRID_AR.apk`.
   Or **OFFGRID AR > Build Android App Bundle (ARM64)** -> `Builds/Android/OFFGRID_AR.aab` for Google Play.
4. For a signed **release** build, create a keystore and set it in **Edit > Project Settings > Player > Publishing Settings** (or use **Build > Build App Bundle**). Debug/development keystores are fine for local testing.
5. Install the APK: `adb install -r Builds/Android/OFFGRID_AR.apk`, or copy it to the phone and open it (allow "install unknown apps").
6. On first start, grant the **Camera** permission. If ARCore is missing, the phone asks to install **Google Play Services for AR**.

### Build the APK from the command line (Unity CLI)

You can build the APK without opening the Editor window. You need Unity 6000.3 with **Android Build Support** (SDK, NDK, OpenJDK), a signed-in Unity license, and internet access on the first run for packages.

* **Windows:** run `Tools\BuildAndroidCli.bat` (double-click or from a terminal). If Unity is not in the default Unity Hub folder, set the path first: `set UNITY=C:\Program Files\Unity\Hub\Editor\6000.3.0f1\Editor\Unity.exe`.
* **macOS / Linux:** run `bash Tools/BuildAndroidCli.sh`. If Unity is in another place, set `UNITY=/path/to/Unity` first.
* **Or run Unity directly** from the project folder:

```bash
"<UNITY_PATH>" -batchmode -quit -projectPath . -executeMethod Offgrid.EditorTools.OffgridProjectBuilder.BuildAndroidFromCli -logFile Builds/Android/build.log
```

The command runs the project setup first (database, marker, scene, player settings, XR loaders), then builds `Builds/Android/OFFGRID_AR.apk`. Exit code 0 means the APK is ready. Exit code 1 means the build failed; the errors are at the end of `Builds/Android/build.log` (look for lines with `error`). The first build downloads packages and compiles IL2CPP code, so it takes several minutes.

Settings applied by the Builder for Android:
* Scripting backend: IL2CPP | Target architecture: ARM64 only
* Minimum API level: 26 (Android 8.0) | Target API: automatic (highest installed)
* Graphics API: OpenGL ES 3 (best ARCore compatibility)
* `forceInternetPermission = true` - required for local Wi-Fi sockets (UDP for multiplayer). The game contacts no internet server.
* Portrait orientation

---

## 4. iOS build (macOS + Xcode)

See [iOS_BUILD_AND_SIGNING.md](iOS_BUILD_AND_SIGNING.md) for full steps. Short version:
1. Open the project with Unity 6000.3 on a Mac with **iOS Build Support**.
2. Menu **OFFGRID AR > Build iOS Xcode Project (macOS only)** -> `Builds/iOS/Unity-iPhone.xcodeproj`.
3. Open the Xcode project, set your **Team**, check the bundle identifier (must be unique for your team), connect a physical iPhone and Run.
4. Camera usage text is written by Player Settings; local network usage text (`NSLocalNetworkUsageDescription`) is added by the post-process step. Verify both in `Info.plist` (or in Xcode > Target > Info).

---

## 5. Offline checks (no Unity required)

```bash
export PATH="$HOME/.dotnet:$PATH" DOTNET_ROOT="$HOME/.dotnet"
dotnet run --project Tools/CoreTests/CoreTests.csproj -c Release
dotnet build Tools/CompileCheck/CompileCheck.csproj -c Release
```
Expected:
* Core tests: `Checks passed: 1583, failed: 0`
* Compile check: `Build succeeded`, exit code 0.

`Tools/CompileCheck/Stubs` contains stubs that mimic the APIs of Unity 6, AR Foundation 6.3, Netcode 2.7, Transport 2.7 and UnityEditor. This check catches C# errors without Unity, but it is **not** a substitute for compiling in Unity.

---

## 6. Troubleshooting

| Problem | Fix |
| --- | --- |
| Unity asks about input backends | Choose **Yes** (enables both backends; restart the Editor). |
| `Database` or `MarkerLibrary` resource missing | Run **OFFGRID AR > Run Project Setup**. Check `Assets/Resources/`. |
| `Assets/Scenes/Main.unity` missing | Run **OFFGRID AR > Run Project Setup** or let the auto-setup finish. Add the scene to Build Settings if needed. |
| XR loaders not assigned | Open **Edit > Project Settings > XR Plug-in Management**, enable **ARCore** under Android and **ARKit** under iOS. Re-run setup. |
| Android: "AR is not supported on this device" | Install/update **Google Play Services for AR**; the device must be ARCore certified. |
| Android: "AR software is required" | Install Google Play Services for AR and restart the game. |
| Marker never detected | Print at 100% scale (20 x 20 cm), use good light, keep the whole marker in view at 1-2 m, avoid glare; or use **PLACE IN FRONT OF ME** fallback. |
| Phones cannot find each other's rooms | Make sure all phones are on the same hotspot/Wi-Fi; some hotspots block broadcasts. Use **JOIN BY IP ADDRESS** with the address shown in the host lobby. If the hotspot blocks all client-to-client traffic, use a Wi-Fi router without internet. |
| iPhone cannot see the Android hotspot / Android cannot see iPhone | Turn on **Maximize Compatibility** on iPhone Personal Hotspot if available, or use a normal Wi-Fi router without internet. |
| iOS: camera or local network permission prompt | Allow both. Camera text comes from Player Settings; local network text is added to `Info.plist` at build time (add manually if missing). |
| Build fails: "iOS build target not supported on Windows" | iOS builds require Unity on macOS. Use the same project on a Mac. |
| Windows firewall prompt while hosting | Allow the Unity Editor / game on **private networks** (UDP port 7777 and 47777). |
| Simulated mode starts on a phone | AR is only enabled on Android/iOS devices; check you are running a real device build, not the Editor. |
