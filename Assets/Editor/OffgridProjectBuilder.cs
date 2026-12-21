using System;
using System.Collections.Generic;
using System.IO;
using Offgrid.Core;
using Offgrid.Game;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.ARSubsystems;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Management;

namespace Offgrid.EditorTools
{
    /// <summary>
    /// One-click project setup and build tools for OFFGRID AR.
    /// Creates the ScriptableObject database, the shared AR marker PNG and image library, the Main scene,
    /// player settings (Android/iOS), XR loaders (ARCore / ARKit) and the build settings.
    /// Menu: OFFGRID AR/...
    /// </summary>
    public static class OffgridProjectBuilder
    {
        public const string DatabaseAssetPath = "Assets/Resources/OffgridGameDatabase.asset";
        public const string MarkerPngPath = "Assets/Resources/Markers/offgrid_marker.png";
        public const string MarkerLibraryPath = "Assets/Resources/OffgridMarkerLibrary.asset";
        public const string ScenePath = "Assets/Scenes/Main.unity";
        public const string XrSettingsDir = "Assets/XR/Settings";
        public const string XrSettingsAssetPath = XrSettingsDir + "/XRGeneralSettingsPerBuildTarget.asset";
        public const string PrintSheetPath = "Docs/print_marker.html";
        public const string AndroidAppId = "com.offgridstudio.offgridar";
        public const string IosAppId = "com.offgridstudio.offgridar";
        public const float MarkerPhysicalSizeMeters = 0.20f;
        public const string ArCoreLoaderType = "UnityEngine.XR.ARCore.ARCoreLoader";
        public const string ArKitLoaderType = "UnityEngine.XR.ARKit.ARKitLoader";
        public const string CameraUsageText = "OFFGRID AR uses the camera for augmented reality: to find your floor and play area, to track the shared alignment marker, and to draw the virtual battlefield on your real surroundings. Camera images stay on this device.";

        // ------------------------------------------------------------------ automatic first-time setup

        [InitializeOnLoadMethod]
        private static void AutoSetupOnLoad()
        {
            if (Application.isPlaying) return;
            EditorApplication.delayCall += AutoSetupIfNeeded;
        }

        private static void AutoSetupIfNeeded()
        {
            if (EditorApplication.isPlaying) return;
            if (AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabaseAssetPath) != null) return;
            RunSetup(false);
            Debug.Log("OFFGRID AR: first-time project setup completed. Use the OFFGRID AR menu to build, and print the marker at " + MarkerPngPath + ".");
        }

        // ------------------------------------------------------------------ menu items

        [MenuItem("OFFGRID AR/Run Project Setup (Database, Marker, Scene, Settings)", false, 10)]
        public static void RunSetupMenu()
        {
            RunSetup(true);
        }

        [MenuItem("OFFGRID AR/Rebuild Default Game Database", false, 11)]
        public static void RebuildDatabaseMenu()
        {
            EnsureFolder("Assets", "Resources");
            bool created = EnsureDatabase(true);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorUtility.DisplayDialog("OFFGRID AR", created ? "Default game database rebuilt at " + DatabaseAssetPath + "." : "The game database could not be created.", "OK");
        }

        [MenuItem("OFFGRID AR/Build Android APK (ARM64)", false, 20)]
        public static void BuildAndroidApk()
        {
            BuildAndroid(false);
        }

        [MenuItem("OFFGRID AR/Build Android App Bundle (ARM64)", false, 21)]
        public static void BuildAndroidAab()
        {
            BuildAndroid(true);
        }

        [MenuItem("OFFGRID AR/Build iOS Xcode Project (macOS only)", false, 22)]
        public static void BuildIos()
        {
            if (Application.platform == RuntimePlatform.WindowsEditor)
            {
                EditorUtility.DisplayDialog("OFFGRID AR - iOS build",
                    "iOS builds must be made with Unity on macOS (iOS Build Support module).\n\nOn Windows you can run the project setup and Android builds. On a Mac, open this same project, run OFFGRID AR > Build iOS Xcode Project, then sign and run the generated Xcode project. See Docs/iOS_BUILD_AND_SIGNING.md.",
                    "OK");
                return;
            }
            RunSetup(false);
            string path = "Builds/iOS";
            Directory.CreateDirectory(path);
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = BuildTarget.iOS,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            string result = report != null && report.summary != null ? report.summary.result.ToString() : "Unknown";
            EditorUtility.DisplayDialog("OFFGRID AR - iOS build",
                "Build result: " + result + "\nOutput folder: " + path + "\n\nOpen Unity-iPhone.xcodeproj in Xcode, set your team and bundle identifier, then run on a physical iPhone. See Docs/iOS_BUILD_AND_SIGNING.md.",
                "OK");
        }

        [MenuItem("OFFGRID AR/Create Marker Print Sheet (Docs/print_marker.html)", false, 30)]
        public static void CreatePrintSheetMenu()
        {
            string path = WritePrintSheet();
            AssetDatabase.Refresh();
            EditorUtility.DisplayDialog("OFFGRID AR", "Marker print sheet written to " + path + ".\n\nOpen it in a browser and print at 100% scale. The marker must measure 20 x 20 cm.", "OK");
        }

        // ------------------------------------------------------------------ command line (batch mode)

        /// <summary>
        /// Command-line build for the ARM64 APK. Runs the project setup first, then builds
        /// Builds/Android/OFFGRID_AR.apk. Exits with code 0 on success and 1 on failure.
        /// Example:
        /// Unity -batchmode -quit -projectPath . -executeMethod Offgrid.EditorTools.OffgridProjectBuilder.BuildAndroidFromCli
        /// </summary>
        public static void BuildAndroidFromCli()
        {
            int exitCode = 0;
            try
            {
                exitCode = BuildAndroidInternal(false, false) ? 0 : 1;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                exitCode = 1;
            }
            if (Application.isBatchMode) EditorApplication.Exit(exitCode);
        }

        /// <summary>
        /// Command-line project setup only (database, marker, scene, player settings, XR loaders, build settings).
        /// Example:
        /// Unity -batchmode -quit -projectPath . -executeMethod Offgrid.EditorTools.OffgridProjectBuilder.RunSetupFromCli
        /// </summary>
        public static void RunSetupFromCli()
        {
            int exitCode = 0;
            try
            {
                RunSetup(false);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                exitCode = 1;
            }
            if (Application.isBatchMode) EditorApplication.Exit(exitCode);
        }

        // ------------------------------------------------------------------ setup

        public static void RunSetup(bool interactive)
        {
            EnsureFolder("Assets", "Resources");
            EnsureFolder("Assets/Resources", "Markers");
            EnsureFolder("Assets", "Scenes");
            EnsureFolder("Assets", "XR");
            EnsureFolder("Assets/XR", "Settings");
            EnsureFolder("Docs", null);

            bool databaseCreated = EnsureDatabase(false);
            bool markerWritten = EnsureMarkerTexture();
            bool libraryCreated = EnsureMarkerLibrary();
            bool sceneCreated = EnsureScene(interactive);
            ApplyPlayerSettings();
            bool xrConfigured = EnsureXrLoaders();
            ConfigureBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (interactive)
            {
                string summary =
                    "OFFGRID AR project setup finished.\n\n" +
                    (databaseCreated ? "Game database created" : "Game database already exists (kept)") + ": " + DatabaseAssetPath + "\n" +
                    (markerWritten ? "Marker PNG written" : "Marker PNG already exists") + ": " + MarkerPngPath + "\n" +
                    (libraryCreated ? "Marker image library created" : "Marker image library not created (marker texture missing)") + ": " + MarkerLibraryPath + "\n" +
                    (sceneCreated ? "Scene created" : "Scene already exists (kept)") + ": " + ScenePath + "\n" +
                    "Player settings applied: Android ARM64 IL2CPP, OpenGLES3, min API 26; iOS camera usage text.\n" +
                    "XR loaders: " + (xrConfigured ? "ARCore (Android) and ARKit (iOS) assigned." : "could not be assigned automatically - check XR Plug-in Management.") + "\n\n" +
                    "Next: OFFGRID AR > Build Android APK (ARM64), or Build iOS Xcode Project on macOS.\n" +
                    "Print the marker with OFFGRID AR > Create Marker Print Sheet.";
                EditorUtility.DisplayDialog("OFFGRID AR - Project Setup", summary, "OK");
            }
        }

        private static void EnsureFolder(string parent, string child)
        {
            if (string.IsNullOrEmpty(child))
            {
                if (!AssetDatabase.IsValidFolder(parent)) Directory.CreateDirectory(parent);
                return;
            }
            if (!AssetDatabase.IsValidFolder(parent + "/" + child)) AssetDatabase.CreateFolder(parent, child);
        }

        private static bool EnsureDatabase(bool force)
        {
            GameDatabase existing = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabaseAssetPath);
            if (existing != null && !force)
            {
                SyncMissingDefaultEnemies(existing);
                return false;
            }
            if (existing != null) AssetDatabase.DeleteAsset(DatabaseAssetPath);

            GameDatabase db = GameDatabase.CreateRuntimeDefault();
            db.name = "OffgridGameDatabase";
            db.schemaVersion = 1;
            AssetDatabase.CreateAsset(db, DatabaseAssetPath);
            for (int i = 0; i < db.weapons.Count; i++)
            {
                if (db.weapons[i] == null) continue;
                db.weapons[i].name = "Weapon_" + db.weapons[i].id;
                AssetDatabase.AddObjectToAsset(db.weapons[i], db);
            }
            for (int i = 0; i < db.enemies.Count; i++)
            {
                if (db.enemies[i] == null) continue;
                db.enemies[i].name = "Enemy_" + db.enemies[i].id;
                AssetDatabase.AddObjectToAsset(db.enemies[i], db);
            }
            for (int i = 0; i < db.equipment.Count; i++)
            {
                if (db.equipment[i] == null) continue;
                db.equipment[i].name = "Equipment_" + db.equipment[i].id;
                AssetDatabase.AddObjectToAsset(db.equipment[i], db);
            }
            for (int i = 0; i < db.cases.Count; i++)
            {
                if (db.cases[i] == null) continue;
                db.cases[i].name = "Case_" + db.cases[i].id;
                AssetDatabase.AddObjectToAsset(db.cases[i], db);
            }
            EditorUtility.SetDirty(db);
            return true;
        }

        /// <summary>Adds default enemies that are missing from an older database asset (for example the Zombie Horde enemies).</summary>
        private static void SyncMissingDefaultEnemies(GameDatabase db)
        {
            if (db == null) return;
            if (db.enemies == null) db.enemies = new List<EnemyDefinition>();
            bool changed = false;
            foreach (var def in GameDefaults.CreateEnemies())
            {
                bool found = false;
                for (int i = 0; i < db.enemies.Count; i++)
                {
                    if (db.enemies[i] != null && db.enemies[i].id == def.Id) { found = true; break; }
                }
                if (found) continue;
                var so = ScriptableObject.CreateInstance<EnemyDefinition>();
                so.CopyFrom(def);
                so.name = "Enemy_" + def.Id;
                AssetDatabase.AddObjectToAsset(so, db);
                db.enemies.Add(so);
                changed = true;
            }
            if (changed) EditorUtility.SetDirty(db);
        }

        private static bool EnsureMarkerTexture()
        {
            if (File.Exists(MarkerPngPath)) return false;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(MarkerPngPath));
                Texture2D texture = ProceduralTextures.CreateMarkerTexture(512);
                byte[] png = texture.EncodeToPNG();
                File.WriteAllBytes(MarkerPngPath, png);
            }
            catch (Exception e)
            {
                Debug.LogError("OFFGRID AR: could not write marker PNG: " + e.Message);
                return false;
            }
            AssetDatabase.ImportAsset(MarkerPngPath);
            TextureImporter importer = AssetImporter.GetAtPath(MarkerPngPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = false;
                importer.alphaSource = TextureImporterAlphaSource.None;
                importer.mipmapEnabled = false;
                importer.isReadable = true;
                importer.filterMode = FilterMode.Bilinear;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 2048;
                importer.SaveAndReimport();
            }
            return true;
        }

        private static bool EnsureMarkerLibrary()
        {
            XRReferenceImageLibrary oldLibrary = AssetDatabase.LoadAssetAtPath<XRReferenceImageLibrary>(MarkerLibraryPath);
            if (oldLibrary != null) AssetDatabase.DeleteAsset(MarkerLibraryPath);
            Texture2D markerTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(MarkerPngPath);
            if (markerTexture == null)
            {
                Debug.LogWarning("OFFGRID AR: marker texture not found at " + MarkerPngPath + "; marker library not built.");
                return false;
            }
            XRReferenceImageLibrary library = ScriptableObject.CreateInstance<XRReferenceImageLibrary>();
            library.Add();
            library.SetName(0, "OFFGRID_MARKER");
            library.SetTexture(0, markerTexture, true);
            library.SetSpecifySize(0, true);
            library.SetSize(0, new Vector2(MarkerPhysicalSizeMeters, MarkerPhysicalSizeMeters));
            library.name = "OffgridMarkerLibrary";
            AssetDatabase.CreateAsset(library, MarkerLibraryPath);
            EditorUtility.SetDirty(library);
            return true;
        }

        private static bool EnsureScene(bool interactive)
        {
            if (File.Exists(ScenePath)) return false;
            if (interactive)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
            }
            // The scene is intentionally empty: OffgridBootstrap ([RuntimeInitializeOnLoadMethod]) builds the whole game at runtime.
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
            return true;
        }

        private static void ApplyPlayerSettings()
        {
            PlayerSettings.companyName = "Offgrid Studio";
            PlayerSettings.productName = "OFFGRID AR";
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, AndroidAppId);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, IosAppId);
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;

            // Android: ARM64 only, IL2CPP, API 26+, OpenGL ES 3 (best ARCore compatibility).
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.forceInternetPermission = true; // needed for local Wi-Fi sockets (multiplayer); no internet server is used
            PlayerSettings.Android.forceSDCardPermission = false;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });

            // iOS: ARKit needs the camera usage text. Local network text is added in a PostProcessBuild step.
            PlayerSettings.iOS.cameraUsageDescription = CameraUsageText;
            PlayerSettings.iOS.locationUsageDescription = "";
            PlayerSettings.iOS.microphoneUsageDescription = "";
            PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
            PlayerSettings.iOS.targetOSVersionString = "15.0";
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);

            // Both input backends: the game uses the classic Input Manager for touch/keyboard and the Input System
            // package keeps XR / AR Foundation input available.
            try
            {
                UnityEngine.Object[] settingsAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
                if (settingsAssets != null && settingsAssets.Length > 0)
                {
                    SerializedObject serialized = new SerializedObject(settingsAssets[0]);
                    SerializedProperty handler = serialized.FindProperty("activeInputHandler");
                    if (handler != null)
                    {
                        handler.intValue = 2;
                        serialized.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("OFFGRID AR: could not set activeInputHandler automatically: " + e.Message);
            }
        }

        private static bool EnsureXrLoaders()
        {
            XRGeneralSettingsPerBuildTarget perTarget = null;
            bool hasPerTarget = EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out perTarget);
            if (!hasPerTarget || perTarget == null)
            {
                perTarget = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(XrSettingsAssetPath);
                if (perTarget == null)
                {
                    EnsureFolder("Assets", "XR");
                    EnsureFolder("Assets/XR", "Settings");
                    perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                    AssetDatabase.CreateAsset(perTarget, XrSettingsAssetPath);
                }
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
            }
            bool android = SetupLoader(perTarget, BuildTargetGroup.Android, ArCoreLoaderType);
            bool ios = SetupLoader(perTarget, BuildTargetGroup.iOS, ArKitLoaderType);
            EditorUtility.SetDirty(perTarget);
            AssetDatabase.SaveAssets();
            return android || ios;
        }

        private static bool SetupLoader(XRGeneralSettingsPerBuildTarget perTarget, BuildTargetGroup group, string loaderTypeName)
        {
            if (perTarget == null) return false;
            try
            {
                if (!perTarget.HasSettingsForBuildTarget(group)) perTarget.CreateDefaultSettingsForBuildTarget(group);
                if (!perTarget.HasManagerSettingsForBuildTarget(group)) perTarget.CreateDefaultManagerSettingsForBuildTarget(group);
                XRManagerSettings manager = perTarget.ManagerSettingsForBuildTarget(group);
                if (manager == null) return false;
                if (!XRPackageMetadataStore.IsLoaderAssigned(loaderTypeName, group))
                {
                    bool assigned = XRPackageMetadataStore.AssignLoader(manager, loaderTypeName, group);
                    if (!assigned) Debug.LogWarning("OFFGRID AR: could not assign XR loader " + loaderTypeName + " for " + group + ". Check Window > XR Plug-in Management.");
                    return assigned;
                }
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("OFFGRID AR: XR loader setup for " + group + " failed: " + e.Message);
                return false;
            }
        }

        private static void ConfigureBuildSettings()
        {
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        private static string WritePrintSheet()
        {
            EnsureFolder("Docs", null);
            string html =
                "<!DOCTYPE html>\n<html lang=\"en\">\n<head>\n<meta charset=\"utf-8\">\n<title>OFFGRID AR - Shared Marker (print at 100% scale)</title>\n" +
                "<style>\n" +
                "  body { font-family: Arial, Helvetica, sans-serif; background: #ffffff; color: #111; margin: 24px; }\n" +
                "  h1 { font-size: 22px; margin: 0 0 8px 0; }\n" +
                "  p { font-size: 13px; margin: 4px 0; max-width: 21cm; }\n" +
                "  .sheet { width: 20cm; height: 20cm; margin: 14px 0; page-break-inside: avoid; }\n" +
                "  .sheet img { width: 20cm; height: 20cm; display: block; image-rendering: pixelated; }\n" +
                "  .warn { border: 2px solid #b00; padding: 8px 10px; font-weight: bold; max-width: 21cm; }\n" +
                "  @media print { body { margin: 10mm; } .noprint { display: none; } }\n" +
                "</style>\n</head>\n<body>\n" +
                "<h1>OFFGRID AR - Shared Alignment Marker</h1>\n" +
                "<p class=\"warn\">Print at 100% scale (do NOT use \"fit to page\"). After printing, measure the square marker: it must be exactly 20 x 20 cm.</p>\n" +
                "<p>All players scan this same marker in the lobby with ALIGN BATTLEFIELD so every phone shares one battlefield coordinate system. Put the sheet flat on the floor in good light. Keep it clean and wrinkle-free. A different copy with the same 20 x 20 cm size works too.</p>\n" +
                "<div class=\"sheet\"><img src=\"../Assets/Resources/Markers/offgrid_marker.png\" alt=\"OFFGRID AR marker\"></div>\n" +
                "<p class=\"noprint\">The marker image is generated by Unity at Assets/Resources/Markers/offgrid_marker.png (menu: OFFGRID AR &gt; Create Marker Print Sheet). If the image is missing, run OFFGRID AR &gt; Run Project Setup in Unity first.</p>\n" +
                "</body>\n</html>\n";
            File.WriteAllText(PrintSheetPath, html);
            return PrintSheetPath;
        }

        // ------------------------------------------------------------------ builds

        private static void BuildAndroid(bool appBundle)
        {
            BuildAndroidInternal(appBundle, true);
        }

        private static bool BuildAndroidInternal(bool appBundle, bool showDialog)
        {
            RunSetup(false);
            PlayerSettings.Android.buildAppBundle = appBundle;
            string folder = "Builds/Android";
            string path = appBundle ? folder + "/OFFGRID_AR.aab" : folder + "/OFFGRID_AR.apk";
            Directory.CreateDirectory(folder);
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            string result = report != null && report.summary != null ? report.summary.result.ToString() : "Unknown";
            bool ok = report != null && report.summary != null && report.summary.result == BuildResult.Succeeded && File.Exists(path);
            string details = "";
            if (report != null && report.summary != null)
            {
                details = "\nErrors: " + report.summary.totalErrors + "   Warnings: " + report.summary.totalWarnings + "\nSize: " + (report.summary.totalSize / (1024UL * 1024UL)) + " MB";
            }
            string message = "Build result: " + result + "\nOutput: " + path + details + "\n\nInstall the APK on an ARCore-supported Android phone (ARM64).";
            if (showDialog)
            {
                EditorUtility.DisplayDialog("OFFGRID AR - Android build", message, "OK");
            }
            else if (ok)
            {
                Debug.Log("OFFGRID AR - Android build: " + message);
            }
            else
            {
                Debug.LogError("OFFGRID AR - Android build: " + message);
            }
            return ok;
        }
    }
}
