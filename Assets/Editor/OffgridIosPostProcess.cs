using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.Callbacks;
using UnityEngine;

namespace Offgrid.EditorTools
{
    /// <summary>
    /// Adds the iOS local network usage text to the generated Info.plist. iOS 14+ shows a local network
    /// permission prompt the first time the game opens UDP/TCP sockets for LAN multiplayer.
    /// The camera usage text is set through PlayerSettings.iOS.cameraUsageDescription by OffgridProjectBuilder.
    /// </summary>
    public static class OffgridIosPostProcess
    {
        public const string LocalNetworkUsageText = "OFFGRID AR uses the local network to find and connect to nearby players for offline multiplayer matches. No internet connection or online account is used.";

        [PostProcessBuild(45)]
        public static void OnPostProcessBuild(BuildTarget target, string pathToBuiltProject)
        {
            if (target != BuildTarget.iOS) return;
            try
            {
                string plistPath = Path.Combine(pathToBuiltProject, "Info.plist");
                if (!File.Exists(plistPath))
                {
                    Debug.LogWarning("OFFGRID AR: Info.plist not found at " + plistPath + "; add NSLocalNetworkUsageDescription manually (see Docs/iOS_BUILD_AND_SIGNING.md).");
                    return;
                }
                string text = File.ReadAllText(plistPath);
                if (text.IndexOf("NSLocalNetworkUsageDescription", StringComparison.Ordinal) >= 0) return;
                int index = text.LastIndexOf("</dict>", StringComparison.Ordinal);
                if (index < 0)
                {
                    Debug.LogWarning("OFFGRID AR: Info.plist is not in XML format; add NSLocalNetworkUsageDescription manually in Xcode (see Docs/iOS_BUILD_AND_SIGNING.md).");
                    return;
                }
                string entry = "\t<key>NSLocalNetworkUsageDescription</key>\n\t<string>" + LocalNetworkUsageText + "</string>\n";
                text = text.Insert(index, entry);
                File.WriteAllText(plistPath, text);
                Debug.Log("OFFGRID AR: NSLocalNetworkUsageDescription added to Info.plist.");
            }
            catch (Exception e)
            {
                Debug.LogWarning("OFFGRID AR: could not update Info.plist automatically (" + e.Message + "). Add NSLocalNetworkUsageDescription manually in Xcode (see Docs/iOS_BUILD_AND_SIGNING.md).");
            }
        }
    }
}
