# OFFGRID AR - iOS Build and Signing (macOS + Xcode)

iOS builds cannot be made on Windows. Build and sign on a Mac with Unity 6000.3 (iOS Build Support module) and Xcode installed.

## 1. Prepare
1. Install **Unity 6000.3 LTS** on the Mac with **iOS Build Support** (Unity Hub > Installs > Add Modules).
2. Install **Xcode** from the Mac App Store and open it once so it finishes installing components. Accept the license if prompted.
3. Sign in to Xcode with your **Apple ID** (Xcode > Settings > Accounts). A free Apple ID can sign development builds for your own device (the app expires after 7 days). A paid Apple Developer Program membership is needed for TestFlight / App Store distribution.
4. Connect a physical **iPhone** (ARKit requires a real device; the iOS Simulator has no AR and no camera tracking). Trust the Mac on the phone.

## 2. Build the Xcode project in Unity
1. Open this repository with Unity 6000.3 on the Mac.
2. Wait for import and the automatic OFFGRID AR setup (or run **OFFGRID AR > Run Project Setup (Database, Marker, Scene, Settings)**).
3. Menu **OFFGRID AR > Build iOS Xcode Project (macOS only)**.
   * Output: `Builds/iOS/Unity-iPhone.xcodeproj`.
   * The Builder applies: bundle id `com.offgridstudio.offgridar`, target iOS 15.0, IL2CPP, portrait, camera usage text.
4. Open `Builds/iOS/Unity-iPhone.xcodeproj` in Xcode.

## 3. Signing in Xcode
1. Select the **Unity-iPhone** project in the Project navigator.
2. Select the **Unity-iPhone** target > **Signing & Capabilities** tab.
3. Tick **Automatically manage signing**.
4. Choose your **Team** (add your Apple ID via Xcode > Settings > Accounts if the team list is empty).
5. Change the **Bundle Identifier** if Xcode reports a conflict: use something unique, for example `com.yourname.offgridar`. This does not need to match the Unity value for local device testing, but keep a note of it.
6. If Xcode shows signing errors, open **Xcode > Settings > Accounts > Manage Certificates** and create an **Apple Development** certificate.

## 4. Permissions (Info.plist)
The game needs these privacy keys:

| Key | Why | Where it is set |
| --- | --- | --- |
| `NSCameraUsageDescription` | AR camera, plane detection, marker scanning, AR view | Player Settings > iOS > Camera Usage Description (set by `OffgridProjectBuilder`) |
| `NSLocalNetworkUsageDescription` | Finding and connecting to nearby players for offline multiplayer (UDP 47777 discovery, UDP 7777 game traffic) | Added to `Info.plist` by `OffgridIosPostProcess` during the build |

Verify in Xcode: open **Unity-iPhone > Info** (or the `Info.plist` file) and check both keys exist with readable English text.

If `NSLocalNetworkUsageDescription` is missing:
1. Open the `Info.plist` of the Unity-iPhone target in Xcode.
2. Add a new row: **Privacy - Local Network Usage Description** (`NSLocalNetworkUsageDescription`).
3. Value: `OFFGRID AR uses the local network to find and connect to nearby players for offline multiplayer matches. No internet connection or online account is used.`

The game does **not** need microphone, location, photos, contacts or tracking permission. Do not add them.

## 5. Run on the iPhone
1. Select your connected iPhone as the run destination.
2. Press **Run** (Cmd+R).
3. First run on a new device: the iPhone may say the developer is not trusted. On the phone open **Settings > General > VPN & Device Management** > your Apple ID > **Trust**. Then run again.
4. Enable **Developer Mode** if iOS asks (Settings > Privacy & Security > Developer Mode, then restart the phone).
5. On first start, allow **Camera**. When you open MULTIPLAYER and host/browse, allow **Local Network**.
6. If the game cannot see other phones: make sure both phones are on the same Wi-Fi network or hotspot; iPhone Personal Hotspot may need **Maximize Compatibility** enabled; some hotspots block device-to-device traffic entirely (use a Wi-Fi router without internet in that case).

## 6. Release / TestFlight / App Store (paid team required)
1. In Unity, set your final bundle identifier in **Edit > Project Settings > Player > iOS > Bundle Identifier** (run the setup menu **before** changing it, because setup resets the identifier to `com.offgridstudio.offgridar`).
2. Set a version and build number (**Player > Other Settings > Bundle Version**).
3. Build again and open the Xcode project. Choose **Any iOS Device (arm64)** as the destination.
4. **Product > Archive**. When the archive finishes, use the Organizer to **Distribute App** -> App Store Connect / TestFlight.
5. App Store Connect privacy answers:
   * Data collection: none (no analytics, no accounts, no servers).
   * Camera and Local Network usage text must match the `Info.plist`.
   * Explain that all combat is virtual and the game has no in-app purchases (OFFGRID COINS are earned only by playing).

## 7. Common iOS issues

| Problem | Fix |
| --- | --- |
| "Signing for Unity-iPhone requires a development team" | Select your Team in Signing & Capabilities. |
| Bundle identifier already in use | Change it to a unique value in Xcode (and in Unity Player Settings if you rebuild). |
| App crashes on launch or camera is black | Camera usage text missing, or the device does not support ARKit, or the app was run in the Simulator. Use a physical ARKit iPhone. |
| Multiplayer does not find rooms | Local network permission denied (enable in Settings > Privacy & Security > Local Network > OFFGRID AR), or hotspot isolation. Use manual IP join. |
| Build fails on Windows | iOS builds need Unity on macOS. |
| Xcode archive validation complains about missing launch screen / icons | Set a launch storyboard/icon in Unity Player Settings for store builds; these are not required for local development testing. |
