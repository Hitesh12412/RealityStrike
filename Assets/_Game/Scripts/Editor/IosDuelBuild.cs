#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace RealityStrike.Editor
{
    internal static class IosDuelBuild
    {
        [PostProcessBuild(1000)]
        public static void Configure(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;

            var projectPath = PBXProject.GetPBXProjectPath(path);
            var project = new PBXProject();
            project.ReadFromFile(projectPath);
            var unity = project.GetUnityFrameworkTargetGuid();
            project.AddFrameworkToProject(unity, "Vision.framework", false);
            project.AddFrameworkToProject(unity, "CoreGraphics.framework", false);
            project.AddFrameworkToProject(unity, "Foundation.framework", false);
            project.WriteToFile(projectPath);

            var plistPath = Path.Combine(path, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            plist.root.SetString("NSCameraUsageDescription",
                "The rear camera shows the play area and tracks players for laser tag. Camera images stay on this device.");
            plist.root.SetString("NSLocalNetworkUsageDescription",
                "Connect to nearby players on the same Wi-Fi network for multiplayer matches.");
            plist.WriteToFile(plistPath);
        }
    }
}
#endif
